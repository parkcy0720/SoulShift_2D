using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 분신(#361, 제안, 팀 합의 대기). 보스와 별도 GameObject인 소환물이다.
    /// 적 시스템에 등록되지 않는다: EnemyHealth·EnemyLifecycle2D·EnemyBrain2D·EnemyCorpse·MobDropOnDeath·IPossessableCorpse가 없으므로
    /// 처치 수(EnemyDeathEvents→RunKillCounter)·코인/드롭·시체·빙의 대상에 절대 들어가지 않는다. 처치(체력 0)되면 아무 이벤트 없이 자기만 사라진다.
    /// IDamageable만 구현해 플레이어 공격이 맞힐 수 있다. 이동·접촉 피해 시점은 BossShadowClonePattern이 정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossShadowClone : MonoBehaviour, IDamageable
    {
        private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
        private CircleCollider2D body;
        private float health;

        public bool IsAlive { get; private set; }
        public float CurrentHealth => health;
        public float MaxHealth { get; private set; }

        /// <summary>이번 돌진에서 이미 플레이어에게 닿았는지(피해는 최대 1회).</summary>
        public bool HasHit { get; private set; }

        public Vector2 Direction { get; private set; } = Vector2.right;

        /// <summary>돌진이 막혀(경계) 더 가지 않는 상태.</summary>
        public bool Blocked { get; set; }

        public void Initialize(float maxHealth, float colliderRadius, Vector2 direction)
        {
            MaxHealth = Mathf.Max(0.01f, maxHealth);
            health = MaxHealth;
            IsAlive = true;
            HasHit = false;
            Blocked = false;
            Direction = direction.sqrMagnitude < 0.0001f ? Vector2.right : direction.normalized;
            if (body == null)
            {
                body = gameObject.AddComponent<CircleCollider2D>();
                body.isTrigger = true;
            }

            body.radius = Mathf.Max(0.05f, colliderRadius);
        }

        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!IsAlive || !damage.IsValid)
            {
                return false;
            }

            health = Mathf.Max(0f, health - damage.Amount);
            if (health <= 0f)
            {
                Remove();
            }

            return true;
        }

        /// <summary>사라진다(처치·돌진 종료·패턴 취소). 이벤트·드롭·시체 없음.</summary>
        public void Remove()
        {
            if (IsAlive) SoulShift.Player.BossAttackVfx.CloneFadeAt(transform.position, gameObject); // 소멸 좌표(처치·종료·취소 모두, 한 번만)
            IsAlive = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>
        /// 분신 충돌체가 플레이어와 겹치면 피해를 한 번 주고 true. 이미 한 번 닿았으면 false.
        /// 영혼·무적으로 피해가 무시돼도 닿은 것으로 본다(PlayerStateController.TakeDamage가 판정).
        /// 분신의 플레이어 피해 호출 지점은 여기 한 곳이다(공격자 인자 source는 보스 오브젝트, #381 병합 반영). 콜백·람다 없음.
        /// </summary>
        public bool TryDamagePlayerOnContact(float damage, GameObject source)
        {
            if (!IsAlive || HasHit || body == null)
            {
                return false;
            }

            // 분신은 Transform으로 움직이므로 충돌체 위치를 맞춘 뒤 겹침을 본다.
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            Physics2D.OverlapCircle(transform.position, body.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y), filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var player = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
                if (player == null)
                {
                    continue;
                }

                overlaps.Clear();
                HasHit = true;
                if (player.TakeDamage(damage, source))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.ShadowClone);
                }

                return true;
            }

            overlaps.Clear();
            return false;
        }
    }
}
