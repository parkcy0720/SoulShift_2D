using System;
using System.IO;
using System.Linq;
using System.Text;
using SoulShift.EditorTools;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EnemySkillVfxChecks
{
    public static void Run()
    {
        try
        {
            EnemySkillVfxAssetSetup.Apply();
            for (int i = 0; i < 12; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySkillVfxAssetSetup.Root + "/Prefabs/" + EnemySkillVfxAssetSetup.Ids[i] + ".prefab");
                if (prefab == null) throw new Exception("Prefab missing " + i);
                var instance = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var vfx = instance.GetComponent<EnemySkillVfx>();
                    if (vfx == null || (int)vfx.Kind != i || vfx.Primary == null) throw new Exception("Wrong kind / primary " + i);
                    if (instance.GetComponentsInChildren<Collider2D>(true).Length != 0 || instance.GetComponentsInChildren<Rigidbody2D>(true).Length != 0)
                        throw new Exception("Visual prefab must not add gameplay physics");
                    vfx.enabled = false;
                    vfx.Sample(0.21f);
                    string first = Snapshot(instance);
                    vfx.Sample(0.57f);
                    string second = Snapshot(instance);
                    if (first == second) throw new Exception("Static sequence " + vfx.Kind);
                    vfx.Stop();
                    if (instance.GetComponentsInChildren<SpriteRenderer>(true).Any(s => s.enabled)) throw new Exception("Stop leaked particles " + i);
                    Debug.Log("ENEMY_SKILL_SEQUENCE_PASS " + vfx.Kind);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            EditorApplication.delayCall += () => RenderGroup(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static string Snapshot(GameObject root)
    {
        var text = new StringBuilder();
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!renderer.enabled) continue;
            Vector3 p = renderer.transform.localPosition;
            Vector3 s = renderer.transform.localScale;
            if (float.IsNaN(p.x) || float.IsInfinity(s.x) || float.IsNaN(s.y)) throw new Exception("Nonfinite VFX transform");
            text.Append(renderer.sprite.name).Append(p.ToString("F3")).Append(s.ToString("F3")).Append(renderer.color.a.ToString("F3"));
        }
        return text.ToString();
    }

    private static void RenderGroup(int group)
    {
        try
        {
            var gallery = EnemySkillVfxAssetSetup.CreateGallery(group, out var camera);
            string form = EnemySkillVfxAssetSetup.Forms[group];
            string output = "output/enemy-skill-vfx-v1/Frames/" + form;
            Directory.CreateDirectory(output);
            var rt = new RenderTexture(960, 320, 24);
            var frame = new Texture2D(960, 320, TextureFormat.RGB24, false);
            camera.targetTexture = rt;
            for (int i = 0; i < 64; i++)
            {
                gallery.Sample(i / 64f);
                camera.Render();
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, 960, 320), 0, 0);
                frame.Apply();
                File.WriteAllBytes(output + "/frame_" + i.ToString("000") + ".png", frame.EncodeToPNG());
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(frame);
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("ENEMY_SKILL_FRAMES_PASS " + form + " 64 frames / 960x320");
            if (group < 3) EditorApplication.delayCall += () => RenderGroup(group + 1);
            else
            {
                AssetDatabase.SaveAssets();
                var reopened = EditorSceneManager.OpenScene(EnemySkillVfxAssetSetup.Root + "/Scenes/EnemySkills_knight.unity");
                var savedEffects = reopened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EnemySkillVfx>(true)).ToArray();
                if (savedEffects.Length != 3 || savedEffects.Select(effect => effect.transform.position.x).Distinct().Count() != 3)
                    throw new Exception("Saved scene lost its three preview positions");
                Debug.Log("ENEMY_SKILL_VFX_ALL_PASS: 12 dynamic sequences, clean stop, 4 saved demo scenes, 256 rendered frames.");
                EditorApplication.Exit(0);
            }
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
