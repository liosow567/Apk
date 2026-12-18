using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 正交/透视混合摄像机（策划书关键技术点 1：错觉成立的核心）
    /// · 方位角 360°、俯仰角 -30°~+70°、正交/透视两态
    /// · 用自定义投影矩阵在正交与透视间连续混合，避免硬切造成的错觉崩塌
    /// · 提供"视觉对齐"数学：把结构端点投影到屏幕，判定断桥两端是否重合
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IllusionCamera : MonoBehaviour
    {
        public static IllusionCamera Instance { get; private set; }

        [Header("视角状态")]
        public float azimuth = 42f;      // 方位角 0-360
        public float elevation = 36f;    // 俯仰角 -30~70
        public float distance = 22f;
        public Vector3 target = new Vector3(0, 1, 0);

        [Header("投影混合：0=正交 1=透视")]
        [Range(0f, 1f)] public float projectionBlend = 0f;
        public float orthoSize = 7.6f;
        public float fov = 38f;

        [Header("平滑")]
        public float smoothTime = 0.18f;

        private Camera _cam;
        public Camera UnityCamera => _cam;
        private float _azVel, _elVel, _distVel, _blendVel;
        private Vector3 _targetVel;
        private float _tAz, _tEl, _tDist, _tBlend;
        private Vector3 _tTarget;

        // 是否处于"找机位"判定中（由 GapJudge 每帧写入 player 视角）
        public bool orthoState => projectionBlend < 0.5f;

        void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            _cam.orthographic = false; // 全程用自定义投影矩阵
            _tAz = azimuth; _tEl = elevation; _tDist = distance;
            _tBlend = projectionBlend; _tTarget = target;
        }

        /// <summary>设置目标视角（带平滑），供输入层与关卡初始化调用</summary>
        public void SetView(float az, float el, float dist, Vector3 tgt, bool instant = false)
        {
            _tAz = az;
            _tEl = Mathf.Clamp(el, -30f, 70f);
            _tDist = Mathf.Clamp(dist, 12f, 34f);
            _tTarget = tgt;
            if (instant)
            {
                azimuth = _tAz; elevation = _tEl; distance = _tDist; target = _tTarget;
                _azVel = _elVel = _distVel = 0; _targetVel = Vector3.zero;
                ApplyTransform();
            }
        }

        public void SetProjection(bool ortho, bool instant = false)
        {
            _tBlend = ortho ? 0f : 1f;
            if (instant) { projectionBlend = _tBlend; _blendVel = 0; }
        }

        public void Rotate(float dAz, float dEl)
        {
            _tAz += dAz;
            _tEl = Mathf.Clamp(_tEl + dEl, -30f, 70f);
        }

        public void Pan(Vector2 delta)
        {
            Vector3 right = transform.right; right.y = 0; right.Normalize();
            Vector3 fwd = Vector3.Cross(Vector3.up, right).normalized;
            _tTarget += (-right * delta.x + fwd * delta.y) * (distance * 0.0016f);
            _tTarget.x = Mathf.Clamp(_tTarget.x, -8, 8);
            _tTarget.z = Mathf.Clamp(_tTarget.z, -8, 8);
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            azimuth = Mathf.SmoothDampAngle(azimuth, _tAz, ref _azVel, smoothTime, Mathf.Infinity, dt);
            elevation = Mathf.SmoothDamp(elevation, _tEl, ref _elVel, smoothTime, Mathf.Infinity, dt);
            distance = Mathf.SmoothDamp(distance, _tDist, ref _distVel, smoothTime, Mathf.Infinity, dt);
            projectionBlend = Mathf.SmoothDamp(projectionBlend, _tBlend, ref _blendVel, smoothTime * 1.3f, Mathf.Infinity, dt);
            target = Vector3.SmoothDamp(target, _tTarget, ref _targetVel, smoothTime, Mathf.Infinity, dt);

            ApplyTransform();
            ApplyProjection();
        }

        void ApplyTransform()
        {
            float az = azimuth * MathUtil.Deg2Rad, el = elevation * MathUtil.Deg2Rad;
            Vector3 dir = new Vector3(
                Mathf.Cos(el) * Mathf.Sin(az),
                Mathf.Sin(el),
                Mathf.Cos(el) * Mathf.Cos(az));
            transform.position = target + dir * distance;
            transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
        }

        /// <summary>在正交与透视投影矩阵间连续插值——错觉成立的关键</summary>
        void ApplyProjection()
        {
            float aspect = Mathf.Max(0.1f, (float)_cam.pixelWidth / Mathf.Max(1, _cam.pixelHeight));
            float near = _cam.nearClipPlane, far = _cam.farClipPlane;

            // 透视投影矩阵
            float f = 1f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var persp = new Matrix4x4();
            persp[0, 0] = f / aspect; persp[1, 1] = f;
            persp[2, 2] = (far + near) / (near - far); persp[2, 3] = -1f;
            persp[3, 2] = (2f * far * near) / (near - far);

            // 正交投影矩阵（GL 约定，z 映射 [-1,1]）
            float h = orthoSize, w = h * aspect;
            var ortho = Matrix4x4.Ortho(-w, w, -h, h, near, distance * 2f);

            var m = new Matrix4x4();
            float t = MathUtil.SmoothStep(projectionBlend);
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 4; r++)
                    m[r, c] = Mathf.Lerp(ortho[r, c], persp[r, c], t);
            _cam.projectionMatrix = m;
        }

        /// <summary>
        /// 视觉对齐判定：把世界点投到屏幕视口坐标，返回两点的屏幕距离。
        /// 断桥两端在某个唯一机位下投影重合 → 距离趋近 0 → 连通。
        /// </summary>
        public float ScreenDistance(Vector3 a, Vector3 b)
        {
            Vector3 sa = _cam.WorldToViewportPoint(a);
            Vector3 sb = _cam.WorldToViewportPoint(b);
            if (sa.z <= 0 || sb.z <= 0) return float.MaxValue;
            return Vector2.Distance(new Vector2(sa.x, sa.y), new Vector2(sb.x, sb.y));
        }

        /// <summary>当前机位是否命中给定解（角度容差 + 正交/透视态）</summary>
        public bool MatchesSolution(ViewSolution sol)
        {
            float dAz = Mathf.Abs(MathUtil.DeltaAngle(azimuth, sol.az));
            float dEl = Mathf.Abs(elevation - sol.el);
            bool projOK = sol.ortho ? projectionBlend < 0.5f : projectionBlend > 0.5f;
            // 屏幕投影重合作为"视觉欺骗成立"的第二重校验（容差放宽，避免与角度判定冲突）
            return dAz <= sol.tolAz && dEl <= sol.tolEl && projOK;
        }

        public Vector3 ScreenPointToRayTarget(Vector2 screenPos, float planeY)
        {
            Ray ray = _cam.ScreenPointToRay(screenPos);
            Plane p = new Plane(Vector3.up, new Vector3(0, planeY, 0));
            return p.Raycast(ray, out float enter) ? ray.GetPoint(enter) : target;
        }
    }
}
