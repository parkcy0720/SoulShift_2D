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
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 철쇄 집행관(Boss_Mid1) 패턴 PlayMode 테스트의 공통 도우미(#351·#352, 제안). 패턴마다 새 테스트 파일을 두고 이 기반만 공유한다.
    /// BossPatternController·모듈·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다(BossChainChargePlayModeTests와 같은 방식).
    /// 접촉 근접 공격은 패턴 피해와 섞이지 않도록 꺼서 격리한다(기본 공격과의 공존은 별도 테스트가 켠 채로 확인한다).
    /// </summary>
    public abstract class ExecutionerPatternTestBase
    {
        protected const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";
        protected const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid1.asset";
        protected const string PatternTelegraphName = "BossPatternTelegraph";
        protected const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        protected readonly List<GameObject> spawned = new List<GameObject>();
        protected GameObject player;
        protected Type flowType;
        protected Component flow;

        protected sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Module;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Activated = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void BaseSetUp()
        {
            Time.timeScale = 1f;
            EnemyProjectile2D.DestroyAll();
        }

        [TearDown]
        public void BaseTearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName)) Object.Destroy(leftover);
            foreach (var chain in ChainVisuals()) Object.Destroy(chain);
            EnemyProjectile2D.DestroyAll();
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
        }

        // ---- 도우미 ----

        protected static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        protected static Component Find(GameObject target, string typeName) =>
            target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

        protected static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        protected static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            return property != null ? property.GetValue(target) : type.GetField(member, Any).GetValue(target);
        }

        protected static GameObject[] TelegraphsNamed(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        protected static bool HasPatternTelegraph() => TelegraphsNamed(PatternTelegraphName).Any(t => t.activeInHierarchy);

        protected static int PatternTelegraphCount() => TelegraphsNamed(PatternTelegraphName).Count(t => t.activeInHierarchy);

        protected static GameObject[] ChainVisuals() => TelegraphsNamed("BossChainVisual");

        protected static bool HasChainVisual() => ChainVisuals().Any(t => t.activeInHierarchy);

        /// <summary>육체(Body_Warrior)로 빙의한 플레이어. 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다. asBody=false면 영혼 상태.</summary>
        protected GameObject CreatePlayer(Vector2 position, bool asBody = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (!asBody)
            {
                Assert.That(PlayerState().GetType().GetProperty("IsInvincible").GetValue(PlayerState()), Is.EqualTo(true), "영혼 상태는 무적");
                return player;
            }

            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        protected Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        /// <summary>플레이어가 피해를 받을 때마다 그 피해의 공격자(Source)를 목록에 모은다(#381 attacker 인자 확인용).</summary>
        protected System.Collections.Generic.List<GameObject> CaptureDamageSources()
        {
            var sources = new System.Collections.Generic.List<GameObject>();
            var state = PlayerState();
            state.GetType().GetEvent("Damaged").AddEventHandler(state,
                (Action<SoulShift.Combat.PlayerDamageResult>)(result => sources.Add(result.Source)));
            return sources;
        }

        protected float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        protected bool PlayerStunned()
        {
            var effects = Find(player, "PlayerStatusEffects");
            return (bool)effects.GetType().GetProperty("IsStunned").GetValue(effects);
        }

        protected void MovePlayer(Vector2 position)
        {
            var playerBody = player.GetComponent<Rigidbody2D>();
            if (playerBody != null) playerBody.position = position;
            player.transform.position = new Vector3(position.x, position.y, 0f);
        }

        /// <summary>Boss_Mid1을 만든다. 모듈 수치는 호출한 쪽이 module에 Set한 뒤 Rebind로 반영한다.</summary>
        protected Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order, string moduleTypeName,
            float cooldown = 0.2f, bool isolateBasicAttacks = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            if (isolateBasicAttacks)
            {
                foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
                {
                    if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
                }
            }

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = Find(instance, "BossPatternController"),
                Module = Find(instance, moduleTypeName)
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Mid1에 BossPatternController가 있어야 한다(Setup Executioner Patterns)");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid1에 " + moduleTypeName + "가 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            return boss;
        }

        /// <summary>시간 값은 Awake에서 모듈·스케줄러로 옮겨지므로 값을 바꾼 뒤 다시 만들고 이벤트를 구독한다(첫 Update 전이라 아직 아무것도 시작하지 않았다).</summary>
        protected static void Rebind(Boss boss)
        {
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> activated = kind => boss.Activated.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, activated);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
        }

        protected static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        protected static void StopTicking(Boss boss) => ((Behaviour)boss.Controller).enabled = false;

        protected static float Hit(float multiplier) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier;

        protected IEnumerator CreateFlow()
        {
            flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        protected static BossPatternKind[] OrderOf(GameObject prefab) =>
            ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
    }
}
#endif
