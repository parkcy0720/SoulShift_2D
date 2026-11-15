using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 모듈 패턴이 탄을 쏠 때 쓰는 공용 발사 컴포넌트(#355 감시안 소환, #357 유도탄 살포가 공유, 제안, 팀 합의 대기).
    /// 기존 EnemyProjectile2D(직선 탄)를 수정하지 않고 그대로 쓴다. 발사한 탄을 목록으로 추적해 ClearAll에서 지운다
    /// (모듈 Cancel이 부른다: 보스 사망·새 런·게임 오버·비활성). 보스가 먼저 파괴돼도 새 런에는 탄 자신이 사라지도록 EnemyProjectileRunResetCleanup을 붙인다.
    /// 피해는 PlayerStateController.TakeDamage 경로로만 주며(영혼·무적 판정은 그쪽), 플레이어에게 닿으면 피해가 무시돼도 탄은 사라진다(기존 방사형과 같은 규칙).
    /// 유도 탄(#357)은 EnemyProjectile2D를 고치지 않고 새 투사체 클래스를 만든 뒤 이 컴포넌트에 발사 메서드를 더하는 방식을 권장한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossProjectileLauncher : MonoBehaviour
    {
        [SerializeField, Tooltip("발사할 투사체 프리팹(EnemyProjectile.prefab). 비우면 발사하지 않는다.")] private EnemyProjectile2D projectilePrefab;

        private readonly List<EnemyProjectile2D> projectiles = new List<EnemyProjectile2D>(16);
        private readonly List<BossHomingProjectile> homingProjectiles = new List<BossHomingProjectile>(8);
        private MapBounds mapBounds;
        private bool mapBoundsSearched;

        /// <summary>지금 살아 있는 탄 수(테스트·표시용).</summary>
        public int Count
        {
            get
            {
                projectiles.RemoveAll(p => p == null);
                return projectiles.Count + HomingCount;
            }
        }

        /// <summary>지금 살아 있는 유도탄 수(테스트·표시용). Count에 포함된다.</summary>
        public int HomingCount
        {
            get
            {
                homingProjectiles.RemoveAll(p => p == null);
                return homingProjectiles.Count;
            }
        }

        public bool HasPrefab => projectilePrefab != null;

        /// <summary>
        /// origin에서 direction으로 직선 탄을 쏜다. 프리팹이 없거나 방향·속도·수명이 잘못되면 false(아무것도 만들지 않는다).
        /// damage는 호출한 쪽이 계산해 넘긴다(host.ScaledDamage).
        /// </summary>
        public bool Fire(Vector2 origin, Vector2 direction, float speed, float lifetime, float hitRadius, float damage, Transform launcher)
        {
            if (projectilePrefab == null)
            {
                return false;
            }

            // 공격자는 발사 시점의 보스 오브젝트로 고정한다(콜백에서 늦게 읽지 않는다, #381).
            GameObject attacker = launcher != null ? launcher.gameObject : null;
            ResolveMapBounds();
            var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.gameObject.AddComponent<EnemyProjectileRunResetCleanup>();
            if (gameObject.scene.IsValid() && projectile.gameObject.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
            }

            if (mapBounds != null)
            {
                projectile.SetBounds(mapBounds.PlayableArea);
            }

            if (!projectile.Launch(direction, speed, lifetime, hitRadius, collider => TryDamagePlayer(collider, damage, attacker), launcher))
            {
                Destroy(projectile.gameObject);
                return false;
            }

            projectiles.RemoveAll(p => p == null);
            projectiles.Add(projectile);
            return true;
        }

        /// <summary>
        /// origin에서 direction으로 시작해 target을 느리게 쫓는 유도탄(#357)을 쏜다. 기존 투사체 프리팹은 겉모습으로만 쓰고
        /// (EnemyProjectile2D는 Launch하지 않으므로 움직이지 않는다) 움직임은 BossHomingProjectile이 맡는다.
        /// 프리팹이 없거나 값이 잘못되면 false(아무것도 만들지 않는다). 맵 경계(PlayableArea)에 닿으면 사라지고 장애물은 통과한다.
        /// </summary>
        public bool FireHoming(Vector2 origin, Vector2 direction, float speed, float lifetime, float hitRadius, float damage,
            float turnSpeedDegrees, Transform target, Transform launcher)
        {
            if (projectilePrefab == null)
            {
                return false;
            }

            GameObject attacker = launcher != null ? launcher.gameObject : null;
            ResolveMapBounds();
            var instance = Instantiate(projectilePrefab, origin, Quaternion.identity);
            var homing = instance.gameObject.AddComponent<BossHomingProjectile>();
            instance.gameObject.AddComponent<EnemyProjectileRunResetCleanup>();
            if (gameObject.scene.IsValid() && instance.gameObject.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance.gameObject, gameObject.scene);
            }

            if (mapBounds != null)
            {
                homing.SetBounds(mapBounds.PlayableArea);
            }

            if (!homing.Launch(direction, speed, lifetime, hitRadius, turnSpeedDegrees, target, collider => TryDamagePlayer(collider, damage, attacker), launcher))
            {
                Destroy(instance.gameObject);
                return false;
            }

            homingProjectiles.RemoveAll(p => p == null);
            homingProjectiles.Add(homing);
            return true;
        }

        /// <summary>쏜 탄을 모두 지운다.</summary>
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
            for (int i = 0; i < homingProjectiles.Count; i++)
            {
                if (homingProjectiles[i] != null)
                {
                    homingProjectiles[i].gameObject.SetActive(false);
                    Destroy(homingProjectiles[i].gameObject);
                }
            }

            homingProjectiles.Clear();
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

        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }
    }
}
