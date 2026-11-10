using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Player;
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
        private PlayerStateController player;
        private GameFlow subscribedFlow;
        private bool mapBoundsSearched;
        private int mapBoundsSceneHandle = -1;
        private readonly List<AttackBonus> attackBonuses = new List<AttackBonus>(2);

        public override bool CanSimulate => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f && !player.IsGameOverRequested && !player.IsAttackSuspended
            && !player.IsSoulTimeExpired
            && (player.Form == PlayerForm.Soul || (player.CurrentBody != null && player.CurrentHp > 0f));

        public override MonoBehaviour ResolveLeapReceiver() => SkillLeapAdapter.Resolve(this);

        /// <summary>Forward to A's existing Heal. A rejects soul/pause/game over/full HP and caps at max HP.</summary>
        public override bool TryHealOwner(float amount) => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && player.Heal(amount);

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
        private void OnEnable() => Bind();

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
