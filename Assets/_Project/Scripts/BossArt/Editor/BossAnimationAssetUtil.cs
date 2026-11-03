using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 보스 애니메이션 에셋을 만드는 에디터 메뉴들이 함께 쓰는 도구. 모든 메서드는 재실행해도 같은 결과가 되도록
    /// 이미 있는 클립·상태·프리팹 자식을 갱신만 한다.
    /// </summary>
    internal static class BossAnimationAssetUtil
    {
        public static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        public static Dictionary<string, Sprite> LoadSprites(string sheetPath)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0)
            {
                throw new FileNotFoundException("No sprites in " + sheetPath + " (Unity에서 가져오기가 끝났는지 확인하세요)");
            }

            return sprites;
        }

        /// <summary>시트 이름 규칙 {sheetName}_{방향}_{번호}으로 첫 frameCount개 프레임을 가져온다.</summary>
        public static Sprite[] Frames(Dictionary<string, Sprite> sprites, string sheetName, string dir, int count, int start = 0)
        {
            var frames = new Sprite[count];
            for (var i = 0; i < count; i++)
            {
                var name = $"{sheetName}_{dir}_{start + i}";
                if (!sprites.TryGetValue(name, out frames[i]))
                {
                    throw new InvalidOperationException("스프라이트를 찾지 못했습니다: " + name);
                }
            }

            return frames;
        }

        public static AnimationClip LoadOrCreate(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            return clip;
        }

        public static AnimatorController LoadController(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                throw new FileNotFoundException("Animator Controller가 없습니다. 먼저 Build Boss Locomotion 메뉴를 실행하세요: " + path);
            }

            return controller;
        }

        public static void SetState(AnimatorStateMachine machine, string name, Motion motion)
        {
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
            state.motion = motion;
            state.writeDefaultValues = true; // 다른 상태로 바뀌면 FX 스프라이트 같은 보조 값이 기본값(비어 있음)으로 돌아간다.
        }

        /// <summary>
        /// 한 클립에 몸체(경로 "")와 보조 FX(경로 fxPath, 비워 두면 없음)의 스프라이트 곡선을 같은 시간표로 기록한다.
        /// 프레임 i는 i/fps초에 시작하며 loop가 false면 마지막 프레임을 유지한다.
        /// </summary>
        public static void ConfigureClip(AnimationClip clip, Sprite[] body, Sprite[] fx, string fxPath, float fps, bool loop)
        {
            clip.frameRate = fps;
            SetCurve(clip, "", body, fps);
            if (fx != null && !string.IsNullOrEmpty(fxPath))
            {
                SetCurve(clip, fxPath, fx, fps);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = body.Length / fps;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        private static void SetCurve(AnimationClip clip, string path, Sprite[] frames, float fps)
        {
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (var i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            }

            AnimationUtility.SetObjectReferenceCurve(clip,
                new EditorCurveBinding { path = path, type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
        }

        /// <summary>Visual 아래에 FX용 SpriteRenderer 자식을 만들거나 갱신한다. 몸체와 같은 위치·크기·정렬 기준이고 한 칸 위에 그린다.</summary>
        public static Transform EnsureFxChild(Transform visual, string name)
        {
            var child = visual.Find(name);
            if (child == null)
            {
                var go = new GameObject(name, typeof(SpriteRenderer));
                go.layer = visual.gameObject.layer;
                child = go.transform;
                child.SetParent(visual, false);
            }

            child.localPosition = Vector3.zero;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            var body = visual.GetComponent<SpriteRenderer>();
            var fx = child.GetComponent<SpriteRenderer>();
            fx.sprite = null;
            fx.color = Color.white;
            fx.sortingLayerID = body.sortingLayerID;
            fx.sortingOrder = body.sortingOrder + 1;
            fx.spriteSortPoint = SpriteSortPoint.Pivot;
            fx.sharedMaterial = body.sharedMaterial;
            return child;
        }
    }
}
