using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class BuildWebGL
{
    private const string FlagPath = "Assets/Editor/BUILD_WEBGL_NOW.flag";

    static BuildWebGL()
    {
        // Dispara build WebGL quando o arquivo-flag existe.
        EditorApplication.delayCall += VerificarFlagDeBuild;
    }

    private static void VerificarFlagDeBuild()
    {
        if (!File.Exists(FlagPath)) return;

        try
        {
            File.Delete(FlagPath);
            if (File.Exists(FlagPath + ".meta"))
                File.Delete(FlagPath + ".meta");
        }
        catch
        {
            // Continua mesmo se o delete falhar; o build ainda roda uma vez.
        }

        BuildToDesktop();
    }

    [MenuItem("ChuteMilionario/Build WebGL Desktop")]
    public static void BuildToDesktop()
    {
        string outputPath = Path.GetFullPath(
            Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop),
                "Chute Milionário"));

        Directory.CreateDirectory(outputPath);

        string[] scenes =
        {
            "Assets/MenuInicial.unity",
            "Assets/chutemilionario4.unity"
        };

        Debug.Log("Iniciando Build WebGL em: " + outputPath);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
            Debug.Log("Build WebGL OK: " + outputPath + " (" + summary.totalSize + " bytes)");
        else
            Debug.LogError("Build WebGL falhou: " + summary.result);
    }
}
