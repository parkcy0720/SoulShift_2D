using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체 종류별 빙의 스택을 기록하고 스택 보너스(최대 HP·공격력 배율)를 알려 준다(#424, 기획서 §18.3).
    /// 성공한 빙의마다 새로 빙의한 육체 종류에 +1(영혼→육체·육체→육체 모두). 부활권 복귀는 PossessionSystem을 거치지 않으므로 세지 않는다.
    /// 30스택 이후에는 집계를 멈추고, 새 런에서 0으로 초기화한다. 값은 이 컴포넌트가 관리하고 HUD(#425)는 읽기만 한다.
    /// 공격력은 이 컴포넌트가 전투에 적용하지 않는다(적용 방식은 B 확인 대기, #621). 전투(B)가 <see cref="GetAttackMultiplier"/>를 읽어 곱한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PossessionStacks : MonoBehaviour
    {
        [Header("기획서 §18.3 확정값 (플레이테스트 후 조정)")]
        [Tooltip("몇 스택마다 보너스 단계가 오르는지. 기획서 기준 10.")]
        [SerializeField, Min(1)] private int stepSize = PossessionStackRules.DefaultStep;

        [Tooltip("집계 상한. 이 값에 도달하면 더 세지 않는다. 2026-11-27 회의 기준 30(#621).")]
        [SerializeField, Min(1)] private int maxStacks = PossessionStackRules.DefaultMaxStacks;

        [Tooltip("단계마다 더해지는 비율(0.1 = 기본값의 10%, #621). 최대 HP와 공격력에 각각 적용한다.")]
        [SerializeField, Min(0f)] private float bonusRatePerTier = PossessionStackRules.DefaultBonusRate;

        // 육체 종류는 BodyDefinition.Id(knight, mage, assassin, golem)로 구분한다.
        private readonly Dictionary<string, int> stacks = new Dictionary<string, int>(4);
        private PlayerStateController player;

        /// <summary>한 번의 빙의 기록 결과. 취소(Undo)와 알림(Announce)에 그대로 넘긴다.</summary>
        public readonly struct Record
        {
            public readonly BodyDefinition Body;
            public readonly int PreviousStacks;
            public readonly int NewStacks;

            /// <summary>이번 빙의로 10·20·30 중 하나에 새로 도달했는지.</summary>
            public readonly bool ReachedNewTier;

            public readonly int Tier;

            public Record(BodyDefinition body, int previousStacks, int newStacks, bool reachedNewTier, int tier)
            {
                Body = body;
                PreviousStacks = previousStacks;
                NewStacks = newStacks;
                ReachedNewTier = reachedNewTier;
                Tier = tier;
            }

            /// <summary>스택이 실제로 늘었는지. 30스택 이후에는 false다.</summary>
            public bool Changed => NewStacks != PreviousStacks;
        }

        /// <summary>스택이 바뀐 뒤 한 번 호출된다. 인자는 육체와 새 스택. HUD(#425)가 쓴다.</summary>
        public event Action<BodyDefinition, int> StackChanged;

        /// <summary>임계 단계(10·20·30)에 도달한 빙의에서 한 번 호출된다. 인자는 육체와 단계(1~3). 레벨업 이펙트·사운드(#426·#427)가 쓴다.</summary>
        public event Action<BodyDefinition, int> TierReached;

        /// <summary>
        /// 임계 도달을 화면·소리로 보여 줄 때가 되면 호출된다. 빙의 연출(영혼 이동·몸 일어나기)과 그 뒤 능력 선택 화면이 끝난 뒤에,
        /// 정지가 없으면 <see cref="TierReached"/> 직후 몇 프레임 뒤에 한 번 호출된다. 레벨업·뾰로롱 이펙트와 소리가 이 이벤트를 쓴다.
        /// </summary>
        public event Action<BodyDefinition, int> TierPresented;

        /// <summary>
        /// 상한(30스택)에 도달한 육체를 입은 채 빙의 연출·능력 선택·정지가 모두 끝나면 한 번 호출된다. 이 순간부터 <see cref="IsSkinRevealed"/>가 true가 되고
        /// 스킨 외형을 쓴다. 호출 시점에는 아직 원래 외형이 그려져 있어서, 듣는 쪽이 바뀌기 직전 모습을 붙잡아 전환 연출을 만들 수 있다.
        /// </summary>
        public event Action<BodyDefinition> SkinRevealed;

        /// <summary>새 런에서 스택을 모두 0으로 되돌린 뒤 호출된다.</summary>
        public event Action Reset;

        public int StepSize => stepSize;
        public int MaxStacks => maxStacks;
        public float BonusRatePerTier => bonusRatePerTier;

        // 임계 도달 표시(이펙트·소리)는 빙의 연출(영혼 이동·몸 일어나기)과 그 뒤의 능력 선택이 모두 끝난 뒤에 보여 준다.
        // 선택 화면은 연출이 끝난 직후 열리므로, 정지가 아니게 된 뒤에도 몇 프레임 더 기다려 화면이 열리는지 본다.
        private const int SettleFrames = 3;

        private PossessionEffect possessionEffect;
        private BodyDefinition pendingBody;
        private int pendingTier;
        private int settleFramesLeft;

        // 30스택 스킨은 도달하자마자 바뀌지 않고, 그 육체를 입은 채 연출·선택이 끝난 뒤 한 번에 드러난다(전환 연출을 위해).
        private readonly HashSet<string> skinPending = new HashSet<string>();
        private readonly HashSet<string> skinRevealed = new HashSet<string>();
        private int skinSettleFramesLeft = SettleFrames;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            TryGetComponent(out possessionEffect);
        }

        private void OnDestroy() => ClearPending();

        /// <summary>해당 육체 종류의 30스택 스킨이 드러났는지. 30스택에 도달해도 그 육체를 입고 연출이 끝나기 전까지는 false다.</summary>
        public bool IsSkinRevealed(string bodyId) => !string.IsNullOrEmpty(bodyId) && skinRevealed.Contains(bodyId);

        private void UpdateSkinReveal()
        {
            if (skinPending.Count == 0) return;
            if (player == null || player.Form != PlayerForm.Body || player.CurrentBody == null) return;
            var body = player.CurrentBody;
            if (!skinPending.Contains(body.Id)) return;

            // 빙의 연출 중이거나 정지(능력 선택·메뉴·상점 등) 중이면 계속 기다린다.
            if ((possessionEffect != null && possessionEffect.IsPlaying) || PlayerPauseRule.IsPlayerControlLocked())
            {
                skinSettleFramesLeft = SettleFrames;
                return;
            }

            if (--skinSettleFramesLeft > 0) return;

            skinSettleFramesLeft = SettleFrames;
            skinPending.Remove(body.Id);
            skinRevealed.Add(body.Id);
            SkinRevealed?.Invoke(body);
        }

        private void Update()
        {
            UpdateSkinReveal();
            if (pendingBody == null) return;

            // 빙의 연출 중이거나 정지(능력 선택·메뉴·상점 등) 중이면 계속 기다린다.
            if ((possessionEffect != null && possessionEffect.IsPlaying) || PlayerPauseRule.IsPlayerControlLocked())
            {
                settleFramesLeft = SettleFrames;
                return;
            }

            if (--settleFramesLeft > 0) return;

            var body = pendingBody;
            var tier = pendingTier;
            ClearPending();
            TierPresented?.Invoke(body, tier);
        }

        private void PresentTier(BodyDefinition body, int tier)
        {
            // 새 단계가 이미 대기 중인 단계를 덮는다(연속 빙의로 단계가 두 번 오르는 경우는 없지만 안전하게).
            pendingBody = body;
            pendingTier = tier;
            settleFramesLeft = SettleFrames;
        }

        private void ClearPending() => pendingBody = null;

        /// <summary>해당 육체 종류의 현재 스택. 빙의한 적 없으면 0.</summary>
        public int GetStacks(BodyDefinition body)
        {
            return body != null ? GetStacks(body.Id) : 0;
        }

        /// <summary>육체 종류 ID(knight, mage, assassin, golem)로 현재 스택을 읽는다. ID가 비어 있거나 기록이 없으면 0. HUD(#425)가 쓴다.</summary>
        public int GetStacks(string bodyId)
        {
            return !string.IsNullOrEmpty(bodyId) && stacks.TryGetValue(bodyId, out var count) ? count : 0;
        }

        /// <summary>해당 육체 종류가 도달한 보너스 단계(0~5).</summary>
        public int GetTier(BodyDefinition body) => PossessionStackRules.Tier(GetStacks(body), stepSize, maxStacks);

        /// <summary>스택이 반영된 최대 HP(정수 반올림). 상점 가산(#419)은 호출하는 쪽에서 더한다.</summary>
        public float GetMaxHp(BodyDefinition body)
        {
            if (body == null) return 0f;
            return PossessionStackRules.ScaledMaxHp(body.MaxHp, GetStacks(body), stepSize, maxStacks, bonusRatePerTier);
        }

        /// <summary>해당 육체의 기본 공격력에 곱할 배율(30스택 1.3). 전투(B)가 기본 공격 피해에 곱한다.</summary>
        public float GetAttackMultiplier(BodyDefinition body)
        {
            return body == null ? 1f : PossessionStackRules.Multiplier(GetStacks(body), stepSize, maxStacks, bonusRatePerTier);
        }

        /// <summary>스택이 반영된 기본 공격력(소수 유지).</summary>
        public float GetAttackDamage(BodyDefinition body)
        {
            if (body == null) return 0f;
            return PossessionStackRules.ScaledAttack(body.AttackDamage, GetStacks(body), stepSize, maxStacks, bonusRatePerTier);
        }

        /// <summary>현재 빙의 중인 육체의 공격력 배율. 영혼이면 1.</summary>
        public float CurrentAttackMultiplier
        {
            get
            {
                if (player == null) player = GetComponent<PlayerStateController>();
                return player != null ? GetAttackMultiplier(player.CurrentBody) : 1f;
            }
        }

        /// <summary>
        /// 빙의 성공을 기록한다. 새 육체의 HP를 초기화하기 전에 호출해야 임계 도달 빙의가 보너스 반영 HP로 시작한다(§18.6).
        /// 이벤트는 보내지 않는다. 육체 전환이 성공한 뒤 <see cref="Announce"/>를, 실패하면 <see cref="Undo"/>를 호출한다.
        /// </summary>
        public Record RecordPossession(BodyDefinition body)
        {
            // ID가 없는 육체(데이터 누락·시험용)도 빙의는 그대로 진행하고, 스택 집계만 건너뛴다.
            if (body == null || string.IsNullOrEmpty(body.Id)) return default;

            var previous = GetStacks(body);
            var next = Mathf.Min(previous + 1, maxStacks); // 상한 이후에는 집계를 멈춘다.
            stacks[body.Id] = next;

            var reached = PossessionStackRules.ReachedNewTier(previous, next, stepSize, maxStacks);
            return new Record(body, previous, next, reached, PossessionStackRules.Tier(next, stepSize, maxStacks));
        }

        /// <summary>육체 전환이 실패했을 때 방금 기록을 되돌린다.</summary>
        public void Undo(Record record)
        {
            if (record.Body == null || string.IsNullOrEmpty(record.Body.Id) || !record.Changed) return;
            stacks[record.Body.Id] = record.PreviousStacks;
        }

        /// <summary>육체 전환이 성공한 뒤 스택 변화와 임계 도달을 알린다. 임계 도달 빙의 1회당 TierReached는 한 번이다.</summary>
        public void Announce(Record record)
        {
            if (record.Body == null || !record.Changed) return;

            StackChanged?.Invoke(record.Body, record.NewStacks);
            if (record.NewStacks >= maxStacks && !skinRevealed.Contains(record.Body.Id)) skinPending.Add(record.Body.Id);
            if (record.ReachedNewTier)
            {
                TierReached?.Invoke(record.Body, record.Tier);
                PresentTier(record.Body, record.Tier);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// QA용 개발자 창(#393)에서 해당 육체 종류의 스택을 amount만큼 올린다. 상한(30)에서 멈추고, 이미 상한이면 false.
        /// 실제 빙의와 같은 알림(StackChanged·TierReached)을 보내 HUD·이펙트가 그대로 반응한다.
        /// 최대 HP 보너스는 실제 규칙처럼 다음 빙의 때 반영된다. 에디터·개발 빌드 전용이며 릴리스 빌드에는 컴파일되지 않는다.
        /// </summary>
        public bool TryAddStacksForTesting(BodyDefinition body, int amount)
        {
            if (body == null || string.IsNullOrEmpty(body.Id) || amount <= 0) return false;

            var previous = GetStacks(body);
            var next = Mathf.Min(previous + amount, maxStacks);
            if (next == previous) return false;

            stacks[body.Id] = next;
            var reached = PossessionStackRules.ReachedNewTier(previous, next, stepSize, maxStacks);
            Announce(new Record(body, previous, next, reached, PossessionStackRules.Tier(next, stepSize, maxStacks)));
            return true;
        }
#endif

        /// <summary>새 런에서 4종 스택을 모두 0으로 되돌린다.</summary>
        public void ResetForNewRun()
        {
            stacks.Clear();
            ClearPending();
            skinPending.Clear();
            skinRevealed.Clear();
            skinSettleFramesLeft = SettleFrames;
            Reset?.Invoke();
        }
    }
}
