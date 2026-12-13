using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 유도탄(#357, 제안, 팀 합의 대기). 목표를 느리게 쫓는 탄이다: 방향을 초당 최대 turnSpeed도까지만 목표 쪽으로 돌려 급선회하지 못한다.
    /// 기존 EnemyProjectile2D(직선 탄)는 수정하지 않고 이 컴포넌트를 별도로 둔다. 수명이 끝나거나 맵 경계(PlayableArea)에 닿으면 사라진다.
    /// 장애물은 통과한다(GAME_SPEC §68: 맵 소품은 충돌체가 없고 투사체는 경계에서만 제거, 조율 담당 확정).
    /// 영혼일 때도 목표(플레이어 Transform)를 계속 따라가고, 피해는 호출한 쪽이 넘긴 판정 함수(TakeDamage 경로)가 맡아 영혼이면 무시된다.
    /// scaled time으로 움직이며 일시정지(PlayerPauseRule)·timeScale 0에서는 멈춘다. 방향 계산은 BossHomingMath(순수 C#)가 맡는다.
    /// 만들고 지우는 책임은 BossProjectileLauncher에 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossHomingProjectile : MonoBehaviour
    {
        private static readonly List<Collider2D> Overlaps = new List<Collider2D>(8);

        private Vector2 direction;
        private float speed;
        private float remainingLifetime;
        private float hitRadius;
        private float turnSpeed;
        private Transform target;
        private Transform owner;
        private Func<Collider2D, bool> tryHit;
        private bool hasBounds;
        private Rect bounds;

        public Vector2 Direction => direction;
        public float RemainingLifetime => remainingLifetime;

        /// <summary>발사 설정. 방향이 0이거나 속도·수명이 0 이하이거나 판정 함수가 없으면 false.</summary>
        public bool Launch(Vector2 launchDirection, float launchSpeed, float lifetime, float radius, float turnSpeedDegrees,
            Transform homingTarget, Func<Collider2D, bool> hitHandler, Transform launcher)
        {
            if (launchDirection.sqrMagnitude < 0.0001f || launchSpeed <= 0f || lifetime <= 0f || hitHandler == null)
            {
                return false;
            }

            direction = launchDirection.normalized;
            speed = launchSpeed;
            remainingLifetime = lifetime;
            hitRadius = Mathf.Max(0.01f, radius);
            turnSpeed = Mathf.Max(0f, turnSpeedDegrees);
            target = homingTarget;
            tryHit = hitHandler;
            owner = launcher;
            return true;
        }

        /// <summary>이동 가능 범위(월드). 밖으로 나가면 제거한다. 설정하지 않으면 수명으로만 제거한다.</summary>
        public void SetBounds(Rect area)
        {
            hasBounds = true;
            bounds = area;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || PlayerPauseRule.IsGamePaused())
            {
                return;
            }

            Step(Time.deltaTime);
        }

        /// <summary>deltaTime만큼 진행한다(테스트에서 직접 호출 가능).</summary>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f || tryHit == null)
            {
                return;
            }

            if (target != null)
            {
                direction = BossHomingMath.Steer(direction, (Vector2)target.position - (Vector2)transform.position, turnSpeed, deltaTime);
            }

            var next = (Vector2)transform.position + direction * (speed * deltaTime);
            if (hasBounds && !bounds.Contains(next))
            {
                Vanish();
                return;
            }

            transform.position = next;
            if (TryHitAt(next))
            {
                Vanish();
                return;
            }

            remainingLifetime -= deltaTime;
            if (remainingLifetime <= 0f)
            {
                Vanish();
            }
        }

        // 적중·경계 이탈·수명 종료 어느 쪽이든 사라지는 좌표에서 Hit 연출을 한 번 재생한다(연출만, 판정과 무관).
        private void Vanish()
        {
            BossAttackVfx.HomingHit(transform.position, gameObject);
            Destroy(gameObject);
        }

        private bool TryHitAt(Vector2 position)
        {
            var filter = new ContactFilter2D { useTriggers = true };
            Overlaps.Clear();
            Physics2D.OverlapCircle(position, hitRadius, filter, Overlaps);
            for (int i = 0; i < Overlaps.Count; i++)
            {
                var collider = Overlaps[i];
                if (collider == null || (owner != null && collider.transform.IsChildOf(owner)))
                {
                    continue;
                }

                if (tryHit(collider))
                {
                    Overlaps.Clear();
                    return true;
                }
            }

            Overlaps.Clear();
            return false;
        }
    }
}
