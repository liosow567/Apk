using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Huilang.Poem.Editor;

namespace Huilang.Editor
{
    /// <summary>
    /// 可复现构建入口：云端 game-ci 与本地命令行共用。
    /// 通过 -buildTarget Android 或 CI 的 buildMethod 调用 BuildAndroid。
    /// 输出 build/Android/回廊之诗.apk。
    /// </summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("回廊之诗/构建 Android APK")]
        public static void BuildAndroid()
        {
            // 确保主场景与 URP 管线已生成（首次打开工程时 ProjectSetup 会自动建，
            // 这里兜底调用，保证 CI 冷启动也能构建）。
            ProjectSetup.EnsureAll();

            var scenes = Directory.Exists("Assets/Scenes")
                ? Directory.GetFiles("Assets/Scenes", "*.unity")
                : new string[0];
            if (scenes.Length == 0)
                throw new BuildFailedException("未找到任何场景，请先让 ProjectSetup 生成 Main.unity");

            string outDir = Path.GetFullPath("build/Android");
            Directory.CreateDirectory(outDir);
            string apk = Path.Combine(outDir, "回廊之诗.apk");

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            // Android 播放器设置：包名、版本、最低 API、竖屏
            PlayerSettings.applicationIdentifier = "com.huilang.poem";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; // Android 8.0+
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)33;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            var report = BuildPipeline.BuildPlayer(opts);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"构建失败: {summary.result}, 错误 {summary.totalErrors}");

            Debug.Log($"APK 构建成功: {apk} ({summary.totalSize / 1024 / 1024} MB)");
        }

        /// <summary>本地命令行入口：unity-editor -quit -batchmode -executeMethod Huilang.Editor.BuildScript.BuildAndroidCLI</summary>
        public static void BuildAndroidCLI()
        {
            // 命令行模式需先切换目标平台再构建
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            BuildAndroid();
        }
    }
}
