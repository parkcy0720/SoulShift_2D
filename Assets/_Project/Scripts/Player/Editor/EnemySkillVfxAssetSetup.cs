using System;
using System.IO;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.EditorTools
{
    public static class EnemySkillVfxAssetSetup
    {
        public const string Root = "Assets/_Project/Art/EnemySkillVfx/v1";
        public static readonly string[] Ids =
        {
            "Knight_GhostSwords", "Knight_SwordWave", "Knight_SwordRain",
            "Mage_ChainLightning", "Mage_WanderingEmber", "Mage_FrostField",
            "Assassin_FourWayDaggers", "Assassin_ShadowPursuit", "Assassin_DeathMark",
            "Golem_EarthPulse", "Golem_SeismicDrop", "Golem_BoulderThrow"
        };
        private static readonly string[] Titles =
        {
            "GHOST SWORDS", "SWORD WAVE", "SWORD RAIN", "CHAIN LIGHTNING", "WANDERING EMBER", "FROST FIELD",
            "FOUR-WAY DAGGERS", "SHADOW PURSUIT", "DEATH MARK", "EARTH PULSE", "SEISMIC DROP", "BOULDER THROW"
        };
        public static readonly string[] Forms = { "knight", "mage", "assassin", "golem" };

        [MenuItem("Tools/SoulShift/Art/Build Enemy Skill VFX (12)")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            foreach (string folder in new[] { "Materials", "Prefabs", "Scenes" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            string materialPath = Root + "/Materials/EnemySkillVfx_Unlit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) throw new Exception("URP 2D unlit shader missing");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var sprites = new Sprite[Ids.Length];
            for (int i = 0; i < Ids.Length; i++) sprites[i] = ImportSprite(Ids[i]);
            var warning = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/CombatFeedback/v1/Sprites/Telegraph_Impact.png");
            if (warning == null) throw new Exception("Existing impact warning asset missing");
            for (int i = 0; i < Ids.Length; i++)
            {
                Sprite secondary = sprites[i];
                if (i == 2) secondary = sprites[1];
                if (i == 7 || i == 8) secondary = sprites[6];
                if (i == 10) secondary = sprites[9];
                if (i == 11) secondary = sprites[10];
                var root = new GameObject(Ids[i]);
                try
                {
                    var vfx = root.AddComponent<EnemySkillVfx>();
                    vfx.Configure((EnemySkillVfxKind)i, sprites[i], secondary, warning, material);
                    vfx.Sample(0.35f);
                    PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + Ids[i] + ".prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ENEMY_SKILL_VFX_ASSETS_PASS: 12 transparent 128px sprites, 12 pooled visual-only prefabs, 32 PPU / Point / no gameplay components.");
        }

        private static Sprite ImportSprite(string id)
        {
            string path = Root + "/Sprites/" + id + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.maxTextureSize = 128;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture.width != 128 || texture.height != 128) throw new Exception(id + ": dimensions invalid");
            var pixels = texture.GetPixels32();
            if (pixels.Count(p => p.a < 8) < pixels.Length / 5 || !pixels.Any(p => p.a > 128))
                throw new Exception(id + ": transparent alpha / visible pixels invalid");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = false;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null || Mathf.Abs(sprite.pixelsPerUnit - 32) > 0.01f || sprite.bounds.size.x > 4.01f)
                throw new Exception(id + ": physical size mismatch");
            return sprite;
        }

        public static EnemySkillVfxGallery CreateGallery(int group, out Camera camera)
        {
            if (group < 0 || group > 3) throw new ArgumentOutOfRangeException(nameof(group));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/EnemySkillVfx_Unlit.mat");
            var effects = new EnemySkillVfx[3];
            var casters = new SpriteRenderer[3];
            var targets = new SpriteRenderer[3];
            var casterIdle = LoadIdle(Forms[group]);
            var targetIdle = LoadIdle("knight");
            var head = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Characters/PlayerIdentity/SoulHead_Round_v2.png");
            for (int i = 0; i < 3; i++)
            {
                float center = (i - 1) * 5.2f;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + Ids[group * 3 + i] + ".prefab");
                var effectRoot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                effectRoot.transform.position = new Vector3(center - 0.9f, 0, 0);
                effects[i] = effectRoot.GetComponent<EnemySkillVfx>();
                casters[i] = Actor(Forms[group] + "_Caster", casterIdle[0], material, new Vector2(center - 0.9f, 0), group == 2 ? 0.42f : 0.48f);
                targets[i] = Actor("Player_Target", targetIdle[0], material, new Vector2(center + 1.1f, 0), 0.42f);
                Actor("Player_Soul_Head", head, material, new Vector2(center + 1.1f, 0.72f), 0.19f);
                if (i == 0 && group == 1 || i >= 1 && group == 2)
                {
                    Actor("Secondary_Target", head, material, new Vector2(center + 1.4f, 0.7f), 0.24f);
                    Actor("Third_Target", head, material, new Vector2(center + 0.6f, -0.65f), 0.24f);
                }
                Label(Titles[group * 3 + i], new Vector2(center, 2.3f));
            }
            var gallery = new GameObject("Skill_VFX_Showcase").AddComponent<EnemySkillVfxGallery>();
            gallery.Configure(effects, casters, targets, casterIdle, targetIdle);
            gallery.Sample(0.35f);
            foreach (var effect in effects)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(effect.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(effect);
                foreach (var renderer in effect.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
                }
            }
            camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.045f, 0.07f, 0.06f);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.tag = "MainCamera";
            if (!EditorSceneManager.SaveScene(scene, Root + "/Scenes/EnemySkills_" + Forms[group] + ".unity"))
                throw new Exception("Could not save VFX showcase scene");
            return gallery;
        }

        private static Sprite[] LoadIdle(string form)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(CharacterSpriteSetup.ArtRoot + "/" + form + "_idle_8dir.png").OfType<Sprite>().ToDictionary(s => s.name);
            return Enumerable.Range(0, 4).Select(i => sprites[form + "_idle_8dir_" + i]).ToArray();
        }

        private static SpriteRenderer Actor(string name, Sprite sprite, Material material, Vector2 position, float scale)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 0;
            renderer.transform.position = position;
            renderer.transform.localScale = Vector3.one * scale;
            if (sprite != null)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetTexture("_MainTex", sprite.texture);
                renderer.SetPropertyBlock(properties);
            }
            return renderer;
        }

        private static void Label(string value, Vector2 position)
        {
            var text = new GameObject("Label_" + value).AddComponent<TextMesh>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = 0.05f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.9f, 0.85f);
            text.transform.position = position;
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.GetComponent<MeshRenderer>().sortingOrder = 100;
        }
    }
}
