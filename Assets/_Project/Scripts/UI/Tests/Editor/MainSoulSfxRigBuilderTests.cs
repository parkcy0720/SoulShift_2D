using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// MainSceneBuilder의 효과음 묶음 배치(#440 리뷰): 관리 대상 리그의 중복만 정리하고,
    /// 다른 위치의 SoulSfx는 지우지 않은 채 오류로 멈춘다. 빈 임시 Scene에서만 실행한다(Main은 열지 않는다).
    /// </summary>
    public class MainSoulSfxRigBuilderTests
    {
        private const string RigPath = "Assets/_Project/Scripts/Player/Resources/SoulSfxRig.prefab";
        private static readonly Type SoulSfx = Type.GetType("SoulShift.Player.SoulSfx, Assembly-CSharp", true);

        private static void Build()
        {
            var builder = Type.GetType("SoulShift.Core.EditorTools.MainSceneBuilder, Assembly-CSharp-Editor", true);
            var method = builder.GetMethod("BuildSoulSfxRig", BindingFlags.NonPublic | BindingFlags.Static);
            try { method.Invoke(null, null); }
            catch (TargetInvocationException error) { throw error.InnerException; }
        }

        private static int CountSoulSfx() => Object.FindObjectsByType(SoulSfx, FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        private static GameObject PlaceRig()
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
            rig.name = "SoulSfxRig";
            return rig;
        }

        [SetUp]
        public void Setup() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void Teardown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void EmptyScene_PlacesOneRigAndRepeatKeepsIt()
        {
            Build();
            Assert.That(CountSoulSfx(), Is.EqualTo(1));
            var rig = Object.FindObjectsByType(SoulSfx, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Single().gameObject;
            Build();
            Assert.That(CountSoulSfx(), Is.EqualTo(1), "다시 실행해도 하나다.");
            Assert.That(rig == null, Is.False, "이미 있는 리그는 그대로 둔다.");
        }

        [Test]
        public void DuplicateManagedRigs_KeepOnlyOne()
        {
            var first = PlaceRig();
            PlaceRig();
            Build();
            Assert.That(CountSoulSfx(), Is.EqualTo(1), "관리 대상 리그의 중복만 정리한다.");
            Assert.That(first == null, Is.False, "앞의 리그를 남긴다.");
        }

        [Test]
        public void ForeignSoulSfx_IsPreservedAndBuildStopsWithError()
        {
            var rig = PlaceRig();
            var other = new GameObject("AudioManager");
            other.AddComponent(SoulSfx);
            var child = new GameObject("Child");
            child.transform.SetParent(other.transform);

            var error = Assert.Throws<InvalidOperationException>(Build);
            Assert.That(error.Message, Does.Contain("AudioManager"), "어느 오브젝트가 막았는지 알려 준다.");
            Assert.That(other == null, Is.False, "관리 대상이 아닌 오브젝트를 지우지 않는다.");
            Assert.That(child == null, Is.False, "그 자식도 그대로다.");
            Assert.That(rig == null, Is.False);
            Assert.That(CountSoulSfx(), Is.EqualTo(2), "멈출 때는 아무것도 지우지 않는다.");
        }

        [Test]
        public void RigNestedUnderAnotherObject_IsNotTreatedAsManaged()
        {
            var parent = new GameObject("Holder");
            var nested = PlaceRig();
            nested.transform.SetParent(parent.transform);

            Assert.Throws<InvalidOperationException>(Build, "최상위가 아닌 리그는 관리 대상으로 보지 않고 멈춘다.");
            Assert.That(nested == null, Is.False);
            Assert.That(parent == null, Is.False);
        }
    }
}
