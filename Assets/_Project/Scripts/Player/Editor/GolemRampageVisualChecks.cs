using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Editor
{
    /// <summary>
    /// 거석 폭주 구르기 연출(#299) 새 런 정리 점검(PR #476 리뷰). 구르기 중 새 런이 오면 먼지·단계·외형 제어가 즉시 정리되는지 본다.
    /// 메뉴 Tools/Soul Shift/Check Golem Rampage Visual 또는 batch -executeMethod SoulShift.Player.Editor.GolemRampageVisualChecks.Run.
    /// </summary>
    public static class GolemRampageVisualChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string TrailName = "GolemRampageTrail";

        [MenuItem("Tools/Soul Shift/Check Golem Rampage Visual")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode에서 실행하세요.");

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject owner = null;
            Texture2D texture = null;
            Sprite sprite = null;
            try
            {
                owner = new GameObject("GolemRampageVisualChecks");
                owner.SetActive(false);
                SceneManager.MoveGameObjectToScene(owner, preview);
                owner.AddComponent<SpriteRenderer>();
                owner.AddComponent<Rigidbody2D>();
                var movement = owner.AddComponent<PlayerMovement>();
                var state = owner.AddComponent<PlayerStateController>();
                var animator = owner.AddComponent<PlayerSpriteAnimator>();
                var visual = owner.AddComponent<GolemRampageVisual>();
                Call(movement, "Awake");
                Call(state, "Awake");
                Call(animator, "Awake");
                Call(visual, "Awake");

                texture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                sprite.hideFlags = HideFlags.HideAndDontSave;
                var frames = new Sprite[40];
                for (var i = 0; i < frames.Length; i++) frames[i] = sprite;
                Set(visual, "rollFrames", new[] { sprite });
                Set(visual, "startFrames", frames);
                Set(visual, "endFrames", frames);
                Set(visual, "trailFrames", frames);

                // 구르는 중: 먼지가 생기고 외형 제어를 쥔다.
                var source = new object();
                Check(movement.BeginRoll(source, 8f, Vector2.right), "구르기 시작");
                Call(visual, "LateUpdate");
                Check(visual.IsPlaying, "구르기 연출 시작");
                Call(visual, "LateUpdate"); // 먼지는 Start 단계의 다음 프레임부터 생긴다.
                Check(visual.PuffCount > 0, "먼지 생성: " + visual.PuffCount);
                Check(animator.IsVisualOverridden, "구르기 중 외형 제어 획득");

                // 새 런 초기화 순서(PlayerRunReset): 상태 → 이동(구르기 종료) → 연출 정리.
                state.ResetForNewRun();
                movement.ResetForNewRun();
                visual.ResetForNewRun();
                Check(!movement.IsRolling, "구르기 종료");
                Check(visual.PuffCount == 0, "먼지 목록 비움: " + visual.PuffCount);
                Check(!ExistsTrailObject(), "월드에 먼지 오브젝트 없음");
                Check(!visual.IsPlaying, "연출 단계 None");
                Check(!animator.IsVisualOverridden, "외형 제어 해제 -> 새 영혼 외형이 바로 보임");

                // 다음 프레임에도 End 연출 없이 그대로 None.
                Call(visual, "LateUpdate");
                Check(!visual.IsPlaying && !animator.IsVisualOverridden && visual.PuffCount == 0, "다음 프레임에도 정리 상태 유지");

                // 연출이 없던 상태에서 호출해도 안전하고, 다른 연출이 쥔 외형 제어는 건드리지 않는다.
                visual.ResetForNewRun();
                animator.SetVisualOverride(true);
                visual.ResetForNewRun();
                Check(animator.IsVisualOverridden, "이 컴포넌트가 쥐지 않은 외형 제어는 유지");

                return "GolemRampageVisualChecks 통과";
            }
            finally
            {
                while (ExistsTrailObject()) Object.DestroyImmediate(GameObject.Find(TrailName));
                if (owner != null) Object.DestroyImmediate(owner);
                if (sprite != null) Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static bool ExistsTrailObject() => GameObject.Find(TrailName) != null;

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, Private).SetValue(target, value);
        }

        private static void Call(object target, string method)
        {
            target.GetType().GetMethod(method, Private).Invoke(target, null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("거석 폭주 연출 점검 실패: " + message);
        }
    }
}
