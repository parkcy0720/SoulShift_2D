#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Player.Monologue;
using SoulShift.Skills;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    public sealed class SoulMonologueIntegrationTests
    {
        private Scene scene, previous;
        private Component flow, player, controller;
        private GameObject body;
        private InputAction moveAction;
        private InputActionAsset moveAsset;
        private InputActionReference moveReference;
        private CoinWallet wallet;
        private SkillInventory skills;
        private SoulMonologueQueue queue;
        private static Type Runtime(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previous = SceneManager.GetActiveScene();
            scene = SceneManager.CreateScene("SoulMonologueIntegration"); SceneManager.SetActiveScene(scene);
            flow = new GameObject("Flow").AddComponent(Runtime("Core.GameFlow"));
            body = new GameObject("Player"); body.SetActive(false);
            var movement = body.AddComponent(Runtime("Player.PlayerMovement"));
            moveAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            var actionMap = new InputActionMap("Player");
            moveAction = actionMap.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            moveAsset.AddActionMap(actionMap);
            moveReference = InputActionReference.Create(moveAction);
            movement.GetType().GetField("moveAction", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(movement, moveReference);
            player = body.AddComponent(Runtime("Player.PlayerStateController"));
            body.AddComponent(Runtime("Player.CollapseSystem")); body.AddComponent(Runtime("Player.PossessionStacks"));
            body.AddComponent(Runtime("Player.PlayerStatusEffects"));
            wallet = body.AddComponent<CoinWallet>(); skills = body.AddComponent<SkillInventory>();
            body.SetActive(true);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Scripts/Player/SoulMonologue/Resources/SoulMonologue/SoulMonologue.prefab");
            var root = Object.Instantiate(prefab);
            controller = root.GetComponent(Runtime("Player.SoulMonologueController"));
            Call(flow, "StartGame"); yield return null;
            queue = (SoulMonologueQueue)controller.GetType().GetProperty("Queue").GetValue(controller);
            queue.Reset();
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(scene);
            if (moveReference != null) Object.DestroyImmediate(moveReference);
            if (moveAsset != null) Object.DestroyImmediate(moveAsset);
            Time.timeScale = 1f;
        }
        private void EnterBody()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            Assert.IsNotNull(definition); Assert.AreEqual(true, Call(player, "EnterBody", definition));
        }
        [UnityTest]
        public IEnumerator FirstPossessionHintWaitsForSkillSelectionAndAnimation()
        {
            EnterBody();
            var definition = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            Call(controller, "OnPossessed", definition, Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul"));
            var reasonType = Runtime("Core.PauseReason");
            var selection = Enum.Parse(reasonType, "Selection");
            flow.GetType().GetMethod("Pause", new[] { reasonType }).Invoke(flow, new[] { selection });
            yield return new WaitForSecondsRealtime(.05f);
            Assert.IsNull(queue.CurrentKey);
            Assert.AreEqual(0, queue.PendingCount, "선택 중에는 대기열에도 넣지 않는다.");
            flow.GetType().GetMethod("Resume", new[] { reasonType }).Invoke(flow, new[] { selection });
            for (var i = 0; i < 5; i++) yield return null;
            Assert.AreEqual("FirstPossession", queue.CurrentKey);
            Assert.AreEqual("살았다!! 그런데...점점 무너지는 것 같아...", queue.CurrentText);
            Call(controller, "OnPossessed", definition, Enum.Parse(Runtime("Player.PossessionKind"), "FromBody"));
            queue.Tick(6, 5, 12);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.IsNull(queue.CurrentKey, "다음 빙의에는 최초 안내를 반복하지 않는다.");
        }
        [UnityTest]
        public IEnumerator FirstHunterMapWaitsForFieldExpansionEvenWhenHunterPhaseIsNone()
        {
            var state = new GameObject("Reveal State"); state.SetActive(false);
            var theme = state.AddComponent(Runtime("Core.BossMapThemeController"));
            var hunter = state.AddComponent(Runtime("HunterMapChange.HunterMapChangeController"));
            var ruins = state.AddComponent(Runtime("HunterRuins.HunterRuinsMap"));
            var fields = BindingFlags.Instance | BindingFlags.NonPublic;
            theme.GetType().GetField("transitioning", fields).SetValue(theme, true);
            hunter.GetType().GetField("encounterActive", fields).SetValue(hunter, true);
            hunter.GetType().GetField("current", fields).SetValue(hunter, ruins);
            controller.GetType().GetField("theme", fields).SetValue(controller, theme);
            controller.GetType().GetField("hunter", fields).SetValue(controller, hunter);
            Assert.IsFalse((bool)hunter.GetType().GetProperty("IsTransitioning").GetValue(hunter));
            Call(controller, "ObserveMap"); Assert.AreEqual(0, queue.PendingCount, "첫 필드 확장 중에는 맵 진입 대사를 내보내지 않는다.");
            theme.GetType().GetField("transitioning", fields).SetValue(theme, false);
            Call(controller, "ObserveMap"); queue.Tick(0, 5, 12);
            Assert.AreEqual("RuinsEnter", queue.CurrentKey);
            yield return null;
        }
        [UnityTest]
        public IEnumerator FearHintRequiresActualSlowAndDoesNotShowForSoulOrShield()
        {
            var state = new GameObject("Fear State"); state.SetActive(false);
            var cemetery = state.AddComponent(Runtime("HunterCemetery.HunterCemeteryMap"));
            var effect = (IMapEffect)Activator.CreateInstance(Runtime("HunterCemetery.HunterFearGraveyardEffect"), new object[] { player });
            var manager = new MapEffectManager();
            manager.Register(MapEffectMap.FearGraveyard, () => effect);
            manager.SetBody(MapEffectBody.Soul); manager.SetMap(MapEffectMap.FearGraveyard);
            var fields = BindingFlags.Instance | BindingFlags.NonPublic;
            cemetery.GetType().GetField("effect", fields).SetValue(cemetery, effect);
            controller.GetType().GetField("cemetery", fields).SetValue(controller, cemetery);
            Call(controller, "ObserveEnvironment"); Assert.AreEqual(0, queue.PendingCount, "영혼은 공포 둔화 면역이다.");
            EnterBody(); manager.SetBody(MapEffectBody.Mage); manager.Tick(.01f);
            Call(controller, "ObserveEnvironment"); queue.Tick(0, 5, 12);
            Assert.AreEqual("FearSlow", queue.CurrentKey, "둔화가 실제 적용되면 안내한다.");
            Call(player, "SetShielded", true); manager.Tick(.01f);
            Call(controller, "ObserveEnvironment"); Assert.IsNull(queue.CurrentKey, "쉴드로 둔화가 해제되면 이전 안내를 지운다.");
            manager.ResetRun();
            yield return null;
        }
        [UnityTest]
        public IEnumerator CoinsCrossing100IncludingOvershootShowsOnlyOnce()
        {
            wallet.TryAdd(99); Assert.AreEqual(0, queue.PendingCount);
            wallet.TryAdd(21); queue.Tick(0, 5, 12); Assert.AreEqual("Shop", queue.CurrentKey);
            queue.Tick(6, 5, 12); wallet.TrySpend(100); wallet.TryAdd(200);
            Assert.AreEqual(0, queue.PendingCount); yield return null;
        }
        [UnityTest]
        public IEnumerator SoulSwitchReplacesBodyWarningAndUsesActualTimer()
        {
            EnterBody(); queue.Request("LowHp", "warning", 80, 0); queue.Tick(0, 5, 12);
            var reason = Enum.Parse(Runtime("Player.BodyLeaveReason"), "Voluntary");
            Call(player, "LeaveBody", reason);
            queue.Tick(0, 5, 12);
            Assert.AreEqual("SoulEnter", queue.CurrentKey);
            var seconds = (float)player.GetType().GetProperty("SoulTimeLimit").GetValue(player);
            StringAssert.Contains(Mathf.CeilToInt(seconds) + "초", queue.CurrentText);
            yield return null;
        }
        // 리뷰(#669): HUD를 껐다 켜도 같은 용암 맵의 피해 이벤트가 다시 연결돼야 한다.
        [UnityTest]
        public IEnumerator LavaHurtStillWorksAfterHudReenabledOnSameMap()
        {
            var mapObject = new GameObject("Lava"); mapObject.SetActive(false);
            var map = mapObject.AddComponent(Runtime("WardenLava.WardenLavaMap"));
            var flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var active = map.GetType().GetProperty("Active", flags);
            active.SetValue(null, map);
            EnterBody();
            var raise = map.GetType().GetField("PlayerDamagedByLava", flags);
            void Fire() => ((Delegate)raise.GetValue(map))?.DynamicInvoke(player);
            yield return null; yield return null;
            Fire(); queue.Tick(0, 5, 12);
            Assert.AreEqual("LavaHurt", queue.CurrentKey, "첫 피해 대사");
            controller.gameObject.SetActive(false); controller.gameObject.SetActive(true);
            yield return null; yield return null;
            queue.Reset(); Fire(); queue.Tick(0, 5, 12);
            Assert.AreEqual("LavaHurt", queue.CurrentKey, "HUD를 다시 켠 뒤에도 같은 맵 피해 대사가 나와야 한다.");
            active.SetValue(null, null);
        }
        [UnityTest]
        public IEnumerator LowHpRequiresRecoveryBeforeNewEntry()
        {
            EnterBody();
            var maximum = (float)player.GetType().GetProperty("MaxHp").GetValue(player);
            player.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(player, new object[] {maximum * .71f});
            yield return null;
            Assert.AreEqual("LowHp", queue.CurrentKey);
            queue.Tick(6, 5, 12); yield return null;
            Assert.IsNull(queue.CurrentKey, "낮은 HP 유지 중에는 반복하지 않는다.");
            Call(player, "Heal", maximum); yield return null;
            var interval = controller.GetType().GetField("repeatInterval", BindingFlags.NonPublic | BindingFlags.Instance);
            interval.SetValue(controller, 0f);
            Call(player, "ClearInvincibility");
            player.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(player, new object[] {maximum * .71f});
            yield return null; Assert.AreEqual("LowHp", queue.CurrentKey);
        }
        private float DropHpAndMaybeCollapse(bool collapseToo)
        {
            var maximum = (float)player.GetType().GetProperty("MaxHp").GetValue(player);
            player.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(player, new object[] { maximum * .71f });
            if (collapseToo) SetCollapse(20f);
            return maximum;
        }
        private void SetCollapse(float value) => Call(body.GetComponent(Runtime("Player.CollapseSystem")), "TrySetValueForTesting", value);
        [UnityTest]
        public IEnumerator CollapseWarningWaitsForLowHpWarningThenShowsOnce()
        {
            EnterBody(); DropHpAndMaybeCollapse(false); yield return null;
            Assert.AreEqual("LowHp", queue.CurrentKey);
            SetCollapse(20f); yield return null;
            Assert.AreEqual("LowHp", queue.CurrentKey, "HP 경고가 우선이다.");
            queue.Tick(6, 5, 12); yield return null;
            Assert.AreEqual("LowCollapse", queue.CurrentKey, "HP 경고가 끝나면 보류한 붕괴 경고를 표시한다.");
            queue.Tick(6, 5, 12); yield return null; yield return null;
            Assert.IsNull(queue.CurrentKey, "붕괴 경고는 한 번만 표시한다.");
        }
        [UnityTest]
        public IEnumerator CollapseWarningStartsAtFiftyPercentNotBefore()
        {
            EnterBody(); yield return null;
            SetCollapse(60f); yield return null;
            Assert.IsNull(queue.CurrentKey, "붕괴 60%에서는 말하지 않는다.");
            SetCollapse(50f); yield return null;
            Assert.AreEqual("LowCollapse", queue.CurrentKey, "붕괴 50% 이하부터 말한다.");
        }
        [UnityTest]
        public IEnumerator CollapseWarningShowsAfterHpRecoversWhileCollapseStaysLow()
        {
            EnterBody(); var maximum = DropHpAndMaybeCollapse(false); yield return null;
            SetCollapse(20f); yield return null;
            Assert.AreEqual("LowHp", queue.CurrentKey);
            Call(player, "Heal", maximum); yield return null;
            Assert.AreEqual("LowCollapse", queue.CurrentKey, "HP가 회복되면 붕괴 경고를 표시한다.");
        }
        [UnityTest]
        public IEnumerator CollapseWarningIsNotLostWhenBothThresholdsAreEnteredInSameFrame()
        {
            EnterBody(); DropHpAndMaybeCollapse(true); yield return null;
            Assert.AreEqual("LowHp", queue.CurrentKey);
            queue.Tick(6, 5, 12); yield return null;
            Assert.AreEqual("LowCollapse", queue.CurrentKey);
        }
        [UnityTest]
        public IEnumerator SkillMaxEventComesFromInventoryChange()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageFrostField.asset");
            Assert.IsTrue(skills.TryStore(definition, 9, out var index));
            Assert.AreEqual(0, queue.PendingCount);
            Assert.IsTrue(skills.TrySetLevel(index, SkillDefinition.MaxLevel));
            queue.Tick(0, 5, 12); Assert.AreEqual("skill:" + definition.Id, queue.CurrentKey);
            yield return null;
        }
        [UnityTest]
        public IEnumerator StackMessagesComeWithTierEffectAtTenTwentyThirtyButNotLegacyForty()
        {
            var stacks = body.GetComponent(Runtime("Player.PossessionStacks"));
            var definition = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            for (var count = 1; count <= 40; count++)
            {
                var record = Call(stacks, "RecordPossession", definition);
                Call(stacks, "Announce", record);
                queue.Tick(0, 5, 12);
                // 이펙트·소리(TierPresented)가 나오기 전에는 말하지 않는다.
                Assert.IsNull(queue.CurrentKey, "이펙트 전 count " + count);
                if (count % 10 != 0) continue;
                for (var frame = 0; frame < 10 && queue.CurrentKey == null; frame++) { yield return null; queue.Tick(0, 5, 12); }
                if (count <= 30) StringAssert.EndsWith(":" + count / 10, queue.CurrentKey);
                else Assert.IsNull(queue.CurrentKey);
                queue.Tick(6, 5, 12);
            }
        }
        [UnityTest]
        public IEnumerator WaveAndEliteUseExplicitSignalsRatherThanOrdinarySpawns()
        {
            var signals = Runtime("Player.SoulMonologueSignals");
            signals.GetMethod("NotifyWaveStarted").Invoke(null, null);
            queue.Tick(0, 5, 12); Assert.AreEqual("Wave", queue.CurrentKey);
            queue.Tick(6, 5, 12);
            signals.GetMethod("NotifyEliteSpawned").Invoke(null, null);
            queue.Tick(0, 5, 12); Assert.AreEqual("Elite", queue.CurrentKey);
            yield return null;
        }
        // ---- #701 (AD4-19, AD-Q61) ----
        private static Type SettingsType => Runtime("Player.SoulMonologueSettings");
        private static bool MonologueEnabled
        {
            get => (bool)SettingsType.GetProperty("Enabled").GetValue(null);
            set => SettingsType.GetProperty("Enabled").SetValue(null, value);
        }
        private ScriptableObject LoadBody(string id) => AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_" + id + ".asset");
        private void SetMap(MapEffectMap map) => controller.GetType().GetField("currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, map);
        private void Possess(string id) => Call(controller, "OnPossessed", LoadBody(id), Enum.Parse(Runtime("Player.PossessionKind"), "FromBody"));
        [UnityTest]
        public IEnumerator SkillLostSignalShowsFiveSecondLineThenCooldownBlocksSameSituation()
        {
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12);
            Assert.AreEqual("SkillLost", queue.CurrentKey);
            queue.Tick(4.9f, 5, 12); Assert.AreEqual("SkillLost", queue.CurrentKey, "5초 동안 표시");
            queue.Tick(.2f, 5, 12); Assert.IsNull(queue.CurrentKey);
            queue.Tick(20f, 5, 12);
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12);
            Assert.IsNull(queue.CurrentKey, "30초 쿨다운 안에는 같은 상황을 다시 말하지 않는다.");
            queue.Tick(10f, 5, 12);
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12);
            Assert.AreEqual("SkillLost", queue.CurrentKey, "30초 뒤에는 다시 말한다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator NewSituationLineWaitsBehindShowingLineInsteadOfBeingDropped()
        {
            wallet.TryAdd(100); yield return null;
            Assert.AreEqual("Shop", queue.CurrentKey);
            Call(controller, "OnSkillLost", 0, default(SkillSlot));
            Assert.AreEqual(1, queue.PendingCount, "표시 중에 온 상황 대사는 버리지 않고 기다린다(묻힘 방지).");
            queue.Tick(5.1f, 5, 12);
            Assert.AreEqual("SkillLost", queue.CurrentKey, "앞 대사가 끝나면 이어서 나온다.");
        }
        [TestCase("Golem", MapEffectMap.Lava, "BossBodyLava")]
        [TestCase("Assassin", MapEffectMap.Platform, "BossBodyPlatform")]
        [TestCase("Warrior", MapEffectMap.FearGraveyard, "BossBodyFear")]
        [TestCase("Mage", MapEffectMap.ManaRuins, "BossBodyRuins")]
        [Test]
        public void PossessingBodyImmuneToBossMapShowsHint(string bodyId, MapEffectMap map, string key)
        {
            SetMap(map); Possess(bodyId); queue.Tick(0, 5, 12);
            Assert.AreEqual(key, queue.CurrentKey);
        }
        [TestCase("Mage", MapEffectMap.Lava)]
        [TestCase("Golem", MapEffectMap.Platform)]
        [TestCase("Golem", MapEffectMap.None)]
        [Test]
        public void PossessingNonImmuneBodyOrOutsideBossMapShowsNoHint(string bodyId, MapEffectMap map)
        {
            SetMap(map); Possess(bodyId); queue.Tick(0, 5, 12);
            Assert.IsFalse(queue.CurrentKey != null && queue.CurrentKey.StartsWith("BossBody"));
        }
        [UnityTest]
        public IEnumerator WaitingImmuneHintIsCancelledWhenBodyOrMapChanges()
        {
            wallet.TryAdd(100); yield return null;
            Assert.AreEqual("Shop", queue.CurrentKey);
            SetMap(MapEffectMap.Lava); Possess("Golem");
            Assert.IsTrue(queue.Contains("BossBodyLava"), "표시 중이라 면역 힌트가 대기열에서 기다린다.");
            Possess("Mage"); // 용암 피해를 받는 몸으로 바꿈
            Assert.IsFalse(queue.Contains("BossBodyLava"), "몸이 바뀌면 이전 몸의 면역 힌트는 취소된다.");
            Assert.AreEqual(0, queue.PendingCount);

            Possess("Golem");
            Assert.IsTrue(queue.Contains("BossBodyLava"));
            SetMap(MapEffectMap.None); Call(controller, "CancelImmuneHints");
            Assert.IsFalse(queue.Contains("BossBodyLava"), "맵이 바뀌어도 대기 중 면역 힌트는 취소된다.");
        }
        [UnityTest]
        public IEnumerator DisabledSettingShowsNothingAndClearsCurrentLine()
        {
            var before = MonologueEnabled;
            try
            {
                wallet.TryAdd(100); yield return null;
                Assert.AreEqual("Shop", queue.CurrentKey);
                MonologueEnabled = false; yield return null;
                Assert.IsNull(queue.CurrentKey, "끄면 표시 중인 대사도 사라진다.");
                Call(controller, "OnSkillLost", 0, default(SkillSlot)); yield return null;
                Assert.IsNull(queue.CurrentKey); Assert.AreEqual(0, queue.PendingCount);
                MonologueEnabled = true;
                Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12);
                Assert.AreEqual("SkillLost", queue.CurrentKey);
            }
            finally { MonologueEnabled = before; }
        }
        [UnityTest]
        public IEnumerator RunResetClearsSituationCooldown()
        {
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12); queue.Tick(6f, 5, 12);
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); Assert.AreEqual(0, queue.PendingCount, "쿨다운 중");
            Call(controller, "ResetRun");
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); queue.Tick(0, 5, 12);
            Assert.AreEqual("SkillLost", queue.CurrentKey, "재시작 뒤 쿨다운은 초기화된다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator SituationLineTimerAndCooldownStopWhilePaused()
        {
            Call(controller, "OnSkillLost", 0, default(SkillSlot)); yield return null;
            Assert.AreEqual("SkillLost", queue.CurrentKey);
            var reasonType = Runtime("Core.PauseReason");
            flow.GetType().GetMethod("Pause", new[] { reasonType }).Invoke(flow, new object[] { Enum.Parse(reasonType, "Menu") });
            var before = queue.Remaining;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(before, queue.Remaining, .001f, "일시정지 중에는 5초 타이머가 멈춘다.");
        }
        [UnityTest]
        public IEnumerator PauseHidesPanelWithoutConsumingMessageTime()
        {
            wallet.TryAdd(100); yield return null;
            Assert.AreEqual("Shop", queue.CurrentKey);
            var before = queue.Remaining;
            flow.GetType().GetMethod("Pause", new[] { Type.GetType("SoulShift.Core.PauseReason, Assembly-CSharp", true) })
                .Invoke(flow, new object[] { Enum.Parse(Runtime("Core.PauseReason"), "Menu") });
            yield return new WaitForSecondsRealtime(.1f);
            Assert.AreEqual(before, queue.Remaining, .001f);
            var view = controller.GetComponent(Runtime("Player.SoulMonologueView"));
            Assert.IsFalse((bool)view.GetType().GetProperty("IsVisible").GetValue(view));
        }
    }
}
#endif
