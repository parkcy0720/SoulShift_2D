using System.IO;
using UnityEditor;
using UnityEngine;
using SoulShift.Enemies;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 적 투사체 프리팹과 단색 원형 플레이스홀더 스프라이트를 만든다. 재실행해도 같은 결과다.
    /// 실제 투사체 외형은 이번 범위가 아니다(임시값, TBD).
    /// </summary>
    public static class EnemyProjectileBuilder
    {
        public const string SpritePath = "Assets/_Project/Art/Enemies/EnemyProjectile_Circle.png";
        public const string PrefabPath = "Assets/_Project/Prefabs/Enemies/EnemyProjectile.prefab";

        private const int TextureSize = 32;
        private static readonly Color ProjectileColor = new Color(0.75f, 0.4f, 1f, 1f);

        [MenuItem("Tools/SoulShift/Enemies/Build Enemy Projectile Prefab")]
        public static void Build()
        {
            EnsureSprite();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);

            var root = new GameObject("EnemyProjectile");
            try
            {
                root.AddComponent<EnemyProjectile2D>();
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = ProjectileColor;
                renderer.sortingOrder = 50;
                // 스프라이트 폭 1유닛 기준으로 0.3유닛 크기로 보이게 한다.
                root.transform.localScale = Vector3.one * (0.3f / sprite.bounds.size.x);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        private static void EnsureSprite()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SpritePath));
            if (!File.Exists(SpritePath))
            {
                var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
                float radius = TextureSize * 0.5f;
                for (int y = 0; y < TextureSize; y++)
                {
                    for (int x = 0; x < TextureSize; x++)
                    {
                        float dx = x + 0.5f - radius;
                        float dy = y + 0.5f - radius;
                        bool inside = dx * dx + dy * dy <= radius * radius;
                        texture.SetPixel(x, y, inside ? Color.white : Color.clear);
                    }
                }

                File.WriteAllBytes(SpritePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceUpdate);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = TextureSize;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
