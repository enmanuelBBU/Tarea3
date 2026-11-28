using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BocaDelValle.EditorTools
{
    /// <summary>Compila el juego para Windows (.exe) y Android (.apk) desde el menú o en modo batch.</summary>
    public static class BuildScripts
    {
        static readonly string[] Scenes = { GameBuilder.ScenePath };

        [MenuItem("Boca del Valle/3. Compilar Windows")]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/BocaDelValle.exe");
        }

        [MenuItem("Boca del Valle/4. Compilar Android (APK)")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/BocaDelValle.apk");
        }

        static void Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None
            });
            var s = report.summary;
            Debug.Log($"[Build] {target}: {s.result}  errores={s.totalErrors}  tamaño={s.totalSize / (1024f * 1024f):F1} MB  tiempo={s.totalTime}  -> {path}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
