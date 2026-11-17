#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>
    /// Main에 배치한 보스 상자 생성기(#421, B)가 하나뿐이고(자동 생성 중복 없음), 상자 선택창(#461, D)이
    /// Main의 GameFlow로 열리고 닫힌다. 상자를 열면 선택창이 뜨게 하는 연결은 B 몫이라 여기서 보지 않는다.
    /// </summary>
    public class MainBossChestPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string fullName) => Type.GetType(fullName + ", Assembly-CSharp", true);

        [UnityTest]
        public IEnumerator Main_HasOnePlacedChestSpawnerAndChestSelectionThatOpensWithMainGameFlow()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var spawnerType = Find("SoulShift.Bosses.BossChestSpawner");
                var director = (Component)Object.FindFirstObjectByType(Find("SoulShift.Bosses.BossDirector"));
                Assert.That(director, Is.Not.Null);

                // 자동 생성을 한 번 더 불러도 배치된 생성기가 있으니 새로 만들지 않는다.
                spawnerType.GetMethod("EnsureForScene", Flags).Invoke(null, null);
                var spawners = Object.FindObjectsByType(spawnerType, FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(spawners.Length, Is.EqualTo(1), "Main에는 상자 생성기가 하나다(자동 생성 중복 없음).");
                Assert.That(((Component)spawners[0]).gameObject, Is.SameAs(director.gameObject), "BossDirector 오브젝트에 배치돼 있다.");

                var controllerType = Find("SoulShift.UI.ChestSelectionController");
                var controllers = Object.FindObjectsByType(controllerType, FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(controllers.Length, Is.EqualTo(1), "Main에는 상자 선택창이 하나다.");
                var controller = (Component)controllers[0];
                Assert.That(controllerType.GetProperty("IsOpen").GetValue(controller), Is.EqualTo(false), "처음에는 숨어 있다.");

                var flow = Object.FindFirstObjectByType(Find("SoulShift.Core.GameFlow"));
                Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
                yield return null;

                // 상자 쪽 연결 없이 선택창만 연다: 열리면 PAUSE, 닫기는 미룸으로 알리고 PLAY로 돌아온다.
                var outcomeType = Find("SoulShift.UI.ChestChoiceOutcome");
                var choose = Delegate.CreateDelegate(typeof(Func<,>).MakeGenericType(typeof(int), outcomeType),
                    typeof(MainBossChestPlayModeTests).GetMethod(nameof(Granted), Flags).MakeGenericMethod(outcomeType));
                var deferred = 0;
                Action onDeferred = () => deferred++;
                Assert.That(controllerType.GetMethod("Open").Invoke(controller, new object[] { choose, onDeferred }), Is.EqualTo(true));
                Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("Pause"));
                controllerType.GetMethod("CloseAndDefer").Invoke(controller, null);
                Assert.That(deferred, Is.EqualTo(1));
                Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("Play"));
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }

        private static T Granted<T>(int index) => (T)Enum.Parse(typeof(T), "Granted");
    }
}
#endif
