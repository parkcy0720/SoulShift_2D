using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 처치 보상을 처치 즉시 지급한다(드롭 아님, 사용자 결정). BossDirector.BossDefeated(index, coin, hp)를 구독해
    /// 코인은 CoinWallet.TryAdd로, HP는 IBossRewardHealReceiver로 요청한다. 영혼 상태와 상관없이 지급한다.
    /// HP 회복은 현재 최대 HP를 넘지 않게 자른다(임시, TBD). 최종 보스는 보상 값이 0이라 지급하지 않고 클리어된다.
    /// 인스턴스당 1회는 BossDirector가 보장하지만, 같은 런에서 같은 보스 번호가 다시 와도 한 번만 지급하게 방어한다(새 런에서 초기화).
    /// HP 회복 수신기가 없으면(플레이어에 공개 회복 API가 아직 없다) 경고를 한 번 남기고 HP는 건너뛰며 코인은 지급한다.
    /// 씬 수정 없이 연결한다: BossDirector가 있는 씬이 로드되면 이 컴포넌트가 하나 자동으로 만들어진다(이미 있으면 만들지 않는다).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossRewardGranter : MonoBehaviour
    {
        [SerializeField] private BossDirector director;
        [SerializeField] private CoinWallet wallet;
        [SerializeField, Tooltip("비우면 IBossRewardHealReceiver를 구현한 컴포넌트를 처음 필요할 때 찾는다.")]
        private MonoBehaviour healReceiver;

        private readonly HashSet<int> granted = new HashSet<int>();
        private GameFlow subscribedFlow;
        private BossDirector subscribedDirector;
        private bool warnedNoReceiver;

        /// <summary>마지막 HP 회복 요청을 수신기가 받아들였는지(없으면 null). 점검용.</summary>
        public bool? LastHealAccepted { get; private set; }

        /// <summary>이번 런에서 지급한 보스 번호들(테스트·점검용).</summary>
        public IReadOnlyCollection<int> GrantedIndices => granted;

        public void Configure(BossDirector bossDirector, CoinWallet coinWallet, IBossRewardHealReceiver receiver)
        {
            Unsubscribe();
            director = bossDirector;
            wallet = coinWallet;
            healReceiver = receiver as MonoBehaviour;
            explicitReceiver = receiver;
            if (isActiveAndEnabled) Subscribe();
        }

        private IBossRewardHealReceiver explicitReceiver;

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe(); // GameFlow가 더 늦게 Awake된 Scene 대응

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (director == null) director = FindFirstObjectByType<BossDirector>();
            if (director != null && subscribedDirector != director)
            {
                if (subscribedDirector != null) subscribedDirector.BossDefeated -= OnBossDefeated;
                subscribedDirector = director;
                subscribedDirector.BossDefeated += OnBossDefeated;
            }

            var flow = GameFlow.Instance;
            if (flow != null && flow != subscribedFlow)
            {
                if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = flow;
                subscribedFlow.RunResetRequested += OnRunResetRequested;
            }
        }

        private void Unsubscribe()
        {
            if (subscribedDirector != null) subscribedDirector.BossDefeated -= OnBossDefeated;
            subscribedDirector = null;
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = null;
        }

        private void OnRunResetRequested()
        {
            granted.Clear();
            warnedNoReceiver = false;
            LastHealAccepted = null;
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp)
        {
            if (!granted.Add(index)) return;

            var coins = BossRewardMath.CoinAmount(rewardCoin);
            if (coins > 0)
            {
                if (wallet == null) wallet = ResolveWallet();
                if (wallet == null) Debug.LogWarning("[BossRewardGranter] CoinWallet이 없어 보스 코인 보상을 지급하지 못했습니다.", this);
                // 거절돼도(int 한계 등) 재시도하지 않고 경고만 남긴다. 성공하면 지갑이 HUD 갱신 이벤트를 낸다(C 확인).
                else if (!wallet.TryAdd(coins)) Debug.LogWarning($"[BossRewardGranter] 보스 {index} 코인 {coins} 지급이 거절됐습니다(재시도하지 않음).", this);
            }

            if (rewardHp <= 0) return;

            var receiver = ResolveReceiver();
            if (receiver == null)
            {
                if (!warnedNoReceiver)
                {
                    warnedNoReceiver = true;
                    Debug.LogWarning("[BossRewardGranter] HP 회복 수신기(IBossRewardHealReceiver)가 없어 보스 HP 보상을 건너뜁니다. 코인은 지급했습니다(플레이어 HP 회복 API는 A 후속).", this);
                }

                return;
            }

            var heal = BossRewardMath.HealAmount(receiver.CurrentHp, receiver.MaxHp, rewardHp);
            // 거절(false)은 오류가 아니다. 경고 없이 결과만 기록하고 보류·재지급하지 않는다(임시, TBD).
            if (heal > 0f) LastHealAccepted = receiver.Heal(heal);
        }

        // HUD·DropCollector·RunInventoryReset이 쓰는 런 지갑은 Player 오브젝트의 CoinWallet 하나다(Main 씬에 1개). 새 지갑을 만들지 않는다.
        private static CoinWallet ResolveWallet()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            var fromPlayer = player != null ? player.GetComponent<CoinWallet>() : null;
            return fromPlayer != null ? fromPlayer : FindFirstObjectByType<CoinWallet>();
        }

        private IBossRewardHealReceiver ResolveReceiver()
        {
            if (explicitReceiver != null && (!(explicitReceiver is UnityEngine.Object o) || o != null)) return explicitReceiver;

            if (healReceiver is IBossRewardHealReceiver set && healReceiver != null) return set;

            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour is IBossRewardHealReceiver found && behaviour.isActiveAndEnabled)
                {
                    healReceiver = behaviour;
                    return found;
                }
            }

            return null;
        }

        // ---- 씬 수정 없는 자동 연결 ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureForScene();

        /// <summary>BossDirector마다 이 컴포넌트가 하나씩 있게 한다(없을 때만 만든다).</summary>
        public static void EnsureForScene()
        {
            var directors = FindObjectsByType<BossDirector>(FindObjectsSortMode.None);
            if (directors.Length == 0) return;

            var existing = FindObjectsByType<BossRewardGranter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var found in directors)
            {
                var has = false;
                foreach (var granter in existing)
                {
                    if (granter.director == found || granter.subscribedDirector == found) { has = true; break; }
                }

                if (has) continue;

                var go = new GameObject("BossRewardGranter");
                go.SetActive(false);
                go.AddComponent<BossRewardGranter>().director = found;
                go.SetActive(true);
            }
        }
    }
}
