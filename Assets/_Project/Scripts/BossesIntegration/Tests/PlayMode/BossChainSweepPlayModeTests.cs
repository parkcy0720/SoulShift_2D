#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 철쇄 집행관 사슬 회전(#351, 제안, 팀 합의 대기)을 실제 Boss_Mid1·Player 프리팹으로 확인한다.
    /// 기본 배치: 보스는 원점, 사슬은 플레이어 반대편(180도)에서 시계 방향으로 출발해 플레이어(+X, 0도)를 반 바퀴 뒤에 지난다.
    /// 시간은 짧게 줄인 값(쿨다운·예고·회전 속도)으로 돌리고, 반경·피해는 코드 기본값(임시, TBD)을 쓴다.
    /// </summary>
    public sealed class BossChainSweepPlayModeTests : ExecutionerPatternTestBase
    {
        private const string Module = "BossChainSweepPattern";

        [UnityTest]
        public IEnumerator ChainTexture_KeepsLinkAspectInBakedUvs_AfterWidthChanges()
        {
            var type = FindType("SoulShift.Integration.BossChainVisual");
            var visual = (Component)type.GetMethod("Create").Invoke(null,
                new object[] { UnityEngine.SceneManagement.SceneManager.GetActiveScene(), 0.6f, 20 });
            spawned.Add(visual.gameObject);
            type.GetMethod("SetEndpoints").Invoke(visual, new object[] { Vector2.zero, Vector2.right * 5f });
            var line = visual.GetComponent<LineRenderer>();
            var texture = line.sharedMaterial.mainTexture;
            Assert.That(texture, Is.Not.Null, "실제 사슬 이미지를 사용한다");
            Assert.That(texture.width, Is.EqualTo(28));
            Assert.That(texture.height, Is.EqualTo(8));
            var cameraObject = new GameObject("ChainUvTestCamera", typeof(Camera));
            spawned.Add(cameraObject);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.enabled = false;
            var mesh = new Mesh();
            try
            {
                yield return null;
                line.BakeMesh(mesh, camera, true);
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                Assert.That(mesh.uv.Max(uv => uv.x) - mesh.uv.Min(uv => uv.x),
                    Is.EqualTo(2f).Within(0.001f), "끝 고리가 잘리지 않도록 정수 타일 2쌍");

                type.GetMethod("SetWidth").Invoke(visual, new object[] { 0.3f });
                yield return null;
                mesh.Clear();
                line.BakeMesh(mesh, camera, true);
                Assert.That(mesh.uv.Max(uv => uv.x) - mesh.uv.Min(uv => uv.x),
                    Is.EqualTo(4f).Within(0.001f), "굵기 변경 뒤에도 갈고리 연결부까지 완전한 정수 타일");
            }
            finally
            {
                Object.Destroy(mesh);
            }
        }

        private Boss SpawnSweepBoss(Vector2 position, Transform target, float telegraph = 0.4f, float degreesPerSecond = 360f,
            float totalDegrees = 720f, float hitInterval = 0.5f, Action<Boss> configure = null, bool isolate = true)
        {
            var boss = SpawnBoss(position, target, new[] { BossPatternKind.ChainSweep }, Module, 0.2f, isolate);
            // 기존 기하·피해 회귀는 원래 시험 반경을 명시한다. v2 프리팹 기본값은 별도 시험한다.
            Set(boss.Module, "artRangeScale", 1f);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "degreesPerSecond", degreesPerSecond);
            Set(boss.Module, "totalDegrees", totalDegrees);
            Set(boss.Module, "hitIntervalSeconds", hitInterval);
            configure?.Invoke(boss);
            Rebind(boss);
            return boss;
        }

        private static int Hits(Boss boss) => (int)Get(boss.Module, "HitCount");

        private static float Angle(Boss boss) => (float)Get(boss.Module, "CurrentAngle");

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

        private static void StopWhenFinished(Boss boss)
        {
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
        }

        // ---- 예고 → 회전 → 종료 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_ShowsRangeAndChainWhileTelegraphing_WithoutDamage_ThenSweepsAndEndsOnce()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.5f);
            StopWhenFinished(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "범위 예고");
            Assert.That(HasChainVisual(), Is.True, "예고 중에 사슬 시작 위치가 보인다");
            Assert.That(Step(boss), Is.EqualTo("Idle"), "예고 중에는 회전하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(Angle(boss), Is.EqualTo(180f).Within(0.01f), "플레이어(0도) 반대편에서 출발한다");

            yield return WaitUntil(() => Step(boss) == "Sweeping", 2f, "회전 시작");
            Assert.That(HasChainVisual(), Is.True);
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "회전 종료");

            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.ChainSweep }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.ChainSweep }));
            Assert.That(HasChainVisual(), Is.False, "끝나면 사슬이 남지 않는다");
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 범위 표시가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_ChainRotatesClockwise_AndStopsAtTheTotalAngle()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.1f, degreesPerSecond: 180f, totalDegrees: 360f);
            var angles = new System.Collections.Generic.List<float>();
            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (Step(boss) == "Sweeping") angles.Add(Angle(boss));
                yield return null;
            }

            StopTicking(boss);
            Assert.That(angles.Count, Is.GreaterThan(5));
            for (int i = 1; i < angles.Count; i++) Assert.That(angles[i], Is.LessThanOrEqualTo(angles[i - 1] + 0.001f), "시계 방향이라 각도가 줄어든다");
            Assert.That(angles.Min(), Is.GreaterThanOrEqualTo(180f - 360f - 0.01f), "총 각도(360도)를 넘어 돌지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_HitsThePlayerOncePerPass_WithTheHitInterval()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            // 360도/초로 두 바퀴: 플레이어 위치(0도)를 약 0.5초, 1.5초에 지난다.
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.3f, degreesPerSecond: 360f, totalDegrees: 720f, hitInterval: 0.5f);
            StopWhenFinished(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");

            Assert.That(Hits(boss), Is.EqualTo(2), "한 바퀴에 한 번씩, 두 바퀴에 두 번");
            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(0.8f) * 2f).Within(0.01f), "맞을 때마다 공격력 × 0.8");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_Damage_CarriesTheBossAsAttacker()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var sources = CaptureDamageSources();
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.3f, degreesPerSecond: 360f, totalDegrees: 720f, hitInterval: 0.5f);
            StopWhenFinished(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");

            Assert.That(sources.Count, Is.GreaterThan(0));
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_HitInterval_PreventsRepeatedDamage_WhenTheChainKeepsOverlapping()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            // 매우 느린 회전: 사슬이 약 1초 동안 플레이어 위에 걸쳐 있다. 간격 0.4초면 그동안 최대 3번만 맞는다.
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f, degreesPerSecond: 30f, totalDegrees: 200f, hitInterval: 0.4f,
                configure: b => Set(b.Module, "startOffsetDegrees", 20f));
            StopWhenFinished(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 10f, "회전 종료");

            Assert.That(Hits(boss), Is.InRange(1, 4), "겹쳐 있어도 프레임마다 맞지 않는다(간격 적용)");
            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(0.8f) * Hits(boss)).Within(0.01f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_PlayerOutsideTheRange_TakesNothing()
        {
            CreatePlayer(new Vector2(9f, 0f));
            float before = PlayerHp();
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f);
            StopWhenFinished(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");

            Assert.That(Hits(boss), Is.Zero);
            Assert.That(PlayerHp(), Is.EqualTo(before), "사슬 길이 밖이면 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_SoulForm_TakesNoDamage_ButChainStillSweeps()
        {
            CreatePlayer(new Vector2(3f, 0f), asBody: false);
            float before = PlayerHp();
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f);
            StopWhenFinished(boss);

            yield return WaitUntil(() => Step(boss) == "Sweeping", 2f, "회전 시작");
            Assert.That(HasChainVisual(), Is.True, "영혼에게도 사슬은 그대로 돈다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");

            Assert.That(Hits(boss), Is.Zero);
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_InvincibleThenVulnerable_IsHitOnTheNextPass_NotBefore()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            // 두 바퀴(2초): 사슬은 약 0.5초, 1.5초에 플레이어를 지난다. 첫 지남 동안만 무적(빙의 직후 무적을 흉내).
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.3f, degreesPerSecond: 360f, totalDegrees: 720f);
            StopWhenFinished(boss);
            var state = PlayerState();

            yield return WaitUntil(() => Step(boss) == "Sweeping", 2f, "회전 시작");
            Set(state, "invincibleRemaining", 1.0f);
            yield return new WaitForSeconds(0.75f);
            Assert.That(Hits(boss), Is.Zero, "무적인 동안 지나간 판정은 피해가 없다");
            Assert.That(PlayerHp(), Is.EqualTo(before));

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");
            Assert.That(Hits(boss), Is.EqualTo(1), "무적이 끝난 뒤 다음에 닿는 틱부터 맞는다(조사 문서 Q6 추천)");
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_Pause_FreezesTheChain_ThenResumes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f, degreesPerSecond: 180f, totalDegrees: 360f);

            yield return WaitUntil(() => Step(boss) == "Sweeping" && Angle(boss) < 150f, 3f, "회전 진행");
            Time.timeScale = 0f;
            yield return null;
            var frozen = Angle(boss);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.That(Angle(boss), Is.EqualTo(frozen).Within(0.01f), "정지 중에는 사슬이 돌지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(boss.Started.Count, Is.EqualTo(1), "정지·재개로 패턴이 다시 시작되지 않는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_Death_RemovesChainAndRange_AndStopsHitting()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f, degreesPerSecond: 90f, totalDegrees: 720f);

            yield return WaitUntil(() => Step(boss) == "Sweeping", 3f, "회전 시작");
            Assert.That(HasChainVisual(), Is.True);
            float hpAtDeath = PlayerHp();
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasChainVisual(), Is.False, "사망 시 사슬 제거");
            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 범위 표시 제거");
            yield return new WaitForSeconds(2f);
            Assert.That(PlayerHp(), Is.EqualTo(hpAtDeath), "죽은 보스의 사슬은 더 이상 피해를 주지 않는다");
            Assert.That(boss.Finished, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_GameOver_And_RunReset_RemoveChain_AndRestartCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f, degreesPerSecond: 60f, totalDegrees: 720f);
            yield return WaitUntil(() => Step(boss) == "Sweeping", 3f, "회전 시작");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasChainVisual(), Is.False, "게임 오버에서 사슬이 지워진다");
            Assert.That(HasPatternTelegraph(), Is.False);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(boss.Object.GetComponent<Rigidbody2D>().linearVelocity.magnitude, Is.LessThan(3f));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(HasChainVisual(), Is.False);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        // ---- 보스 몸체·기본 공격과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Sweep_BossStaysInPlace_AndBrainResumesAfter_WithBasicAttacksEnabled()
        {
            CreatePlayer(new Vector2(8f, 0f));
            var boss = SpawnSweepBoss(Vector2.zero, player.transform, telegraph: 0.2f, isolate: false);
            var brain = boss.Lifecycle.Brain;
            StopWhenFinished(boss);

            yield return WaitUntil(() => Step(boss) == "Sweeping", 3f, "회전 시작");
            var start = boss.Object.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.That(brain.enabled, Is.False, "패턴 중에는 추적이 꺼진다");
            Assert.That(Vector2.Distance(boss.Object.transform.position, start), Is.LessThan(0.05f), "사슬이 도는 동안 보스는 제자리에 있다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "회전 종료");
            Assert.That(brain.enabled, Is.True, "끝나면 기본 행동이 다시 켜진다");
        }

        [Test]
        public void ChainVisual_IsAStandaloneReusableComponent_CreateMoveAndDispose()
        {
            var type = FindType("SoulShift.Integration.BossChainVisual");
            var visual = (Component)type.GetMethod("Create").Invoke(null, new object[] { default(UnityEngine.SceneManagement.Scene), 0.3f, 20 });
            spawned.Add(visual.gameObject);

            type.GetMethod("SetEndpoints").Invoke(visual, new object[] { new Vector2(1f, 2f), new Vector2(4f, 6f) });
            var line = visual.GetComponent<LineRenderer>();

            Assert.That(line.GetPosition(0), Is.EqualTo(new Vector3(1f, 2f, 0f)));
            Assert.That(type.GetProperty("To").GetValue(visual), Is.EqualTo(new Vector2(4f, 6f)), "공격 끝점 유지");
            Assert.That(Vector3.Distance(line.GetPosition(1), new Vector3(4f, 6f, 0f)),
                Is.EqualTo(.3f * 3f * .84f).Within(.001f), "사슬 몸통은 갈고리 연결 고리에서 끝남");
            Assert.That(type.GetProperty("IsVisible").GetValue(visual), Is.EqualTo(true));
            type.GetMethod("SetVisible").Invoke(visual, new object[] { false });
            Assert.That(type.GetProperty("IsVisible").GetValue(visual), Is.EqualTo(false));

            type.GetMethod("Dispose").Invoke(null, new object[] { visual });
            Assert.That(visual.gameObject.activeSelf, Is.False, "지우면 같은 프레임에 바로 꺼진다");
            Assert.That(() => type.GetMethod("Dispose").Invoke(null, new object[] { null }), Throws.Nothing, "null은 무시한다");
        }
    }
}
#endif
