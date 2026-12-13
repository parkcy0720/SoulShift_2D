using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>
    /// C-owned bridge: reads A/D state without managing HP, pause or inventory.
    /// Also B's <see cref="IPlayerAttackModifier"/> on the Player root (#293): B's PlayerAutoAttackController
    /// reads the product of active skill multipliers every basic attack. Soul form always reads 1.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerAutoSkillSource : AutoSkillSource, IPlayerAttackModifier
    {
        [SerializeField] private GameFlow gameFlow;
        [Tooltip("비우면 같은 Scene에서 찾는다. D 소유 이동 가능 영역을 읽기만 한다.")]
        [SerializeField] private MapBounds mapBounds;
        [SerializeField, Range(0f, 0.9f), Tooltip("현재 육체와 같은 계열 스킬의 쿨타임 감소율. 초기값 0.1(#557, 시험값).")]
        private float sameBodyCooldownReduction = 0.1f;
        private PlayerStateController player;
        private GameFlow subscribedFlow;
        private bool mapBoundsSearched;
        private int mapBoundsSceneHandle = -1;
        private readonly List<AttackBonus> attackBonuses = new List<AttackBonus>(2);

        public override bool CanSimulate => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f && !player.IsGameOverRequested && !player.IsAttackSuspended && !player.IsPossessionAnimating
            && !player.IsSoulTimeExpired
            && (player.Form == PlayerForm.Soul || (player.CurrentBody != null && player.CurrentHp > 0f));

        public override MonoBehaviour ResolveLeapReceiver() => SkillLeapAdapter.Resolve(this);

        public override SoulShift.Combat.IPlayerDamageFilterHost DamageFilterHost => player;

        public override SoulShift.Combat.IPlayerDamageNotifier DamageNotifier => player;

        public override object OwnerBodyToken => player != null ? player.CurrentBody : null;

        /// <summary>Forward to A's existing Heal. A rejects soul/pause/game over/full HP and caps at max HP.</summary>
        public override bool TryHealOwner(float amount) => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && player.Heal(amount);

        /// <summary>D의 카메라가 보여주는 월드 영역(정사영 카메라만). 읽기 전용이다.</summary>
        public override bool TryGetVisibleArea(out Rect area)
        {
            area = default;
            var view = Camera.main;
            if (view == null || !view.orthographic) return false;
            var height = view.orthographicSize * 2f;
            var width = height * view.aspect;
            var center = view.transform.position;
            area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            return width > 0f && height > 0f;
        }

        /// <summary>B의 아군 전환 면역(보스·일반 적 4종)을 읽어 잡몹만 허용한다. 읽기만 하고 B 코드는 바꾸지 않는다.</summary>
        public override bool CanMindControl(Component target)
        {
            if (target == null) return false;
            var status = target.GetComponentInParent<EnemyStatusEffects>();
            return status != null && !status.ImmuneToAllyConversion;
        }

        /// <summary>One value per effect owner: re-casting replaces it, 1 or less removes it. Invalid input is rejected.</summary>
        public override bool TrySetOwnerAttackMultiplier(Object effectOwner, float multiplier)
        {
            if (effectOwner == null || float.IsNaN(multiplier) || float.IsInfinity(multiplier)) return false;
            for (var i = attackBonuses.Count - 1; i >= 0; i--)
            {
                if (attackBonuses[i].Owner != effectOwner) continue;
                attackBonuses.RemoveAt(i);
            }
            if (multiplier > 1f) attackBonuses.Add(new AttackBonus(effectOwner, multiplier));
            return true;
        }

        /// <summary>B reads this every basic attack. Destroyed owners are ignored; soul form has no bonus.</summary>
        public float AttackMultiplier
        {
            get
            {
                if (player == null || player.Form == PlayerForm.Soul) return 1f;
                var result = 1f;
                for (var i = attackBonuses.Count - 1; i >= 0; i--)
                {
                    if (attackBonuses[i].Owner == null)
                    {
                        attackBonuses.RemoveAt(i);
                        continue;
                    }
                    result *= attackBonuses[i].Multiplier;
                }
                return result;
            }
        }

        /// <summary>공격 스킬 피해도 기본 공격과 같은 배율을 받는다(01 §16). 영혼 상태는 1.</summary>
        public override float OwnerSkillDamageMultiplier => AttackMultiplier;

        /// <summary>
        /// #557: 현재 육체의 후보 목록(선택 세션과 같은 카탈로그)에 든 스킬은 쿨타임이 감소한다.
        /// 영혼 상태이거나 카탈로그·육체를 알 수 없으면 1이다. 다른 감소 효과는 이 값에 곱연산으로 겹친다:
        /// 기본 × 0.9 × (1 − 다른 감소율).
        /// </summary>
        public override float GetSkillCooldownMultiplier(SkillDefinition definition)
        {
            if (definition == null || player == null || player.Form == PlayerForm.Soul || player.CurrentBody == null)
                return 1f;
            var selection = GetComponent<PlayerSkillSelectionBinding>();
            if (selection == null || selection.Catalog == null) return 1f;
            if (selection.Catalog.GetCandidates(player.CurrentBody.Id, out var candidates) != SkillCandidateLookupResult.Success)
                return 1f;
            foreach (var candidate in candidates)
                if (candidate != null && string.Equals(candidate.Id, definition.Id, System.StringComparison.Ordinal))
                    return 1f - sameBodyCooldownReduction;
            return 1f;
        }

        /// <summary>A의 PlayerMovement 배율 요청과 PlayerCollisionByForm 적 통과 요청(#364)으로 전달한다.</summary>
        public override bool TryBeginPhaseDash(object owner, float speedMultiplier)
        {
            if (!isActiveAndEnabled || owner == null || player == null || !player.isActiveAndEnabled) return false;
            var movement = GetComponent<PlayerMovement>();
            var collision = GetComponent<PlayerCollisionByForm>();
            if (movement == null || collision == null || !movement.isActiveAndEnabled) return false;
            if (!movement.SetSkillSpeedMultiplier(owner, speedMultiplier)) return false;
            collision.RequestEnemyPass(owner);
            PlayerShadowDashVisual.Begin(gameObject, owner);
            return true;
        }

        public override void EndPhaseDash(object owner)
        {
            var movement = GetComponent<PlayerMovement>();
            var collision = GetComponent<PlayerCollisionByForm>();
            if (movement != null) movement.ClearSkillSpeedMultiplier(owner);
            if (collision != null) collision.ReleaseEnemyPass(owner);
            PlayerShadowDashVisual.End(gameObject, owner);
        }

        /// <summary>현재 육체 이동 속도 × 배율로 A의 PlayerMovement 구르기(#364)를 요청한다.</summary>
        public override bool TryBeginRoll(object owner, float speedMultiplier)
        {
            if (!isActiveAndEnabled || owner == null || player == null || !player.isActiveAndEnabled
                || float.IsNaN(speedMultiplier) || speedMultiplier <= 0f) return false;
            var movement = GetComponent<PlayerMovement>();
            if (movement == null || !movement.isActiveAndEnabled) return false;
            return movement.BeginRoll(owner, movement.MoveSpeed * speedMultiplier, movement.FacingDirection);
        }

        public override void EndRoll(object owner)
        {
            var movement = GetComponent<PlayerMovement>();
            if (movement != null) movement.EndRoll(owner);
        }

        private void OnFormChanged(PlayerForm _) => RaiseOwnerFormChanged();

        private void OnDisable()
        {
            if (player != null) player.FormChanged -= OnFormChanged;
        }

        public override bool TryGetPlayableArea(out Rect area)
        {
            var sceneHandle = gameObject.scene.handle;
            if (mapBoundsSceneHandle != sceneHandle)
            {
                mapBoundsSceneHandle = sceneHandle;
                mapBoundsSearched = false;
                if (mapBounds != null && mapBounds.gameObject.scene != gameObject.scene) mapBounds = null;
            }
            if (mapBounds == null && !mapBoundsSearched)
            {
                mapBoundsSearched = true;
                foreach (var candidate in FindObjectsByType<MapBounds>(FindObjectsSortMode.None))
                {
                    if (candidate.gameObject.scene != gameObject.scene) continue;
                    mapBounds = candidate;
                    break;
                }
            }
            area = mapBounds != null ? mapBounds.PlayableArea : default;
            return mapBounds != null;
        }

        /// <summary>Call after adding/replacing a map at runtime; new runs also invalidate misses.</summary>
        public void RefreshMapBounds() => mapBoundsSearched = false;

        private void ResetForNewRun()
        {
            RefreshMapBounds();
            RequestReset();
            // Skills clear their own bonus on reset; drop any left by a broken observer as well.
            attackBonuses.Clear();
        }

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            Bind();
        }

        private void Start() => Bind();
        private void OnEnable()
        {
            Bind();
            if (player == null) player = GetComponent<PlayerStateController>();
            if (player != null) { player.FormChanged -= OnFormChanged; player.FormChanged += OnFormChanged; }
        }

        /// <summary>D may wire the flow explicitly without touching A/D code.</summary>
        public void Configure(GameFlow flow)
        {
            Unbind();
            ResetForNewRun();
            gameFlow = flow;
            player = GetComponent<PlayerStateController>();
            Bind();
        }

        private void Bind()
        {
            if (subscribedFlow == gameFlow) return;
            Unbind();
            if (gameFlow == null) return;
            subscribedFlow = gameFlow;
            subscribedFlow.RunResetRequested += ResetForNewRun;
        }

        // Keep the new-run subscription while disabled so no previous-run timer survives.
        private void OnDestroy() => Unbind();

        private readonly struct AttackBonus
        {
            public readonly Object Owner;
            public readonly float Multiplier;
            public AttackBonus(Object owner, float multiplier)
            {
                Owner = owner;
                Multiplier = multiplier;
            }
        }

        private void Unbind()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= ResetForNewRun;
            subscribedFlow = null;
        }
    }
}
