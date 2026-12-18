using UnityEngine;
using UnityEngine.UI;

namespace Huilang.Poem
{
    /// <summary>UI 视觉工厂：极简、纸质纹理、旧相册排版。</summary>
    public static class UIFactory
    {
        public static readonly Color Paper = new Color(0.957f, 0.918f, 0.843f);
        public static readonly Color Ink = new Color(0.29f, 0.22f, 0.18f);
        public static readonly Color Terra = new Color(0.77f, 0.42f, 0.27f);
        public static readonly Color Muted = new Color(0.55f, 0.45f, 0.36f);

        public static Font LoadFont()
        {
            // 优先加载系统中文字体，保证中文显示
            string[] names = { "Noto Sans CJK SC", "Source Han Sans SC", "Microsoft YaHei", "PingFang SC", "Arial Unicode MS" };
            var f = Font.CreateDynamicFontFromOSFont(names, 32);
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }

        public static GameObject Panel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        public static Text Text(string name, Transform parent, string content, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = LoadFont(); t.fontSize = size; t.color = color;
            t.alignment = anchor; t.text = content;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            return t;
        }

        public static Button Button(string name, Transform parent, string label, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(1f, 0.97f, 0.9f, 0.9f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.93f, 0.8f);
            colors.pressedColor = new Color(0.9f, 0.8f, 0.65f);
            btn.colors = colors;
            var t = Text("Label", go.transform, label, 24, Ink);
            Stretch(t.rectTransform);
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        public static RectTransform Rect(Transform t)
        {
            return t.GetComponent<RectTransform>();
        }
    }
}
