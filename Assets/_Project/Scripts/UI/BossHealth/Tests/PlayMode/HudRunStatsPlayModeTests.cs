#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>실제 Main에서 HUD 처치 수와 육체 초상화가 실제 값과 맞는지 확인한다(#366).</summary>
    public class HudRunStatsPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name));
        private static T Field<T>(Component c, string name) => (T)c.GetType().GetField(name, Flags).GetValue(c);
        private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);

        [UnityTest]
        public IEnumerator Main_KillCountFollowsEnemyDeathsAndResetsOnNewRun()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            var hud = Source("UI.HUDController");
            var counter = Source("Core.RunKillCounter");
            Assert.That(counter, Is.Not.Null, "Main에 처치 수 집계기가 있다.");
            var killText = Field<Text>(hud, "killText");
            Assert.That(killText, Is.Not.Null, "HUD에 처치 수 글자가 연결되어 있다.");

            Call(flow, "StartGame");
            yield return null;
            Assert.That(killText.text, Is.EqualTo("0"));

            Kill(SpawnEnemy());
            Kill(SpawnEnemy());
            Assert.That(killText.text, Is.EqualTo("2"), "적이 죽을 때마다 바로 오른다.");
            Assert.That(counter.GetType().GetProperty("Count").GetValue(counter), Is.EqualTo(2));

            // 일시정지 → 계속하기는 같은 런이라 유지된다.
            Call(flow, "Pause");
            Call(flow, "Resume");
            Assert.That(killText.text, Is.EqualTo("2"));

            // 게임 오버 → 재시작은 새 런이라 0으로 돌아간다.
            Call(flow, "GameOver");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(killText.text, Is.EqualTo("0"), "재시작 후 이전 런 처치 수가 남지 않는다.");

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Main_PortraitShowsCrestOfCurrentBody()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            var hud = Source("UI.HUDController");
            var player = Source("Player.PlayerStateController");
            var portrait = Field<Image>(hud, "portraitImage");
            Call(flow, "StartGame");
            yield return null;

            var bodies = new[] { ("Warrior", "Knight"), ("Mage", "Mage"), ("Assassin", "Assassin"), ("Golem", "Golem") };
            foreach (var (asset, crest) in bodies)
            {
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/_Project/Data/Enemies/Body_{asset}.asset");
                Assert.That(Call(player, "EnterBody", body), Is.EqualTo(true));
                Assert.That(portrait.enabled, Is.True, asset);
                Assert.That(portrait.sprite, Is.Not.Null, asset);
                Assert.That(portrait.sprite.name, Does.Contain("BodyCrest_" + crest), "육체에 맞는 문장이 보인다.");
                Assert.That(portrait.color, Is.EqualTo(Color.white), "회색 임시 표시가 아니다.");
                Assert.That(portrait.rectTransform.rect.size, Is.EqualTo(new Vector2(32f, 32f)), "32x32 그림을 1배로 그린다.");
            }

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        private static EnemyHealth SpawnEnemy()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var enemy = Object.Instantiate(prefab, new Vector3(1000f, 1000f, 0f), Quaternion.identity);
            return enemy.GetComponent<EnemyHealth>();
        }

        private static void Kill(EnemyHealth health)
        {
            Assert.That(health, Is.Not.Null);
            Assert.That(health.TryTakeDamage(new DamageInfo(999999f)), Is.True);
            Assert.That(health.IsAlive, Is.False);
        }
    }
}
#endif
