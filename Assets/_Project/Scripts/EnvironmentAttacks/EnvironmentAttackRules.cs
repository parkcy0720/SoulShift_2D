using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using UnityEngine;

namespace SoulShift.EnvironmentAttacks
{
    /// <summary>
    /// 일회용 환경 공격(#423)의 순수 규칙: 보유 상한, 대상 필터, 가장 가까운 적 방향, 종류별 범위 배치.
    /// 범위 모양·충돌 판정은 보스 환경 공격(<see cref="BossHazardShape"/>, <see cref="BossHazardMath"/>)을 그대로 재사용한다.
    /// </summary>
    public static class EnvironmentAttackRules
    {
        /// <summary>환경 공격 종류 수(화로 불꽃·감시 광선·영혼 균열).</summary>
        public const int KindCount = 3;

        /// <summary>종류당 최대 보유 수(AD-Q19).</summary>
        public const int MaxHoldPerKind = 5;

        /// <summary>화로 불꽃 기준 예고 시간(초). 실제 값은 EnvironmentAttackSpec(Inspector).</summary>
        public const float DefaultTelegraphSeconds = 1f;

        public static bool IsValidKind(EnvironmentAttackKind kind) => (int)kind >= 0 && (int)kind < KindCount;

        /// <summary>피해를 받을 수 있는 대상인지. 죽은 대상과 정신 지배로 아군이 된 잡몹은 제외(일반 적 4종·잡몹·보스는 포함). 플레이어는 EnemyHealth가 없어 대상 목록에 들어오지 않는다.</summary>
        public static bool IsEligibleTarget(bool alive, bool isAlly) => alive && !isAlly;

        /// <summary>정사영 카메라가 보여주는 월드 영역. 정사영이 아니거나 크기가 0이면 false(읽기 전용).</summary>
        public static bool TryGetVisibleArea(Camera camera, out Rect area)
        {
            area = default;
            if (camera == null || !camera.orthographic) return false;
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            if (!(width > 0f) || !(height > 0f) || float.IsInfinity(width) || float.IsInfinity(height)) return false;
            var center = camera.transform.position;
            area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            return true;
        }

        /// <summary>origin에서 가장 가까운 위치를 향한 단위 방향. 비었으면 false. 거리가 0이면 +X.</summary>
        public static bool TryNearestDirection(Vector2 origin, IReadOnlyList<Vector2> targets, out Vector2 direction)
        {
            direction = Vector2.right;
            if (targets == null || targets.Count == 0) return false;
            var best = 0;
            var bestSqr = float.MaxValue;
            for (var i = 0; i < targets.Count; i++)
            {
                var sqr = (targets[i] - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = i;
                }
            }

            var offset = targets[best] - origin;
            direction = offset.sqrMagnitude < 0.0001f ? Vector2.right : offset.normalized;
            return true;
        }

        /// <summary>direction을 degrees도 돌린 단위 방향.</summary>
        public static Vector2 Rotate(Vector2 direction, float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos).normalized;
        }

        /// <summary>
        /// 종류별 범위를 만든다(예고 순간 한 번, 이후 고정). 적이 없으면 false.
        /// 화로 불꽃: 화면 안 적 위치를 돌아가며 중심으로 삼아 원 count개(보스 BuildCircle 재사용, 화면 안으로 당김).
        /// 감시 광선: 적 높이를 돌아가며 가로 띠 count줄(보스 BuildBand 재사용, 화면 너비까지).
        /// 영혼 균열: origin에서 가장 가까운 적 방향을 가운데로 count갈래 직선 균열(갈래 사이 spreadDegrees). 화면 경계로 줄이지 않는다.
        /// random01은 0 이상 1 이하 주입 난수다.
        /// </summary>
        public static bool TryBuildShapes(EnvironmentAttackKind kind, EnvironmentAttackSpec spec, Vector2 origin, Rect visibleArea,
            IReadOnlyList<Vector2> enemyPositions, Func<float> random01, List<BossHazardShape> result)
        {
            if (result == null) return false;
            result.Clear();
            if (spec == null || !spec.IsValid || random01 == null || enemyPositions == null || enemyPositions.Count == 0 || !IsValidKind(kind)) return false;

            var n = enemyPositions.Count;
            switch (kind)
            {
                case EnvironmentAttackKind.SoulRift:
                {
                    TryNearestDirection(origin, enemyPositions, out var forward);
                    for (var i = 0; i < spec.Count; i++)
                    {
                        var angle = (i - (spec.Count - 1) * 0.5f) * spec.SpreadDegrees;
                        var direction = Rotate(forward, angle);
                        var center = origin + direction * (spec.Length * 0.5f);
                        result.Add(new BossHazardShape(BossHazardKind.Rift, center, direction, 0f, spec.Length, spec.Width));
                    }

                    return true;
                }
                case EnvironmentAttackKind.WatcherBeam:
                {
                    var start = PickStart(n, random01);
                    for (var i = 0; i < spec.Count; i++)
                    {
                        var enemy = enemyPositions[(start + i) % n];
                        var scatter = new Vector2(0f, random01() * 2f - 1f);
                        result.Add(BossHazardMath.BuildBand(visibleArea, new Vector2(visibleArea.center.x, enemy.y), scatter, spec.ScatterRadius, spec.Width, spec.Length));
                    }

                    return true;
                }
                default:
                {
                    var start = PickStart(n, random01);
                    for (var i = 0; i < spec.Count; i++)
                    {
                        var enemy = enemyPositions[(start + i) % n];
                        var angle = random01() * Mathf.PI * 2f;
                        var distance = Mathf.Sqrt(Mathf.Clamp01(random01()));
                        var scatter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                        result.Add(BossHazardMath.BuildCircle(visibleArea, enemy, scatter, spec.ScatterRadius, spec.Radius));
                    }

                    return true;
                }
            }
        }

        private static int PickStart(int count, Func<float> random01) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(random01()) * count), 0, count - 1);
    }
}
