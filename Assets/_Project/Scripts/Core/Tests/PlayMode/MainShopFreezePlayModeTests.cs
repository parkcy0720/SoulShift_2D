#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>Main에 배치한 상점 얼리기 실행기(#418)가 메테오와 같은 오브젝트에 하나 있고, Main 카메라 화면 안의 적을 얼린다.</summary>
    public class MainShopFreezePlayModeTests
    {
        private static Type Find(string fullName, string assembly) => Type.GetType(fullName + ", " + assembly, true);

        [UnityTest]
        public IEnumerator Main_ShopFreezeSitsWithMeteor_AndFreezesEnemyOnMainCamera()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var freezeType = Find("SoulShift.ShopFreeze.ShopFreezeEffect", "SoulShift.ShopFreeze");
                var freezes = Object.FindObjectsByType(freezeType, FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(freezes.Length, Is.EqualTo(1), "Main에는 얼리기 실행기가 하나다.");
                var freeze = (Component)freezes[0];
                Assert.That(freeze.GetComponent(Find("SoulShift.ShopEffects.ShopMeteorEffect", "SoulShift.ShopEffects")), Is.Not.Null,
                    "메테오 실행기와 같은 ShopEffects 오브젝트에 있다.");

                var flow = Object.FindFirstObjectByType(Find("SoulShift.Core.GameFlow", "Assembly-CSharp"));
                Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
                yield return null;

                // 플레이어 가까이(화면 안)에 적 하나를 둔다.
                var player = GameObject.FindGameObjectWithTag("Player");
                var enemy = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"),
                    player.transform.position + new Vector3(2f, 0f, 0f), Quaternion.identity);
                yield return null;

                var args = new object[] { 0 };
                var cast = freezeType.GetMethods().First(m => m.Name == "Cast" && m.GetParameters().Length == 1);
                Assert.That(cast.Invoke(freeze, args), Is.EqualTo(true), "Main 카메라 범위를 읽어 시전된다.");
                Assert.That((int)args[0], Is.GreaterThanOrEqualTo(1), "화면 안 적을 얼린다.");
                var status = enemy.GetComponent(Find("SoulShift.Enemies.EnemyStatusEffects", "SoulShift.Enemies"));
                Assert.That(status.GetType().GetProperty("IsFrozen").GetValue(status), Is.EqualTo(true));
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
