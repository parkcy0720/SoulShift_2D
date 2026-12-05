using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Player.Monologue;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    public sealed class SoulMonologuePolicyTests
    {
        [Test]
        public void ConditionMustLeaveBeforeItCanRiseAgain()
        {
            var q = new SoulMonologueQueue();
            Assert.IsTrue(q.Rising("hp", true));
            Assert.IsFalse(q.Rising("hp", true));
            Assert.IsFalse(q.Rising("hp", false));
            Assert.IsTrue(q.Rising("hp", true));
        }
        [Test]
        public void ThreeSecondsThenHidden()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 12); q.Tick(0, 3, 12);
            q.Tick(2.99f, 3, 12); Assert.AreEqual("a", q.CurrentText);
            q.Tick(.02f, 3, 12); Assert.IsNull(q.CurrentText);
        }
        [Test]
        public void RepeatGapDoesNotAutomaticallyReplayRejectedEvent()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 12); q.Tick(0, 3, 12); q.Tick(3, 3, 12);
            Assert.IsFalse(q.Request("a", "a", 20, 12));
            q.Tick(20, 3, 12); Assert.IsNull(q.CurrentText);
            Assert.IsTrue(q.Request("a", "a", 20, 12));
        }
        [Test]
        public void OncePerRunSurvivesCooldownButResetsOnNewRun()
        {
            var q = new SoulMonologueQueue(); q.Request("shop", "shop", 20, 0, true); q.Tick(0, 3, 12); q.Tick(100, 3, 12);
            Assert.IsFalse(q.Request("shop", "shop", 20, 0, true));
            q.Reset(); Assert.IsTrue(q.Request("shop", "shop", 20, 0, true));
        }
        [Test]
        public void HigherPrioritySoulReplacesOrdinaryHint()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 0); q.Tick(0, 3, 12);
            q.Request("soul", "soul", 100, 0); q.Tick(0, 3, 12); Assert.AreEqual("soul", q.CurrentText);
        }
        [Test]
        public void PendingDangerGoesBeforeOrdinaryHint()
        {
            var q = new SoulMonologueQueue(); q.Request("shop", "shop", 20, 0); q.Request("hp", "hp", 80, 0);
            q.Tick(0, 3, 12); Assert.AreEqual("hp", q.CurrentKey);
        }
        [Test]
        public void ObsoleteBodyWarningCanBeCancelledBeforeSoulTransition()
        {
            var q = new SoulMonologueQueue(); q.Request("hp", "hp", 80, 0); q.Tick(0, 3, 12);
            q.Cancel("hp"); Assert.IsNull(q.CurrentText); Assert.AreEqual(0, q.PendingCount);
        }
        [Test]
        public void RepeatedContinuousDamageCannotFillQueue()
        {
            var q = new SoulMonologueQueue();
            for (var i = 0; i < 100; i++) q.Request("lava", "lava", 20, 12);
            Assert.AreEqual(1, q.PendingCount);
        }
        [Test]
        public void SimultaneousGrowthMessagesAreCoalescedAndBothRecorded()
        {
            var q = new SoulMonologueQueue(); q.Request("stack", "강해진 기분이야!", 20, 0, true);
            Assert.IsFalse(q.Request("skill", "강해진 기분이야!", 20, 0, true));
            Assert.AreEqual(1, q.PendingCount);
            q.Tick(0, 3, 12); q.Tick(3, 3, 12);
            Assert.IsFalse(q.Request("skill", "강해진 기분이야!", 20, 0, true));
        }
        [Test]
        public void OldOrdinaryHintExpiresWhileOncePerRunInformationRemains()
        {
            var q = new SoulMonologueQueue(); q.Request("boss", "boss", 120, 0); q.Tick(0, 30, 12);
            q.Request("map", "map", 20, 0); q.Request("first", "first", 20, 0, true);
            q.Tick(13, 3, 12); Assert.AreEqual(1, q.PendingCount);
            q.Tick(18, 3, 12); Assert.AreEqual("first", q.CurrentKey);
        }
        [Test]
        public void ZeroElapsedTimePreservesTimerAndCooldownDuringPause()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 12); q.Tick(0, 3, 12);
            for (var i = 0; i < 200; i++) q.Tick(0, 3, 12);
            Assert.AreEqual(3, q.Remaining);
        }
        [Test]
        public void FlushClearsLinesButKeepsCooldown()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 30); q.Tick(0, 5, 12);
            q.Request("b", "b", 20, 0); q.Flush();
            Assert.IsNull(q.CurrentText); Assert.AreEqual(0, q.PendingCount); Assert.IsFalse(q.IsShowing);
            Assert.IsFalse(q.Request("a", "a2", 20, 30), "쿨다운은 유지");
        }
        [Test]
        public void HintOutranksOrdinaryPendingLineButDoesNotInterruptCurrent()
        {
            var hint = SoulMonologueCatalog.Priority(SoulMonologueCue.LavaHurt);
            Assert.AreEqual(SoulMonologueCatalog.HintPriority, hint);
            Assert.Greater(hint, SoulMonologueCatalog.Priority(SoulMonologueCue.Wave));
            Assert.Less(hint, SoulMonologueCatalog.Priority(SoulMonologueCue.LowHp), "위험 경고보다는 낮다");
            var q = new SoulMonologueQueue(); q.Request("boss", "boss", 20, 0); q.Tick(0, 5, 12);
            q.Request("wave", "wave", SoulMonologueCatalog.Priority(SoulMonologueCue.Wave), 0);
            q.Request("lava", "lava", hint, 0);
            Assert.AreEqual("boss", q.CurrentKey, "표시 중인 대사는 끊지 않는다");
            q.Tick(5.1f, 5, 12); Assert.AreEqual("lava", q.CurrentKey, "먼저 들어온 일반 대사보다 힌트가 먼저");
        }
        [Test]
        public void HintWaitsBehindCurrentLineWithinMaxWait()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 0); q.Tick(0, 5, 12);
            Assert.IsTrue(q.Request("hint", "hint", 50, 30, false, 6f));
            q.Tick(5.1f, 5, 12); Assert.AreEqual("hint", q.CurrentKey);
        }
        [Test]
        public void HintThatExpiresUnseenGivesBackItsCooldown()
        {
            var q = new SoulMonologueQueue(); q.Request("a", "a", 20, 0); q.Tick(0, 30, 12);
            Assert.IsTrue(q.Request("hint", "hint", 50, 30, false, 6f));
            q.Tick(7f, 30, 12);
            Assert.AreEqual(0, q.PendingCount, "대기 상한을 넘기면 사라진다");
            Assert.IsTrue(q.Request("hint", "hint", 50, 30, false, 6f), "못 보여준 대사는 쿨다운을 쓰지 않은 것으로 돌아간다");
        }
        [Test]
        public void ShownHintStillKeepsItsCooldown()
        {
            var q = new SoulMonologueQueue(); q.Request("hint", "hint", 50, 30, false, 6f); q.Tick(0, 5, 12); q.Tick(5.1f, 5, 12);
            Assert.IsFalse(q.Request("hint", "hint", 50, 30, false, 6f), "한 번 보여준 대사는 30초 쿨다운");
        }
        [Test]
        public void SituationCuesHaveTextAndUsePolicy()
        {
            Assert.AreEqual("이 몸이라면 뜨겁지않아!",SoulMonologueCatalog.Text(SoulMonologueCue.BossBodyLava));
            Assert.IsTrue(SoulMonologueCatalog.UsesSituationPolicy(SoulMonologueCue.SkillLost));
            Assert.IsTrue(SoulMonologueCatalog.UsesSituationPolicy(SoulMonologueCue.PlatformTriggered));
            Assert.IsFalse(SoulMonologueCatalog.UsesSituationPolicy(SoulMonologueCue.LowHp));
        }
        [Test]
        public void SettingDefaultsOnAndPersistsInOneKey()
        {
            var type = Type.GetType("SoulShift.Player.SoulMonologueSettings, Assembly-CSharp", true);
            var key = (string)type.GetField("EnabledKey").GetValue(null);
            var had = PlayerPrefs.HasKey(key); var old = PlayerPrefs.GetInt(key, 1);
            try
            {
                PlayerPrefs.DeleteKey(key); type.GetMethod("Reload").Invoke(null, null);
                Assert.IsTrue((bool)type.GetProperty("Enabled").GetValue(null), "기본 ON");
                type.GetProperty("Enabled").SetValue(null, false);
                Assert.AreEqual(0, PlayerPrefs.GetInt(key, 1));
                type.GetMethod("Reload").Invoke(null, null);
                Assert.IsFalse((bool)type.GetProperty("Enabled").GetValue(null), "저장된 값을 다시 읽는다");
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(key, old); else PlayerPrefs.DeleteKey(key);
                type.GetMethod("Reload").Invoke(null, null);
            }
        }
        [Test]
        public void PrefabShowsLinesForFiveSeconds()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Scripts/Player/SoulMonologue/Resources/SoulMonologue/SoulMonologue.prefab");
            var view = prefab.GetComponent(Type.GetType("SoulShift.Player.SoulMonologueView, Assembly-CSharp", true));
            Assert.AreEqual(5f, (float)view.GetType().GetProperty("DisplaySeconds").GetValue(view));
        }
        [TestCase(SoulMonologueCue.ForestEnter, "여기서 멈출 수는 없어...몸이 필요해...!")]
        [TestCase(SoulMonologueCue.FirstPossession, "살았다!! 그런데...점점 무너지는 것 같아...")]
        [TestCase(SoulMonologueCue.FearSlow, "너무 무서워서 못 걷겠어… 굳센 갑옷에 기대면 이 공포를 버틸 수 있을까?")]
        [TestCase(SoulMonologueCue.Shop, "어느새 돈이 많이 모였네! 상점에서 쓸 만한 걸 찾아볼까?")]
        public void LatestUserWordingIsPreserved(SoulMonologueCue cue, string text) => Assert.AreEqual(text, SoulMonologueCatalog.Text(cue));
        [Test]
        public void AllCuesHaveTextAndHintsAvoidDirectBodyNames()
        {
            foreach (SoulMonologueCue cue in Enum.GetValues(typeof(SoulMonologueCue)))
            {
                var text = SoulMonologueCatalog.Text(cue); Assert.IsNotEmpty(text);
                foreach (var body in new[] { "골렘", "암살자", "기사", "마법사" }) Assert.IsFalse(text.Contains(body), cue.ToString());
            }
        }
    }

    public sealed class SoulMonologueViewTests
    {
        private GameObject instance;
        private Component view;
        private readonly Type viewType = Type.GetType("SoulShift.Player.SoulMonologueView, Assembly-CSharp", true);
        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Scripts/Player/SoulMonologue/Resources/SoulMonologue/SoulMonologue.prefab");
            Assert.IsNotNull(prefab, "전용 프리팹이 있어야 빌드·Main에서도 UI를 만든다.");
            instance = Object.Instantiate(prefab); view = instance.GetComponent(viewType);
        }
        [TearDown] public void TearDown() { if (instance != null) Object.DestroyImmediate(instance); }
        private void Show(string text) { viewType.GetMethod("Show").Invoke(view, new object[] { text }); Canvas.ForceUpdateCanvases(); }
        [Test]
        public void ShortTextShrinksPanelAndLongTextFitsWithoutUnusedHeight()
        {
            Show("강해진 기분이야!");
            var panel = instance.transform.Find("MonologuePanel") as RectTransform;
            var shortSize = panel.rect.size;
            Show(SoulMonologueCatalog.Text(SoulMonologueCue.FearSlow));
            var label = instance.GetComponentInChildren<UnityEngine.UI.Text>(true);
            Assert.Greater(panel.rect.height, shortSize.y);
            Assert.Greater(panel.rect.width, shortSize.x);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f);
            Assert.LessOrEqual(label.rectTransform.rect.height - label.preferredHeight, 2f);
        }
        [Test]
        public void EveryApprovedLineFitsAndPanelsDoNotBlockHudClicks()
        {
            foreach (SoulMonologueCue cue in Enum.GetValues(typeof(SoulMonologueCue)))
            {
                Show(SoulMonologueCatalog.Text(cue));
                var label = instance.GetComponentInChildren<UnityEngine.UI.Text>(true);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, cue.ToString());
                Assert.IsFalse(label.raycastTarget);
            }
            var image = instance.GetComponentInChildren<UnityEngine.UI.Image>(true);
            Assert.IsFalse(image.raycastTarget); Assert.IsNotNull(image.sprite);
            Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, image.type);
        }
        [Test]
        public void CommonHudOpacityChangesOnlyPanelAndNeverAccumulates()
        {
            var settings = Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true);
            var transparency = settings.GetProperty("HudBackgroundTransparency");
            var original = (float)transparency.GetValue(null);
            try
            {
                Show("강해진 기분이야!");
                var image = instance.GetComponentInChildren<UnityEngine.UI.Image>(true);
                var label = instance.GetComponentInChildren<UnityEngine.UI.Text>(true);
                var textAlpha = label.color.a;
                transparency.SetValue(null, .2f); Assert.AreEqual(.8f, image.color.a, .001f);
                transparency.SetValue(null, .8f); Assert.AreEqual(.2f, image.color.a, .001f);
                transparency.SetValue(null, .2f); Assert.AreEqual(.8f, image.color.a, .001f);
                Assert.AreEqual(textAlpha, label.color.a);
            }
            finally { transparency.SetValue(null, original); }
        }
        [Test]
        public void RuntimePrefabIncludesControllerAndStartsHidden()
        {
            Assert.IsNotNull(instance.GetComponent(Type.GetType("SoulShift.Player.SoulMonologueController, Assembly-CSharp", true)));
            Assert.IsFalse((bool)viewType.GetProperty("IsVisible").GetValue(view));
        }
    }
}
