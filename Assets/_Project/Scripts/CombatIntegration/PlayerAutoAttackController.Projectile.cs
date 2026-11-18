using System;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 마법사 기본 공격: 사거리 안 살아 있는 적 중 무작위 1명에게 투사체를 쏜다.
    /// 투사체 이동·명중·풀링은 <see cref="PlayerProjectileLauncher"/>가 맡는다.
    /// </summary>
    public sealed partial class PlayerAutoAttackController
    {
        [SerializeField] private PlayerProjectileLauncher projectileLauncher;

        private Func<int, int> projectileTargetPicker = PickRandomIndex;
        private bool missingLauncherLogged;

        /// <summary>
        /// 무작위 대상 선택을 바꾼다. 후보 수를 받아 0 이상 후보 수 미만의 번호를 돌려준다.
        /// 테스트에서 선택을 고정할 때 쓰며, null이면 기본 무작위로 돌아간다.
        /// </summary>
        public void SetProjectileTargetPicker(Func<int, int> picker)
        {
            projectileTargetPicker = picker ?? PickRandomIndex;
        }

        private static int PickRandomIndex(int count) => UnityEngine.Random.Range(0, count);

        private bool TryRandomProjectile(BodyDefinition body, bool aimed = false)
        {
            if (!ResolveProjectileLauncher())
            {
                return false;
            }

            var origin = (Vector2)transform.position;
            Vector2 direction;
            if (aimed)
            {
                // 마우스 조준: 적이 없어도 커서 방향(TryAttack이 LastAttackDirection에 넣어 둠)으로 쏜다.
                direction = LastAttackDirection;
            }
            else
            {
                CollectCandidates(body.AttackRange);
                if (candidates.Count == 0)
                {
                    return false;
                }

                int index = Mathf.Clamp(projectileTargetPicker(candidates.Count), 0, candidates.Count - 1);
                var offset = candidates[index].Position - origin;
                direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.down;
            }

            // 사거리(BodyDefinition.AttackRange)만큼만 날아가고 명중하지 않으면 그 자리에서 사라진다.
            if (!projectileLauncher.Launch(origin, direction, new DamageInfo(ResolveAttackDamage(body.AttackDamage), gameObject), body.AttackRange))
            {
                return false;
            }

            LastAttackDirection = direction;
            nextAttackAt = Time.time + body.AttackIntervalSeconds;
            AttackPerformed?.Invoke(new PlayerBasicAttackInfo(body, LastAttackDirection, 0));
            return true;
        }

        private bool ResolveProjectileLauncher()
        {
            if (projectileLauncher == null)
            {
                projectileLauncher = GetComponent<PlayerProjectileLauncher>();
            }

            if (projectileLauncher == null && !missingLauncherLogged)
            {
                missingLauncherLogged = true;
                Debug.LogWarning("[PlayerAutoAttack] 투사체 공격 육체지만 PlayerProjectileLauncher가 없어 발사하지 않습니다.", this);
            }

            return projectileLauncher != null;
        }

        /// <summary>
        /// 암살자 표창(#260): 사거리 안 가장 가까운 적 1명 방향으로 투사체 1발을 던진다. 피해는 Min(기본 공격 피해, 영혼 기본 공격 피해)이고
        /// 사거리·쿨다운은 암살자 기존 값, 속도·수명·판정은 공용 발사기 값이다. 1발 1명 명중 후 소멸한다(관통 없음).
        /// </summary>
        private bool TryThrowShuriken(BodyDefinition body, bool aimed = false)
        {
            var origin = (Vector2)transform.position;
            if (!aimed)
            {
                CollectCandidates(body.AttackRange);
                if (candidates.Count == 0)
                {
                    return false;
                }

                AimAtNearestCandidate(origin);
            }
            // 상한과 스택 배율의 순서는 정책이 정한다(기본: 상한 먼저). 스택은 여기서 곱했으므로 ResolveAttackDamage에서는 빼고 modifier만 곱한다.
            var damage = StackAttackRules.ShurikenDamage(body.AttackDamage, shurikenDamageLimit,
                applyPossessionStackMultiplier ? ResolveStackMultiplier() : 1f, shurikenStackPolicy);
            if (!projectileLauncher.LaunchShuriken(origin, LastAttackDirection, new DamageInfo(ResolveAttackDamage(damage, false), gameObject), body.AttackRange))
            {
                return false;
            }

            nextAttackAt = Time.time + body.AttackIntervalSeconds;
            AttackPerformed?.Invoke(new PlayerBasicAttackInfo(body, LastAttackDirection, 0));
            return true;
        }
    }
}
