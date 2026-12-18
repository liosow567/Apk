using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 关卡运行时：构建后的关卡实例，负责
    /// · 寻路图（links + 已连通的 gaps）
    /// · 视角唯一解判定（每帧检查 gap 是否命中唯一机位）
    /// · 光桥可视化（连通时浮现发光连接）
    /// · 点击/长按交互分发
    /// </summary>
    public class LevelRuntime : MonoBehaviour
    {
        public LevelData Data { get; private set; }
        public Dictionary<string, Vector3> Nodes { get; } = new Dictionary<string, Vector3>();
        public Dictionary<string, GameObject> NodeObjects { get; } = new Dictionary<string, GameObject>();
        public Dictionary<string, StructureController> Structures { get; } = new Dictionary<string, StructureController>();

        public string CurrentNode { get; private set; }
        public int Steps { get; private set; }
        public bool Completed { get; private set; }

        private class GapView
        {
            public GapData data;
            public GameObject bridge;
            public Material bridgeMat;
            public bool active;
            public float k;
        }
        private readonly List<GapView> _gaps = new List<GapView>();
        private bool[] _gapState;
        private Material _bridgeMatTemplate;
        private bool _assistMode;
        private Vector3 _girlBase;
        // 动态节点：结构 → 顶面世界坐标（每帧随结构运动刷新，滑动/伸缩/翻转真实改变寻路图）
        private readonly Dictionary<string, Transform> _nodeAnchors = new Dictionary<string, Transform>();

        public event Action OnCompleted;
        public event Action<int> OnStep;
        public event Action<string, string> OnFlashback;   // 旧物长按闪回：icon, text

        public void Build(LevelData data)
        {
            Data = data;
            _assistMode = SaveSystem.Load().assistMode;

            // 构建结构（第一遍：全部创建）
            foreach (var s in data.structures)
            {
                var go = StructureFactory.Build(s, data.palette);
                go.transform.SetParent(transform, false);
                NodeObjects[s.id] = go;
                Nodes[s.id] = new Vector3(s.x, s.y, s.z);
                _nodeAnchors[s.id] = go.transform;
                var ctl = go.GetComponent<StructureController>();
                if (ctl != null) Structures[s.id] = ctl;
            }

            // 第二遍：绑定 attachTo（滑动底座带动一整组结构；父动子动）
            foreach (var s in data.structures)
            {
                if (string.IsNullOrEmpty(s.attachTo)) continue;
                if (!NodeObjects.TryGetValue(s.attachTo, out var parentGo)) continue;
                if (!NodeObjects.TryGetValue(s.id, out var childGo)) continue;
                // 约束：挂到父结构下的子结构不可独立可动（否则 _basePos 世界基准与父位移冲突错位）。
                // 子结构只随父结构运动；移除其可动控制器。
                if (s.movable)
                {
                    var ctl = childGo.GetComponent<StructureController>();
                    if (ctl != null) { Structures.Remove(s.id); Destroy(ctl); }
                }
                childGo.transform.SetParent(parentGo.transform, true);
            }

            // 第三遍：应用可动结构的初始档位（关卡可预置起始态）
            foreach (var s in data.structures)
            {
                if (s.movable && s.initialStep > 0 && Structures.TryGetValue(s.id, out var ctl0))
                    ctl0.SetStep(s.initialStep);
            }
            RefreshNodes();

            // 断桥 + 光桥
            var bridgeShader = Shader.Find("Huilang/LightBridge") ?? Shader.Find("Unlit/Color");
            _bridgeMatTemplate = new Material(bridgeShader);
            if (_bridgeMatTemplate.HasProperty("_Color"))
                _bridgeMatTemplate.SetColor("_Color", new Color(1f, 0.88f, 0.6f, 0.0f));
            foreach (var gap in data.gaps)
            {
                var a = Nodes[gap.from]; var b = Nodes[gap.to];
                // 加载预生成光桥模型（单位梁），运行时只做缩放/旋转，不生成几何
                var bridge = ModelLibrary.Spawn("SM_Beam", transform);
                bridge.name = $"LightBridge_{gap.from}_{gap.to}";
                bridge.transform.position = (a + b) * 0.5f + Vector3.up * 0.06f;
                Vector3 dir = b - a;
                bridge.transform.localScale = new Vector3(0.85f, 0.83f, dir.magnitude);
                bridge.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                var mat = new Material(_bridgeMatTemplate);
                foreach (var mr in bridge.GetComponents<MeshRenderer>()) mr.material = mat;
                _gaps.Add(new GapView { data = gap, bridge = bridge, bridgeMat = mat });
            }
            _gapState = new bool[_gaps.Count];

            // 艾拉
            if (EllaController.Instance == null)
            {
                var ella = new GameObject("Ella");
                ella.AddComponent<EllaController>();
            }
            var ec = EllaController.Instance;
            ec.Bind(this);
            ec.Configure(MathUtil.TryHex(data.palette.scarf, out var sc) ? sc : Color.red);
            ec.transform.position = Nodes[data.playerStart];
            CurrentNode = data.playerStart;
            Steps = 0;
            Completed = false;

            // 小女孩
            var existingGirl = FindObjectOfType<GirlEcho>();
            if (existingGirl) Destroy(existingGirl.gameObject);
            if (!string.IsNullOrEmpty(data.girlAt) && Nodes.ContainsKey(data.girlAt))
            {
                var girl = new GameObject("GirlEcho");
                girl.transform.SetParent(transform, false);
                girl.transform.position = Nodes[data.girlAt];
                var ge = girl.AddComponent<GirlEcho>();
                ge.Configure();
                _girlBase = girl.transform.position;
            }

            // 相机初始机位
            var cam = data.camera;
            var c = cam ?? new CameraHint();
            IllusionCamera.Instance?.SetView(c.az, c.el, c.dist, new Vector3(c.tx, c.ty, c.tz), true);
            IllusionCamera.Instance?.SetProjection(c.ortho, true);

            EvaluateGaps();
        }

        /// <summary>
        /// 每帧刷新动态节点：结构（尤其可动结构与其挂载子结构）运动后，
        /// 顶面世界坐标随之改变，寻路图与光桥随之更新——滑动底座/伸缩阶梯/重力反转真实生效。
        /// </summary>
        private void RefreshNodes()
        {
            foreach (var kv in _nodeAnchors)
                if (kv.Value != null)
                    Nodes[kv.Key] = kv.Value.position;
        }

        /// <summary>每帧判定视角唯一解：方位角/俯仰角/投影态 + 多重结构对齐（错觉叠加）</summary>
        public void EvaluateGaps()
        {
            var cam = IllusionCamera.Instance;
            if (cam == null) return;
            // 辅助模式每帧同步（设置面板可实时切换）
            _assistMode = SaveSystem.Load().assistMode;
            for (int i = 0; i < _gaps.Count; i++)
            {
                var g = _gaps[i];
                bool aligned = IsGapAligned(g.data, cam);
                g.active = _assistMode || aligned;   // 辅助模式下光桥常亮，给出引导
                _gapState[i] = aligned;
            }
        }

        private bool IsGapAligned(GapData gap, IllusionCamera cam)
        {
            var sol = gap.solution;
            // 条件一：唯一机位（方位角 + 俯仰角 + 正交/透视态）
            bool azOK = Mathf.Abs(MathUtil.DeltaAngle(cam.azimuth, sol.az)) <= sol.tolAz;
            bool elOK = Mathf.Abs(cam.elevation - sol.el) <= sol.tolEl;
            bool projOK = cam.orthoState == sol.ortho;
            if (!(azOK && elOK && projOK)) return false;

            // 条件一·增强：屏幕投影重合校验（视错觉的物理层，overlapTol>0 时启用）
            if (sol.overlapTol > 0f && Nodes.ContainsKey(gap.from) && Nodes.ContainsKey(gap.to))
            {
                float sd = cam.ScreenDistance(Nodes[gap.from], Nodes[gap.to]);
                if (sd > sol.overlapTol) return false;
            }

            // 条件二（第一章兼容）：按序号取可动结构对齐
            if (gap.requiresRotator >= 0 && !IsRotatorAligned(gap.requiresRotator)) return false;

            // 条件三（多重错觉叠加）：所有指定结构必须同时处于目标档位
            if (gap.requires != null)
            {
                foreach (var req in gap.requires)
                {
                    if (string.IsNullOrEmpty(req.structureId)) continue;
                    if (!Structures.TryGetValue(req.structureId, out var ctl)) return false;
                    if (!ctl.IsAlignedTo(req.alignTo)) return false;
                }
            }
            return true;
        }

        private bool IsRotatorAligned(int index)
        {
            var rotators = Structures.Values.Where(s => s.Kind == MovableKind.RotateY).ToList();
            if (index < 0 || index >= rotators.Count) return false;
            return rotators[index].IsAligned();
        }

        void Update()
        {
            // 结构（含滑动底座带动的子结构）运动 → 节点实时跟随
            RefreshNodes();
            // 光桥端点跟随最新节点位置（断桥两端可能已被滑动/伸缩移开）
            foreach (var g in _gaps)
            {
                if (g.bridge == null) continue;
                var a = Nodes[g.data.from]; var b = Nodes[g.data.to];
                Vector3 dir = b - a;
                g.bridge.transform.position = (a + b) * 0.5f + Vector3.up * 0.06f;
                g.bridge.transform.localScale = new Vector3(0.85f, 0.83f, Mathf.Max(0.01f, dir.magnitude));
                if (dir.sqrMagnitude > 0.0001f)
                    g.bridge.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
            EvaluateGaps();
            // 光桥渐显渐隐
            foreach (var g in _gaps)
            {
                g.k = Mathf.MoveTowards(g.k, g.active ? 1f : 0f, Time.deltaTime * 3f);
                g.bridge.SetActive(g.k > 0.01f);
                if (g.bridgeMat.HasProperty("_Color"))
                {
                    float pulse = 0.55f + 0.18f * Mathf.Sin(Time.time * 2.4f);
                    g.bridgeMat.SetColor("_Color", new Color(1f, 0.88f, 0.6f, g.k * pulse));
                }
            }
        }

        /// <summary>点击世界点：找到最近节点并寻路</summary>
        public void HandleTap(Vector2 screenPos)
        {
            var mainCam = IllusionCamera.Instance != null ? IllusionCamera.Instance.UnityCamera : Camera.main;
            if (mainCam == null) return;
            // 找离点击射线最近的可达节点（用屏幕距离，容错好）
            string best = null; float bestD = 0.12f;
            Vector2 mouseVp = mainCam.ScreenToViewportPoint(screenPos);
            foreach (var kv in Nodes)
            {
                Vector3 sp = mainCam.WorldToViewportPoint(kv.Value);
                if (sp.z <= 0) continue;
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), mouseVp);
                if (d < bestD) { bestD = d; best = kv.Key; }
            }
            if (best != null && best != CurrentNode)
                TryMoveTo(best);
        }

        /// <summary>
        /// 长按：命中带记忆旧物的节点触发闪回；命中可动结构则旋转。
        /// 闪回检测必须覆盖「全部节点」——旧物(玩具/照片/药瓶)常挂在不可动平台或
        /// 不可见参照物上，若只看可动 Structures，绝大多数闪回将永不触发。
        /// </summary>
        public void HandleLongPress(Vector2 screenPos)
        {
            var mainCam = IllusionCamera.Instance != null ? IllusionCamera.Instance.UnityCamera : Camera.main;
            if (mainCam == null) return;
            Vector2 mouseVp = mainCam.ScreenToViewportPoint(screenPos);

            // 在全部节点里找最近者（用于旧物闪回）
            string bestAny = null; float bestAnyD = 0.14f;
            // 在可动结构里找最近者（用于旋转交互）
            string bestMovable = null; float bestMovableD = 0.12f;
            foreach (var kv in Nodes)
            {
                Vector3 sp = mainCam.WorldToViewportPoint(kv.Value);
                if (sp.z <= 0) continue;
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), mouseVp);
                if (d < bestAnyD) { bestAnyD = d; bestAny = kv.Key; }
                if (Structures.ContainsKey(kv.Key) && d < bestMovableD)
                { bestMovableD = d; bestMovable = kv.Key; }
            }

            // 旧物闪回：长按任意挂有记忆旧物的节点 → 触发 3-5 秒闪回
            if (bestAny != null && Data.flashbacks != null)
            {
                foreach (var fb in Data.flashbacks)
                {
                    if (fb.structureId == bestAny)
                    {
                        OnFlashback?.Invoke(fb.icon, fb.text);
                        AudioDirector.Instance?.Play("tap");
                        return;
                    }
                }
            }
            // 旋转：命中可动结构
            if (bestMovable != null && Structures.TryGetValue(bestMovable, out var ctl))
                ctl.Interact(() => EvaluateGaps());
        }

        private bool IsLinkActive(string from, string to)
        {
            // 普通相邻连接
            foreach (var l in Data.links)
                if ((l.from == from && l.to == to) || (l.from == to && l.to == from)) return true;
            // 断桥：辅助模式下恒通（关闭错位判定，还原休闲体验）；否则需机位对齐
            for (int i = 0; i < _gaps.Count; i++)
            {
                var g = _gaps[i].data;
                if ((g.from == from && g.to == to) || (g.from == to && g.to == from))
                {
                    if (_assistMode || _gapState[i]) return true;
                }
            }
            return false;
        }

        /// <summary>BFS 寻路；若目标需经过未对齐断桥，触发错位滑落回馈</summary>
        private void TryMoveTo(string target)
        {
            if (EllaController.Instance == null || EllaController.Instance.IsMoving) return;
            var path = BFS(CurrentNode, target, out string blockedAt, out string blockedTo);
            if (path == null)
            {
                // 错位判定：走到断桥起点滑落，回馈空间信息
                if (blockedAt != null)
                {
                    Vector3 from = Nodes[blockedAt], toward = Nodes[blockedTo];
                    AudioDirector.Instance?.Play("break");
                    EllaController.Instance.StartCoroutine(
                        EllaController.Instance.Slip(from, toward, null));
                }
                return;
            }

            var points = path.Select(id => Nodes[id]).ToList();
            string fromNode = CurrentNode;
            CurrentNode = target;
            Steps += path.Count - 1;
            OnStep?.Invoke(Steps);
            EllaController.Instance.StartCoroutine(
                EllaController.Instance.Walk(points, null, () =>
                {
                    AudioDirector.Instance?.Play("arrive");
                    if (target == Data.goal && !Completed)
                    {
                        Completed = true;
                        OnCompleted?.Invoke();
                    }
                }));
        }

        private List<string> BFS(string start, string goal, out string blockedAt, out string blockedTo)
        {
            blockedAt = blockedTo = null;
            var q = new Queue<string>();
            var prev = new Dictionary<string, string>();
            var visited = new HashSet<string> { start };
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                if (cur == goal) break;
                foreach (var other in Nodes.Keys)
                {
                    if (visited.Contains(other)) continue;
                    if (IsLinkActive(cur, other))
                    {
                        visited.Add(other); prev[other] = cur; q.Enqueue(other);
                    }
                    else
                    {
                        bool isGap = Data.gaps.Any(g =>
                            (g.from == cur && g.to == other) || (g.from == other && g.to == cur));
                        if (isGap && blockedAt == null) { blockedAt = cur; blockedTo = other; }
                    }
                }
            }
            if (!visited.Contains(goal)) return null;
            var path = new List<string>();
            var node = goal;
            while (node != start) { path.Insert(0, node); node = prev[node]; }
            path.Insert(0, start);
            return path;
        }

        public GirlEcho GetGirl() => FindObjectOfType<GirlEcho>();

        private static void Destroy(UnityEngine.Object o) { UnityEngine.Object.Destroy(o); }
    }
}
