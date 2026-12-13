using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #293 전장의 포효. 주기마다 지속시간 동안 플레이어 기본 공격 피해를 (1 + attack_bonus)배로 올린다.
    /// 배율은 Source.TrySetOwnerAttackMultiplier로 요청하고, 실제 곱셈은 B의 PlayerAutoAttackController가 한다.
    /// 기본 공격에만 적용되며 스킬 피해는 바뀌지 않는다(B #323 계약).
    /// 버프는 항상 하나이며 다시 발동하면 지속시간과 레벨 수치를 갱신한다(중첩·영구 누적 없음).
    /// 영혼 상태에서도 버프는 발동·유지되며 배율만 1로 읽힌다(2026-11-10 사용자 결정, 회복 장막과 같은 방식).
    /// 종료·스킬 상실·새 런·비활성화·파괴 때 배율을 즉시 1로 되돌린다. 적 시전자는 발동하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KnightBattleRoarSkill : AutoSkillBehaviour
    {
        private const float ExpireEpsilon = 0.0001f;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite auraSprite;
        [SerializeField] private Color auraColor = new Color(1f, 0.55f, 0.2f, 0.45f);
        [SerializeField, Min(0f)] private float auraDiameter = 2f;

        private Buff buff;

        public bool HasActiveBuff => buff != null;
        public float BuffRemaining => buff != null ? buff.Remaining : 0f;
        /// <summary>Requested multiplier (1 + attack_bonus). The player's soul form still reads 1 from the source.</summary>
        public float BuffMultiplier => buff != null ? buff.Multiplier : 1f;
        public GameObject AuraVisual => buff != null ? buff.Visual : null;

        protected override bool RequiresDamage => false;

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "duration", out var duration) || !Positive(duration)
                || !TryRead(level, "attack_bonus", out var bonus) || !Positive(bonus)) return;
            var multiplier = 1f + bonus;
            if (!Source.TrySetOwnerAttackMultiplier(this, multiplier)) return;
            if (buff == null) buff = new Buff();
            buff.Remaining = duration;
            buff.Multiplier = multiplier;
            if (buff.Visual == null) buff.Visual = CreateAura();
            Follow();
            ReportSound(Source.transform.position);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (buff == null) return;
            buff.Remaining = Mathf.Max(0f, buff.Remaining - deltaTime);
            if (buff.Remaining <= ExpireEpsilon)
            {
                ClearEffects();
                return;
            }
            Follow();
        }

        protected override void ClearEffects()
        {
            // Always release: a source swap or partial cast must not leave a permanent bonus behind.
            if (Source != null) Source.TrySetOwnerAttackMultiplier(this, 1f);
            if (buff == null) return;
            RemoveVisual(buff.Visual);
            buff = null;
        }

        private void Follow()
        {
            if (buff == null || buff.Visual == null || Source == null) return;
            var p = Source.transform.position;
            buff.Visual.transform.position = new Vector3(p.x, p.y, buff.Visual.transform.position.z);
        }

        private GameObject CreateAura()
        {
            if (auraSprite == null || Source == null || !Positive(auraDiameter)) return null;
            var owner = Source.transform;
            var obj = new GameObject("Skill Battle Roar");
            if (owner.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            obj.transform.position = owner.position;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = auraSprite;
            renderer.color = auraColor;
            renderer.sortingOrder = 10;
            var size = auraSprite.bounds.size;
            obj.transform.localScale = new Vector3(size.x > 0f ? auraDiameter / size.x : 1f,
                size.y > 0f ? auraDiameter / size.y : 1f, 1f);
            return obj;
        }

        private static void RemoveVisual(GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private sealed class Buff
        {
            public float Remaining, Multiplier;
            public GameObject Visual;
        }
    }
}
