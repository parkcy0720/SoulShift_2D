#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>
    /// #625 사망 순간 슬로우(0.15배속, 실제 2초, #705). 육체 HP 0은 슬로우 없이 영혼으로 계속하고(2026-12-04 A 결정), 영혼 시간이 끝나면 슬로우 뒤 게임 오버가 된다.
    /// 플레이어 프리팹과 실제 GameFlow로 확인한다.
    /// </summary>
    public sealed class DeathSlowMotionPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject player, flowObject, view;
        private Component flow;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            Time.timeScale = 1f;
            flowObject = new GameObject("DeathSlowFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            Assert.That(Call(flow, "StartGame"), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in new[] { view, player, flowObject }) if (o != null) Object.DestroyImmediate(o);
            Time.timeScale = priorScale;
        }

        private string FlowState => Property(flow, "State").ToString();
        private bool Pending => (bool)Property(flow, "IsDefeatPending");
        private Component State => player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));

        private void SpawnPlayer()
        {
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), new Vector3(60f, 60f), Quaternion.identity);
            view = new GameObject("DeathSlowCamera") { tag = "MainCamera" };
            view.transform.position = player.transform.position + Vector3.back * 10f;
            view.AddComponent<Camera>().orthographic = true;
        }

        private IEnumerator KillBody()
        {
            Assert.That(Call(State, "EnterBody", AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Warrior.asset")), Is.True);
            yield return null;
            Assert.That(Call(State, "TakeDamage", 100000f, null), Is.True);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private IEnumerator ExpireSoul()
        {
            yield return null;
            State.GetType().GetField("soulTimeRemaining", Any).SetValue(State, 0.01f);
            yield return Until(() => (bool)Property(State, "IsGameOverRequested"), 3f);
        }

        private Component AddBodyDeathSlow() => player.AddComponent(GameType("SoulShift.Core.BodyDeathSlowMotion"));

        [UnityTest, Timeout(15000)]
        public IEnumerator BodyDeath_ReturnsToSoul_WithoutSlowOrFxOrSlowSound()
        {
            SpawnPlayer();
            AddBodyDeathSlow(); // 이전 씬에 남은 컴포넌트도 슬로우를 요청하지 않는다.
            AddFx();
            var bank = flowObject.AddComponent(GameType("SoulShift.Player.SoulSfx"));
            var binding = player.AddComponent(GameType("SoulShift.Player.SoulSfxBindings"));
            var slowSounds = 0;
            Action<string> record = id => { if (id == "death.slow") slowSounds++; };
            var accepted = bank.GetType().GetEvent("Accepted");
            accepted.AddEventHandler(null, record);
            try
            {
                yield return KillBody();
                yield return null;
                yield return null;
                Assert.That(Property(State, "Form").ToString(), Is.EqualTo("Soul"));
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.False);
                Assert.That(Pending, Is.False);
                AssertFxCleared();
                Assert.That((int)Property(Fx, "PlayCount"), Is.Zero);
                Assert.That(slowSounds, Is.Zero);
                Assert.That(FlowState, Is.EqualTo("Play"));
            }
            finally { accepted.RemoveEventHandler(null, record); }
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator LeavingABodyWithoutDying_DoesNotSlow()
        {
            SpawnPlayer();
            AddBodyDeathSlow();
            Assert.That(Call(State, "EnterBody", AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Warrior.asset")), Is.True);
            yield return null;
            var reason = GameType("SoulShift.Player.BodyLeaveReason");
            Assert.That(Call(State, "LeaveBody", Enum.Parse(reason, "Collapse")), Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "붕괴 0·자발 이탈은 사망이 아니다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator MainScene_DoesNotInstallBodyDeathSlow()
        {
            Object.DestroyImmediate(flowObject); // 씬의 GameFlow와 겹치지 않게 한다.
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            // 방금 불러온 씬을 집는다. 경로로 찾으면 앞 시험이 비워 두고 남긴 Main을 집어, 새 씬의 GameFlow가 뒤 시험에 남는다.
            var scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            yield return null;
            var found = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Count(c => c != null && c.GetType().Name == "BodyDeathSlowMotion"
                    && c.GetComponent(GameType("SoulShift.Player.PlayerStateController")) != null);
            yield return SceneManager.UnloadSceneAsync(scene);
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour != null && behaviour.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(behaviour.gameObject);
            Assert.That(found, Is.Zero);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SoulTimeExpiry_SlowsForTwoRealSeconds_ThenGameOver()
        {
            SpawnPlayer();
            yield return ExpireSoul();

            Assert.That(FlowState, Is.EqualTo("Play"), "결과 화면은 슬로우 뒤에 뜬다");
            Assert.That(Pending, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0.15f).Within(1e-4f));

            var diedAt = Time.unscaledTime;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(FlowState, Is.EqualTo("Play"), "2초가 지나기 전에는 끝나지 않는다");
            yield return Until(() => FlowState == "GameOver", 3f);

            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That(Time.unscaledTime - diedAt, Is.InRange(1.9f, 2.8f));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Pending, Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator DeadPlayer_DoesNotMoveDuringTheSlow()
        {
            SpawnPlayer();
            yield return ExpireSoul();
            var movement = player.GetComponent(GameType("SoulShift.Player.PlayerMovement"));
            Call(movement, "SetStatusModifiers", 1f, new Vector2(5f, 0f)); // 죽는 순간 밀려나던 속도
            // 시간이 멈추면 WaitForFixedUpdate는 돌아오지 않으므로 실제 시간으로 기다린다(0.15배속에서 물리 프레임 약 2번).
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.That(FlowState, Is.EqualTo("Play"));
            Assert.That((Vector2)Property(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
            Assert.That(player.GetComponent<Rigidbody2D>().linearVelocity, Is.EqualTo(Vector2.zero));
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator PauseDuringTheSlow_StopsTime_AndResumeEndsTheRun()
        {
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            Assert.That(Call(flow, "Pause"), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            yield return new WaitForSecondsRealtime(2.3f);
            Assert.That(FlowState, Is.EqualTo("Pause"), "정지 중에는 게임 오버로 넘어가지 않는다");

            Assert.That(Call(flow, "Resume"), Is.True);
            yield return null;
            yield return null;
            Assert.That(FlowState, Is.EqualTo("GameOver"));
            Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator QuitDuringTheSlow_ThenRestart_RunsAtNormalSpeed()
        {
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            Call(flow, "Pause");
            Assert.That(Call(flow, "BackToStart"), Is.True);
            Assert.That(Pending, Is.False);
            Assert.That(Call(flow, "StartGame"), Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return new WaitForSecondsRealtime(2.3f);
            Assert.That(FlowState, Is.EqualTo("Play"), "이전 판의 사망이 새 판을 끝내지 않는다");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator ASecondRequest_DoesNotExtendTheSlow()
        {
            var started = 0;
            Action count = () => started++;
            flow.GetType().GetEvent("DefeatStarted").AddEventHandler(flow, count);
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            var diedAt = Time.unscaledTime;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            yield return Until(() => FlowState == "GameOver", 3f);

            Assert.That(Time.unscaledTime - diedAt, Is.LessThan(2.6f));
            Assert.That(started, Is.EqualTo(1), "사운드 연결 지점은 한 번만 알린다");
        }

        [Test]
        public void ClearAfterDeath_IsRejected()
        {
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            Assert.That(Call(flow, "Clear"), Is.False, "먼저 죽었으면 동시에 보스를 잡아도 클리어가 아니다");
            Assert.That(FlowState, Is.EqualTo("Play"));
        }

        [Test]
        public void ScreensAndCinematics_CannotOpenAfterDeath_ButMenuCan()
        {
            var reason = GameType("SoulShift.Core.PauseReason");
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            var pause = flow.GetType().GetMethod("Pause", new[] { reason });
            Assert.That(pause.Invoke(flow, new[] { Enum.Parse(reason, "Shop") }), Is.False);
            Assert.That(Call(flow, "Hold", Enum.Parse(reason, "Selection"), this), Is.False);
            Assert.That(pause.Invoke(flow, new[] { Enum.Parse(reason, "Story") }), Is.False);
            Assert.That(Call(flow, "Hold", Enum.Parse(reason, "MapChange"), this), Is.False, "사냥꾼 맵 전환도 사망 뒤에는 시작하지 않는다");
            Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.True, "거부한 정지는 슬로우를 끊지 않는다");
            Assert.That(FlowState, Is.EqualTo("Play"));
            Assert.That(pause.Invoke(flow, new[] { Enum.Parse(reason, "Menu") }), Is.True);
        }

        [Test]
        public void RequestDefeat_OutsidePlay_IsRejected()
        {
            Call(flow, "Pause");
            Assert.That(Call(flow, "RequestDefeat"), Is.False);
            Assert.That(Pending, Is.False);
        }

        [Test]
        public void ZeroSeconds_EndsTheRunImmediately()
        {
            flow.GetType().GetField("defeatSlowSeconds", Any).SetValue(flow, 0f);
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            Assert.That(FlowState, Is.EqualTo("GameOver"));
        }

        // #673 리뷰: 사망 대기 중 보스 시각이 와도 컷이 열리지 않고, 입력 없이 게임 오버까지 간다.
        [UnityTest, Timeout(15000)]
        public IEnumerator BossTimeDuringTheSlow_OpensNoStory_AndEndsTheRunWithoutInput()
        {
            var settings = GameType("SoulShift.Core.GameSettings");
            var suppress = settings.GetProperty("SuppressStoryForTests");
            var enabled = settings.GetProperty("StoryEnabled");
            var priorSuppress = suppress.GetValue(null);
            var priorEnabled = enabled.GetValue(null);
            try
            {
                suppress.SetValue(null, false);
                enabled.SetValue(null, true);
                var story = flowObject.AddComponent(GameType("SoulShift.UI.Story.StoryGameplayController"));
                Call(story, "Bind", flow);
                Assert.That(Call(flow, "RequestDefeat"), Is.True);
                // 최종 보스 등장 컷은 없어졌으므로(2026-12-04) 대기 중인 스토리를 만드는 첫 빙의로 같은 규칙을 확인한다.
                var kind = System.Enum.Parse(GameType("SoulShift.Player.PossessionKind"), "FromSoul");
                story.GetType().GetMethod("OnPossessed", Any).Invoke(story, new object[] { null, kind });

                Assert.That(Property(story, "IsShowing"), Is.False);
                yield return Until(() => FlowState == "GameOver", 4f);
                Assert.That(FlowState, Is.EqualTo("GameOver"));
                Assert.That(Property(story, "IsShowing"), Is.False);
            }
            finally
            {
                suppress.SetValue(null, priorSuppress);
                enabled.SetValue(null, priorEnabled);
            }
        }

        // #667 리뷰(B): 실제 Main에서 최종 보스 처치 슬로우가 클리어 화면에 잘리지 않고, 사망 효과음이 한 번 난다.
        [UnityTest, Timeout(90000)]
        public IEnumerator MainScene_FinalBossKill_KeepsPlayDuringTheSlow_SoundsOnce_ThenClears()
        {
            Object.DestroyImmediate(flowObject); // 씬의 GameFlow와 겹치지 않게 한다.
            var ignored = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            var sounds = new System.Collections.Generic.List<string>();
            Action<string> record = id => { if (id == "death.slow_boss") sounds.Add(id); };
            var accepted = GameType("SoulShift.Player.SoulSfx").GetEvent("Accepted");
            try
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                flow = Find("SoulShift.Core.GameFlow");
                Assert.That(Call(flow, "StartGame"), Is.True);
                var state = Find("SoulShift.Player.PlayerStateController");
                state.GetType().GetProperty("IsDamageBlockedForTesting").SetValue(state, true);
                state.GetType().GetProperty("IsSoulTimerSuspended").SetValue(state, true);
                state.GetType().GetProperty("IsAttackSuspended").SetValue(state, true);
                ((Behaviour)Find("SoulShift.Core.SpawnDirector")).enabled = false;

                var clock = Find("SoulShift.Core.RunClock");
                var finalIndex = (int)Property(clock, "BossCount") - 1;
                var finalTime = (float)Call(clock, "GetBossTime", finalIndex);
                Assert.That(Call(clock, "JumpTo", finalTime - .01f), Is.Not.EqualTo(false));
                var director = Find("SoulShift.Bosses.BossDirector");
                var arrival = Find("SoulShift.Bosses.BossArrivalSequence");
                yield return Until(() => (bool)Call(director, "HasSpawned", finalIndex) && !(bool)Property(arrival, "IsCinematic"), 45f);
                Assert.That(Call(director, "HasSpawned", finalIndex), Is.True, "최종 보스가 등장한다");
                Assert.That(Property(arrival, "IsCinematic"), Is.False);

                var healthType = AnyType("SoulShift.Enemies.EnemyHealth");
                var health = Object.FindObjectsByType(healthType, FindObjectsSortMode.None).Cast<Component>()
                    .First(h => h.GetComponent(AnyType("SoulShift.Integration.BossEntrance")) != null && (bool)Property(h, "IsAlive"));
                accepted.AddEventHandler(null, record);
                var damage = Activator.CreateInstance(AnyType("SoulShift.Combat.DamageInfo"), new object[] { 1000000f, state.gameObject });
                var killedAt = Time.unscaledTime;
                Assert.That(Call(health, "TryTakeDamage", damage), Is.True);
                yield return null;
                yield return null;
                Assert.That(FlowState, Is.EqualTo("Play"), "슬로우 동안 PLAY를 유지한다");
                Assert.That(Property(flow, "IsSlowMotionActive"), Is.True);
                Assert.That(sounds.Count, Is.EqualTo(1), "사망 효과음이 한 번 난다");

                yield return Until(() => FlowState == "Clear", 10f);
                Assert.That(FlowState, Is.EqualTo("Clear"));
                Assert.That(Time.unscaledTime - killedAt, Is.GreaterThanOrEqualTo(2f), "2초 슬로우가 끝난 뒤에 클리어한다");
                Assert.That(sounds.Count, Is.EqualTo(1));
            }
            finally
            {
                accepted.RemoveEventHandler(null, record);
                LogAssert.ignoreFailingMessages = ignored;
                Time.timeScale = 1f;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                    if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
                foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (behaviour != null && behaviour.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(behaviour.gameObject);
            }
        }

        // 전투 타입은 Assembly-CSharp 밖의 어셈블리에 있다.
        private static Type AnyType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static Component Find(string typeName) => (Component)Object.FindFirstObjectByType(GameType(typeName));

        [Test]
        public void BossKillSlow_UsesTheSameSpeedAndTwoSeconds()
        {
            player = new GameObject("BossKillSlowDefaults");
            player.SetActive(false);
            var slow = player.AddComponent(GameType("SoulShift.Player.BossDefeatSlowMotion"));
            Assert.That(slow.GetType().GetField("slowScale", Any).GetValue(slow), Is.EqualTo(0.15f));
            Assert.That(slow.GetType().GetField("slowSeconds", Any).GetValue(slow), Is.EqualTo(2f));
        }

        // ---- #705 슬로우 2초 + 화면 효과 ----
        private Component Fx => player.GetComponent(GameType("SoulShift.Player.SlowMotionFx"));
        private float VignetteAlpha => (float)Property(Fx, "CurrentVignetteAlpha");

        private float EdgeAlpha => (float)Property(Fx, "CurrentEdgeGlowAlpha");
        private AudioSource SlotAudio => (AudioSource)Fx.GetType().GetField("audioSource", Any).GetValue(Fx);
        private void AssertFxCleared()
        {
            Assert.That(VignetteAlpha, Is.Zero);
            Assert.That(EdgeAlpha, Is.Zero);
            Assert.That(SlotAudio.isPlaying, Is.False);
            Assert.That(SlotAudio.pitch, Is.EqualTo(1f));
        }

        private Component AddFx() => player.AddComponent(GameType("SoulShift.Player.SlowMotionFx"));

        [UnityTest, Timeout(15000)]
        public IEnumerator PauseDuringTheSlow_ClearsFx_AndResumeKeepsNormalSpeed()
        {
            SpawnPlayer();
            AddBodyDeathSlow();
            AddFx();
            GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes).Invoke(null, null);
            yield return Until(() => VignetteAlpha > 0.05f, 1f);

            Assert.That(Call(flow, "Pause"), Is.True);
            yield return null;
            yield return null;
            Assert.That(Time.timeScale, Is.Zero);
            AssertFxCleared();

            Assert.That(Call(flow, "Resume"), Is.True);
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f), "재개하면 슬로우가 이어지지 않고 정상 속도다");
            Assert.That((bool)Property(Fx, "IsPlaying"), Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator RestartDuringTheSlow_LeavesNoFxOrSlow()
        {
            SpawnPlayer();
            AddBodyDeathSlow();
            AddFx();
            GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes).Invoke(null, null);
            yield return Until(() => VignetteAlpha > 0.05f, 1f);

            Call(flow, "Pause");
            Assert.That(Call(flow, "BackToStart"), Is.True);
            Assert.That(Call(flow, "StartGame"), Is.True);
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            AssertFxCleared();
            Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SoulTimeExpiry_ShowsDeathFx()
        {
            SpawnPlayer();
            AddFx();
            yield return ExpireSoul();
            yield return Until(() => VignetteAlpha > 0.05f, 1f);
            Assert.That(VignetteAlpha, Is.GreaterThan(0.05f));
            var visual = player.GetComponent(GameType("SoulShift.Player.PlayerSpriteAnimator"));
            var animator = (Animator)visual.GetType().GetField("targetAnimator", Any).GetValue(visual);
            Assert.That(animator.speed, Is.GreaterThan(0f), "사망 슬로우 동안 사망 모션을 얼리지 않는다");
            yield return Until(() => FlowState == "GameOver", 4f);
            yield return null;
            AssertFxCleared();
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator BossKillPlay_SlowsForTwoSeconds_WithFx_AndCanBeCalledTwice()
        {
            SpawnPlayer();
            AddFx();
            var play = GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes);
            var startedAt = Time.unscaledTime;
            Assert.That(play.Invoke(null, null), Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0.15f).Within(1e-4f));
            Assert.That(play.Invoke(null, null), Is.True, "겹쳐 불러도 슬로우는 늘어나지 않는다");
            yield return Until(() => VignetteAlpha > 0.05f, 1f);
            Assert.That(VignetteAlpha, Is.GreaterThan(0.05f));
            Assert.That((int)Property(Fx, "PlayCount"), Is.EqualTo(1));

            yield return Until(() => !(bool)Property(flow, "IsSlowMotionActive"), 4f);
            Assert.That(Time.unscaledTime - startedAt, Is.InRange(1.9f, 2.8f));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void BossKillPlay_OutsidePlay_IsRejected()
        {
            Call(flow, "Pause");
            var play = GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes);
            Assert.That(play.Invoke(null, null), Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator EdgeGlow_IsBounded_TransparentAtCentre_AndStopsWhenDisabled()
        {
            SpawnPlayer();
            AddFx();
            Fx.GetType().GetField("vignetteOpacity", Any).SetValue(Fx, 100f);
            Fx.GetType().GetField("edgeGlowOpacity", Any).SetValue(Fx, 100f);
            var play = GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes);
            Assert.That(play.Invoke(null, null), Is.True);
            yield return Until(() => EdgeAlpha > 0.05f, 1f);
            Assert.That(EdgeAlpha, Is.GreaterThan(0.05f).And.LessThanOrEqualTo(0.3f));
            Assert.That(VignetteAlpha, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.6f));
            foreach (var name in new[] { "vignetteTexture", "edgeGlowTexture" })
            {
                var texture = (Texture2D)Fx.GetType().GetField(name, Any).GetValue(Fx);
                Assert.That(texture.GetPixel(texture.width / 2, texture.height / 2).a, Is.Zero);
                Assert.That(texture.GetPixel(0, texture.height / 2).a, Is.GreaterThan(0f));
            }
            var canvas = (Canvas)Fx.GetType().GetField("overlayCanvas", Any).GetValue(Fx);
            Assert.That(canvas.transform.childCount, Is.EqualTo(2));
            Assert.That(Fx.GetType().GetField("edgeColor", Any).GetValue(Fx), Is.EqualTo(Color.white));
            Assert.That(canvas.transform.Find("Tint"), Is.Null);
            Fx.GetType().GetField("fxEnabled", Any).SetValue(Fx, false);
            yield return null;
            AssertFxCleared();
            Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.True);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator RapidReplay_DoesNotRepeatTheEdgePulse()
        {
            SpawnPlayer();
            AddFx();
            var play = GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes);
            play.Invoke(null, null);
            yield return Until(() => EdgeAlpha > 0.05f, 1f);
            Assert.That(EdgeAlpha, Is.GreaterThan(0.05f));
            Call(Fx, "Stop");
            play.Invoke(null, null);
            yield return Until(() => VignetteAlpha > 0.05f, 0.5f);
            Assert.That(VignetteAlpha, Is.GreaterThan(0.05f));
            Assert.That(EdgeAlpha, Is.Zero, "1초 안의 재호출은 가장자리 빛을 반복하지 않는다");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SlowClip_StartsAtLowPitch_Recovers_AndStopsOnPause()
        {
            SpawnPlayer();
            AddBodyDeathSlow();
            AddFx();
            var clip = AudioClip.Create("SlowFxTest", 44100 * 4, 1, 44100, false);
            try
            {
                Fx.GetType().GetField("deathClip", Any).SetValue(Fx, clip);
                yield return ExpireSoul();
                yield return Until(() => (bool)Property(Fx, "IsPlaying"), 1f);
                Assert.That(SlotAudio.pitch, Is.EqualTo(0.5f).Within(0.01f));
                Fx.GetType().GetField("startedAt", Any).SetValue(Fx, Time.unscaledTime - 1.85f);
                Call(Fx, "Update");
                Assert.That(SlotAudio.pitch, Is.GreaterThan(0.7f).And.LessThan(1f));
                Call(flow, "Pause");
                AssertFxCleared();
            }
            finally { Object.DestroyImmediate(clip); }
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator BankDeathSlow_IsStretched_AndDoesNotLeakThroughRestart()
        {
            var bank = flowObject.AddComponent(GameType("SoulShift.Player.SoulSfx"));
            Call(flow, "RequestSlowMotion", 0.3f, 2f);
            Assert.That(Call(bank, "TryPlay", "death.slow", 0.6f, true), Is.True);
            var sound = bank.GetComponentsInChildren<AudioSource>().Single(v => v.clip != null && v.clip.name == "death.slow");
            Assert.That(sound.pitch, Is.EqualTo(0.5f));
            bank.GetType().GetField("deathSlowStartedAt", Any).SetValue(bank, Time.unscaledTime - 1.85f);
            Call(bank, "LateUpdate");
            Assert.That(sound.pitch, Is.GreaterThan(0.7f).And.LessThan(1f));
            Call(flow, "Pause");
            Assert.That(bank.GetComponentsInChildren<AudioSource>().Any(v => v.isPlaying && v.clip != null && v.clip.name == "death.slow"), Is.False);
            Assert.That(sound.pitch, Is.EqualTo(1f));
            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(bank.GetComponentsInChildren<AudioSource>().Any(v => v.isPlaying && v.clip != null && v.clip.name == "death.slow"), Is.False);
            Assert.That(sound.pitch, Is.EqualTo(1f));
            Assert.That((bool)Property(flow, "IsSlowMotionActive"), Is.False);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator BossSlow_FreezesMovementPossessionAndDrain_ThenResumes()
        {
            SpawnPlayer();
            AddFx();
            Assert.That(Call(State, "EnterBody", AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Warrior.asset")), Is.True);
            yield return null;
            var movement = player.GetComponent(GameType("SoulShift.Player.PlayerMovement"));
            var collapse = player.GetComponent(GameType("SoulShift.Player.CollapseSystem"));
            Call(movement, "SetStatusModifiers", 1f, new Vector2(4f, 0f));
            GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes).Invoke(null, null);
            var before = (float)Property(collapse, "Value");
            var position = player.transform.position;
            var possession = player.GetComponent(GameType("SoulShift.Player.PossessionSystem"));
            Assert.That(Call(possession, "InteractionBlocked"), Is.True);
            var attackType = GameType("SoulShift.Integration.PlayerAutoAttackController");
            var attack = player.GetComponent(attackType);
            if (attack == null) attack = player.AddComponent(attackType);
            Assert.That(Call(attack, "TryAttack"), Is.False);
            Assert.That((bool)GameType("SoulShift.Player.PlayerPauseRule").GetMethod("IsPresentationPaused").Invoke(null, null), Is.False);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That((Vector2)Property(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
            Assert.That(player.GetComponent<Rigidbody2D>().linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(Vector3.Distance(player.transform.position, position), Is.LessThan(0.02f));
            Assert.That((float)Property(collapse, "Value"), Is.EqualTo(before).Within(0.001f));
            Call(flow, "Pause");
            Call(flow, "Resume");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(Call(possession, "InteractionBlocked"), Is.False);
            Assert.That((float)Property(collapse, "Value"), Is.LessThan(before));
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator BossSlow_FreezesSoulTimer_ThenResumes()
        {
            SpawnPlayer();
            AddFx();
            yield return null;
            GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes).Invoke(null, null);
            var before = (float)Property(State, "SoulTimeRemaining");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That((float)Property(State, "SoulTimeRemaining"), Is.EqualTo(before).Within(0.001f));
            Call(flow, "Pause");
            Call(flow, "Resume");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That((float)Property(State, "SoulTimeRemaining"), Is.LessThan(before));
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator DeathDebris_ContinuesDuringSlow_WhilePlayerControlsAreLocked()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            Component debris = null;
            try
            {
                Call(flow, "RequestSlowMotion", 0.15f, 2f);
                debris = (Component)GameType("SoulShift.Player.DeathDebris").GetMethod("Spawn").Invoke(null,
                    new object[] { sprite, Vector2.zero, 0, 0, SceneManager.GetActiveScene() });
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(debris, Is.Not.Null);
                Assert.That((float)debris.GetType().GetField("age", Any).GetValue(debris), Is.GreaterThan(0f));
                Assert.That((bool)GameType("SoulShift.Player.PlayerPauseRule").GetMethod("IsPlayerControlLocked").Invoke(null, null), Is.True);
            }
            finally
            {
                if (debris != null) Object.DestroyImmediate(debris.gameObject);
                Object.DestroyImmediate(sprite);
            }
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator DeathSlow_LocksOnlyThePlayer_BossAndEnemyChecksKeepRunning()
        {
            var rule = GameType("SoulShift.Player.PlayerPauseRule");
            Call(flow, "RequestSlowMotion", 0.15f, 2f);
            yield return new WaitForSecondsRealtime(0.1f);
            // BossPatternController·BossHomingProjectile·BossEnvironmentHazardDirector는 IsGamePaused로 진행량을 0으로 만든다.
            Assert.That((bool)rule.GetMethod("IsGamePaused").Invoke(null, null), Is.False, "슬로우 중 보스·투사체는 멈추면 안 된다");
            Assert.That((bool)rule.GetMethod("IsPlayerControlLocked").Invoke(null, null), Is.True);
            Call(flow, "Pause");
            Assert.That((bool)rule.GetMethod("IsGamePaused").Invoke(null, null), Is.True, "실제 일시정지는 계속 멈춘다");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SoulExpiry_ScattersWithoutShrinking_AndClearsOnRestart()
        {
            SpawnPlayer();
            AddFx();
            var scatter = player.GetComponent(GameType("SoulShift.Player.SoulDeathScatter"));
            scatter.GetType().GetField("grid", Any).SetValue(scatter, 100);
            yield return ExpireSoul();
            var pieces = (SpriteRenderer[])scatter.GetType().GetField("pieces", Any).GetValue(scatter);
            Assert.That(pieces.Length, Is.EqualTo(64), "조각 수는 최대 8×8");
            var fragment = pieces[27];
            var position = fragment.transform.position;
            var scale = fragment.transform.localScale;
            Assert.That(player.GetComponent<SpriteRenderer>().forceRenderingOff, Is.True);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(Vector3.Distance(fragment.transform.position, position), Is.GreaterThan(0.05f));
            Assert.That(fragment.transform.localScale, Is.EqualTo(scale), "소멸 동안 크기를 줄이지 않는다");
            Assert.That(fragment.color.a, Is.GreaterThan(0f).And.LessThan(1f));
            Call(flow, "Pause");
            Assert.That(player.GetComponent<SpriteRenderer>().forceRenderingOff, Is.False);
            Assert.That(scatter.GetType().GetField("root", Any).GetValue(scatter), Is.Null);
            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(player.GetComponent<SpriteRenderer>().forceRenderingOff, Is.False);
            Assert.That(scatter.GetType().GetField("root", Any).GetValue(scatter), Is.Null);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator BossKill_DoesNotScatterTheLivingSoul()
        {
            SpawnPlayer();
            AddFx();
            GameType("SoulShift.Player.BossKillSlow").GetMethod("Play", Type.EmptyTypes).Invoke(null, null);
            yield return new WaitForSecondsRealtime(0.3f);
            var scatter = player.GetComponent(GameType("SoulShift.Player.SoulDeathScatter"));
            Assert.That(scatter.GetType().GetField("root", Any).GetValue(scatter), Is.Null);
            Assert.That(player.GetComponent<SpriteRenderer>().forceRenderingOff, Is.False);
        }

        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner);

        private static object Call(object owner, string name, params object[] args)
        {
            var method = owner.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length);
            return method.Invoke(owner, args);
        }
    }
}
#endif
