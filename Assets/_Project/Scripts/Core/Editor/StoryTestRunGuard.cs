using SoulShift.Core;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 테스트 실행 동안 스토리 자동 재생을 막는다(#519). 게임 진행을 확인하는 Main 시험들은 StartGame 직후 PLAY를 기대하는데,
    /// 도입 스토리가 시작 전환을 붙잡으면 그 시험들이 모두 멈추기 때문이다. 스토리 시험은 SetUp에서 GameSettings.SuppressStoryForTests를 꺼서 켠다.
    /// 값은 에디터 세션(SessionState)에만 두어 저장되지 않고 사용자 설정(설정 화면의 스토리 켜기/끄기)과 따로 논다.
    /// </summary>
    [InitializeOnLoad]
    internal static class StoryTestRunGuard
    {
        static StoryTestRunGuard()
        {
            // 테스트 실행이 끝나 플레이 모드를 벗어난 뒤 다시 읽힐 때 남은 표시를 지운다(실행이 끊긴 경우 대비).
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !Running) GameSettings.SuppressStoryForTests = false;
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
        }

        private const string RunningKey = "SoulShift.StoryTestRunGuard.Running";

        private static bool Running
        {
            get => SessionState.GetBool(RunningKey, false);
            set => SessionState.SetBool(RunningKey, value);
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                Running = true;
                GameSettings.SuppressStoryForTests = true;
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Running = false;
                GameSettings.SuppressStoryForTests = false;
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result) { }
        }
    }
}
