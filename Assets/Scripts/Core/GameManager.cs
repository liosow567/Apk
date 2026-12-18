using System.Collections;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 游戏主控（策划书·状态机）：开场 → 关卡（解谜）→ 记忆壁画 → 下一关 → 章节终幕。
    /// 零对白，全靠场景、光影、壁画、环境音推进叙事。
    /// 壁画为预生成 PNG（Resources/Art/Murals），运行时只加载不绘制。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        enum State { Intro, Playing, Mural, Finale, Settings }
        private State _state;
        private State _stateBeforeSettings;
        private int _levelIndex;
        private LevelRuntime _runtime;
        private UIController _ui;
        private AudioDirector _audio;
        private SaveData _save;
        private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (FindObjectOfType<GameManager>() != null) return;
            var go = new GameObject("GameManager");
            go.AddComponent<GameManager>();
        }

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _ui = gameObject.AddComponent<UIController>();
            _save = SaveSystem.Load();

            // 音频主控：确保存在（无场景挂载时自动创建）
            _audio = AudioDirector.Instance;
            if (_audio == null)
            {
                var audioGo = new GameObject("AudioDirector");
                _audio = audioGo.AddComponent<AudioDirector>();
            }

            // 摄像机：空工程也要能渲染（自动创建主相机 + 错觉控制器）
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.91f, 0.82f, 0.67f);
                camGo.transform.position = new Vector3(0, 14, -18);
                camGo.AddComponent<AudioListener>();
            }
            if (cam.GetComponent<IllusionCamera>() == null)
                cam.gameObject.AddComponent<IllusionCamera>();

            // 主方向光：强方向光 + 柔和阴影（光是唯一的描边笔）
            if (FindObjectOfType<Light>() == null)
            {
                var lightGo = new GameObject("Sun Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1f, 0.93f, 0.8f);
                light.intensity = 1.5f;
                light.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(48, -38, 0);
            }

            // 输入路由
            if (FindObjectOfType<TouchInputRouter>() == null)
                gameObject.AddComponent<TouchInputRouter>();
        }

        void Start()
        {
            _ui.Build();
            WireUI();
            WireInput();
            _ui.HideLoading();
            _state = State.Intro;
            _ui.ShowIntro(true);
            _ui.ShowHUD(false);
        }

        /// <summary>输入事件只订阅一次（避免每帧 -= += 的低效反模式）</summary>
        void WireInput()
        {
            var input = TouchInputRouter.Instance;
            if (input == null) return;
            input.OnTap -= OnTap;
            input.OnTap += OnTap;
            input.OnLongPress -= OnLongPress;
            input.OnLongPress += OnLongPress;
            input.OnPinchToggle -= OnPinch;
            input.OnPinchToggle += OnPinch;
        }

        void WireUI()
        {
            _ui.OnStart += StartGame;
            _ui.OnNext += NextLevel;
            _ui.OnFinaleNext += ReturnToTitle;
            _ui.OnHint += ShowHint;
            _ui.OnSettings += OpenSettings;
            _ui.OnSettingsClose += CloseSettings;
            _ui.OnAssistChanged += v => { _save.assistMode = v; SaveSystem.Save(_save); };
            _ui.OnMusicChanged += v => { _save.musicVolume = v; _audio?.SetMusicVolume(v); SaveSystem.Save(_save); };
            _ui.OnSfxChanged += v => { _save.sfxVolume = v; _audio?.SetSfxVolume(v); SaveSystem.Save(_save); };
            _ui.OnReset += () =>
            {
                SaveSystem.Reset();
                _save = new SaveData();
                LevelDatabase.Reload();
                _audio?.SetMusicVolume(_save.musicVolume);
                _audio?.SetSfxVolume(_save.sfxVolume);
                _ui.ShowSettings(false);
                _ui.HideEpilogue();
                _ui.HideMural();
                _ui.ShowFinale(false);
                _ui.ShowHUD(false);
                _ui.ShowIntro(true);
                _levelIndex = 0;
                _state = State.Intro;
            };
        }

        void StartGame()
        {
            _audio?.StartMusic();
            _levelIndex = 0;
            _ui.ShowIntro(false);
            LoadLevel(_levelIndex);
        }

        void LoadLevel(int index)
        {
            var data = LevelDatabase.Get(index);
            if (data == null) { Debug.LogError("[GameManager] 关卡数据为空: " + index); return; }

            // 清理上一关
            if (_runtime != null) Destroy(_runtime.gameObject);
            foreach (var e in FindObjectsOfType<EllaController>()) Destroy(e.gameObject);
            foreach (var g in FindObjectsOfType<GirlEcho>()) Destroy(g.gameObject);

            var go = new GameObject("LevelRuntime");
            _runtime = go.AddComponent<LevelRuntime>();
            _runtime.Build(data);
            _runtime.OnCompleted -= OnLevelComplete;
            _runtime.OnCompleted += OnLevelComplete;
            _runtime.OnStep -= OnStep;
            _runtime.OnStep += OnStep;
            _runtime.OnFlashback -= OnFlashback;
            _runtime.OnFlashback += OnFlashback;

            // 摄像机初始机位（策划书：每关给定初始 az/el + 正交/透视）
            var cam = IllusionCamera.Instance;
            var hint = data.camera ?? new CameraHint();
            if (cam != null)
            {
                cam.SetView(hint.az, hint.el, hint.dist,
                            new Vector3(hint.tx, hint.ty, hint.tz), true);
                cam.SetProjection(hint.ortho, true);
            }

            // 章节氛围：色板随章节切换（第一章暖橙 / 第二章冷靛 / 第三章灰烬）
            ApplyChapterMood(data);

            // 艾拉由 LevelRuntime.Build 内部创建并配置（避免重复实例化）

            _ui.ShowHUD(true);
            _ui.SetLevelInfo(data.meta.act ?? "第一章", data.meta.name);
            _ui.SetSteps(0);
            _ui.ShowCaption(data.year, data.caption);
            if (!string.IsNullOrEmpty(data.coach)) _ui.ShowCoach(data.coach, 4.5f);
            _state = State.Playing;
            _busy = false;
        }

        void OnStep(int steps) { _ui.SetSteps(steps); }

        void OnFlashback(string icon, string text)
        {
            _ui.ShowFlashback(icon, text, 3.6f);
            _audio?.Play("tap");
        }

        void OnLevelComplete()
        {
            if (_busy) return;
            _busy = true;
            var data = LevelDatabase.Get(_levelIndex);
            if (data == null) return;

            // 解锁进度 + 记录
            if (!_save.viewedMurals.Contains(data.meta.order))
                _save.viewedMurals.Add(data.meta.order);
            _save.unlockedLevel = Mathf.Max(_save.unlockedLevel, _levelIndex + 1);
            SaveSystem.Save(_save);

            // 第一章女儿笑声：前段清晰、后段转模糊（催泪钩子）
            if (data.meta.order <= 3) _audio?.PlayLaugh(true);
            else _audio?.PlayLaugh(false);

            // 按全局 order 判定（不依赖易漏配的布尔标记）：7/14 章节收束，21 全书终局
            int order = data.meta.order;
            if (order >= 21)
                StartCoroutine(EndingSequence(data));
            else if (order == 20)
                StartCoroutine(TurnRevealSequence(data));   // 王牌节点：女孩转身揭示为年轻艾拉
            else if (order == 7)
                StartCoroutine(ChapterEndSequence(data, 1));
            else if (order == 14)
                StartCoroutine(ChapterEndSequence(data, 2));
            else
                StartCoroutine(MuralSequence(data));
        }

        IEnumerator MuralSequence(LevelData data)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            var tex = LoadMural(data.meta.order);
            _ui.ShowMural(data.meta.order.ToString("00") + " / 21",
                          data.mural.title, data.mural.text, tex, false);
            _state = State.Mural;
            _busy = false;
        }

        /// <summary>
        /// 第 20 关王牌节点：追上女孩，她缓缓转身——转过来的，是年轻时的艾拉自己。
        /// 由模糊到清晰的"揭示式转身" + 一声心跳停顿，再接壁画与一行字，最后进入终章。
        /// </summary>
        IEnumerator TurnRevealSequence(LevelData data)
        {
            var girl = _runtime != null ? _runtime.GetGirl() : null;
            if (girl != null)
            {
                bool done = false;
                girl.PlayRevealTurn(() => done = true);
                while (!done) yield return null;
            }
            // 揭示瞬间：抽空声音，只留心跳，长停顿让冲击落地
            _audio?.HeartbeatOnly();
            yield return new WaitForSecondsRealtime(1.6f);

            var tex = LoadMural(20);
            _ui.ShowMural("20 / 21", data.mural.title, data.mural.text, tex, false);
            // 与前 1-19 关一致：停在壁画，交给玩家点"继续"推进到终章，
            // 避免定时自动推进与 OnNext 回调双重触发导致跳关。
            _state = State.Mural;
            _busy = false;
        }

        /// <summary>章节收束：第7关（第一章）/ 第14关（第二章末硬核关）后的短过渡壁画</summary>
        IEnumerator ChapterEndSequence(LevelData data, int chapter)
        {
            var girl = _runtime != null ? _runtime.GetGirl() : null;
            if (chapter == 1 && girl != null)   // 第一章：女孩首次回头，脸模糊
            {
                bool done = false;
                girl.PlayTurn(() => done = true);
                while (!done) yield return null;
            }
            yield return new WaitForSecondsRealtime(0.4f);
            if (chapter == 1) _audio?.HeartbeatOnly();
            yield return new WaitForSecondsRealtime(chapter == 1 ? 1.2f : 0.6f);

            var tex = LoadMural(data.meta.order);
            _ui.ShowMural(data.meta.order.ToString("00") + " / 21",
                          data.mural.title, data.mural.text, tex, false);
            yield return new WaitForSecondsRealtime(5f);
            _ui.HideMural();
            if (chapter == 1) _save.chapter1Complete = true;
            else _save.chapter2Complete = true;
            SaveSystem.Save(_save);

            // 章节过渡卡：直接进入下一章第一关，不弹全书终幕
            _state = State.Playing;
            _busy = false;
            NextLevel();
        }

        /// <summary>
        /// 全书终局（第21关）：空床遗照 + 开放式留白尾声。零对白，长镜头 + 一行字。
        /// 不给答案、不做选择——她绕了一生，又回到「我好像忘了什么」，暗示寻找未真正结束。
        /// </summary>
        IEnumerator EndingSequence(LevelData data)
        {
            // 女孩转身——转过来的，是年轻时的艾拉自己
            var girl = _runtime != null ? _runtime.GetGirl() : null;
            if (girl != null)
            {
                bool done = false;
                girl.PlayTurn(() => done = true);
                while (!done) yield return null;
            }
            yield return new WaitForSecondsRealtime(0.6f);

            // 空床遗照壁画：回廊尽头，空病床，床头柜上的成年女儿遗照
            // interactive:false —— 终章壁画不响应"继续"，由本协程推进到留白尾声
            var tex = LoadMural(21);
            _ui.ShowMural("21 / 21", data.mural.title, data.mural.text, tex, true, false);
            yield return new WaitForSecondsRealtime(6f);
            _ui.HideMural();

            // 所有声音瞬间抽空，只留一声心跳
            _audio?.HeartbeatOnly();
            yield return new WaitForSecondsRealtime(2.2f);

            _save.chapter3Complete = true;
            _save.ending = "open";   // 留白结局：无记起/遗忘分支，交给玩家想象
            SaveSystem.Save(_save);

            // 留白尾声：逐句淡入 → 渐暗到黑 → 轻触回到开始
            _ui.ShowEpilogue(ReturnToTitle);
            _state = State.Finale;
            _busy = false;
        }

        /// <summary>章节氛围：背景色 + 主光色随章节情绪变化（配色即叙事）</summary>
        void ApplyChapterMood(LevelData data)
        {
            var cam = Camera.main;
            var light = FindObjectOfType<Light>();
            int order = data.meta.order;
            Color bg, sun;
            if (order <= 7) { bg = new Color(0.91f, 0.82f, 0.67f); sun = new Color(1f, 0.93f, 0.8f); }         // 暖
            else if (order <= 14) { bg = new Color(0.16f, 0.19f, 0.26f); sun = new Color(0.72f, 0.82f, 0.95f); } // 冷靛
            else { bg = new Color(0.12f, 0.11f, 0.12f); sun = new Color(0.9f, 0.82f, 0.8f); }                  // 灰烬/血锈
            if (cam != null) cam.backgroundColor = bg;
            if (light != null) light.color = sun;
            // 顶点色材质的环境色同步切章（暖金→冷靛→灰烬），保持色板叙事一致
            ModelLibrary.SetChapterAmbient(order <= 7 ? 1 : (order <= 14 ? 2 : 3));
            // 围巾褪色由各关 palette.scarf 驱动（LevelRuntime.Configure 按关卡设置），
            // 暖橙→冷灰蓝→灰白，体现记忆完整度流失。
        }

        /// <summary>加载预生成壁画 PNG（不运行时绘制）</summary>
        Texture2D LoadMural(int order)
        {
            return Resources.Load<Texture2D>("Art/Murals/" + LevelDatabase.MuralName(order));
        }

        void NextLevel()
        {
            _ui.HideMural();
            _levelIndex++;
            if (_levelIndex >= LevelDatabase.AllCount) ShowFinale();
            else LoadLevel(_levelIndex);
        }

        void ShowFinale()
        {
            _ui.ShowFinale(true);
            _state = State.Finale;
        }

        void ReturnToTitle()
        {
            _ui.ShowFinale(false);
            _ui.HideEpilogue();
            _ui.ShowHUD(false);
            _ui.ShowIntro(true);
            _levelIndex = 0;
            _state = State.Intro;
        }

        void ShowHint()
        {
            var data = LevelDatabase.Get(_levelIndex);
            if (data != null && data.noGuide)
            {
                // 硬核挑战关：无提示、无参考框（策划书·挑战关铁律）
                _ui.ShowCoach("这一关，没有提示。", 2.5f);
                return;
            }
            _ui.ShowViewHint(true);
            CancelInvoke(nameof(HideHint));
            Invoke(nameof(HideHint), 3f);
            if (data != null && data.gaps.Count > 0 && !string.IsNullOrEmpty(data.gaps[0].hint))
                _ui.ShowCoach(data.gaps[0].hint, 4f);
        }

        void HideHint() { _ui.ShowViewHint(false); }

        void OpenSettings()
        {
            _stateBeforeSettings = _state;
            _state = State.Settings;
            _ui.ShowSettings(true);
        }

        void CloseSettings()
        {
            _ui.ShowSettings(false);
            _state = _stateBeforeSettings;
        }

        void OnTap(Vector2 screenPos)
        {
            // 留白尾声阶段：轻触快进/回到开始（序列播完则触发 ReturnToTitle 回调）
            if (_state == State.Finale)
            {
                _ui.TapEpilogue();
                return;
            }
            if (_state != State.Playing || _busy) return;
            _runtime?.HandleTap(screenPos);
        }

        void OnLongPress(Vector2 screenPos)
        {
            if (_state != State.Playing || _busy) return;
            _runtime?.HandleLongPress(screenPos);
        }

        void OnPinch()
        {
            if (_state != State.Playing || _busy) return;
            var cam = IllusionCamera.Instance;
            if (cam == null) return;
            cam.SetProjection(!cam.orthoState);
            _audio?.Play("tap");
        }
    }
}
