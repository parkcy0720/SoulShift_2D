#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>Main은 D가 배치한 SoulSfxRig 하나만 쓰고 자동 생성본이 겹치지 않는다(#326 배치 방침 ②).</summary>
    public class MainSoulSfxRigPlayModeTests
    {
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);

        [UnityTest]
        public IEnumerator Main_UsesPlacedSoulSfxRigWithoutAutoCreatedDuplicate()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var sfx = Object.FindObjectsByType(Find("Player.SoulSfx"), FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(sfx.Length, Is.EqualTo(1), "효과음 묶음은 하나다(배치본이 있으면 자동 생성하지 않는다).");
                var rig = ((Component)sfx[0]).gameObject;
                Assert.That(rig.name, Is.EqualTo("SoulSfxRig"), "Main에 배치한 SoulSfxRig를 쓴다.");
                Assert.That(rig.GetComponent(Find("Player.SoulSfxBindings")), Is.Not.Null);
                Assert.That(rig.GetComponent(Find("Player.SoulAmbientSfx")), Is.Not.Null);
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
