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
    /// 철쇄 집행관 내리찍기(#352, 제안, 팀 합의 대기)를 실제 Boss_Mid1·Player 프리팹으로 확인한다.
    /// 시간은 짧게 줄인 값(쿨다운·예고·후딜)으로 돌리고, 판정 반경·피해·기절은 코드 기본값(임시, TBD)을 쓴다.
    /// </summary>
    public sealed class BossGroundSlamPlayModeTests : ExecutionerPatternTestBase
    {
        private const string Module = "BossGroundSlamPattern";

        private Boss SpawnSlamBoss(Vector2 position, Transform target, float telegraph = 0.4f, float recovery = 0.3f,
            float radius = 2.5f, BossPatternKind[] order = null, bool isolate = true, Action<Boss> configure = null)
        {
            var boss = SpawnBoss(position, target, order ?? new[] { BossPatternKind.GroundSlam }, Module, 0.2f, isolate);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "recoverySeconds", recovery);
            Set(boss.Module, "radius", radius);
            configure?.Invoke(boss);
            Rebind(boss);
            return boss;
        }

        private static int Impacts(Boss boss) => (int)Get(boss.Module, "ImpactCount");

        private static bool LastHit(Boss boss) => (bool)Get(boss.Module, "LastImpactHit");

        // ---- 구조 ----

        [Test]
        public void Mid1Prefab_HasController_AndExecutionerModules_WithOrderSlamSweepPull()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);

            Assert.That(Find(prefab, "BossPatternController"), Is.Not.Null);
            Assert.That(Find(prefab, Module), Is.Not.Null);
            Assert.That(Find(prefab, "BossChainSweepPattern"), Is.Not.Null);
            Assert.That(Find(prefab, "BossChainPullPattern"), Is.Not.Null);
            Assert.That(OrderOf(prefab).Take(4).ToArray(), Is.EqualTo(new[] { BossPatternKind.GroundSlam, BossPatternKind.ChainSweep, BossPatternKind.ChainPull, BossPatternKind.ChainFence }),
                "집행관 기본 순서(임시, TBD): 내리찍기 → 사슬 회전 → 사슬 당기기 → 창살 가두기(#353 설치 메뉴 실행 뒤)");
        }

        [Test]
        public void ExecutionerModules_AreOnlyOnMid1_NotOnMid2OrFinalOrNormalEnemies()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(Find(prefab, Module), Is.Null, path);
                Assert.That(Find(prefab, "BossChainSweepPattern"), Is.Null, path);
                Assert.That(Find(prefab, "BossChainPullPattern"), Is.Null, path);
            }
        }

        [Test]
        public void SetupIsIdempotent_RunningTwiceKeepsOneOfEachComponentAndTheSameOrder()
        {
            var type = FindType("SoulShift.IntegrationEditor.BossExecutionerPatternPrefabSetup");
            var before = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var orderBefore = OrderOf(before);

            type.GetMethod("Setup").Invoke(null, null);
            type.GetMethod("Setup").Invoke(null, null);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossPatternController"), Is.EqualTo(1));
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == Module), Is.EqualTo(1));
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossChainSweepPattern"), Is.EqualTo(1));
            Assert.That(OrderOf(prefab), Is.EqualTo(orderBefore));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_Damage_CarriesTheBossAsAttacker()
        {
            CreatePlayer(new Vector2(4f, 1f));
            var sources = CaptureDamageSources();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "내리찍기 종료");

            Assert.That(sources.Count, Is.EqualTo(1));
            Assert.That(sources[0], Is.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        // ---- 예고 → 판정 1회 → 종료 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_TelegraphsAtPlayerPosition_ThenDamagesAndStunsOnce()
        {
            CreatePlayer(new Vector2(4f, 1f));
            float before = PlayerHp();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var marker = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            Assert.That(Vector2.Distance(marker.transform.position, new Vector2(4f, 1f)), Is.LessThan(0.01f), "예고는 플레이어 위치에 뜬다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(PlayerStunned(), Is.False);
            Assert.That(Impacts(boss), Is.Zero);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "내리찍기 종료");

            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(1.5f)).Within(0.01f), "피해는 한 번(공격력 × 1.5)");
            Assert.That(PlayerStunned(), Is.True, "육체는 기절한다");
            Assert.That(Impacts(boss), Is.EqualTo(1), "판정은 정확히 한 번");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.GroundSlam }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.GroundSlam }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고·충격 표시가 남지 않는다");
            Assert.That(Get(boss.Module, "Step").ToString(), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_TelegraphStaysWhereItStarted_WhenThePlayerMoves()
        {
            CreatePlayer(new Vector2(4f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.6f);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            MovePlayer(new Vector2(-6f, 3f));
            yield return null;
            yield return null;

            var marker = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            Assert.That(Vector2.Distance(marker.transform.position, new Vector2(4f, 0f)), Is.LessThan(0.01f), "예고는 플레이어를 따라가지 않는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_PlayerWhoLeavesTheCircle_TakesNothing_AndIsNotRetried()
        {
            CreatePlayer(new Vector2(4f, 0f));
            float before = PlayerHp();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.6f, recovery: 0.5f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            MovePlayer(new Vector2(-8f, 0f));
            yield return WaitUntil(() => Impacts(boss) == 1, 3f, "내리찍기 판정");
            Assert.That(LastHit(boss), Is.False);
            // 후딜 중에 원 안으로 돌아와도 같은 패턴에서 다시 판정하지 않는다.
            MovePlayer(new Vector2(4f, 0f));
            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "종료");

            Assert.That(PlayerHp(), Is.EqualTo(before), "원 밖이면 피해·기절이 없다");
            Assert.That(PlayerStunned(), Is.False);
            Assert.That(Impacts(boss), Is.EqualTo(1), "한 번 놓치면 재시도하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_SoulForm_TakesNoDamageAndNoStun_ButPatternRunsNormally()
        {
            CreatePlayer(new Vector2(4f, 0f), asBody: false);
            float before = PlayerHp();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "영혼에게도 예고는 뜬다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "종료");

            Assert.That(Impacts(boss), Is.EqualTo(1), "판정은 일어난다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(PlayerStunned(), Is.False, "영혼은 기절하지 않는다");
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_Pause_FreezesTelegraphAndImpact_ThenResumes()
        {
            CreatePlayer(new Vector2(4f, 0f));
            float before = PlayerHp();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.5f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Impacts(boss), Is.Zero, "정지 중에는 예고 시간이 흐르지 않아 내리찍지 않는다");
            Assert.That(HasPatternTelegraph(), Is.True, "정지 중에도 예고는 그대로");
            Assert.That(PlayerHp(), Is.EqualTo(before));

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "재개 후 끝까지 진행");
            Assert.That(Impacts(boss), Is.EqualTo(1));
            Assert.That(before - PlayerHp(), Is.EqualTo(Hit(1.5f)).Within(0.01f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_Death_DuringTelegraph_RemovesIt_AndNeverImpacts()
        {
            CreatePlayer(new Vector2(4f, 0f));
            float before = PlayerHp();
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.6f);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 예고 제거");
            yield return new WaitForSeconds(1f);
            Assert.That(boss.Activated, Is.Empty, "죽은 보스는 내리찍지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
            Assert.That(boss.Finished, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_Death_DuringRecovery_RemovesTheImpactMarker()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.2f, recovery: 2f,
                configure: b => Set(b.Module, "impactFlashSeconds", 5f));

            yield return WaitUntil(() => Impacts(boss) == 1, 3f, "내리찍기 판정");
            Assert.That(HasPatternTelegraph(), Is.True, "내리찍은 순간 범위가 잠깐 보인다");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 충격 표시도 제거");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_RunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.8f);
            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버에서 예고가 지워진다");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Get(boss.Module, "Step").ToString(), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, telegraph: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        // ---- 다른 패턴·기본 공격과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_AlternatesWithChainSweep_InOrder()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, order: new[] { BossPatternKind.GroundSlam, BossPatternKind.ChainSweep },
                configure: b =>
                {
                    var sweep = Find(b.Object, "BossChainSweepPattern");
                    Set(sweep, "telegraphSeconds", 0.2f);
                    Set(sweep, "totalDegrees", 90f);
                    Set(sweep, "degreesPerSecond", 360f);
                });

            yield return WaitUntil(() => boss.Finished.Count >= 3, 8f, "세 패턴이 끝난다");
            StopTicking(boss);

            Assert.That(boss.Finished.Take(3).ToArray(), Is.EqualTo(new[]
            {
                BossPatternKind.GroundSlam, BossPatternKind.ChainSweep, BossPatternKind.GroundSlam
            }), "순서가 번갈아 유지된다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Slam_WithBasicAttacksEnabled_CancelsThemAtStart_AndBrainResumesAfter()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnSlamBoss(Vector2.zero, player.transform, isolate: false);
            var brain = boss.Lifecycle.Brain;

            yield return WaitUntil(() => boss.Started.Count == 1, 3f, "패턴 시작");
            Assert.That(brain.enabled, Is.False, "패턴 중에는 추적·접촉 공격이 꺼진다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            StopTicking(boss);
            Assert.That(brain.enabled, Is.True, "끝나면 기본 행동이 다시 켜진다");
            Assert.That(boss.Object.GetComponent<Rigidbody2D>().linearVelocity.magnitude, Is.LessThan(3f));
        }
    }
}
#endif
