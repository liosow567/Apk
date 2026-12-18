using System;
using System.Collections;
using UnityEngine;

namespace Huilang.Poem
{
    /// <summary>
    /// 生成式音频（策划书·音效）
    /// · 音乐：自适应生成式，第一章温暖钢琴
    /// · 环境：空灵混响 + 极简白噪（风、远处童声）
    /// · 交互：木质与石质阻尼音
    /// · 催泪钩子：女儿笑声第一章清晰；终局声音抽空只留心跳
    /// 全部用 PCM 合成，程序化生成 AudioClip，无外部音频文件，离线可用。
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        private AudioSource _musicSrc;
        private AudioSource _sfxSrc;
        private readonly System.Collections.Generic.Dictionary<string, AudioClip> _clips =
            new System.Collections.Generic.Dictionary<string, AudioClip>();

        private float _musicVol = 0.7f, _sfxVol = 0.8f;
        private Coroutine _musicRoutine;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _musicSrc = gameObject.AddComponent<AudioSource>();
            _musicSrc.loop = false; _musicSrc.volume = _musicVol;
            _sfxSrc = gameObject.AddComponent<AudioSource>();
            _sfxSrc.loop = false; _sfxSrc.volume = _sfxVol;

            BuildClips();
        }

        private void BuildClips()
        {
            _clips["step"] = Tone("step", 180f, 0.13f, 0.35f, true);
            _clips["rotate"] = Tone("rotate", 70f, 0.45f, 0.25f, true, true);
            _clips["arrive"] = Chord("arrive", new[] { 523.25f, 659.25f, 783.99f }, 0.9f);
            _clips["align"] = Chord("align", new[] { 659.25f, 830.61f, 987.77f, 1318.5f }, 1.8f);
            _clips["break"] = Tone("break", 300f, 0.35f, 0.22f, false, true, 160f);
            _clips["tap"] = Tone("tap", 520f, 0.1f, 0.18f);
            _clips["heartbeat"] = Heartbeat();
            _clips["laugh"] = Laugh(1f);
            _clips["laugh_faint"] = Laugh(0.4f);
        }

        /// <summary>温暖钢琴音色：基频 + 泛音，指数衰减包络（ADSR 近似）</summary>
        private AudioClip Piano(string name, float freq, float dur, float vel)
        {
            int rate = 44100;
            int len = Mathf.CeilToInt(rate * dur);
            float[] data = new float[len];
            float[] partials = { 1f, 2f, 3f, 4.02f };
            float[] amps = { 1f, 0.32f, 0.14f, 0.06f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 2.6f) * (1f - Mathf.Exp(-t * 80f));
                float s = 0;
                for (int p = 0; p < partials.Length; p++)
                    s += Mathf.Sin(2f * Mathf.PI * freq * partials[p] * t) * amps[p];
                data[i] = s * env * vel * 0.22f;
            }
            var clip = AudioClip.Create(name, len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip Tone(string name, float freq, float dur, float vel, bool downward = false, bool gear = false, float endFreq = -1)
        {
            int rate = 44100; int len = Mathf.CeilToInt(rate * dur);
            float[] data = new float[len];
            float f = freq;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                if (endFreq > 0) f = Mathf.Lerp(freq, endFreq, t / dur);
                else if (downward) f = freq * (1f - 0.4f * (t / dur));
                else if (gear) f = Mathf.Lerp(freq, freq * 1.35f, t / dur);
                float env = Mathf.Exp(-t * (gear ? 4f : 18f)) * (1f - Mathf.Exp(-t * 200f));
                float wave = gear ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.5f : Mathf.Sin(2f * Mathf.PI * f * t);
                data[i] = wave * env * vel * 0.3f;
            }
            var clip = AudioClip.Create(name, len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip Chord(string name, float[] freqs, float dur)
        {
            int rate = 44100; int len = Mathf.CeilToInt(rate * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 2f) * (1f - Mathf.Exp(-t * 90f));
                float s = 0;
                for (int k = 0; k < freqs.Length; k++)
                    s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) / freqs.Length;
                data[i] = s * env * 0.25f;
            }
            var clip = AudioClip.Create(name, len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip Heartbeat()
        {
            int rate = 44100; float dur = 1.1f; int len = Mathf.CeilToInt(rate * dur);
            float[] data = new float[len];
            float[] beats = { 0f, 0.42f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate; float s = 0;
                foreach (float b in beats)
                {
                    float dt = t - b;
                    if (dt >= 0 && dt < 0.3f)
                    {
                        float f = Mathf.Lerp(62f, 38f, dt / 0.3f);
                        s += Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * 12f) * 0.6f;
                    }
                }
                data[i] = s;
            }
            var clip = AudioClip.Create("heartbeat", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip Laugh(float clarity)
        {
            int rate = 44100; float dur = 1.6f; int len = Mathf.CeilToInt(rate * dur);
            float[] data = new float[len];
            float[] notes = { 659.25f, 783.99f, 1046.5f, 783.99f, 880f, 659.25f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate; float s = 0;
                for (int k = 0; k < notes.Length; k++)
                {
                    float st = k * 0.16f;
                    if (t >= st && t < st + 0.5f)
                    {
                        float dt = t - st;
                        s += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 5f) * 0.12f * clarity;
                    }
                }
                data[i] = s;
            }
            var clip = AudioClip.Create("laugh", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Play(string key)
        {
            if (_clips.TryGetValue(key, out var clip))
                _sfxSrc.PlayOneShot(clip, 1f);
        }

        public void PlayLaugh(bool clear = true)
        {
            _sfxSrc.PlayOneShot(clear ? _clips["laugh"] : _clips["laugh_faint"]);
        }

        /// <summary>生成式钢琴：C 大调琶音进行 Cmaj7–Am7–Fmaj7–G，温暖明亮</summary>
        public void StartMusic()
        {
            if (_musicRoutine != null) return;
            _musicRoutine = StartCoroutine(MusicLoop());
        }

        public void StopMusic()
        {
            if (_musicRoutine != null) { StopCoroutine(_musicRoutine); _musicRoutine = null; }
            _musicSrc.Stop();
        }

        IEnumerator MusicLoop()
        {
            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392f, 493.88f, 659.25f },   // Cmaj7
                new[] { 220f, 261.63f, 329.63f, 392f, 523.25f },       // Am7
                new[] { 174.61f, 220f, 261.63f, 349.23f, 440f },       // Fmaj7
                new[] { 196f, 246.94f, 293.66f, 392f, 493.88f },       // G
            };
            int idx = 0;
            while (true)
            {
                var ch = chords[idx % chords.Length]; idx++;
                // 低音
                _musicSrc.PlayOneShot(Piano("bass", ch[0] * 0.5f, 3.4f, 0.16f), 0.5f);
                int[] seq = { 1, 2, 3, 4, 3, 2 };
                float off = 0;
                foreach (int k in seq)
                {
                    _musicSrc.PlayOneShot(Piano("p", ch[k], 2.6f, 0.12f), 0.7f);
                    yield return new WaitForSecondsRealtime(0.52f);
                }
            }
        }

        /// <summary>催泪钩子：声音抽空，只留一声心跳</summary>
        public void HeartbeatOnly()
        {
            StopMusic();
            _musicSrc.PlayOneShot(_clips["heartbeat"], 1f);
        }

        public void SetMusicVolume(float v)
        {
            _musicVol = v; if (_musicSrc) _musicSrc.volume = v;
        }
        public void SetSfxVolume(float v)
        {
            _sfxVol = v; if (_sfxSrc) _sfxSrc.volume = v;
        }
    }
}
