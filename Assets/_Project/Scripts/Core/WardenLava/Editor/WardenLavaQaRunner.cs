#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace SoulShift.WardenLava.Editor
{
    /// <summary>Run focused tests in the already-open editor; never launch a second editor on the same project.</summary>
    [InitializeOnLoad]
    public sealed class WardenLavaQaRunner : ICallbacks
    {
        [Serializable] private class Request { public string mode; public string filter; public string output; }
        private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../reports/Warden548"));
        private static TestRunnerApi api;
        private static string resultPath;
        private static double nextCheck;
        static WardenLavaQaRunner()
        {
            EditorApplication.update += Poll;
            TestRunnerApi.RegisterTestCallback(new WardenLavaQaRunner());
        }
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 2;
            var requestPath = Path.Combine(Folder, "qa-v2-request.json");
            if (!File.Exists(requestPath) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) return;
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(requestPath));
            File.Delete(requestPath);
            resultPath = Path.Combine(Folder, request.output);
            if (request.mode == "Install")
            {
                try { WardenLavaEditor.BuildAndInstall(); File.WriteAllText(resultPath, "Installed"); }
                catch (Exception error) { File.WriteAllText(resultPath, error.ToString()); }
                resultPath = null; return;
            }
            if (request.mode == "Smoke")
            {
                object suite = null;
                try
                {
                    var type = Type.GetType("SoulShift.WardenLava.Tests.WardenLavaPlayModeTests, SoulShift.WardenLava.PlayModeTests", true);
                    suite = Activator.CreateInstance(type);
                    type.GetMethod(request.filter).Invoke(suite, null);
                    File.WriteAllText(resultPath, "PASS");
                }
                catch (Exception error) { File.WriteAllText(resultPath, "FAIL: " + error.GetBaseException()); }
                finally { suite?.GetType().GetMethod("Cleanup").Invoke(suite, null); }
                resultPath = null; return;
            }
            api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var filter = new Filter { testMode = request.mode == "EditMode" ? TestMode.EditMode : TestMode.PlayMode, groupNames = request.filter.Split(';') };
            SessionState.SetString("WardenQaResultPath", resultPath);
            api.Execute(new ExecutionSettings(filter));
        }
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            var path = resultPath ?? SessionState.GetString("WardenQaResultPath", "");
            if (string.IsNullOrEmpty(path)) return;
            TestRunnerApi.SaveResultToFile(result, path);
            SessionState.EraseString("WardenQaResultPath"); resultPath = null;
            Debug.Log($"[WardenQA] {result.PassCount} passed, {result.FailCount} failed. {path}");
        }
    }
}
#endif
