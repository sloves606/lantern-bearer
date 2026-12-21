using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Собирает тестовую версию без системной заставки, не меняя сохранённые настройки проекта.
public static class TestBuildNoSplash
{
    public static void Build()
    {
        bool original = PlayerSettings.SplashScreen.show;
        try
        {
            PlayerSettings.SplashScreen.show = false;
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Build/LanternBearer.exe"));
            BuildReport report = BuildPipeline.BuildPlayer(
                new[] { "Assets/Scenes/Main.unity" }, output,
                BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log("TEST_BUILD_RESULT=" + report.summary.result);
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.SplashScreen.show = original;
        }
    }
}
