using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Vicana.Editor
{
    public class VicanaValidation : ICallbacks
    {
        private static TestRunnerApi runner;
        [MenuItem("Tools/Vicana/Run Rhythm Tests")]
        public static void RunTests()
        {
            runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            runner.RegisterCallbacks(new VicanaValidation());
            runner.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "Vicana.Tests.Editor" } }));
        }
        [MenuItem("Tools/Vicana/Open Five Lane Prototype")]
        public static void OpenPrototype() => EditorSceneManager.OpenScene("Assets/Scenes/vicana_5k.unity");
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            Directory.CreateDirectory("Logs/Vicana");
            File.WriteAllText("Logs/Vicana/EditMode-results.txt", $"Status: {result.TestStatus}\nPassed: {result.PassCount}\nFailed: {result.FailCount}\nSkipped: {result.SkipCount}\n{result.Message}\n{result.StackTrace}");
            Debug.Log($"Vicana rhythm tests: {result.TestStatus}; passed {result.PassCount}, failed {result.FailCount}");
        }
    }
}
