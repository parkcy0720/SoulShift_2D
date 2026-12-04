#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    /// <summary>#420 상점 부활권: 영혼 30초 만료 분기. 플레이어 프리팹과 실제 GameFlow·ShopInventory로 확인한다.</summary>
    public sealed class ShopRevivalPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string BossScene = "Assets/Scenes/Test/BossArrivalTest.unity";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject player, flow, shopObject, view;
        private ShopInventory shop;
        private CoinWallet wallet;
        private Scene bossScene;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            flow = new GameObject("Revival Test Flow");
            Call(flow.AddComponent(GameType("SoulShift.Core.GameFlow")), "StartGame");
            shopObject = new GameObject("Revival Test Shop");
            wallet = shopObject.AddComponent<CoinWallet>();
            shop = shopObject.AddComponent<ShopInventory>();
            shop.Bind(wallet);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in new[] { view, player, shopObject, flow }) if (o != null) Object.DestroyImmediate(o);
            Time.timeScale = priorScale;
        }

        [UnityTearDown]
        public IEnumerator UnloadBossScene()
        {
            if (bossScene.isLoaded) yield return SceneManager.UnloadSceneAsync(bossScene);
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour != null && behaviour.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(behaviour.gameObject);
            }
        }

        private void SpawnPlayer()
        {
            var setup = new GameObject("Revival Test Setup");
            setup.SetActive(false);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            var binding = player.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding"));
            var catalog = AssetDatabase.LoadMainAssetAtPath(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/BodySkillCandidates_All.asset");
            binding.GetType().GetField("catalog", Private).SetValue(binding, catalog);
            player.transform.position = new Vector3(50f, 50f);
            player.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            view = new GameObject("Revival Test Camera") { tag = "MainCamera" };
            view.transform.position = player.transform.position + Vector3.back * 10f;
            view.AddComponent<Camera>().orthographic = true;
        }

        private void BuyTickets(int count)
        {
            wallet.TryAdd(1000 * count);
            for (var i = 0; i < count; i++) Assert.That(shop.TryPurchase(ShopProductIds.ResurrectionTicket), Is.EqualTo(ShopPurchaseResult.Success));
        }

        private Component State => player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
        private object Flow => flow.GetComponent(GameType("SoulShift.Core.GameFlow"));
        private string FlowState => Property(Flow, "State").ToString();
        private static void ExpireSoulTimer(Component state) => state.GetType().GetField("soulTimeRemaining", Private).SetValue(state, 0.05f);

        // 한 번 빙의했다가 자발 이탈해 영혼이 된 상태(스킬 1개 상실은 다른 시스템 소관).
        private IEnumerator BecomeSoulAfterBody(string bodyName)
        {
            Assert.That(Call(State, "EnterBody", Body(bodyName)), Is.True);
            yield return null;
            Assert.That(Call(State, "LeaveBody", Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary")), Is.True);
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That(Property(State, "LastBody"), Is.SameAs(Body(bodyName)), "영혼이 돼도 마지막 육체 기록은 남는다.");
        }

        [UnityTest]
        public IEnumerator ExpiryWithTicketAndLastBodyReturnsToThatBodyAtFullHpAndCollapseWithoutStackOrSelection()
        {
            SpawnPlayer();
            BuyTickets(2);
            yield return BecomeSoulAfterBody("Mage");
            var stacks = player.GetComponent(GameType("SoulShift.Player.PossessionStacks"));
            var binding = player.GetComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding"));
            var mage = Body("Mage");
            var before = StacksOf(stacks, mage);
            var effect = player.GetComponent(GameType("SoulShift.Player.PossessionEffect"));
            var animated = (bool)Call(effect, "WillPlayFor", mage);

            ExpireSoulTimer(State);
            var deadline = Time.realtimeSinceStartup + 3f;
            while (Property(State, "Form").ToString() != "Body" && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Body"));
            Assert.That(Property(State, "CurrentBody"), Is.SameAs(mage), "마지막 빙의 육체로 복귀한다.");
            Assert.That((float)Property(State, "CurrentHp"), Is.EqualTo((float)Property(State, "MaxHp")), "체력 최대.");
            var collapse = player.GetComponent(GameType("SoulShift.Player.CollapseSystem"));
            Assert.That((float)Property(collapse, "Value"), Is.GreaterThan(99f), "붕괴 최대.");
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1), "부활권은 1개만 소비한다.");
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False);
            Assert.That(FlowState, Is.EqualTo("Play"));
            Assert.That(StacksOf(stacks, mage), Is.EqualTo(before), "복귀는 빙의 스택에 집계하지 않는다.");
            if (animated) Assert.That((bool)Property(effect, "IsPlaying"), Is.True, "복귀 연출은 기존 빙의 연출을 쓴다.");
            yield return new WaitForSeconds(0.3f);
            Assert.That(Property(Property(binding, "Session"), "State").ToString(), Is.EqualTo("Idle"), "복귀 뒤 스킬 선택창은 없다.");
        }

        [UnityTest]
        public IEnumerator ExpiryWithTicketButNoPossessionHistoryExtendsSoulByThirtySeconds()
        {
            SpawnPlayer();
            BuyTickets(1);
            Assert.That(Property(State, "LastBody"), Is.Null);
            ExpireSoulTimer(State);
            yield return WaitUntilExpiryHandled();

            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That(shop.ResurrectionTickets, Is.Zero, "연장에도 부활권 1개를 쓴다.");
            Assert.That((float)Property(State, "SoulTimeRemaining"), Is.InRange(28f, 30.01f));
            Assert.That((bool)Property(State, "IsSoulTimeExpired"), Is.False);
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False);
            Assert.That(FlowState, Is.EqualTo("Play"));
        }

        [UnityTest]
        public IEnumerator ExpiryWithoutTicketIsGameOverAsBefore()
        {
            SpawnPlayer();
            yield return BecomeSoulAfterBody("Warrior");
            ExpireSoulTimer(State);
            yield return WaitUntilExpiryHandled();
            yield return WaitUntilGameOver();

            Assert.That((bool)Property(State, "IsSoulTimeExpired"), Is.True);
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True);
            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
        }

        // BodyDissolved(육체 소멸) 횟수와 마지막 사유를 센다. C의 스킬 상실이 이 이벤트 1회당 1개를 잃는다.
        private sealed class DissolveCounter
        {
            public int Count;
            public string LastReason;
            public void On(object body, object reason) { Count++; LastReason = reason.ToString(); }
        }

        private static DissolveCounter CountDissolves(Component state)
        {
            var counter = new DissolveCounter();
            var ev = state.GetType().GetEvent("BodyDissolved");
            var parameters = ev.EventHandlerType.GetMethod("Invoke").GetParameters()
                .Select(p => System.Linq.Expressions.Expression.Parameter(p.ParameterType)).ToArray();
            var call = System.Linq.Expressions.Expression.Call(
                System.Linq.Expressions.Expression.Constant(counter), typeof(DissolveCounter).GetMethod("On"),
                parameters.Select(p => (System.Linq.Expressions.Expression)System.Linq.Expressions.Expression.Convert(p, typeof(object))));
            ev.AddEventHandler(state, System.Linq.Expressions.Expression.Lambda(ev.EventHandlerType, call, parameters).Compile());
            return counter;
        }

        [UnityTest]
        public IEnumerator BodyHpZeroReturnsToSoulAndKeepsTickets()
        {
            SpawnPlayer();
            BuyTickets(1);
            Assert.That(Call(State, "EnterBody", Body("Warrior")), Is.True);
            yield return null;
            var dissolves = CountDissolves(State);
            Assert.That(Call(State, "TakeDamage", 100000f, null), Is.True);
            yield return null;

            Assert.That(dissolves.Count, Is.EqualTo(1), "HP 0 복귀는 육체 소멸 알림이 한 번이라 스킬 상실도 한 번이다.");
            Assert.That(dissolves.LastReason, Is.EqualTo("Death"));

            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False, "HP 0은 게임 오버가 아니라 영혼 복귀다(#620).");
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That((float)Property(State, "SoulTimeRemaining"), Is.EqualTo((float)Property(State, "SoulTimeLimit")).Within(0.5f), "영혼 시간은 새로 시작한다.");
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1), "육체 HP 0에는 부활권을 쓰지 않는다.");
        }

        [UnityTest]
        public IEnumerator BodyCollapseZeroReturnsToSoulAndKeepsTickets()
        {
            SpawnPlayer();
            BuyTickets(1);
            Assert.That(Call(State, "EnterBody", Body("Warrior")), Is.True);
            yield return null;
            var dissolves = CountDissolves(State);
            Assert.That(Call(State, "LeaveBody", Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Collapse")), Is.True);
            yield return null;

            Assert.That(dissolves.Count, Is.EqualTo(1));
            Assert.That(dissolves.LastReason, Is.EqualTo("Collapse"));
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False);
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1), "육체 붕괴 0에는 부활권을 쓰지 않는다. 부활권은 영혼 상태의 시간(영혼 붕괴)이 0이 될 때만 쓴다.");
        }

        [UnityTest]
        public IEnumerator MidBossTimeLimitIsGameOverAndKeepsTickets()
        {
            BuyTickets(1);
            Object.DestroyImmediate(flow); // 씬의 GameFlow와 Instance가 겹치지 않게 한다.
            flow = null;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(BossScene, new LoadSceneParameters(LoadSceneMode.Additive));
            bossScene = SceneManager.GetSceneByPath(BossScene);
            var arrival = bossScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "BossArrivalSequence");
            var sceneFlow = (Component)Field(arrival, "flow");
            var clock = (Behaviour)Field(arrival, "clock");
            var collapse = (Behaviour)Field(arrival, "collapse");
            var sceneState = collapse.GetComponents<MonoBehaviour>().First(c => c != null && c.GetType().Name == "PlayerStateController");
            ((float[])Field(clock, "bossTimes"))[0] = .3f;
            arrival.GetType().GetField("fightSeconds", Private).SetValue(arrival, 1f);
            Assert.That(Call(sceneFlow, "StartGame"), Is.True);

            var deadline = Time.realtimeSinceStartup + 20f;
            while (Property(sceneFlow, "State").ToString() != "GameOver" && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.That(Property(sceneFlow, "State").ToString(), Is.EqualTo("GameOver"), "중간 보스 제한 시간이 끝나면 게임 오버다.");
            Assert.That((float)Property(sceneState, "SoulTimeRemaining"), Is.GreaterThan(1f), "영혼 30초는 아직 남아 있다(보스 제한 시간이 원인).");
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1), "중간 보스 120초 만료에는 부활권을 쓰지 않는다.");
        }

        [UnityTest]
        public IEnumerator NewRunClearsLastBody()
        {
            SpawnPlayer();
            BuyTickets(1);
            yield return BecomeSoulAfterBody("Mage");
            Call(State, "ResetForNewRun");
            shop.ResetForNewRun();
            Assert.That(Property(State, "LastBody"), Is.Null, "새 판에서 마지막 육체 기록이 초기화된다.");
            Assert.That(shop.ResurrectionTickets, Is.Zero);

            BuyTickets(1);
            ExpireSoulTimer(State);
            yield return WaitUntilExpiryHandled();
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"), "기록이 없으니 육체로 복귀하지 않고 연장한다.");
            Assert.That(shop.ResurrectionTickets, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PausedTimerDoesNotExpireOrConsumeTicket()
        {
            SpawnPlayer();
            BuyTickets(1);
            yield return BecomeSoulAfterBody("Warrior");
            var flowObject = Flow;
            var selection = Enum.Parse(GameType("SoulShift.Core.PauseReason"), "Selection");
            Assert.That(flowObject.GetType().GetMethod("Pause", new[] { selection.GetType() }).Invoke(flowObject, new[] { selection }), Is.True);
            ExpireSoulTimer(State);
            var held = (float)Property(State, "SoulTimeRemaining");
            var until = Time.realtimeSinceStartup + 0.4f;
            while (Time.realtimeSinceStartup < until) yield return null;

            Assert.That((float)Property(State, "SoulTimeRemaining"), Is.EqualTo(held), "일시정지·선택창·상점 중에는 타이머가 흐르지 않는다.");
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1));
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));

            Assert.That(flowObject.GetType().GetMethod("Resume", new[] { selection.GetType() }).Invoke(flowObject, new[] { selection }), Is.True);
            var deadline = Time.realtimeSinceStartup + 3f;
            while (Property(State, "Form").ToString() != "Body" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Body"), "재개 뒤 만료되면 그때 복귀한다.");
            Assert.That(shop.ResurrectionTickets, Is.Zero);
        }

        // ── 시간 종료 사망(#685, AD-Q53) ──
        private static object TimeOverKill(string reason) =>
            GameType("SoulShift.Player.PlayerTimeOverDeath").GetMethod("Kill").Invoke(null, new object[] { reason });

        [UnityTest]
        public IEnumerator TimeOverKillsBodyThroughShieldAndInvincibilityWithoutSpendingTicket()
        {
            SpawnPlayer();
            BuyTickets(2);
            yield return null;
            Assert.That(Call(State, "EnterBody", Body("Warrior")), Is.True);
            Call(State, "SetShielded", true);
            Call(State, "GrantInvincibility", 10f);
            Assert.That((bool)Property(State, "IsInvincible"), Is.True);

            Assert.That(TimeOverKill("시간 종료(테스트)"), Is.EqualTo(true));
            Assert.That((float)Property(State, "CurrentHp"), Is.Zero, "육체 HP는 0이다.");
            Assert.That((bool)Property(State, "IsShielded"), Is.False, "쉴드는 정리된다.");
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True);
            Assert.That(TimeOverKill("두 번째"), Is.EqualTo(false), "게임 오버 요청은 한 번만.");
            yield return WaitUntilGameOver();
            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(2), "부활권은 소비하지 않는다(정책 임시값).");
        }

        [UnityTest]
        public IEnumerator TimeOverKillsSoulDespiteTicketsAndRestartClearsEverything()
        {
            SpawnPlayer();
            BuyTickets(1);
            yield return null;
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
            Assert.That((bool)Property(State, "IsInvincible"), Is.True, "영혼은 무적이다.");

            Assert.That(TimeOverKill("시간 종료(영혼)"), Is.EqualTo(true));
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True);
            Assert.That(Call(State, "EnterBody", Body("Warrior")), Is.False, "사망 뒤에는 빙의할 수 없다.");
            yield return WaitUntilGameOver();
            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(1));

            var death = player.GetComponent(GameType("SoulShift.Player.PlayerTimeOverDeath"));
            Assert.That((bool)Property(death, "IsKilledByTimeOver"), Is.True);
            Call(State, "ResetForNewRun");
            Assert.That((bool)Property(death, "IsKilledByTimeOver"), Is.False, "재시작 뒤 표시가 남지 않는다.");
            Assert.That(Property(death, "LastReason"), Is.Null);
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False);
            Assert.That(Call(State, "EnterBody", Body("Warrior")), Is.True, "재시작 뒤에는 다시 빙의할 수 있다.");
        }

        // 사망 순간 슬로우(#625) 뒤에 게임 오버가 된다.
        private IEnumerator WaitUntilGameOver()
        {
            var deadline = Time.realtimeSinceStartup + 3f;
            while (FlowState != "GameOver" && Time.realtimeSinceStartup < deadline) yield return null;
        }

        // 0.05초 남긴 타이머가 실제로 만료되어 처리될 때까지 기다린다(프레임이 빨라 고정 프레임 수로는 부족하다).
        private IEnumerator WaitUntilExpiryHandled()
        {
            var deadline = Time.realtimeSinceStartup + 3f;
            while ((float)Property(State, "SoulTimeRemaining") <= 0.05f && !(bool)Property(State, "IsSoulTimeExpired") && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        private static int StacksOf(Component stacks, Object body) =>
            (int)stacks.GetType().GetMethods().First(m => m.Name == "GetStacks" && m.GetParameters()[0].ParameterType != typeof(string)).Invoke(stacks, new object[] { body });

        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Object Body(string name) => AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_" + name + ".asset");
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner);
        private static object Field(object owner, string name) => owner.GetType().GetField(name, Private).GetValue(owner);

        private static object Call(object owner, string name, params object[] args)
        {
            var method = owner.GetType().GetMethods().First(m => m.Name == name && m.GetParameters().Length == args.Length);
            return method.Invoke(owner, args);
        }
    }
}
#endif
