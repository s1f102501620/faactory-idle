// 深海ランタン — ドパ要素の音（コンボの音階・会心・大発光の曲・レア個体のファンファーレ・遺物）
// 音声ファイルは使わず、起動時に波形から作る。Unity のオーディオフィルター（ローパス・リバーブ・エコー）で深海らしく響かせる。
using UnityEngine;

namespace DeepSeaLantern
{
    public partial class Sfx
    {
        // 2 オクターブ半の五音音階（コンボが伸びるほど上がっていく）
        static readonly int[] LADDER = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24, 26, 28, 31, 33, 36 };
        AudioClip comboClip, critClip, mileClip, fvStartClip, fvEndClip, draftClip, rareSeenClip, meteorClip;
        AudioClip[] rareClips, pickClips;
        AudioSource feverSrc, jingleSrc;
        AudioLowPassFilter feverLp;
        float feverMix, feverTarget, feverOpen;
        public bool haptics = true;

        void BuildDopa()
        {
            comboClip = Clip("combo", .3f, d => { Tone(d, 440, .16f, "sine", .05f); Tone(d, 880, .08f, "triangle", .016f); Tone(d, 1320, .05f, "sine", .008f, .01f); });
            critClip = Clip("crit", .7f, d =>
            {
                Tone(d, 1760, .35f, "triangle", .05f); Tone(d, 2637, .45f, "sine", .03f, .03f);
                Tone(d, 3200, .18f, "square", .006f, 0, 1400); Tone(d, 880, .5f, "sine", .03f, .02f);
            });
            mileClip = Clip("milestone", .9f, d => { float[] fs = { 784, 988, 1175, 1568, 1976 }; for (int k = 0; k < fs.Length; k++) Tone(d, fs[k], .35f, "triangle", .04f, k * .05f); Tone(d, 392, .6f, "sine", .04f); });
            fvStartClip = Clip("feverStart", 2.2f, d =>
            {
                Tone(d, 196, .9f, "sine", .07f, 0, 784); Tone(d, 294, .9f, "triangle", .02f, .05f, 1175);
                float[] ch = { 523, 659, 784, 1046, 1318 }; for (int k = 0; k < ch.Length; k++) Tone(d, ch[k], 1.2f, k % 2 == 0 ? "triangle" : "sine", .035f, .7f + k * .04f);
            });
            fvEndClip = Clip("feverEnd", 1.3f, d => { Tone(d, 880, 1.1f, "sine", .05f, 0, 260); Tone(d, 1320, .6f, "triangle", .015f, 0, 440); });
            draftClip = Clip("draft", 1.8f, d => { float[] fs = { 659, 880, 1109, 1319, 1760 }; for (int k = 0; k < fs.Length; k++) Tone(d, fs[k], 1.3f, "sine", .03f, k * .09f); });
            rareSeenClip = Clip("rareSeen", .9f, d => { Tone(d, 2093, .6f, "sine", .02f); Tone(d, 2637, .5f, "sine", .015f, .12f); Tone(d, 3136, .4f, "sine", .01f, .24f); });
            meteorClip = Clip("meteor", 1.4f, d => { Tone(d, 3000, 1f, "sine", .025f, 0, 600); Tone(d, 1500, 1.2f, "triangle", .012f, .05f, 300); });
            rareClips = new AudioClip[4];
            for (int t = 0; t < 4; t++)
            {
                int tt = t;
                rareClips[t] = Clip("rare" + t, 1.6f + t * .5f, d =>
                {
                    int n = 3 + tt * 2; float root = 523.25f * Mathf.Pow(2, tt * 2 / 12f);
                    for (int k = 0; k < n; k++) Tone(d, root * Mathf.Pow(2, LADDER[k % LADDER.Length] / 12f), .5f + tt * .1f, k % 2 == 0 ? "triangle" : "sine", .04f, k * (.075f - tt * .006f));
                    if (tt >= 2) { float st = n * .07f; float[] ch = { 1, 1.26f, 1.5f, 2 }; foreach (var c in ch) Tone(d, root * 2 * c, 1f, "sine", .025f, st); }
                    if (tt == 3) for (int k = 0; k < 10; k++) Tone(d, 2093 * Mathf.Pow(2, LADDER[(k * 3) % 10] / 12f), .25f, "sine", .012f, .9f + k * .05f);
                });
            }
            pickClips = new AudioClip[4];
            for (int r = 0; r < 4; r++)
            {
                int rr = r;
                pickClips[r] = Clip("pick" + r, 1.2f, d => { float root = 392 * Mathf.Pow(2, rr * 3 / 12f); float[] ch = { 1, 1.25f, 1.5f, 2, 2.5f }; for (int k = 0; k < 3 + rr; k++) Tone(d, root * ch[k % ch.Length], .7f, "triangle", .04f, k * .06f); });
            }

            // 大発光の曲：120BPM・2小節（4秒）を継ぎ目なくループ。キック・ハイハット・ベース・アルペジオ
            const float bpm = 120, beat = 60f / bpm; int L = Mathf.RoundToInt(beat * 8 * SR);
            var fd = new float[L];
            var rnd = new System.Random(11);
            int[] bass = { 0, 0, 7, 5, 0, 0, 9, 7 };
            for (int b = 0; b < 8; b++)
            {
                float t0 = b * beat;
                Tone(fd, 130, .16f, "sine", .16f, t0, 42);                                         // キック
                Tone(fd, 55 * Mathf.Pow(2, bass[b] / 12f), beat * .9f, "triangle", .05f, t0);      // ベース
                int hs = (int)((t0 + beat * .5f) * SR);                                             // ハイハット（裏拍）
                for (int k = 0; k < SR * .04f && hs + k < L; k++) fd[hs + k] += ((float)rnd.NextDouble() * 2 - 1) * .035f * (1 - k / (SR * .04f));
            }
            int[] arp = { 12, 16, 19, 24, 19, 16, 12, 9, 12, 16, 21, 24, 21, 16, 14, 12 };
            for (int k = 0; k < 32; k++)
                Tone(fd, 220 * Mathf.Pow(2, arp[k % arp.Length] / 12f), beat * .22f, "triangle", .022f, k * beat * .25f);
            for (int i = 0; i < L; i++) fd[i] = Mathf.Clamp(fd[i], -1, 1);
            var fever = AudioClip.Create("feverLoop", L, 1, SR, false); fever.SetData(fd, 0);
            feverSrc = NewSource("fever"); feverSrc.clip = fever; feverSrc.loop = true; feverSrc.volume = 0;
            feverLp = feverSrc.gameObject.AddComponent<AudioLowPassFilter>(); feverLp.cutoffFrequency = 500; feverLp.lowpassResonanceQ = 1.6f;

            // ファンファーレ用：深海の洞窟のように響かせる
            jingleSrc = NewSource("jingle");
            var rv = jingleSrc.gameObject.AddComponent<AudioReverbFilter>(); rv.reverbPreset = AudioReverbPreset.Cave;
            var echo = jingleSrc.gameObject.AddComponent<AudioEchoFilter>(); echo.delay = 260; echo.decayRatio = .3f; echo.wetMix = .35f; echo.dryMix = 1;
        }

        void Jingle(AudioClip c, float vol = 1)
        {
            if (!soundOn || c == null || jingleSrc == null) return;
            jingleSrc.PlayOneShot(c, Mathf.Clamp01(Master * vol));
        }

        float lastCombo;
        /// <summary>コンボが伸びるほど音が上がっていく</summary>
        public void Combo(int combo)
        {
            float t = Time.unscaledTime; if (t - lastCombo < .04f) return; lastCombo = t;
            if (!soundOn) return;
            int step = Mathf.Min(LADDER.Length - 1, Mathf.Max(0, combo - 1) / 4);
            Play(comboClip, Mathf.Pow(2, LADDER[step] / 12f));
        }
        public void Crit() { Play(critClip); Vibrate(); }
        public void Milestone() { Jingle(mileClip, 1.2f); }
        public void FeverStart() { Jingle(fvStartClip, 1.3f); Vibrate(); }
        public void FeverEnd() { Play(fvEndClip); }
        public void Draft() { Jingle(draftClip); }
        public void Pick(int rarity) { Jingle(pickClips[Mathf.Clamp(rarity, 0, 3)], 1.1f); }
        public void RareSeen() { Play(rareSeenClip); }
        public void Rare(int tier) { Jingle(rareClips[Mathf.Clamp(tier, 0, 3)], 1.2f); if (tier >= 2) Vibrate(); }
        public void Meteor() { Play(meteorClip); }

        /// <summary>大発光の曲を鳴らす／止める。始まりはローパスを開いていく（こもった音から明るく）</summary>
        public void Fever(bool on)
        {
            if (feverSrc == null) return;
            feverTarget = on ? 1 : 0;
            if (on) { feverOpen = 0; if (!feverSrc.isPlaying) feverSrc.Play(); }
        }

        void DopaUpdate(float dt)
        {
            if (feverSrc == null) return;
            bool want = feverTarget > 0 && soundOn && bgmOn;
            feverMix = Mathf.MoveTowards(feverMix, want ? 1 : 0, dt / (want ? .8f : 1.2f));
            feverOpen = Mathf.MoveTowards(feverOpen, want ? 1 : 0, dt / 1.6f);
            feverLp.cutoffFrequency = Mathf.Lerp(500, 22000, feverOpen * feverOpen);
            feverSrc.volume = Mathf.Clamp01(Master * .9f * feverMix);
            if (feverMix <= 0 && feverSrc.isPlaying) feverSrc.Stop();
        }

        void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (haptics) Handheld.Vibrate();
#endif
        }
    }
}
