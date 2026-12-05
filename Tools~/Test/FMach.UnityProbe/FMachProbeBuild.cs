using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FMachProbeBuild
{
    public static void Mono() { Build(ScriptingImplementation.Mono2x); }
    public static void Il2Cpp() { Build(ScriptingImplementation.IL2CPP); }
    private static void Build(ScriptingImplementation backend)
    {
        string output = Environment.GetEnvironmentVariable("FMACH_PROBE_OUTPUT");
        if (string.IsNullOrEmpty(output)) throw new Exception("FMACH_PROBE_OUTPUT missing");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, backend);
        PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_4_6);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("FMachRuntimeProbe").AddComponent<FMachRuntimeProbe>();
        EditorSceneManager.SaveScene(scene, "Assets/FMProbeScene.unity");
        var options = new BuildPlayerOptions { scenes = new[] { "Assets/FMProbeScene.unity" }, locationPathName = output,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
        Debug.Log("FMACH_BUILD_OK " + backend + " " + output);
    }
}
