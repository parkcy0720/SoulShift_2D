using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>
    /// 웨이브 이벤트(#629)를 실제 SpawnDirector·어댑터·컨트롤러·GameFlow로 확인한다. Assembly-CSharp 타입은 리플렉션으로 만든다(다른 PlayMode 시험과 같은 방식).
    /// 보스 처치는 BossDirector.BossKilled 이벤트를 직접 발행해 흉내 낸다(실제 보스를 잡는 경로는 BossDirector 시험이 맡는다).
    /// 일반 생성 간격은 매우 길게 두어 보이는 적은 모두 웨이브가 만든 것이다.
    /// </summary>
    public sealed class WaveEventPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Duration = 1f;   // 웨이브 길이(초)
        private const float Rate = 10f;      // 초당 마릿수 → 총 10마리

        private readonly List<Object> created = new List<Object>();
        private Component gameFlow, runClock, spawnDirector, controller, bossDirector;
        private WaveEventSettings waveSettings;
        private GameObject prefabA, prefabB;
        private Camera viewCamera;
        private Component mapBounds;

        private bool armPeriodicOnPlay;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            armPeriodicOnPlay = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var e in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(e.gameObject);
            Time.timeScale = 1f;
        }

        // ---- 시험 ----

        [UnityTest]
        public IEnumerator Pause_StopsSpawnAndTimer_ResumeContinues()
        {
            Build();
            Play();
            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => Count() >= 1, 3f); // 헤드리스에서는 프레임이 짧아 시간 기준으로 기다린다
            var before = Count();
            Assert.Greater(before, 0, "시작 직후 일부는 만들어졌어야 한다");
            Assert.Less(before, 10);

            Call(gameFlow, "Pause");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(before, Count(), "Menu 정지 중에는 스폰이 멈춘다");
            Assert.IsTrue((bool)Get(controller, "IsActive"));

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(10, (int)Get(controller, "SpawnedCount"), "재개 뒤 남은 수를 마저 만들어 총 rate×duration");
        }

        [UnityTest]
        public IEnumerator SelectionAndShopPause_StopsWave()
        {
            Build();
            Play();
            StartWave(false);
            yield return WaitUntil(() => Count() >= 1, 3f); // 헤드리스에서는 프레임이 짧아 시간 기준으로 기다린다
            var reasonType = CoreType("SoulShift.Core.PauseReason");

            var selection = Enum.Parse(reasonType, "Selection");
            Assert.IsTrue((bool)gameFlow.GetType().GetMethod("Pause", new[] { reasonType }).Invoke(gameFlow, new[] { selection }));
            var n = Count();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(n, Count(), "상자·능력 선택 정지 중 멈춘다");
            gameFlow.GetType().GetMethod("Resume", new[] { reasonType }).Invoke(gameFlow, new[] { selection });

            var shop = Enum.Parse(reasonType, "Shop");
            Assert.IsTrue((bool)gameFlow.GetType().GetMethod("Pause", new[] { reasonType }).Invoke(gameFlow, new[] { shop }));
            n = Count();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(n, Count(), "인게임 상점 정지 중 멈춘다");
            gameFlow.GetType().GetMethod("Resume", new[] { reasonType }).Invoke(gameFlow, new[] { shop });
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
        }

        [UnityTest]
        public IEnumerator Restart_ResetsWaveAndRemovesWaveEnemies()
        {
            Build();
            Play();
            StartWave(false);
            yield return WaitUntil(() => Count() >= 3, 3f);
            Assert.Greater(EnemiesInScene().Length, 0);

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame"); // 새 런: RunResetRequested
            yield return null;

            Assert.IsFalse((bool)Get(controller, "IsActive"), "재시작하면 이벤트가 끝난다");
            Assert.AreEqual(0, (int)Get(controller, "SpawnedCount"));
            Assert.AreEqual(0, EnemiesInScene().Length, "웨이브가 만든 적도 clearOnRunReset으로 지워진다");

            // 재시작 뒤 첫 보스는 다시 발동한다.
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsActive"));
        }

        [UnityTest]
        public IEnumerator WaveEnemies_ComeOnlyFromCurrentPhaseComposition()
        {
            Build();
            Play();
            StartWave(false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            var enemies = EnemiesInScene();
            Assert.AreEqual(10, enemies.Length);
            Assert.IsTrue(enemies.All(e => e.name.StartsWith("WaveA")), "현재 구간 구성(A)에서만 나온다: " + string.Join(",", enemies.Select(e => e.name).Distinct()));
            Assert.IsTrue(enemies.All(e => !IsOnScreen(e.transform.position)), "화면 안에는 만들지 않는다");
        }

        [UnityTest]
        public IEnumerator BossKills_FirstWave_SecondWaveWithElite_FinalNothing()
        {
            Build(1f);
            Play();
            Call(controller, "SetEliteHooks", (Func<GameObject, bool>)(go => true), null);

            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"), "첫 번째 보스: 웨이브만");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(0, (int)Get(controller, "EliteCount"));

            KillBoss(1, false);
            Assert.IsTrue((bool)Get(controller, "IsActive"));
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "두 번째 보스: 웨이브 + 엘리트");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(6, (int)Get(controller, "EliteCount"), "확률 1, 상한 6");

            KillBoss(2, true);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "최종 보스는 시작하지 않는다");

            // 같은 번호를 두 번 알려도 다시 시작하지 않는다.
            KillBoss(0, false);
            Assert.IsFalse((bool)Get(controller, "IsActive"));
        }

        [UnityTest]
        public IEnumerator Elite_UsesRealMobElite_AndRaisesEvent()
        {
            Build(1f);
            Play();
            var elites = new List<GameObject>();
            Action<GameObject> handler = go => elites.Add(go);
            controller.GetType().GetEvent("EliteSpawned").AddEventHandler(controller, handler);

            KillBoss(1, false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            Assert.AreEqual(6, elites.Count);
            var eliteType = CoreType("SoulShift.Mobs.MobElite");
            Assert.IsTrue(elites.All(e => (bool)eliteType.GetProperty("IsElite").GetValue(e.GetComponent(eliteType))), "실제 MobElite가 적용된다");
            Assert.AreEqual(1.5f, elites[0].transform.localScale.x / prefabA.transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator Monologue_FirstBoss_WaveSignalOnce_NoEliteSignal()
        {
            Build(1f);
            Play();
            var cues = new List<string>();
            using (SubscribeCues(cues))
            {
                KillBoss(0, false);
                yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            }
            CollectionAssert.AreEqual(new[] { "Wave" }, cues, "첫 번째 보스: 웨이브 신호 1회, 엘리트 신호 없음");
        }

        [UnityTest]
        public IEnumerator Monologue_SecondBoss_WaveOnce_EliteOncePerEvent_AndAgainAfterRestart()
        {
            Build(1f);
            Play();
            Call(controller, "SetEliteHooks", (Func<GameObject, bool>)(go => true), null);
            var cues = new List<string>();
            using (SubscribeCues(cues))
            {
                KillBoss(1, false);
                yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
                Assert.AreEqual(6, (int)Get(controller, "EliteCount"));
                CollectionAssert.AreEqual(new[] { "Wave", "Elite" }, cues, "엘리트가 6마리여도 엘리트 신호는 이벤트당 1회");

                // 재시작하면 새 런의 같은 이벤트에서 다시 한 번씩 나온다(상태가 어긋나지 않는다).
                Call(gameFlow, "GameOver");
                Call(gameFlow, "StartGame");
                cues.Clear();
                KillBoss(1, false);
                yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
                CollectionAssert.AreEqual(new[] { "Wave", "Elite" }, cues);
            }
        }

        [UnityTest]
        public IEnumerator Controller_DoesNotDoubleSubscribe_AfterDisableEnable()
        {
            Build();
            Play();
            var go = ((Component)controller).gameObject;
            go.SetActive(false);
            go.SetActive(true);
            go.SetActive(false);
            go.SetActive(true);
            yield return null;

            var started = 0;
            Action onStarted = () => started++;
            controller.GetType().GetEvent("WaveStarted").AddEventHandler(controller, onStarted);
            KillBoss(0, false);
            Assert.AreEqual(1, started, "구독이 중복되면 시작 이벤트가 두 번 온다");
        }

        // ---- #668 2차 리뷰: 해상도 무관 사방 스폰, 모서리 대체 방향, 등장 연출 중 보류 ----

        // 카메라·중심을 (x, y)에 두고 16:9, 지정 orthographicSize로 만든다(1280x720 = 11.25, 배율 1).
        private Transform Frame(float orthoSize, Vector2 at)
        {
            viewCamera.orthographicSize = orthoSize;
            viewCamera.aspect = 16f / 9f;
            viewCamera.transform.position = new Vector3(at.x, at.y, -10f);
            var player = new GameObject("Wave center (test)");
            created.Add(player);
            player.transform.position = at;
            Set(controller, "center", player.transform);
            return player.transform;
        }

        private static int SectorOf(Vector3 p, Vector2 center)
        {
            var d = (Vector2)p - center;
            var angle = (Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f) % 360f;
            return Mathf.Min(Mathf.FloorToInt(angle / 45f), 7);
        }

        [UnityTest]
        public IEnumerator Resolution720p_EveryDirectionGetsEnemies_AllOffScreen()
        {
            Build();
            Set(waveSettings, "spawnsPerSecond", 80f); // 80마리: 방향별 10마리
            Play();
            Frame(11.25f, Vector2.zero);
            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            var enemies = EnemiesInScene();
            var perSector = new int[8];
            foreach (var e in enemies) perSector[SectorOf(e.transform.position, Vector2.zero)]++;
            Debug.Log($"[WAVE-720p] total={enemies.Length}/80 perSector={string.Join(",", perSector)} skipped={Get(controller.GetType().GetField("runner", Any).GetValue(controller), "SkippedCount")}");
            Assert.AreEqual(80, enemies.Length, "720p에서도 계획한 수량을 모두 만든다");
            Assert.IsTrue(perSector.All(n => n >= 8), "8방향 모두에서 생성: " + string.Join(",", perSector));
            Assert.IsTrue(enemies.All(e => !IsOnScreen(e.transform.position)), "화면 안에는 만들지 않는다");
        }

        [UnityTest]
        public IEnumerator MapCorner_PlayerNearSouthWest_MostPlannedEnemiesAreStillMade()
        {
            Build();
            Call(mapBounds, "Configure", new Rect(-5f, -5f, 110f, 110f), new Rect(5f, 5f, 90f, 90f));
            Set(waveSettings, "spawnsPerSecond", 60f); // 60마리 계획
            Play();
            Frame(5f, new Vector2(6f, 6f));
            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            var enemies = EnemiesInScene();
            Debug.Log($"[WAVE-CORNER] total={enemies.Length}/60");
            // 근거: 모서리에서도 화면 밖 위치(동쪽·북쪽)는 충분하므로 방향을 바꿔 가며 찾으면 거의 전부 만들어진다.
            // 이전 규칙은 방향 구간 8개 중 서·남쪽 4개가 범위 밖이라 최소 30마리(50%)가 사라졌다.
            Assert.GreaterOrEqual(enemies.Length, 54, "계획 60마리의 90% 이상");
            Assert.IsTrue(enemies.All(e => e.transform.position.x >= 5f && e.transform.position.y >= 5f), "맵 밖에는 만들지 않는다");
        }

        [UnityTest]
        public IEnumerator SpawnerDisabled_WaveTimeAndSpawnsPause_ResumeWithRemainingTime()
        {
            Build();
            Play();
            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => Count() >= 2, 3f);

            // 보스 등장 연출은 일반 스포너(SpawnDirector)를 꺼 둔다. 그동안 웨이브도 멈춘다.
            ((Behaviour)spawnDirector).enabled = false;
            var before = Count();
            var runner = controller.GetType().GetField("runner", Any).GetValue(controller);
            var elapsed = (float)Get(runner, "Elapsed");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(before, Count(), "스포너가 꺼진 동안 생성이 없다");
            Assert.AreEqual(elapsed, (float)Get(runner, "Elapsed"), 1e-4f, "웨이브 시간도 흐르지 않는다");
            Assert.IsTrue((bool)Get(controller, "IsActive"), "취소되지 않고 보류된다");

            ((Behaviour)spawnDirector).enabled = true;
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(10, Count(), "재개 뒤 남은 시간으로 계획 수량을 마저 만든다");
        }

        [UnityTest]
        public IEnumerator SpawnEnemyAt_ReturnsNullWhileDirectorDisabled()
        {
            Build();
            Play();
            Assert.IsNotNull(Call(spawnDirector, "SpawnEnemyAt", new Vector2(30f, 30f)), "켜져 있으면 만든다");
            ((Behaviour)spawnDirector).enabled = false;
            Assert.IsNull(Call(spawnDirector, "SpawnEnemyAt", new Vector2(30f, 30f)), "꺼져 있으면 null");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WaveEnemies_AreNotCounted_RegularSpawnKeepsReachingPhaseMax()
        {
            Build();
            SetPhaseSpawn(0.05f, 3);
            Set(waveSettings, "spawnsPerSecond", 60f);
            Set(waveSettings, "maxSpawnPerFrame", 100);
            Play();
            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            // 웨이브 직후: 웨이브 적 60마리가 살아 있어도 일반 생성은 구간 최대(3)까지 이어진다.
            Assert.AreEqual(60, WaveEnemies().Length, "웨이브 적 60마리");
            yield return WaitUntil(() => RegularEnemies().Length >= 3, 5f);
            Assert.AreEqual(3, RegularEnemies().Length, "일반 적은 구간 최대까지 만들어진다");
            Assert.AreEqual(3, (int)Call(spawnDirector, "CountAlive"), "CountAlive는 웨이브 적을 세지 않는다");

            // 웨이브가 끝나고 시간이 지난 뒤에도 구간 최대에서 유지되고 넘지 않는다.
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(3, RegularEnemies().Length);
            Assert.AreEqual(60, WaveEnemies().Length);

            // 일반 적이 줄면 웨이브 적이 60마리여도 다시 채운다.
            Object.DestroyImmediate(RegularEnemies()[0]);
            Assert.AreEqual(2, (int)Call(spawnDirector, "CountAlive"));
            yield return WaitUntil(() => RegularEnemies().Length >= 3, 5f);
        }

        [UnityTest]
        public IEnumerator NonWaveEnemies_AreStillCounted_AndMarkerFollowsWaveEnemyLifetime()
        {
            Build();
            Play();
            // 어댑터를 거치지 않은 생성(일반 생성과 같은 경로)은 이전처럼 센다.
            var plain = (GameObject)Call(spawnDirector, "SpawnEnemyAt", new Vector2(30f, 30f));
            Assert.IsNotNull(plain);
            Assert.IsNull(plain.GetComponent(MarkerType()));
            Assert.AreEqual(1, (int)Call(spawnDirector, "CountAlive"));

            Assert.IsTrue(StartWave(false));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(10, WaveEnemies().Length);
            Assert.AreEqual(1, (int)Call(spawnDirector, "CountAlive"), "웨이브 적 10마리는 세지 않는다");

            // 웨이브 적이 사라져도 카운트는 어긋나지 않는다.
            Object.DestroyImmediate(WaveEnemies()[0]);
            Assert.AreEqual(1, (int)Call(spawnDirector, "CountAlive"));
            Object.DestroyImmediate(plain);
            Assert.AreEqual(0, (int)Call(spawnDirector, "CountAlive"));

            // 재시작: 웨이브 적과 표식이 함께 사라지고 카운트는 0이다.
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.AreEqual(0, WaveEnemies().Length);
            Assert.AreEqual(0, Object.FindObjectsByType(MarkerType(), FindObjectsSortMode.None).Length, "표식이 남지 않는다");
            Assert.AreEqual(0, (int)Call(spawnDirector, "CountAlive"));
        }

        [UnityTest]
        public IEnumerator FrameSpawnCap_LimitsPerFrame_AndCarriesRemainderToNextFrames()
        {
            Build();
            Set(waveSettings, "spawnsPerSecond", 60f);
            Set(waveSettings, "maxSpawnPerFrame", 4);
            Play();
            Assert.IsTrue(StartWave(false));
            var last = 0;
            var maxStep = 0;
            var guard = 0;
            while ((bool)Get(controller, "IsActive") && guard++ < 200000)
            {
                yield return null;
                var now = Count();
                maxStep = Mathf.Max(maxStep, now - last);
                last = now;
            }

            Assert.LessOrEqual(maxStep, 4, "한 프레임 생성 수가 상한 이하");
            Assert.AreEqual(60, Count(), "남은 몫이 다음 프레임으로 이어져 계획 수량을 채운다");
        }

        // ---- 보스 처치 웨이브 지연(#738) ----

        [UnityTest]
        public IEnumerator PostKillDelay_NoWaveBeforeDelay_ThenExactlyOneWaveStarted()
        {
            Build(0f, 0.3f);
            Play();
            var started = CountWaveStarted();
            var cues = new List<string>();
            using (SubscribeCues(cues))
            {
                KillBoss(0, false);
                yield return Frames(2);

                Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"), "처치 직후에는 예약만 된다");
                Assert.IsFalse((bool)Get(controller, "IsActive"), "지연 전에는 웨이브가 시작되지 않는다");
                Assert.AreEqual(0, started.Value, "지연 전에는 WaveStarted가 없다");
                Assert.AreEqual(0, Count());
                Assert.AreEqual(0, WaveEnemies().Length, "지연 전에는 웨이브 적이 없다");
                CollectionAssert.IsEmpty(cues, "지연 전에는 웨이브 경고·사이렌 신호가 없다");

                yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 5f);
                Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
                yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            }

            Assert.AreEqual(1, started.Value, "지연 뒤 WaveStarted는 정확히 한 번");
            Assert.AreEqual(10, Count(), "지연 뒤 웨이브가 계획 수량을 만든다");
            CollectionAssert.AreEqual(new[] { "Wave" }, cues);
        }

        [UnityTest]
        public IEnumerator PostKillDelay_SecondBoss_StartsWithElite_AfterDelay()
        {
            Build(1f, 0.2f);
            Play();
            Call(controller, "SetEliteHooks", (Func<GameObject, bool>)(go => true), null);

            KillBoss(1, false);
            yield return Frames(2);
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"), "예약 중에는 엘리트도 켜지지 않는다");
            Assert.AreEqual(0, (int)Get(controller, "EliteCount"));

            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 5f);
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "두 번째 보스: 지연 뒤 웨이브 + 엘리트");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(6, (int)Get(controller, "EliteCount"));
        }

        [UnityTest]
        public IEnumerator PostKillDelay_FinalBoss_SchedulesNothing()
        {
            Build(0f, 0.1f);
            Play();
            var started = CountWaveStarted();

            KillBoss(2, true);
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "최종 보스는 예약하지 않는다");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.AreEqual(0, started.Value);
        }

        [UnityTest]
        public IEnumerator PostKillDelay_SameBossEventTwice_OneReservationOneWave()
        {
            Build(0f, 0.2f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            KillBoss(0, false);
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 5f);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            Assert.AreEqual(1, started.Value, "같은 보스 이벤트가 두 번 와도 웨이브는 한 번");
            Assert.AreEqual(10, Count());
        }

        [UnityTest]
        public IEnumerator PostKillDelay_UserPause_FreezesDelay_ResumeContinues_NoDoubleStart()
        {
            Build(0f, 0.3f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            Call(gameFlow, "Pause"); // 메뉴 정지
            var frozen = (float)Get(controller, "ScheduledWaveRemaining");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"), "사용자 일시정지 중에는 지연이 흐르지 않아 아직 예약 상태");
            Assert.AreEqual(frozen, (float)Get(controller, "ScheduledWaveRemaining"), 1e-6f);
            Assert.IsFalse((bool)Get(controller, "IsActive"));

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 5f);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(1, started.Value, "재개 뒤에도 웨이브는 한 번만 시작한다");
        }

        [UnityTest]
        public IEnumerator PostKillDelay_FlowsDuringBossDefeatPause_ButNotWhenMenuIsAlsoOpen()
        {
            Build(0f, 0.3f);
            Play();
            var reasonType = CoreType("SoulShift.Core.PauseReason");
            var defeat = Enum.Parse(reasonType, "BossDefeat");
            var holder = new object();

            KillBoss(0, false);
            Assert.IsTrue((bool)gameFlow.GetType().GetMethod("Hold", new[] { reasonType, typeof(object) }).Invoke(gameFlow, new[] { defeat, holder }),
                "처치 대사 정지(BossDefeat)를 건다");

            // 메뉴가 겹치면 멈춘다.
            Call(gameFlow, "Pause");
            var frozen = (float)Get(controller, "ScheduledWaveRemaining");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(frozen, (float)Get(controller, "ScheduledWaveRemaining"), 1e-6f, "BossDefeat + 메뉴 정지에서는 지연이 멈춘다");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Call(gameFlow, "Resume");

            // BossDefeat만 남으면(게임은 정지) 지연은 흐른다 → 대사가 끝나기 전에도 시간이 줄어, 대사 구간이 지연에 포함된다.
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 5f);
            Assert.IsFalse((bool)Get(gameFlow, "IsPlaying"), "대사 정지 중에도 지연이 끝나 웨이브가 시작된다(실제 시간 기준)");
            Assert.AreEqual(0, Count(), "그러나 게임이 정지한 동안은 적을 만들지 않는다");

            gameFlow.GetType().GetMethod("Release", new[] { reasonType, typeof(object) }).Invoke(gameFlow, new[] { defeat, holder });
            yield return WaitUntil(() => Count() > 0, 3f);
        }

        [UnityTest]
        public IEnumerator PostKillDelay_GameOver_CancelsReservation_NoWaveAfterRestart()
        {
            Build(0f, 0.3f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Call(gameFlow, "GameOver");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "게임 오버에서 예약이 취소된다");

            Call(gameFlow, "StartGame"); // 새 런
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "재시작 뒤 이전 런의 웨이브가 남지 않는다");
            Assert.AreEqual(0, started.Value);
            Assert.AreEqual(0, WaveEnemies().Length);

            // 새 런의 첫 보스는 다시 정상 예약된다.
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
        }

        [UnityTest]
        public IEnumerator PostKillDelay_BackToTitle_AndImmediateRestart_CancelReservation()
        {
            Build(0f, 0.3f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            Call(gameFlow, "Pause");
            Call(gameFlow, "BackToStart"); // 일시정지 → 타이틀
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "타이틀 복귀에서 예약이 취소된다");

            Play();
            KillBoss(0, false); // 같은 번호 보스: 새 런이라 다시 예약된다
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame"); // 지연 중 바로 재시작
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(0, started.Value, "지연 중 재시작하면 웨이브가 남지 않는다");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
        }

        [UnityTest]
        public IEnumerator PostKillDelay_WaveAlreadyActive_NoSecondStart_OnlyEliteTurnsOn()
        {
            Build(1f, 0.1f);
            Play();
            Assert.IsTrue(StartWave(false)); // 이미 진행 중인 웨이브(주기 웨이브 등)
            var started = CountWaveStarted();

            KillBoss(1, false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsWaveScheduled"), 5f);

            Assert.AreEqual(0, started.Value, "진행 중이면 새 웨이브를 시작하지 않는다(한 번에 최대 1개)");
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "엘리트만 켠다");
        }

        // ---- 처치 대사 종료 신호(#738): BossArrivalSequence.KillDialogueFinished로 대기 중인 웨이브를 푼다 ----

        [UnityTest]
        public IEnumerator KillDialogueSignal_ReleasesPendingWaveOnce_DuplicateSignalIgnored()
        {
            Build(0f, 60f); // 안전 상한을 매우 길게 둬 신호만으로 시작함을 확인한다
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            yield return Frames(3);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Assert.AreEqual(0, started.Value, "신호 전에는 WaveStarted가 없다");

            RaiseKillDialogueFinished(0);
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "신호로 예약이 풀린다");
            Assert.AreEqual(1, started.Value, "신호 직후 WaveStarted 한 번");
            RaiseKillDialogueFinished(0);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(1, started.Value, "같은 신호가 두 번 와도 웨이브는 한 번");
            Assert.AreEqual(10, Count());
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_BeforeKill_StartsImmediately_WhenKillArrives()
        {
            Build(0f, 60f);
            Play();
            var started = CountWaveStarted();

            RaiseKillDialogueFinished(0); // 스토리 끄기: 대사를 건너뛴다는 신호가 처치 이벤트보다 먼저 온다
            Assert.AreEqual(0, started.Value, "처치 전에는 웨이브가 없다");
            KillBoss(0, false);
            Assert.AreEqual(1, started.Value, "처치와 같은 프레임에 지연 없이 시작");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(1, started.Value);
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_OtherBossIndex_DoesNotRelease()
        {
            Build(0f, 60f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            RaiseKillDialogueFinished(1); // 다른 보스의 신호
            yield return Frames(3);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Assert.AreEqual(0, started.Value);

            RaiseKillDialogueFinished(0);
            Assert.AreEqual(1, started.Value);
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_FinalBossSignalBeforeKill_StartsNothing()
        {
            Build(0f, 60f);
            Play();
            var started = CountWaveStarted();

            RaiseKillDialogueFinished(2);
            KillBoss(2, true);
            yield return Frames(3);
            Assert.AreEqual(0, started.Value, "최종 보스는 신호와 관계없이 웨이브가 없다");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_GameOverClearsStaleSignalAndReservation()
        {
            Build(0f, 60f);
            Play();
            var started = CountWaveStarted();

            RaiseKillDialogueFinished(0); // 처치 전에 온 신호가 새 런에 남으면 안 된다
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            KillBoss(0, false);
            yield return Frames(3);
            Assert.AreEqual(0, started.Value, "이전 런의 신호로 새 런의 웨이브가 바로 시작되지 않는다");
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));

            Call(gameFlow, "GameOver"); // 대사 도중 게임 오버: 신호 없이 취소
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
            RaiseKillDialogueFinished(0);
            Call(gameFlow, "StartGame");
            yield return Frames(3);
            Assert.AreEqual(0, started.Value);
            Assert.IsFalse((bool)Get(controller, "IsActive"));
        }

        [Test]
        public void PostKillDelay_DefaultIs20SecondsFallback()
        {
            var host = Inactive("WaveEventDefault"); // 비활성이라 Awake가 돌지 않는다
            var fresh = host.AddComponent(CoreType("SoulShift.Core.WaveEventController"));
            Assert.AreEqual(20f, (float)Get(fresh, "PostBossKillWaveDelay"), 1e-6f, "신호가 안 올 때의 안전 상한");
            Assert.AreEqual(30f, (float)Get(fresh, "PostDialogueWaveGap"), 1e-6f, "처치 대사가 끝난 뒤 웨이브까지의 텀");
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_StartsTheGapInsteadOfTheWave_ThenWaveAfterGap()
        {
            Build(0f, 60f, 1.5f); // 시험용으로 텀을 1.5초로 줄였다(기본 30초)
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            yield return Frames(3);
            RaiseKillDialogueFinished(0);
            Assert.AreEqual(0, started.Value, "대사가 끝나도 텀 동안은 시작하지 않는다");
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"), "텀 동안 예약이 남는다");
            Assert.That((float)Get(controller, "ScheduledWaveRemaining"), Is.InRange(1.0f, 1.5f), "남은 시간이 텀으로 다시 정해진다");

            RaiseKillDialogueFinished(0); // 같은 신호가 또 와도 텀이 다시 시작되지 않는다
            yield return WaitUntil(() => started.Value > 0, 5f);
            Assert.AreEqual(1, started.Value, "텀이 끝나면 정확히 한 번 시작");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
        }

        [UnityTest]
        public IEnumerator KillDialogueSignal_BeforeKill_WaitsTheGapAfterKill()
        {
            Build(0f, 60f, 1.5f);
            Play();
            var started = CountWaveStarted();

            RaiseKillDialogueFinished(0); // 스토리 끄기: 대사를 건너뛴다는 신호가 처치보다 먼저 온다
            KillBoss(0, false);
            Assert.AreEqual(0, started.Value, "대사를 건너뛴 처치도 텀을 둔다");
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            yield return WaitUntil(() => started.Value > 0, 5f);
            Assert.AreEqual(1, started.Value);
        }

        [UnityTest]
        public IEnumerator Gap_IsCancelledByGameOver_NeverStartsTheWave()
        {
            Build(0f, 60f, 3f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            RaiseKillDialogueFinished(0);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Call(gameFlow, "GameOver");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "게임 오버에서 텀 예약도 취소된다");
            yield return Frames(5);
            Assert.AreEqual(0, started.Value);
        }

        [UnityTest]
        public IEnumerator Elite_OnlyBodiesBecomeElite_MobsNever()
        {
            Build(1f);
            Play();
            var made = new List<GameObject>();
            controller.GetType().GetMethod("SetEliteHooks").Invoke(controller, new object[] { (Func<GameObject, bool>)(go => { made.Add(go); return true; }), (Func<float>)(() => 0f) });
            StartWave(true); // 엘리트가 켜진다. 생성은 다음 프레임부터라 아래 두 호출이 먼저다.

            GameObject Marked(string name, bool body)
            {
                var go = new GameObject(name);
                created.Add(go);
                var marker = go.AddComponent(MarkerType());
                MarkerType().GetField("IsBody").SetValue(marker, body);
                return go;
            }

            var mob = Marked("MobLike", false);
            var bodyEnemy = Marked("BodyLike", true);
            Call(controller, "OnWaveEnemySpawned", mob, Vector2.zero);
            Call(controller, "OnWaveEnemySpawned", bodyEnemy, Vector2.zero);

            Assert.IsFalse(made.Contains(mob), "잡몹은 엘리트가 되지 않는다");
            Assert.IsTrue(made.Contains(bodyEnemy), "몸 적 4종은 엘리트가 될 수 있다");
            Assert.AreEqual(1, (int)Get(controller, "EliteCount"));
            yield return null;
        }

        private sealed class Counter { public int Value; }

        private Counter CountWaveStarted()
        {
            var counter = new Counter();
            controller.GetType().GetEvent("WaveStarted").AddEventHandler(controller, (Action)(() => counter.Value++));
            return counter;
        }

        // ---- #680 주기 웨이브(60초마다 20초): 시험에서는 간격·지속을 초 단위로 줄여 실제 시계로 확인한다 ----

        // 기존 주기 시험은 런 시작부터 타이머가 도는 것을 전제로 하므로, 주기 타이머를 바로 켠다(중간 보스 처치 전에는 꺼져 있는 새 규칙은 아래 #738 주기 시험이 따로 확인한다).
        private void SetPeriodic(float interval, float duration, float multiplier = 1f)
        {
            armPeriodicOnPlay = true;
            Call(controller, "ArmPeriodicWaves");
            Set(waveSettings, "periodicEnabled", true);
            Set(waveSettings, "periodicInterval", interval);
            Set(waveSettings, "periodicDuration", duration);
            Set(waveSettings, "periodicCountMultiplier", multiplier);
        }

        private void DisablePeriodic() => Set(waveSettings, "periodicEnabled", false);

        private int CountStarted(Action onEnded = null)
        {
            var box = new int[1];
            Action onStarted = () => box[0]++;
            controller.GetType().GetEvent("WaveStarted").AddEventHandler(controller, onStarted);
            if (onEnded != null) controller.GetType().GetEvent("WaveEnded").AddEventHandler(controller, onEnded);
            startedBox = box;
            return 0;
        }

        private int[] startedBox;

        [UnityTest]
        public IEnumerator Periodic_StartsAfterInterval_EndsAfterDuration_WaveStartedOnce()
        {
            Build();
            SetPeriodic(0.6f, 0.4f);
            Play();
            var ended = 0;
            Action onEnded = () => { ended++; DisablePeriodic(); };
            CountStarted(onEnded);

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "간격 전에는 시작하지 않는다");
            Assert.AreEqual(0, startedBox[0]);

            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 3f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            yield return WaitUntil(() => ended == 1, 5f);

            Assert.AreEqual(1, startedBox[0], "WaveStarted는 주기 웨이브당 정확히 한 번");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(4, Count(), "초당 10마리 × 0.4초 × 배율 1");
        }

        [UnityTest]
        public IEnumerator Periodic_CountMultiplier_ScalesSpawnTotal()
        {
            Build();
            SetPeriodic(0.3f, 0.5f, 2f);
            Play();
            var ended = 0;
            CountStarted(() => { ended++; DisablePeriodic(); });
            yield return WaitUntil(() => ended == 1, 5f);
            Assert.AreEqual(10, Count(), "10/초 × 0.5초 × 2배");
        }

        [UnityTest]
        public IEnumerator Periodic_PauseHoldsTimer_ResumeContinues()
        {
            Build();
            SetPeriodic(0.5f, 0.2f);
            Play();
            Call(gameFlow, "Pause");
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "정지 중에는 주기 시각이 지나도 시작하지 않는다");
            Assert.AreEqual(0f, (float)Get(controller, "PeriodicElapsed"), 1e-4f);

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 3f);
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator Periodic_HoldsWhileSpawnerDisabled_LikeBossArrival()
        {
            Build();
            SetPeriodic(0.5f, 0.2f);
            Play();
            ((Behaviour)spawnDirector).enabled = false; // 보스 등장 연출·보스전이 SpawnDirector를 꺼 둔 상태
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.AreEqual(0f, (float)Get(controller, "PeriodicElapsed"), 1e-4f, "연출 중에는 주기 타이머가 흐르지 않는다");

            ((Behaviour)spawnDirector).enabled = true;
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 3f);
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator Periodic_SkippedWhileBossWaveActive_NoDoubleStart()
        {
            Build();
            Set(waveSettings, "durationSeconds", 1f);
            SetPeriodic(0.4f, 0.2f);
            Play();
            var ended = 0;
            CountStarted(() => { ended++; DisablePeriodic(); });

            KillBoss(0, false); // 보스 처치 웨이브(1초) 시작 → 0.4초 시각에 겹침
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            yield return WaitUntil(() => ended == 1, 5f);

            Assert.AreEqual(1, startedBox[0], "겹친 주기 회차는 건너뛰어 WaveStarted가 한 번뿐");
            Assert.AreEqual(10, Count(), "보스 처치 웨이브 수량 그대로(10/초 × 1초)");
        }

        [UnityTest]
        public IEnumerator Periodic_NewRun_ResetsTimerAndWave()
        {
            Build();
            SetPeriodic(5f, 0.3f);
            Play();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Greater((float)Get(controller, "PeriodicElapsed"), 0.1f);

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.Less((float)Get(controller, "PeriodicElapsed"), 0.1f, "새 런에서 주기 타이머가 처음부터");

            // 진행 중이던 주기 웨이브도 새 런에서 끊긴다.
            SetPeriodic(0.2f, 3f);
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 3f);
            DisablePeriodic();
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(0, Count());
        }

        [UnityTest]
        public IEnumerator Periodic_WaveEnemiesNotCounted_RegularSpawnContinuesDuringWave()
        {
            Build();
            SetPhaseSpawn(0.05f, 3);
            Set(waveSettings, "maxSpawnPerFrame", 100);
            SetPeriodic(0.3f, 1.5f, 6f); // 10/초 × 1.5 × 6 = 90마리
            Play();
            yield return WaitUntil(() => (bool)Get(controller, "IsActive"), 3f);
            DisablePeriodic();
            yield return WaitUntil(() => WaveEnemies().Length >= 20 && RegularEnemies().Length >= 3, 5f);
            Assert.IsTrue((bool)Get(controller, "IsActive"), "웨이브 중에도 일반 생성이 구간 최대까지 이어진다");
            Assert.AreEqual(3, RegularEnemies().Length);
            Assert.AreEqual(3, (int)Call(spawnDirector, "CountAlive"), "CountAlive는 웨이브 적을 세지 않는다");
        }

        // ---- #719 주기 웨이브 도중 보스 처치: 보스 처치 웨이브가 우선(주기 웨이브를 끝내고 처치 웨이브를 시작) ----

        [UnityTest]
        public IEnumerator PeriodicPreempt_FirstBossAtWaveStart_BossWaveStartsWithSignal()
        {
            Build();
            Set(waveSettings, "durationSeconds", 0.5f);
            SetPeriodic(30f, 3f);
            Play();
            var ended = 0;
            CountStarted(() => ended++);

            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(1, startedBox[0]);

            KillBoss(0, false); // 주기 웨이브 시작 직후 첫 보스 처치
            Assert.AreEqual(2, startedBox[0], "처치 웨이브의 WaveStarted가 보존된다(주기 1 + 처치 1)");
            Assert.AreEqual(1, ended, "주기 웨이브는 즉시 끝난다");
            Assert.IsTrue((bool)Get(controller, "IsActive"), "처치 웨이브가 진행 중(동시에 최대 1개)");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"), "첫 보스는 엘리트 없음");

            yield return WaitUntil(() => ended == 2, 5f);
            Assert.AreEqual(2, startedBox[0]);
            Assert.AreEqual(5, Count(), "처치 웨이브 수량 10/초 × 0.5초(주기 웨이브 몫은 취소)");
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator PeriodicPreempt_SecondBossNearWaveEnd_EliteWaveKept()
        {
            Build(1f);
            Set(waveSettings, "durationSeconds", 0.5f);
            SetPeriodic(30f, 1f);
            Play();
            var ended = 0;
            CountStarted(() => ended++);

            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            yield return new WaitForSecondsRealtime(0.8f); // 주기 웨이브 종료 직전(남은 생성 몫이 거의 없다)

            KillBoss(1, false);
            Assert.IsTrue((bool)Get(controller, "IsActive"), "두 번째 보스의 처치 웨이브가 시작된다");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "엘리트 규칙이 보존된다");
            Assert.AreEqual(2, startedBox[0]);

            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(2, startedBox[0]);
            Assert.Greater((int)Get(controller, "EliteCount"), 0, "엘리트가 실제로 생성된다(확률 1)");
            DisablePeriodic();
        }

        // #788: 상한 10(저장 값과 같은 값)으로, 한 웨이브가 상한보다 많이 만들어도(30마리) 엘리트는 10마리를 넘지 않는다.
        // 첫 번째 보스 웨이브·최종 보스는 확률 1이어도 엘리트가 0마리다. 기존 시험의 6 기대값(Build 기본 상한 6)은 그대로 둔다.
        [UnityTest]
        public IEnumerator Elite788_SecondBossWave_CappedAtTen_FirstAndFinalBossHaveNone()
        {
            Build(1f, 0f, 0f, 10);
            Set(waveSettings, "durationSeconds", 3f); // 30마리 > 상한 10
            Play();
            Call(controller, "SetEliteHooks", (Func<GameObject, bool>)(go => true), null);

            KillBoss(0, false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 8f);
            Assert.AreEqual(0, (int)Get(controller, "EliteCount"), "첫 번째 보스 웨이브에는 엘리트가 없다");

            KillBoss(1, false);
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"));
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 8f);
            Assert.AreEqual(10, (int)Get(controller, "EliteCount"), "확률 1이면 상한 10마리까지만");

            KillBoss(2, true);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "최종 보스 처치에는 웨이브도 엘리트도 없다");
            Assert.AreEqual(10, (int)Get(controller, "EliteCount"), "최종 보스로 엘리트가 늘지 않는다");
        }

        [UnityTest]
        public IEnumerator EliteUnlock_AfterSecondBoss_LaterPeriodicWavesHaveElites_NewRunResets()
        {
            Build(1f);
            Set(waveSettings, "durationSeconds", 0.5f);
            SetPeriodic(30f, 1f);
            Play();
            Call(controller, "SetEliteHooks", (Func<GameObject, bool>)(go => true), null);

            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"), "두 번째 보스 전에는 주기 웨이브에 엘리트가 없다");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            KillBoss(1, false); // 두 번째 보스 처치: 처치 웨이브 + 엘리트 해금
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"), "처치 웨이브가 끝난 뒤의 주기 웨이브");
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "두 번째 보스 이후에는 주기 웨이브에서도 엘리트가 켜진다");
            yield return WaitUntil(() => (int)Get(controller, "EliteCount") > 0, 3f);
            Assert.Greater((int)Get(controller, "EliteCount"), 0, "주기 웨이브에서도 엘리트가 실제로 생성된다(확률 1)");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"), "새 런에서는 엘리트 해금이 풀린다");
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator PeriodicPreempt_NewRun_ClearsState_FinalBossNoWave()
        {
            Build();
            SetPeriodic(30f, 3f);
            Play();
            Call(controller, "StartPeriodicWave");
            KillBoss(2, true); // 최종 보스: 웨이브 없음 → 주기 웨이브는 그대로
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));

            KillBoss(0, false);
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsActive"), "새 런에서 같은 번호의 보스가 다시 발동한다");
            DisablePeriodic();
        }

        // ---- 웨이브 주기(2026-12-05): 중간 보스 처치 웨이브 뒤에만, 시작 시점부터 매 주기, 다음 보스 30초 전·보스 전투 중에는 쉼 ----

        private void SetCycle(float interval, float killWaveSeconds)
        {
            Set(waveSettings, "durationSeconds", killWaveSeconds);
            Set(waveSettings, "periodicEnabled", true);
            Set(waveSettings, "periodicInterval", interval);
            Set(waveSettings, "periodicDuration", 0.2f);
        }

        [UnityTest]
        public IEnumerator Cycle_NoPeriodicWave_BeforeFirstMidBossKill()
        {
            Build();
            SetCycle(0.3f, 0.2f);
            Play();
            var started = CountWaveStarted();

            yield return new WaitForSecondsRealtime(1.2f); // 주기(0.3초)를 몇 번 넘겨도
            Assert.AreEqual(0, started.Value, "첫 중간 보스를 처치하기 전에는 주기 웨이브가 없다");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicArmed"));
        }

        [UnityTest]
        public IEnumerator Cycle_FirstWaveAtKillWave_ThenPeriodicFromThatStart()
        {
            Build(0f, 0f, 0f); // 텀 0: 처치 웨이브가 바로 시작(30초 텀은 시계 시험이 따로 확인)
            SetCycle(0.6f, 0.3f);
            Play();
            var started = CountWaveStarted();

            KillBoss(0, false);
            Assert.AreEqual(1, started.Value, "중간 보스 처치 웨이브가 시작");
            Assert.IsTrue((bool)Get(controller, "IsPeriodicArmed"), "처치 웨이브가 시작되면 주기 타이머가 켜진다");

            yield return WaitUntil(() => started.Value == 2, 3f);
            Assert.AreEqual(2, started.Value, "그 시작 시점부터 한 주기 뒤 주기 웨이브");
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator Cycle_InsideBlackoutBeforeNextBoss_NoPeriodicWave_ThenResumesWhenOutside()
        {
            Build();
            SetCycle(0.4f, 0.2f);
            Play();
            var started = CountWaveStarted();
            KillBoss(0, false);
            Assert.AreEqual(1, started.Value);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 3f);

            SetNextBossRemaining(10f); // 다음 보스까지 10초 → 30초 이내
            var before = started.Value;
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreEqual(before, started.Value, "다음 보스 등장 30초 전부터는 주기 웨이브가 시작되지 않는다");

            SetNextBossRemaining(100f);
            yield return WaitUntil(() => started.Value == before + 1, 3f);
            Assert.AreEqual(before + 1, started.Value, "블랙아웃 밖으로 나오면 다음 회차부터 다시 나온다");
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator Cycle_KillWaveInsideBlackout_IsSkipped()
        {
            Build();
            SetCycle(0.4f, 0.2f);
            Play();
            var started = CountWaveStarted();

            SetNextBossRemaining(5f);
            KillBoss(0, false);
            Assert.AreEqual(0, started.Value, "다음 보스가 30초 안에 오면 처치 웨이브도 시작하지 않는다");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicArmed"));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(0, started.Value);
        }

        [UnityTest]
        public IEnumerator Cycle_BossSpawn_EndsActivePeriodicWave_BlocksFight_KillRestartsCycle()
        {
            Build();
            SetCycle(0.4f, 0.2f);
            Play();
            var started = CountWaveStarted();
            KillBoss(0, false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 3f);
            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"), "주기 웨이브 진행 중");
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));

            var boss = SpawnBoss(1, false); // 두 번째 중간 보스 등장(실제 BossDirector)
            Assert.IsFalse((bool)Get(controller, "IsActive"), "보스가 나오면 진행 중이던 주기 웨이브도 끝낸다");
            Assert.IsTrue(BossAlive);
            Assert.IsFalse((bool)Call(controller, "StartPeriodicWave"), "전투 중에는 직접 호출해도 시작하지 않는다");

            var before = started.Value;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.AreEqual(before, started.Value, "보스 전투 중에는 웨이브가 나오지 않는다");

            boss.ApplyDamage(10000f); // 두 번째 중간 보스 처치(텀 0 → 바로 시작)
            Assert.IsFalse(BossAlive);
            Assert.AreEqual(before + 1, started.Value, "처치하면 웨이브가 시작되고");
            Assert.IsTrue((bool)Get(controller, "IsPeriodicArmed"), "주기가 다시 켜진다");
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator Cycle_FinalBossFight_NoWave_AndNewRunResets()
        {
            Build();
            SetCycle(0.3f, 0.2f);
            Play();
            var started = CountWaveStarted();
            KillBoss(0, false);
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 3f);

            SpawnBoss(2, true); // 최종 보스 등장(실제 BossDirector)
            Assert.IsTrue(BossAlive);
            var before = started.Value;
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.AreEqual(before, started.Value, "최종 보스 전투 중에는 웨이브가 없다");

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsFalse((bool)Get(controller, "IsPeriodicArmed"), "새 런에서는 다시 첫 중간 보스 처치 전까지 주기가 없다");
        }

        // ---- #738 예약 경로 × #719 주기 웨이브 정합: 신호로 풀린 처치 웨이브가 StartWave를 거쳐 같은 우선 규칙을 따른다 ----

        // 주기 웨이브가 이미 진행 중일 때 보스를 처치하면 그 시점(대사 전)에 주기 웨이브를 끝낸다(#738 리뷰 반영, #719 정책을 예약 시점으로 앞당김).
        // 예전에는 예약 중에도 주기 웨이브를 시작할 수 있었지만(단언 "예약 중이어도 시작은 막지 않는다"), 경고가 대사 위에 남아 막도록 바뀌어 그 단언을 새 동작으로 바꿨다.
        [UnityTest]
        public IEnumerator ScheduledKillWave_PeriodicActiveAtKill_EndsAtKill_ThenKillWaveOnceAfterSignal_EliteKept()
        {
            Build(1f, 60f); // 안전 상한을 길게 둬 신호만으로 시작함을 확인한다
            Set(waveSettings, "durationSeconds", 0.5f);
            SetPeriodic(30f, 3f);
            Play();
            var ended = 0;
            CountStarted(() => ended++);

            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(1, startedBox[0], "주기 웨이브 WaveStarted 1회");

            KillBoss(1, false); // 두 번째 보스 처치 → 대사 도중이라 예약만, 진행 중인 주기 웨이브는 이 시점에 끝난다
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Assert.AreEqual(1, ended, "주기 웨이브가 처치 시점에 끝난다(WaveEnded 1회)");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(1, startedBox[0], "처치 웨이브는 아직 시작하지 않는다");
            Assert.IsFalse((bool)Call(controller, "StartPeriodicWave"), "예약 중에는 주기 웨이브를 직접 호출해도 시작하지 않는다");
            Assert.AreEqual(1, startedBox[0]);

            RaiseKillDialogueFinished(1);
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"));
            Assert.AreEqual(2, startedBox[0], "처치 웨이브 WaveStarted가 정확히 1회(주기 1 + 처치 1)");
            Assert.AreEqual(1, ended, "주기 웨이브는 한 번만 끝났다");
            Assert.IsTrue((bool)Get(controller, "IsActive"), "처치 웨이브가 진행 중(동시에 최대 1개)");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "엘리트 규칙 보존");

            RaiseKillDialogueFinished(1); // 같은 신호 중복
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(2, startedBox[0], "중복 신호·종료 뒤에도 WaveStarted는 2회 그대로");
            Assert.Greater((int)Get(controller, "EliteCount"), 0, "엘리트가 실제로 생성된다(확률 1)");
            DisablePeriodic();
        }

        [UnityTest]
        public IEnumerator ScheduledKillWave_StartedBeforePeriodicTime_PeriodicSkipped()
        {
            Build(0f, 60f);
            Set(waveSettings, "durationSeconds", 1f);
            SetPeriodic(0.4f, 0.2f);
            Play();
            var ended = 0;
            CountStarted(() => { ended++; DisablePeriodic(); });

            KillBoss(0, false);
            RaiseKillDialogueFinished(0); // 신호로 처치 웨이브(1초) 시작 → 0.4초 시각에 주기 회차가 겹침
            Assert.AreEqual(1, startedBox[0]);
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            yield return WaitUntil(() => ended == 1, 5f);

            Assert.AreEqual(1, startedBox[0], "겹친 주기 회차는 건너뛰어 WaveStarted가 한 번뿐");
            Assert.AreEqual(10, Count(), "처치 웨이브 수량 그대로");
        }

        [UnityTest]
        public IEnumerator ScheduledKillWave_NewRun_ClearsReservationRememberedSignalAndPeriodic()
        {
            Build(0f, 60f);
            SetPeriodic(30f, 3f);
            Play();
            CountStarted();

            Call(controller, "StartPeriodicWave");
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            var before = startedBox[0];

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "새 런에서 예약이 지워진다");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.Less((float)Get(controller, "PeriodicElapsed"), 0.1f, "주기 타이머도 처음부터");
            RaiseKillDialogueFinished(0);
            Assert.AreEqual(before, startedBox[0], "지워진 예약은 이전 런의 신호로 되살아나지 않는다");
            Assert.IsFalse((bool)Get(controller, "IsActive"));

            // 처치 전에 기억해 둔 신호도 새 런에서 지워져 다음 런의 처치가 즉시 시작되지 않는다.
            RaiseKillDialogueFinished(1);
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            KillBoss(1, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"), "기억한 신호가 지워져 예약만 된다");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
            DisablePeriodic();
        }

        // ---- #738 예약 중 주기 웨이브 차단(리뷰): 슬로우·대사·텀 동안 주기 시각이 와도 그 회차는 건너뛴다 ----

        // 주기 시각(1초)이 예약 중에 지나가도 WaveStarted 0회, 타이머는 쌓이지 않고, 텀 뒤 처치 웨이브 1회.
        [UnityTest]
        public IEnumerator ReservedKill_PeriodicTimeReachedDuringReservationAndGap_Skipped_KillWaveOnceAfterGap()
        {
            Build(0f, 60f, 1.2f);
            SetPeriodic(1f, 0.3f);
            Play();
            CountStarted();
            var interval = 1f;

            yield return new WaitForSecondsRealtime(0.8f); // 주기 시각 직전(0.8/1.0초)에 보스 처치
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));

            var maxElapsed = 0f;
            var until = Time.realtimeSinceStartup + 0.6f; // 주기 시각(1.0초)을 넘기는 슬로우·대사 구간
            while (Time.realtimeSinceStartup < until) { maxElapsed = Mathf.Max(maxElapsed, (float)Get(controller, "PeriodicElapsed")); yield return null; }
            Assert.AreEqual(0, startedBox[0], "예약 중 주기 시각에 도달해도 WaveStarted 0회");
            Assert.IsFalse((bool)Get(controller, "IsActive"));

            RaiseKillDialogueFinished(0); // 대사 종료 → 1.2초 텀 시작, 텀 안에 다음 주기 시각(2.0초)이 지나간다
            Assert.AreEqual(0, startedBox[0]);
            until = Time.realtimeSinceStartup + 0.9f;
            while (Time.realtimeSinceStartup < until && startedBox[0] == 0) { maxElapsed = Mathf.Max(maxElapsed, (float)Get(controller, "PeriodicElapsed")); yield return null; }
            Assert.AreEqual(0, startedBox[0], "텀 동안에도 주기 웨이브 0회");
            Assert.Less(maxElapsed, interval, "건너뛴 회차는 타이머에 쌓이지 않고 다음 회차를 정상 간격으로 센다");

            yield return WaitUntil(() => startedBox[0] > 0, 3f);
            Assert.AreEqual(1, startedBox[0], "텀 종료 뒤 처치 웨이브 정확히 1회");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"), "처치 웨이브이지 주기 웨이브가 아니다");
            yield return Frames(3);
            Assert.AreEqual(1, startedBox[0], "예약이 풀린 직후 쌓인 주기 웨이브가 곧바로 터지지 않는다");
            DisablePeriodic();
        }

        // 예약이 풀린 뒤에는 주기 웨이브가 정상 재개된다.
        [UnityTest]
        public IEnumerator ReservedKill_AfterKillWaveEnds_PeriodicResumesNormally()
        {
            Build(0f, 60f);
            Set(waveSettings, "durationSeconds", 0.2f);
            SetPeriodic(0.7f, 0.2f);
            Play();
            CountStarted();

            KillBoss(0, false);
            RaiseKillDialogueFinished(0); // 텀 0: 신호 직후 처치 웨이브 시작
            Assert.AreEqual(1, startedBox[0]);
            yield return WaitUntil(() => startedBox[0] == 2, 3f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"), "예약·처치 웨이브가 끝난 뒤 두 번째 WaveStarted는 주기 웨이브");
            DisablePeriodic();
        }

        // 스토리 OFF: 대사 종료 신호가 처치보다 먼저 온다. 텀 동안 주기 회차는 막히고 텀 뒤 1회.
        [UnityTest]
        public IEnumerator ReservedKill_StoryOff_SignalBeforeKill_PeriodicBlockedDuringGap_WaveOnceAfterGap()
        {
            Build(0f, 60f, 1.2f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            CountStarted();

            RaiseKillDialogueFinished(0);
            KillBoss(0, false);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Assert.IsFalse((bool)Call(controller, "StartPeriodicWave"), "텀 동안 직접 호출도 막힌다");
            var until = Time.realtimeSinceStartup + 0.9f; // 주기 시각(0.5초)이 한 번 지나간다
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(0, startedBox[0], "스토리 OFF 처치의 텀 동안도 주기 웨이브 0회");

            yield return WaitUntil(() => startedBox[0] > 0, 3f);
            Assert.AreEqual(1, startedBox[0], "텀 뒤 처치 웨이브 1회");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            DisablePeriodic();
        }

        // 텀 중 일시정지: 시간이 멈추고 재개하면 남은 시간으로 이어 간다.
        [UnityTest]
        public IEnumerator Gap_UserPause_FreezesGap_ResumeContinues_WaveOnce()
        {
            Build(0f, 60f, 1f);
            Play();
            CountStarted();

            KillBoss(0, false);
            RaiseKillDialogueFinished(0);
            Call(gameFlow, "Pause");
            var frozen = (float)Get(controller, "ScheduledWaveRemaining");
            yield return new WaitForSecondsRealtime(1.3f); // 텀(1초)보다 길게 멈춘다
            Assert.AreEqual(0, startedBox[0], "정지 중에는 텀이 끝나지 않는다");
            Assert.AreEqual(frozen, (float)Get(controller, "ScheduledWaveRemaining"), 1e-6f, "남은 시간이 멈춘다");
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => startedBox[0] > 0, 3f);
            Assert.AreEqual(1, startedBox[0]);
            yield return Frames(3);
            Assert.AreEqual(1, startedBox[0], "재개 뒤에도 웨이브는 한 번");
        }

        // 텀 중 타이틀 복귀: 취소되어 새 런에서도 웨이브 0회.
        [UnityTest]
        public IEnumerator Gap_BackToTitle_CancelsGap_NoWaveInNewRun()
        {
            Build(0f, 60f, 0.8f);
            Play();
            CountStarted();

            KillBoss(0, false);
            RaiseKillDialogueFinished(0);
            Assert.IsTrue((bool)Get(controller, "IsWaveScheduled"));
            Call(gameFlow, "Pause");
            Call(gameFlow, "BackToStart");
            Assert.IsFalse((bool)Get(controller, "IsWaveScheduled"), "타이틀 복귀에서 텀이 취소된다");
            Play();
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.AreEqual(0, startedBox[0], "텀이 지난 뒤에도 웨이브 0회");
            Assert.IsFalse((bool)Get(controller, "IsActive"));
        }

        // 두 번째 보스: 웨이브 + 엘리트가 텀 뒤 1회.
        [UnityTest]
        public IEnumerator Gap_SecondBoss_WaveWithEliteOnceAfterGap()
        {
            Build(1f, 60f, 1f);
            Play();
            CountStarted();

            KillBoss(1, false);
            RaiseKillDialogueFinished(1);
            Assert.AreEqual(0, startedBox[0], "텀 동안은 웨이브·엘리트 없음");
            Assert.IsFalse((bool)Get(controller, "IsEliteActive"));
            yield return WaitUntil(() => startedBox[0] > 0, 3f);
            Assert.AreEqual(1, startedBox[0]);
            Assert.IsTrue((bool)Get(controller, "IsEliteActive"), "두 번째 보스는 엘리트 웨이브");
            yield return WaitUntil(() => !(bool)Get(controller, "IsActive"), 5f);
            Assert.AreEqual(1, startedBox[0]);
            Assert.Greater((int)Get(controller, "EliteCount"), 0);
        }

        // ---- #756 보스가 살아 있는 동안(등장 연출~전투~사망 연출) 주기 웨이브를 시작하지 않는다: 실제 BossDirector의 보스로 확인한다 ----

        private SoulShift.Bosses.BossDefinition RegisterBoss(int index, bool isFinal)
        {
            var enemy = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(enemy);
            Set(enemy, "id", "test.boss." + index);
            Set(enemy, "maxHealth", 100f);
            Set(enemy, "moveSpeed", 0f);
            Set(enemy, "alwaysChase", true);
            Set(enemy, "leavesPossessableCorpse", false);
            var def = ScriptableObject.CreateInstance<SoulShift.Bosses.BossDefinition>();
            created.Add(def);
            Set(def, "enemy", enemy);
            Set(def, "spawnIndex", index);
            Set(def, "isFinal", isFinal);
            Set(def, "prefab", prefabA);
            var existing = (SoulShift.Bosses.BossDefinition[])bossDirector.GetType().GetField("bosses", Any).GetValue(bossDirector);
            Set(bossDirector, "bosses", existing.Concat(new[] { def }).ToArray());
            return def;
        }

        private EnemyLifecycle2D SpawnBoss(int index, bool isFinal)
        {
            var def = RegisterBoss(index, isFinal);
            Call(bossDirector, "Spawn", def);
            return FindBoss(def);
        }

        private static EnemyLifecycle2D FindBoss(SoulShift.Bosses.BossDefinition def) =>
            Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).First(e => e.Definition == def.Enemy);

        private bool BossAlive => (bool)Get(controller, "IsBossAlive");

        private int SkippedPeriodic()
        {
            var timer = controller.GetType().GetField("periodicTimer", Any).GetValue(controller);
            return (int)timer.GetType().GetProperty("SkippedCount").GetValue(timer);
        }

        private static IEnumerator Realtime(float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        // 전투 중 주기 시각이 여러 번 지나가도 WaveStarted 0회(건너뛴 회차로 세어짐). 처치하면 처치 웨이브 1회, 그 뒤 주기 웨이브는 정상 간격으로 재개되고 몰려 나오지 않는다.
        [UnityTest]
        public IEnumerator BossAlive_PeriodicDueTimesSkipped_KillWaveOnce_ThenPeriodicResumesWithoutBurst()
        {
            Build(0f, 0f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            CountStarted();
            var starts = new List<float>();
            controller.GetType().GetEvent("WaveStarted").AddEventHandler(controller, (Action)(() => starts.Add(Time.realtimeSinceStartup)));

            var boss = SpawnBoss(0, false);
            Assert.IsTrue(BossAlive, "보스가 생성되면 살아 있음");
            var until = Time.realtimeSinceStartup + 1.7f; // 주기(0.5초) 시각이 세 번 지나간다
            while (Time.realtimeSinceStartup < until)
            {
                Assert.AreEqual(0, startedBox[0], "보스 전투 중에는 주기 웨이브가 시작되지 않는다");
                yield return null;
            }

            Assert.GreaterOrEqual(SkippedPeriodic(), 1, "주기 시각은 실제로 도달했고 회차가 건너뜀으로 소모됐다");
            Assert.Less((float)Get(controller, "PeriodicElapsed"), 1f, "건너뛴 회차는 쌓이지 않는다(주기 설정 최소값 1초)");
            Assert.IsFalse((bool)Call(controller, "StartPeriodicWave"), "직접 호출도 막힌다");

            boss.ApplyDamage(10000f); // 처치 → BossKilled → 처치 웨이브(지연 0이라 즉시)
            Assert.IsFalse(BossAlive, "처치하면 살아 있음이 풀린다");
            Assert.AreEqual(1, startedBox[0], "처치 웨이브 1회");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            starts.Clear();

            yield return WaitUntil(() => starts.Count >= 1 && (bool)Get(controller, "IsPeriodicWave"), 4f);
            yield return Realtime(1.2f);
            DisablePeriodic();
            Assert.GreaterOrEqual(starts.Count, 1);
            Assert.LessOrEqual(starts.Count, 4, "건너뛴 회차가 한꺼번에 몰려 나오지 않는다");
            for (var i = 1; i < starts.Count; i++) Assert.GreaterOrEqual(starts[i] - starts[i - 1], 0.9f, "주기 간격(최소 1초)을 지킨다");
        }

        // 최종 보스 전투 중에도 주기 웨이브 0회(최종 보스는 처치 웨이브가 없다).
        [UnityTest]
        public IEnumerator FinalBossAlive_NoPeriodicWave()
        {
            Build(0f, 0f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            CountStarted();

            SpawnBoss(2, true);
            Assert.IsTrue(BossAlive);
            yield return Realtime(1.7f);
            Assert.AreEqual(0, startedBox[0], "최종 보스 전투 중 주기 웨이브 0회");
            Assert.GreaterOrEqual(SkippedPeriodic(), 1);
            DisablePeriodic();
        }

        // 개발자 창 보스 이동(RunClock.JumpTo): 주기 타이머가 거의 찬 상태에서 이동해도 전투 중 0회, 처치 뒤 곧바로 터지지 않는다. 이동 때 타이머는 초기화하지 않는다.
        [UnityTest]
        public IEnumerator DevWindowJumpToBoss_NoPeriodicWaveDuringFight_NoBurstAfterKill()
        {
            Build(0f, 0f);
            var def = RegisterBoss(0, false);
            SetPeriodic(1f, 0.2f);
            Play();
            CountStarted();

            yield return Realtime(0.9f); // 주기 시각(1.0초) 직전까지 누적
            Assert.AreEqual(0, startedBox[0]);
            var elapsedBefore = (float)Get(controller, "PeriodicElapsed");
            Assert.Greater(elapsedBefore, 0.6f, "이동 전 타이머가 많이 쌓여 있다");

            Call(runClock, "JumpTo", (float)Call(runClock, "GetBossTime", 0));
            yield return WaitUntil(() => (bool)Call(bossDirector, "HasSpawned", 0), 3f); // 다음 PLAY 프레임에 기존 BossTimeReached 경로로 생성
            Assert.IsTrue(BossAlive);
            yield return Realtime(2.3f); // 주기 시각 두 번 이상
            Assert.AreEqual(0, startedBox[0], "이동한 보스 전투 중 WaveStarted 0회");
            Assert.GreaterOrEqual(SkippedPeriodic(), 1);

            FindBoss(def).ApplyDamage(10000f);
            Assert.AreEqual(1, startedBox[0], "처치 웨이브만 1회");
            var killedAt = Time.realtimeSinceStartup;
            yield return WaitUntil(() => startedBox[0] >= 2, 4f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(2, startedBox[0], "그 뒤 주기 웨이브는 1회씩 정상 회차로");
            DisablePeriodic();
        }

        // 처치 없이 보스가 사라지는 경로: 살아 있음이 남지 않고 주기 웨이브가 재개된다.
        [UnityTest]
        public IEnumerator BossGoneWithoutKill_Destroyed_PeriodicResumes()
        {
            Build(0f, 0f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            CountStarted();

            var boss = SpawnBoss(0, false);
            yield return Realtime(0.8f);
            Assert.AreEqual(0, startedBox[0]);
            Object.DestroyImmediate(boss.gameObject); // 개발자 창 등에서 본체 제거
            Assert.IsFalse(BossAlive, "본체가 사라지면 살아 있음이 풀린다");
            yield return WaitUntil(() => startedBox[0] >= 1, 3f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            DisablePeriodic();
        }

        // 게임 오버(시간 종료 일격도 플레이어 사망→게임 오버)·타이틀 복귀 뒤 새 런에서는 이전 보스가 지워지고 주기 웨이브가 재개된다.
        [UnityTest]
        public IEnumerator BossGoneByRunEnd_GameOverOrTitle_NewRunPeriodicResumes([Values("GameOver", "BackToStart")] string exit)
        {
            Build(0f, 0f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            SpawnBoss(0, false);
            Assert.IsTrue(BossAlive);

            if (exit == "BackToStart") Assert.IsTrue((bool)Call(gameFlow, "Pause")); // 타이틀 복귀는 정지 메뉴에서만 가능
            Assert.IsTrue((bool)Call(gameFlow, exit));
            Play(); // 새 런: RunResetRequested가 보스 목록을 비운다
            Assert.IsFalse(BossAlive, "새 런에는 이전 보스의 살아 있음이 남지 않는다");
            CountStarted();
            yield return WaitUntil(() => startedBox[0] >= 1, 3f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"), "새 런에서 주기 웨이브가 정상 재개된다");
            DisablePeriodic();
        }

        // 보스가 나타나면 진행 중인 주기 웨이브를 즉시 끝낸다(2026-12-05 정책: 보스와 웨이브가 겹치지 않게). #772는 "끝까지 간다"였으나 새 정책으로 바뀌었다.
        [UnityTest]
        public IEnumerator PeriodicWaveInProgress_BossAppears_WaveEndsAtOnce_NoNewStartDuringFight()
        {
            Build(0f, 0f);
            SetPeriodic(100f, 5f); // 타이머로는 시작하지 않고 직접 시작한 긴 주기 웨이브만 쓴다(끝까지 가면 5초)
            Play();
            var ended = 0;
            CountStarted(() => ended++);
            Assert.IsTrue((bool)Call(controller, "StartPeriodicWave"));
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            SpawnBoss(0, false);
            Assert.IsFalse((bool)Get(controller, "IsActive"), "보스가 나타나면 진행 중인 주기 웨이브가 바로 끝난다");
            Assert.IsFalse((bool)Get(controller, "IsPeriodicWave"));
            Assert.AreEqual(1, ended, "끝남 알림은 한 번(경고 화면이 숨겨진다)");
            yield return Realtime(0.5f);
            Assert.AreEqual(1, startedBox[0], "보스전 중에는 새 웨이브가 시작되지 않는다");
            Assert.AreEqual(1, ended);
            DisablePeriodic();
        }

        // 보스가 없으면 기존대로 주기 웨이브가 시작한다(회귀).
        [UnityTest]
        public IEnumerator NoBoss_PeriodicStartsAsBefore()
        {
            Build(0f, 0f);
            SetPeriodic(0.5f, 0.2f);
            Play();
            CountStarted();
            Assert.IsFalse(BossAlive);
            yield return WaitUntil(() => startedBox[0] >= 1, 3f);
            Assert.IsTrue((bool)Get(controller, "IsPeriodicWave"));
            DisablePeriodic();
        }

        // ---- 구성 ----

        // killDelay: 보스 처치 뒤 웨이브 시작 지연(#738). 기존 시험은 웨이브 자체를 보므로 0(즉시)으로 두고, 지연 시험만 값을 준다.
        // dialogueGap: 처치 대사가 끝난 뒤 웨이브까지의 텀(#738). 기존 시험은 신호 직후 시작을 보므로 0, 텀 시험만 값을 준다.
        private void Build(float eliteChance = 0f, float killDelay = 0f, float dialogueGap = 0f, int maxElites = 6)
        {
            prefabA = Template("WaveA");
            prefabB = Template("WaveB");

            var flowObj = Inactive("GameFlow");
            gameFlow = flowObj.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Set(gameFlow, "logTransitions", false);
            flowObj.SetActive(true);

            var clockObj = Inactive("RunClock");
            runClock = clockObj.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Set(runClock, "gameFlow", gameFlow);
            clockObj.SetActive(true);

            var camObj = new GameObject("Main Camera (test)") { tag = "MainCamera" };
            created.Add(camObj);
            var camera = camObj.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            viewCamera = camera;

            var boundsObj = new GameObject("MapBounds (test)");
            created.Add(boundsObj);
            var bounds = boundsObj.AddComponent(CoreType("SoulShift.Core.MapBounds"));
            Call(bounds, "Configure", new Rect(-60f, -60f, 120f, 120f), new Rect(-50f, -50f, 100f, 100f));
            mapBounds = bounds;

            // 구간 0(0초~): A만. 구간 1(100만 초~): B만. 일반 생성 간격은 아주 길다.
            var settings = ScriptableObject.CreateInstance(CoreType("SoulShift.Core.SpawnSettings"));
            created.Add(settings);
            var weightType = CoreType("SoulShift.Core.SpawnSettings+EnemyWeight");
            var phaseType = CoreType("SoulShift.Core.SpawnSettings+Phase");
            var phases = Array.CreateInstance(phaseType, 2);
            phases.SetValue(MakePhase(phaseType, weightType, 0f, prefabA), 0);
            phases.SetValue(MakePhase(phaseType, weightType, 1000000f, prefabB), 1);
            Set(settings, "phases", phases);

            var dirObj = Inactive("SpawnDirector");
            spawnDirector = dirObj.AddComponent(CoreType("SoulShift.Core.SpawnDirector"));
            Set(spawnDirector, "gameFlow", gameFlow);
            Set(spawnDirector, "runClock", runClock);
            Set(spawnDirector, "mapBounds", bounds);
            Set(spawnDirector, "settings", settings);
            Set(spawnDirector, "viewCamera", camera);
            dirObj.SetActive(true);

            var bossObj = Inactive("BossDirector");
            bossDirector = bossObj.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            Set(bossDirector, "gameFlow", gameFlow);
            Set(bossDirector, "runClock", runClock);
            Set(bossDirector, "bosses", new SoulShift.Bosses.BossDefinition[0]);
            bossObj.SetActive(true);

            waveSettings = WaveEventSettings.Create(Rate, Duration, 12f, 14f, 8, 22.5f);
            created.Add(waveSettings);
            Set(waveSettings, "eliteChance", eliteChance);
            Set(waveSettings, "maxElites", maxElites);

            var host = Inactive("WaveEvent");
            var adapter = host.AddComponent(CoreType("SoulShift.Core.SpawnDirectorWaveSpawner"));
            Set(adapter, "director", spawnDirector);
            Set(adapter, "mapBounds", bounds);
            Set(adapter, "settings", settings);
            controller = host.AddComponent(CoreType("SoulShift.Core.WaveEventController"));
            Set(controller, "gameFlow", gameFlow);
            Set(controller, "settings", waveSettings);
            Set(controller, "spawnerBehaviour", adapter);
            Set(controller, "bossDirector", bossDirector);
            Set(controller, "postBossKillWaveDelay", killDelay);
            Set(controller, "postDialogueWaveGap", dialogueGap);
            host.SetActive(true);
        }

        private object MakePhase(Type phaseType, Type weightType, float start, GameObject prefab)
        {
            var weight = Activator.CreateInstance(weightType);
            weightType.GetField("prefab").SetValue(weight, prefab);
            weightType.GetField("shuffleShare").SetValue(weight, true); // 시험 적은 몸 적 4종처럼 취급한다(잡몹은 엘리트가 되지 않음)
            var weights = Array.CreateInstance(weightType, 1);
            weights.SetValue(weight, 0);
            var phase = Activator.CreateInstance(phaseType);
            phaseType.GetField("startTime").SetValue(phase, start);
            phaseType.GetField("spawnInterval").SetValue(phase, 100000f);
            phaseType.GetField("maxAlive").SetValue(phase, 200);
            phaseType.GetField("enemies").SetValue(phase, weights);
            return phase;
        }

        private GameObject Template(string name)
        {
            var t = new GameObject(name);
            created.Add(t);
            t.transform.position = new Vector3(9000f, 9000f, 0f);
            t.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            t.AddComponent<CircleCollider2D>();
            t.AddComponent<EnemyHealth>();
            t.AddComponent<EnemyBrain2D>();
            t.AddComponent<EnemyCorpse>();
            var lifecycle = t.AddComponent<EnemyLifecycle2D>();
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(def);
            Set(def, "id", "test." + name);
            Set(def, "maxHealth", 10f);
            Set(def, "moveSpeed", 0f);
            Set(def, "alwaysChase", true);
            lifecycle.Configure(def);
            return t;
        }

        private GameObject Inactive(string name)
        {
            var go = new GameObject(name + " (test)");
            go.SetActive(false);
            created.Add(go);
            return go;
        }

        // ---- 도우미 ----

        private sealed class CueRecorder<T> : IDisposable
        {
            private readonly List<string> sink;
            private readonly System.Reflection.EventInfo evt;
            private readonly Delegate handler;
            public CueRecorder(List<string> sink, System.Reflection.EventInfo evt)
            {
                this.sink = sink;
                this.evt = evt;
                handler = Delegate.CreateDelegate(evt.EventHandlerType, this, GetType().GetMethod(nameof(On)));
                evt.AddEventHandler(null, handler);
            }
            public void On(T cue) => sink.Add(cue.ToString());
            public void Dispose() => evt.RemoveEventHandler(null, handler);
        }

        // SoulMonologueSignals.CueRaised(Action<SoulMonologueCue>)를 리플렉션으로 구독해 신호 이름을 모은다.
        private IDisposable SubscribeCues(List<string> sink)
        {
            var evt = CoreType("SoulShift.Player.SoulMonologueSignals").GetEvent("CueRaised");
            var cueType = evt.EventHandlerType.GetGenericArguments()[0];
            return (IDisposable)Activator.CreateInstance(typeof(CueRecorder<>).MakeGenericType(cueType), sink, evt);
        }

        private void Play()
        {
            Assert.IsTrue((bool)Call(gameFlow, "StartGame"));
            if (armPeriodicOnPlay) Call(controller, "ArmPeriodicWaves");
        }

        private void SetNextBossRemaining(float seconds) => Call(controller, "SetNextBossSource", (Func<float>)(() => seconds));

        private bool StartWave(bool elite) => (bool)controller.GetType().GetMethod("StartWave", new[] { typeof(bool) }).Invoke(controller, new object[] { elite });

        private Type MarkerType() => CoreType("SoulShift.Core.WaveSpawnedEnemy");

        private GameObject[] WaveEnemies() => EnemiesInScene().Where(g => g.GetComponent(MarkerType()) != null).ToArray();

        private GameObject[] RegularEnemies() => EnemiesInScene().Where(g => g.GetComponent(MarkerType()) == null).ToArray();

        // 일반 생성의 간격과 구간 최대를 바꾼다(Phase가 클래스든 구조체든 배열에 다시 넣어 반영).
        private void SetPhaseSpawn(float interval, int maxAlive)
        {
            var settings = spawnDirector.GetType().GetField("settings", Any).GetValue(spawnDirector);
            var phases = (Array)settings.GetType().GetField("phases", Any).GetValue(settings);
            for (var i = 0; i < phases.Length; i++)
            {
                var phase = phases.GetValue(i);
                phase.GetType().GetField("spawnInterval").SetValue(phase, interval);
                phase.GetType().GetField("maxAlive").SetValue(phase, maxAlive);
                phases.SetValue(phase, i);
            }
        }

        private int Count() => (int)Get(controller, "SpawnedCount");

        private static void RaiseKillDialogueFinished(int bossIndex)
        {
            var type = CoreType("SoulShift.Bosses.BossArrivalSequence");
            var field = type.GetField("KillDialogueFinished", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(field, "BossArrivalSequence.KillDialogueFinished");
            ((Delegate)field.GetValue(null))?.DynamicInvoke(bossIndex);
        }

        private void KillBoss(int index, bool isFinal)
        {
            var field = bossDirector.GetType().GetField("BossKilled", Any);
            var handler = (Delegate)field.GetValue(bossDirector);
            Assert.IsNotNull(handler, "컨트롤러가 BossKilled를 구독해야 한다");
            handler.DynamicInvoke(index, Vector2.zero, isFinal);
        }

        private GameObject[] EnemiesInScene() =>
            Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
                .Select(e => e.gameObject).Where(g => g != prefabA && g != prefabB).ToArray();

        private static bool IsOnScreen(Vector3 p)
        {
            var cam = Camera.main;
            var h = cam.orthographicSize;
            var w = h * cam.aspect;
            return Mathf.Abs(p.x - cam.transform.position.x) < w && Mathf.Abs(p.y - cam.transform.position.y) < h;
        }

        private static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            var start = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - start < timeout) yield return null;
            Assert.IsTrue(condition(), "시간 안에 조건이 충족되지 않았다.");
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType($"{name}, Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static void Set(object target, string field, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var info = type.GetField(field, Any | BindingFlags.DeclaredOnly);
                if (info != null) { info.SetValue(target, value); return; }
            }

            Assert.Fail($"{target.GetType().Name}.{field} 필드가 없다.");
        }

        private static object Get(object target, string member)
        {
            var p = target.GetType().GetProperty(member, Any);
            Assert.IsNotNull(p, member);
            return p.GetValue(target);
        }

        private static object Call(object target, string method, params object[] args)
        {
            var info = target.GetType().GetMethods(Any).FirstOrDefault(m => m.Name == method && m.GetParameters().Length == args.Length);
            Assert.IsNotNull(info, method);
            return info.Invoke(target, args);
        }
    }
}
