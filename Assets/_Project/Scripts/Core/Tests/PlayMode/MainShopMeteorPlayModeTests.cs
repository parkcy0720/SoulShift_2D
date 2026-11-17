#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>Main에 배치한 상점 메테오 실행기(#417)가 Main 카메라로 시전되고, 새 판에서 운석이 남지 않는다.</summary>
    public class MainShopMeteorPlayModeTests
    {
        private static Type Find(string fullName, string assembly) => Type.GetType(fullName + ", " + assembly, true);

        [UnityTest]
        public IEnumerator Main_ShopMeteorCastsWithMainCamera_AndNewRunClearsInFlightMeteors()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var meteorType = Find("SoulShift.ShopEffects.ShopMeteorEffect", "SoulShift.ShopEffects");
                var meteors = Object.FindObjectsByType(meteorType, FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(meteors.Length, Is.EqualTo(1), "Main에는 메테오 실행기가 하나다.");
                var meteor = (Component)meteors[0];
                Assert.That(meteor.GetComponent(Find("SoulShift.Integration.ShopEffectRunResetBinding", "Assembly-CSharp")), Is.Not.Null,
                    "새 판 정리 연결이 Scene에 배치돼 있다.");

                var flowType = Find("SoulShift.Core.GameFlow", "Assembly-CSharp");
                var flow = Object.FindFirstObjectByType(flowType);
                Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
                yield return null;

                Assert.That(Call(meteor, "Cast"), Is.EqualTo(true), "Main 카메라 범위로 시전된다.");
                Call(meteor, "Advance", 0.2f); // 첫 운석들이 떨어지는 중
                Assert.That(Get<int>(meteor, "ActiveRunCount"), Is.EqualTo(1));
                Assert.That(CountObjects("ShopMeteorBody"), Is.GreaterThan(0), "떨어지는 운석이 보인다.");

                Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
                Assert.That(Call(flow, "StartGame"), Is.EqualTo(true), "게임 오버 → 재시작은 새 판(RunResetRequested)이다.");
                yield return null;

                Assert.That(Get<int>(meteor, "ActiveRunCount"), Is.EqualTo(0), "새 판에서 진행 중인 시전이 지워진다.");
                Assert.That(CountObjects("ShopMeteorBody"), Is.EqualTo(0), "새 판에 이전 판 운석이 남지 않는다.");
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }

        private static int CountObjects(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(t => t.name == name);

        private static object Call(object target, string method, params object[] args)
        {
            var types = args.Select(a => a.GetType()).ToArray();
            var info = target.GetType().GetMethod(method, types);
            Assert.That(info, Is.Not.Null, method);
            return info.Invoke(target, args);
        }

        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);
    }
}
#endif
