#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 철쇄 집행관 도약 착지(#554, AD-BS03)를 실제 Boss_Mid1·Player 프리팹으로 확인한다.
    /// 시간은 코드 기본값(준비 0.4 → 공중 0.8 → 회복 0.5, 임시 TBD)을 쓰고, 반경 2·피해 20은 기본값 그대로 본다.
    /// </summary>
    public sealed class BossLeapLandingPlayModeTests : ExecutionerPatternTestBase
    {
        private const string Module = "BossLeapLandingPattern";

        private Boss SpawnLeapBoss(Vector2 position, Transform target, BossPatternKind[] order = null, bool isolate = true, Action<Boss> configure = null)
        {
            var boss = SpawnBoss(position, target, order ?? new[] { BossPatternKind.LeapLanding }, Module, 0.2f, isolate);
            configure?.Invoke(boss);
            Rebind(boss);
            return boss;
        }

        private static void StopAfterFinish(Boss boss)
        {
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
        }

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();
        private static Vector2 Landing(Boss boss) => (Vector2)Get(boss.Module, "LandingPosition");
        private static bool Invulnerable(Boss boss) => boss.Lifecycle.Health.IsInvulnerable;
        private static int Lands(Boss boss) => (int)Get(boss.Module, "LandCount");
        private static bool LastHit(Boss boss) => (bool)Get(boss.Module, "LastLandingHit");
        private static bool MarkerShown(Boss boss) => (bool)Get(boss.Module, "HasMarker");

        private static bool BodyCollidersEnabled(Boss boss) =>
            boss.Object.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).All(c => c.enabled);

        private void AddBounds(Rect world, Rect playable)
        {
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { world, playable });
        }

        private GameObject AddBlockingBox(Vector2 center, Vector2 size)
        {
            var go = new GameObject("TestBlockingProp") { layer = LayerMask.NameToLayer("Obstacle") };
            go.transform.position = center;
            go.AddComponent<BoxCollider2D>().size = size;
            spawned.Add(go);
            return go;
        }

        private static void AssertNear(Vector2 actual, Vector2 expected, string message, float tolerance = 0.05f)
        {
            Assert.That(Vector2.Distance(actual, expected), Is.LessThan(tolerance), message + $" (실제 {actual}, 기대 {expected})");
        }

        // ---- 구조 ----

        [Test]
        public void Mid1Prefab_HasLeapModule_AtTheEndOfTheOrder_ExistingOrderUnchanged()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, Module), Is.Not.Null);
            var order = OrderOf(prefab);
            Assert.That(order.Last(), Is.EqualTo(BossPatternKind.LeapLanding), "순서 끝에 추가");
            Assert.That(order.Count(k => k == BossPatternKind.LeapLanding), Is.EqualTo(1));
            Assert.That(order.Take(5).ToArray(), Is.EqualTo(new[]
            {
                BossPatternKind.GroundSlam, BossPatternKind.ChainSweep, BossPatternKind.ChainPull, BossPatternKind.ChainFence, BossPatternKind.ChainMarch
            }), "기존 순서는 그대로");
        }

        [Test]
        public void LeapModule_IsOnlyOnMid1()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), Module), Is.Null, path);
            }
        }

        [Test]
        public void SetupIsIdempotent_RunningTwiceKeepsOneModuleAndOneOrderEntry()
        {
            var type = FindType("SoulShift.IntegrationEditor.BossLeapLandingPrefabSetup");
            var orderBefore = OrderOf(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));
            type.GetMethod("Setup").Invoke(null, null);
            type.GetMethod("Setup").Invoke(null, null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == Module), Is.EqualTo(1));
            Assert.That(OrderOf(prefab), Is.EqualTo(orderBefore));
        }

        [Test]
        public void ModuleKindAndTiming_AreLeapLanding205_WithApprovedValues()
        {
            var module = Find(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), Module);
            var timing = (BossPatternTiming)Get(module, "Timing");
            Assert.That(Get(module, "Kind").ToString(), Is.EqualTo("LeapLanding"));
            Assert.That(timing.TelegraphSeconds, Is.EqualTo(0.4f).Within(0.001f), "준비 0.4초");
            Assert.That(timing.ActiveSeconds, Is.GreaterThanOrEqualTo(1.3f), "공중 0.8 + 회복 0.5");
            Assert.That((float)Get(module, "airSeconds"), Is.EqualTo(0.8f));
            Assert.That((float)Get(module, "recoverySeconds"), Is.EqualTo(0.5f));
            Assert.That((float)Get(module, "landingRadius"), Is.EqualTo(2f));
            Assert.That((float)Get(module, "landingDamage"), Is.EqualTo(20f));
        }

        // ---- 목표 고정 · 단계 시간 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_TargetIsFixedAtLeapStart_AndIgnoresLaterPlayerMovement_MarkerStays()
        {
            CreatePlayer(new Vector2(6f, 2f));
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "도약 시작");
            AssertNear(Landing(boss), new Vector2(6f, 2f), "도약 시작 때 플레이어 위치");
            Assert.That(MarkerShown(boss), Is.True, "착지 지점 표시");
            var marker = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy).transform.position;
            AssertNear(marker, new Vector2(6f, 2f), "표시 위치 = 착지 지점");

            MovePlayer(new Vector2(-8f, -5f));
            yield return WaitUntil(() => Lands(boss) == 1, 3f, "착지");
            AssertNear(Landing(boss), new Vector2(6f, 2f), "이후 플레이어가 움직여도 불변");
            AssertNear(boss.Object.transform.position, new Vector2(6f, 2f), "보스는 확정 지점에 착지");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_TargetIsNotFixedDuringPrepare_ButAtTheMomentTheLeapStarts()
        {
            CreatePlayer(new Vector2(6f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => boss.Started.Count == 1, 3f, "준비 시작");
            Assert.That(MarkerShown(boss), Is.False, "준비 중에는 착지 표시가 없다");
            MovePlayer(new Vector2(-6f, 3f)); // 준비 중에 움직임 → 도약 시작 때의 위치가 기준
            yield return WaitUntil(() => Step(boss) == "Air", 3f, "도약 시작");
            AssertNear(Landing(boss), new Vector2(-6f, 3f), "도약 시작 시점의 플레이어 위치");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_PhaseTimes_PrepareZeroPointFour_AirZeroPointEight_RecoveryZeroPointFive()
        {
            CreatePlayer(new Vector2(40f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            float tTelegraph = -1f, tAir = -1f, tLand = -1f, tFinish = -1f;
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(_ => tTelegraph = Time.time));
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(_ => tAir = Time.time));
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(_ => { tFinish = Time.time; StopTicking(boss); }));

            float end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0)
            {
                yield return null;
                if (tLand < 0f && Lands(boss) == 1) tLand = Time.time;
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: 종료");
            }

            Assert.That(tAir - tTelegraph, Is.EqualTo(0.4f).Within(0.12f), "준비 0.4");
            Assert.That(tLand - tAir, Is.EqualTo(0.8f).Within(0.12f), "공중 0.8");
            Assert.That(tFinish - tLand, Is.EqualTo(0.5f).Within(0.12f), "회복 0.5");
        }

        // ---- 공중 무적 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_IsInvulnerableInTheAir_ThenTakesDamageAfterLanding()
        {
            CreatePlayer(new Vector2(40f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            float full = boss.Lifecycle.Health.CurrentHealth;

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            Assert.That(Invulnerable(boss), Is.True);
            boss.Lifecycle.ApplyDamage(50f);
            Assert.That(boss.Lifecycle.Health.CurrentHealth, Is.EqualTo(full), "공중에서는 피해 무시");
            Assert.That(BodyCollidersEnabled(boss), Is.False, "공중에서는 충돌체 꺼짐");

            yield return WaitUntil(() => Lands(boss) == 1, 3f, "착지");
            Assert.That(Invulnerable(boss), Is.False, "착지하면 무적 해제");
            Assert.That(BodyCollidersEnabled(boss), Is.True);
            Assert.That(boss.Lifecycle.ApplyDamage(50f), Is.True);
            Assert.That(boss.Lifecycle.Health.CurrentHealth, Is.EqualTo(full - 50f).Within(0.01f), "착지 후에는 피해를 받는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_RestoresPreviousInvulnerability_NotForceOff()
        {
            CreatePlayer(new Vector2(40f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            boss.Lifecycle.Health.IsInvulnerable = true; // 다른 곳(연출)이 켜 둔 무적
            yield return WaitUntil(() => Lands(boss) == 1, 4f, "착지");
            Assert.That(Invulnerable(boss), Is.True, "이전 값(켜져 있던 무적)으로 복원");
            StopTicking(boss);
        }

        // ---- 착지 피해 20 / 반경 2 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_PlayerInsideRadius_TakesTwenty_NoStun_BossIsAttacker()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var sources = CaptureDamageSources();
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            MovePlayer(new Vector2(7.5f, 0f)); // 목표(6,0)에서 1.5 떨어져 있어도 반경 2 안
            yield return WaitUntil(() => Lands(boss) == 1, 3f, "착지");

            Assert.That(before - PlayerHp(), Is.EqualTo(20f).Within(0.01f));
            Assert.That(LastHit(boss), Is.True);
            Assert.That(PlayerStunned(), Is.False, "추가 상태이상 없음");
            Assert.That(sources, Has.Count.EqualTo(1));
            Assert.That(sources[0], Is.SameAs(boss.Object));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_PlayerOutsideRadius_TakesNothing()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            MovePlayer(new Vector2(8.5f, 0f)); // 반경 2 밖
            yield return WaitUntil(() => Lands(boss) == 1, 3f, "착지");

            Assert.That(PlayerHp(), Is.EqualTo(before));
            Assert.That(LastHit(boss), Is.False);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_DamageHappensOncePerLeap_NotAgainDuringRecovery()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
            Assert.That(before - PlayerHp(), Is.EqualTo(20f).Within(0.01f), "한 번만");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_SoulForm_TakesNoDamage_ButPatternRunsNormally()
        {
            CreatePlayer(new Vector2(6f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
            Assert.That(Lands(boss), Is.EqualTo(1));
            Assert.That(LastHit(boss), Is.False, "영혼은 TakeDamage가 걸러 피해 없음");
        }

        // ---- 막는 소품 · 맵 경계 보정 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_OnBlockingProp_IsCorrectedToNearestFreeSpot_OutsideTheProp()
        {
            CreatePlayer(new Vector2(8f, 0f));
            AddBlockingBox(new Vector2(8f, 0f), new Vector2(3f, 3f));
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            var landing = Landing(boss);
            Assert.That((bool)Get(boss.Module, "LandingCorrected"), Is.True);
            Assert.That(Mathf.Max(Mathf.Abs(landing.x - 8f), Mathf.Abs(landing.y)), Is.GreaterThan(1.5f), "소품(반폭 1.5) 밖으로 보정");
            Assert.That(Vector2.Distance(landing, new Vector2(8f, 0f)), Is.LessThan(5f), "가까운 빈 자리");

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
            var finalPos = (Vector2)boss.Object.transform.position;
            Assert.That(Mathf.Max(Mathf.Abs(finalPos.x - 8f), Mathf.Abs(finalPos.y)), Is.GreaterThan(1.5f), "착지한 자리도 소품 밖");
            Assert.That(Vector2.Distance(finalPos, landing), Is.LessThan(1f), "보정된 자리 근처에 착지(플레이어와 물리 접촉으로 조금 밀릴 수 있음)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Landing_OutsidePlayableArea_IsPulledInside()
        {
            AddBounds(new Rect(-20f, -20f, 40f, 40f), new Rect(-10f, -10f, 20f, 20f));
            CreatePlayer(new Vector2(30f, 0f)); // 영역 밖
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);

            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            Assert.That(Landing(boss).x, Is.LessThanOrEqualTo(10f), "PlayableArea 안으로 제한");
            Assert.That((bool)Get(boss.Module, "LandingCorrected"), Is.True);
            StopTicking(boss);
        }

        // ---- 정지 · 사망 · 새 판 · 비활성 정리 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesTheLeap_ThenResumes()
        {
            CreatePlayer(new Vector2(40f, 0f), asBody: false);
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(Lands(boss), Is.Zero, "정지 중에는 시간이 흐르지 않는다");
            Assert.That(Invulnerable(boss), Is.True);
            Time.timeScale = 1f;
            yield return WaitUntil(() => Lands(boss) == 1, 3f, "재개 후 착지");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_InTheAir_ClearsInvulnerabilityAndMarker_AndNeverLands()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");
            boss.Lifecycle.Health.IsInvulnerable = false; // 사망 정리만 확인하려고 무적을 풀고 치명 피해를 준다
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(boss.Lifecycle.Health.IsAlive, Is.False);
            Assert.That(Invulnerable(boss), Is.False, "무적 잔류 없음");
            Assert.That(MarkerShown(boss), Is.False);
            Assert.That(HasPatternTelegraph(), Is.False, "예고 오브젝트 잔류 없음");
            yield return new WaitForSeconds(1.2f);
            Assert.That(Lands(boss), Is.Zero, "죽은 보스는 착지하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RunReset_InTheAir_CancelsPattern_NoInvulnerabilityOrMarkerLeft()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Invulnerable(boss), Is.False, "게임 오버에서 무적 해제");
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버에서 표시 제거");
            Assert.That(BodyCollidersEnabled(boss), Is.True);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Disabling_TheBoss_InTheAir_CleansEverything()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnLeapBoss(Vector2.zero, player.transform);
            yield return WaitUntil(() => Step(boss) == "Air", 3f, "공중");

            boss.Object.SetActive(false);
            yield return null;
            Assert.That(boss.Lifecycle.Health.IsInvulnerable, Is.False, "비활성 때 무적 해제");
            Assert.That(HasPatternTelegraph(), Is.False, "비활성 때 표시 제거");
            Assert.That(BodyCollidersEnabled(boss), Is.True);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Leap_JoinsTheSchedulerOrder_ExistingPatternsKeepOrder()
        {
            CreatePlayer(new Vector2(40f, 0f), asBody: false);
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.GroundSlam, BossPatternKind.LeapLanding }, "BossGroundSlamPattern", 0.1f);
            Set(boss.Module, "telegraphSeconds", 0.2f);
            Set(boss.Module, "recoverySeconds", 0.2f);
            Rebind(boss);
            yield return WaitUntil(() => boss.Finished.Count >= 3, 8f, "세 패턴 진행");
            StopTicking(boss);
            Assert.That(boss.Finished.Take(3).ToArray(), Is.EqualTo(new[] { BossPatternKind.GroundSlam, BossPatternKind.LeapLanding, BossPatternKind.GroundSlam }));
        }
    }
}
#endif
