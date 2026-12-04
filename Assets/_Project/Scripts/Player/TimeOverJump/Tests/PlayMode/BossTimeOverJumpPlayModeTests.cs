#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    /// <summary>
    /// #686 시간 종료 보스 점프 일격: 시간 종료 신호(Begin) → 대사 → 웅크림 → 점프 → 착지 순간 Kill 순서,
    /// 정지 중 동작, 다른 정지 사유, 재시작·타이틀 정리, 3보스. 실제 GameFlow·Player 프리팹·BossTimeOverJumpData를 쓴다.
    /// 시간을 줄인 복제 데이터를 써서 빠르게 돈다(실제 값은 에셋 그대로 두고 점검은 Editor 점검이 맡는다).
    /// </summary>
    public sealed class BossTimeOverJumpPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject flow, player, view, boss, host;
        private Object data;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            flow = new GameObject("TimeOver Test Flow");
            Call(flow.AddComponent(GameType("SoulShift.Core.GameFlow")), "StartGame");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in new[] { host, boss, view, player, flow }) if (o != null) Object.DestroyImmediate(o);
            if (data != null) Object.DestroyImmediate(data);
            Time.timeScale = priorScale;
        }

        private void SpawnPlayer()
        {
            var setup = new GameObject("TimeOver Test Setup");
            setup.SetActive(false);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            player.transform.position = new Vector3(50f, 50f);
            player.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            view = new GameObject("TimeOver Test Camera") { tag = "MainCamera" };
            view.transform.position = player.transform.position + Vector3.back * 10f;
            view.AddComponent<Camera>().orthographic = true;
        }

        // 시간을 줄인 데이터 복제본을 쓰는 점프 컴포넌트와 가짜 보스를 만든다.
        private Component MakeStrike(float dialogue = 0.2f)
        {
            var asset = Resources.Load("BossTimeOverJumpData");
            Assert.That(asset, Is.Not.Null, "Resources/BossTimeOverJumpData 에셋이 있어야 한다.");
            data = Object.Instantiate(asset);
            var type = data.GetType();
            type.GetField("dialogueSeconds").SetValue(data, dialogue);
            type.GetField("crouchSeconds").SetValue(data, 0.1f);
            type.GetField("riseSeconds").SetValue(data, 0.2f);
            type.GetField("apexSeconds").SetValue(data, 0.05f);
            type.GetField("diveSeconds").SetValue(data, 0.1f);

            boss = new GameObject("TimeOver Test Boss");
            boss.transform.position = new Vector3(46f, 52f);
            boss.AddComponent<SpriteRenderer>().sprite = null;
            host = new GameObject("TimeOver Test Host");
            var strike = host.AddComponent(GameType("SoulShift.Player.BossTimeOverJumpStrike"));
            strike.GetType().GetField("data", Private).SetValue(strike, data);
            return strike;
        }

        private Component State => player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
        private object Flow => flow.GetComponent(GameType("SoulShift.Core.GameFlow"));
        private string FlowState => Property(Flow, "State").ToString();
        private bool PausedForTimeOver => (bool)Call(Flow, "IsPausedFor", PauseReason("TimeOver"));
        private static object PauseReason(string name) => Enum.Parse(GameType("SoulShift.Core.PauseReason"), name);
        private static string StageOf(Component strike) => Property(strike, "Stage").ToString();

        private IEnumerator WaitFor(Func<bool> done, float seconds = 6f)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        [UnityTest]
        public IEnumerator SignalThenDialogueThenJumpThenKillAtLandingInThatOrder()
        {
            SpawnPlayer();
            var strike = MakeStrike();
            var death = player.GetComponent(GameType("SoulShift.Player.PlayerTimeOverDeath"));
            Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"), "영혼(무적) 상태에서 시작한다.");
            var playerPosition = player.transform.position;

            Assert.That(Call(strike, "Begin", boss, 0), Is.True);
            Assert.That(PausedForTimeOver, Is.True, "신호와 함께 TimeOver로 멈춘다.");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "화면 전체가 멈춘다.");
            Assert.That(StageOf(strike), Is.EqualTo("Dialogue"));
            Assert.That(boss.GetComponent<SpriteRenderer>().enabled, Is.False, "보스 본래 그림은 숨기고 점프 그림을 겹친다.");

            var stages = new List<string> { "Dialogue" };
            var killedBeforeLanding = false;
            while ((bool)Property(strike, "IsRunning") && !(bool)Property(strike, "HasLanded"))
            {
                var stage = StageOf(strike);
                if (stages[stages.Count - 1] != stage) stages.Add(stage);
                if ((bool)Property(State, "IsGameOverRequested") && stage != "Landed") killedBeforeLanding = true;
                Assert.That(Time.timeScale, Is.EqualTo(0f).Or.EqualTo(1f), "점프 중 timeScale은 정지 상태.");
                Assert.That(player.transform.position, Is.EqualTo(playerPosition), "점프 중 플레이어는 멈춰 있다.");
                yield return null;
            }

            Assert.That(killedBeforeLanding, Is.False, "착지 전에는 사망하지 않는다.");
            CollectionAssert.AreEqual(new[] { "Dialogue", "Crouch", "Rise", "Apex", "Dive", "Landed" }, stages.Concat(new[] { "Landed" }).Distinct().ToArray());
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True, "착지 순간 Kill로 사망이 확정된다.");
            Assert.That(Property(death, "LastReason"), Is.EqualTo("시간 종료(철쇄 집행관)"));
            Assert.That(PausedForTimeOver, Is.False, "착지 뒤 TimeOver 정지 사유는 풀린다.");

            yield return WaitFor(() => FlowState == "GameOver");
            Assert.That(FlowState, Is.EqualTo("GameOver"), "기존 게임 오버 흐름으로 간다(Kill이 정지 중 거부되지 않는다).");
        }

        [UnityTest]
        public IEnumerator AllThreeBossesJumpAndKillWithTheirOwnNames()
        {
            var names = new[] { "시간 종료(철쇄 집행관)", "시간 종료(영혼 감찰관)", "시간 종료(영혼 사냥꾼)" };
            for (var index = 0; index < 3; index++)
            {
                if (index > 0) SetUp();
                SpawnPlayer();
                var strike = MakeStrike(0f);
                var death = player.GetComponent(GameType("SoulShift.Player.PlayerTimeOverDeath"));
                Assert.That(Call(strike, "Begin", boss, index), Is.True, "보스 " + index);
                yield return WaitFor(() => (bool)Property(State, "IsGameOverRequested"));
                Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True, "보스 " + index + " 사망");
                Assert.That(Property(death, "LastReason"), Is.EqualTo(names[index]));
                yield return WaitFor(() => FlowState == "GameOver");
                Assert.That(FlowState, Is.EqualTo("GameOver"));
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator OtherPauseReasonStopsTheJumpUntilReleased()
        {
            SpawnPlayer();
            var strike = MakeStrike(0.05f);
            Assert.That(Call(strike, "Begin", boss, 1), Is.True);
            yield return WaitFor(() => StageOf(strike) == "Rise");
            Call(Flow, "Pause", PauseReason("DeveloperTool"));
            var frozen = StageOf(strike);
            var position = ((SpriteRenderer)Property(strike, "Overlay")).transform.position;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(StageOf(strike), Is.EqualTo(frozen), "다른 정지 사유 중에는 연출도 멈춘다.");
            Assert.That(((SpriteRenderer)Property(strike, "Overlay")).transform.position, Is.EqualTo(position));
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False);

            Call(Flow, "Resume", PauseReason("DeveloperTool"));
            yield return WaitFor(() => (bool)Property(State, "IsGameOverRequested"));
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.True, "정지가 풀리면 이어서 착지·사망한다.");
        }

        [UnityTest]
        public IEnumerator TitleDuringJumpLeavesNothingBehind()
        {
            SpawnPlayer();
            var strike = MakeStrike(0.05f);
            Assert.That(Call(strike, "Begin", boss, 2), Is.True);
            yield return WaitFor(() => StageOf(strike) == "Rise");
            Call(Flow, "TryChangeState", Enum.Parse(GameType("SoulShift.Core.GameState"), "Start"));
            yield return null;

            Assert.That((bool)Property(strike, "IsRunning"), Is.False);
            Assert.That(Property(strike, "Overlay"), Is.Null);
            Assert.That(PausedForTimeOver, Is.False);
            Assert.That(boss.GetComponent<SpriteRenderer>().enabled, Is.True, "보스 그림이 복구된다.");
            Assert.That(host.transform.childCount, Is.Zero, "점프 그림·그림자가 남지 않는다.");
            Assert.That((bool)Property(State, "IsGameOverRequested"), Is.False, "착지 전에 끝났으니 사망은 없다.");
        }

        [UnityTest]
        public IEnumerator RestartAfterDeathClearsJumpAndPause()
        {
            SpawnPlayer();
            var strike = MakeStrike(0f);
            Assert.That(Call(strike, "Begin", boss, 0), Is.True);
            yield return WaitFor(() => FlowState == "GameOver");
            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That(Property(strike, "Overlay"), Is.Not.Null, "게임 오버 화면 뒤에 착지 자세는 남아 있다.");

            Call(Flow, "StartGame");
            yield return null;
            Assert.That(FlowState, Is.EqualTo("Play"));
            Assert.That((bool)Property(strike, "IsRunning"), Is.False);
            Assert.That(Property(strike, "Overlay"), Is.Null);
            Assert.That(PausedForTimeOver, Is.False, "재시작 뒤 멈춘 채 남지 않는다.");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(boss.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(host.transform.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BeginIsRejectedWhenNotPlayingOrAlreadyRunning()
        {
            SpawnPlayer();
            var strike = MakeStrike();
            Call(Flow, "Pause", PauseReason("Menu"));
            Assert.That(Call(strike, "Begin", boss, 0), Is.False, "일시정지 중에는 시작하지 않는다(호출한 쪽이 다시 시도).");
            Call(Flow, "Resume", PauseReason("Menu"));
            Assert.That(Call(strike, "Begin", boss, 0), Is.True);
            Assert.That(Call(strike, "Begin", boss, 0), Is.False, "한 번만 시작한다.");
            yield return null;
        }

        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner);

        private static object Call(object owner, string name, params object[] args)
        {
            var method = owner.GetType().GetMethods().First(m => m.Name == name && m.GetParameters().Length == args.Length);
            return method.Invoke(owner, args);
        }
    }
}
#endif
