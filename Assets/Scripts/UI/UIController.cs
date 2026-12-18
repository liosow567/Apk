using System;
using UnityEngine;
using UnityEngine.UI;

namespace Huilang.Poem
{
    /// <summary>
    /// 界面控制器：旧相册质感的开场、HUD、教学气泡、视角参考框、闪回、
    /// 记忆壁画、设置面板、终幕。全部运行时构建，不依赖预制体。
    /// </summary>
    public class UIController : MonoBehaviour
    {
        private Canvas _canvas;
        private GameObject _intro, _hud, _coach, _viewHint, _flashback, _mural, _finale, _settings, _loading, _ending;
        private Text _epiLine, _epiGhost;
        private Action _onEpilogueDone;
        private Coroutine _epilogueRoutine;
        private bool _epilogueReady;
        public bool EpilogueReady => _epilogueReady;
        private Text _hudName, _hudAct, _hudSteps, _coachText, _capYear, _capText;
        private Text _fbText; private Text _fbIcon;
        private Text _muralTitle, _muralText, _muralNo;
        private RawImage _muralImage;
        private Image _capPanel;
        private float _capTimer;

        public Action OnStart, OnNext, OnFinaleNext, OnHint, OnSettings, OnSettingsClose, OnReset, OnEpilogueTap;
        public Action<bool> OnAssistChanged;
        public Action<float> OnMusicChanged, OnSfxChanged;

        public void Build()
        {
            var canvasGo = new GameObject("UICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            canvasGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            BuildIntro(canvasGo.transform);
            BuildHUD(canvasGo.transform);
            BuildCoach(canvasGo.transform);
            BuildViewHint(canvasGo.transform);
            BuildCaption(canvasGo.transform);
            BuildFlashback(canvasGo.transform);
            BuildMural(canvasGo.transform);
            BuildFinale(canvasGo.transform);
            BuildEpilogue(canvasGo.transform);
            BuildSettings(canvasGo.transform);
            BuildLoading(canvasGo.transform);

            // 初始：只显示开场，其余全部隐藏
            ShowIntro(true);
            ShowHUD(false);
            _coach.SetActive(false);
            _viewHint.SetActive(false);
            _flashback.SetActive(false);
            _mural.SetActive(false);
            _finale.SetActive(false);
            _ending.SetActive(false);
            _settings.SetActive(false);
            // 加载遮罩由 GameManager 在进入游戏后隐藏；此处保留显示以覆盖首帧构建
        }

        void BuildIntro(Transform root)
        {
            _intro = UIFactory.Panel("Intro", root, new Color(0.91f, 0.82f, 0.67f, 1f));
            UIFactory.Stretch(_intro.GetComponent<RectTransform>());
            var mark = UIFactory.Text("Mark", _intro.transform, "✦", 34, UIFactory.Terra);
            Anchor(mark.rectTransform, new Vector2(0.5f, 0.74f), new Vector2(0, 0), new Vector2(90, 60));
            var title = UIFactory.Text("Title", _intro.transform, "回廊之诗", 96, UIFactory.Ink);
            Anchor(title.rectTransform, new Vector2(0.5f, 0.66f), new Vector2(0, 0), new Vector2(800, 150));
            var en = UIFactory.Text("EN", _intro.transform, "P O E M   O F   T H E   C O R R I D O R", 20, UIFactory.Muted);
            Anchor(en.rectTransform, new Vector2(0.5f, 0.595f), new Vector2(0, 0), new Vector2(900, 50));
            var chapter = UIFactory.Text("Chapter", _intro.transform, "第一章 · 静默之门", 32, UIFactory.Terra);
            Anchor(chapter.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(700, 70));
            var quote = UIFactory.Text("Quote", _intro.transform, "「 我记得你很小 」", 36, UIFactory.Muted);
            Anchor(quote.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0, 0), new Vector2(700, 80));
            var btn = UIFactory.Button("Start", _intro.transform, "走 进 回 廊", () => OnStart?.Invoke());
            Anchor(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.29f), new Vector2(0, 0), new Vector2(440, 96));
            var tip = UIFactory.Text("Tip", _intro.transform, "戴上耳机 · 让光带你走", 20, new Color(0.6f, 0.5f, 0.4f));
            Anchor(tip.rectTransform, new Vector2(0.5f, 0.2f), new Vector2(0, 0), new Vector2(600, 50));
        }

        void BuildHUD(Transform root)
        {
            _hud = new GameObject("HUD", typeof(RectTransform)); _hud.transform.SetParent(root, false);
            UIFactory.Stretch(_hud.GetComponent<RectTransform>());
            _hudAct = UIFactory.Text("Act", _hud.transform, "", 22, UIFactory.Terra, TextAnchor.MiddleLeft);
            Anchor(_hudAct.rectTransform, new Vector2(0.03f, 0.95f), new Vector2(0, 1), new Vector2(400, 50));
            _hudName = UIFactory.Text("Name", _hud.transform, "", 44, UIFactory.Ink, TextAnchor.MiddleLeft);
            Anchor(_hudName.rectTransform, new Vector2(0.03f, 0.9f), new Vector2(0, 1), new Vector2(400, 80));
            _hudSteps = UIFactory.Text("Steps", _hud.transform, "步 0", 30, UIFactory.Muted, TextAnchor.MiddleRight);
            Anchor(_hudSteps.rectTransform, new Vector2(0.78f, 0.93f), new Vector2(1, 1), new Vector2(300, 60));
            var hint = UIFactory.Button("HintBtn", _hud.transform, "◎", () => OnHint?.Invoke());
            Anchor(hint.GetComponent<RectTransform>(), new Vector2(0.88f, 0.93f), new Vector2(1, 1), new Vector2(80, 80));
            var set = UIFactory.Button("SetBtn", _hud.transform, "☰", () => OnSettings?.Invoke());
            Anchor(set.GetComponent<RectTransform>(), new Vector2(0.97f, 0.93f), new Vector2(1, 1), new Vector2(80, 80));
        }

        void BuildCoach(Transform root)
        {
            _coach = UIFactory.Panel("Coach", root, new Color(0.29f, 0.22f, 0.18f, 0.86f));
            Anchor(_coach.GetComponent<RectTransform>(), new Vector2(0.5f, 0.14f), new Vector2(0.5f, 0), new Vector2(880, 74));
            _coachText = UIFactory.Text("T", _coach.transform, "", 26, new Color(1f, 0.95f, 0.85f));
            UIFactory.Stretch(_coachText.rectTransform);
        }

        void BuildViewHint(Transform root)
        {
            _viewHint = UIFactory.Panel("ViewHint", root, new Color(0.96f, 0.9f, 0.78f, 0.9f));
            Anchor(_viewHint.GetComponent<RectTransform>(), new Vector2(0.84f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(240, 280));
            var t = UIFactory.Text("T", _viewHint.transform, "◎\n\n试着转动这个世界\n\n双击：视角参考", 22, UIFactory.Terra);
            UIFactory.Stretch(t.rectTransform);
        }

        void BuildCaption(Transform root)
        {
            var cap = new GameObject("Caption", typeof(RectTransform)); cap.transform.SetParent(root, false);
            UIFactory.Stretch(cap.GetComponent<RectTransform>());
            _capYear = UIFactory.Text("Year", cap.transform, "", 24, UIFactory.Terra);
            Anchor(_capYear.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(800, 50));
            _capText = UIFactory.Text("Text", cap.transform, "", 46, UIFactory.Ink);
            Anchor(_capText.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(900, 110));
            _capPanel = cap.GetComponent<Image>();
            if (_capPanel == null) _capPanel = cap.AddComponent<Image>();
            _capPanel.color = Color.clear;
            _capPanel.raycastTarget = false;
            _capYear.gameObject.SetActive(false); _capText.gameObject.SetActive(false);
        }

        void BuildFlashback(Transform root)
        {
            _flashback = UIFactory.Panel("Flashback", root, new Color(0.99f, 0.95f, 0.86f, 0.94f));
            UIFactory.Stretch(_flashback.GetComponent<RectTransform>());
            _fbIcon = UIFactory.Text("Icon", _flashback.transform, "", 88, UIFactory.Terra);
            Anchor(_fbIcon.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(300, 140));
            _fbText = UIFactory.Text("Text", _flashback.transform, "", 40, UIFactory.Ink);
            Anchor(_fbText.rectTransform, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.5f), new Vector2(880, 220));
        }

        void BuildMural(Transform root)
        {
            _mural = UIFactory.Panel("Mural", root, new Color(0.88f, 0.8f, 0.65f, 0.98f));
            UIFactory.Stretch(_mural.GetComponent<RectTransform>());
            var card = UIFactory.Panel("Card", _mural.transform, UIFactory.Paper);
            Anchor(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(900, 1200));
            var photoGo = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
            photoGo.transform.SetParent(card.transform, false);
            _muralImage = photoGo.GetComponent<RawImage>();
            Anchor(photoGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), new Vector2(560, 640));
            _muralNo = UIFactory.Text("No", card.transform, "", 22, UIFactory.Terra);
            Anchor(_muralNo.rectTransform, new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.5f), new Vector2(700, 50));
            _muralTitle = UIFactory.Text("Title", card.transform, "", 48, UIFactory.Ink);
            Anchor(_muralTitle.rectTransform, new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(700, 80));
            _muralText = UIFactory.Text("Text", card.transform, "", 28, UIFactory.Muted);
            Anchor(_muralText.rectTransform, new Vector2(0.5f, 0.16f), new Vector2(0.5f, 0.5f), new Vector2(740, 220));
            var next = UIFactory.Button("Next", card.transform, "继 续", () => OnNext?.Invoke());
            Anchor(next.GetComponent<RectTransform>(), new Vector2(0.5f, 0.055f), new Vector2(0.5f, 0.5f), new Vector2(360, 90));
        }

        void BuildFinale(Transform root)
        {
            _finale = UIFactory.Panel("Finale", root, new Color(0.96f, 0.91f, 0.8f, 1f));
            UIFactory.Stretch(_finale.GetComponent<RectTransform>());
            var blur = UIFactory.Text("Blur", _finale.transform, "◯", 160, new Color(0.85f, 0.75f, 0.6f, 0.5f));
            Anchor(blur.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(300, 300));
            var l1 = UIFactory.Text("L1", _finale.transform, "女孩第一次回过头", 38, UIFactory.Muted);
            Anchor(l1.rectTransform, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.5f), new Vector2(900, 80));
            var l2 = UIFactory.Text("L2", _finale.transform, "她的脸，是模糊的。", 56, UIFactory.Ink);
            Anchor(l2.rectTransform, new Vector2(0.5f, 0.39f), new Vector2(0.5f, 0.5f), new Vector2(950, 110));
            var sub = UIFactory.Text("Sub", _finale.transform, "—— 第一章 · 完 ——", 26, UIFactory.Terra);
            Anchor(sub.rectTransform, new Vector2(0.5f, 0.29f), new Vector2(0.5f, 0.5f), new Vector2(700, 60));
            var next = UIFactory.Button("Next", _finale.transform, "继续走下去", () => OnFinaleNext?.Invoke());
            Anchor(next.GetComponent<RectTransform>(), new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.5f), new Vector2(420, 96));
        }

        /// <summary>章节终幕（第一章完）——保留兼容；全书终局已改为留白尾声 Epilogue，不再走双选择。</summary>
        /// <summary>
        /// 留白尾声：不给答案、不做选择。空房 → 一行字 → 渐暗到黑 → 轻触回到开始。
        /// 呼应第二章「我好像忘了什么」，暗示这场寻找并未真正结束，为后续留白。
        /// </summary>
        void BuildEpilogue(Transform root)
        {
            _ending = UIFactory.Panel("Epilogue", root, new Color(0.07f, 0.07f, 0.08f, 1f));
            UIFactory.Stretch(_ending.GetComponent<RectTransform>());
            // 空相框：遗照已被取走，只剩框——比遗照更留白
            var frame = UIFactory.Text("Frame", _ending.transform, "▭", 120, new Color(0.32f, 0.30f, 0.29f, 0.35f));
            Anchor(frame.rectTransform, new Vector2(0.5f, 0.70f), new Vector2(0.5f, 0.5f), new Vector2(260, 260));
            // 极淡的循环残影：若隐若现的一行，暗示回廊仍在循环
            _epiGhost = UIFactory.Text("Ghost", _ending.transform, "好像……忘了什么。", 22, new Color(0.5f, 0.48f, 0.46f, 0f));
            Anchor(_epiGhost.rectTransform, new Vector2(0.5f, 0.33f), new Vector2(0.5f, 0.5f), new Vector2(900, 70));
            // 尾声主文字：逐句淡入
            _epiLine = UIFactory.Text("Line", _ending.transform, "", 28, new Color(0.78f, 0.75f, 0.71f, 0f));
            Anchor(_epiLine.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), new Vector2(960, 80));
            // 轻触提示：全程最低调，最后才浮现
            var tip = UIFactory.Text("Tip", _ending.transform, "轻触，回到开始", 18, new Color(0.4f, 0.38f, 0.37f, 0f));
            tip.name = "Tip";
            Anchor(tip.rectTransform, new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.5f), new Vector2(500, 60));
        }

        System.Collections.IEnumerator EpilogueRoutine()
        {
            string[] lines = {
                "她坐下来，很久，很久。",
                "床边的小熊满是灰，空相框里什么也没有。",
                "她想不起来，自己在等谁。"
            };
            float fade = 0.4f, hold = 2.6f;
            foreach (var line in lines)
            {
                _epiLine.text = line;
                yield return FadeText(_epiLine, 0f, 1f, fade);
                yield return new WaitForSecondsRealtime(hold);
                yield return FadeText(_epiLine, 1f, 0f, 0.5f);
            }
            // 循环残影浮出又隐去——「我好像忘了什么」，暗示轮回未止
            yield return FadeText(_epiGhost, 0f, 0.5f, 1.2f);
            yield return new WaitForSecondsRealtime(2.0f);
            yield return FadeText(_epiGhost, 0.5f, 0f, 1.2f);
            // 渐暗到近乎全黑，只留轻触提示
            var tip = _ending.transform.Find("Tip");
            if (tip != null)
            {
                var tt = tip.GetComponent<Text>();
                if (tt != null) yield return FadeText(tt, 0f, 0.55f, 1.4f);
            }
            _epilogueReady = true;
        }

        System.Collections.IEnumerator FadeText(Text t, float from, float to, float dur)
        {
            if (t == null) yield break;
            float e = 0;
            Color c = t.color;
            while (e < 1f)
            {
                e += Time.unscaledDeltaTime / Mathf.Max(0.01f, dur);
                float k = Mathf.Clamp01(e);
                c.a = Mathf.Lerp(from, to, k);
                t.color = c;
                yield return null;
            }
        }

        void BuildSettings(Transform root)
        {
            _settings = UIFactory.Panel("Settings", root, new Color(0.24f, 0.18f, 0.14f, 0.5f));
            UIFactory.Stretch(_settings.GetComponent<RectTransform>());
            var card = UIFactory.Panel("Card", _settings.transform, UIFactory.Paper);
            Anchor(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 900));
            var title = UIFactory.Text("Title", card.transform, "设 置", 44, UIFactory.Ink);
            Anchor(title.rectTransform, new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.5f), new Vector2(500, 80));

            AddToggle(card.transform, "辅助模式", 0.68f, v => OnAssistChanged?.Invoke(v));
            AddSlider(card.transform, "音乐", 0.52f, v => OnMusicChanged?.Invoke(v));
            AddSlider(card.transform, "音效", 0.38f, v => OnSfxChanged?.Invoke(v));
            var reset = UIFactory.Button("Reset", card.transform, "清除进度", () => OnReset?.Invoke());
            Anchor(reset.GetComponent<RectTransform>(), new Vector2(0.5f, 0.23f), new Vector2(0.5f, 0.5f), new Vector2(360, 80));
            var close = UIFactory.Button("Close", card.transform, "返 回", () => { ShowSettings(false); OnSettingsClose?.Invoke(); });
            Anchor(close.GetComponent<RectTransform>(), new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(360, 80));
        }

        void AddToggle(Transform parent, string label, float y, Action<bool> cb)
        {
            var l = UIFactory.Text(label, parent, label + "（关闭错位判定）", 28, UIFactory.Ink, TextAnchor.MiddleLeft);
            Anchor(l.rectTransform, new Vector2(0.1f, y), new Vector2(0, 0.5f), new Vector2(600, 60));
            var go = new GameObject("Toggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
            go.transform.SetParent(parent, false);
            Anchor(go.GetComponent<RectTransform>(), new Vector2(0.82f, y), new Vector2(0.5f, 0.5f), new Vector2(90, 50));
            var tog = go.GetComponent<Toggle>();
            var bg = go.GetComponent<Image>(); bg.color = UIFactory.Terra;
            var handle = UIFactory.Panel("Handle", go.transform, Color.white);
            Anchor(handle.GetComponent<RectTransform>(), new Vector2(0.75f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 40));
            tog.graphic = handle.GetComponent<Image>();
            tog.targetGraphic = bg;
            var sd = SaveSystem.Load();
            tog.isOn = sd.assistMode;
            tog.onValueChanged.AddListener(v => cb?.Invoke(v));
        }

        void AddSlider(Transform parent, string label, float y, Action<float> cb)
        {
            var l = UIFactory.Text(label, parent, label, 28, UIFactory.Ink, TextAnchor.MiddleLeft);
            Anchor(l.rectTransform, new Vector2(0.1f, y), new Vector2(0, 0.5f), new Vector2(300, 60));
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            Anchor(go.GetComponent<RectTransform>(), new Vector2(0.58f, y), new Vector2(0.5f, 0.5f), new Vector2(400, 50));
            var s = go.GetComponent<Slider>();
            var bg = UIFactory.Panel("BG", go.transform, new Color(0.8f, 0.72f, 0.6f));
            UIFactory.Stretch(bg.GetComponent<RectTransform>());
            var fillGo = UIFactory.Panel("Fill", bg.transform, UIFactory.Terra);
            Anchor(fillGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0, 0.5f), new Vector2(400, 50));
            s.fillRect = fillGo.GetComponent<RectTransform>();
            var handle = UIFactory.Panel("Handle", go.transform, Color.white);
            Anchor(handle.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 40));
            s.handleRect = handle.GetComponent<RectTransform>();
            var sd = SaveSystem.Load();
            s.value = label == "音乐" ? sd.musicVolume : sd.sfxVolume;
            s.onValueChanged.AddListener(v => cb?.Invoke(v));
        }

        void BuildLoading(Transform root)
        {
            _loading = UIFactory.Panel("Loading", root, new Color(0.91f, 0.82f, 0.67f, 1f));
            UIFactory.Stretch(_loading.GetComponent<RectTransform>());
            var t = UIFactory.Text("T", _loading.transform, "回廊之诗", 56, UIFactory.Ink);
            UIFactory.Stretch(t.rectTransform);
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
            rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
        }

        // ---------- 显示控制 ----------
        public void ShowIntro(bool show) => _intro.SetActive(show);
        public void ShowHUD(bool show) => _hud.SetActive(show);
        public void HideLoading() => _loading.SetActive(false);
        public void ShowSettings(bool show) => _settings.SetActive(show);

        public void SetLevelInfo(string act, string name)
        {
            _hudAct.text = act; _hudName.text = name;
        }

        public void SetSteps(int n) => _hudSteps.text = "步 " + n;

        public void ShowCoach(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) { _coach.SetActive(false); return; }
            _coachText.text = "✦  " + text;
            _coach.SetActive(true);
            CancelInvoke(nameof(HideCoach));
            Invoke(nameof(HideCoach), seconds);
        }
        void HideCoach() => _coach.SetActive(false);

        public void ShowViewHint(bool show) => _viewHint.SetActive(show);

        public void ShowCaption(string year, string caption)
        {
            _capYear.text = year; _capText.text = caption;
            _capYear.gameObject.SetActive(true); _capText.gameObject.SetActive(true);
            _capTimer = 4.2f;
        }

        public void ShowFlashback(string icon, string text, float seconds)
        {
            _fbIcon.text = icon; _fbText.text = text;
            _flashback.SetActive(true);
            CancelInvoke(nameof(HideFlashback));
            Invoke(nameof(HideFlashback), seconds);
        }
        void HideFlashback() => _flashback.SetActive(false);

        public void ShowMural(string no, string title, string text, Texture2D image, bool finale = false, bool interactive = true)
        {
            _muralNo.text = "MEMORY  " + no;
            _muralTitle.text = title; _muralText.text = text; _muralImage.texture = image;
            // 终章壁画不显示"继续"按钮：避免玩家误触 OnNext→NextLevel→ShowFinale
            // 与留白尾声叠加造成状态错乱。终章由 EndingSequence 自行推进到尾声。
            var nextBtn = _mural.transform.Find("Card/Next");
            if (nextBtn != null) nextBtn.gameObject.SetActive(interactive);
            _mural.SetActive(true);
        }
        public void HideMural() => _mural.SetActive(false);

        public void ShowFinale(bool show) => _finale.SetActive(show);

        /// <summary>显示留白尾声：逐句淡入 → 渐暗到黑 → 轻触回到开始（不给答案、不做选择）</summary>
        public void ShowEpilogue(Action onDone)
        {
            _onEpilogueDone = onDone;
            _epilogueReady = false;
            _epiLine.text = "";
            _epiLine.color = new Color(0.78f, 0.75f, 0.71f, 0f);
            _epiGhost.color = new Color(0.5f, 0.48f, 0.46f, 0f);
            var tip = _ending.transform.Find("Tip");
            if (tip != null)
            {
                var tt = tip.GetComponent<Text>();
                if (tt != null) tt.color = new Color(0.4f, 0.38f, 0.37f, 0f);
            }
            _ending.SetActive(true);
            if (_epilogueRoutine != null) StopCoroutine(_epilogueRoutine);
            _epilogueRoutine = StartCoroutine(EpilogueRoutine());
        }
        public void HideEpilogue()
        {
            if (_epilogueRoutine != null) { StopCoroutine(_epilogueRoutine); _epilogueRoutine = null; }
            _ending.SetActive(false);
        }

        /// <summary>尾声阶段轻触：序列未播完则快进到尾声末态，已播完则交给回调返回标题</summary>
        public void TapEpilogue()
        {
            if (!_epilogueReady && _epilogueRoutine != null)
            {
                StopCoroutine(_epilogueRoutine);
                _epilogueRoutine = null;
                _epiLine.text = "她想不起来，自己在等谁。";
                _epiLine.color = new Color(0.78f, 0.75f, 0.71f, 1f);
                _epiGhost.color = new Color(0.5f, 0.48f, 0.46f, 0f);
                var tip = _ending.transform.Find("Tip");
                if (tip != null) { var tt = tip.GetComponent<Text>(); if (tt != null) tt.color = new Color(0.4f, 0.38f, 0.37f, 0.55f); }
                _epilogueReady = true;
                return;
            }
            if (_epilogueReady) _onEpilogueDone?.Invoke();
        }

        void Update()
        {
            if (_capTimer > 0)
            {
                _capTimer -= Time.deltaTime;
                float a = Mathf.Clamp01(_capTimer / 0.8f) * Mathf.Clamp01((4.2f - _capTimer) / 0.6f);
                _capYear.color = new Color(UIFactory.Terra.r, UIFactory.Terra.g, UIFactory.Terra.b, a);
                _capText.color = new Color(UIFactory.Ink.r, UIFactory.Ink.g, UIFactory.Ink.b, a);
                if (_capTimer <= 0) { _capYear.gameObject.SetActive(false); _capText.gameObject.SetActive(false); }
            }
        }
    }
}
