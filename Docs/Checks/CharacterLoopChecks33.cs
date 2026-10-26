using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CharacterLoopChecks33
{
    private static readonly string[] Forms = { "soul", "knight", "mage", "assassin", "golem" };
    private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };
    private const string Root = "Assets/_Project/Animations/Characters";
    private const string Art = "Assets/_Project/Art/Characters/Generated/Walk8Direction_v1";

    public static string Regenerate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit mode required.");
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("SoulShift.EditorTools.CharacterSpriteSetup")).FirstOrDefault(t => t != null)
            ?? throw new Exception("SoulShift.EditorTools.CharacterSpriteSetup 타입을 찾지 못했습니다. 이름·네임스페이스가 바뀌었다면 이 검사를 함께 고치세요.");
        var configure = type.GetMethod("ConfigureLoopClip", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new Exception("CharacterSpriteSetup.ConfigureLoopClip(internal static)을 찾지 못했습니다. 이름·접근자가 바뀌었다면 이 검사를 함께 고치세요.");
        int clips = 0;
        foreach (var form in Forms)
        foreach (var motion in new[] { "idle", "walk" })
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Art + "/" + form + "_" + motion + "_8dir.png")
                .OfType<Sprite>().ToDictionary(s => s.name);
            float fps = motion == "idle" ? 4f : form == "soul" ? 6f : 8f;
            for (int row = 0; row < 8; row++)
            {
                string state = (motion == "idle" ? "Idle_" : "Walk_") + Directions[row];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/" + form + "/" + state + ".anim");
                if (clip == null) throw new Exception("Missing clip " + form + "/" + state);
                var frames = Enumerable.Range(0, 4).Select(i => sprites[form + "_" + motion + "_8dir_" + (row * 4 + i)]).ToArray();
                configure.Invoke(null, new object[] { clip, frames, fps });
                AssetDatabase.SaveAssetIfDirty(clip);
                clips++;
            }
        }
        return "Regenerated " + clips + " existing loop clips without modifying sheets, controllers, prefabs, or Scenes.";
    }

    public static string Verify()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit mode required.");
        var scene = EditorSceneManager.NewPreviewScene();
        int clips = 0, samples = 0;
        try
        {
            var go = new GameObject("CharacterLoopChecks33");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            var renderer = go.AddComponent<SpriteRenderer>();
            var animator = go.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var form in Forms)
            {
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/" + form + "/" + form + ".controller");
                animator.Rebind();
                foreach (var motion in new[] { "idle", "walk" })
                foreach (var direction in Directions)
                {
                    string state = (motion == "idle" ? "Idle_" : "Walk_") + direction;
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/" + form + "/" + state + ".anim");
                    var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single(b => b.propertyName == "m_Sprite");
                    var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                    var settings = AnimationUtility.GetAnimationClipSettings(clip);
                    float expectedFps = motion == "idle" ? 4f : form == "soul" ? 6f : 8f;
                    if (keys.Length != 4 || clip.frameRate != expectedFps || !settings.loopTime
                        || !Mathf.Approximately(settings.stopTime, 4f / expectedFps)
                        || !Mathf.Approximately(clip.length, 4f / expectedFps))
                        throw new Exception("Invalid timing " + form + "/" + state + " length=" + clip.length + " stop=" + settings.stopTime);
                    for (int i = 0; i < 4; i++)
                    {
                        float end = i == 3 ? settings.stopTime : keys[i + 1].time;
                        if (!Mathf.Approximately(keys[i].time, i / expectedFps)
                            || !Mathf.Approximately(end - keys[i].time, 1f / expectedFps))
                            throw new Exception("Unequal frame duration " + form + "/" + state);
                    }
                    // Use the real Animator to sample four equal frame intervals over two loops,
                    // including both sides of each repeated first-frame boundary.
                    for (int loop = 0; loop < 2; loop++)
                    for (int i = 0; i < 4; i++)
                    foreach (float fraction in new[] { 0.05f, 0.95f })
                    {
                        float normalized = loop + (i + fraction) / 4f;
                        animator.Play(state, 0, normalized);
                        animator.Update(0f);
                        if (renderer.sprite != keys[i].value)
                            throw new Exception("Unexpected sprite " + form + "/" + state + " at " + normalized);
                        samples++;
                    }
                    clips++;
                }
            }
            return "PASS: " + clips + " clips, four equal-duration frames each, " + samples + " Animator samples across two loops. No duplicate first-frame hold.";
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
