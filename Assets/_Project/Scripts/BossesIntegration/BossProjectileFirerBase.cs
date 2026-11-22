using System.Collections.Generic;
using SoulShift.Enemies;
using SoulShift.Bosses;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 투사체 발사 컴포넌트(BossProjectileLauncher, BossSpiralProjectileFirer)의 공통 정리 계약.
    /// 직선 탄 목록 관리, ClearAll, OnDestroy 정리, RunResetCleanup 부착, 플레이어 피해 판정(attacker는 호출한 쪽이 지역 변수로 잡아 넘긴다, #381)을 맡는다.
    /// 직렬화 필드(projectilePrefab 등)는 프리팹 호환을 위해 각 파생 클래스에 그대로 둔다.
    /// </summary>
    public abstract class BossProjectileFirerBase : MonoBehaviour
    {
        protected readonly List<EnemyProjectile2D> projectiles = new List<EnemyProjectile2D>(16);

        /// <summary>쏜 탄을 모두 지운다(취소·사망·새 런·게임 오버·파괴). 여러 번 불러도 안전하다.</summary>
        public virtual void ClearAll()
        {
            for (int i = 0; i < projectiles.Count; i++)
            {
                DestroyProjectile(projectiles[i] != null ? projectiles[i].gameObject : null);
            }

            projectiles.Clear();
        }

        /// <summary>보스(발사 컴포넌트)가 먼저 파괴돼도 쏜 탄이 남지 않게 한다.</summary>
        protected virtual void OnDestroy()
        {
            ClearAll();
        }

        /// <summary>발사한 탄에 새 런 정리 컴포넌트를 붙인다(발사자가 먼저 파괴돼도 새 런에 사라진다).</summary>
        protected static void AttachRunResetCleanup(GameObject projectile)
        {
            projectile.AddComponent<EnemyProjectileRunResetCleanup>();
        }

        protected static void DestroyProjectile(GameObject projectile)
        {
            if (projectile == null)
            {
                return;
            }

            projectile.SetActive(false);
            Destroy(projectile);
        }

        /// <summary>탄이 닿은 대상이 플레이어면 TakeDamage를 한 번 부르고 true(탄이 사라진다). attacker는 발사 시점에 고정된 값이어야 한다.</summary>
        protected static bool TryDamagePlayer(Collider2D collider, float damage, GameObject attacker, BossPatternKind kind)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            if (player.TakeDamage(damage, attacker))
            {
                SoulEnemySfx.PatternHit(kind);
            }

            return true;
        }
    }
}
