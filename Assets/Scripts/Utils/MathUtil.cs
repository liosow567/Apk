using UnityEngine;

namespace Huilang.Poem
{
    public static class MathUtil
    {
        public const float Deg2Rad = Mathf.PI / 180f;

        /// <summary>角度差，结果落在 [-180, 180]，解决 359°≈1° 的环绕问题</summary>
        public static float DeltaAngle(float a, float b)
        {
            float d = (a - b) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }

        public static float SmoothDamp(float cur, float target, ref float vel, float smooth, float dt)
        {
            return Mathf.SmoothDamp(cur, target, ref vel, smooth, Mathf.Infinity, dt);
        }

        /// <summary>平滑步进（缓入缓出）</summary>
        public static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>解析 HTML 颜色串（F2DDB6）为 Color</summary>
        public static bool TryHex(string hex, out Color c)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out c)) return true;
            c = Color.white;
            return false;
        }
    }
}
