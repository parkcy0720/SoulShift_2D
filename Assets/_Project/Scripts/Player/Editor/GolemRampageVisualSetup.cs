using System.Collections.Generic;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>골렘 거석 폭주 연출 시트(Golem_BoulderRampage v2)를 Player Prefab의 GolemRampageVisual에 연결한다(#299). 다시 실행해도 안전하다.</summary>
    public static class GolemRampageVisualSetup
    {
        private const string ArtRoot = "Assets/_Project/Art/SkillVfx/Golem_BoulderRampage";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        [MenuItem("Tools/SoulShift/Art/Apply Golem Rampage Visual")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode before applying.");

            // 아트 담당이 이미 잘라 둔 스프라이트 이름(예: Golem_BoulderRampage_Start_v2_S_00)을 그대로 읽는다. 다시 자르지 않는다.
            var roll = Load("Roll", i => $"Golem_BoulderRampage_Roll_v2_Loop_{i:00}", 6);
            var start = LoadDirectional("Start");
            var end = LoadDirectional("End");
            var trail = LoadDirectional("Trail");
            var impact = LoadDirectional("Impact");

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var visual = root.GetComponent<GolemRampageVisual>() ?? root.AddComponent<GolemRampageVisual>();
                var so = new SerializedObject(visual);
                SetSprites(so.FindProperty("rollFrames"), roll);
                SetSprites(so.FindProperty("startFrames"), start);
                SetSprites(so.FindProperty("endFrames"), end);
                SetSprites(so.FindProperty("trailFrames"), trail);
                SetSprites(so.FindProperty("impactFrames"), impact);
                so.ApplyModifiedProperties();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"[GolemRampageVisual] 연결 완료: Roll {roll.Length}, Start {start.Length}, End {end.Length}, Trail {trail.Length}, Impact {impact.Length}");
        }

        private static Sprite[] LoadDirectional(string kind)
        {
            var result = new List<Sprite>();
            foreach (var direction in Directions)
                result.AddRange(Load(kind, i => $"Golem_BoulderRampage_{kind}_v2_{direction}_{i:00}", 5));
            return result.ToArray();
        }

        private static Sprite[] Load(string kind, System.Func<int, string> name, int count)
        {
            string path = $"{ArtRoot}/Golem_BoulderRampage_{kind}_v2.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            return Enumerable.Range(0, count).Select(i =>
            {
                if (!sprites.TryGetValue(name(i), out var sprite)) throw new System.InvalidOperationException($"스프라이트 없음: {name(i)} ({path})");
                return sprite;
            }).ToArray();
        }

        private static void SetSprites(SerializedProperty array, Sprite[] sprites)
        {
            array.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
