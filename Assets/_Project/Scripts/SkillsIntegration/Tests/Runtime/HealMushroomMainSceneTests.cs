#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // 회복 버섯(#561)이 실제 Main 씬에 연결돼 있고, 맵에는 장식 버섯 없이 회복 버섯만 놓이는지 확인한다.
    public sealed class HealMushroomMainSceneTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);

        [TearDown]
        public void Teardown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Main_HasWiredHealMushroomField_PlacesTwenty_AndNoDecorMushroomsRemain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var field = (Component)Object.FindFirstObjectByType(Find("SkillsIntegration.HealMushroomField"));
            Assert.That(field, Is.Not.Null, "Main의 Drops에 회복 버섯이 연결돼 있다.");
            Assert.That(field.GetType().GetField("mushroomPrefab", Flags).GetValue(field), Is.Not.Null, "기존 버섯 프리팹 참조");
            Assert.That(field.GetType().GetField("healing", Flags).GetValue(field), Is.Not.Null, "체력 물약 정의 참조");
            Assert.That(field.GetType().GetField("feedback", Flags).GetValue(field), Is.Not.Null, "획득 연출 참조");

            var flow = Object.FindFirstObjectByType(Find("Core.GameFlow"));
            Assert.That(flow.GetType().GetMethods(Flags).First(m => m.Name == "StartGame" && m.GetParameters().Length == 0).Invoke(flow, null), Is.EqualTo(true));
            var end = Time.realtimeSinceStartup + 5f;
            while ((int)field.GetType().GetProperty("LiveCount", Flags).GetValue(field) != 20 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That((int)field.GetType().GetProperty("LiveCount", Flags).GetValue(field), Is.EqualTo(20), "새 런에 회복 버섯 20개");

            var decor = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(t => t.name == "orange_mushrooms");
            Assert.That(decor, Is.Zero, "숲 맵의 장식 버섯은 모두 제거됐다");
        }
    }
}
#endif
