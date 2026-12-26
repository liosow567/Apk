using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 艾拉：无五官、无性别特征的剪影式小人，披一条会飘的围巾。
    /// 围巾颜色 = 记忆完整度（第一章为暖橙）。
    /// 点击寻路 → 沿节点自动移动（BFS，断桥连通状态实时影响图）。
    /// </summary>
    public class EllaController : MonoBehaviour
    {
        public static EllaController Instance { get; private set; }

        private Transform _scarf;
        private bool _moving;
        private LevelRuntime _runtime;

        void Awake() { Instance = this; }

        public void Configure(Color scarfColor)
        {
            // 加载离线预生成的艾拉模型（无五官剪影 + 暖橙飘围巾，明暗已烘焙进顶点色）
            var visual = ModelLibrary.Spawn("CH_Ella", transform, Vector3.zero, Vector3.one);
            visual.name = "EllaVisual";

            // 模型内围巾子物体（若建模时分组命名）用于飘动；否则用整体轻微摆动作为替代
            _scarf = FindChild(visual.transform, "Scarf");
            if (_scarf == null) _scarf = visual.transform; // 退化：整体轻微摆动
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform c in root) if (c.name == name) return c;
            return null;
        }

        void Update()
        {
            // 围巾/身体轻微飘动：预生成模型整体做柔和摇摆，保持剪影的呼吸感
            if (_scarf != null)
            {
                float t = Time.time;
                float sway = Mathf.Sin(t * 2.2f) * 3.2f;
                _scarf.localRotation = Quaternion.Euler(0, 0, sway);
            }
        }

        public bool IsMoving => _moving;
        public void Bind(LevelRuntime rt) { _runtime = rt; }

        /// <summary>沿节点列表移动（节点间带小跳跃弧线）</summary>
        public IEnumerator Walk(List<Vector3> points, System.Action onStep, System.Action onArrive)
        {
            _moving = true;
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                float dur = Mathf.Max(0.25f, Vector3.Distance(a, b) / 2.6f);
                float t = 0;
                Vector3 flatA = new Vector3(a.x, a.y, a.z), flatB = new Vector3(b.x, b.y, b.z);
                Vector3 dir = flatB - flatA;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                while (t < 1f)
                {
                    t += Time.deltaTime / dur;
                    Vector3 p = Vector3.Lerp(flatA, flatB, MathUtil.SmoothStep(t));
                    p.y += Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.18f; // 小跳跃
                    transform.position = p;
                    yield return null;
                }
                transform.position = flatB;
                AudioDirector.Instance?.Play("step");
                onStep?.Invoke();
            }
            _moving = false;
            onArrive?.Invoke();
        }

        /// <summary>错位滑落：未对齐时踩上去滑落回起点，不惩罚只回馈空间信息</summary>
        public IEnumerator Slip(Vector3 from, Vector3 toward, System.Action onDone)
        {
            _moving = true;
            Vector3 dir = (toward - from).normalized;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.9f;
                if (t < 0.4f)
                    transform.position = Vector3.Lerp(from, from + dir * 1.0f, t / 0.4f);
                else
                {
                    float k = (t - 0.4f) / 0.6f;
                    Vector3 pos = Vector3.Lerp(from + dir * 1.0f, from, k);
                    pos.y = from.y - Mathf.Sin(k * Mathf.PI) * 1.1f;
                    transform.position = pos;
                }
                yield return null;
            }
            transform.position = from;
            _moving = false;
            onDone?.Invoke();
        }
    }
}
