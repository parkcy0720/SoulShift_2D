using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 나선형 탄막(#360)이 쓰는 작은 발사 컴포넌트. 기존 방사형(BossPatternController.FireRadial)과 같은 방식으로
    /// EnemyProjectile2D를 쏘고(수정하지 않는다), 쏜 탄을 목록으로 추적해 ClearAll에서 한꺼번에 지운다.
    /// 탄은 EnemyProjectileRunResetCleanup도 달아 발사자가 먼저 파괴돼도 새 런 시작에 사라진다.
    /// 이름 메모: 감찰관 세션(#354·#355)이 BossProjectileLauncher를 따로 만든다. 겹치지 않도록 다른 이름으로 만들었고,
    /// 나중에 통합 세션이 둘을 합친다.
    /// 판정: 탄이 닿은 대상이 플레이어면 PlayerStateController.TakeDamage를 한 번 부르고 탄이 사라진다(영혼·무적은 TakeDamage가 처리).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossSpiralProjectileFirer : MonoBehaviour
    {
        [Header("나선 탄 (임시값, TBD, #360)")]
        [SerializeField, Tooltip("적 투사체 프리팹(EnemyProjectile2D). 비우면 쏘지 않는다.")] private EnemyProjectile2D projectilePrefab;
        [SerializeField, Min(0.01f)] private float speed = 6f;
        [SerializeField, Min(0.01f)] private float lifetime = 3.5f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.2f;

        private readonly List<EnemyProjectile2D> projectiles = new List<EnemyProjectile2D>(64);
        private MapBounds mapBounds;

        /// <summary>지금 살아 있는 이 컴포넌트의 탄 수(테스트·표시용).</summary>
        public int AliveCount
        {
            get
            {
                projectiles.RemoveAll(p => p == null);
                return projectiles.Count;
            }
        }

        /// <summary>지금까지 쏜 탄의 총 수(ClearAll로 초기화되지 않는다, 테스트·표시용).</summary>
        public int TotalFired { get; private set; }

        public float Speed => speed;
        public float Lifetime => lifetime;

        /// <summary>패턴 시작 때 맵 경계를 찾는다(탄이 PlayableArea 경계에서 사라지게 한다). 없으면 수명으로만 사라진다.</summary>
        public void ResolveBounds()
        {
            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<MapBounds>();
            }
        }

        /// <summary>origin에서 direction으로 탄 하나를 쏜다. 프리팹이 없거나 발사 설정이 거부되면 false.</summary>
        public bool Fire(Vector2 origin, Vector2 direction, float damage, Transform owner)
        {
            if (projectilePrefab == null)
            {
                return false;
            }

            // 발사 시점에 attacker를 지역 변수로 잡는다(콜백에서 gameObject를 읽으면 보스 파괴 뒤 MissingReferenceException).
            var attacker = gameObject;
            var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.gameObject.AddComponent<EnemyProjectileRunResetCleanup>();
            if (mapBounds != null)
            {
                projectile.SetBounds(mapBounds.PlayableArea);
            }

            if (!projectile.Launch(direction, speed, lifetime, hitRadius, collider => TryDamagePlayer(collider, damage, attacker), owner))
            {
                Destroy(projectile.gameObject);
                return false;
            }

            projectiles.Add(projectile);
            TotalFired++;
            return true;
        }

        /// <summary>쏜 탄을 모두 지운다(취소·사망·새 런·게임 오버).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < projectiles.Count; i++)
            {
                if (projectiles[i] != null)
                {
                    projectiles[i].gameObject.SetActive(false);
                    Destroy(projectiles[i].gameObject);
                }
            }

            projectiles.Clear();
        }

        private void OnDestroy()
        {
            ClearAll();
        }

        private static bool TryDamagePlayer(Collider2D collider, float damage, GameObject attacker)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            player.TakeDamage(damage, attacker);
            return true;
        }
    }
}
