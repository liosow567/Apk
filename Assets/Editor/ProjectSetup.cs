#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Huilang.Poem.Editor
{
    /// <summary>
    /// 工程一次性引导：打开工程时自动创建 URP 管线资源、具备光照的场景，
    /// 并写入 Build Settings。避免手写 .asset / .unity YAML 导致 GUID 失效。
    /// 用户无需任何手动配置，打开即可运行。
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string PipelinePath = "Assets/Settings/Chapter01_Renderer.asset";
        const string ScenePath = "Assets/Scenes/Main.unity";

        static ProjectSetup()
        {
            EditorApplication.delayCall += Setup;
        }

        static void Setup()
        {
            EnsureAll();
        }

        /// <summary>公开初始化入口：构建脚本可在无界面冷启动时显式调用，确保场景/管线/BuildSettings 就绪。</summary>
        public static void EnsureAll()
        {
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Resources/Levels/Chapter01");
            EnsurePipeline();
            EnsureScene();
            EnsureBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void EnsurePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
                // 第一章美术：柔和阴影 + 高分辨率阴影贴图，服务"靠明暗界定边界"
                pipeline.shadowDistance = 40f;
                pipeline.renderScale = 1f;
                pipeline.msaaSampleCount = 4;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }

        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 摄像机：由运行时 IllusionCamera 接管，这里仅放一个占位主相机
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.91f, 0.82f, 0.67f); // 奶白暖金
            cam.orthographic = true;
            cam.orthographicSize = 7.6f;
            camGo.transform.position = new Vector3(0, 12, -14);
            camGo.transform.rotation = Quaternion.Euler(38, 45, 0);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // 门面光源：午后暖阳（唯一光源，呼应"寻找出口"）
            var lightGo = new GameObject("Warm Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.86f, 0.64f);
            light.intensity = 1.9f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            lightGo.transform.rotation = Quaternion.Euler(52, -34, 0);
            lightGo.AddComponent<UniversalAdditionalLightData>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }

        static void EnsureBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            foreach (var s in scenes) if (s.path == ScenePath) return;
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
