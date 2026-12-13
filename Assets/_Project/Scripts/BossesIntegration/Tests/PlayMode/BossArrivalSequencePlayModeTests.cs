#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using SoulShift.WaveEvent;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossArrivalSequencePlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Test/BossArrivalTest.unity";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private Scene scene;
        private Component arrival;
        private Component flow;
        private Behaviour clock;
        private Behaviour spawner;
        private Behaviour collapse;
        private Behaviour movement;
        private ScriptableObject forcedFinal;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (forcedFinal != null)
            {
                forcedFinal.GetType().GetField("isFinal", Fields).SetValue(forcedFinal, false);
                forcedFinal = null;
            }

            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            // 씬을 로드할 때마다 BossChestSpawner.Bootstrap(sceneLoaded)이 BossDirector용 Granter를 활성 씬에 하나 만든다.
            // 씬 언로드로는 지워지지 않아 뒤 테스트 클래스(BossPreview·BossReward)에 남으므로 여기서 직접 정리한다.
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour != null && behaviour.GetType().Name == "BossChestSpawner") Object.DestroyImmediate(behaviour.gameObject);
            }

            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator VisibleEnemyEscapesBeforeBossAndDefeatRestoresSuspendedSystems()
        {
            yield return Load(fightSeconds: 10f);
            var camera = Get<Camera>(arrival, "view");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var position = camera.ViewportToWorldPoint(new Vector3(.28f, .5f, -camera.transform.position.z));
            var enemy = Object.Instantiate(prefab, position, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(enemy, scene);
            var offscreenPosition = camera.ViewportToWorldPoint(new Vector3(1.3f, .5f, -camera.transform.position.z));
            var offscreen = Object.Instantiate(prefab, offscreenPosition, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(offscreen, scene);
            var spawnedDuringCinematic = 0;
            Action<GameObject> recordSpawn = _ => { if (Property<bool>(arrival, "IsCinematic")) spawnedDuringCinematic++; };
            var player = collapse.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "PlayerStateController");
            var skill = collapse.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "PlayerAutoSkillSource");
            var launcher = collapse.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "PlayerProjectileLauncher");
            // Launch에 사거리 인자를 받는 공개 오버로드가 있으므로 3인자 시그니처를 명시한다(AmbiguousMatchException 방지).
            var launch = launcher.GetType().GetMethod("Launch", new[] { typeof(Vector2), typeof(Vector2), typeof(DamageInfo) });
            var projectile = new object[] { (Vector2)collapse.transform.position, Vector2.up, new DamageInfo(1f) };
            Assert.That(launch.Invoke(launcher, projectile), Is.True);

            yield return WaitFor(() => Property<bool>(arrival, "IsCinematic"));
            spawner.GetType().GetEvent("EnemySpawned").AddEventHandler(spawner, recordSpawn);
            Assert.That(offscreen.activeSelf, Is.False);
            var elapsed = Property<float>(clock, "Elapsed");
            Assert.That(clock.enabled || spawner.enabled || collapse.enabled || movement.enabled, Is.False);
            Assert.That(Property<bool>(player, "IsAttackSuspended"), Is.True);
            var soulTime = Property<float>(player, "SoulTimeRemaining");
            Assert.That(Property<bool>(player, "IsSoulTimerSuspended"), Is.True);
            Assert.That(Property<bool>(skill, "CanSimulate"), Is.False);
            Assert.That(launch.Invoke(launcher, projectile), Is.False);
            // 표창은 선택 인자(maxDistance)가 있어 MethodInfo.Invoke에서 자동 보충되지 않으므로 거리 인자를 함께 넘긴다.
            var shurikenArgs = new object[] { projectile[0], projectile[1], projectile[2], 0f };
            Assert.That(launcher.GetType().GetMethod("LaunchShuriken", Fields).Invoke(launcher, shurikenArgs),
                Is.False, "The shared private launch guard must also suspend assassin shuriken.");
            var projectilePosition = launcher.GetType().GetMethod("GetActivePosition");
            var projectileIndex = new object[] { 0 };
            var frozenPosition = projectilePosition.Invoke(launcher, projectileIndex);
            Assert.That(scene.GetRootGameObjects().Any(root => root.GetComponent<EnemyLifecycle2D>() != null &&
                root.GetComponent<EnemyLifecycle2D>().Health.Definition.Id.StartsWith("boss.")), Is.False);

            yield return WaitFor(() => enemy == null || enemy.transform.Find("BossArrivalAlert") != null);
            Assert.That(enemy, Is.Not.Null);
            Assert.That(Property<float>(clock, "Elapsed"), Is.EqualTo(elapsed));
            Assert.That(projectilePosition.Invoke(launcher, projectileIndex), Is.EqualTo(frozenPosition));
            var director = arrival.GetComponent<IBossDirector>();
            yield return WaitFor(() => director.AliveCount == 1);
            var boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
                .First(actor => actor.gameObject.scene == scene &&
                    actor.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "BossEntrance"));
            var arrivalPosition = boss.transform.position;
            var mapTheme = scene.GetRootGameObjects().SelectMany(root => root.GetComponents<MonoBehaviour>())
                .FirstOrDefault(component => component != null && component.GetType().Name == "BossMapThemeController");
            Assert.That(mapTheme, Is.Not.Null, "BossArrivalTest must have the merged map prefab connected.");
            Assert.That(Property<int>(mapTheme, "ActiveThemeIndex"), Is.Zero);
            yield return WaitFor(() => Property<float>(mapTheme, "FrontRadius") > 4f);
            Assert.That(Property<float>(player, "SoulTimeRemaining"), Is.EqualTo(soulTime));
            Assert.That(Property<bool>(mapTheme, "IsTransitioning"), Is.True);
            var rim = mapTheme.transform.Find("BossFieldRim");
            Assert.That(rim, Is.Not.Null);
            Assert.That(rim.GetComponentsInChildren<LineRenderer>().Any(line => line.enabled), Is.True);
            Assert.That(boss.transform.position, Is.EqualTo(arrivalPosition));
            Assert.That(boss.Brain.enabled, Is.False);
            Assert.That(boss.Health.IsInvulnerable, Is.True);
            Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.Zero);
            Assert.That(Property<bool>(player, "IsAttackSuspended"), Is.True);

            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            Assert.That(Property<bool>(mapTheme, "IsTransitioning"), Is.False);
            Assert.That(boss.Brain.enabled, Is.True);
            Assert.That(enemy == null, Is.True);
            Assert.That(clock.enabled && movement.enabled, Is.True);
            Assert.That(Property<bool>(player, "IsAttackSuspended"), Is.False);
            Assert.That(Property<bool>(player, "IsSoulTimerSuspended"), Is.False);
            yield return null;
            Assert.That(Property<float>(player, "SoulTimeRemaining"), Is.LessThan(soulTime));
            Assert.That(Property<bool>(skill, "CanSimulate"), Is.True);
            // 2026-11-12 개정: 필드 확장이 끝나 전투가 시작되면 생성·붕괴가 재개되고 화면 밖 적이 돌아온다.
            Assert.That(spawnedDuringCinematic, Is.Zero, "등장 연출 동안에는 적이 생성되지 않는다.");
            Assert.That(spawner.enabled && collapse.enabled, Is.True, "전투 시작과 함께 생성·붕괴가 재개된다.");
            Assert.That(offscreen.activeSelf, Is.True, "화면 밖에서 대기하던 적이 전투 시작과 함께 돌아온다.");

            Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);
            Assert.That(offscreen.activeSelf, Is.True);
            Assert.That(spawner.enabled && collapse.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator InterruptedCinematicRestoresPreviousSoulTimerHold()
        {
            yield return Load(fightSeconds: 10f);
            var player = collapse.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "PlayerStateController");
            var hold = player.GetType().GetProperty("IsSoulTimerSuspended");
            hold.SetValue(player, true);
            yield return WaitFor(() => Property<bool>(arrival, "IsCinematic"));
            ((Behaviour)arrival).enabled = false;
            Assert.That(Property<bool>(player, "IsSoulTimerSuspended"), Is.True);
            hold.SetValue(player, false);
            var before = Property<float>(player, "SoulTimeRemaining");
            yield return null;
            Assert.That(Property<float>(player, "SoulTimeRemaining"), Is.LessThan(before));
            Assert.That(clock.enabled && spawner.enabled && collapse.enabled && movement.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator TimeoutForcesGameOverAndReleasesEncounterHolds()
        {
            yield return Load(fightSeconds: .4f);
            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            Assert.That(spawner.enabled && collapse.enabled, Is.True, "전투 중에는 생성·붕괴가 돌아간다(2026-11-12 개정).");
            yield return WaitFor(() => flow.GetType().GetProperty("State").GetValue(flow).ToString() == "GameOver");
            Assert.That(clock.enabled && spawner.enabled && collapse.enabled && movement.enabled, Is.True);
            Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator MidBossShowsLimitCountdownInsteadOfNextBossAndNextBossReturnsAfterDefeat()
        {
            yield return Load(fightSeconds: 30f);
            var hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "HUDController");
            // HUD v2(#368): 제한 시간은 보스 체력판 위 카운트다운 판에만 보인다(프로필에는 보스 시간 없음).
            var bossHud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "BossHealthHUD");
            var timerText = Get<UnityEngine.UI.Text>(bossHud, "countdownText");
            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            yield return null;
            Assert.That(Property<bool>(arrival, "HasTimeLimit"), Is.True);
            Assert.That(timerText.text, Is.Not.Empty, "중간 보스전에는 카운트다운이 보인다.");
            Assert.That(timerText.text, Does.Match(@"^남은 시간 \d+:\d\d$"));
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var camera = Camera.main;
                var canvas = timerText.GetComponentInParent<Canvas>();
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
                var oldScaleMode = scaler.uiScaleMode; var oldScale = scaler.scaleFactor;
                var oldTarget = camera.targetTexture; var previous = RenderTexture.active;
                var rt = RenderTexture.GetTemporary(640,360,24);
                try
                {
                    camera.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera; canvas.planeDistance = 1;
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1;
                    Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = rt;
                    var image = new Texture2D(640,360,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,640,360),0,0); image.Apply();
                    System.IO.File.WriteAllBytes("reports/HUD_InGame_Implementation/boss_countdown.png",image.EncodeToPNG());
                    Object.DestroyImmediate(image);
                }
                finally
                {
                    RenderTexture.active = previous; camera.targetTexture = oldTarget;
                    canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
                    scaler.uiScaleMode = oldScaleMode; scaler.scaleFactor = oldScale;
                    RenderTexture.ReleaseTemporary(rt); Canvas.ForceUpdateCanvases();
                }
            }

            var boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
                .First(actor => actor.gameObject.scene == scene &&
                    actor.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "BossEntrance"));
            Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);
            yield return null;
            yield return null;
            Assert.That(Property<bool>(arrival, "IsEncounterActive"), Is.False);
            Assert.That(timerText.text, Is.Empty, "처치하면 카운트다운이 사라진다.");
        }

        [UnityTest]
        public IEnumerator FinalBossHasFiveMinuteLimitWithCountdown()
        {
            // #684(AD4-07): 영혼 사냥꾼도 필드 확장 뒤 5분 제한이 흐르고 HUD에 카운트다운이 보인다(#315의 '무제한'을 대체).
            yield return Load(fightSeconds: .4f, firstBossIsFinal: true, finalFightSeconds: null);
            var bossHud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "BossHealthHUD");
            var timerText = Get<UnityEngine.UI.Text>(bossHud, "countdownText");
            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            yield return null;
            Assert.That(Property<bool>(arrival, "HasTimeLimit"), Is.True);
            var remaining = Property<float>(arrival, "RemainingSeconds");
            Assert.That(remaining, Is.GreaterThan(298f).And.LessThanOrEqualTo(300f), "중간 보스 값(0.4초)이 아니라 5분을 쓴다.");
            Assert.That(timerText.text, Does.Match(@"^남은 시간 0?(5:00|4:5\d)$"));
            var until = Time.realtimeSinceStartup + .6f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("Play"));
            Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.LessThan(remaining), "제한 시간이 줄어든다.");
        }

        [UnityTest]
        public IEnumerator FinalBossTimeoutStartsJumpStrikeThenGameOver()
        {
            // 시간이 끝나면 바로 게임 오버하지 않고 시간 종료 점프 일격(#686, AD-Q53)을 시작하고, 그 일격으로 게임 오버가 된다.
            yield return Load(fightSeconds: 30f, firstBossIsFinal: true, finalFightSeconds: .4f);
            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            Component strike = null;
            yield return WaitFor(() => (strike = arrival.GetComponent("BossTimeOverJumpStrike")) != null &&
                Property<bool>(strike, "IsRunning"));
            Assert.That(Property<bool>(arrival, "HasTimeLimit"), Is.False, "일격이 시작되면 제한 시간은 다시 끝나지 않는다.");
            Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.Not.EqualTo("GameOver"), "대사·점프 동안은 아직 게임 오버가 아니다.");
            yield return WaitFor(() => flow.GetType().GetProperty("State").GetValue(flow).ToString() == "GameOver");
        }

        [UnityTest]
        public IEnumerator CutsceneShowsApprovedLinesAfterPortalAndBeforeFightStarts()
        {
            // 컷씬(#565): 포탈 상승 → 대사 2줄 → 전투 시작. 테스트 실행 중에는 스토리가 막혀 있어 이 시험만 켠다.
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", true);
            try
            {
                yield return Load(fightSeconds: 10f);
                var line = Get<GameObject>(arrival, "dialogue").GetComponentInChildren<UnityEngine.UI.Text>(true);
                var lines = BossArrivalDialogue.LinesFor(0);
                var seen = new System.Collections.Generic.List<string>();
                var deadline = Time.realtimeSinceStartup + 20f;
                while (Property<float>(arrival, "RemainingSeconds") <= 0f && Time.realtimeSinceStartup < deadline)
                {
                    if (Get<GameObject>(arrival, "dialogue").activeSelf && lines.Contains(line.text))
                    {
                        var entrance = Get<Component>(arrival, "entrance");
                        Assert.That(Property<float>(entrance, "RemainingPresentationSeconds"), Is.EqualTo(0f),
                            "카메라 선이동과 포탈 상승이 끝나기 전에는 컷씬 대사를 보여 주지 않는다.");
                        if (seen.Count == 0 || seen[seen.Count - 1] != line.text) seen.Add(line.text);
                    }
                    yield return null;
                }

                Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.GreaterThan(0f), "컷씬 뒤 전투가 시작돼야 한다.");
                CollectionAssert.AreEqual(lines, seen, "승인된 대사 2줄이 순서대로 보여야 한다.");
                Assert.That(Get<GameObject>(arrival, "dialogue").activeSelf, Is.False, "전투 중에는 대사 화면이 꺼진다.");
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        [UnityTest]
        public IEnumerator CutsceneIsSkippedWhenStoryIsOff()
        {
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", false);
            try
            {
                yield return Load(fightSeconds: 10f);
                var line = Get<GameObject>(arrival, "dialogue").GetComponentInChildren<UnityEngine.UI.Text>(true);
                var lines = BossArrivalDialogue.LinesFor(0);
                var deadline = Time.realtimeSinceStartup + 20f;
                while (Property<float>(arrival, "RemainingSeconds") <= 0f && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(lines.Contains(line.text) && Get<GameObject>(arrival, "dialogue").activeSelf, Is.False,
                        "스토리를 끄면 컷씬 대사를 보여 주지 않는다.");
                    yield return null;
                }

                Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.GreaterThan(0f));
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        [UnityTest]
        public IEnumerator WarningMovesOutOfCenterWhileCinematicTimingRemains()
        {
            yield return Load(fightSeconds: 10f);
            string warning = null;
            Action<string> listener = text => warning = text;
            var signal = arrival.GetType().GetEvent("WarningRequested");
            Assert.That(signal, Is.Not.Null);
            signal.AddEventHandler(arrival, listener);
            try
            {
                yield return WaitFor(() => Property<bool>(arrival, "IsCinematic"));
                Assert.That(warning, Is.EqualTo("땅이 흔들려… 뭔가 올라오고 있어."));
                Assert.That(Get<GameObject>(arrival, "dialogue").activeSelf, Is.False, "가운데 경고만 제거하고 컷신은 유지한다.");
                Assert.That(clock.enabled, Is.False, "원래 경고/도주 단계의 런 정지는 유지한다.");
                Assert.That(BossArrivalDialogue.TotalSeconds(0), Is.EqualTo(4.4f).Within(.001f));
            }
            finally { signal.RemoveEventHandler(arrival, listener); }
        }
        // ---- #738: 보스 처치 웨이브는 처치 대사 종료 신호로 시작한다(실제 BossDirector → BossArrivalSequence → WaveEventController 경로) ----

        private sealed class NullWaveSpawner : IWaveEnemySpawner
        {
            public GameObject SpawnEnemyAt(Vector2 position) => null;
        }

        private sealed class Count { public int Value; }

        private Component AddWaveController(float fallbackSeconds, Count started, float periodicInterval = 0f)
        {
            var type = Type.GetType("SoulShift.Core.WaveEventController, Assembly-CSharp");
            Assert.That(type, Is.Not.Null, "WaveEventController");
            var host = new GameObject("WaveEventController (test)");
            host.SetActive(false);
            SceneManager.MoveGameObjectToScene(host, scene);
            var controller = (Component)host.AddComponent(type);
            var settings = WaveEventSettings.Create(10f, 1f, 12f, 14f, 8, 22.5f);
            if (periodicInterval > 0f)
            {
                // #756: 주기 웨이브를 짧은 간격으로 켠다(시험용 값). 보스 등장 연출~전투~사망 연출 동안 시작하지 않아야 한다.
                var settingsType = settings.GetType();
                settingsType.GetField("periodicEnabled", Fields).SetValue(settings, true);
                settingsType.GetField("periodicInterval", Fields).SetValue(settings, periodicInterval);
                settingsType.GetField("periodicDuration", Fields).SetValue(settings, 0.2f);
                settingsType.GetField("periodicCountMultiplier", Fields).SetValue(settings, 1f);
            }

            type.GetField("gameFlow", Fields).SetValue(controller, flow);
            type.GetField("settings", Fields).SetValue(controller, settings);
            type.GetField("bossDirector", Fields).SetValue(controller, arrival.GetComponent("BossDirector"));
            type.GetField("postBossKillWaveDelay", Fields).SetValue(controller, fallbackSeconds);
            type.GetField("postDialogueWaveGap", Fields).SetValue(controller, 0f); // 이 시험은 대사 종료 신호 직후 시작을 본다. 텀은 WaveEventPlayModeTests가 시험한다.
            type.GetMethod("SetSpawner").Invoke(controller, new object[] { new NullWaveSpawner() });
            host.SetActive(true);
            type.GetEvent("WaveStarted").AddEventHandler(controller, (Action)(() => started.Value++));
            // 주기 웨이브는 중간 보스 처치 웨이브가 시작된 뒤에만 도는 규칙(2026-12-05)이라, 주기 시험은 타이머를 미리 켠다.
            if (periodicInterval > 0f) type.GetMethod("ArmPeriodicWaves").Invoke(controller, null);
            return controller;
        }

        private bool PausedForBossDefeat()
        {
            var reason = Enum.Parse(Type.GetType("SoulShift.Core.PauseReason, Assembly-CSharp"), "BossDefeat");
            return (bool)flow.GetType().GetMethod("IsPausedFor").Invoke(flow, new[] { reason });
        }

        private IEnumerator StartFightAndGetBoss(Action<EnemyLifecycle2D> result)
        {
            yield return WaitFor(() => Property<float>(arrival, "RemainingSeconds") > 0f);
            var boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
                .First(actor => actor.gameObject.scene == scene &&
                    actor.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "BossEntrance"));
            result(boss);
        }

        [UnityTest]
        public IEnumerator KillWave_WaitsForLongDeathAndKillDialogue_ThenStartsExactlyOnce()
        {
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", true);
            try
            {
                yield return Load(fightSeconds: 30f);
                var started = new Count();
                var wave = AddWaveController(fallbackSeconds: 60f, started: started); // 안전 상한을 길게 둬 신호만으로 시작함을 확인한다
                EnemyLifecycle2D boss = null;
                yield return StartFightAndGetBoss(b => boss = b);
                // 사망 연출을 길게 유지한다: 쓰러지는 데 걸리는 시간을 3.5초로 늘려 대사 시작 대기가 길어지게 한다.
                var death = boss.GetComponent("BossDeathSequence");
                Assert.That(death, Is.Not.Null);
                death.GetType().GetField("clipSeconds", Fields).SetValue(death, 3.5f);

                var killedAt = Time.realtimeSinceStartup;
                Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);
                Assert.That(Property<bool>(wave, "IsWaveScheduled"), Is.True, "처치하면 웨이브는 예약만 된다");
                Assert.That(started.Value, Is.Zero, "처치 직후에는 WaveStarted가 없다");

                // 대사가 시작되기 전(슬로우 + 쓰러짐 대기)에는 WaveStarted가 0회여야 한다.
                var deadline = Time.realtimeSinceStartup + 25f;
                while (!PausedForBossDefeat() && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(started.Value, Is.Zero, "처치 대사 시작 전에 웨이브가 시작되면 안 된다");
                    yield return null;
                }

                Assert.That(PausedForBossDefeat(), Is.True, "처치 대사가 시작돼야 한다");
                Assert.That(Time.realtimeSinceStartup - killedAt, Is.GreaterThan(3f), "사망 연출이 길어 대사가 늦게 시작됐다");
                Assert.That(started.Value, Is.Zero);

                // 대사가 진행되는 동안에도 0회.
                while (PausedForBossDefeat() && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(started.Value, Is.Zero, "처치 대사가 끝나기 전에 웨이브가 시작되면 안 된다");
                    yield return null;
                }

                Assert.That(PausedForBossDefeat(), Is.False, "처치 대사가 끝나야 한다");
                Assert.That(started.Value, Is.EqualTo(1), "대사가 끝난 뒤 WaveStarted는 정확히 한 번");
                Assert.That(Property<bool>(wave, "IsWaveScheduled"), Is.False);
                for (var i = 0; i < 10; i++) yield return null;
                Assert.That(started.Value, Is.EqualTo(1), "이후 추가로 시작하지 않는다");
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        [UnityTest]
        public IEnumerator KillWave_StoryOff_StartsAtKillWithoutDelay()
        {
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", false);
            try
            {
                yield return Load(fightSeconds: 30f);
                var started = new Count();
                AddWaveController(fallbackSeconds: 60f, started: started);
                EnemyLifecycle2D boss = null;
                yield return StartFightAndGetBoss(b => boss = b);

                Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);
                Assert.That(started.Value, Is.EqualTo(1), "처치 대사를 건너뛰면 처치와 같은 프레임에 지연 없이 시작한다");
                for (var i = 0; i < 10; i++)
                {
                    Assert.That(PausedForBossDefeat(), Is.False, "스토리를 끄면 처치 대사 정지가 없다");
                    yield return null;
                }

                Assert.That(started.Value, Is.EqualTo(1));
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        [UnityTest]
        public IEnumerator KillWave_BackToTitleDuringKillDialogue_NeverStartsWave()
        {
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", true);
            try
            {
                yield return Load(fightSeconds: 30f);
                var started = new Count();
                var wave = AddWaveController(fallbackSeconds: 60f, started: started);
                EnemyLifecycle2D boss = null;
                yield return StartFightAndGetBoss(b => boss = b);

                Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);
                yield return WaitFor(PausedForBossDefeat);
                Assert.That(started.Value, Is.Zero);

                // 대사 도중(게임은 Pause 상태라 GameOver 전이는 없다) 타이틀로 나간다.
                Assert.That(flow.GetType().GetMethod("BackToStart").Invoke(flow, null), Is.True);
                Assert.That(Property<bool>(wave, "IsWaveScheduled"), Is.False, "타이틀 복귀에서 예약이 취소된다");
                var until = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < until) yield return null;
                Assert.That(started.Value, Is.Zero, "대사가 중단되면 종료 신호 없이 웨이브도 시작되지 않는다");

                Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.True); // 재시작
                for (var i = 0; i < 10; i++) yield return null;
                Assert.That(started.Value, Is.Zero, "재시작 뒤에도 이전 런의 웨이브가 남지 않는다");
                Assert.That(Property<bool>(wave, "IsWaveScheduled"), Is.False);
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        // ---- #756: 보스가 살아 있는 동안(등장 연출~전투~사망 연출·처치 대사) 주기 웨이브를 시작하지 않는다 ----

        private static int SkippedPeriodic(Component wave)
        {
            var timer = wave.GetType().GetField("periodicTimer", Fields).GetValue(wave);
            return (int)timer.GetType().GetProperty("SkippedCount").GetValue(timer);
        }

        private IEnumerator AssertNoWaveUntilFightStarts(Count started)
        {
            var sawCinematic = false;
            var deadline = Time.realtimeSinceStartup + 25f;
            while (Property<float>(arrival, "RemainingSeconds") <= 0f && Time.realtimeSinceStartup < deadline)
            {
                sawCinematic |= Property<bool>(arrival, "IsCinematic");
                Assert.That(started.Value, Is.Zero, "보스 등장 연출 중에는 주기 웨이브가 시작되면 안 된다");
                yield return null;
            }

            Assert.That(sawCinematic, Is.True, "등장 연출 구간을 지나왔다");
            Assert.That(Property<float>(arrival, "RemainingSeconds"), Is.GreaterThan(0f), "전투가 시작됐다");
        }

        [UnityTest]
        public IEnumerator PeriodicWave_NotStartedThroughArrivalFightAndDeathDialogue_KillWaveOnce_ThenPeriodicResumes()
        {
            var previousSuppress = StorySetting("SuppressStoryForTests");
            var previousStory = StorySetting("StoryEnabled");
            StorySetting("SuppressStoryForTests", false);
            StorySetting("StoryEnabled", true);
            try
            {
                yield return Load(fightSeconds: 60f);
                var started = new Count();
                var wave = AddWaveController(fallbackSeconds: 60f, started: started, periodicInterval: 0.5f);
                var startTimes = new System.Collections.Generic.List<float>();
                wave.GetType().GetEvent("WaveStarted").AddEventHandler(wave, (Action)(() => startTimes.Add(Time.realtimeSinceStartup)));

                yield return AssertNoWaveUntilFightStarts(started); // 경고·등장 연출 구간
                Assert.That(Property<bool>(wave, "IsBossAlive"), Is.True);
                EnemyLifecycle2D boss = null;
                yield return StartFightAndGetBoss(b => boss = b);
                var until = Time.realtimeSinceStartup + 1.7f; // 전투 중 주기 시각이 세 번 지나간다
                while (Time.realtimeSinceStartup < until)
                {
                    Assert.That(started.Value, Is.Zero, "전투 중에는 주기 웨이브가 시작되면 안 된다");
                    yield return null;
                }

                Assert.That(SkippedPeriodic(wave), Is.GreaterThanOrEqualTo(3), "주기 시각은 실제로 도달해 건너뜀으로 소모됐다");
                Assert.That(Property<float>(wave, "PeriodicElapsed"), Is.LessThan(1f), "건너뛴 회차는 쌓이지 않는다(주기 설정 최소값 1초)");

                var death = boss.GetComponent("BossDeathSequence");
                death.GetType().GetField("clipSeconds", Fields).SetValue(death, 3.5f);
                Assert.That(boss.Health.TryTakeDamage(new DamageInfo(boss.Health.MaxHealth + 1f)), Is.True);

                var deadline = Time.realtimeSinceStartup + 30f;
                while (started.Value == 0 && Time.realtimeSinceStartup < deadline) yield return null; // 사망 연출·대사 동안 0회
                Assert.That(started.Value, Is.EqualTo(1), "처치 대사가 끝난 뒤 처치 웨이브 1회");
                Assert.That(Property<bool>(wave, "IsPeriodicWave"), Is.False, "처치 웨이브이지 주기 웨이브가 아니다");
                Assert.That(PausedForBossDefeat(), Is.False);
                for (var i = 0; i < 5; i++) yield return null;
                Assert.That(started.Value, Is.EqualTo(1), "건너뛴 회차가 곧바로 터지지 않는다");

                startTimes.Clear();
                yield return WaitFor(() => startTimes.Count >= 1 && Property<bool>(wave, "IsPeriodicWave"));
                var until2 = Time.realtimeSinceStartup + 1.2f;
                while (Time.realtimeSinceStartup < until2) yield return null;
                Assert.That(startTimes.Count, Is.InRange(1, 4), "주기 웨이브는 정상 회차로 재개되고 몰려 나오지 않는다");
                for (var i = 1; i < startTimes.Count; i++)
                    Assert.That(startTimes[i] - startTimes[i - 1], Is.GreaterThanOrEqualTo(0.9f), "주기 간격(최소 1초)을 지킨다");
            }
            finally
            {
                StorySetting("StoryEnabled", previousStory);
                StorySetting("SuppressStoryForTests", previousSuppress);
            }
        }

        [UnityTest]
        public IEnumerator PeriodicWave_FinalBossFight_NeverStarts()
        {
            yield return Load(fightSeconds: 60f, firstBossIsFinal: true, finalFightSeconds: 60f);
            var started = new Count();
            var wave = AddWaveController(fallbackSeconds: 60f, started: started, periodicInterval: 0.5f);

            yield return AssertNoWaveUntilFightStarts(started);
            var until = Time.realtimeSinceStartup + 1.7f;
            while (Time.realtimeSinceStartup < until)
            {
                Assert.That(started.Value, Is.Zero, "최종 보스 전투 중에도 주기 웨이브 0회");
                yield return null;
            }

            Assert.That(SkippedPeriodic(wave), Is.GreaterThanOrEqualTo(3));
            Assert.That(Property<bool>(wave, "IsBossAlive"), Is.True);
        }

        private IEnumerator Load(float fightSeconds, bool firstBossIsFinal = false, float? finalFightSeconds = null)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath(ScenePath);
            var hudCanvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UnityEngine.UI.CanvasScaler>(true)).First().transform;
            var bossPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            Object.Instantiate(bossPrefab, hudCanvas, false);
            arrival = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "BossArrivalSequence");
            flow = Get<Component>(arrival, "flow");
            clock = Get<Behaviour>(arrival, "clock");
            spawner = Get<Behaviour>(arrival, "spawner");
            collapse = Get<Behaviour>(arrival, "collapse");
            movement = Get<Behaviour>(arrival, "movement");
            Get<float[]>(clock, "bossTimes")[0] = .3f;
            if (firstBossIsFinal)
            {
                // 최종 보스 규칙(#315)을 첫 보스로 확인한다. 정의 값은 테스트가 끝나면 되돌린다.
                var bosses = Get<ScriptableObject[]>(arrival.GetComponent("BossDirector"), "bosses");
                forcedFinal = bosses.First(boss => boss != null &&
                    (int)boss.GetType().GetProperty("SpawnIndex").GetValue(boss) == 0);
                forcedFinal.GetType().GetField("isFinal", Fields).SetValue(forcedFinal, true);
            }
            arrival.GetType().GetField("fightSeconds", Fields).SetValue(arrival, fightSeconds);
            if (finalFightSeconds.HasValue)
                arrival.GetType().GetField("finalFightSeconds", Fields).SetValue(arrival, finalFightSeconds.Value);
            Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.True);
        }

        // GameSettings는 Assembly-CSharp(Core)에 있어 이 시험 어셈블리에서 직접 참조할 수 없으므로 리플렉션으로 읽고 쓴다.
        private static bool StorySetting(string name)
        {
            var type = Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp");
            Assert.That(type, Is.Not.Null, "GameSettings");
            return (bool)type.GetProperty(name, BindingFlags.Public | BindingFlags.Static).GetValue(null);
        }

        private static void StorySetting(string name, bool value)
        {
            var type = Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp");
            Assert.That(type, Is.Not.Null, "GameSettings");
            type.GetProperty(name, BindingFlags.Public | BindingFlags.Static).SetValue(null, value);
        }

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "Expected encounter phase was not reached.");
        }

        private static T Get<T>(Component component, string name) =>
            (T)component.GetType().GetField(name, Fields).GetValue(component);

        private static T Property<T>(Component component, string name) =>
            (T)component.GetType().GetProperty(name).GetValue(component);
    }
}
#endif
