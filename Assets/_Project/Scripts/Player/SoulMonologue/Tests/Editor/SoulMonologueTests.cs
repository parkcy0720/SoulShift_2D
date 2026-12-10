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
        public void BossMapLineInterruptsShowingLineAtOnce()
        {
            Assert.IsTrue(SoulMonologueCatalog.IsBossMapLine(SoulMonologueCue.LavaHurt));
            Assert.IsTrue(SoulMonologueCatalog.IsBossMapLine(SoulMonologueCue.PlatformTriggered));
            Assert.IsFalse(SoulMonologueCatalog.IsBossMapLine(SoulMonologueCue.Shop));
            var q = new SoulMonologueQueue(); q.Request("soul", "soul", 100, 0); q.Tick(0, 5, 12);
            q.Request("wait", "wait", 100, 0);
            q.Request("lava", "lava", SoulMonologueCatalog.HintPriority, 0, false, 0f, true); q.Tick(0, 5, 12);
            Assert.AreEqual("lava", q.CurrentKey, "표시 중·대기 중 대사보다 먼저");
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
        // #800 3차 리뷰: 컨트롤러가 쿨다운 중인 상황을 판정에서 빼려고 읽는 대기열 API와 표시 시점 이벤트.
        [Test]
        public void IsBlockedIsTrueWhilePendingOrShowingOrInsideCooldownAndFalseAfter()
        {
            var q = new SoulMonologueQueue();
            Assert.IsFalse(q.IsBlocked("s", 60f), "요청 전에는 막히지 않는다.");
            q.Request("hold", "hold", 20, 0); q.Tick(0, 3, 12);      // 다른 대사가 표시 중이라
            Assert.IsTrue(q.Request("s", "s", 30, 60f, false, 6f));   // s는 대기열에 머문다.
            Assert.IsTrue(q.IsBlocked("s", 60f), "대기 중이면 막힌다.");
            q.Tick(3.1f, 3, 12); Assert.AreEqual("s", q.CurrentKey);
            Assert.IsTrue(q.IsBlocked("s", 60f), "표시 중이면 막힌다.");
            q.Tick(3.1f, 3, 12); Assert.IsTrue(q.IsBlocked("s", 60f), "표시가 끝나도 쿨다운 안이면 막힌다.");
            q.Tick(50f, 3, 12); Assert.IsTrue(q.IsBlocked("s", 60f), "약 53초: 아직 쿨다운");
            q.Tick(8f, 3, 12); Assert.IsFalse(q.IsBlocked("s", 60f), "60초가 지나면 풀린다.");
            Assert.IsFalse(q.IsBlocked("s", 0f), "간격 0이면 쿨다운이 없다.");
        }
        [Test]
        public void IsBlockedIsFalseAgainWhenPendingLineIsCancelledUnseen()
        {
            var q = new SoulMonologueQueue(); q.Request("hold", "hold", 20, 0); q.Tick(0, 3, 12);
            q.Request("s", "s", 30, 60f, false, 6f); Assert.IsTrue(q.IsBlocked("s", 60f));
            q.Cancel("s"); Assert.IsFalse(q.IsBlocked("s", 60f), "못 보여주고 취소되면 쿨다운도 되돌아간다.");
        }
        [Test]
        public void ShownFiresWhenLineReachesScreenNotWhenRequested()
        {
            var q = new SoulMonologueQueue(); var shown = new System.Collections.Generic.List<string>(); q.Shown += shown.Add;
            q.Request("a", "a", 20, 0); Assert.AreEqual(0, shown.Count, "요청만으로는 표시 이벤트가 없다.");
            q.Tick(0, 3, 12); CollectionAssert.AreEqual(new[] { "a" }, shown);
            q.Request("b", "b", 20, 0); q.Tick(1f, 3, 12); Assert.AreEqual(1, shown.Count, "앞 대사가 표시 중이면 b는 아직이다.");
            q.Request("c", "c", 20, 0); q.Cancel("c"); q.Tick(3f, 3, 12);
            CollectionAssert.AreEqual(new[] { "a", "b" }, shown, "취소된 대사는 표시되지 않는다.");
        }
        [Test]
        public void NowCountsTickedSecondsAndResetsToZero()
        {
            var q = new SoulMonologueQueue(); Assert.AreEqual(0f, q.Now, .0001f);
            q.Tick(1.5f, 3, 12); q.Tick(2f, 3, 12); Assert.AreEqual(3.5f, q.Now, .0001f, "컨트롤러가 공유 간격을 재는 시계(표시 시각과 같은 시계).");
            q.Tick(0f, 3, 12); Assert.AreEqual(3.5f, q.Now, .0001f, "입력 잠금 중(0초 Tick)에는 흐르지 않는다.");
            q.Reset(); Assert.AreEqual(0f, q.Now, .0001f, "새 런에서 0으로 돌아간다.");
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
        public void Issue790CuesNeverInterruptAndSitBetweenExistingPriorities()
        {
            var added = new[] { SoulMonologueCue.BossDefeated, SoulMonologueCue.ChestOpened, SoulMonologueCue.SkillLevelUp, SoulMonologueCue.Repossession };
            foreach (var cue in added)
            {
                Assert.IsFalse(SoulMonologueCatalog.IsBossMapLine(cue), cue + ": 표시 중인 대사를 끊지 않는다.");
                Assert.IsFalse(SoulMonologueCatalog.IsHint(cue), cue.ToString());
                Assert.Greater(SoulMonologueCatalog.Priority(cue), SoulMonologueCatalog.Priority(SoulMonologueCue.Wave), cue.ToString());
                Assert.Less(SoulMonologueCatalog.Priority(cue), SoulMonologueCatalog.Priority(SoulMonologueCue.LowHp), cue + ": 위험 경고(80) 미만이면 끊지 않는다.");
                Assert.Less(SoulMonologueCatalog.Priority(cue), SoulMonologueCatalog.Priority(SoulMonologueCue.BossWarning), cue.ToString());
            }
            Assert.Greater(SoulMonologueCatalog.Priority(SoulMonologueCue.BossDefeated), SoulMonologueCatalog.HintPriority);
            foreach (var cue in new[] { SoulMonologueCue.BossDefeated, SoulMonologueCue.ChestOpened, SoulMonologueCue.SkillLevelUp })
                Assert.IsTrue(SoulMonologueCatalog.UsesSituationPolicy(cue), cue + ": 30초 쿨다운");
            Assert.IsFalse(SoulMonologueCatalog.UsesSituationPolicy(SoulMonologueCue.Repossession), "다시 빙의는 한 런에 한 번(once)이다.");
            var texts = new System.Collections.Generic.HashSet<string>();
            foreach (SoulMonologueCue cue in Enum.GetValues(typeof(SoulMonologueCue))) Assert.IsTrue(texts.Add(SoulMonologueCatalog.Text(cue)) || cue == SoulMonologueCue.SkillMax, "문구 중복: " + cue);
            // 같은 큐 안에서 표시 중 대사를 끊지 않는다.
            var q = new SoulMonologueQueue(); q.Request("shop", "shop", 20, 0); q.Tick(0, 3, 12);
            q.Request("BossDefeated", SoulMonologueCatalog.Text(SoulMonologueCue.BossDefeated), SoulMonologueCatalog.Priority(SoulMonologueCue.BossDefeated), 30, false, 6f, false);
            Assert.AreEqual("shop", q.CurrentKey); q.Tick(3.1f, 3, 12); Assert.AreEqual("BossDefeated", q.CurrentKey);
        }
        [Test]
        public void ReviewWordingAndSituationGuideCuesAreFixed()
        {
            // #800 리뷰 반영: 상자 대사는 지급 뒤 문구, 레벨업은 "강해졌어".
            Assert.AreEqual("상자 안의 것을 챙겼어. 이걸로 조금은 더 버틸 수 있겠지.", SoulMonologueCatalog.Text(SoulMonologueCue.ChestOpened));
            Assert.AreEqual("힘이 한층 더 강해졌어!", SoulMonologueCatalog.Text(SoulMonologueCue.SkillLevelUp));
            // 새 큐는 enum 맨 뒤에 붙는다(기존 순서 유지).
            var values = (SoulMonologueCue[])Enum.GetValues(typeof(SoulMonologueCue));
            Assert.AreEqual(SoulMonologueCue.Repossession, values[values.Length - 5]);
            Assert.AreEqual(SoulMonologueCue.Surrounded, values[values.Length - 4]);
            Assert.AreEqual(SoulMonologueCue.RangedThreat, values[values.Length - 3]);
            Assert.AreEqual(SoulMonologueCue.MeleeApproach, values[values.Length - 2]);
            // A 요청(#800): 근접 접근 문구 수정 + 골렘 대사(포위 + 저체력)를 맨 뒤에 추가.
            Assert.AreEqual("저것들이 다가오고 있어… 닿기 전에 멀리서 처치할 수 있는 몸이라면.", SoulMonologueCatalog.Text(SoulMonologueCue.MeleeApproach));
            Assert.AreEqual("이대로는 오래 못 버텨… 공격을 견딜 단단한 몸이 있다면.", SoulMonologueCatalog.Text(SoulMonologueCue.SurroundedLowHp));
            Assert.AreEqual(SoulMonologueCue.SurroundedLowHp, values[values.Length - 1]);
            Assert.AreEqual(SoulMonologueCue.MeleeApproach, values[values.Length - 2]);
            foreach (var cue in new[] { SoulMonologueCue.Surrounded, SoulMonologueCue.RangedThreat, SoulMonologueCue.MeleeApproach, SoulMonologueCue.SurroundedLowHp })
            {
                Assert.AreEqual(30, SoulMonologueCatalog.Priority(cue), cue.ToString());
                Assert.IsFalse(SoulMonologueCatalog.IsBossMapLine(cue), cue + ": 끊지 않는다.");
                Assert.IsTrue(SoulMonologueCatalog.UsesSituationPolicy(cue), cue.ToString());
                Assert.IsFalse(SoulMonologueCatalog.IsHint(cue), cue.ToString());
            }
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
            Assert.AreEqual(3f, (float)view.GetType().GetProperty("DisplaySeconds").GetValue(view));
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

    public sealed class SoulMonologueSituationMathTests
    {
        [TestCase(1f, 0f, 0)] [TestCase(1f, .9f, 0)] [TestCase(1f, 1.1f, 1)] [TestCase(0f, 1f, 2)] [TestCase(-1f, 0f, 4)]
        [TestCase(0f, -1f, 6)] [TestCase(1f, -.1f, 7)] [TestCase(0f, 0f, 0)]
        public void SectorsAreEightWayFortyFiveDegreeWedges(float dx, float dy, int expected) =>
            Assert.AreEqual(expected, SoulMonologueSituationMath.SectorIndex(dx, dy));
        [TestCase(50f, 100f, true)] [TestCase(49f, 100f, true)] [TestCase(51f, 100f, false)] [TestCase(100f, 100f, false)] [TestCase(0f, 100f, true)]
        public void LowHpSurroundLineUsesLessOrEqualBoundary(float hp, float max, bool expected) =>
            Assert.AreEqual(expected, SoulMonologueSituationMath.UseLowHpSurroundLine(hp, max, .5f, true, false));
        [Test]
        public void LowHpSurroundLineNeedsKnownNonGolemBodyAndMaxHp()
        {
            Assert.IsFalse(SoulMonologueSituationMath.UseLowHpSurroundLine(10f, 100f, .5f, true, true), "골렘 몸이면 포위 대사.");
            Assert.IsTrue(SoulMonologueSituationMath.UseLowHpSurroundLine(10f, 100f, .5f, true, false), "골렘이 아니면 골렘 대사.");
            Assert.IsFalse(SoulMonologueSituationMath.UseLowHpSurroundLine(10f, 100f, .5f, false, false), "몸을 모르면 포위 대사.");
            Assert.IsFalse(SoulMonologueSituationMath.UseLowHpSurroundLine(0f, 0f, .5f, true, false), "최대 HP 0이면 포위 대사.");
            Assert.IsFalse(SoulMonologueSituationMath.UseLowHpSurroundLine(0f, -1f, .5f, true, false));
        }
        [Test]
        public void SurroundNeedsBothEnoughEnemiesAndEnoughSectors()
        {
            Assert.IsTrue(SoulMonologueSituationMath.IsSurrounded(6, 0b00011111, 6, 5));
            Assert.IsFalse(SoulMonologueSituationMath.IsSurrounded(20, 0b00000111, 6, 5), "한쪽에 몰린 적은 수가 많아도 포위가 아니다.");
            Assert.IsFalse(SoulMonologueSituationMath.IsSurrounded(5, 0b11111111, 6, 5), "사방에 있어도 수가 모자라면 아니다.");
            Assert.AreEqual(5, SoulMonologueSituationMath.BitCount(0b10101011));
        }
        [Test]
        public void EnemyApproachIgnoresPlayerOwnMovement()
        {
            // 적은 제자리, 플레이어만 5유닛 다가갔다: 적 이동량은 0.
            Assert.AreEqual(0f, SoulMonologueSituationMath.EnemyApproach(10f, 0f, 10f, 0f, 5f, 0f), 1e-5f);
            // 적이 1유닛 다가왔다.
            Assert.AreEqual(1f, SoulMonologueSituationMath.EnemyApproach(10f, 0f, 9f, 0f, 0f, 0f), 1e-5f);
            // 적이 멀어졌다.
            Assert.Less(SoulMonologueSituationMath.EnemyApproach(9f, 0f, 10f, 0f, 0f, 0f), 0f);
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
            Assert.IsFalse(image.raycastTarget); Assert.IsFalse(image.enabled, "기존 사각 패널은 그리지 않는다");
            Assert.IsNotNull(instance.transform.Find("MonologuePanel/BubbleShape"));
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
                var tail = instance.transform.Find("MonologuePanel/BubbleShape").GetComponent<UnityEngine.UI.Graphic>();
                transparency.SetValue(null, .2f); Assert.AreEqual(.8f, image.color.a, .001f); Assert.AreEqual(.8f, tail.color.a, .001f);
                transparency.SetValue(null, .8f); Assert.AreEqual(.2f, image.color.a, .001f); Assert.AreEqual(.2f, tail.color.a, .001f);
                transparency.SetValue(null, .2f); Assert.AreEqual(.8f, image.color.a, .001f);
                Assert.AreEqual(textAlpha, label.color.a);
            }
            finally { transparency.SetValue(null, original); }
        }
        [Test]
        public void BubbleUsesBottomPivotAndTailSharesOpacityWithoutBlockingClicks()
        {
            Show("말풍선");
            var panel = instance.transform.Find("MonologuePanel") as RectTransform;
            Assert.AreEqual(new Vector2(.5f, 0f), panel.pivot);
            Assert.AreEqual(new Vector2(.5f, .5f), panel.anchorMax);
            var tail = panel.Find("BubbleShape").GetComponent<UnityEngine.UI.Graphic>();
            Assert.IsFalse(tail.raycastTarget);
            Assert.AreEqual(instance.GetComponentInChildren<UnityEngine.UI.Image>(true).color.a, tail.color.a);
            var settings = new SerializedObject(view);
            Assert.IsNotNull(settings.FindProperty("headOffset"));
            Assert.IsNotNull(settings.FindProperty("maximumWidth"));
            Assert.IsNull(settings.FindProperty("topRightMargin"));
        }
        [Test]
        public void RoundedOutlineJoinsTailWithoutAHorizontalBorderAcrossItsBase()
        {
            Show("둥근 말풍선");
            var shape = instance.transform.Find("MonologuePanel/BubbleShape").GetComponent<UnityEngine.UI.Graphic>();
            Assert.IsNotNull(shape.GetComponent<CanvasRenderer>(), "메시가 있어도 CanvasRenderer가 없으면 화면에 그려지지 않는다");
            var method = shape.GetType().GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            using (var vertices = new UnityEngine.UI.VertexHelper())
            {
                method.Invoke(shape, new object[] { vertices });
                var bodyBottom = shape.rectTransform.rect.yMin + 6f;
                var triangles = new System.Collections.Generic.List<UnityEngine.UIVertex>();
                vertices.GetUIVertexStream(triangles);
                foreach (var point in new[] { new Vector2(.37f, bodyBottom - .4f), new Vector2(.37f, bodyBottom + .4f) })
                {
                    var found = false;
                    for (var i = 0; i < triangles.Count; i += 3)
                    {
                        var a = (Vector2)triangles[i].position; var b = (Vector2)triangles[i + 1].position; var c = (Vector2)triangles[i + 2].position;
                        float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
                        var ab = Cross(b - a, point - a); var bc = Cross(c - b, point - b); var ca = Cross(a - c, point - c);
                        if (!((ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f))) continue;
                        Assert.AreEqual((Color32)shape.color, triangles[i].color, "접합부에 외곽선이 가로질러서는 안 된다");
                        found = true;
                    }
                    Assert.IsTrue(found, "본체와 꼬리 사이에 빈틈이 없어야 한다");
                }
            }
        }
        [Test]
        public void RuntimePrefabIncludesControllerAndStartsHidden()
        {
            Assert.IsNotNull(instance.GetComponent(Type.GetType("SoulShift.Player.SoulMonologueController, Assembly-CSharp", true)));
            Assert.IsFalse((bool)viewType.GetProperty("IsVisible").GetValue(view));
        }
    }
}
