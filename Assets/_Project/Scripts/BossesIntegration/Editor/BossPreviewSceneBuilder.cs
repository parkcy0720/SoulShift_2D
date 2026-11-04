using System.IO;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 보스 등장·연출 미리보기 테스트 씬(Assets/Scenes/Test/BossPreviewTest.unity)을 만들고 여는 에디터 도구(#268).
    /// 씬은 카메라(게임과 같은 크기)·전체 조명·BossPreviewController뿐이며 Main.unity와 Build Settings는 건드리지 않는다.
    /// 메뉴: SoulShift/Boss/Open Preview Scene(씬을 열고 Play), SoulShift/Boss/Rebuild Preview Scene(씬을 다시 만든다, 재실행해도 같은 결과).
    /// </summary>
    public static class BossPreviewSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Test/BossPreviewTest.unity";
        private const string BossFolder = "Assets/_Project/Prefabs/Bosses/";
        private const string DefinitionFolder = "Assets/_Project/Data/Bosses/";
        private static readonly string[] Names = { "Boss_Mid1", "Boss_Mid2", "Boss_Final" };

        [MenuItem("SoulShift/Boss/Open Preview Scene")]
        public static void OpenAndPlay()
        {
            if (EditorApplication.isPlaying) return;
            if (!File.Exists(ScenePath)) Build();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("SoulShift/Boss/Rebuild Preview Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 카메라: Main과 같은 크기(640×360 기준, 타일 32px)와 픽셀 퍼펙트, 어두운 숲색 배경.
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 360f / 2f / 32f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.08f, 0.06f);
            camera.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<AudioListener>();
            var pixelPerfect = cameraObject.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = 32;
            pixelPerfect.refResolutionX = 640;
            pixelPerfect.refResolutionY = 360;

            // 2D 라이트가 없으면 Lit 스프라이트가 어둡게 나오므로 전체 조명을 하나 둔다.
            var lightObject = new GameObject("Global Light 2D");
            var light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            var controllerObject = new GameObject("BossPreviewController");
            controllerObject.transform.position = Vector3.zero;
            var controller = controllerObject.AddComponent<BossPreviewController>();
            var prefabs = new GameObject[Names.Length];
            var definitions = new BossDefinition[Names.Length];
            for (var i = 0; i < Names.Length; i++)
            {
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(BossFolder + Names[i] + ".prefab");
                definitions[i] = AssetDatabase.LoadAssetAtPath<BossDefinition>(DefinitionFolder + Names[i] + ".asset");
            }

            var data = new SerializedObject(controller);
            SetArray(data.FindProperty("bossPrefabs"), prefabs);
            SetArray(data.FindProperty("bossDefinitions"), definitions);
            data.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Boss preview scene saved: " + ScenePath);
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }
    }
}
