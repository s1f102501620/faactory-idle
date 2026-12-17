// 深海ランタン — 効果音と環境音を、起動時に波形から作る（音声ファイルは使わない）
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSeaLantern
{
    public partial class Sfx : MonoBehaviour
    {
        const int SR = 44100;
        static readonly int[] PENTA = { 0, 2, 4, 7, 9, 12, 14, 16 };

        public bool soundOn = true, bgmOn = true;
        public float volume = 0.7f;

        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioClip[] clickClips;
        AudioClip buyClip, upClip, goldClip, achClip, diveClip, noClip, fishClip, bellClip;
        AudioSource noiseSrc, droneSrc;
        readonly List<AudioSource> bells = new List<AudioSource>();
        float lastClick, ambFade, nextBell, droneRoot = 110, droneTarget = 110;
        bool ambOn;

        float Master { get { return Mathf.Min(1f, volume * volume * 1.6f); } }

        // ---------- synthesis ----------
        static float Osc(string type, double ph)
        {
            double p = ph - Math.Floor(ph);
            switch (type)
            {
                case "triangle": return (float)(p < .5 ? 4 * p - 1 : 3 - 4 * p);
                case "square": return p < .5 ? 1f : -1f;
                default: return (float)Math.Sin(p * Math.PI * 2);
            }
        }

        /// <summary>ブラウザ版 tone() と同じ形の音を data に足し込む</summary>
        static void Tone(float[] data, float f, float dur, string type, float vol, float when = 0, float f2 = 0)
        {
            int s0 = (int)(when * SR), n = (int)((dur + .05f) * SR);
            double ph = 0;
            for (int k = 0; k < n && s0 + k < data.Length; k++)
            {
                float t = k / (float)SR;
                float freq = f2 > 0 ? f * Mathf.Pow(f2 / f, Mathf.Min(1, t / dur)) : f;
                ph += freq / SR;
                float env;
                if (t < .012f) env = vol * Mathf.Pow(.0001f / vol, 1 - t / .012f);
                else if (t < dur) env = vol * Mathf.Pow(.0001f / vol, (t - .012f) / (dur - .012f));
                else env = 0;
                data[s0 + k] += Osc(type, ph) * env;
            }
        }

        static AudioClip Clip(string name, float len, Action<float[]> fill)
        {
            var data = new float[(int)(len * SR)];
            fill(data);
            var c = AudioClip.Create(name, data.Length, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        void Awake()
        {
            clickClips = new AudioClip[6];
            for (int i = 0; i < 6; i++)
            {
                float f = 440 * Mathf.Pow(2, PENTA[i] / 12f);
                clickClips[i] = Clip("click" + i, .25f, d => { Tone(d, f, .18f, "sine", .045f); Tone(d, f * 2, .09f, "triangle", .012f); });
            }
            buyClip = Clip("buy", .3f, d => { Tone(d, 660, .12f, "triangle", .04f); Tone(d, 990, .16f, "sine", .03f, .06f); });
            upClip = Clip("up", .4f, d => { float[] fs = { 523, 659, 784 }; for (int k = 0; k < 3; k++) Tone(d, fs[k], .22f, "sine", .035f, k * .05f); });
            goldClip = Clip("gold", .65f, d => { float[] fs = { 784, 988, 1175, 1568, 1976 }; for (int k = 0; k < 5; k++) Tone(d, fs[k], .3f, "triangle", .035f, k * .06f); });
            achClip = Clip("ach", .7f, d => { Tone(d, 1046, .6f, "sine", .04f); Tone(d, 1568, .5f, "sine", .02f, .08f); });
            diveClip = Clip("dive", 1.9f, d => { Tone(d, 220, 1.8f, "sine", .07f, 0, 55); Tone(d, 330, 1.6f, "triangle", .025f, .2f, 80); });
            noClip = Clip("no", .2f, d => Tone(d, 180, .12f, "square", .015f));
            fishClip = Clip("fish", .4f, d => Tone(d, 1568, .3f, "sine", .02f));
            bellClip = Clip("bell", 3.4f, d => Tone(d, 440, 3.2f, "sine", .03f, 0));
            for (int i = 0; i < 10; i++) pool.Add(NewSource("sfx" + i));
            BuildAmbient();
            BuildDopa();
        }

        AudioSource NewSource(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0;
            return s;
        }

        void Play(AudioClip c, float pitch = 1)
        {
            if (!soundOn || c == null) return;
            AudioSource src = null;
            foreach (var s in pool) if (!s.isPlaying) { src = s; break; }
            if (src == null) src = pool[0];
            src.clip = c; src.pitch = pitch; src.volume = Master; src.Play();
        }

        public void Click()
        {
            float t = Time.unscaledTime; if (t - lastClick < .045f) return; lastClick = t;
            Play(clickClips[UnityEngine.Random.Range(0, 6)]);
        }
        public void Buy() { Play(buyClip); }
        public void Up() { Play(upClip); }
        public void Gold() { Play(goldClip); }
        public void Ach() { Play(achClip); }
        public void Dive() { Play(diveClip); }
        public void No() { Play(noClip); }
        public void FishAppear() { Play(fishClip); }

        // ---------- ambient ----------
        void BuildAmbient()
        {
            // 海のざわめき：ブラウン雑音 3 秒を継ぎ目なくループ
            int L = SR * 3, X = (int)(SR * .4f);
            var raw = new float[L + X];
            float last = 0; var rnd = new System.Random(7);
            for (int i = 0; i < raw.Length; i++) { last = (last + .02f * ((float)rnd.NextDouble() * 2 - 1)) / 1.02f; raw[i] = last * 3.5f; }
            var nb = new float[L];
            for (int i = 0; i < L; i++) nb[i] = raw[i];
            for (int i = 0; i < X; i++) { float f = i / (float)X; nb[i] = raw[i] * f + raw[L + i] * (1 - f); }
            // 簡単なローパス（380Hz 付近）
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * 380f / SR), y = 0;
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < L; i++) { y += a * (nb[i] - y); nb[i] = y; }
            var noise = AudioClip.Create("hush", L, 1, SR, false); noise.SetData(nb, 0);
            noiseSrc = NewSource("hush"); noiseSrc.clip = noise; noiseSrc.loop = true;

            // うなり：根音 110Hz の三和音（10秒で周期がそろう周波数）
            int DL = SR * 10; var dd = new float[DL];
            float[] fr = { 55f, 82.4f, 110.2f }; string[] ty = { "triangle", "sine", "sine" };
            for (int k = 0; k < 3; k++) { double ph = 0; for (int i = 0; i < DL; i++) { ph += fr[k] / SR; dd[i] += Osc(ty[k], ph) * .022f; } }
            float a2 = 1 - Mathf.Exp(-2 * Mathf.PI * 520f / SR); y = 0;
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < DL; i++) { y += a2 * (dd[i] - y); dd[i] = y; }
            var drone = AudioClip.Create("drone", DL, 1, SR, false); drone.SetData(dd, 0);
            droneSrc = NewSource("drone"); droneSrc.clip = drone; droneSrc.loop = true;

            for (int i = 0; i < 3; i++)
            {
                var b = NewSource("bell" + i);
                var echo = b.gameObject.AddComponent<AudioEchoFilter>();
                echo.delay = 420; echo.decayRatio = .42f; echo.wetMix = .5f; echo.dryMix = 1;
                bells.Add(b);
            }
        }

        /// <summary>深さに合わせて根音を下げる（ブラウザ版 ambRoot と同じ）</summary>
        public void SetDepth(double depth)
        {
            droneTarget = 110 * Mathf.Pow(2, -Mathf.Min(1, (float)(depth / 10994)) * .75f);
        }

        public void AmbStart()
        {
            if (ambOn || !soundOn || !bgmOn) return;
            ambOn = true; ambFade = .0001f;
            droneRoot = droneTarget;
            noiseSrc.Play(); droneSrc.Play();
            nextBell = Time.unscaledTime + .5f;
        }
        public void AmbStop() { ambOn = false; }
        public bool AmbRunning { get { return ambOn; } }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool want = ambOn && soundOn && bgmOn;
            if (!want) ambOn = false;
            // 4秒かけて立ち上がり、0.4秒で消える
            ambFade = want ? Mathf.Min(.5f, Mathf.Max(.0001f, ambFade) * Mathf.Pow(5000f, dt / 4f)) : ambFade * Mathf.Pow(.0001f / .5f, dt / 1.2f);
            if (!want && ambFade < .001f) { ambFade = 0; if (noiseSrc.isPlaying) { noiseSrc.Stop(); droneSrc.Stop(); } }
            droneRoot = Mathf.Lerp(droneRoot, droneTarget, 1 - Mathf.Exp(-dt / 3f));
            float m = Master * ambFade;
            float lfo = .05f + .035f * Mathf.Sin(Time.unscaledTime * .07f * Mathf.PI * 2);
            noiseSrc.volume = Mathf.Clamp01(m * lfo / .05f * .6f);
            droneSrc.volume = Mathf.Clamp01(m * (1 - .55f * feverMix)); // 大発光の曲が鳴っているあいだは控えめに
            droneSrc.pitch = droneRoot / 110f;
            if (want && Time.unscaledTime >= nextBell)
            {
                int[] notes = { 0, 2, 4, 7, 9, 12, 14 };
                float f = droneRoot * 4 * Mathf.Pow(2, notes[UnityEngine.Random.Range(0, 7)] / 12f);
                AudioSource b = bells[0];
                foreach (var s in bells) if (!s.isPlaying) { b = s; break; }
                b.clip = bellClip; b.pitch = f / 440f; b.volume = Mathf.Clamp01(m * 2); b.Play();
                nextBell = Time.unscaledTime + 2.6f + UnityEngine.Random.value * 5.2f;
            }
            foreach (var s in pool) if (s.isPlaying) s.volume = Master;
            DopaUpdate(dt);
        }
    }
}
