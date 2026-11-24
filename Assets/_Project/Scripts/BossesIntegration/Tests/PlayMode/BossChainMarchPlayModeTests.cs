#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 철쇄 집행관 철쇄 진군(제안, 팀 합의 대기)을 실제 Boss_Mid1·Player 프리팹으로 확인한다.
    /// 시간은 짧게 줄인 값(쿨다운·예고·간격·후딜)으로 돌리고, 반경·개수·경로·피해 배율은 코드 기본값(임시, TBD)을 쓴다.
    /// 기본값 기준 충격 중심(보스가 원점, 플레이어가 +X): 1.5, 3.125, 4.75, 6.375, 8.0 / 반경 1.0.
    /// </summary>
    public sealed class BossChainMarchPlayModeTests : ExecutionerPatternTestBase
    {
        private const string Module = "BossChainMarchPattern";
        private static readonly Vector2 OnImpact2 = new Vector2(4.75f, 0f);

        private Boss SpawnMarchBoss(Vector2 position, Transform target, float telegraph = 0.3f, float interval = 0.15f, float recovery = 0.2f,
            BossPatternKind[] order = null, bool isolate = true, Action<Boss> configure = null)
        {
            var boss = SpawnBoss(position, target, order ?? new[] { BossPatternKind.ChainMarch }, Module, 0.2f, isolate);
            // 기존 기하·피해 회귀는 원래 시험 반경을 명시한다. v2 프리팹 기본값은 별도 시험한다.
            Set(boss.Module, "artRangeScale", 1f);
            Set(boss.Module, "showImpactCircles", true);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "intervalSeconds", interval);
            Set(boss.Module, "recoverySeconds", recovery);
            configure?.Invoke(boss);
            Rebind(boss);
            return boss;
        }

        private void StopAfterFinish(Boss boss)
        {
            // 컨트롤러를 끄면 모듈이 Cancel로 기록을 지우므로, 끄기 전에 이번 패턴의 기록을 떠 둔다.
            Action<BossPatternKind> stop = _ =>
            {
                snapshots[boss] = (new List<int>((List<int>)Get(boss.Module, "FiredOrder")), (int)Get(boss.Module, "HitCount"));
                StopTicking(boss);
            };
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
        }

        private readonly Dictionary<Boss, (List<int> order, int hits)> snapshots = new Dictionary<Boss, (List<int>, int)>();

        private int Fired(Boss boss) => FiredOrder(boss).Count;

        private int Hits(Boss boss) => snapshots.TryGetValue(boss, out var s) ? s.hits : (int)Get(boss.Module, "HitCount");

        private List<int> FiredOrder(Boss boss) =>
            snapshots.TryGetValue(boss, out var s) ? s.order : new List<int>((List<int>)Get(boss.Module, "FiredOrder"));

        private static List<Vector2> Centers(Boss boss) => new List<Vector2>((IReadOnlyList<Vector2>)Get(boss.Module, "Centers"));

        private static int Extras(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private void AddBounds(Rect world, Rect playable)
        {
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { world, playable });
        }

        // ---- 구조 ----

        [Test]
        public void Mid1Prefab_HasMarchModule_AtTheEndOfTheOrder_ExistingOrderUnchanged()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, Module), Is.Not.Null);
            var order = OrderOf(prefab);
            Assert.That(order.Take(4).ToArray(), Is.EqualTo(new[]
                { BossPatternKind.GroundSlam, BossPatternKind.ChainSweep, BossPatternKind.ChainPull, BossPatternKind.ChainFence }), "기존 순서는 그대로");
            // 이후 추가된 도약 착지(#554)가 끝에 붙으므로, 행진은 그 바로 앞(기존 패턴 뒤)에 있어야 한다.
            Assert.That(order.Last(), Is.EqualTo(BossPatternKind.LeapLanding), "도약 착지(#554)는 끝에 추가");
            Assert.That(order[order.Length - 2], Is.EqualTo(BossPatternKind.ChainMarch), "행진은 기존 패턴 뒤에 추가");
            Assert.That(order.Count(k => k == BossPatternKind.ChainMarch), Is.EqualTo(1));
        }

        [Test]
        public void MarchModule_IsOnlyOnMid1()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(Find(prefab, Module), Is.Null, path);
            }
        }

        [Test]
        public void SetupIsIdempotent_RunningTwiceKeepsOneModuleAndOneOrderEntry()
        {
            var type = FindType("SoulShift.IntegrationEditor.BossChainMarchPrefabSetup");
            var orderBefore = OrderOf(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));

            type.GetMethod("Setup").Invoke(null, null);
            type.GetMethod("Setup").Invoke(null, null);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == Module), Is.EqualTo(1));
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossPatternController"), Is.EqualTo(1));
            Assert.That(OrderOf(prefab), Is.EqualTo(orderBefore));
        }

        [Test]
        public void ModuleKindAndTiming_AreChainMarch204_WithTemporaryValues()
        {
            var module = Find(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), Module);
            var timing = (BossPatternTiming)Get(module, "Timing");
            Assert.That(Get(module, "Kind").ToString(), Is.EqualTo("ChainMarch"));
            Assert.That(timing.Kind, Is.EqualTo(BossPatternKind.ChainMarch));
            Assert.That(timing.TelegraphSeconds, Is.EqualTo(0.9f).Within(0.001f), "예고 0.9초(임시)");
            Assert.That(timing.ActiveSeconds, Is.GreaterThanOrEqualTo(5 * 0.25f), "실행 시간은 충격 구간보다 짧지 않다");
            Assert.That((int)Get(module, "impactCount"), Is.EqualTo(5));
            Assert.That((float)Get(module, "impactRadius"), Is.EqualTo(1f));
            Assert.That((float)Get(module, "intervalSeconds"), Is.EqualTo(0.25f));
            Assert.That((float)Get(module, "maxPathLength"), Is.EqualTo(8f));
            Assert.That((float)Get(module, "damageMultiplier"), Is.EqualTo(0.8f));
        }

        // ---- 예고 → 충격 5회 순서대로 → 종료 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator March_TelegraphsThePath_ThenImpactsFireNearestFirstInOrder_ThenEnds()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(Fired(boss), Is.Zero);
            Assert.That(PatternTelegraphCount(), Is.EqualTo(1 + 5), "경로 띠 1개 + 충격 자리 원 5개");
            var centers = Centers(boss);
            Assert.That(centers.Count, Is.EqualTo(5));
            for (int i = 1; i < centers.Count; i++) Assert.That(centers[i].x, Is.GreaterThan(centers[i - 1].x), "보스에서 가까운 곳부터");

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "진군 종료");

            Assert.That(FiredOrder(boss), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }), "충격은 보스 쪽부터 순서대로 한 번씩");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.ChainMarch }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.ChainMarch }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고·충격 표시가 남지 않는다");
            Assert.That(Extras(boss), Is.Zero);
            Assert.That(Get(boss.Module, "Step").ToString(), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_ImpactsAreSpacedByTheInterval_NotAllAtOnce()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, interval: 0.3f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => Fired(boss) >= 1, 3f, "첫 충격");
            Assert.That(Fired(boss), Is.EqualTo(1), "첫 충격 직후 나머지는 아직 터지지 않았다");
            float start = Time.time;
            yield return WaitUntil(() => Fired(boss) >= 3, 3f, "세 번째 충격");
            Assert.That(Time.time - start, Is.GreaterThan(0.45f), "두 번의 간격(0.3초씩)만큼 걸린다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
        }

        // ---- 피해 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator March_PlayerOnOneImpact_TakesThatImpactOnce_NoStun_BossIsAttacker()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var sources = CaptureDamageSources();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "진군 종료");

            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(0.8f)).Within(0.01f), "충격 하나의 피해(공격력 × 0.8) 한 번");
            Assert.That(Hits(boss), Is.EqualTo(1));
            Assert.That(sources.Count, Is.EqualTo(1));
            Assert.That(sources[0], Is.EqualTo(boss.Object), "피해의 공격자는 보스다");
            Assert.That(PlayerStunned(), Is.False, "기절은 주지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_PlayerBesideThePath_TakesNothing()
        {
            // 예고 시작 때 방향이 +X로 고정된 뒤 플레이어가 경로 옆으로 빠진다.
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.5f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            MovePlayer(new Vector2(4.75f, 3f));
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "진군 종료");

            Assert.That(Fired(boss), Is.EqualTo(5));
            Assert.That(PlayerHp(), Is.EqualTo(before), "경로 옆에 있으면 피해가 없다");
            Assert.That(Hits(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_PlayerWhoLeavesBeforeItsImpact_TakesNothing_AndEarlierImpactsDoNotRepeat()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.4f, interval: 0.3f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            MovePlayer(new Vector2(4.75f, 4f));
            // 충격 2번(4.75)이 터지기 전에는 옆에 있고, 터진 뒤에 같은 자리로 돌아와도 이미 지나간 충격은 다시 터지지 않는다.
            yield return WaitUntil(() => Fired(boss) >= 3, 3f, "충격 2번까지");
            MovePlayer(OnImpact2);
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");

            Assert.That(PlayerHp(), Is.EqualTo(before), "지나간 충격 자리는 다시 판정하지 않는다");
            Assert.That(FiredOrder(boss), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_OverlappingImpacts_HitOncePerImpact_NeverTwiceFromTheSameImpact()
        {
            // x = 3.9는 보통 충격 1(3.125)과 충격 2(4.75) 두 반경 안에 든다: 서로 다른 충격이면 충격마다 한 번, 같은 충격에서 중복은 없다.
            CreatePlayer(new Vector2(3.9f, 0f));
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.3f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var centers = Centers(boss);
            int expected = centers.Count(c => Vector2.Distance(c, new Vector2(3.9f, 0f)) <= (float)Get(boss.Module, "ImpactRadius"));
            Assert.That(expected, Is.GreaterThanOrEqualTo(1));
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");

            Assert.That(Hits(boss), Is.EqualTo(expected), "충격마다 한 번");
            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(0.8f) * expected).Within(0.01f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_Damage_FollowsTheBossDamageMultiplier()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, configure: b => Set(b.Module, "damageMultiplier", 1.6f));
            StopAfterFinish(boss);
            float lifecycleMultiplier = boss.Lifecycle.DamageMultiplier;

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");

            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(1.6f) * lifecycleMultiplier).Within(0.01f), "피해 배율 × 보스 DamageMultiplier");
            Assert.That(Hits(boss), Is.EqualTo(1));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_SoulForm_TakesNoDamage_ButPatternRunsNormally()
        {
            CreatePlayer(OnImpact2, asBody: false);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "영혼에게도 예고는 뜬다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");

            Assert.That(Fired(boss), Is.EqualTo(5), "충격은 모두 터진다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(Hits(boss), Is.Zero);
            Assert.That(PlayerStunned(), Is.False);
        }

        // ---- 방향 고정 · 맵 경계 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator March_DirectionIsFixedAtTelegraphStart_AndDoesNotFollowThePlayer()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.6f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var direction = (Vector2)Get(boss.Module, "Direction");
            var centers = Centers(boss);
            Assert.That(Vector2.Distance(direction, Vector2.right), Is.LessThan(0.01f), "예고 시작 때 플레이어 방향(+X)");

            MovePlayer(new Vector2(-5f, 6f));
            yield return null;
            yield return null;
            Assert.That(Vector2.Distance((Vector2)Get(boss.Module, "Direction"), direction), Is.Zero, "예고 중 추적 안 함");
            CollectionAssert.AreEqual(centers, Centers(boss), "충격 자리도 그대로");

            yield return WaitUntil(() => Fired(boss) >= 1, 3f, "첫 충격");
            CollectionAssert.AreEqual(centers, Centers(boss), "실행 중에도 그대로");
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_ImpactsAreCutAtTheMapBoundary_NoneOutside()
        {
            var playable = new Rect(410f, 410f, 180f, 180f); // x 410~590
            AddBounds(new Rect(400f, 400f, 200f, 200f), playable);
            CreatePlayer(new Vector2(588f, 500f));
            var boss = SpawnMarchBoss(new Vector2(585f, 500f), player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var centers = Centers(boss);
            // 보스는 예고 전에 조금 움직일 수 있어 실제 위치로 기대 개수를 다시 계산한다(순수 기하와 같아야 한다).
            var origin = (Vector2)boss.Object.transform.position;
            int expected = BossChainMarchMath.ImpactCenters(origin, Vector2.right, 5, 1.5f, 1.625f, 8f, true, playable).Count;
            Assert.That(expected, Is.InRange(1, 4), "경로가 맵 경계에서 잘리는 배치");
            Assert.That(centers.Count, Is.EqualTo(expected));
            Assert.That(centers.All(c => playable.Contains(c)), Is.True, "맵 밖 충격 자리는 만들지 않는다");
            Assert.That(PatternTelegraphCount(), Is.EqualTo(1 + expected), "예고도 잘린 경로만 보인다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
            Assert.That(FiredOrder(boss), Is.EqualTo(Enumerable.Range(0, expected).ToArray()), "맵 밖 충격은 터지지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_BossAgainstTheWallFacingIt_RunsWithoutImpacts_AndStillEnds()
        {
            AddBounds(new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f));
            CreatePlayer(new Vector2(589.9f, 500f));
            float before = PlayerHp();
            var boss = SpawnMarchBoss(new Vector2(589.5f, 500f), player.transform);
            StopAfterFinish(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");

            Assert.That(Fired(boss), Is.Zero);
            Assert.That(FiredOrder(boss), Is.Empty);
            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator March_Pause_FreezesTelegraphAndImpacts_ThenResumes()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.3f, interval: 0.4f);
            StopAfterFinish(boss);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Fired(boss), Is.Zero, "예고 중 정지하면 충격이 시작되지 않는다");
            Assert.That(HasPatternTelegraph(), Is.True);
            Time.timeScale = 1f;

            yield return WaitUntil(() => Fired(boss) >= 1, 3f, "첫 충격");
            Time.timeScale = 0f;
            int paused = Fired(boss);
            yield return null;
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.That(Fired(boss), Is.EqualTo(paused), "충격 사이에 정지하면 다음 충격이 터지지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
            Time.timeScale = 1f;

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(FiredOrder(boss), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(0.8f)).Within(0.01f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_Death_DuringTelegraph_RemovesEverything_AndNeverImpacts()
        {
            CreatePlayer(OnImpact2);
            float before = PlayerHp();
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.6f);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 띠·원 예고 모두 제거");
            yield return new WaitForSeconds(1f);
            Assert.That(boss.Activated, Is.Empty, "죽은 보스는 진군하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
            Assert.That(boss.Finished, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_Death_DuringTheMarch_RemovesMarkersAndFlashes_AndStopsFurtherImpacts()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.2f, interval: 0.4f,
                configure: b => Set(b.Module, "impactFlashSeconds", 5f));

            yield return WaitUntil(() => Fired(boss) >= 2, 3f, "두 번째 충격");
            Assert.That(HasPatternTelegraph(), Is.True, "남은 충격 자리와 터진 자리가 보인다");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 남은 표시를 모두 지운다");
            Assert.That(Extras(boss), Is.Zero);
            yield return new WaitForSeconds(0.9f);
            Assert.That(Fired(boss), Is.Zero, "취소되면 내부 상태가 처음으로 돌아간다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_RunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.2f, interval: 0.5f);
            yield return WaitUntil(() => Fired(boss) >= 1, 3f, "진군 중");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버에서 표시가 지워진다");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Get(boss.Module, "Step").ToString(), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_DisablingTheBoss_CleansUpTelegraphsAndMarkers()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, telegraph: 0.6f);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            boss.Object.SetActive(false);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "비활성화하면 예고가 남지 않는다");
        }

        // ---- 스케줄러 순서 · 다른 패턴과 공존 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator March_JoinsTheSchedulerOrder_ExistingPatternsKeepTheirOrder()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, order: new[] { BossPatternKind.GroundSlam, BossPatternKind.ChainMarch },
                configure: b => Set(Find(b.Object, "BossGroundSlamPattern"), "telegraphSeconds", 0.2f));

            yield return WaitUntil(() => boss.Finished.Count >= 3, 10f, "세 패턴이 끝난다");
            StopTicking(boss);

            Assert.That(boss.Finished.Take(3).ToArray(), Is.EqualTo(new[]
            {
                BossPatternKind.GroundSlam, BossPatternKind.ChainMarch, BossPatternKind.GroundSlam
            }), "기존 패턴과 번갈아 돌고 순서가 유지된다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_WithBasicAttacksEnabled_CancelsThemAtStart_AndBrainResumesAfter()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, isolate: false);
            var brain = boss.Lifecycle.Brain;

            yield return WaitUntil(() => boss.Started.Count == 1, 3f, "패턴 시작");
            Assert.That(brain.enabled, Is.False, "패턴 중에는 추적·접촉 공격이 꺼진다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            StopTicking(boss);
            Assert.That(brain.enabled, Is.True, "끝나면 기본 행동이 다시 켜진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator March_BossStaysInPlace_WhileMarching()
        {
            CreatePlayer(OnImpact2);
            var boss = SpawnMarchBoss(Vector2.zero, player.transform, interval: 0.3f);
            StopAfterFinish(boss);

            // 시작 전 쿨다운 동안에는 보스가 플레이어 쪽으로 추적한다(속도 1.5). 프레임이 튀면 FixedUpdate가 몰려 돌아 그 이동량이 달라지므로(#516),
            // 기준점은 원점이 아니라 패턴 시작(추적이 꺼지는) 시점의 위치로 잡고 "진군 중 제자리"만 본다.
            yield return WaitUntil(() => boss.Started.Count == 1, 5f, "패턴 시작");
            var startPosition = (Vector2)boss.Object.transform.position;
            yield return WaitUntil(() => Fired(boss) >= 2, 5f, "진군 중");
            Assert.That(Vector2.Distance(boss.Object.transform.position, startPosition), Is.LessThan(0.3f), "보스는 제자리에서 사슬을 내리친다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "종료");
        }
    }
}
#endif
