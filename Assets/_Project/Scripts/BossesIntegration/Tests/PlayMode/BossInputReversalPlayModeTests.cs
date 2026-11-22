#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 영혼 사냥꾼 이동 입력 반전(#555, AD-BS04·AD-Q25)을 실제 Boss_Mid1(컨트롤러·스케줄러)과 Player 프리팹으로 확인한다.
    /// 패턴 모듈은 프리팹에 아직 붙어 있지 않으므로 시험이 보스 인스턴스에 붙인다. 시간은 짧게 줄인 값(예고·후딜)으로 돌린다.
    /// 실제 키 입력(PlayerMovement.Update → 반전)은 여기서 하지 않는다(NOT_RUN, 상태·변환은 PlayerInputReversalTests가 본다).
    /// </summary>
    public sealed class BossInputReversalPlayModeTests : ExecutionerPatternTestBase
    {
        private const string ModuleName = "BossInputReversalPattern";

        [SetUp]
        public void ReversalSetUp() => PlayerInputReversal.ResetAllForTests();

        [TearDown]
        public void ReversalTearDown() => PlayerInputReversal.ResetAllForTests();

        private Boss SpawnReversalBoss(Vector2 position, Transform target, float telegraph = 0.4f, float recovery = 0.3f,
            float radius = 2f, float minReuse = 0f, float reverse = 3f)
        {
            var boss = SpawnBoss(position, target, new[] { BossPatternKind.InputReversal }, "BossGroundSlamPattern", 0.2f);
            var module = boss.Object.AddComponent(FindType("SoulShift.Integration." + ModuleName));
            boss.Module = (Component)module;
            Set(module, "telegraphSeconds", telegraph);
            Set(module, "recoverySeconds", recovery);
            Set(module, "radius", radius);
            Set(module, "minReuseSeconds", minReuse);
            Set(module, "reverseSeconds", reverse);
            Rebind(boss);
            return boss;
        }

        private static bool LastApplied(Boss boss) => (bool)Get(boss.Module, "LastApplied");

        private static int Impacts(Boss boss) => (int)Get(boss.Module, "ImpactCount");

        private static void StopAfterFirstFinish(Boss boss)
        {
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InsideCircle_BodyPlayer_GetsThreeSecondReversal_AfterOneFixedTelegraph()
        {
            CreatePlayer(new Vector2(4f, 1f));
            var boss = SpawnReversalBoss(Vector2.zero, player.transform, telegraph: 0.6f);
            StopAfterFirstFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var marker = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            Assert.That(Vector2.Distance(marker.transform.position, new Vector2(4f, 1f)), Is.LessThan(0.01f), "예고는 플레이어 위치에 뜬다");
            Assert.That(PlayerInputReversal.IsActive, Is.False, "예고 중에는 반전이 없다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");

            Assert.That(Impacts(boss), Is.EqualTo(1), "판정은 한 번");
            Assert.That(LastApplied(boss), Is.True);
            Assert.That(PlayerInputReversal.IsActive, Is.True);
            Assert.That(PlayerInputReversal.Remaining, Is.InRange(2.0f, 3.0f));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고가 남지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Reversal_EndsByItselfAfterThreeSeconds()
        {
            CreatePlayer(new Vector2(4f, 0f));
            var boss = SpawnReversalBoss(Vector2.zero, player.transform, reverse: 1f);
            StopAfterFirstFinish(boss);

            yield return WaitUntil(() => PlayerInputReversal.IsActive, 3f, "반전 시작");
            yield return WaitUntil(() => !PlayerInputReversal.IsActive, 3f, "반전 종료");
            Assert.That(PlayerInputReversal.Apply(Vector2.up), Is.EqualTo(Vector2.up));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator OutsideCircle_PlayerWhoDodged_IsNotReversed_AndNotRetried()
        {
            CreatePlayer(new Vector2(4f, 0f));
            var boss = SpawnReversalBoss(Vector2.zero, player.transform, telegraph: 0.6f, recovery: 0.5f);
            StopAfterFirstFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            MovePlayer(new Vector2(-8f, 0f));
            yield return WaitUntil(() => Impacts(boss) == 1, 3f, "판정");
            Assert.That(LastApplied(boss), Is.False);
            MovePlayer(new Vector2(4f, 0f)); // 후딜 중 원 안으로 돌아와도 다시 판정하지 않는다
            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "종료");

            Assert.That(PlayerInputReversal.IsActive, Is.False, "범위 밖이면 반전 없음");
            Assert.That(Impacts(boss), Is.EqualTo(1));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulForm_IsAlsoReversed_UnlikeOrdinaryStatusEffects()
        {
            CreatePlayer(new Vector2(4f, 0f), asBody: false);
            var boss = SpawnReversalBoss(Vector2.zero, player.transform);
            StopAfterFirstFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");

            Assert.That(LastApplied(boss), Is.True, "영혼도 반전을 받는다(면역 예외)");
            Assert.That(PlayerInputReversal.IsActive, Is.True);
            Assert.That(PlayerStunned(), Is.False, "기절 등 다른 효과는 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Reversal_SurvivesPossession_BecauseStateIsOutsideThePlayerObject()
        {
            CreatePlayer(new Vector2(4f, 0f), asBody: false);
            var boss = SpawnReversalBoss(Vector2.zero, player.transform, reverse: 5f);
            StopAfterFirstFinish(boss);
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");
            Assert.That(PlayerInputReversal.IsActive, Is.True);
            float before = PlayerInputReversal.Remaining;

            // 영혼 → 육체 빙의
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            yield return null;

            Assert.That(PlayerInputReversal.IsActive, Is.True, "빙의 후에도 유지");
            Assert.That(PlayerInputReversal.Remaining, Is.LessThanOrEqualTo(before));
            Assert.That(PlayerInputReversal.Remaining, Is.GreaterThan(before - 1f), "남은 시간이 이어서 흐른다(새로 3초가 되지도, 사라지지도 않는다)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator NewRun_ResetOfPlayerMovement_ClearsReversal()
        {
            CreatePlayer(new Vector2(4f, 0f));
            PlayerInputReversal.TryApply(3f);
            Assert.That(PlayerInputReversal.IsActive, Is.True);

            var movement = Find(player, "PlayerMovement");
            movement.GetType().GetMethod("ResetForNewRun").Invoke(movement, null);
            yield return null;

            Assert.That(PlayerInputReversal.IsActive, Is.False, "새 판 시작에서 해제");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator GameOverAndClear_ClearReversal_ViaRunBinding()
        {
            yield return CreateFlow();
            var bindingType = FindType("SoulShift.Player.PlayerInputReversalRunBinding");
            var binding = new GameObject("ReversalBinding").AddComponent(bindingType);
            spawned.Add(binding.gameObject);
            yield return null; // 한 프레임 안에 GameFlow를 찾아 구독

            PlayerInputReversal.TryApply(3f);
            Assert.That(flowType.GetMethod("TryChangeState"), Is.Not.Null);
            var gameOver = Enum.Parse(FindType("SoulShift.Core.GameState"), "GameOver");
            Assert.That(flowType.GetMethod("TryChangeState").Invoke(flow, new[] { gameOver }), Is.EqualTo(true));
            yield return null;

            Assert.That(PlayerInputReversal.IsActive, Is.False, "게임 오버(사망)에서 해제");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ShieldBlocking_ThePatternStillRuns_ButNoReversalIsApplied()
        {
            CreatePlayer(new Vector2(4f, 0f));
            PlayerInputReversal.RegisterBlockSource(this, () => true); // 쉴드 지속 중
            var boss = SpawnReversalBoss(Vector2.zero, player.transform);
            StopAfterFirstFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");

            Assert.That(Impacts(boss), Is.EqualTo(1), "패턴은 그대로 진행");
            Assert.That(LastApplied(boss), Is.False);
            Assert.That(PlayerInputReversal.IsActive, Is.False, "쉴드 지속 중 새 반전 차단");
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator ReuseWithinMinInterval_IsSkipped_NoTelegraphNoReversal_ThenWorksAfterInterval()
        {
            CreatePlayer(new Vector2(4f, 0f));
            var boss = SpawnReversalBoss(Vector2.zero, player.transform, telegraph: 0.2f, recovery: 0.1f, minReuse: 2.5f, reverse: 0.3f);

            yield return WaitUntil(() => boss.Finished.Count >= 1, 4f, "첫 패턴 종료");
            Assert.That(Impacts(boss), Is.EqualTo(1));
            yield return WaitUntil(() => !PlayerInputReversal.IsActive, 2f, "첫 반전 종료");

            // 두 번째 차례(간격 2.5초 이내): 예고 없이 지나가고 반전도 없다.
            yield return WaitUntil(() => boss.Started.Count >= 2, 3f, "두 번째 차례");
            Assert.That(HasPatternTelegraph(), Is.False, "제한 중에는 예고가 없다");
            yield return WaitUntil(() => boss.Finished.Count >= 2, 3f, "두 번째 차례 종료");
            Assert.That(Impacts(boss), Is.Zero, "제한 중에는 판정이 없다");
            Assert.That(PlayerInputReversal.IsActive, Is.False);

            // 간격이 지난 뒤 차례에는 다시 적용된다.
            yield return WaitUntil(() => PlayerInputReversal.IsActive, 8f, "간격 뒤 다시 적용");
            StopTicking(boss);
        }
    }
}
#endif
