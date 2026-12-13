using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Emits evenly spaced radial daggers. Damage and growth come from the owned skill level.</summary>
    [DisallowMultipleComponent]
    public sealed class FanDaggersSkill : AutoSkillBehaviour
    {
        [Header("기획 미정: 임시 연출·이동 설정")]
        [SerializeField, Min(0.01f), Tooltip("임시값: 비수 초당 이동 거리. 최종 속도는 밸런스 확인 후 합의합니다.")]
        private float projectileSpeed = 8f;
        [SerializeField, Tooltip("임시값: 첫 비수 방향(도). 나머지는 360도를 균등하게 나눕니다.")]
        private float orientationDegrees;
        [SerializeField] private Sprite projectileSprite;
        [SerializeField] private Color projectileColor = new Color(0.65f, 0.95f, 1f, 1f);
        [SerializeField, Min(0f), Tooltip("임시 연출값: 이미지 지름(유닛). 0이면 충돌 폭과 같습니다. 피해 판정에는 영향이 없습니다.")]
        private float projectileVisualSize;
        [SerializeField] private int sortingOrder = 10;

        private SkillProjectileRunner runner;
        private Transform runnerOwner;
        private int runnerLayers;

        public int ActiveCount => runner?.ActiveCount ?? 0;
        public bool TryGetPosition(int index, out Vector2 position)
        {
            position = default;
            if (runner == null || index < 0 || index >= runner.ActiveCount) return false;
            position = runner.GetPosition(index);
            return true;
        }

        public Vector2 GetPosition(int index) => TryGetPosition(index, out var position)
            ? position : throw new ArgumentOutOfRangeException(nameof(index), "No active projectile at this index.");

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "range", out var range) || range <= 0f
                || !TryRead(level, "width", out var width) || width <= 0f
                || !TryRead(level, "count", out var rawCount) || !PositiveInteger(rawCount, out var count)
                || !TryRead(level, "pierce", out var rawPierce) || !PositiveInteger(rawPierce, out var pierce)
                || !Finite(projectileSpeed) || projectileSpeed <= 0f || !Finite(orientationDegrees)) return;

            EnsureRunner();
            var version = RuntimeVersion;
            var origin = (Vector2)Source.transform.position;
            for (var i = 0; i < count && CanContinueCast(version); i++)
            {
                var radians = (orientationDegrees + 360f * i / count) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                ReportSound(origin);
                runner.Launch(origin, direction, damage, projectileSpeed, range, width, pierce);
            }
        }

        protected override void AdvanceEffects(float deltaTime) => runner?.Step(deltaTime);
        protected override void ClearEffects() => runner?.Clear();

        protected override void OnDestroy()
        {
            base.OnDestroy();
            runner?.Dispose();
            runner = null;
        }

        private void EnsureRunner()
        {
            if (runner != null && runnerOwner == Source.transform && runnerLayers == TargetLayers.value) return;
            runner?.Dispose();
            runnerOwner = Source.transform;
            runnerLayers = TargetLayers.value;
            runner = new SkillProjectileRunner(runnerOwner, TargetLayers, projectileSprite,
                projectileColor, sortingOrder, CanContinueEffects, projectileVisualSize, p => ReportSound(p, true));
        }

        private static bool PositiveInteger(float value, out int integer)
        {
            integer = Mathf.RoundToInt(value);
            return integer > 0 && Mathf.Approximately(integer, value);
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
