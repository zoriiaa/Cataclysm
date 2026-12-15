using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Menu Cataclysm → Build Windows .exe: builds the game into the "Build" folder next to Assets
/// and opens that folder when it is done.
/// </summary>
public static class BuildGame
{
    [MenuItem("Cataclysm/Build Windows .exe")]
    public static void BuildWindows()
    {
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build"));
        Directory.CreateDirectory(folder);
        string exe = Path.Combine(folder, "Cataclysm.exe");

        PlayerSettings.productName = "Cataclysm";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("Cataclysm build OK: " + exe + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
            EditorUtility.RevealInFinder(exe);
        }
        else
        {
            Debug.LogError("Cataclysm build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
        }
    }
}
