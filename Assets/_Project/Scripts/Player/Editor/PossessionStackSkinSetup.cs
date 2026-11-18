using System.IO;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 50스택 스킨 시트(PossessionStackSkins_v1)를 분할해 육체별 스킨 애니메이터 컨트롤러를 만들고,
    /// Player Prefab의 PlayerSpriteAnimator·BodyAttackEffect·PossessionEffect에 "{육체}_stack50" 외형을 등록한다(#426). 다시 실행해도 안전하다.
    /// </summary>
    public static class PossessionStackSkinSetup
    {
        private const string ArtRoot = "Assets/_Project/Art/Characters/Generated/PossessionStackSkins_v1";
        private const string AnimationRoot = "Assets/_Project/Animations/Characters";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const int Cell = 128;
        private static readonly string[] Bodies = { "knight", "mage", "assassin", "golem" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        [MenuItem("Tools/SoulShift/Art/Apply Possession Stack Skins (50)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode before applying skins.");

            var controllers = Bodies.ToDictionary(b => b, BuildController);
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                ApplyForms(root, controllers);
                ApplyAttack(root);
                ApplyPossession(root);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[PossessionStackSkin] 50스택 스킨 4종 연결 완료 (대기·이동·공격·빙의).");
        }

        private static string Sheet(string body, string motion) => $"{ArtRoot}/{body}_stack50_{motion}_8dir.png";

        private static Sprite[] Slice(string body, string motion, int columns) =>
            SoulAttackSpriteSetup.SliceSheet(Sheet(body, motion), $"{body}_stack50_{motion}_8dir", Cell, columns, 8);

        private static AnimatorController BuildController(string body)
        {
            string skin = PossessionStackSkin.SkinId(body);
            string folder = $"{AnimationRoot}/{skin}";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            string path = $"{folder}/{skin}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;

            foreach (var motion in new[] { "idle", "walk" })
            {
                var sprites = Slice(body, motion, 4);
                float fps = motion == "idle" ? 4f : 8f;
                for (int row = 0; row < 8; row++)
                {
                    string stateName = (motion == "idle" ? "Idle_" : "Walk_") + Directions[row];
                    string clipPath = $"{folder}/{stateName}.anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
                    CharacterSpriteSetup.ConfigureLoopClip(clip, sprites.Skip(row * 4).Take(4).ToArray(), fps);
                    var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName) ?? machine.AddState(stateName);
                    state.motion = clip;
                    if (stateName == "Idle_S") machine.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void ApplyForms(GameObject root, System.Collections.Generic.Dictionary<string, AnimatorController> controllers)
        {
            var animator = root.GetComponent<PlayerSpriteAnimator>();
            var so = new SerializedObject(animator);
            var forms = so.FindProperty("forms");
            foreach (var body in Bodies)
            {
                var source = Find(forms, "bodyId", body);
                var target = FindOrAdd(forms, "bodyId", PossessionStackSkin.SkinId(body));
                target.FindPropertyRelative("controller").objectReferenceValue = controllers[body];
                target.FindPropertyRelative("visualScale").floatValue = source != null ? source.FindPropertyRelative("visualScale").floatValue : 1f;
            }

            so.ApplyModifiedProperties();
        }

        private static void ApplyAttack(GameObject root)
        {
            var effect = root.GetComponent<BodyAttackEffect>();
            if (effect == null) return;
            var so = new SerializedObject(effect);
            var visuals = so.FindProperty("visuals");
            foreach (var body in Bodies)
            {
                var source = Find(visuals, "bodyId", body);
                if (source == null) continue;
                // 암살자는 표창을 던지는 몸동작(throw)이 공격 자세다. 나머지는 attack 시트.
                var pose = Slice(body, body == "assassin" ? "throw" : "attack", 6);
                var target = FindOrAdd(visuals, "bodyId", PossessionStackSkin.SkinId(body));
                // 이펙트·위치 설정은 원래 육체의 값을 그대로 복사하고, 몸동작만 스킨으로 바꾼다.
                CopyVisualSettings(source, target);
                SetSprites(target.FindPropertyRelative("poseFrames"), pose);
            }

            so.ApplyModifiedProperties();
        }

        private static void CopyVisualSettings(SerializedProperty source, SerializedProperty target)
        {
            target.FindPropertyRelative("poseColumns").intValue = source.FindPropertyRelative("poseColumns").intValue;
            var fx = source.FindPropertyRelative("fxFrames");
            var targetFx = target.FindPropertyRelative("fxFrames");
            targetFx.arraySize = fx.arraySize;
            for (int i = 0; i < fx.arraySize; i++)
                targetFx.GetArrayElementAtIndex(i).objectReferenceValue = fx.GetArrayElementAtIndex(i).objectReferenceValue;
            target.FindPropertyRelative("fxColumns").intValue = source.FindPropertyRelative("fxColumns").intValue;
            target.FindPropertyRelative("fxDirectional").boolValue = source.FindPropertyRelative("fxDirectional").boolValue;
            target.FindPropertyRelative("fxOffset").vector2Value = source.FindPropertyRelative("fxOffset").vector2Value;
            target.FindPropertyRelative("fxForwardOffset").floatValue = source.FindPropertyRelative("fxForwardOffset").floatValue;
            target.FindPropertyRelative("fxReach").floatValue = source.FindPropertyRelative("fxReach").floatValue;
        }

        private static void ApplyPossession(GameObject root)
        {
            var effect = root.GetComponent<PossessionEffect>();
            if (effect == null) return;
            var so = new SerializedObject(effect);
            var visuals = so.FindProperty("visuals");
            foreach (var body in Bodies)
            {
                var source = Find(visuals, "bodyId", body);
                var target = FindOrAdd(visuals, "bodyId", PossessionStackSkin.SkinId(body));
                SetSprites(target.FindPropertyRelative("riseFrames"), Slice(body, "possession", 6));
                target.FindPropertyRelative("feetOffsetY").floatValue =
                    source != null ? source.FindPropertyRelative("feetOffsetY").floatValue : -0.9f;
            }

            so.ApplyModifiedProperties();
        }

        private static SerializedProperty Find(SerializedProperty array, string key, string value)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative(key).stringValue == value) return element;
            }

            return null;
        }

        private static SerializedProperty FindOrAdd(SerializedProperty array, string key, string value)
        {
            var found = Find(array, key, value);
            if (found != null) return found;
            array.arraySize++;
            var added = array.GetArrayElementAtIndex(array.arraySize - 1);
            added.FindPropertyRelative(key).stringValue = value;
            return added;
        }

        private static void SetSprites(SerializedProperty array, Sprite[] sprites)
        {
            array.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
