#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 기절·밀쳐내기·거리 밖에서는 새 시전과 쿨다운만 멈추고, 이미 나간 효과(투사체·장판·연속 충격파)는 일반 Play 중 계속 진행되는지
    /// 실제 Enemy_Warrior 프리팹과 C의 실제 스킬로 확인한다. 공통 일시정지에서는 전부 멈추고 사망·새 런에서는 즉시 정리된다.
    /// 효과는 Step(dt)로 직접 진행시켜 재현한다(PR #197 리뷰어 재현과 같은 방식).
    /// </summary>
    public sealed class EnemySkillEffectGatePlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string SkillRoot = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private Component clock;
        private GameObject player;
        private Component playerState;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("GateFlow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            var clockObject = new GameObject("GateClock");
            created.Add(clockObject);
            clockObject.SetActive(false);
            clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            clock.GetType().GetField("gameFlow", Any).SetValue(clock, flow);
            clockObject.SetActive(true);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"),
                new Vector2(2f, 0f), Quaternion.identity);
            created.Add(player);
            // Player 프리팹에 PlayerSkillDamageReceiver가 이미 있으면(#202) 그대로 쓰고, 없을 때만 붙인다.
            var receiverType = CoreType("SoulShift.SkillsIntegration.PlayerSkillDamageReceiver");
            if (player.GetComponent(receiverType) == null) player.AddComponent(receiverType);
            playerState = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(playerState.GetType().GetMethod("EnterBody").Invoke(playerState, new object[] { body }), Is.EqualTo(true));
            playerState.GetType().GetProperty("CurrentHp").SetValue(playerState, 100000f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var instance in created.Where(o => o != null)) Object.DestroyImmediate(instance);
            created.Clear();
        }

        private float PlayerHp => (float)playerState.GetType().GetProperty("CurrentHp").GetValue(playerState);

        private sealed class Rig
        {
            public EnemyLifecycle2D Enemy;
            public AutoSkillSource Source;
            public EnemyStatusEffects Status => Enemy.GetComponent<EnemyStatusEffects>();
        }

        private Rig Spawn()
        {
            var enemyObject = EnemySkillTestSpawn.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + "Enemy_Warrior.prefab"), Vector2.zero, Quaternion.identity);
            created.Add(enemyObject);
            var enemy = enemyObject.GetComponent<EnemyLifecycle2D>();
            enemy.SetTarget(player.transform);
            enemy.Brain.enabled = false;
            var sourceType = CoreType("SoulShift.Integration.EnemyStatusAwareSkillSource");
            var source = (AutoSkillSource)(enemyObject.GetComponent(sourceType) ?? enemyObject.AddComponent(sourceType));
            sourceType.GetProperty("ActivationDistance").SetValue(source, 12f);
            return new Rig { Enemy = enemy, Source = source };
        }

        private T Skill<T>(Rig rig, string assetPath) where T : AutoSkillBehaviour
        {
            var skill = rig.Enemy.GetComponentInChildren<T>(true) ?? rig.Enemy.gameObject.AddComponent<T>();
            skill.Configure(null, rig.Source, AssetDatabase.LoadAssetAtPath<SkillDefinition>(SkillRoot + assetPath));
            skill.SetTargetLayers(1); // 플레이어가 있는 Default 레이어
            return skill;
        }

        private void SetElapsed(float seconds) => clock.GetType().GetProperty("Elapsed").SetValue(clock, seconds);

        // ---- 리뷰어 재현: 기절 중에도 이미 나간 효과는 계속 진행·만료된다 ----

        [UnityTest]
        public IEnumerator Stun_KnightWaveProjectile_KeepsFlyingAndExpires()
        {
            var rig = Spawn();
            var wave = Skill<KnightWaveSkill>(rig, "Knight/Skill_Knight_SwordWave.asset");

            wave.Step(3.1f);
            Assert.That(wave.ActiveProjectileCount, Is.GreaterThanOrEqualTo(1), "첫 시전으로 검기가 나갔다");

            rig.Status.ApplyStun(10f);
            wave.Step(1f);   // 사거리 6 / 속도 8 = 0.75초면 소멸한다
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "기절 중에도 이미 나간 검기는 계속 날아가 만료된다");
            yield return null;
        }

        // #452 A 수정 요청: 얼려도 시전자에 붙은 유령 검진은 돌고 때렸다. 얼림 동안만 공전·타격을 멈추고 해제 후 재개한다.
        [UnityTest]
        public IEnumerator Freeze_OrbitingSwords_StopRotationAndHits_ThenResumeAfterRelease()
        {
            var rig = Spawn();
            var swords = Skill<OrbitingSwordsSkill>(rig, "Knight/Skill_Knight_OrbitingSwords.asset");
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(SkillRoot + "Knight/Skill_Knight_OrbitingSwords.asset");
            Assert.That(rig.Source.TryGetSkillLevel(out var level), Is.True);
            Assert.That(definition.TryGetEnemyLevelData(level, out var data), Is.True);
            var radius = data.Effects.First(e => e.EffectId == "radius").Value;
            player.transform.position = new Vector3(radius, 0f, 0f);
            yield return null;

            swords.Step(0.05f);
            Assert.That(swords.OrbitAngle, Is.GreaterThan(0f), "얼리기 전에는 검이 돈다");

            rig.Status.ApplyFreeze(10f);
            Assert.That(rig.Status.IsFrozen, Is.True);
            var angle = swords.OrbitAngle;
            var hp = PlayerHp;
            for (var i = 0; i < 5; i++) swords.Step(0.5f);
            Assert.That(swords.OrbitAngle, Is.EqualTo(angle).Within(1e-4f), "얼린 동안 검이 공전하지 않는다");
            Assert.That(PlayerHp, Is.EqualTo(hp), "얼린 동안 접촉 피해가 없다");

            rig.Status.ClearAll();
            Assert.That(rig.Status.IsFrozen, Is.False);
            swords.Step(0.5f);
            Assert.That(swords.OrbitAngle, Is.Not.EqualTo(angle).Within(1e-4f), "해제 뒤 공전이 재개된다");
            for (var i = 0; i < 4; i++) swords.Step(0.5f);
            Assert.That(PlayerHp, Is.LessThan(hp), "해제 뒤 접촉 피해가 재개된다");
        }

        // 이미 발사된 투사체의 진행 규칙은 얼림에서도 유지된다(기절과 같다).
        [UnityTest]
        public IEnumerator Freeze_KnightWaveProjectile_KeepsFlyingAndExpires()
        {
            var rig = Spawn();
            var wave = Skill<KnightWaveSkill>(rig, "Knight/Skill_Knight_SwordWave.asset");

            wave.Step(3.1f);
            Assert.That(wave.ActiveProjectileCount, Is.GreaterThanOrEqualTo(1));

            rig.Status.ApplyFreeze(10f);
            wave.Step(1f);
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "얼려도 이미 나간 검기는 계속 날아가 만료된다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stun_AssassinDaggers_KeepMoving()
        {
            var rig = Spawn();
            var daggers = Skill<FanDaggersSkill>(rig, "Assassin/Skill_Assassin_FanDaggers.asset");

            daggers.Step(2.6f);
            Assert.That(daggers.ActiveCount, Is.GreaterThanOrEqualTo(1));
            var before = daggers.GetPosition(0);

            rig.Status.ApplyStun(10f);
            daggers.Step(0.1f);
            Assert.That(daggers.ActiveCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(Vector2.Distance(before, daggers.GetPosition(0)), Is.GreaterThan(0.1f), "기절 중에도 비수가 계속 이동한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Knockback_AssassinDaggers_KeepMoving()
        {
            var rig = Spawn();
            var daggers = Skill<FanDaggersSkill>(rig, "Assassin/Skill_Assassin_FanDaggers.asset");
            daggers.Step(2.6f);
            var before = daggers.GetPosition(0);

            rig.Status.ApplyKnockback(Vector2.up, 0.1f, 5f);
            daggers.Step(0.1f);
            Assert.That(Vector2.Distance(before, daggers.GetPosition(0)), Is.GreaterThan(0.1f), "밀려나는 중에도 비수가 계속 이동한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerFarAway_AssassinDaggers_KeepMoving()
        {
            var rig = Spawn();
            var daggers = Skill<FanDaggersSkill>(rig, "Assassin/Skill_Assassin_FanDaggers.asset");
            daggers.Step(2.6f);
            var before = daggers.GetPosition(0);

            player.transform.position = new Vector2(60f, 0f); // 발동 거리(12) 밖
            daggers.Step(0.1f);
            Assert.That(daggers.ActiveCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(Vector2.Distance(before, daggers.GetPosition(0)), Is.GreaterThan(0.1f), "거리 밖이어도 이미 나간 비수는 계속 이동한다");
            yield return null;
        }

        // ---- 장판·연속 충격파 같은 다른 효과 종류 ----

        [UnityTest]
        public IEnumerator Stun_FrostField_KeepsTickingDamage()
        {
            var rig = Spawn();
            var field = Skill<MageFrostFieldSkill>(rig, "Mage/Skill_MageFrostField.asset");
            field.Step(6.1f);
            Assert.That(field.ActiveFieldCount, Is.Zero, "0.8초 예고 중에는 지대가 아직 없다");
            field.Step(0.8f);
            Assert.That(field.ActiveFieldCount, Is.GreaterThanOrEqualTo(1), "서리 지대가 만들어졌다");

            rig.Status.ApplyStun(10f);
            float before = PlayerHp;
            field.Step(1f);
            Assert.That(PlayerHp, Is.LessThan(before), "기절 중에도 이미 만들어진 장판은 지속 피해를 준다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Stun_GolemPulse_CancelsWarnedFollowupWithoutRetroactiveDamage()
        {
            SetElapsed(600f); // 3레벨: 충격파 2회(0.4초 간격)
            var rig = Spawn();
            var pulse = Skill<GolemPulseSkill>(rig, "Golem/Skill_GolemEarthPulse.asset");
            float start = PlayerHp;
            pulse.Step(5.1f);
            Assert.That(PlayerHp, Is.EqualTo(start), "첫 충격파도 예고를 기다린다");
            pulse.Step(0.8f); // 첫 회차 타격, 두 번째 회차는 별도의 예고 대기
            float afterFirst = PlayerHp;
            Assert.That(afterFirst, Is.LessThan(start));
            Assert.That(pulse.PendingAttackCount, Is.GreaterThan(0));
            rig.Status.ApplyStun(10f);
            pulse.Step(0.5f);
            Assert.That(pulse.PendingAttackCount, Is.Zero, "기절 시 예고와 대기 타격 취소");
            Assert.That(PlayerHp, Is.EqualTo(afterFirst));
            rig.Status.ClearAll();
            pulse.Step(1f);
            Assert.That(PlayerHp, Is.EqualTo(afterFirst), "취소된 공격을 소급하지 않는다");
            yield return null;
        }

        // ---- 새 시전과 쿨다운은 멈추고 보존된다 ----

        [UnityTest]
        public IEnumerator Stun_NoNewCast_CooldownPreserved_ThenResumes()
        {
            var rig = Spawn();
            var wave = Skill<KnightWaveSkill>(rig, "Knight/Skill_Knight_SwordWave.asset");
            wave.Step(3.1f);                          // 첫 시전(주기 3초)
            wave.ResetRuntime();                      // 효과·타이머를 지워 깨끗한 쿨다운에서 시작한다
            wave.Step(2.0f);                          // 쿨다운 2.0 진행, 남은 1.0
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0));

            rig.Status.ApplyStun(30f);
            wave.Step(5f);                            // 기절 중에는 쿨다운이 줄지 않고 시전도 없다
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "기절 중에는 새로 시전하지 않는다");

            rig.Status.ClearAll();
            wave.Step(0.9f);
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "기절이 풀려도 남은 쿨다운(1.0초)을 기다린다");
            wave.Step(0.2f);
            Assert.That(wave.ActiveProjectileCount, Is.GreaterThanOrEqualTo(1), "남은 쿨다운이 끝나면 시전한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FarAway_NoNewCast_CooldownPreserved_ThenResumes()
        {
            var rig = Spawn();
            var wave = Skill<KnightWaveSkill>(rig, "Knight/Skill_Knight_SwordWave.asset");
            wave.Step(2.0f);

            player.transform.position = new Vector2(60f, 0f);
            wave.Step(5f);
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "거리 밖에서는 새로 시전하지 않는다");

            player.transform.position = new Vector2(2f, 0f);
            wave.Step(0.9f);
            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "거리 안으로 돌아와도 남은 쿨다운을 기다린다");
            wave.Step(0.2f);
            Assert.That(wave.ActiveProjectileCount, Is.GreaterThanOrEqualTo(1));
            yield return null;
        }

        // ---- 공통 일시정지·사망·새 런 ----

        [UnityTest]
        public IEnumerator Pause_FreezesEveryEffect()
        {
            var rig = Spawn();
            var daggers = Skill<FanDaggersSkill>(rig, "Assassin/Skill_Assassin_FanDaggers.asset");
            daggers.Step(2.6f);
            var before = daggers.GetPosition(0);

            Call(flow, "Pause");
            daggers.Step(0.5f);

            Assert.That(daggers.GetPosition(0), Is.EqualTo(before), "일시정지에서는 효과도 전부 정지한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Death_ClearsEffectsImmediately()
        {
            var rig = Spawn();
            var wave = Skill<KnightWaveSkill>(rig, "Knight/Skill_Knight_SwordWave.asset");
            wave.Step(3.1f);
            Assert.That(wave.ActiveProjectileCount, Is.GreaterThanOrEqualTo(1));

            rig.Enemy.ApplyDamage(100000f);

            Assert.That(wave.ActiveProjectileCount, Is.EqualTo(0), "사망하면 효과를 즉시 정리한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewRun_ClearsEffectsImmediately()
        {
            var rig = Spawn();
            var daggers = Skill<FanDaggersSkill>(rig, "Assassin/Skill_Assassin_FanDaggers.asset");
            daggers.Step(2.6f);
            Assert.That(daggers.ActiveCount, Is.GreaterThanOrEqualTo(1));

            Call(flow, "GameOver");
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            Assert.That(daggers.ActiveCount, Is.EqualTo(0), "새 런에서는 효과를 즉시 정리한다");
            yield return null;
        }

        private static Type CoreType(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        }

        private static object Call(object target, string method)
        {
            return target.GetType().GetMethod(method, Any, null, Type.EmptyTypes, null).Invoke(target, null);
        }
    }
}
#endif
