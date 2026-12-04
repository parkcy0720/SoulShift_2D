using System;
using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 영혼 상태의 약한 자동 공격. 사거리 안의 가장 가까운 적 1명에게 주기마다 피해를 준다.
    /// 공격력·사거리·주기는 기획 수치가 미정이라 모두 Inspector 임시값이다. 육체 공격은 별도 컴포넌트가 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public class SoulAutoAttack : MonoBehaviour
    {
        [Header("공격 수치 (확정: 피해 20·사거리 5·주기 1초, 2026-11-10)")]
        [Tooltip("한 번에 주는 피해.")]
        [SerializeField, Min(0f)] private float damage = 20f;

        [Tooltip("공격 사거리(유닛).")]
        [SerializeField, Min(0.1f)] private float range = 5f;

        [Tooltip("공격 주기(초). 맞힌 적이 있을 때만 다음 공격까지 기다린다.")]
        [SerializeField, Min(0.05f)] private float intervalSeconds = 0.5f;

        [Header("마우스 조준 (시험 모드)")]
        [Tooltip("마우스 조준 모드에서 커서 방향 이 각도(도, 전체 폭) 안의 가장 가까운 적을 공격한다. 영혼 공격은 단일 대상이라 부채꼴로 고른다.")]
        [SerializeField, Range(5f, 180f)] private float aimConeDegrees = 40f;

        [Header("대상")]
        [Tooltip("공격할 수 있는 레이어. 컴포넌트를 처음 붙일 때 Enemy 레이어로 채워진다.")]
        [SerializeField] private LayerMask targetLayers;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);

        private PlayerStateController player;
        private float nextAttackAt;

        /// <summary>마지막으로 공격한 방향. 연출이 필요하면 읽는다.</summary>
        public Vector2 LastAttackDirection { get; private set; } = Vector2.down;

        /// <summary>공격에 성공했을 때 한 번 호출된다. 인자는 맞힌 대상의 위치.</summary>
        public event Action<Vector2> AttackPerformed;

        private void Reset()
        {
            targetLayers = LayerMask.GetMask("Enemy");
        }

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
        }

        private void OnEnable()
        {
            player.FormChanged += OnFormChanged;
        }

        private void OnDisable()
        {
            player.FormChanged -= OnFormChanged;
            overlaps.Clear();
        }

        private void Update()
        {
            TryAttack();
        }

        /// <summary>영혼 상태이고 쿨타임이 끝났으며 사거리 안에 적이 있으면 한 번 공격한다.</summary>
        public bool TryAttack()
        {
            if (player.Form != PlayerForm.Soul || player.IsGameOverRequested || player.IsAttackSuspended ||
                PlayerPauseRule.IsPlayerControlLocked()) return false;
            if (Time.time < nextAttackAt) return false;

            // 마우스 조준 모드: 왼쪽 버튼을 누르는 동안만 커서 방향으로 공격한다(자동 공격 없음).
            bool aimed = MouseAimAttack.Enabled;
            Vector2 aimDirection = LastAttackDirection;
            if (aimed)
            {
                if (!MouseAimAttack.IsFiring()) return false;
                if (MouseAimAttack.TryGetAimDirection(transform.position, out var aim)) aimDirection = aim;
            }

            if (!TryFindNearestTarget(out var target, out var targetPosition, aimed, aimDirection))
            {
                if (!aimed) return false;

                // 커서 방향에 적이 없어도 연출과 쿨타임은 돈다. 연출은 사거리 끝 지점을 향한다.
                LastAttackDirection = aimDirection;
                nextAttackAt = Time.time + intervalSeconds;
                AttackPerformed?.Invoke((Vector2)transform.position + aimDirection * range);
                return true;
            }

            if (!target.TryTakeDamage(new DamageInfo(damage, gameObject, ImpactStyle.Soul))) return false;

            var offset = targetPosition - (Vector2)transform.position;
            if (offset.sqrMagnitude > 0.0001f) LastAttackDirection = offset.normalized;

            nextAttackAt = Time.time + intervalSeconds;
            AttackPerformed?.Invoke(targetPosition);
            return true;
        }

        private bool TryFindNearestTarget(out IDamageable target, out Vector2 position, bool aimed = false, Vector2 aimDirection = default)
        {
            target = null;
            position = default;
            float minimumDot = Mathf.Cos(aimConeDegrees * 0.5f * Mathf.Deg2Rad);

            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = targetLayers };
            var origin = (Vector2)transform.position;
            Physics2D.OverlapCircle(origin, range, filter, overlaps);

            var bestSqrDistance = float.MaxValue;
            for (int i = 0; i < overlaps.Count; i++)
            {
                var col = overlaps[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                var damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive) continue;

                var center = (Vector2)col.bounds.center;
                var sqrDistance = (center - origin).sqrMagnitude;
                if (sqrDistance >= bestSqrDistance) continue;
                if (aimed && sqrDistance > 0.0001f && Vector2.Dot(aimDirection, (center - origin).normalized) < minimumDot) continue;

                bestSqrDistance = sqrDistance;
                target = damageable;
                position = center;
            }

            overlaps.Clear();
            return target != null;
        }

        // 빙의·영혼 전환 직후에는 새 상태에서 바로 공격할 수 있게 쿨타임을 비운다.
        private void OnFormChanged(PlayerForm _) => nextAttackAt = 0f;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.9f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
