using System;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 미리보기 씬 메뉴(Open / Rebuild)의 실행 순서(순수 로직). 핵심 규칙: <b>현재 씬을 바꾸기 전에 저장 여부를 먼저 확인</b>하고,
    /// 사용자가 취소하면 씬 생성(Build)·씬 열기·Play 진입을 모두 하지 않고 아무것도 바꾸지 않는다.
    /// 에디터 동작(저장 확인 대화상자·씬 만들기·열기·Play)은 델리게이트로 받아 순서를 테스트할 수 있다.
    /// </summary>
    public static class BossPreviewSceneFlow
    {
        public readonly struct Operations
        {
            public Operations(Func<bool> confirmSave, Func<bool> sceneFileExists, Action build, Action open, Action enterPlay)
            {
                ConfirmSave = confirmSave;
                SceneFileExists = sceneFileExists;
                Build = build;
                Open = open;
                EnterPlay = enterPlay;
            }

            /// <summary>저장하지 않은 변경이 있으면 저장 여부를 묻는다. false면 사용자가 취소한 것이다.</summary>
            public Func<bool> ConfirmSave { get; }

            public Func<bool> SceneFileExists { get; }

            /// <summary>미리보기 씬을 새로 만들어 저장한다(현재 씬을 교체한다).</summary>
            public Action Build { get; }

            /// <summary>미리보기 씬 파일을 연다(현재 씬을 교체한다).</summary>
            public Action Open { get; }

            public Action EnterPlay { get; }
        }

        /// <summary>
        /// Open Preview Scene: 저장 확인 → (씬 파일이 없으면 Build) → 열기 → Play. 이미 Play 중이면 아무것도 하지 않는다.
        /// 취소하거나 Play 중이면 false를 반환하고 Build·Open·EnterPlay는 호출되지 않는다.
        /// </summary>
        public static bool OpenAndPlay(bool isPlaying, Operations ops)
        {
            if (isPlaying || !ops.ConfirmSave())
            {
                return false;
            }

            if (!ops.SceneFileExists())
            {
                ops.Build(); // Build가 만든 씬이 곧 열린 씬이다.
            }
            else
            {
                ops.Open();
            }

            ops.EnterPlay();
            return true;
        }

        /// <summary>Rebuild Preview Scene: 저장 확인 → Build. 취소하거나 Play 중이면 false를 반환하고 Build는 호출되지 않는다.</summary>
        public static bool Rebuild(bool isPlaying, Operations ops)
        {
            if (isPlaying || !ops.ConfirmSave())
            {
                return false;
            }

            ops.Build();
            return true;
        }
    }
}
