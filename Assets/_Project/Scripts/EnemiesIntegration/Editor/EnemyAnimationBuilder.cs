using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 적 4종의 Death/Corpse Clip과 적 전용 Controller를 만든다. 재실행해도 기존 에셋(GUID)을 갱신만 한다.
    /// 플레이어용 Controller·Idle/Walk Clip은 읽기만 하고 수정하지 않는다.
    /// </summary>
    public static class EnemyAnimationBuilder
    {
        public const string ArtRoot = "Assets/_Project/Art/Characters/Generated/Walk8Direction_v1";
        public const string PlayerClipRoot = "Assets/_Project/Animations/Characters";
        public const string EnemyClipRoot = "Assets/_Project/Animations/Enemies";
        public const int DeathFrames = 6;
        public const float DeathFps = 10f;
        public const float CorpseFps = 10f;

        public static readonly string[] Kinds = { "knight", "golem", "assassin", "mage" };
        public static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        public static string ControllerPath(string kind) => $"{EnemyClipRoot}/{kind}/Enemy_{kind}.controller";
        public static string SheetPath(string kind, string motion) => $"{ArtRoot}/{kind}_{motion}_8dir.png";

        [MenuItem("Tools/SoulShift/Enemies/Build Enemy Animations")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            int clips = 0;
            foreach (var kind in Kinds) clips += Build(kind);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Enemy animations built: {clips} Death/Corpse clips, {Kinds.Length} controllers.");
        }

        private static int Build(string kind)
        {
            string folder = $"{EnemyClipRoot}/{kind}";
            Directory.CreateDirectory(folder);
            var death = LoadSprites(kind, "death");
            var corpse = LoadSprites(kind, "corpse");

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(kind));
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath(kind));
            }

            var machine = controller.layers[0].stateMachine;
            int created = 0;
            for (int row = 0; row < Directions.Length; row++)
            {
                string dir = Directions[row];
                var deathFrames = Enumerable.Range(0, DeathFrames)
                    .Select(i => death[$"{kind}_death_8dir_{row * DeathFrames + i}"]).ToArray();
                var deathClip = LoadOrCreate($"{folder}/Death_{dir}.anim");
                ConfigureClip(deathClip, deathFrames, DeathFps, false);
                var corpseClip = LoadOrCreate($"{folder}/Corpse_{dir}.anim");
                ConfigureClip(corpseClip, new[] { corpse[$"{kind}_corpse_8dir_{row}"] }, CorpseFps, false);
                created += 2;

                SetState(machine, "Idle_" + dir, LoadPlayerClip(kind, "Idle_" + dir));
                SetState(machine, "Walk_" + dir, LoadPlayerClip(kind, "Walk_" + dir));
                SetState(machine, "Death_" + dir, deathClip);
                SetState(machine, "Corpse_" + dir, corpseClip);
            }

            var idleS = machine.states.Select(s => s.state).First(s => s.name == "Idle_S");
            machine.defaultState = idleS;
            EditorUtility.SetDirty(controller);
            return created;
        }

        private static AnimationClip LoadPlayerClip(string kind, string name)
        {
            string path = $"{PlayerClipRoot}/{kind}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) throw new FileNotFoundException(path);
            return clip;
        }

        private static System.Collections.Generic.Dictionary<string, Sprite> LoadSprites(string kind, string motion)
        {
            string path = SheetPath(kind, motion);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) throw new FileNotFoundException("No sprites in " + path);
            return sprites;
        }

        private static AnimationClip LoadOrCreate(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            return clip;
        }

        private static void SetState(AnimatorStateMachine machine, string name, Motion motion)
        {
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            if (state == null) state = machine.AddState(name);
            state.motion = motion;
        }

        internal static void ConfigureClip(AnimationClip clip, Sprite[] frames, float fps, bool loop)
        {
            if (frames == null || frames.Length == 0 || frames.Any(f => f == null))
                throw new ArgumentException("Clip requires valid sprites.", nameof(frames));
            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }
    }
}
