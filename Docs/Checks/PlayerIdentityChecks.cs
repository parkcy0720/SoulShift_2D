using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerIdentityChecks
{
    private static void Require(bool condition, string message)
    { if (!condition) throw new Exception(message); }
    private static void Call(PlayerIdentityVisual visual, string method) => typeof(PlayerIdentityVisual)
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(visual, null);
    private static void SetForm(PlayerStateController state, PlayerForm form) => typeof(PlayerStateController)
        .GetField("<Form>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, form);

    public static void Run()
    {
        try
        {
            SoulShift.EditorTools.PlayerIdentityVisualSetup.Apply();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            Require(prefab.GetComponent<PlayerIdentityVisual>() != null, "Prefab identity missing");
            var root = UnityEngine.Object.Instantiate(prefab);
            foreach (var behaviour in root.GetComponents<MonoBehaviour>()) behaviour.enabled = false;
            root.GetComponent<Animator>().enabled = false;
            var visual = root.GetComponent<PlayerIdentityVisual>();
            var renderer = root.GetComponent<SpriteRenderer>();
            var originalSoulSprite = renderer.sprite;
            var originalSoulColor = renderer.color;
            var state = root.GetComponent<PlayerStateController>();
            Call(visual, "Awake");
            var marker = root.transform.Find("PlayerSoulMarker").GetComponent<SpriteRenderer>();
            var outlines = root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("PlayerOutline")).ToArray();
            SetForm(state, PlayerForm.Soul);
            Call(visual, "LateUpdate");
            Require(!marker.enabled && outlines.All(o => !o.enabled), "Soul: marker and added outline must be hidden");
            Require(renderer.sprite == originalSoulSprite && renderer.color == originalSoulColor, "Soul source appearance changed");
            var material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            renderer.sharedMaterial = material;
            int index = 0;
            foreach (string form in new[] { "knight", "mage", "assassin", "golem" })
            {
                renderer.sprite = AssetDatabase.LoadAllAssetsAtPath(SoulShift.EditorTools.CharacterSpriteSetup.ArtRoot + "/" + form + "_idle_8dir.png")
                    .OfType<Sprite>().Single(s => s.name == form + "_idle_8dir_0");
                root.transform.localScale = Vector3.one * (form == "assassin" ? 0.85f : 1f);
                root.transform.position = new Vector3(index * 3.2f - 4.8f, 0, 0);
                SetForm(state, PlayerForm.Body);
                Call(visual, "LateUpdate");
                Require(marker.enabled && marker.sprite != null, form + ": marker missing");
                Require(Mathf.Abs(marker.transform.lossyScale.x - 0.4f) < 0.001f, form + ": marker world scale");
                Require(marker.sprite.name == "SoulHead_Round_v2" && marker.sprite.texture.width == 64,
                    form + ": dedicated soul head texture missing");
                Require(marker.sprite.bounds.size.y <= 2.01f && Mathf.Abs(marker.sprite.pixelsPerUnit - 32f) < 0.01f,
                    form + ": soul head source size / PPU mismatch");
                Require(outlines.All(o => o.enabled && o.sprite == renderer.sprite && o.sortingOrder < renderer.sortingOrder), form + ": outline pose/order mismatch");
                var frozen = UnityEngine.Object.Instantiate(root);
                frozen.name = "Preview_" + form;
                Require(frozen.GetComponent<SpriteRenderer>().sprite == renderer.sprite, "Clone sprite mismatch " + form);
                // 왼쪽 플레이어, 오른쪽은 동일한 원본 캐릭터 (비교용).
                var enemy = new GameObject("Reference_" + form).AddComponent<SpriteRenderer>();
                enemy.sprite = renderer.sprite;
                enemy.sharedMaterial = material;
                enemy.transform.position = root.transform.position + Vector3.down * 3.1f;
                enemy.transform.localScale = root.transform.localScale;
                index++;
            }
            // 빙의 일어서기 프레임, 비활성, 재활성, 재시작 상태를 검사한다.
            var possession = new GameObject("PossessionBody").AddComponent<SpriteRenderer>();
            possession.transform.SetParent(root.transform, false);
            possession.sprite = renderer.sprite;
            renderer.enabled = false;
            Call(visual, "LateUpdate");
            Require(outlines.All(o => o.enabled && o.sprite == possession.sprite), "Possession outline missing");
            Call(visual, "OnDisable");
            Require(!marker.enabled && outlines.All(o => !o.enabled), "Disabled visuals left visible");
            renderer.enabled = true;
            renderer.sprite = originalSoulSprite;
            root.transform.localScale = Vector3.one;
            SetForm(state, PlayerForm.Soul);
            Call(visual, "LateUpdate");
            Require(!marker.enabled && outlines.All(o => !o.enabled), "Reset to soul must remove added outline");
            Require(renderer.sprite == originalSoulSprite && renderer.color == originalSoulColor, "Reset changed soul source appearance");
            var soulPreview = new GameObject("Preview_soul").AddComponent<SpriteRenderer>();
            soulPreview.sprite = originalSoulSprite;
            soulPreview.color = originalSoulColor;
            soulPreview.sharedMaterial = new Material(material);
            soulPreview.transform.position = new Vector3(8, 0, 0);
            UnityEngine.Object.DestroyImmediate(root);
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3.8f;
            camera.transform.position = new Vector3(0, -0.7f, -10);
            camera.backgroundColor = new Color(0.055f, 0.085f, 0.075f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            foreach (var sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (sr.enabled && sr.sprite != null)
                {
                    // Camera.Render 단발 캡처에서는 SpriteRenderer의 텍스처 갱신이 지연될 수 있어 명시한다.
                    var captureMaterial = new Material(sr.sharedMaterial);
                    captureMaterial.mainTexture = sr.sprite.texture;
                    sr.sharedMaterial = captureMaterial;
                    Debug.Log("PREVIEW_SPRITE " + sr.name + " " + sr.sprite.name + " " + sr.sprite.texture.name);
                }
            EditorApplication.delayCall += () => Finish(camera);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void Finish(Camera camera)
    {
        try
        {
            var rt = new RenderTexture(1200, 640, 24);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var png = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            png.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            png.Apply();
            Directory.CreateDirectory("output");
            File.WriteAllBytes("output/player-identity-preview.png", png.EncodeToPNG());
            camera.orthographicSize = 0.5f;
            camera.transform.position = new Vector3(-4.8f, 1.5f, -10f);
            camera.backgroundColor = Color.clear;
            var detail = new RenderTexture(256, 256, 24);
            camera.targetTexture = detail;
            camera.Render();
            RenderTexture.active = detail;
            var detailPng = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            detailPng.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            detailPng.Apply();
            File.WriteAllBytes("output/player-soul-detail.png", detailPng.EncodeToPNG());
            camera.orthographicSize = 1.7f;
            camera.transform.position = new Vector3(-4.8f, 0.5f, -10f);
            camera.backgroundColor = new Color(0.055f, 0.085f, 0.075f);
            var knightView = new RenderTexture(512, 512, 24);
            camera.targetTexture = knightView;
            camera.Render();
            RenderTexture.active = knightView;
            var knightPng = new Texture2D(512, 512, TextureFormat.RGB24, false);
            knightPng.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
            knightPng.Apply();
            File.WriteAllBytes("output/player-knight-head.png", knightPng.EncodeToPNG());
            string[] forms = { "knight", "mage", "assassin", "golem" };
            Directory.CreateDirectory("output/player-identity-four-forms");
            for (int i = 0; i < forms.Length; i++)
            {
                camera.orthographicSize = 1.7f;
                camera.transform.position = new Vector3(i * 3.2f - 4.8f, 0.5f, -10f);
                SaveView(camera, 512, 512, Color.clear, "output/player-identity-four-forms/" + forms[i] + "_soul_head.png");
            }
            camera.orthographicSize = 1.8f;
            camera.transform.position = new Vector3(0, 0.5f, -10f);
            SaveView(camera, 1280, 360, new Color(0.055f, 0.085f, 0.075f), "output/player-identity-four-forms/four_forms.png");
            camera.orthographicSize = 1.1f;
            camera.transform.position = new Vector3(8, 0, -10f);
            SaveView(camera, 256, 256, Color.clear, "output/player-identity-four-forms/soul_original_no_outline.png");
            RenderTexture.active = null;
            Debug.Log("PLAYER_IDENTITY_CHECKS_PASS: 4 body forms, soul/reset, marker scale, outline sprite/order, possession renderer, disable cleanup. Preview saved.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void SaveView(Camera camera, int width, int height, Color background, string path)
    {
        var view = new RenderTexture(width, height, 24);
        camera.backgroundColor = background;
        camera.targetTexture = view;
        camera.Render();
        RenderTexture.active = view;
        var png = new Texture2D(width, height, TextureFormat.RGBA32, false);
        png.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        png.Apply();
        File.WriteAllBytes(path, png.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(png);
        UnityEngine.Object.DestroyImmediate(view);
    }
}
