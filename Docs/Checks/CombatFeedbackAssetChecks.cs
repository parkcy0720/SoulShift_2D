using System;
using System.IO;
using System.Linq;
using SoulShift.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CombatFeedbackAssetChecks
{
    public static void Run()
    {
        try
        {
            CombatFeedbackAssetSetup.Apply();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var instances = new GameObject[6];
            for (int i = 0; i < instances.Length; i++)
            {
                string id = CombatFeedbackAssetSetup.Names[i];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CombatFeedbackAssetSetup.Root + "/Prefabs/" + id + ".prefab");
                if (prefab == null) throw new Exception(id + ": prefab missing");
                var instance = UnityEngine.Object.Instantiate(prefab);
                instances[i] = instance;
                instance.transform.position = new Vector3((i % 3 - 1) * 4.5f, i < 3 ? 2.3f : -2.2f, 0);
                instance.transform.localScale = Vector3.one * (i < 3 ? 0.85f : 1.5f);
                var animator = instance.GetComponentInChildren<Animator>();
                var clip = animator.runtimeAnimatorController.animationClips.Single();
                bool loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime;
                if (loop != (id != "Status_Knockback")) throw new Exception(id + ": animation loop mismatch");
                if (AnimationUtility.GetCurveBindings(clip).Length == 0) throw new Exception(id + ": empty animation");
                animator.enabled = false;
                clip.SampleAnimation(animator.gameObject, clip.length * (id == "Status_Knockback" ? 0 : 0.5f));
                var sprite = instance.GetComponentInChildren<SpriteRenderer>();
                if (sprite.sprite == null || sprite.sharedMaterial == null) throw new Exception(id + ": sprite/material missing");
                if (sprite.sortingOrder >= 0) throw new Exception(id + ": effect must render behind characters");
                Prepare(sprite);
                Label(id.Replace("Telegraph_", "").Replace("Status_", "").ToUpperInvariant(),
                    new Vector3((i % 3 - 1) * 4.5f, i < 3 ? 4.35f : -0.65f, 0));
            }
            var camera = new GameObject("VFXPreviewCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.085f, 0.075f);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographicSize = 4.8f;
            EditorApplication.delayCall += () => Finish(camera, instances);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void Finish(Camera camera, GameObject[] instances)
    {
        try
        {
            Directory.CreateDirectory("output/combat-feedback-v1");
            Capture(camera, 1440, 960, "output/combat-feedback-v1/contact-sheet.png");
            for (int i = 0; i < 3; i++) instances[i].SetActive(false);
            foreach (var label in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) label.gameObject.SetActive(false);
            string[] forms = { "mage", "knight", "assassin" };
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 3.2f;
                var body = new GameObject(forms[i]).AddComponent<SpriteRenderer>();
                body.sprite = AssetDatabase.LoadAllAssetsAtPath(CharacterSpriteSetup.ArtRoot + "/" + forms[i] + "_idle_8dir.png")
                    .OfType<Sprite>().Single(s => s.name == forms[i] + "_idle_8dir_0");
                body.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
                body.transform.position = new Vector3(x, 0, 0);
                if (i == 2) body.transform.localScale = Vector3.one * 0.85f;
                Prepare(body);
                var effect = instances[i + 3];
                if (effect.GetComponentInChildren<SpriteRenderer>().sortingOrder >= body.sortingOrder)
                    throw new Exception(forms[i] + ": status effect obscures body");
                effect.transform.localScale = Vector3.one;
                effect.transform.position = new Vector3(x + (i == 2 ? -0.7f : 0), i == 0 ? 1.1f : -0.7f, 0);
                Label(new[] { "STUN", "SLOW", "KNOCKBACK" }[i], new Vector3(x, 1.95f, 0));
            }
            camera.transform.position = new Vector3(0, 0.3f, -10);
            camera.orthographicSize = 1.95f;
            Capture(camera, 1200, 480, "output/combat-feedback-v1/status-in-context.png");
            Debug.Log("COMBAT_FEEDBACK_PREVIEW_PASS: all 6 prefabs load with sprites/materials, valid animation curves and loop settings; contact sheet and character context rendered.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void Prepare(SpriteRenderer renderer)
    {
        var material = new Material(renderer.sharedMaterial);
        material.mainTexture = renderer.sprite.texture;
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        properties.SetTexture("_MainTex", renderer.sprite.texture);
        renderer.SetPropertyBlock(properties);
    }

    private static void Label(string value, Vector3 position)
    {
        var text = new GameObject("Label_" + value).AddComponent<TextMesh>();
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 64;
        text.characterSize = 0.055f;
        text.anchor = TextAnchor.MiddleCenter;
        text.color = new Color(0.8f, 0.87f, 0.83f);
        text.transform.position = position;
        var renderer = text.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = text.font.material;
        renderer.sortingOrder = 100;
    }

    private static void Capture(Camera camera, int width, int height, string path)
    {
        var rt = new RenderTexture(width, height, 24);
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var png = new Texture2D(width, height, TextureFormat.RGB24, false);
        png.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        png.Apply();
        File.WriteAllBytes(path, png.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(png);
        UnityEngine.Object.DestroyImmediate(rt);
    }
}
