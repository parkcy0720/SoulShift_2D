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

        [UnityTest]
        public IEnumerator Main_ResultScreensShowOnlySurvivalTimeAndKills()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            Call(flow, "StartGame");
            yield return null;
            Call(flow, "GameOver");
            yield return null;

            var views = Object.FindObjectsByType(Find("UI.ResultScreenView"), FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Cast<Component>().ToArray();
            Assert.That(views.Length, Is.GreaterThanOrEqualTo(2), "게임 오버·클리어 결과 화면이 있다.");
            foreach (var view in views)
            {
                Call(view, "Show"); // 보이지 않는 클리어 화면도 같은 방식으로 카드를 고른다.
                var shown = Field<Array>(view, "cards").Cast<object>()
                    .Where(c => ((RectTransform)c.GetType().GetField("root").GetValue(c)).gameObject.activeSelf)
                    .Select(c => c.GetType().GetField("stat").GetValue(c).ToString()).ToArray();
                Assert.That(shown, Is.EquivalentTo(new[] { "SurvivalTime", "Kills" }), view.name + ": 생존 시간과 처치 수만 남긴다(#633).");
            }
        }

        [UnityTest]
        public IEnumerator Main_ResultScreenShowsKillCountOfFinishedRun()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            Call(flow, "StartGame");
            yield return null;
            Kill(SpawnEnemy());
            Kill(SpawnEnemy());
            Kill(SpawnEnemy());
            Call(flow, "GameOver");
            yield return null;

            var kills = Enum.Parse(Find("UI.ResultStat"), "Kills");
            var views = Object.FindObjectsByType(Find("UI.ResultScreenView"), FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(views.Length, Is.GreaterThanOrEqualTo(2), "게임 오버·클리어 결과 화면이 있다.");
            foreach (Component view in views)
            {
                Assert.That(Call(view, "IsAvailable", kills), Is.EqualTo(true), "결과 화면이 처치 수 집계기에 연결되어 있다.");
                Assert.That(Call(view, "ValueText", kills), Is.EqualTo("3"), "끝난 런의 처치 수를 보여 준다.");
            }

            // 게임 오버 화면에서 처치 카드가 실제로 보이고 값이 같다.
            var shown = views.Cast<Component>().First(v => Field<object>(v, "showOn").ToString() == "GameOver");
            var cards = Field<Array>(shown, "cards").Cast<object>().ToArray();
            var card = cards.First(c => c.GetType().GetField("stat").GetValue(c).ToString() == "Kills");
            var root = (RectTransform)card.GetType().GetField("root").GetValue(card);
            var value = (Text)card.GetType().GetField("valueText").GetValue(card);
            Assert.That(root.gameObject.activeInHierarchy, Is.True, "처치 카드가 보인다.");
            Assert.That(value.text, Is.EqualTo("3"));

            // 보이는 카드끼리 겹치지 않는다(640x360 기준 배치).
            Canvas.ForceUpdateCanvases();
            var rects = cards.Select(c => (RectTransform)c.GetType().GetField("root").GetValue(c))
                .Where(r => r != null && r.gameObject.activeInHierarchy).Select(WorldRect).ToArray();
            for (var i = 0; i < rects.Length; i++)
                for (var j = i + 1; j < rects.Length; j++)
                    Assert.That(rects[i].Overlaps(rects[j]), Is.False, "결과 카드가 서로 겹치지 않는다.");

            // 재시작하면 새 런이라 0에서 다시 센다.
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Call(shown, "ValueText", kills), Is.EqualTo("0"));

            foreach (var sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(sceneRoot);
            Time.timeScale = 1f;
        }

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            // 맞닿은 변은 겹침으로 보지 않도록 아주 조금 줄인다.
            return new Rect(corners[0].x + 0.01f, corners[0].y + 0.01f, corners[2].x - corners[0].x - 0.02f, corners[2].y - corners[0].y - 0.02f);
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
