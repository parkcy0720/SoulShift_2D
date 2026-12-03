using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoulShift.UI.EditorTools
{
    /// <summary>웨이브 경고(#681) Resources 프리팹을 만든다. 화면은 실행 중 WaveWarningView가 그리고, 프리팹은 글꼴 연결만 가진다.</summary>
    public static class WaveWarningPrefabBuilder
    {
        public const string PrefabPath = "Assets/_Project/Scripts/UI/WaveWarning/Resources/WaveWarning/WaveWarning.prefab";

        [MenuItem("Tools/SoulShift/UI/Build Wave Warning Prefab", priority = 40)]
        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var root = new GameObject("WaveWarning");
            try
            {
                var view = root.AddComponent<WaveWarningView>();
                var so = new SerializedObject(view);
                so.FindProperty("titleFont").objectReferenceValue = LoadFont("Assets/_Project/Art/UI/Fonts/Galmuri11.ttf");
                so.FindProperty("lineFont").objectReferenceValue = LoadFont("Assets/_Project/Art/UI/Fonts/Galmuri11.ttf");
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[WaveWarning] " + PrefabPath + " 을(를) 만들었습니다.");
        }

        private static Font LoadFont(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font == null) throw new System.InvalidOperationException("[WaveWarning] 글꼴이 없습니다: " + path);
            return font;
        }
    }
}
