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

namespace SoulShift.UI.Tests
{
    /// <summary>보스 확인용 Test_Boss에서도 Main처럼 코인·물약을 자석으로 줍는지 확인한다(#254).</summary>
    public class TestBossPickupPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        // Skills 타입은 별도 어셈블리에 있어 모든 어셈블리에서 찾는다.
        private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("SoulShift." + name)).First(t => t != null);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name));
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetProperty(name, Flags).GetValue(obj);
        private static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, Flags).GetValue(obj);

        [UnityTest]
        public IEnumerator TestBoss_CollectsCoinAndPotionLikeMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Test/Test_Boss.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            var player = Source("Player.PlayerStateController");
            var collector = Source("Skills.DropCollector");
            var drops = Source("Skills.DropSystem");
            var wallet = Field<Component>(collector, "wallet");

            // 정적 연결: Main과 같은 값이다(MainSceneBuilder MagnetRadius 3, MagnetSpeed 8, PickupRadius 0.5).
            Assert.That(Field<Component>(collector, "potionReceiver"), Is.Not.Null, "물약 수신기가 연결되어 있다.");
            Assert.That(Field<Component>(collector, "potionReceiver").gameObject, Is.SameAs(player.gameObject));
            Assert.That(Field<float>(collector, "magnetRadius"), Is.EqualTo(3f));
            Assert.That(Field<float>(collector, "magnetSpeed"), Is.EqualTo(8f));
            Assert.That(Field<float>(collector, "pickupRadius"), Is.EqualTo(0.5f));
            Assert.That(Field<Component>(drops, "itemPrefab"), Is.Not.Null, "드롭 Prefab이 연결되어 있다.");
            Assert.That(wallet, Is.Not.Null);

            Call(flow, "StartGame");
            yield return null;
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(Call(player, "EnterBody", body), Is.EqualTo(true));
            Call(player, "TakeDamage", 20f);
            var hurt = Get<float>(player, "CurrentHp");
            var coinsBefore = Get<int>(wallet, "Balance");

            var coin = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Drops/Drop_Coin.asset");
            var potion = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Drops/Drop_Potion.asset");
            var near = player.transform.position + new Vector3(1.5f, 0f, 0f);
            var trySpawn = drops.GetType().GetMethods().Single(m => m.Name == "TrySpawn" && m.GetParameters().Length == 3); // 3인자(영구 옵션 없는) 오버로드를 명시한다
            var coinArgs = new object[] { coin, near, null };
            var potionArgs = new object[] { potion, near + new Vector3(0f, 1f, 0f), null };
            Assert.That(trySpawn.Invoke(drops, coinArgs), Is.EqualTo(true));
            Assert.That(trySpawn.Invoke(drops, potionArgs), Is.EqualTo(true));

            var deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline
                   && (Get<int>(wallet, "Balance") <= coinsBefore || Get<float>(player, "CurrentHp") <= hurt))
                yield return null;

            Assert.That(Get<int>(wallet, "Balance"), Is.EqualTo(coinsBefore + 1), "자석 반경 안의 코인을 줍는다.");
            Assert.That(Get<float>(player, "CurrentHp"), Is.EqualTo(hurt + 5f), "물약을 주워 HP가 회복된다.");

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        /// <summary>
        /// 위 테스트는 TrySpawn으로 드롭을 직접 만든다. 여기서는 실제 잡몹을 죽여 MobDropOnDeath → DropSystem →
        /// DropCollector 경로로 코인이 생기고 주워지는지 본다(PR #402 리뷰 참고 의견).
        /// </summary>
        [UnityTest]
        public IEnumerator TestBoss_MobDeathDropIsCollected()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Test/Test_Boss.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            GameObject mob = null;
            try
            {
                var flow = Source("Core.GameFlow");
                var player = Source("Player.PlayerStateController");
                var collector = Source("Skills.DropCollector");
                var wallet = Field<Component>(collector, "wallet");

                Call(flow, "StartGame");
                yield return null;
                var coinsBefore = Get<int>(wallet, "Balance");

                // 잡몹 DropSettings는 코인 확정이라 한 마리면 코인이 반드시 하나 이상 나온다.
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab");
                Assert.That(prefab.GetComponent("MobDropOnDeath"), Is.Not.Null, "잡몹에 사망 드롭이 붙어 있다.");
                mob = Object.Instantiate(prefab, player.transform.position + new Vector3(1.5f, 0f, 0f), Quaternion.identity);
                yield return null;

                var health = mob.GetComponent<SoulShift.Enemies.EnemyHealth>();
                Assert.That(health.IsAlive, Is.True, "생성 직후 살아 있다.");
                Assert.That(health.TryTakeDamage(new SoulShift.Combat.DamageInfo(10000f)), Is.True);
                Assert.That(health.IsAlive, Is.False);

                var deadline = Time.realtimeSinceStartup + 5f;
                while (Time.realtimeSinceStartup < deadline && Get<int>(wallet, "Balance") <= coinsBefore)
                    yield return null;

                Assert.That(Get<int>(wallet, "Balance"), Is.GreaterThan(coinsBefore), "잡몹이 떨어뜨린 코인을 자석으로 줍는다.");
            }
            finally
            {
                if (mob != null) Object.DestroyImmediate(mob);
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
        }
    }
}
#endif
