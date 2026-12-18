using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 小女孩：半透明、边缘泛光的"未显影"质感（预生成 CH_Girl 模型）。
    /// 第一章她总跑在前面，第 7 关第一次回头，脸是模糊的。
    /// "模糊"通过降低整个人物的显影强度实现，不依赖任何运行时几何。
    /// </summary>
    public class GirlEcho : MonoBehaviour
    {
        private Material _ghostMat;
        private float _baseY;
        private float _clarity = 1f;
        private Color _baseTint = new Color(1f, 0.96f, 0.87f);

        public void Configure(Color? tint = null)
        {
            _baseY = transform.position.y;
            if (tint.HasValue) _baseTint = tint.Value;

            // 加载离线预生成的小女孩模型（半透明泛光/未显影质感，顶点色含泛光晕环）
            var visual = ModelLibrary.Spawn("CH_Girl", transform, Vector3.zero, Vector3.one);
            visual.name = "GirlVisual";

            // 独立材质实例：转身时可单独降低显影强度（脸变模糊 = 整个人变未显影）
            var sh = Shader.Find("Huilang/GirlGhost")
                     ?? Shader.Find("Huilang/VertexLit")
                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Unlit/Color");
            _ghostMat = new Material(sh);
            ApplyTint(_clarity);
            foreach (var mr in visual.GetComponentsInChildren<MeshRenderer>())
                mr.sharedMaterial = _ghostMat;
        }

        private void ApplyTint(float clarity)
        {
            Color c = new Color(_baseTint.r, _baseTint.g, _baseTint.b, Mathf.Lerp(0.22f, 0.95f, clarity));
            Color glow = new Color(1f, 0.9f, 0.7f, clarity);
            if (_ghostMat == null) return;
            if (_ghostMat.HasProperty("_BaseColor")) _ghostMat.SetColor("_BaseColor", c);
            if (_ghostMat.HasProperty("_Color")) _ghostMat.SetColor("_Color", c);
            if (_ghostMat.HasProperty("_GlowColor")) _ghostMat.SetColor("_GlowColor", glow);
            if (_ghostMat.HasProperty("_Tint")) _ghostMat.SetColor("_Tint", c);
        }

        void Update()
        {
            transform.position = new Vector3(transform.position.x,
                _baseY + Mathf.Sin(Time.time * 1.5f) * 0.04f, transform.position.z);
        }

        public void SetClarity(float v)
        {
            _clarity = v;
            ApplyTint(v);
        }

        /// <summary>第 7 关终幕：转身 + 脸由清晰到模糊（整个人渐渐未显影）</summary>
        public void PlayTurn(System.Action onDone)
        {
            StartCoroutine(TurnRoutine(onDone));
        }

        System.Collections.IEnumerator TurnRoutine(System.Action onDone)
        {
            Quaternion from = transform.rotation;
            Quaternion to = from * Quaternion.Euler(0, 180, 0);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / 2.2f;
                float k = MathUtil.SmoothStep(t);
                transform.rotation = Quaternion.Slerp(from, to, k);
                SetClarity(Mathf.Lerp(1f, 0.18f, k));
                yield return null;
            }
            onDone?.Invoke();
        }

        /// <summary>第 20 关王牌节点：女孩转身，揭示"她就是年轻时的艾拉"。
        /// 与第7关相反——这里是由模糊到清晰（真相显影），转身后定格，供镜头拉远。</summary>
        public void PlayRevealTurn(System.Action onDone)
        {
            StartCoroutine(RevealTurnRoutine(onDone));
        }

        System.Collections.IEnumerator RevealTurnRoutine(System.Action onDone)
        {
            Quaternion from = transform.rotation;
            Quaternion to = from * Quaternion.Euler(0, 180, 0);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / 2.6f;
                float k = MathUtil.SmoothStep(t);
                transform.rotation = Quaternion.Slerp(from, to, k);
                // 由未显影(模糊)转向清晰实体——真相浮出
                SetClarity(Mathf.Lerp(0.28f, 1f, k));
                yield return null;
            }
            onDone?.Invoke();
        }
    }
}
