using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.EditorTools
{
    /// <summary>생성 캐릭터 시트를 고정 셀로 분할하고, 재실행 가능한 애니메이션 에셋을 만든다.</summary>
    public static class CharacterSpriteSetup
    {
        public const string ArtRoot = "Assets/_Project/Art/Characters/Generated/Walk8Direction_v1";
        public const string AnimationRoot = "Assets/_Project/Animations/Characters";
        private static readonly string[] Forms = { "soul", "knight", "mage", "assassin", "golem" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        // 플레이어 연결은 이 기능 전용 테스트 Scene에만 적용한다. 열려 있는 다른(통합) Scene은 수정하지 않는다.
        public const string PlayerTestScenePath = "Assets/Scenes/Test/PlayerTest.unity";

        [MenuItem("Tools/SoulShift/Art/Apply Character Sprites (PlayerTest)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before applying sprite assets.");
            var controllers = new Dictionary<string, AnimatorController>();
            foreach (string form in Forms)
            {
                foreach (string motion in new[] { "idle", "walk" }) ImportSheet(form, motion);
                string folder = AnimationRoot + "/" + form;
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
                string controllerPath = folder + "/" + form + ".controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (string motion in new[] { "idle", "walk" })
                {
                    var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath(form, motion)).OfType<Sprite>()
                        .ToDictionary(s => s.name, s => s);
                    float fps = motion == "idle" ? 4f : form == "soul" ? 6f : 8f;
                    for (int row = 0; row < 8; row++)
                    {
                        string stateName = (motion == "idle" ? "Idle_" : "Walk_") + Directions[row];
                        string clipPath = folder + "/" + stateName + ".anim";
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
                        var frames = Enumerable.Range(0, 4)
                            .Select(frame => sprites[form + "_" + motion + "_8dir_" + (row * 4 + frame)]).ToArray();
                        ConfigureLoopClip(clip, frames, fps);
                        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
                        if (state == null) state = machine.AddState(stateName);
                        state.motion = clip;
                        if (stateName == "Idle_S") machine.defaultState = state;
                    }
                }
                EditorUtility.SetDirty(controller);
                controllers.Add(form, controller);
                CreateVisualPrefab(form, controller);
            }

            // PlayerTest가 이미 열려 있으면 그대로 쓰고(저장은 검토 후 직접), 닫혀 있으면 겹쳐 열어 적용·저장한 뒤 닫는다.
            var scene = SceneManager.GetSceneByPath(PlayerTestScenePath);
            bool openedByTool = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(PlayerTestScenePath, OpenSceneMode.Additive);
                openedByTool = true;
            }

            int players = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var player in root.GetComponentsInChildren<PlayerMovement>(true))
            {
                if (player.GetComponent<PlayerStateController>() == null) continue;
                var go = player.gameObject;
                var renderer = go.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(go);
                Undo.RecordObject(renderer, "Apply character sprites");
                renderer.sprite = FirstSprite("soul");
                renderer.color = Color.white;
                var animator = go.GetComponent<Animator>();
                if (animator == null) animator = Undo.AddComponent<Animator>(go);
                Undo.RecordObject(animator, "Apply character animator");
                animator.runtimeAnimatorController = controllers["soul"];
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var driver = go.GetComponent<PlayerSpriteAnimator>();
                if (driver == null) driver = Undo.AddComponent<PlayerSpriteAnimator>(go);
                var serialized = new SerializedObject(driver);
                serialized.FindProperty("targetAnimator").objectReferenceValue = animator;
                var list = serialized.FindProperty("forms");
                list.arraySize = Forms.Length + 1;
                for (int i = 0; i < Forms.Length; i++)
                {
                    var entry = list.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("bodyId").stringValue = Forms[i];
                    entry.FindPropertyRelative("controller").objectReferenceValue = controllers[Forms[i]];
                }
                // Existing PlayerTest data uses this ID; do not alter gameplay data to match the art.
                var alias = list.GetArrayElementAtIndex(Forms.Length);
                alias.FindPropertyRelative("bodyId").stringValue = "test_knight";
                alias.FindPropertyRelative("controller").objectReferenceValue = controllers["knight"];
                serialized.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                PrefabUtility.RecordPrefabInstancePropertyModifications(driver);
                EditorSceneManager.MarkSceneDirty(go.scene);
                players++;
            }
            if (openedByTool)
            {
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Character sprites applied: 10 sheets, 80 clips, 5 controllers, 5 visual prefabs, {players} player(s) in {PlayerTestScenePath}."
                + (openedByTool ? " Scene saved." : " Save the scene after reviewing."));
        }

        // 각 Sprite를 정확히 한 프레임씩 유지한다. 첫 Sprite를 종료 키로 중복 추가하지 않는다.
        internal static void ConfigureLoopClip(AnimationClip clip, Sprite[] frames, float fps)
        {
            if (frames == null || frames.Length != 4 || frames.Any(frame => frame == null))
                throw new ArgumentException("A character loop requires four valid sprites.", nameof(frames));
            if (fps <= 0f || float.IsNaN(fps) || float.IsInfinity(fps))
                throw new ArgumentOutOfRangeException(nameof(fps));

            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int frame = 0; frame < frames.Length; frame++)
                keys[frame] = new ObjectReferenceKeyframe { time = frame / fps, value = frames[frame] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        private static string SheetPath(string form, string motion) => ArtRoot + "/" + form + "_" + motion + "_8dir.png";

        private static void ImportSheet(string form, string motion)
        {
            string path = SheetPath(form, motion);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            int cell = form == "soul" ? 64 : 128;
            var rects = new List<SpriteRect>();
            for (int row = 0; row < 8; row++) for (int column = 0; column < 4; column++)
            {
                string name = form + "_" + motion + "_8dir_" + (row * 4 + column);
                rects.Add(new SpriteRect { name = name, rect = new Rect(column * cell, (7 - row) * cell, cell, cell),
                    alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f),
                    spriteID = previous.TryGetValue(name, out var id) ? id : GUID.Generate() });
            }
            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static Sprite FirstSprite(string form) => AssetDatabase.LoadAllAssetsAtPath(SheetPath(form, "idle"))
            .OfType<Sprite>().First(s => s.name == form + "_idle_8dir_0");

        private static void CreateVisualPrefab(string form, AnimatorController controller)
        {
            const string folder = "Assets/_Project/Prefabs/Characters/Generated";
            Directory.CreateDirectory(folder);
            var root = new GameObject(form + "_Visual");
            try
            {
                root.AddComponent<SpriteRenderer>().sprite = FirstSprite(form);
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + form + "_Visual.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
