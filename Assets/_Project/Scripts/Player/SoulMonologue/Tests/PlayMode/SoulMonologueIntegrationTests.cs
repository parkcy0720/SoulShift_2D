#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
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
        private Camera bubbleCamera;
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
            bubbleCamera = new GameObject("BubbleCamera").AddComponent<Camera>();
            bubbleCamera.tag = "MainCamera"; bubbleCamera.orthographic = true;
            bubbleCamera.orthographicSize = 6f; bubbleCamera.transform.position = new Vector3(0f, 0f, -10f);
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
        private Component PrepareBubble()
        {
            ((Behaviour)controller).enabled = false;
            var view = controller.GetComponent(Runtime("Player.SoulMonologueView"));
            view.GetType().GetProperty("Managed").SetValue(view, true);
            Call(view, "SetFollowTarget", body.transform);
            Call(view, "Show", "머리 위에서 따라가는 말풍선 시험");
            Canvas.ForceUpdateCanvases();
            return view;
        }
        private RectTransform BubblePanel => (RectTransform)controller.transform.Find("MonologuePanel");
        private Vector2 PlayerOnCanvas()
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)controller.transform,
                bubbleCamera.WorldToScreenPoint(body.transform.position), null, out var point);
            return point;
        }
        [UnityTest]
        public IEnumerator BubbleTracksSoulAndBodyAndCameraWithoutFrameLag()
        {
            PrepareBubble();
            foreach (var bodyForm in new[] { false, true })
            {
                if (bodyForm) EnterBody();
                body.transform.position = new Vector3(-1f, -.5f);
                Canvas.ForceUpdateCanvases();
                var before = BubblePanel.localPosition;
                body.transform.position += Vector3.right;
                bubbleCamera.transform.position += new Vector3(.25f, .25f);
                Canvas.ForceUpdateCanvases();
                Assert.Greater(BubblePanel.localPosition.x, before.x);
                var expected = PlayerOnCanvas();
                Assert.AreEqual(expected.x, BubblePanel.localPosition.x, .01f, "현재 카메라 좌표로 같은 프레임에 추적");
                Assert.AreEqual(expected.y + 30f, BubblePanel.localPosition.y, .01f, "UI 높이 24 + 꼬리 6");
                Assert.AreEqual(new Vector2(.5f, .5f), BubblePanel.anchorMax, "오른쪽 위 고정 제거");
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator BubbleAndTailStayInsideEveryScreenCorner()
        {
            var view = PrepareBubble();
            foreach (var x in new[] { 0f, 1f }) foreach (var y in new[] { 0f, 1f })
            {
                body.transform.position = bubbleCamera.ViewportToWorldPoint(new Vector3(x, y, 10f));
                Call(view, "Show", SoulMonologueCatalog.Text(SoulMonologueCue.FearSlow));
                Canvas.ForceUpdateCanvases();
                var canvasRect = (RectTransform)controller.transform;
                foreach (var rect in new[] { BubblePanel, (RectTransform)BubblePanel.Find("BubbleShape") })
                {
                    var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                    foreach (var corner in corners)
                    {
                        var local = canvasRect.InverseTransformPoint(corner);
                        Assert.GreaterOrEqual(local.x, canvasRect.rect.xMin + 7.9f);
                        Assert.LessOrEqual(local.x, canvasRect.rect.xMax - 7.9f);
                        Assert.GreaterOrEqual(local.y, canvasRect.rect.yMin + 7.9f);
                        Assert.LessOrEqual(local.y, canvasRect.rect.yMax - 7.9f);
                    }
                }
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator BubbleFollowsDuringHitStopAndClearsWhenTargetIsDisabled()
        {
            var view = PrepareBubble();
            var before = BubblePanel.localPosition;
            Time.timeScale = 0f;
            body.transform.position += Vector3.right;
            Canvas.ForceUpdateCanvases();
            Assert.Greater(BubblePanel.localPosition.x, before.x, "timeScale에 의존하지 않는다");
            var stopped = BubblePanel.localPosition;
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.Less(Vector3.Distance(stopped, BubblePanel.localPosition), .01f);
            body.SetActive(false); Canvas.ForceUpdateCanvases();
            Assert.IsFalse(BubblePanel.gameObject.activeSelf, "대상이 사라지면 잔상을 남기지 않는다");
        }
        [UnityTest]
        public IEnumerator PauseAndRunResetHideBubbleAndResumeUsesCurrentPosition()
        {
            queue.Request("bubble", "pause tracking", 100, 0);
            yield return null; Canvas.ForceUpdateCanvases();
            Assert.IsTrue(BubblePanel.gameObject.activeSelf);
            var reasonType = Runtime("Core.PauseReason");
            var reason = Enum.Parse(reasonType, "Menu");
            flow.GetType().GetMethod("Pause", new[] { reasonType }).Invoke(flow, new[] { reason });
            yield return null;
            Assert.IsFalse(BubblePanel.gameObject.activeSelf);
            body.transform.position += Vector3.right;
            flow.GetType().GetMethod("Resume", new[] { reasonType }).Invoke(flow, new[] { reason });
            yield return null; Canvas.ForceUpdateCanvases();
            Assert.IsTrue(BubblePanel.gameObject.activeSelf);
            Assert.AreEqual(PlayerOnCanvas().x, BubblePanel.localPosition.x, .01f);
            Call(controller, "ResetRun");
            Assert.IsFalse(BubblePanel.gameObject.activeSelf);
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
        private void BeginPossess(string id) => Call(controller, "OnPossessed", LoadBody(id), Enum.Parse(Runtime("Player.PossessionKind"), "FromBody"));
        // 면역 힌트는 선택창이 끝난 뒤 몇 프레임 지나 나온다. 그 프레임을 바로 진행시킨다.
        private void Possess(string id)
        {
            BeginPossess(id);
            for (var i = 0; i < 3; i++) Call(controller, "PresentImmuneHint");
        }
        [UnityTest]
        public IEnumerator ImmuneHintWaitsUntilSkillSelectionCloses()
        {
            SetMap(MapEffectMap.Lava);
            Time.timeScale = 0f; // 선택창이 열린 상태
            BeginPossess("Golem");
            for (var i = 0; i < 10; i++) Call(controller, "PresentImmuneHint");
            Assert.IsFalse(queue.Contains("BossBodyLava"), "선택 중에는 말하지 않는다.");
            Time.timeScale = 1f;
            for (var i = 0; i < 3; i++) Call(controller, "PresentImmuneHint");
            Assert.IsTrue(queue.Contains("BossBodyLava"), "선택이 끝나면 말한다.");
            yield return null;
        }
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
        public IEnumerator ImmuneHintInterruptsShowingLineAndIsCancelledWhenBodyChanges()
        {
            wallet.TryAdd(100); yield return null;
            Assert.AreEqual("Shop", queue.CurrentKey);
            SetMap(MapEffectMap.Lava); Possess("Golem"); queue.Tick(0, 5, 12);
            Assert.AreEqual("BossBodyLava", queue.CurrentKey, "보스 맵 대사는 앞 대사를 끊고 바로 나온다.");
            Possess("Mage"); // 용암 피해를 받는 몸으로 바꿈
            Assert.IsFalse(queue.Contains("BossBodyLava"), "몸이 바뀌면 이전 몸의 면역 힌트는 취소된다.");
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
        // ---- #790 상황별 대사 추가: 보스 처치·상자 개봉·스킬 레벨업·다시 빙의 ----
        private Component director, spawner, arrivalSequence;
        // 처치 대사 뒤 대기(#800 리뷰 P1): 실제 연결 경로(BossKilled → 대기 → LateUpdate의 PresentBossDefeated)를 프레임 없이 진행시킨다.
        private void SettleBossDefeated(int frames = 3) { for (var i = 0; i < frames; i++) Call(controller, "PresentBossDefeated"); }
        private void SetDefeatDialogue(int boss) => arrivalSequence.GetType().GetField("defeatLineBoss", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(arrivalSequence, boss);
        // 컨트롤러는 Start에서 한 번 연결되므로, 보스 감독·상자 생성기를 만든 뒤 껐다 켜서 실제 연결 경로(Bind)를 다시 지나게 한다.
        private IEnumerator RewireWithBossObjects()
        {
            ((Behaviour)controller).enabled = false;
            // 참조 없는 감독은 Awake에서 오류를 남긴다(구독 없이 이벤트만 쓰는 시험이라 의도된 로그).
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[BossDirector\] Inspector"));
            director = new GameObject("BossDirector").AddComponent(Runtime("Bosses.BossDirector"));
            spawner = new GameObject("BossChestSpawner").AddComponent(Runtime("Bosses.BossChestSpawner"));
            arrivalSequence = director.gameObject.AddComponent(Runtime("Bosses.BossArrivalSequence")); // 참조가 없어 OnEnable에서 바로 반환한다. 처치 대사 중 여부(IsBossDialogueActive)만 시험에서 쓴다.
            ((Behaviour)controller).enabled = true;
            yield return null;
            queue.Reset();
        }
        private static void Raise(object target, string eventName, params object[] args) =>
            ((Delegate)target.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target)).DynamicInvoke(args);
        private Component NewChest()
        {
            var go = new GameObject("TestChest"); go.AddComponent<BoxCollider2D>();
            var chest = go.AddComponent(Runtime("Bosses.BossChest"));
            Call(chest, "Initialize", 0, Activator.CreateInstance(chest.GetType().GetProperty("Tier").PropertyType), null);
            return chest;
        }
        [UnityTest]
        public IEnumerator BossKilledShowsLineForMidBossOnlyAndKeepsThirtySecondCooldown()
        {
            yield return RewireWithBossObjects();
            EnterBody(); queue.Reset(); // #800 3차 리뷰: 영혼 상태에서는 처치 대사가 없으므로 이 시험은 몸 상태에서 시작한다(의미 변경 없음, 상태만 명시).
            Raise(director, "BossKilled", 0, Vector2.zero, true);
            SettleBossDefeated(); queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey, "최종 보스는 처치 뒤 컷씬이 이어지므로 말하지 않는다.");
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            SettleBossDefeated(); queue.Tick(0, 3, 12); // 리뷰 반영: 처치 순간이 아니라 안정화 프레임 뒤에 말한다.
            Assert.AreEqual("BossDefeated", queue.CurrentKey);
            Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.BossDefeated), queue.CurrentText);
            queue.Tick(3.1f, 3, 12); Assert.IsNull(queue.CurrentKey, "표시 시간 3초");
            queue.Tick(20f, 3, 12);
            Raise(director, "BossKilled", 1, Vector2.zero, false); SettleBossDefeated(); queue.Tick(0, 3, 12);
            Assert.IsNull(queue.CurrentKey, "30초 쿨다운 안에는 다시 말하지 않는다.");
            queue.Tick(10f, 3, 12);
            Raise(director, "BossKilled", 1, Vector2.zero, false); SettleBossDefeated(); queue.Tick(0, 3, 12);
            Assert.AreEqual("BossDefeated", queue.CurrentKey, "30초 뒤에는 다시 말한다.");
        }
        [UnityTest]
        public IEnumerator BossDefeatedWaitsBehindShowingLineAndNewRunResetsCooldown()
        {
            yield return RewireWithBossObjects();
            EnterBody(); queue.Reset(); // #800 3차 리뷰: 영혼 상태에서는 처치 대사가 없으므로 이 시험은 몸 상태에서 시작한다(의미 변경 없음, 상태만 명시).
            wallet.TryAdd(100); yield return null;
            Assert.AreEqual("Shop", queue.CurrentKey);
            Raise(director, "BossKilled", 0, Vector2.zero, false); SettleBossDefeated();
            Assert.AreEqual("Shop", queue.CurrentKey, "표시 중인 대사를 끊지 않는다.");
            Assert.AreEqual(1, queue.PendingCount);
            queue.Tick(3.1f, 3, 12); Assert.AreEqual("BossDefeated", queue.CurrentKey, "앞 대사가 끝나면 이어서 나온다.");
            queue.Tick(3.1f, 3, 12);
            Call(controller, "ResetRun");
            Raise(director, "BossKilled", 0, Vector2.zero, false); SettleBossDefeated(); queue.Tick(0, 3, 12);
            Assert.AreEqual("BossDefeated", queue.CurrentKey, "새 런에서는 쿨다운이 초기화된다.");
        }
        [UnityTest]
        public IEnumerator ChestOpenedShowsLineOnlyOnFirstRealOpenOfChestFromSpawner()
        {
            yield return RewireWithBossObjects();
            var chest = NewChest();
            Raise(spawner, "ChestCreated", chest);
            queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey, "상자가 생겼을 뿐 열기 전에는 말하지 않는다.");
            Assert.AreEqual(true, Call(chest, "TryOpen"));
            queue.Tick(0, 3, 12);
            Assert.AreEqual("ChestOpened", queue.CurrentKey);
            Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.ChestOpened), queue.CurrentText);
            queue.Tick(3.1f, 3, 12); queue.Tick(31f, 3, 12);
            Call(chest, "TryOpen"); queue.Tick(0, 3, 12);
            Assert.IsNull(queue.CurrentKey, "재개봉은 최초 개봉이 아니므로 말하지 않는다.");
            ((Behaviour)controller).enabled = false;
            Assert.AreEqual(0, queue.PendingCount); Assert.IsNull(queue.CurrentKey);
            var opened = (Delegate)chest.GetType().GetField("Opened", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(chest);
            Assert.IsTrue(opened == null || Array.TrueForAll(opened.GetInvocationList(), d => d.Target != controller), "끄면 상자 구독도 푼다.");
            var created = (Delegate)spawner.GetType().GetField("ChestCreated", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(spawner);
            Assert.IsTrue(created == null || Array.TrueForAll(created.GetInvocationList(), d => d.Target != controller), "끄면 생성기 구독도 푼다.");
        }
        [UnityTest]
        public IEnumerator SkillLevelUpBelowMaxShowsLineButNewSkillAndLevelDownDoNot()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageFrostField.asset");
            Assert.IsTrue(skills.TryStore(definition, 3, out var index));
            queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey); Assert.AreEqual(0, queue.PendingCount, "새 스킬 획득은 레벨업이 아니다.");
            Assert.IsTrue(skills.TrySetLevel(index, 2)); queue.Tick(0, 3, 12);
            Assert.IsNull(queue.CurrentKey, "레벨이 내려가는 경우는 말하지 않는다.");
            Assert.IsTrue(skills.TrySetLevel(index, 4)); queue.Tick(0, 3, 12);
            Assert.AreEqual("SkillLevelUp", queue.CurrentKey);
            queue.Tick(3.1f, 3, 12);
            Assert.IsTrue(skills.TrySetLevel(index, 5)); queue.Tick(0, 3, 12);
            Assert.IsNull(queue.CurrentKey, "30초 쿨다운 안의 레벨업은 다시 말하지 않는다.");
            queue.Tick(30f, 3, 12);
            Assert.IsTrue(skills.TrySetLevel(index, SkillDefinition.MaxLevel)); queue.Tick(0, 3, 12);
            Assert.AreEqual("skill:" + definition.Id, queue.CurrentKey, "최고 레벨은 기존 SkillMax 대사가 말한다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator RepossessionFromSoulSpeaksOncePerRunAfterSelectionAndNotForBodySwap()
        {
            EnterBody();
            BeginPossess("Golem"); // 첫 빙의
            for (var i = 0; i < 3; i++) Call(controller, "PresentFirstPossession");
            queue.Tick(0, 3, 12); Assert.AreEqual("FirstPossession", queue.CurrentKey);
            queue.Tick(3.1f, 3, 12);
            var fromBody = Enum.Parse(Runtime("Player.PossessionKind"), "FromBody");
            var fromSoul = Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul");
            Call(controller, "OnPossessed", LoadBody("Mage"), fromBody);
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey, "몸에서 몸으로 갈아탄 경우는 말하지 않는다.");
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            Time.timeScale = 0f; // 선택창이 열린 상태
            for (var i = 0; i < 10; i++) Call(controller, "PresentRepossession");
            Assert.IsFalse(queue.Contains("Repossession"), "스킬 선택 중에는 말하지 않는다.");
            Time.timeScale = 1f;
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            queue.Tick(0, 3, 12);
            Assert.AreEqual("Repossession", queue.CurrentKey);
            Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.Repossession), queue.CurrentText);
            queue.Tick(3.1f, 3, 12); queue.Tick(40f, 3, 12);
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey, "한 런에 한 번만 말한다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator PendingRepossessionIsDroppedWhenBodyLeavesOrRunResets()
        {
            EnterBody();
            BeginPossess("Golem");
            for (var i = 0; i < 3; i++) Call(controller, "PresentFirstPossession");
            queue.Tick(0, 3, 12); queue.Tick(3.1f, 3, 12);
            var fromSoul = Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul");
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul"));
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            Assert.IsFalse(queue.Contains("Repossession"), "영혼으로 돌아가면 대기 중이던 대사는 버린다.");
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            Call(controller, "ResetRun");
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            Assert.IsFalse(queue.Contains("Repossession"), "새 런에서는 이전 런의 대기를 버린다.");
            yield return null;
        }

        // ---- #800 리뷰 반영: P1 보스 처치 대사 시점, P2 영혼 전환, 일시정지 재충전 ----
        [UnityTest]
        public IEnumerator BossDefeatedIsNotRequestedAtKillMomentAndWaitsForDefeatDialogueThenInputLock()
        {
            yield return RewireWithBossObjects();
            EnterBody(); queue.Reset(); // #800 3차 리뷰: 영혼 상태에서는 처치 대사가 없으므로 이 시험은 몸 상태에서 시작한다(의미 변경 없음, 상태만 명시).
            SetDefeatDialogue(0); // BossKilled가 불릴 때 처치 대사 화면이 이미 시작된 상태(실제 BossDefeated가 BossKilled 직전에 부른다)
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            queue.Tick(0, 3, 12);
            Assert.IsNull(queue.CurrentKey, "(a) 처치 순간에는 요청되지 않는다.");
            Assert.AreEqual(0, queue.PendingCount);
            SettleBossDefeated(30); queue.Tick(0, 3, 12);
            Assert.IsFalse(queue.Contains("BossDefeated"), "(c) 처치 대사 화면 동안 계속 기다린다.");
            SetDefeatDialogue(-1); Time.timeScale = 0f; // 대사가 끝났지만 정지·슬로우 같은 입력 잠금이 남아 있다.
            SettleBossDefeated(30);
            Assert.IsFalse(queue.Contains("BossDefeated"), "입력 잠금이 풀릴 때까지 기다린다.");
            Time.timeScale = 1f;
            SettleBossDefeated(2); Assert.IsFalse(queue.Contains("BossDefeated"), "풀린 직후에는 안정화 프레임을 기다린다.");
            SettleBossDefeated(1); queue.Tick(0, 3, 12);
            Assert.AreEqual("BossDefeated", queue.CurrentKey, "(b) 대사가 끝나고 입력 잠금이 풀린 뒤에 나온다.");
            Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.BossDefeated), queue.CurrentText);
        }
        [UnityTest]
        public IEnumerator PendingBossDefeatedIsCancelledByRunResetSoulAndFinalBoss()
        {
            yield return RewireWithBossObjects();
            SetDefeatDialogue(0);
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            Call(controller, "ResetRun"); SetDefeatDialogue(-1); SettleBossDefeated(10);
            Assert.IsFalse(queue.Contains("BossDefeated"), "(d) 대기 중 새 런이면 나오지 않는다.");
            EnterBody();
            SetDefeatDialogue(0);
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul"));
            queue.Reset(); SetDefeatDialogue(-1); SettleBossDefeated(10);
            Assert.IsFalse(queue.Contains("BossDefeated"), "영혼으로 돌아가면 처치 대사를 말하지 않는다.");
            SetDefeatDialogue(0);
            Raise(director, "BossKilled", 0, Vector2.zero, true);
            SetDefeatDialogue(-1); SettleBossDefeated(10);
            Assert.IsFalse(queue.Contains("BossDefeated"), "최종 보스는 대기도 하지 않는다.");
        }
        [UnityTest]
        public IEnumerator PauseRefillsSettleFramesOfRepossessionAndBossDefeated()
        {
            yield return RewireWithBossObjects();
            EnterBody();
            BeginPossess("Golem");
            for (var i = 0; i < 3; i++) Call(controller, "PresentFirstPossession");
            queue.Tick(0, 3, 12); queue.Tick(3.1f, 3, 12);
            var fromSoul = Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul");
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            Call(controller, "PresentRepossession"); Call(controller, "PresentRepossession"); SettleBossDefeated(2); // 안정화 프레임이 1만 남았다.
            var stateType = Runtime("Core.GameState");
            Call(controller, "OnStateChanged", Enum.Parse(stateType, "Play"), Enum.Parse(stateType, "Pause"));
            Call(controller, "OnStateChanged", Enum.Parse(stateType, "Pause"), Enum.Parse(stateType, "Play"));
            Call(controller, "PresentRepossession"); Call(controller, "PresentRepossession"); SettleBossDefeated(2);
            Assert.IsFalse(queue.Contains("Repossession"), "일시정지에서 돌아온 뒤 안정화 프레임을 새로 센다.");
            Assert.IsFalse(queue.Contains("BossDefeated"));
            Call(controller, "PresentRepossession"); SettleBossDefeated(1);
            Assert.IsTrue(queue.Contains("Repossession")); Assert.IsTrue(queue.Contains("BossDefeated"));
        }
        [UnityTest]
        public IEnumerator QueuedRepossessionIsCancelledWhenBodyIsLostBeforeItIsShown()
        {
            EnterBody();
            BeginPossess("Golem");
            for (var i = 0; i < 3; i++) Call(controller, "PresentFirstPossession");
            queue.Tick(0, 3, 12); queue.Tick(3.1f, 3, 12);
            wallet.TryAdd(100); yield return null; // 다른 대사가 표시 중이라 다시 빙의 대사는 대기열에 머문다.
            Assert.AreEqual("Shop", queue.CurrentKey);
            Call(controller, "OnPossessed", LoadBody("Mage"), Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul"));
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            Assert.IsTrue(queue.Contains("Repossession"), "대기열에 들어가 있다.");
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul")); // E로 이탈
            Assert.IsFalse(queue.Contains("Repossession"), "영혼 전환 때 취소한다.");
            for (var i = 0; i < 4; i++) { queue.Tick(3.1f, 3, 12); Assert.AreNotEqual("Repossession", queue.CurrentKey, "영혼 진입 대사 뒤에도 나오지 않는다."); }
        }

        // ---- #800 후속: 포위·원거리 위협·근접 적 접근 상황 판정 ----
        private readonly System.Collections.Generic.List<Object> spawnedAssets = new System.Collections.Generic.List<Object>();
        private static readonly BindingFlags NonPublicField = BindingFlags.Instance | BindingFlags.NonPublic;
        private static Type ScannerType => Runtime("Player.SoulMonologueSituationScanner");
        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
        private object NewSettings(Action<object> tweak = null)
        {
            var settings = Activator.CreateInstance(Runtime("Player.SoulMonologueSituationSettings"));
            tweak?.Invoke(settings);
            return settings;
        }
        private object NewScanner(Action<object> tweak = null) => Activator.CreateInstance(ScannerType, NewSettings(tweak));
        // 한 번 진행한다. 같은 호출 경로(TryUpdate)로 시험한다.
        private static bool Step(object scanner, float seconds, Vector2 playerAt, SoulMonologueSituationMask mask, out SoulMonologueCue cue)
        {
            Physics2D.SyncTransforms();
            var args = new object[] { seconds, playerAt, mask, null };
            var fired = (bool)scanner.GetType().GetMethod("TryUpdate").Invoke(scanner, args);
            cue = fired ? (SoulMonologueCue)args[3] : default;
            return fired;
        }
        private static int Stat(object scanner, string property) => (int)scanner.GetType().GetProperty(property).GetValue(scanner);
        private GameObject NewEnemy(string id, Vector2 at, bool ranged = false, bool elite = false, float attackRange = 1.25f, int colliders = 1)
        {
            var go = new GameObject(id + "@" + at); go.SetActive(false); go.transform.position = at;
            for (var i = 0; i < colliders; i++)
            {
                var host = i == 0 ? go : new GameObject("Hit" + i);
                if (i > 0) { host.transform.SetParent(go.transform, false); }
                host.AddComponent<BoxCollider2D>().size = Vector2.one * .4f;
            }
            var life = go.AddComponent<EnemyLifecycle2D>();
            go.GetComponent<Rigidbody2D>().gravityScale = 0f;
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>(); spawnedAssets.Add(definition);
            typeof(EnemyDefinition).GetField("id", NonPublicField).SetValue(definition, id);
            typeof(EnemyDefinition).GetField("attackRange", NonPublicField).SetValue(definition, attackRange);
            Assert.IsTrue(life.Configure(definition, null), "적 정의가 유효해야 한다.");
            go.GetComponent<EnemyBrain2D>().enabled = false; // 시험이 위치를 정한다.
            if (ranged) go.AddComponent(Runtime("Integration.EnemyRangedAttackAdapter"));
            if (elite)
            {
                var mark = go.AddComponent(Runtime("Mobs.MobElite"));
                mark.GetType().GetProperty("IsElite").SetValue(mark, true);
            }
            go.SetActive(true);
            return go;
        }
        private static Vector2 Around(float degrees, float radius) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * radius;
        private void SurroundWithSix(float radius = 3f)
        {
            for (var i = 0; i < 6; i++) NewEnemy("enemy.melee", Around(i * 60f + 10f, radius));
        }
        private static bool Run(object scanner, int scans, SoulMonologueSituationMask mask, out SoulMonologueCue cue, Vector2? at = null)
        {
            cue = default;
            for (var i = 0; i < scans; i++) if (Step(scanner, .25f, at ?? Vector2.zero, mask, out cue)) return true;
            return false;
        }
        [UnityTearDown]
        public IEnumerator DestroySpawnedAssets()
        {
            foreach (var asset in spawnedAssets) if (asset != null) Object.DestroyImmediate(asset);
            spawnedAssets.Clear();
            yield return null;
        }
        [UnityTest]
        public IEnumerator SurroundNeedsSustainedEnemiesInEnoughSectorsAndCountsEachEnemyOnce()
        {
            SurroundWithSix();
            var scanner = NewScanner();
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _), "0.25초: 유지 시간 전");
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _), "0.5초: 유지 시간 전");
            Assert.AreEqual(6, Stat(scanner, "LastSurroundEnemies")); Assert.AreEqual(6, Stat(scanner, "LastSurroundSectors"));
            Assert.IsTrue(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out var cue), "0.75초 유지되면 말한다.");
            Assert.AreEqual(SoulMonologueCue.Surrounded, cue);
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _), "말한 뒤에는 유지 시간을 다시 센다(반복 방지).");
            yield return null;
        }
        [UnityTest]
        public IEnumerator EnemiesPackedOnOneSideAreNotSurroundedEvenWhenManyAndMultiColliderEnemyCountsOnce()
        {
            for (var i = 0; i < 9; i++) NewEnemy("enemy.melee", Around(i * 8f, 3f)); // 0~64도: 구역 2~3개에만 몰려 있다.
            var scanner = NewScanner();
            Assert.IsFalse(Run(scanner, 8, SoulMonologueSituationMask.All, out _), "한쪽에 몰린 적은 포위가 아니다.");
            Assert.AreEqual(9, Stat(scanner, "LastSurroundEnemies")); Assert.LessOrEqual(Stat(scanner, "LastSurroundSectors"), 3);
            foreach (var go in GameObject.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(go.gameObject);
            for (var i = 0; i < 5; i++) NewEnemy("enemy.melee", Around(i * 72f + 10f, 3f), colliders: 3); // 충돌체 15개, 적 5마리, 5구역
            var second = NewScanner();
            Assert.IsFalse(Run(second, 8, SoulMonologueSituationMask.All, out _), "충돌체가 많아도 적 단위로 5마리뿐이라 6마리 기준에 못 미친다.");
            Assert.AreEqual(5, Stat(second, "LastSurroundEnemies"), "여러 충돌체를 가진 같은 적은 한 번만 센다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator SurroundIgnoresFarEnemiesDeadEnemiesAndBosses()
        {
            for (var i = 0; i < 3; i++) NewEnemy("enemy.melee", Around(i * 120f, 3f));
            for (var i = 0; i < 3; i++) NewEnemy("enemy.melee", Around(i * 120f + 60f, 8f)); // 반경 6 밖
            var boss = NewEnemy("boss.mid", Around(30f, 3f)); var dead = NewEnemy("enemy.melee", Around(150f, 3f));
            dead.GetComponent<EnemyHealth>().TryTakeDamage(new SoulShift.Combat.DamageInfo(99999f, null));
            var scanner = NewScanner();
            Assert.IsFalse(Run(scanner, 8, SoulMonologueSituationMask.All, out _));
            Assert.AreEqual(3, Stat(scanner, "LastSurroundEnemies"), "반경 안의 살아 있는 일반 적만 센다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator RangedThreatNeedsAliveRangedRoleNormalEnemyWithOthersNearby()
        {
            NewEnemy("enemy.mage", Around(20f, 5f), ranged: true);
            var scanner = NewScanner();
            Assert.IsFalse(Run(scanner, 8, SoulMonologueSituationMask.All, out _), "주변에 다른 적이 없으면 말하지 않는다.");
            NewEnemy("enemy.melee", Around(200f, 4f));
            for (var i = 0; i < 3; i++) Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _));
            Assert.IsTrue(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out var cue), "1초 유지되면 말한다.");
            Assert.AreEqual(SoulMonologueCue.RangedThreat, cue);
            yield return null;
        }
        [UnityTest]
        public IEnumerator RangedThreatIgnoresEliteBossAndEnemiesWithoutRangedRoleInfo()
        {
            NewEnemy("enemy.melee", Around(200f, 4f));
            NewEnemy("enemy.mage", Around(20f, 5f), ranged: true, elite: true); // 엘리트 제외
            NewEnemy("boss.ranged", Around(40f, 5f), ranged: true);             // 보스 제외
            NewEnemy("enemy.mage", Around(60f, 5f));                            // 이름이 mage여도 원거리 역할 정보(어댑터)가 없으면 무시
            var scanner = NewScanner();
            Assert.IsFalse(Run(scanner, 12, SoulMonologueSituationMask.All, out _));
            Assert.AreEqual(0, Stat(scanner, "LastRangedThreats"));
            yield return null;
        }
        [UnityTest]
        public IEnumerator RangedThreatIgnoresRangedEnemyBeyondScreenDistance()
        {
            NewEnemy("enemy.melee", Around(200f, 4f));
            NewEnemy("enemy.mage", Around(20f, 12f), ranged: true);
            Assert.IsFalse(Run(NewScanner(), 12, SoulMonologueSituationMask.All, out _));
            yield return null;
        }
        // 근접 적 두 마리가 한 간격(0.5초)마다 step만큼 플레이어 쪽으로 움직인다. 첫 간격은 비교할 이전 위치가 없다.
        private bool RunApproach(object scanner, GameObject[] enemies, float stepTowardPlayer, int intervals, Vector2 player, Vector2 playerStepPerInterval, out SoulMonologueCue cue)
        {
            cue = default;
            for (var interval = 0; interval < intervals; interval++)
            {
                if (interval > 0)
                {
                    foreach (var enemy in enemies)
                    {
                        var toPlayer = (player - (Vector2)enemy.transform.position).normalized;
                        enemy.transform.position += (Vector3)(toPlayer * stepTowardPlayer);
                    }
                    player += playerStepPerInterval;
                }
                Physics2D.SyncTransforms();
                for (var half = 0; half < 2; half++) if (Step(scanner, .25f, player, SoulMonologueSituationMask.MeleeApproach, out cue)) return true;
            }
            return false;
        }
        [UnityTest]
        public IEnumerator MeleeApproachNeedsMeleeEnemiesClosingOutsideAttackRangeForOneSecond()
        {
            var enemies = new[] { NewEnemy("enemy.melee", new Vector2(6f, 0f)), NewEnemy("enemy.melee", new Vector2(-6f, 1f)) };
            var early = NewScanner();
            // 간격 1: 이전 기록 없음, 간격 2: 0.5초 유지 → 1초 전이라 말하지 않는다.
            Assert.IsFalse(RunApproach(early, enemies, .5f, 2, Vector2.zero, Vector2.zero, out _), "1초가 되기 전에는 말하지 않는다.");
            Assert.AreEqual(2, Stat(early, "LastMeleeApproachers"));
            enemies[0].transform.position = new Vector2(6f, 0f); enemies[1].transform.position = new Vector2(-6f, 1f);
            var scanner = NewScanner();
            // 간격 3에서 1.0초 유지 → 말한다.
            Assert.IsTrue(RunApproach(scanner, enemies, .5f, 3, Vector2.zero, Vector2.zero, out var cue)); Assert.AreEqual(SoulMonologueCue.MeleeApproach, cue);
            yield return null;
        }
        [UnityTest]
        public IEnumerator MeleeApproachIgnoresEnemiesInsideAttackRangeGrowingDistanceAndPlayerOnlyMovement()
        {
            // (1) 공격 사거리(1.25) 안에서 다가오는 적은 제외
            var close = new[] { NewEnemy("enemy.melee", new Vector2(1.2f, 0f)), NewEnemy("enemy.melee", new Vector2(-1.2f, .1f)) };
            Assert.IsFalse(RunApproach(NewScanner(), close, .4f, 6, Vector2.zero, Vector2.zero, out _), "사거리 안은 제외");
            foreach (var go in close) Object.DestroyImmediate(go);
            // (2) 거리가 늘어나는 적은 제외
            var away = new[] { NewEnemy("enemy.melee", new Vector2(3f, 0f)), NewEnemy("enemy.melee", new Vector2(-3f, .1f)) };
            Assert.IsFalse(RunApproach(NewScanner(), away, -.5f, 6, Vector2.zero, Vector2.zero, out _), "멀어지면 제외");
            foreach (var go in away) Object.DestroyImmediate(go);
            // (3) 적은 제자리이고 플레이어만 다가가는 경우는 제외(플레이어 이동량을 뺀 적의 이동만 본다)
            var still = new[] { NewEnemy("enemy.melee", new Vector2(9f, 0f)), NewEnemy("enemy.melee", new Vector2(9f, 1f)) };
            var scanner = NewScanner(settings => SetField(settings, "meleeRadius", 12f));
            Assert.IsFalse(RunApproach(scanner, still, 0f, 8, Vector2.zero, new Vector2(.6f, 0f), out _), "플레이어만 움직인 접근은 제외");
            Assert.AreEqual(0, Stat(scanner, "LastMeleeApproachers"));
            yield return null;
        }
        [UnityTest]
        public IEnumerator MeleeApproachIgnoresRangedRoleEnemies()
        {
            var enemies = new[] { NewEnemy("enemy.mage", new Vector2(6f, 0f), ranged: true), NewEnemy("enemy.mage", new Vector2(-6f, 1f), ranged: true) };
            Assert.IsFalse(RunApproach(NewScanner(), enemies, .5f, 6, Vector2.zero, Vector2.zero, out _));
            yield return null;
        }
        [UnityTest]
        public IEnumerator WhenSeveralSituationsHoldOnlyOneIsQueuedBySurroundRangedMeleePriority()
        {
            // 세 상황이 같은 검색에서 모두 유지 시간을 채우도록 맞춘다(포위·원거리 0.75초, 근접 0.5초, 근접 비교 간격 0.25초).
            void Quick(object settings)
            {
                SetField(settings, "surroundSustain", .75f); SetField(settings, "rangedSustain", .75f);
                SetField(settings, "meleeSustain", .5f); SetField(settings, "meleeSampleInterval", .25f);
            }
            var melee = new GameObject[5];
            for (var i = 0; i < 5; i++) melee[i] = NewEnemy("enemy.melee", Around(i * 72f + 10f, 3f));
            NewEnemy("enemy.mage", Around(40f, 4f), ranged: true);
            var expected = new[] { SoulMonologueCue.Surrounded, SoulMonologueCue.RangedThreat, SoulMonologueCue.MeleeApproach };
            var masks = new[]
            {
                SoulMonologueSituationMask.All,
                SoulMonologueSituationMask.RangedThreat | SoulMonologueSituationMask.MeleeApproach,
                SoulMonologueSituationMask.MeleeApproach
            };
            for (var m = 0; m < masks.Length; m++)
            {
                for (var i = 0; i < 5; i++) melee[i].transform.position = Around(i * 72f + 10f, 3f);
                var scanner = NewScanner(Quick);
                SoulMonologueCue cue = default; var fired = false; var firedAt = 0;
                for (var scan = 0; scan < 3 && !fired; scan++)
                {
                    if (scan > 0) foreach (var enemy in melee) enemy.transform.position -= enemy.transform.position.normalized * .3f; // 적이 플레이어 쪽으로 다가온다.
                    fired = Step(scanner, .25f, Vector2.zero, masks[m], out cue); firedAt = scan + 1;
                }
                Assert.IsTrue(fired, "마스크 " + m); Assert.AreEqual(3, firedAt, "세 상황이 모두 3번째 검색에서 채워진다.");
                Assert.AreEqual(expected[m], cue, "동시에 참이면 포위 > 원거리 > 근접 순서로 하나만 낸다.");
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator ScannerResetClearsHeldTimeAndRearmsFullSustain()
        {
            SurroundWithSix();
            var scanner = NewScanner();
            Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _); Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _);
            scanner.GetType().GetMethod("Reset").Invoke(scanner, null);
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _), "초기화 뒤에는 유지 시간을 처음부터 센다.");
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _));
            Assert.IsTrue(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out _));
            yield return null;
        }

        // 실제 연결 경로: 컨트롤러 LateUpdate → 판정 → 큐. 유지 시간·주기는 짧게 줄여 프레임 수를 줄인다(판정 규칙 자체는 위의 판정기 시험이 정확한 값으로 본다).
        private object SituationSettings => controller.GetType().GetField("situation", NonPublicField).GetValue(controller);
        private void FastSituations()
        {
            var settings = SituationSettings;
            SetField(settings, "scanInterval", 0f); SetField(settings, "surroundSustain", 0f); // scanInterval 0: 프레임이 매우 짧은 배치 실행에서도 프레임마다 검색한다.
            SetField(settings, "rangedSustain", 0f); SetField(settings, "meleeSustain", 0f);
            SetField(settings, "sharedGap", 0f); // #800 4차 리뷰: 공유 간격 20초가 기존 시험(상황 하나씩)을 가리지 않게 끈다. 공유 간격 시험은 값을 따로 정한다.
        }
        private IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
        [UnityTest]
        public IEnumerator SurroundedLineComesThroughControllerWithSixtySecondCooldown()
        {
            EnterBody(); FastSituations(); SurroundWithSix();
            yield return Frames(30);
            Assert.AreEqual("Surrounded", queue.CurrentKey);
            Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.Surrounded), queue.CurrentText);
            queue.Tick(3.1f, 3, 12); yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "같은 상황이 지속되는 동안 쿨다운(60초) 안에는 다시 말하지 않는다.");
            queue.Tick(50f, 3, 12); yield return Frames(10);
            Assert.IsFalse(queue.Contains("Surrounded"), "처음 말한 뒤 60초가 되기 전(약 53초)");
            queue.Tick(8f, 3, 12); yield return Frames(30);
            Assert.IsTrue(queue.Contains("Surrounded"), "60초 뒤에는 상황이 이어지면 다시 말한다.");
        }
        private void EnterBodyOf(string id) { var d = LoadBody(id); Assert.IsNotNull(d); Assert.AreEqual(true, Call(player, "EnterBody", d)); queue.Reset(); }
        private void SetHpRatio(float ratio) =>
            player.GetType().GetProperty("CurrentHp").SetValue(player, (float)player.GetType().GetProperty("MaxHp").GetValue(player) * ratio);
        private const string GolemLineText = "이대로는 오래 못 버텨… 공격을 견딜 단단한 몸이 있다면.";
        [UnityTest] public IEnumerator SurroundKnightAtExactlyHalfHpGivesGolemLineOnly() => SurroundCase("Warrior", .5f, true); // 기사(포위 대사가 생략되는 몸)여도 골렘 대사
        [UnityTest] public IEnumerator SurroundMageAtLowHpGivesGolemLine() => SurroundCase("Mage", .4f, true);
        [UnityTest] public IEnumerator SurroundGolemBodyAtLowHpGivesNormalSurroundLine() => SurroundCase("Golem", .4f, false);
        [UnityTest] public IEnumerator SurroundMageAboveHalfHpGivesNormalSurroundLine() => SurroundCase("Mage", .51f, false);
        [UnityTest] public IEnumerator SurroundKnightAboveHalfHpGivesNothing() => SurroundCase("Warrior", .51f, false);
        private IEnumerator SurroundCase(string body, float ratio, bool golem)
        {
            EnterBodyOf(body); SetHpRatio(ratio); FastSituations(); SurroundWithSix();
            yield return Frames(30);
            var knightFull = body == "Warrior" && ratio > .5f;
            if (knightFull) { Assert.IsNull(queue.CurrentKey); yield break; }
            Assert.AreEqual("Surrounded", queue.CurrentKey, "두 변형은 한 슬롯(같은 키)이다.");
            Assert.AreEqual(golem ? GolemLineText : SoulMonologueCatalog.Text(SoulMonologueCue.Surrounded), queue.CurrentText);
            queue.Tick(3.1f, 3, 12); yield return Frames(10);
            Assert.IsFalse(queue.Contains("Surrounded"), "한 번에 하나만 나온다(둘 다 나오지 않는다).");
        }
        [UnityTest]
        public IEnumerator SurroundVariantsShareSixtySecondCooldownEvenWhenHpChanges()
        {
            EnterBodyOf("Mage"); SetHpRatio(.4f); FastSituations(); SurroundWithSix();
            yield return Frames(30);
            Assert.AreEqual(GolemLineText, queue.CurrentText);
            queue.Tick(3.1f, 3, 12); SetHpRatio(1f); yield return Frames(30);
            Assert.IsFalse(queue.Contains("Surrounded"), "HP가 회복돼도 60초 안에는 포위 대사를 다시 내지 않는다.");
            queue.Tick(50f, 3, 12); SetHpRatio(.4f); yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "60초 전에는 골렘 대사도 다시 내지 않는다.");
            queue.Tick(8f, 3, 12); SetHpRatio(1f); yield return Frames(30);
            Assert.AreEqual("Surrounded", queue.CurrentKey); Assert.AreEqual(SoulMonologueCatalog.Text(SoulMonologueCue.Surrounded), queue.CurrentText, "60초 뒤에는 현재 HP에 맞는 변형이 나온다.");
        }
        [UnityTest]
        public IEnumerator GolemLineWaitsDuringBossDialogueCancelsOnSoulAndClearsOnNewRun()
        {
            yield return RewireWithBossObjects();
            EnterBodyOf("Mage"); SetHpRatio(.4f); FastSituations(); SurroundWithSix();
            SetDefeatDialogue(0); yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "대사 화면 중에는 대기.");
            SetDefeatDialogue(-1); Time.timeScale = 0f; yield return new WaitForSecondsRealtime(.1f);
            Assert.IsFalse(queue.Contains("Surrounded"), "입력 잠금 중에는 대기.");
            Time.timeScale = 1f; yield return Frames(30);
            Assert.AreEqual(GolemLineText, queue.CurrentText);
            // 대기열에 들어간 새 큐는 영혼 전환 때 취소된다.
            queue.Request("Surrounded", GolemLineText, 30, 60f, false, 6f, false);
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul"));
            Assert.IsFalse(queue.Contains("Surrounded"), "영혼 전환 때 포위 슬롯(골렘 변형 포함) 취소.");
            // 새 런에서 초기화되어 쿨다운도 사라진다.
            Call(controller, "ResetRun"); Assert.IsFalse(queue.Contains("Surrounded"));
            Assert.IsTrue(queue.Request("Surrounded", GolemLineText, 30, 60f, false, 6f, false), "새 런에서는 쿨다운이 초기화된다.");
        }
        [UnityTest]
        public IEnumerator MeleeApproachShowsNewWordingThroughController()
        {
            Assert.AreEqual("저것들이 다가오고 있어… 닿기 전에 멀리서 처치할 수 있는 몸이라면.", view_TextForMelee());
            yield return null;
        }
        private string view_TextForMelee() => (string)Call(controller.GetType().GetField("view", NonPublicField).GetValue(controller), "TextFor", SoulMonologueCue.MeleeApproach);
        [UnityTest]
        public IEnumerator SituationsAreNotJudgedForSoulOrWhenCurrentBodyAlreadyFits()
        {
            FastSituations(); SurroundWithSix();
            yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "영혼 상태에서는 판정하지 않는다.");
            var knight = LoadBody("Warrior"); Assert.IsNotNull(knight);
            Assert.AreEqual(true, Call(player, "EnterBody", knight)); queue.Reset();
            yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "이미 범위 공격 몸(기사)이면 포위 추천 문구를 내지 않는다.");
        }
        [UnityTest]
        public IEnumerator SituationsWaitDuringBossDialogueAndRunResetClearsScanner()
        {
            yield return RewireWithBossObjects();
            EnterBody(); FastSituations(); SurroundWithSix();
            SetDefeatDialogue(0);
            yield return Frames(20);
            Assert.IsFalse(queue.Contains("Surrounded"), "처치 대사 화면 중에는 판정하지 않는다.");
            SetDefeatDialogue(-1);
            Time.timeScale = 0f; yield return new WaitForSecondsRealtime(.1f);
            Assert.IsFalse(queue.Contains("Surrounded"), "입력 잠금 중에는 판정하지 않는다.");
            Time.timeScale = 1f; yield return Frames(30);
            Assert.IsTrue(queue.Contains("Surrounded"), "풀리면 판정한다.");
        }

        // ---- #800 3차 리뷰 반영 ----
        // 1) 쿨다운 인식 판정 + 선택된 상황의 유지 시간만 지움
        [UnityTest]
        public IEnumerator ScannerKeepsOtherSituationsHeldTimeWhenOneIsSelected()
        {
            void Quick(object settings) { SetField(settings, "surroundSustain", .75f); SetField(settings, "rangedSustain", .75f); }
            for (var i = 0; i < 5; i++) NewEnemy("enemy.melee", Around(i * 72f + 10f, 3f));
            NewEnemy("enemy.mage", Around(40f, 4f), ranged: true);
            var scanner = NewScanner(Quick);
            SoulMonologueCue cue = default; var fired = false;
            for (var scan = 0; scan < 3 && !fired; scan++) fired = Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.All, out cue);
            Assert.IsTrue(fired); Assert.AreEqual(SoulMonologueCue.Surrounded, cue, "셋 다 허용이면 기존대로 포위 하나만 낸다.");
            // 포위가 쿨다운이라 허용에서 빠진 상태: 원거리의 유지 시간은 지워지지 않았으므로 다음 검색에서 바로 낸다.
            Assert.IsTrue(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.RangedThreat | SoulMonologueSituationMask.MeleeApproach, out cue),
                "선택되지 않은 원거리 위협의 유지 시간이 보존돼 다시 처음부터 세지 않는다.");
            Assert.AreEqual(SoulMonologueCue.RangedThreat, cue);
            Assert.IsFalse(Step(scanner, .25f, Vector2.zero, SoulMonologueSituationMask.RangedThreat | SoulMonologueSituationMask.MeleeApproach, out _), "선택된 상황의 유지 시간은 지워진다.");
            yield return null;
        }
        [UnityTest]
        public IEnumerator RangedThreatComesThroughControllerWhileSurroundIsCoolingDownAndStillTrue()
        {
            EnterBodyOf("Mage"); FastSituations();
            SetField(SituationSettings, "rangedSustain", .3f); // 원거리는 실제로 시간을 채워야 한다(포위는 바로 선택돼 쿨다운에 들어간다).
            SurroundWithSix(); NewEnemy("enemy.mage", Around(40f, 4f), ranged: true);
            yield return Frames(5);
            Assert.AreEqual("Surrounded", queue.CurrentKey, "먼저 포위가 나온다.");
            Assert.IsFalse(queue.Contains("RangedThreat"));
            // #800 4차 리뷰: 상황 대사가 표시 중이면 다른 상황은 판정하지 않는다(한 번에 하나). 단언은 그대로이고, 포위 대사가 끝나고
            // (queue.Tick 3.1초) 공유 간격이 지난 뒤(FastSituations가 시험 설정으로 0초) 원거리 위협이 나오는 것으로 범위를 갱신했다.
            queue.Tick(3.1f, 3, 12);
            yield return new WaitForSecondsRealtime(1.2f); yield return Frames(5);
            Assert.IsTrue(queue.Contains("RangedThreat"), "포위가 쿨다운 중이어도 조건이 계속 참인 동안 원거리 위협이 유지 시간을 채워 나온다.");
        }
        // 2) 폼 전환·빙의 때 모든 상황 대사를 취소
        private static readonly SoulMonologueCue[] SituationCues = { SoulMonologueCue.Surrounded, SoulMonologueCue.SurroundedLowHp, SoulMonologueCue.RangedThreat, SoulMonologueCue.MeleeApproach };
        // 큐 키는 Surrounded/SurroundedLowHp/RangedThreat/MeleeApproach 각각. 같은 문구를 두 키로 넣으면 대기열이 합치므로 키마다 다른 문구를 쓴다.
        private void RequestPendingSituation(SoulMonologueCue cue) =>
            Assert.IsTrue(queue.Request(cue.ToString(), SoulMonologueCatalog.Text(cue), 30, 60f, false, 6f, false), cue + " 대기");
        [Test]
        public void EverySituationKeyIsCancelledWhenFormChangesAndStaysHidden([ValueSource(nameof(SituationCues))] SoulMonologueCue cue, [Values("Soul", "Body")] string form)
        {
            queue.Request("hold", "hold", 20, 0); queue.Tick(0, 3, 12); // 다른 대사가 표시 중이라 상황 대사는 대기열에 머문다.
            RequestPendingSituation(cue); Assert.IsTrue(queue.Contains(cue.ToString()));
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), form));
            Assert.IsFalse(queue.Contains(cue.ToString()), "폼 전환(" + form + ") 때 " + cue + " 취소");
            for (var i = 0; i < 4; i++) { queue.Tick(3.1f, 3, 12); Assert.AreNotEqual(cue.ToString(), queue.CurrentKey, "이후에도 표시되지 않는다."); }
        }
        [Test]
        public void EverySituationKeyIsCancelledWhenPossessingAnotherBodyAndStaysHidden([ValueSource(nameof(SituationCues))] SoulMonologueCue cue, [Values("FromSoul", "FromBody")] string kind)
        {
            queue.Request("hold", "hold", 20, 0); queue.Tick(0, 3, 12);
            RequestPendingSituation(cue);
            Call(controller, "OnPossessed", LoadBody("Mage"), Enum.Parse(Runtime("Player.PossessionKind"), kind));
            Assert.IsFalse(queue.Contains(cue.ToString()), "빙의(" + kind + ") 때 " + cue + " 취소");
            for (var i = 0; i < 4; i++) { queue.Tick(3.1f, 3, 12); Assert.AreNotEqual(cue.ToString(), queue.CurrentKey, "이후에도 표시되지 않는다."); }
        }
        // 4) 다시 빙의 "런당 1회"는 표시된 시점에 기록
        [UnityTest]
        public IEnumerator RepossessionCancelledWhileWaitingIsSpokenOnNextPossessionThenOnlyOnceAfterShown()
        {
            EnterBody(); BeginPossess("Golem");
            for (var i = 0; i < 3; i++) Call(controller, "PresentFirstPossession");
            queue.Tick(0, 3, 12); queue.Tick(3.1f, 3, 12);
            var fromSoul = Enum.Parse(Runtime("Player.PossessionKind"), "FromSoul");
            wallet.TryAdd(100); yield return null; Assert.AreEqual("Shop", queue.CurrentKey); // 다시 빙의 대사는 대기열에 머문다.
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            Assert.IsTrue(queue.Contains("Repossession"), "요청되어 대기 중");
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul")); // 표시되기 전에 취소
            Assert.IsFalse(queue.Contains("Repossession"));
            queue.Reset(); EnterBody();
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            queue.Tick(0, 3, 12);
            Assert.AreEqual("Repossession", queue.CurrentKey, "표시된 적이 없으므로 다음 빙의에서 다시 나온다.");
            queue.Tick(3.1f, 3, 12); queue.Tick(40f, 3, 12);
            Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            for (var i = 0; i < 3; i++) Call(controller, "PresentRepossession");
            queue.Tick(0, 3, 12); Assert.IsNull(queue.CurrentKey, "한 번 표시된 뒤에는 그 런에서 다시 나오지 않는다.");
            Call(controller, "ResetRun"); Call(controller, "OnPossessed", LoadBody("Mage"), fromSoul);
            yield return null;
        }
        // 5) 영혼 상태에서는 보스 처치 대사를 내지 않는다
        private bool BossDefeatedPendingFlag => (bool)controller.GetType().GetField("bossDefeatedPending", NonPublicField).GetValue(controller);
        [UnityTest]
        public IEnumerator BossKilledWhileSoulSpeaksNothingButBodyStillDoes()
        {
            yield return RewireWithBossObjects();
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            Assert.IsFalse(BossDefeatedPendingFlag, "영혼 상태에서는 대기를 세우지 않는다.");
            SettleBossDefeated(10); queue.Tick(0, 3, 12);
            Assert.IsFalse(queue.Contains("BossDefeated"), "영혼 상태에서 처치 → 대사 없음");
            EnterBody();
            Raise(director, "BossKilled", 0, Vector2.zero, false);
            Assert.IsTrue(BossDefeatedPendingFlag); SettleBossDefeated(); queue.Tick(0, 3, 12);
            Assert.AreEqual("BossDefeated", queue.CurrentKey, "몸 상태에서는 기존대로 나온다.");
        }
        [UnityTest]
        public IEnumerator PendingBossDefeatedIsDroppedAtPresentTimeWhenPlayerIsSoul()
        {
            yield return RewireWithBossObjects();
            // 폼 전환 이벤트 없이 대기만 남은 상태(표시 직전 확인): 영혼이면 표시하지 않고 대기를 버린다.
            controller.GetType().GetField("bossDefeatedPending", NonPublicField).SetValue(controller, true);
            SettleBossDefeated(10); queue.Tick(0, 3, 12);
            Assert.IsFalse(queue.Contains("BossDefeated")); Assert.IsFalse(BossDefeatedPendingFlag);
        }
        // ---- #800 4차 리뷰 반영 ----
        // 영혼 전환 때 대기열의 보스 처치 대사 취소
        [UnityTest]
        public IEnumerator BossDefeatedWaitingBehindOtherLineIsCancelledWhenBodyCollapsesToSoul()
        {
            yield return RewireWithBossObjects();
            EnterBody(); queue.Reset();
            queue.Request("hold", "hold", 20, 0); queue.Tick(0, 3, 12); // 다른 대사가 표시 중이라 처치 대사는 대기열에서 기다린다.
            Raise(director, "BossKilled", 0, Vector2.zero, false); SettleBossDefeated();
            Assert.IsTrue(queue.Contains("BossDefeated"), "처치 대사가 대기열에서 기다리는 중");
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul"));
            Assert.IsFalse(queue.Contains("BossDefeated"), "영혼 전환 때 대기 중인 처치 대사를 취소한다.");
            for (var i = 0; i < 4; i++) { queue.Tick(3.1f, 3, 12); Assert.AreNotEqual("BossDefeated", queue.CurrentKey, "영혼 진입 대사 뒤에도 처치 대사는 나오지 않는다."); }
        }
        // 상황 대사는 한 번에 하나만: 공유 간격
        private void SetSharedGap(float seconds) => SetField(SituationSettings, "sharedGap", seconds);
        [UnityTest]
        public IEnumerator OnlyFirstSituationComesWhileConditionsStayTrueUntilSharedGapPasses()
        {
            EnterBodyOf("Mage"); FastSituations(); SetSharedGap(10f); // 마법사: 포위·원거리 위협이 허용된다(근접 접근은 몸에 맞아 판정하지 않는다).
            SurroundWithSix(); NewEnemy("enemy.mage", Around(40f, 4f), ranged: true);
            yield return Frames(10);
            Assert.AreEqual("Surrounded", queue.CurrentKey, "우선순위가 가장 높은 포위가 먼저 나온다.");
            queue.Tick(3.1f, 3, 12); yield return Frames(30);
            Assert.IsFalse(queue.Contains("RangedThreat"), "공유 간격(10초) 안에는 조건이 계속 참이어도 다른 상황이 나오지 않는다.");
            queue.Tick(5f, 3, 12); yield return Frames(30);
            Assert.IsFalse(queue.Contains("RangedThreat"), "표시 뒤 약 8초: 아직 공유 간격 안");
            queue.Tick(2.5f, 3, 12); yield return Frames(30);
            Assert.IsTrue(queue.Contains("RangedThreat"), "공유 간격이 지나면 다음 우선순위 상황(원거리 위협)이 나온다. 포위는 60초 쿨다운이라 다시 나오지 않는다.");
            Assert.IsFalse(queue.Contains("Surrounded"));
        }
        [UnityTest]
        public IEnumerator SituationLineInQueueStopsSustainFromAccumulating()
        {
            EnterBodyOf("Mage"); FastSituations(); SetField(SituationSettings, "surroundSustain", .5f);
            queue.Request("hold", "hold", 20, 0); queue.Tick(0, 3, 12);                                             // 다른 대사가 표시 중
            Assert.IsTrue(queue.Request("RangedThreat", SoulMonologueCatalog.Text(SoulMonologueCue.RangedThreat), 30, 60f, false, 6f, false)); // 상황 대사가 대기열에 있다.
            SurroundWithSix();
            yield return new WaitForSecondsRealtime(.8f); yield return Frames(3);                                   // 유지 시간(.5초)보다 오래 조건이 참이었다.
            Assert.IsFalse(queue.Contains("Surrounded"), "상황 대사가 대기열에 있는 동안에는 다른 상황이 유지 시간을 쌓지 않는다.");
            queue.Cancel("RangedThreat"); queue.Tick(3.1f, 3, 12);                                                  // 대사가 끝난 직후
            yield return Frames(2);
            Assert.IsFalse(queue.Contains("Surrounded"), "끝난 직후 곧바로 튀어나오지 않고 유지 시간을 처음부터 센다.");
            yield return new WaitForSecondsRealtime(.8f); yield return Frames(3);
            Assert.IsTrue(queue.Contains("Surrounded"), "유지 시간을 다시 채우면 나온다.");
        }
        [UnityTest]
        public IEnumerator SharedGapSurvivesFormChangeButNewRunClearsIt()
        {
            EnterBodyOf("Mage"); FastSituations(); SetSharedGap(100f);
            SurroundWithSix(); NewEnemy("enemy.mage", Around(40f, 4f), ranged: true);
            yield return Frames(10);
            Assert.AreEqual("Surrounded", queue.CurrentKey);
            queue.Tick(3.1f, 3, 12);
            // 영혼 전환·몸 복귀(빙의)로는 기록을 지우지 않는다: 직후에 다른 상황 대사가 바로 나오지 않는다.
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Soul"));
            Call(controller, "OnFormChanged", Enum.Parse(Runtime("Player.PlayerForm"), "Body"));
            yield return Frames(30);
            Assert.IsFalse(queue.Contains("RangedThreat"), "폼 전환 뒤에도 공유 간격이 이어진다.");
            Call(controller, "ResetRun"); yield return Frames(30);
            Assert.IsTrue(queue.Contains("Surrounded") || queue.Contains("RangedThreat"), "새 런에서는 공유 간격 기록이 초기화돼 상황 대사가 다시 나온다.");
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
