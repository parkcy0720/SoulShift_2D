#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    public sealed class SpyHealReceiver : MonoBehaviour, IBossRewardHealReceiver
    {
        public float Current = 50f;
        public float Max = 100f;
        public readonly List<float> Heals = new List<float>();
        public float CurrentHp => Current;
        public float MaxHp => Max;
        public bool Accept = true;
        public bool Heal(float amount)
        {
            Heals.Add(amount);
            if (!Accept) return false;
            Current = Mathf.Min(Max, Current + amount);
            return true;
        }
    }

    /// <summary>실제 Boss_Mid1·Mid2·Final 정의·프리팹과 실제 BossDirector로 처치 즉시 보상 지급을 확인한다(Core 타입은 리플렉션).</summary>
    public sealed class BossRewardPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float TimeScale = 600f; // 보스 시각 300/600/900초 → 0.5/1/1.5초

        private readonly List<Object> created = new List<Object>();
        private readonly Dictionary<int, GameObject> bosses = new Dictionary<int, GameObject>();
        private Component flow;
        private Component clock;
        private Component directorComponent;
        private IBossDirector director;
        private CoinWallet wallet;
        private SpyHealReceiver spy;
        private Component granter;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            bosses.Clear();
            spy = null;
            granter = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var e in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(e.gameObject);
            foreach (var g in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g != null && g.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(g.gameObject);
            }

            Time.timeScale = 1f;
        }

        private GameObject Make(string name, bool inactive = true)
        {
            var go = new GameObject(name + " (test)");
            if (inactive) go.SetActive(false);
            created.Add(go);
            return go;
        }

        private void Build(bool withReceiver = true, bool withGranter = true)
        {
            var flowObject = Make("GameFlow");
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            SetField(flow, "logTransitions", false);
            flowObject.SetActive(true);

            var clockObject = Make("RunClock");
            clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            SetField(clock, "gameFlow", flow);
            SetField(clock, "debugTimeScale", TimeScale);
            clockObject.SetActive(true);

            var defs = new List<BossDefinition>();
            foreach (var n in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                var def = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + n + ".asset");
                Assert.IsNotNull(def, n);
                defs.Add(def);
            }

            var directorObject = Make("BossDirector");
            directorComponent = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            SetField(directorComponent, "gameFlow", flow);
            SetField(directorComponent, "runClock", clock);
            SetField(directorComponent, "bosses", defs.ToArray());
            directorObject.SetActive(true);
            director = (IBossDirector)directorComponent;
            director.BossSpawned += (i, go) => bosses[i] = go;

            wallet = Make("Wallet", false).AddComponent<CoinWallet>();

            if (withReceiver)
            {
                spy = Make("Heal", false).AddComponent<SpyHealReceiver>();
            }

            if (withGranter)
            {
                var granterObject = Make("Granter");
                granter = granterObject.AddComponent(CoreType("SoulShift.Bosses.BossRewardGranter"));
                granter.GetType().GetMethod("Configure").Invoke(granter, new object[] { directorComponent, wallet, spy });
                granterObject.SetActive(true);
            }

            Assert.IsTrue((bool)flow.GetType().GetMethod("StartGame").Invoke(flow, null));
        }

        private IEnumerator WaitSpawn(int index)
        {
            float end = Time.realtimeSinceStartup + 6f;
            while (!bosses.ContainsKey(index))
            {
                Assert.Less(Time.realtimeSinceStartup, end, "보스 " + index + " 생성 대기 시간 초과");
                yield return null;
            }
        }

        // 보스는 생성 직후 등장 연출(#237) 동안 무적이므로, 보상 로직을 보는 이 테스트들은 등장 연출을 건너뛰고 처치한다.
        private void Kill(int index)
        {
            var entrance = bosses[index].GetComponent("BossEntrance");
            entrance?.GetType().GetMethod("Skip").Invoke(entrance, null);
            bosses[index].GetComponent<EnemyLifecycle2D>().ApplyDamage(1000000f);
        }

        [UnityTest]
        public IEnumerator Mid1_GrantsCoin50_AndHealRequest30()
        {
            Build();
            spy.Current = 50f; spy.Max = 100f;
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;

            Assert.AreEqual(50, wallet.Balance);
            Assert.AreEqual(new[] { 30f }, spy.Heals.ToArray());
        }

        [UnityTest]
        public IEnumerator Mid2_GrantsCoin100_AndHealClampedToMaxHp()
        {
            Build();
            spy.Current = 90f; spy.Max = 100f;
            yield return WaitSpawn(1);
            Kill(1);
            yield return null;

            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(new[] { 10f }, spy.Heals.ToArray(), "보상 50이지만 최대 HP까지 10만 회복한다");
        }

        [UnityTest]
        public IEnumerator Mid2_FullHealth_NoHealRequest_ButCoinGranted()
        {
            Build();
            spy.Current = 100f; spy.Max = 100f;
            yield return WaitSpawn(1);
            Kill(1);
            yield return null;

            Assert.AreEqual(100, wallet.Balance);
            Assert.IsEmpty(spy.Heals);
        }

        [UnityTest]
        public IEnumerator SoulState_StillGrantsCoin_NoHeal()
        {
            Build();
            spy.Current = 0f; spy.Max = 0f; // 영혼 상태: 몸이 없어 최대 HP 0
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;

            Assert.AreEqual(50, wallet.Balance, "영혼 상태여도 코인은 지급한다");
            Assert.IsEmpty(spy.Heals);
        }

        [UnityTest]
        public IEnumerator Mid1_RewardIsGrantedAtDeathMoment_NotDelayedByDeathPresentation_AndOnlyOnce()
        {
            Build();
            spy.Current = 50f; spy.Max = 100f;
            yield return WaitSpawn(0);
            var boss = bosses[0];
            Kill(0);
            yield return null;
            // 사망 연출(약 1.7초) 동안 본체는 남아 있지만 보상(BossDefeated)은 처치 순간 그대로 지급된다.
            Assert.IsTrue(boss != null, "사망 연출 동안 본체가 남아 있다");
            Assert.AreEqual(50, wallet.Balance, "코인은 처치 즉시");
            Assert.AreEqual(new[] { 30f }, spy.Heals.ToArray(), "HP 회복 요청도 처치 즉시 한 번");

            // 연출이 끝나 본체가 정리된 뒤에도 다시 지급되지 않는다.
            float end = Time.realtimeSinceStartup + 4f;
            while (boss != null && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(boss == null, "연출 뒤 본체 정리");
            Assert.AreEqual(50, wallet.Balance);
            Assert.AreEqual(1, spy.Heals.Count);
        }

        [UnityTest]
        public IEnumerator FinalBoss_NoReward_AndClears()
        {
            Build();
            yield return WaitSpawn(2);
            Kill(2);
            yield return null;

            Assert.AreEqual(0, wallet.Balance);
            Assert.IsEmpty(spy.Heals);
            // 클리어 알림은 사망 연출이 끝난 뒤(약 1.7초)에 간다(#237).
            Assert.AreEqual("Play", flow.GetType().GetProperty("State").GetValue(flow).ToString(), "사망 연출 중에는 아직 클리어가 아니다");
            float end = Time.realtimeSinceStartup + 4f;
            while (flow.GetType().GetProperty("State").GetValue(flow).ToString() != "Clear" && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual("Clear", flow.GetType().GetProperty("State").GetValue(flow).ToString());
        }

        [UnityTest]
        public IEnumerator DuplicateEvent_GrantsOnce()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;

            var field = directorComponent.GetType().GetField("BossDefeated", Any);
            var handler = (Action<int, int, int>)field.GetValue(directorComponent);
            handler(0, 50, 30);
            handler(0, 50, 30);

            Assert.AreEqual(50, wallet.Balance, "같은 보스 이벤트가 또 와도 한 번만 지급한다");
            Assert.AreEqual(1, spy.Heals.Count);
        }

        [UnityTest]
        public IEnumerator NewRun_ResetsGrantState_AndLeavesNoDuplicateSubscription()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            Assert.AreEqual(50, wallet.Balance);

            flow.GetType().GetMethod("GameOver").Invoke(flow, null);
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);
            wallet.ResetForNewRun();
            spy.Heals.Clear();
            bosses.Clear();
            var granted = (IReadOnlyCollection<int>)granter.GetType().GetProperty("GrantedIndices").GetValue(granter);
            Assert.IsEmpty(granted, "새 런에는 지급 기록이 비어 있다");

            yield return WaitSpawn(0);
            Kill(0);
            yield return null;

            Assert.AreEqual(50, wallet.Balance, "새 런에서 다시 1회 지급(이전 구독이 겹쳐 두 번 지급되지 않는다)");
            Assert.AreEqual(1, spy.Heals.Count);
        }

        [UnityTest]
        public IEnumerator Destroyed_Granter_Stops_Granting()
        {
            Build();
            yield return WaitSpawn(0);
            Object.DestroyImmediate(granter.gameObject);
            Kill(0);
            yield return null;

            Assert.AreEqual(0, wallet.Balance, "구독이 해제돼 지급하지 않는다");
        }

        [UnityTest]
        public IEnumerator NoHealReceiver_WarnsOnce_StillGrantsCoin()
        {
            Build(withReceiver: false);
            yield return WaitSpawn(0);
            yield return WaitSpawn(1);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("HP 회복 수신기"));
            Kill(0);
            yield return null;
            Kill(1);
            yield return null;

            Assert.AreEqual(150, wallet.Balance, "수신기가 없어도 코인은 지급한다");
            // 두 번째 보스에서 경고가 또 나오면 처리되지 않은 경고로 테스트가 실패한다.
        }

        [UnityTest]
        public IEnumerator RejectedTryAdd_WarnsOnly_NoRetry_NoThrow()
        {
            Build();
            Assert.IsTrue(wallet.TryAdd(int.MaxValue - 10));
            var changes = 0;
            wallet.Changed += () => changes++;
            yield return WaitSpawn(0);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("지급이 거절"));
            Kill(0);
            yield return null;
            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(int.MaxValue - 10, wallet.Balance, "거절되면 잔액이 그대로다");
            Assert.AreEqual(0, changes, "재시도하지 않는다");
            Assert.AreEqual(1, spy.Heals.Count, "코인 거절이 HP 회복을 막지 않는다");
        }

        [UnityTest]
        public IEnumerator RejectedHeal_IsNotAnError_NoWarning_NoRetry_CoinStillGranted()
        {
            Build();
            spy.Accept = false; // A의 Heal이 일시정지·게임 오버 등으로 거절(false)하는 경우
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(50, wallet.Balance);
            Assert.AreEqual(1, spy.Heals.Count, "한 번만 요청하고 재시도하지 않는다");
            var accepted = (bool?)granter.GetType().GetProperty("LastHealAccepted").GetValue(granter);
            Assert.AreEqual(false, accepted, "거절 결과만 기록한다(경고 없음: 경고가 있으면 이 테스트가 실패한다)");
        }

        [UnityTest]
        public IEnumerator Wallet_IsResolvedFromPlayerObject_TheSameOneHudUses()
        {
            Build(withGranter: false);
            var player = Make("Player", false);
            player.tag = "Player";
            var playerWallet = player.AddComponent<CoinWallet>();
            var granterObject = Make("Granter");
            granter = granterObject.AddComponent(CoreType("SoulShift.Bosses.BossRewardGranter"));
            granter.GetType().GetMethod("Configure").Invoke(granter, new object[] { directorComponent, null, spy });
            granterObject.SetActive(true);

            yield return WaitSpawn(0);
            Kill(0);
            yield return null;

            Assert.AreEqual(50, playerWallet.Balance, "Player의 지갑(HUD·드롭이 쓰는 인스턴스)에 지급한다");
            Assert.AreEqual(0, wallet.Balance, "다른 지갑에는 지급하지 않는다");
        }

        [UnityTest]
        public IEnumerator Bootstrap_CreatesOneGranterPerDirector_NoDuplicates()
        {
            Build(withGranter: false);
            var ensure = CoreType("SoulShift.Bosses.BossRewardGranter").GetMethod("EnsureForScene");
            ensure.Invoke(null, null);
            ensure.Invoke(null, null);
            yield return null;

            var count = 0;
            foreach (var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m.GetType().Name == "BossRewardGranter") count++;
            }

            Assert.AreEqual(1, count);

            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            Assert.AreEqual(50, wallet.Balance, "자동 생성된 연결로 지급된다(씬 수정 없음)");
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static void SetField(object target, string field, object value)
        {
            var type = target.GetType();
            while (type != null)
            {
                var info = type.GetField(field, Any | BindingFlags.DeclaredOnly);
                if (info != null) { info.SetValue(target, value); return; }
                type = type.BaseType;
            }

            Assert.Fail(target.GetType().Name + "." + field + " 필드가 없다.");
        }
    }
}
#endif
