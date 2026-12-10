using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player.EditorTools
{
    [CustomEditor(typeof(SoulMonologueView))]
    public sealed class SoulMonologueViewEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var view = (SoulMonologueView)target;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("대사별 버튼으로 문구와 자동 크기를 확인합니다. 편집 중에는 표시를 유지합니다. 육체·영혼 모두 머리 위를 따라갑니다. Head Offset과 Maximum Width는 640×360 UI 단위입니다. 게임 중 표시 조건은 전용 SoulMonologueController가 관리합니다. Play 중 변경은 종료하면 원복됩니다.", MessageType.Info);
            if (view.Lines != null)
            {
                for (var i = 0; i < view.Lines.Length; i++)
                {
                    var line = view.Lines[i];
                    if (line != null && GUILayout.Button("미리보기: " + line.id))
                    {
                        Undo.RegisterFullObjectHierarchyUndo(view.gameObject, "Preview Soul Monologue");
                        view.Preview(i);
                        EditorUtility.SetDirty(view);
                        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
                        SceneView.RepaintAll();
                    }
                }
            }
            if (GUILayout.Button("혼잣말 숨기기")) view.Hide();
        }

        [MenuItem("Tools/SoulShift/Player/Soul Monologue/1. Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("영혼 혼잣말", "Play를 종료한 뒤 실행해 주세요.", "확인");
                return;
            }
            const string scenePath = "Assets/Scenes/Test/SoulMonologueTest.unity";
            if (File.Exists(scenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(scenePath);
                SelectPreview();
                return;
            }
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/UI/Fonts/Galmuri9.ttf");
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/HUD.prefab");
            if (font == null || hud == null)
            {
                EditorUtility.DisplayDialog("영혼 혼잣말", "기존 HUD 또는 Galmuri9 폰트를 찾을 수 없습니다.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f, .10f, .085f);
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            // HUD는 원본 자산을 수정하지 않고 비교용 인스턴스만 표시한다.
            var hudCanvas = new GameObject("HUDReferenceCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            hudCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var hudScaler = hudCanvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            hudScaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hudScaler.referenceResolution = new Vector2(640f, 360f);
            hudScaler.matchWidthOrHeight = .5f;
            var hudPreview = (GameObject)PrefabUtility.InstantiatePrefab(hud, hudCanvas.transform);
            var hudRect = hudPreview.GetComponent<RectTransform>();
            hudRect.anchorMin = Vector2.zero;
            hudRect.anchorMax = Vector2.one;
            hudRect.offsetMin = hudRect.offsetMax = Vector2.zero;
            hudPreview.name = "HUD_ReferenceOnly";
            foreach (var behaviour in hudPreview.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(behaviour is UnityEngine.EventSystems.UIBehaviour)) behaviour.enabled = false;
            }
            var root = new GameObject("SoulMonologuePreview", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 20;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            var panel = new GameObject("MonologuePanel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            panel.transform.SetParent(root.transform, false);
            var label = new GameObject("MonologueText", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            label.transform.SetParent(panel.transform, false);
            var view = root.AddComponent<SoulMonologueView>();
            view.Initialize((RectTransform)panel.transform, panel.GetComponent<UnityEngine.UI.Image>(), label.GetComponent<UnityEngine.UI.Text>(), font);
            view.Preview(0);
            Directory.CreateDirectory("Assets/Scenes/Test");
            EditorSceneManager.SaveScene(scene, scenePath);
            Selection.activeGameObject = root;
        }

        public const string RuntimePrefabPath = "Assets/_Project/Scripts/Player/SoulMonologue/Resources/SoulMonologue/SoulMonologue.prefab";
        private const string PanelPath = "Assets/_Project/Art/UI/HUD_BlackSilver_v1/SoulUI_BS_Panel_9Slice.png";

        [MenuItem("Tools/SoulShift/Player/Soul Monologue/3. Apply Approved Theme And Save Prefab")]
        public static void ApplyApprovedThemeAndSavePrefab()
        {
            if (EditorApplication.isPlaying) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/UI/Fonts/Galmuri9.ttf");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath);
            if (font == null || sprite == null) throw new System.InvalidOperationException("Galmuri9 또는 기존 은색 패널이 없습니다.");
            var root = new GameObject("SoulMonologue", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.pixelPerfect = true; canvas.sortingOrder = 20;
                var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(640, 360); scaler.matchWidthOrHeight = .5f;
                var panel = new GameObject("MonologuePanel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                panel.transform.SetParent(root.transform, false);
                var label = new GameObject("MonologueText", typeof(RectTransform), typeof(UnityEngine.UI.Text));
                label.transform.SetParent(panel.transform, false);
                var view = root.AddComponent<SoulMonologueView>();
                view.Initialize((RectTransform)panel.transform, panel.GetComponent<UnityEngine.UI.Image>(), label.GetComponent<UnityEngine.UI.Text>(), font);
                view.SetPanelSprite(sprite);
                root.AddComponent<SoulMonologueController>().Configure(view);
                Directory.CreateDirectory(Path.GetDirectoryName(RuntimePrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, RuntimePrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            var preview = Object.FindFirstObjectByType<SoulMonologueView>();
            if (preview != null && preview.gameObject.scene.path == "Assets/Scenes/Test/SoulMonologueTest.unity")
            {
                Undo.RegisterFullObjectHierarchyUndo(preview.gameObject, "Apply Approved Monologue Theme");
                preview.ResetDialogueDraft(); preview.SetPanelSprite(sprite);
                var settings = new SerializedObject(preview);
                settings.FindProperty("textColor").colorValue = new Color(.96f, .94f, .86f, 1f);
                settings.FindProperty("textPadding").vector2Value = new Vector2(8f, 6f);
                settings.ApplyModifiedPropertiesWithoutUndo();
                preview.Preview(0);
                EditorSceneManager.MarkSceneDirty(preview.gameObject.scene);
                EditorSceneManager.SaveScene(preview.gameObject.scene);
                Selection.activeGameObject = preview.gameObject;
            }
        }
        [MenuItem("Tools/SoulShift/Player/Soul Monologue/4. Save Preview Settings To Runtime Prefab")]
        public static void SavePreviewSettingsToRuntimePrefab()
        {
            if (EditorApplication.isPlaying) return;
            var preview = Object.FindFirstObjectByType<SoulMonologueView>();
            if (preview == null || preview.gameObject.scene.path != "Assets/Scenes/Test/SoulMonologueTest.unity")
                throw new System.InvalidOperationException("먼저 전용 미리보기 씬을 열어 주세요.");
            if (!File.Exists(RuntimePrefabPath)) throw new System.InvalidOperationException("먼저 메뉴 3으로 전용 프리팹을 생성해 주세요.");
            using (var scope = new PrefabUtility.EditPrefabContentsScope(RuntimePrefabPath))
            {
                var target = scope.prefabContentsRoot.GetComponent<SoulMonologueView>();
                var from = new SerializedObject(preview); var to = new SerializedObject(target);
                foreach (var name in new[] { "headOffset", "screenMargin", "tailSize", "panelTint", "outlineColor", "cornerRadius", "outlineWidth", "maximumWidth", "textPadding", "font", "fontSize", "textColor", "panelSprite", "framePixelScale", "displaySeconds", "lines" })
                    to.CopyFromSerializedProperty(from.FindProperty(name));
                to.ApplyModifiedPropertiesWithoutUndo(); target.Hide();
            }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/SoulShift/Player/Soul Monologue/2. Select Preview")]
        public static void SelectPreview()
        {
            var view = Object.FindFirstObjectByType<SoulMonologueView>();
            if (view != null) Selection.activeGameObject = view.gameObject;
        }
    }
}
