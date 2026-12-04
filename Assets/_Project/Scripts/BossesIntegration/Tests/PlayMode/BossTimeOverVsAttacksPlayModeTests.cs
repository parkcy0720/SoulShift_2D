#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// #731 시간 종료 보스 점프 일격 × 보스 공격 겹침 검증(#686, 미검증 항목 확인용).
    /// 실제 보스 프리팹(처형자 Mid1 · 감찰관 Mid2 · 사냥꾼 Final)이 공격 패턴 중일 때 BossTimeOverJumpStrike.Begin을 부르고,
    /// 실제 에셋 시간(대사 2.2초 + 웅크림 0.3초 + 점프 0.84초)을 그대로 채운다. 개발자 창 "시간 종료 테스트" 버튼이 부르는 경로와 같다
    /// (보스 + 인덱스로 Begin). 결과는 현재 동작을 사실대로 기록하는 단언이며, 수치는 [V731] 로그로도 남긴다.
    /// Core·Player는 Assembly-CSharp이라 리플렉션으로 다룬다(다른 보스 PlayMode 시험과 같은 방식).
    /// </summary>
    public sealed class BossTimeOverVsAttacksPlayModeTests : ExecutionerPatternTestBase
    {
        private static readonly string[] BossPrefabs =
        {
            "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab",
            "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
            "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
        };

        private static readonly string[] BossDefinitions =
        {
            "Assets/_Project/Data/Bosses/Boss_Mid1.asset",
            "Assets/_Project/Data/Bosses/Boss_Mid2.asset",
            "Assets/_Project/Data/Bosses/Boss_Final.asset",
        };

        private static readonly string[] BossNames = { "철쇄 집행관", "영혼 감찰관", "영혼 사냥꾼" };

        private sealed class Case
        {
            public int Boss;
            public BossPatternKind Kind;
            public bool AtTelegraph;
            public bool AsBody;
            public override string ToString() => $"{BossNames[Boss]}_{Kind}_{(AtTelegraph ? "예고중" : "실행중")}_{(AsBody ? "육체" : "영혼")}";
        }

        [UnityTest] public IEnumerator Executioner_GroundSlam_Active_Soul() => Run(0, BossPatternKind.GroundSlam, false, false);
        [UnityTest] public IEnumerator Executioner_GroundSlam_Active_Body() => Run(0, BossPatternKind.GroundSlam, false, true);
        [UnityTest] public IEnumerator Executioner_ChainPull_Active_Soul() => Run(0, BossPatternKind.ChainPull, false, false);
        [UnityTest] public IEnumerator Executioner_ChainPull_Active_Body() => Run(0, BossPatternKind.ChainPull, false, true);
        [UnityTest] public IEnumerator Executioner_ChainFence_Active_Soul() => Run(0, BossPatternKind.ChainFence, false, false);
        [UnityTest] public IEnumerator Executioner_ChainFence_Active_Body() => Run(0, BossPatternKind.ChainFence, false, true);
        [UnityTest] public IEnumerator Inspector_HomingBarrage_Active_Soul() => Run(1, BossPatternKind.HomingBarrage, false, false);
        [UnityTest] public IEnumerator Inspector_HomingBarrage_Active_Body() => Run(1, BossPatternKind.HomingBarrage, false, true);
        [UnityTest] public IEnumerator Inspector_TrackingBeam_Active_Soul() => Run(1, BossPatternKind.TrackingBeam, false, false);
        [UnityTest] public IEnumerator Inspector_TrackingBeam_Active_Body() => Run(1, BossPatternKind.TrackingBeam, false, true);
        [UnityTest] public IEnumerator Inspector_WatcherEyes_Active_Soul() => Run(1, BossPatternKind.WatcherEyes, false, false);
        [UnityTest] public IEnumerator Inspector_WatcherEyes_Active_Body() => Run(1, BossPatternKind.WatcherEyes, false, true);
        [UnityTest] public IEnumerator Hunter_Charge_Active_Soul() => Run(2, BossPatternKind.Charge, false, false);
        [UnityTest] public IEnumerator Hunter_Charge_Active_Body() => Run(2, BossPatternKind.Charge, false, true);
        [UnityTest] public IEnumerator Hunter_Radial_Active_Soul() => Run(2, BossPatternKind.Radial, false, false);
        [UnityTest] public IEnumerator Hunter_Radial_Active_Body() => Run(2, BossPatternKind.Radial, false, true);
        [UnityTest] public IEnumerator Hunter_SpiralBarrage_Active_Soul() => Run(2, BossPatternKind.SpiralBarrage, false, false);
        [UnityTest] public IEnumerator Hunter_SpiralBarrage_Active_Body() => Run(2, BossPatternKind.SpiralBarrage, false, true);
        [UnityTest] public IEnumerator Hunter_ShadowClone_Active_Soul() => Run(2, BossPatternKind.ShadowClone, false, false);
        [UnityTest] public IEnumerator Hunter_ShadowClone_Active_Body() => Run(2, BossPatternKind.ShadowClone, false, true);
        [UnityTest] public IEnumerator Hunter_SoulBomb_Active_Soul() => Run(2, BossPatternKind.SoulBomb, false, false);
        [UnityTest] public IEnumerator Hunter_SoulBomb_Active_Body() => Run(2, BossPatternKind.SoulBomb, false, true);
        [UnityTest] public IEnumerator Executioner_GroundSlam_Telegraph_Body() => Run(0, BossPatternKind.GroundSlam, true, true);
        [UnityTest] public IEnumerator Inspector_TrackingBeam_Telegraph_Body() => Run(1, BossPatternKind.TrackingBeam, true, true);
        [UnityTest] public IEnumerator Hunter_Charge_Telegraph_Body() => Run(2, BossPatternKind.Charge, true, true);

        private GameObject host;
        private GameObject camera;
        private int gameOverRequestLogs;
        private int rejectedGameOverLogs;

        [SetUp]
        public void SetUp()
        {
            gameOverRequestLogs = 0;
            rejectedGameOverLogs = 0;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            if (host != null) Object.Destroy(host);
            if (camera != null) Object.Destroy(camera);
            foreach (var stale in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (stale != null && stale.name.StartsWith("BossTimeOver")) Object.Destroy(stale.gameObject);
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (message.Contains("게임 오버 요청(")) gameOverRequestLogs++;
            if (message.Contains("거부해 보류합니다")) rejectedGameOverLogs++;
        }

        private object Flow => flow;
        private string FlowState => Get(flow, "State").ToString();

        // 진행 중인 점프 연출을 구성하는 오브젝트와 코드가 만든 시험 기반은 새 오브젝트 집계에서 뺀다.
        private static HashSet<int> Snapshot() =>
            new HashSet<int>(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.gameObject.GetInstanceID()));

        private static List<string> NewObjects(HashSet<int> baseline) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t != null && t.gameObject.activeInHierarchy && !baseline.Contains(t.gameObject.GetInstanceID()))
                .Where(t => !t.name.StartsWith("BossTimeOver"))
                .Select(t => t.name)
                .OrderBy(n => n)
                .ToList();

        private static string Summarize(List<string> names) =>
            names.Count == 0 ? "-" : string.Join(",", names.GroupBy(n => n).Select(g => g.Count() > 1 ? $"{g.Key}x{g.Count()}" : g.Key));

        private static Case C(int boss, BossPatternKind kind, bool telegraph, bool body) =>
            new Case { Boss = boss, Kind = kind, AtTelegraph = telegraph, AsBody = body };

        private IEnumerator Run(int boss, BossPatternKind kind, bool telegraph, bool body) => RunCase(C(boss, kind, telegraph, body));

        private IEnumerator RunCase(Case c)
        {
            var label = $"{BossNames[c.Boss]}/{c.Kind}/{(c.AtTelegraph ? "예고중" : "실행중")}/{(c.AsBody ? "육체" : "영혼")}";

            yield return CreateFlow();
            CreatePlayer(Vector2.zero, c.AsBody);
            camera = new GameObject("TimeOver Vs Camera") { tag = "MainCamera" };
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.AddComponent<Camera>().orthographic = true;

            host = new GameObject("TimeOver Vs Host");
            var strikeType = FindType("SoulShift.Player.BossTimeOverJumpStrike");
            var strike = host.AddComponent(strikeType);
            var death = player.GetComponent(FindType("SoulShift.Player.PlayerTimeOverDeath"));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabs[c.Boss]);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitions[c.Boss]);
            var bossObject = Object.Instantiate(prefab, new Vector3(4f, 0f, 0f), Quaternion.identity);
            spawned.Add(bossObject);
            var lifecycle = bossObject.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, player.transform), Is.True);
            var boss = new Boss { Object = bossObject, Lifecycle = lifecycle, Controller = Find(bossObject, "BossPatternController") };
            Assert.That(boss.Controller, Is.Not.Null);
            Set(boss.Controller, "patternOrder", new[] { c.Kind });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            Rebind(boss);

            var baseline = Snapshot();
            var damageSources = CaptureDamageSources();
            var state = PlayerState();
            var bodyDied = 0;
            state.GetType().GetEvent("BodyDied").AddEventHandler(state, (Action)(() => bodyDied++));
            var defeatStarted = 0;
            flowType.GetEvent("DefeatStarted").AddEventHandler(flow, (Action)(() => defeatStarted++));
            var struck = new List<string>();
            death.GetType().GetEvent("Struck").AddEventHandler(death, (Action<string, Vector3>)((reason, at) => struck.Add(reason)));
            var jumpStartedAt = -1f;
            strikeType.GetEvent("JumpStarted").AddEventHandler(strike, (Action<GameObject, Vector2>)((b, t) => jumpStartedAt = Time.realtimeSinceStartup));

            // 1) 보스가 그 패턴에 들어갈 때까지 둔다(실제 시간으로 흐른다).
            var list = c.AtTelegraph ? boss.Started : boss.Activated;
            yield return WaitUntil(() => list.Count > 0, 12f, label + " 패턴 진입");
            yield return null;

            var hpBefore = PlayerHp();
            var liveBefore = EnemyProjectile2D.LiveCount;
            var newBefore = NewObjects(baseline);
            var patternEventsBefore = boss.Started.Count + boss.Activated.Count + boss.Finished.Count;
            var damagedBefore = damageSources.Count;
            var bossPositionBefore = bossObject.transform.position;

            var begun = (bool)strikeType.GetMethod("Begin").Invoke(strike, new object[] { bossObject, c.Boss });
            Assert.That(begun, Is.True, label + " Begin");
            var liveAfterBegin = EnemyProjectile2D.LiveCount;
            var newAfterBegin = NewObjects(baseline);

            // 2) 대사·웅크림·점프 동안: 보스 공격이 플레이어를 해치거나 사망을 일으키지 않는지, 패턴이 진행되지 않는지.
            var minHp = hpBefore;
            var damagedDuringJump = 0;
            var deadBeforeLanding = false;
            var maxLiveDuringJump = liveAfterBegin;
            var patternEventsAtJumpStart = -1;
            var newAtJumpStart = (List<string>)null;
            var landedFrameDeadReason = (string)null;
            var end = Time.realtimeSinceStartup + 10f;
            while (!(bool)Get(strike, "HasLanded") && (bool)Get(strike, "IsRunning") && Time.realtimeSinceStartup < end)
            {
                minHp = Mathf.Min(minHp, PlayerHp());
                damagedDuringJump = damageSources.Count - damagedBefore;
                maxLiveDuringJump = Mathf.Max(maxLiveDuringJump, EnemyProjectile2D.LiveCount);
                if ((bool)Get(state, "IsGameOverRequested") && !(bool)Get(strike, "HasLanded")) deadBeforeLanding = true;
                if (patternEventsAtJumpStart < 0 && jumpStartedAt >= 0f)
                {
                    patternEventsAtJumpStart = boss.Started.Count + boss.Activated.Count + boss.Finished.Count;
                    newAtJumpStart = NewObjects(baseline);
                }

                yield return null;
            }

            Assert.That((bool)Get(strike, "HasLanded"), Is.True, label + " 착지(Kill)까지 도달");
            var patternEventsAtLanding = boss.Started.Count + boss.Activated.Count + boss.Finished.Count;
            var bossMovedDuringJump = Vector2.Distance(bossPositionBefore, bossObject.transform.position);
            var gameOverRequested = (bool)Get(state, "IsGameOverRequested");
            landedFrameDeadReason = (string)Get(death, "LastReason");
            var damagedAtLanding = damageSources.Count;
            var liveAtLanding = EnemyProjectile2D.LiveCount;
            var newAtLanding = NewObjects(baseline);

            // 3) 착지 뒤 사망 슬로우(약 2초) 동안 보스가 새 공격을 내는지, 사망 흐름이 한 번만 가는지.
            var maxLiveAfter = liveAtLanding;
            var states = new List<string> { FlowState };
            var deadline = Time.realtimeSinceStartup + 8f;
            while (FlowState != "GameOver" && Time.realtimeSinceStartup < deadline)
            {
                maxLiveAfter = Mathf.Max(maxLiveAfter, EnemyProjectile2D.LiveCount);
                if (states[states.Count - 1] != FlowState) states.Add(FlowState);
                yield return null;
            }

            states.Add(FlowState);
            for (var i = 0; i < 5; i++) yield return null;
            var damagedAfterLanding = damageSources.Count - damagedAtLanding;
            var liveGameOver = EnemyProjectile2D.LiveCount;
            var newGameOver = NewObjects(baseline);
            var patternEventsAtGameOver = boss.Started.Count + boss.Activated.Count + boss.Finished.Count;

            // 4) 재시작(새 런): 이전 런의 공격 잔재가 이어지는지.
            var restarted = (bool)flowType.GetMethod("StartGame").Invoke(flow, null);
            yield return null;
            var stateAfterRestart = FlowState;
            var liveRestart = EnemyProjectile2D.LiveCount;
            var newRestart = NewObjects(baseline);
            var overlayLeft = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(t => t.name.StartsWith("BossTimeOver"));
            var bodyShown = bossObject != null && bossObject.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled);

            Debug.Log("[V731] " + label
                + $" | 시작 전 HP {hpBefore} 투사체 {liveBefore} 새오브젝트 [{Summarize(newBefore)}]"
                + $" | Begin 직후 투사체 {liveAfterBegin} 새오브젝트 [{Summarize(newAfterBegin)}]"
                + $" | 점프 중 최소HP {minHp} 피해횟수 {damagedDuringJump} 착지 전 사망 {deadBeforeLanding} 투사체최대 {maxLiveDuringJump} 패턴이벤트 {patternEventsBefore}->{patternEventsAtJumpStart}->{patternEventsAtLanding} 보스이동 {bossMovedDuringJump:F2}"
                + $" | 점프시작 새오브젝트 [{Summarize(newAtJumpStart ?? new List<string>())}]"
                + $" | 착지 사유 '{landedFrameDeadReason}' 투사체 {liveAtLanding} 새오브젝트 [{Summarize(newAtLanding)}]"
                + $" | 착지 뒤 투사체최대 {maxLiveAfter} 피해횟수 {damagedAfterLanding} 상태 {string.Join(">", states)} 패턴이벤트 {patternEventsAtLanding}->{patternEventsAtGameOver}"
                + $" | GameOver 투사체 {liveGameOver} 새오브젝트 [{Summarize(newGameOver)}]"
                + $" | 재시작 {restarted}/{stateAfterRestart} 투사체 {liveRestart} 새오브젝트 [{Summarize(newRestart)}] 점프연출잔재 {overlayLeft} 보스그림복구 {bodyShown}"
                + $" | 사망요청로그 {gameOverRequestLogs} 거부로그 {rejectedGameOverLogs} DefeatStarted {defeatStarted} BodyDied {bodyDied} Struck {struck.Count}");

            // ---- 단언: 현재 동작 중 "먼저 죽이지 않음"·"이중 발행 없음" ----
            Assert.That(deadBeforeLanding, Is.False, label + ": 착지 전에는 사망(게임 오버 요청)이 없다.");
            Assert.That(damagedDuringJump, Is.EqualTo(0), label + ": 대사·웅크림·점프 동안 보스 공격이 플레이어에게 피해를 주지 않는다.");
            Assert.That(minHp, Is.EqualTo(hpBefore), label + ": 점프 중 HP가 줄지 않는다.");
            Assert.That(gameOverRequested, Is.True, label + ": 착지 순간 사망이 확정된다.");
            Assert.That(landedFrameDeadReason, Is.EqualTo($"시간 종료({BossNames[c.Boss]})"), label + ": 사망 원인은 시간 종료 문자열이다.");
            Assert.That(struck.Count, Is.EqualTo(1), label + ": 시간 종료 사망은 한 번만 확정된다.");
            Assert.That(gameOverRequestLogs, Is.EqualTo(1), label + ": 게임 오버 요청은 한 번만 일어난다.");
            Assert.That(defeatStarted, Is.EqualTo(1), label + ": 사망 슬로우(DefeatStarted)는 한 번만 시작된다.");
            Assert.That(bodyDied, Is.EqualTo(0), label + ": 시간 종료 사망은 육체 붕괴(BodyDied) 이벤트를 따로 내지 않는다.");
            Assert.That(damagedAfterLanding, Is.EqualTo(0), label + ": 착지 뒤 보스 공격 피해로 이중 사망 처리가 일어나지 않는다.");
            Assert.That(states.Last(), Is.EqualTo("GameOver"), label + ": 기존 게임 오버 흐름으로 간다.");
            Assert.That(patternEventsAtJumpStart, Is.EqualTo(patternEventsBefore), label + ": 점프 연출 동안 보스 패턴은 진행하지 않는다(정지).");
            Assert.That(overlayLeft, Is.EqualTo(0), label + ": 새 런 시작 뒤 점프 연출 오브젝트가 남지 않는다.");
        }
    }
}
#endif
