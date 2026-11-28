using System.Collections.Generic;
using System.IO;
using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 육체 공격 이펙트 그림이 중심에서 가장 멀리 닿는 거리(유닛)를 재서 Player Prefab의 BodyAttackEffect.fxReach에 적는다.
    /// 런타임은 이 값으로 이펙트 크기를 실제 판정 거리(기사·골렘 판정 반경 BodyDefinition.AttackRange)에 맞춘다. 다시 실행해도 안전하다.
    /// </summary>
    public static class BodyAttackFxFit
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const byte AlphaThreshold = 40;

        /// <summary>새 기사·골렘 이펙트(v2)를 연결하고, 50스택 스킨에 복사한 뒤, 닿는 거리를 잰다. 다시 실행해도 안전하다.</summary>
        [MenuItem("Tools/SoulShift/Art/Apply Body Attack Fx v2 (Knight, Golem)")]
        public static void ApplyV2()
        {
            BodyAttackSpriteSetup.ApplyKnight();
            BodyAttackSpriteSetup.ApplyGolem();
            PossessionStackSkinSetup.Apply();
            Apply();
        }

        [MenuItem("Tools/SoulShift/Art/Fit Body Attack Fx Reach")]
        public static void Apply()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var effect = root.GetComponent<BodyAttackEffect>();
                if (effect == null)
                {
                    Debug.LogError("Player.prefab에 BodyAttackEffect가 없습니다.");
                    return;
                }

                var so = new SerializedObject(effect);
                var visuals = so.FindProperty("visuals");
                var cache = new Dictionary<string, Texture2D>();
                for (int i = 0; i < visuals.arraySize; i++)
                {
                    var element = visuals.GetArrayElementAtIndex(i);
                    var frames = element.FindPropertyRelative("fxFrames");
                    float reach = 0f;
                    for (int f = 0; f < frames.arraySize; f++)
                    {
                        if (frames.GetArrayElementAtIndex(f).objectReferenceValue is Sprite sprite)
                            reach = Mathf.Max(reach, Reach(sprite, cache));
                    }

                    element.FindPropertyRelative("fxReach").floatValue = reach;
                    Debug.Log($"[BodyAttackFxFit] {element.FindPropertyRelative("bodyId").stringValue}: fxReach {reach:0.00}");
                }

                so.ApplyModifiedProperties();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>스프라이트 칸 중심에서 불투명 픽셀까지 가장 먼 거리(유닛). 그림이 없으면 0.</summary>
        internal static float Reach(Sprite sprite, Dictionary<string, Texture2D> cache)
        {
            var path = AssetDatabase.GetAssetPath(sprite.texture);
            if (!cache.TryGetValue(path, out var readable))
            {
                // 가져오기 설정(읽기 가능 여부)을 건드리지 않으려고 파일을 직접 읽는다.
                readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                readable.LoadImage(File.ReadAllBytes(path));
                cache[path] = readable;
            }

            var rect = sprite.rect;
            var center = rect.center;
            float max = 0f;
            int x0 = Mathf.RoundToInt(rect.x), y0 = Mathf.RoundToInt(rect.y);
            int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
            var pixels = readable.GetPixels32();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[(y0 + y) * readable.width + x0 + x].a <= AlphaThreshold) continue;
                    float dx = x0 + x + 0.5f - center.x, dy = y0 + y + 0.5f - center.y;
                    max = Mathf.Max(max, Mathf.Sqrt(dx * dx + dy * dy));
                }
            }

            return max / sprite.pixelsPerUnit;
        }
    }
}
