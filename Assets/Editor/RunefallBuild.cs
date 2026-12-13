using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class RunefallBuild
{
    private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    [MenuItem("Runefall/Build Windows (zip for itch.io)")]
    public static void BuildWindows()
    {
        string dir = Path.Combine(ProjectRoot, "Builds", "Runefall-Windows");
        if (!Build(BuildTarget.StandaloneWindows64, dir, Path.Combine(dir, "Runefall.exe"))) return;
        Zip(dir, Path.Combine(ProjectRoot, "Builds", "Runefall-Windows.zip"));
    }

    [MenuItem("Runefall/Build Web (zip for itch.io)")]
    public static void BuildWeb()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            EditorUtility.DisplayDialog("Runefall", "Web Build Support isn't installed.\n\nUnity Hub → Installs → (gear) → Add modules → Web Build Support, then try again.", "OK");
            return;
        }
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.template = "PROJECT:Runefall";
        string dir = Path.Combine(ProjectRoot, "Builds", "Runefall-Web");
        if (!Build(BuildTarget.WebGL, dir, dir)) return;
        Zip(dir, Path.Combine(ProjectRoot, "Builds", "Runefall-Web.zip"));
    }

    private static bool Build(BuildTarget target, string dir, string location)
    {
        if (!EditorSceneManagerSaveCheck()) return false;
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        var scenes = new System.Collections.Generic.List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
        if (scenes.Count == 0) { Debug.LogError("Runefall build: no scenes ticked in the build profile."); return false; }

        PlayerSettings.productName = "Runefall";
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = location,
            target = target,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("Runefall", "The build failed: see the Console for the errors.", "OK");
            return false;
        }

        foreach (string sub in Directory.GetDirectories(dir, "*DoNotShip*")) Directory.Delete(sub, true);

        string must = target == BuildTarget.WebGL ? Path.Combine(dir, "index.html") : location;
        if (!File.Exists(must))
        {
            EditorUtility.DisplayDialog("Runefall", "Unity said the build worked, but it didn't write the game files.\n\n" +
                "Close Unity completely, open the project again, and run this menu item once more. " +
                "(Needed after installing a build module like Web Build Support.)", "OK");
            return false;
        }
        return true;
    }

    private static bool EditorSceneManagerSaveCheck() =>
        UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

    private static void Zip(string dir, string zipPath)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);
        ZipFile.CreateFromDirectory(dir, zipPath, System.IO.Compression.CompressionLevel.Optimal, false);
        long mb = new FileInfo(zipPath).Length / (1024 * 1024);
        Debug.Log($"Runefall build ready: {zipPath} ({mb} MB)");
        EditorUtility.RevealInFinder(zipPath);
        EditorUtility.DisplayDialog("Runefall", $"Built and zipped:\n{zipPath}\n({mb} MB)\n\nUpload this zip to itch.io.", "OK");
    }
}
