using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 预生成模型库：统一加载 Assets/Resources/Art/Models 下的真实模型文件。
    /// 全部模型由离线建模预生成（.obj 原生导入，带顶点色），运行时只加载、不生成几何。
    /// 顶点色已编码面级明暗与褪色描金，用 Huilang/VertexLit 渲染。
    /// </summary>
    public static class ModelLibrary
    {
        private const string ROOT = "Art/Models/";
        private static Shader _vertexLit;
        private static Material _shared;

        static ModelLibrary()
        {
            _vertexLit = Shader.Find("Huilang/VertexLit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard");
        }

        /// <summary>
        /// 按章节切换顶点色材质的环境色，保证色板叙事一致：
        /// 第一章暖金 / 第二章冷靛 / 第三章灰烬。环境色是 Shader 内的半球补光，
        /// 不新增真实灯光（场景保持一盏主光 + 柔和阴影），避免污染冷章/灰烬章色板。
        /// </summary>
        public static void SetChapterAmbient(int chapter)
        {
            var m = VertexMaterial;
            Color sky, ground;
            if (chapter == 1) { sky = new Color(1.0f, 0.95f, 0.84f); ground = new Color(0.46f, 0.34f, 0.26f); }
            else if (chapter == 2) { sky = new Color(0.74f, 0.84f, 0.98f); ground = new Color(0.20f, 0.26f, 0.36f); }
            else { sky = new Color(0.92f, 0.90f, 0.88f); ground = new Color(0.22f, 0.20f, 0.20f); }
            if (m.HasProperty("_AmbSky")) m.SetColor("_AmbSky", sky);
            if (m.HasProperty("_AmbGround")) m.SetColor("_AmbGround", ground);
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", sky);
            if (m.HasProperty("_GildColor"))
                m.SetColor("_GildColor", chapter == 3 ? new Color(0.55f, 0.28f, 0.25f) : new Color(0.88f, 0.72f, 0.44f));
        }

        /// <summary>共享的顶点色材质</summary>
        public static Material VertexMaterial
        {
            get
            {
                if (_shared == null)
                {
                    _shared = new Material(_vertexLit) { name = "VertexLit_Shared" };
                    if (_shared.HasProperty("_Smoothness")) _shared.SetFloat("_Smoothness", 0.1f);
                }
                return _shared;
            }
        }

        /// <summary>
        /// 加载一个预生成模型，返回可直接放入场景的 GameObject（不含 Collider）。
        /// 注意：.obj/.glb 由 Unity ModelImporter 导入为 GameObject（Model）资源，
        /// 不能用 Resources.Load&lt;Mesh&gt;（会返回 null）。必须 Load&lt;GameObject&gt; 再 Instantiate。
        /// </summary>
        public static GameObject Spawn(string modelName, Transform parent = null, Vector3? localPos = null, Vector3? localScale = null)
        {
            var prefab = Resources.Load<GameObject>(ROOT + modelName);
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab, parent, false);
                go.name = modelName;
                // 用共享顶点色材质替换导入材质（顶点色编码明暗+描金）
                var filters = go.GetComponentsInChildren<MeshFilter>(true);
                var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int k = 0; k < renderers.Length; k++)
                {
                    int n = 1;
                    if (k < filters.Length && filters[k].sharedMesh != null)
                        n = filters[k].sharedMesh.subMeshCount;
                    var mats = new Material[n];
                    for (int i = 0; i < n; i++) mats[i] = VertexMaterial;
                    renderers[k].sharedMaterials = mats;
                }
            }
            else
            {
                // 加载失败时保留空节点，避免调用方空引用；并明确告警便于排查
                go = new GameObject(modelName);
                if (parent != null) go.transform.SetParent(parent, false);
                Debug.LogWarning($"[ModelLibrary] 未找到预生成模型: {ROOT}{modelName}（请确认 .meta 为 ModelImporter 且路径正确）");
            }
            if (parent != null && go.transform.parent != parent) go.transform.SetParent(parent, false);
            if (localPos.HasValue) go.transform.localPosition = localPos.Value;
            if (localScale.HasValue) go.transform.localScale = localScale.Value;
            return go;
        }

        // ---- 结构件类型 → 预生成模型名（cold=第二章冷色集 / ash=第三章灰烬集）----
        public static string StructureModel(StructureType type, bool cold = false, bool ash = false)
        {
            if (ash)
            {
                switch (type)
                {
                    case StructureType.ScreenWall:       return "SM_Screen_Ash";
                    case StructureType.InvertedPlatform: return "SM_InvertedPlatform_Ash";
                    default:                             return "SM_Platform_Ash";
                }
            }
            switch (type)
            {
                case StructureType.Stair:             return "SM_Stair";
                case StructureType.Rotator:           return "SM_Turret";
                case StructureType.SlidingBase:       return "SM_Slider";
                case StructureType.ScreenWall:        return "SM_Screen";
                case StructureType.ClockFace:         return "SM_ClockFace";
                case StructureType.InvertedPlatform:  return "SM_InvertedPlatform";
                default:                              return cold ? "SM_Platform_Cold" : "SM_Platform";
            }
        }

        // ---- 旧物类型 → 预生成模型名 ----
        public static string PropModel(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Bear:   return "PR_Teddy";
                case PropKind.Note:   return "PR_Note";
                case PropKind.Bottle: return "PR_Bottle";
                case PropKind.Swing:  return "PR_Swing";
                case PropKind.Tree:   return "PR_Tree";
                case PropKind.Door:   return "SM_DoorFrame";
                case PropKind.Chair:  return "SM_Stair";   // 用阶梯近似
                case PropKind.Photo:  return "PR_Photo";   // 遗照相框
                case PropKind.Clock:  return "PR_Clock";   // 停摆的座钟
                case PropKind.Pill:   return "PR_Bottle";  // 药瓶近义（倒计时）
                default:              return null;
            }
        }
    }
}
