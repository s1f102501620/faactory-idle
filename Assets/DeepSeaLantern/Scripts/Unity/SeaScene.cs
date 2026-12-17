// 深海ランタン — 左側の海の場面（ブラウザ版 frame() の移植。uGUI の Image を動かして描く）
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DeepSeaLantern.Core;

namespace DeepSeaLantern
{
    public partial class SeaScene : MonoBehaviour
    {
        public GameController gc;
        public RectTransform root;          // 場面の四角（pivot は左上）
        public float W = 300, H = 300, LX = 150, LY = 150, LR = 60;
        public float pulse;
        public bool started;
        [NonSerialized] public Vector2? pointer;            // 場面の座標（左上原点、y 下向き）

        // ---------- art ----------
        CreatureArt[] art;     // 0..11（5 = サンゴは種類ごとに作る）
        readonly Dictionary<int, CreatureArt> coralArt = new Dictionary<int, CreatureArt>();
        CreatureArt[] eyeArt;
        CreatureArt bell, arms, crown; CreatureArt[] tentacles;
        Sprite dashed, beamSp, raySp, fishSp, fishWhiteSp;
        Texture2D skyTex, wallTex;
        static readonly float[] CAP = { 40, 16, 7, 9, 4, 6, 3, 2, 2, 1, 24, 1 };
        static readonly Dictionary<int, float[]> STATIC = new Dictionary<int, float[]> {
            { 5, new[] { 0.1f, 0.86f, 0.27f, 0.68f, 0.42f, 0.96f } }, { 6, new[] { 0.19f, 0.61f, 0.9f } }, { 7, new[] { 0.77f, 0.33f } }, { 9, new[] { 0.5f } } };

        // ---------- layers ----------
        RectTransform Lsky, Lrays, Lfx, Lwall, Lheart, Leye, Lstar, Lsnow, Lwhale, LbedB, Lstatic, LbedF, Lswim, Lvig, Llant, Lring, Lpart, Lpop, Lfish;
        RawImage sky, bedBack, bedFront, wallL, wallR, vignette;
        Image[] rays = new Image[5];
        Image fzGlow, cfGlow;
        readonly List<Image> specks = new List<Image>();
        readonly List<float[]> speckData = new List<float[]>();
        readonly Color[] speckCol = { Pal.Hex("#7df9e4"), Pal.Hex("#c8a6ff"), Pal.Hex("#ffd36b"), Pal.Hex("#5fb8ff") };

        class Snow { public float x, y, r, v, ph; public Image im; }
        readonly List<Snow> snow = new List<Snow>();

        public class Agent
        {
            public int i, k, seed, hue; public float ph, dir, x, y, s, v, lx, ly; public bool isStatic;
            public RectTransform node, body; public Image img;
            public Image g1, g2, g3, g4; public RectTransform iris; public Image beam;
            public List<Image> extra;
        }
        readonly List<Agent> agents = new List<Agent>();
        string visKey = "";

        class Part { public float x, y, vx, vy, life, max, r; public Color col; public Image im; }
        readonly List<Part> parts = new List<Part>(); readonly Stack<Image> partPool = new Stack<Image>();
        class Ring { public float x, y, r0, r1, life, max, w; public Color col; public Image im; }
        readonly List<Ring> rings = new List<Ring>(); readonly Stack<Image> ringPool = new Stack<Image>();
        class Pop { public float x, y, life, max, scale = 1; public bool big; public Color? col; public Text tx; }
        readonly List<Pop> pops = new List<Pop>(); readonly Stack<Text> popPool = new Stack<Text>();

        // lantern pieces
        RectTransform lant, bellGrp;
        Image lHalo, lArms, lTent, lBell, lBellCore, lCrown, lCore1, lCore2; Image[] lRings = new Image[2]; readonly List<Image> motes = new List<Image>();
        public RectTransform hit;

        // fish
        public class Fish { public float dir, x, y, t, dur; public bool rb; }
        [NonSerialized] public Fish fish;
        public Image fishImg; RectTransform fishRt;

        float sceneT;
        float lastSkyDepth = -1;
        PointerTracker tracker;
        System.Random rng = new System.Random();
        float Rnd() { return (float)rng.NextDouble(); }

        // ================= build =================
        public void Build()
        {
            art = new CreatureArt[12];
            art[0] = ProcArt.Noc(); art[1] = ProcArt.Ost(); art[2] = ProcArt.Cte(); art[3] = ProcArt.Sqd(); art[4] = ProcArt.Ang();
            art[5] = CoralArt(7 * 1000 + 0); art[6] = ProcArt.Vent(); art[7] = ProcArt.Rui(); art[8] = ProcArt.Whl(); art[9] = ProcArt.Hrt();
            art[10] = ProcArt.Star(); eyeArt = ProcArt.Eye(); art[11] = eyeArt[0];
            bell = ProcArt.LanternBell(); arms = ProcArt.LanternArms(); crown = ProcArt.LanternCrown();
            tentacles = new CreatureArt[8];
            for (int k = 0; k < 8; k++) tentacles[k] = ProcArt.LanternTentacles(k / 8f * Mathf.PI * 2);
            dashed = ProcArt.DashedRing(); beamSp = ProcArt.Beam(); raySp = ProcArt.Ray();
            fishSp = ProcArt.Fish(false); fishWhiteSp = ProcArt.Fish(true);
            wallTex = ProcArt.Wall();
            skyTex = new Texture2D(1, 64, TextureFormat.RGBA32, false); skyTex.wrapMode = TextureWrapMode.Clamp;

            Func<string, RectTransform> L = n => UIKit.Stretch(UIKit.RT(n, root));
            Lsky = L("Sky"); Lrays = L("Rays"); Lfx = L("Fx"); Lwall = L("Walls"); Lheart = L("Heart"); Leye = L("Eye"); Lstar = L("Stars"); Lsnow = L("Snow");
            Lwhale = L("Whales"); LbedB = L("BedBack"); Lstatic = L("Static"); LbedF = L("BedFront"); Lswim = L("Swimmers"); Lvig = L("Vignette"); Llant = L("Lantern");
            Lring = L("Rings"); Lpart = L("Particles"); Lpop = L("Pops"); Lfish = L("Fish");

            sky = UIKit.RT("SkyImg", Lsky).gameObject.AddComponent<RawImage>(); UIKit.Stretch(sky.rectTransform); sky.texture = skyTex; sky.raycastTarget = true;
            sky.gameObject.AddComponent<PointerTracker>();
            for (int k = 0; k < 5; k++) { rays[k] = Add(Img(Lrays, raySp, Color.white)); rays[k].rectTransform.pivot = new Vector2(.5f, 1); }
            fzGlow = Glow(Lfx, Pal.Coral); cfGlow = Glow(Lfx, Pal.Gold);
            wallL = Raw(Lwall, wallTex); wallR = Raw(Lwall, wallTex);
            for (int k = 0; k < 18; k++) { specks.Add(Glow(Lwall, speckCol[k % 4])); speckData.Add(new[] { Rnd(), Rnd(), Rnd() * 6 }); }
            bedBack = Raw(LbedB, ProcArt.Bed(true)); bedFront = Raw(LbedF, ProcArt.Bed(false));
            // 周辺減光：深く潜るほど画面の端が暗くなる（ランタンより奥に置くので、ランタンの光は沈まない）
            vignette = Raw(Lvig, VignetteTex()); UIKit.Stretch(vignette.rectTransform); vignette.color = new Color(0, .01f, .02f, VIG_MIN);

            // lantern
            lant = UIKit.RT("Lantern", Llant); Pos(lant, 0, 0); lant.sizeDelta = Vector2.zero;
            lHalo = Glow(lant, Color.white);
            for (int k = 0; k < 2; k++) lRings[k] = Img(lant, dashed, Color.white);
            lArms = ArtImg(lant, arms); lTent = ArtImg(lant, tentacles[0]);
            bellGrp = UIKit.RT("Bell", lant); Pos(bellGrp, 0, 0); bellGrp.sizeDelta = Vector2.zero;
            lBell = ArtImg(bellGrp, bell); lBellCore = Glow(bellGrp, Color.white); lCrown = ArtImg(bellGrp, crown);
            for (int k = 0; k < 12; k++) motes.Add(Glow(lant, Color.white));
            lCore1 = Glow(lant, Color.white); lCore2 = Glow(lant, Color.white);

            // lantern hit area
            var hi = UIKit.Img(root, "LanternHit", UIKit.Circle, new Color(0, 0, 0, 0), true);
            hit = hi.rectTransform; UIKit.TopLeft(hit, new Vector2(0, 1));
            var relay = hi.gameObject.AddComponent<PointerDownRelay>();
            relay.onDown = e =>
            {
                if (e.button != PointerEventData.InputButton.Left) return;
                gc.OnLanternClick(ScreenToScene(e.position));
            };
            Lfish.SetAsLastSibling();

            // fish
            fishImg = UIKit.Img(Lfish, "Fish", fishSp, Color.white, true);
            fishRt = fishImg.rectTransform; UIKit.TopLeft(fishRt, new Vector2(.5f, .5f)); fishRt.sizeDelta = new Vector2(96, 48);
            var fb = fishImg.gameObject.AddComponent<Button>(); fb.transition = Selectable.Transition.None;
            fb.onClick.AddListener(() => { if (fish != null) gc.OnFishClick(new Vector2(fishRt.anchoredPosition.x, -fishRt.anchoredPosition.y)); });
            var fglow = Glow(fishRt, Pal.A(Pal.Gold, .55f)); fglow.rectTransform.sizeDelta = new Vector2(150, 90); fglow.transform.SetAsFirstSibling();
            fishImg.gameObject.SetActive(false);
            BuildRare();
        }

        const float VIG_MIN = .35f, VIG_MAX = .8f;
        static Texture2D VignetteTex()
        {
            const int n = 128;
            return UIKit.Tex(n, n, (x, y) =>
            {
                float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;          // 0 = 中心、1 = 角
                float a = Mathf.Clamp01((d - .32f) / .68f); a = a * a * (3 - 2 * a); // smoothstep
                return new Color(1, 1, 1, a);
            });
        }

        /// <summary>パネルのアイコン用の絵</summary>
        public CreatureArt IconArt(int i) { return art[i]; }

        CreatureArt CoralArt(int key)
        {
            CreatureArt a;
            if (!coralArt.TryGetValue(key, out a)) { a = ProcArt.Coral(key / 1000, key % 1000); coralArt[key] = a; }
            return a;
        }

        // ================= helpers =================
        static void Pos(RectTransform rt, float x, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y);
        }
        static Image Img(Transform p, Sprite sp, Color c)
        {
            var im = UIKit.Img(p, "img", sp, c); im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0, 1);
            im.type = Image.Type.Simple; return im;
        }
        // ---------- 加算合成（光が重なるほど明るくなる） ----------
        static Material addMat; static bool addTried;
        /// <summary>Resources の加算シェーダーで作ったマテリアル。使えない環境では null（ふつうの半透明で描く）</summary>
        public static Material Additive
        {
            get
            {
                if (!addTried)
                {
                    addTried = true;
                    var sh = Resources.Load<Shader>("DeepSeaLanternUIAdditive");
                    if (sh != null && sh.isSupported) addMat = new Material(sh) { name = "DeepSeaLantern UI Additive" };
                    else Debug.Log("深海ランタン: 加算シェーダーが使えないので、ふつうの半透明で光を描きます");
                }
                return addMat;
            }
        }
        static Image Add(Image im) { if (Additive != null) im.material = Additive; return im; }
        /// <summary>光の点（Glow スプライト・加算合成）</summary>
        static Image Glow(Transform p, Color c) { return Add(Img(p, UIKit.Glow, c)); }

        static RawImage Raw(Transform p, Texture t)
        {
            var r = UIKit.RT("raw", p).gameObject.AddComponent<RawImage>(); r.texture = t; r.raycastTarget = false;
            r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0, 1); return r;
        }
        /// <summary>中心 (x,y)、半径 r の光の点（ブラウザ版 dot）</summary>
        static void Dot(Image im, float x, float y, float r, Color c, float a)
        {
            if (a <= 0 || r <= 0) { if (im.enabled) im.enabled = false; return; }
            if (!im.enabled) im.enabled = true;
            var rt = im.rectTransform; rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(r * 2, r * 2);
            c.a = Mathf.Min(1, a); im.color = c;
        }
        static Image ArtImg(Transform p, CreatureArt a)
        {
            var im = Img(p, a.sprite, Color.white); im.rectTransform.pivot = a.pivot; return im;
        }
        static void SetArt(Image im, CreatureArt a, float s)
        {
            im.sprite = a.sprite; var rt = im.rectTransform; rt.pivot = a.pivot; rt.sizeDelta = a.sizeUnits * s; rt.anchoredPosition = Vector2.zero;
        }
        public Vector2 ScreenToScene(Vector2 screen)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, gc != null ? gc.UICam : null, out local); // 場面はカメラに描かせている
            // root の pivot は左上
            return new Vector2(local.x + root.pivot.x * W, -(local.y - (1 - root.pivot.y) * H));
        }
        float BedY(float x) { return ProcArt.BedN(Mathf.Clamp01(x / Mathf.Max(1, W))) * H; }

        // ================= resize =================
        void Resize()
        {
            var r = root.rect;
            W = Mathf.Max(200, r.width); H = Mathf.Max(200, r.height);
            LX = W * .5f; LY = H * (W < 520 ? .5f : .47f); LR = Mathf.Max(34, Mathf.Min(100, Mathf.Min(W, H) * .13f));
            hit.anchoredPosition = new Vector2(LX - LR * 1.25f, -(LY - LR * 1.05f)); hit.sizeDelta = new Vector2(LR * 2.5f, LR * 2.5f);
            foreach (var raw in new[] { bedBack, bedFront })
            {
                raw.rectTransform.pivot = new Vector2(0, 1);
                raw.rectTransform.anchoredPosition = new Vector2(0, -H * ProcArt.BedTop);
                raw.rectTransform.sizeDelta = new Vector2(W, H * (1 - ProcArt.BedTop) + 2);
            }
            foreach (var s in snow) Destroy(s.im.gameObject);
            snow.Clear();
            int n = Mathf.RoundToInt(Mathf.Min(90, W * H / 9000));
            for (int k = 0; k < n; k++) snow.Add(new Snow { x = Rnd() * W, y = Rnd() * H, r = .6f + Rnd() * 1.6f, v = 4 + Rnd() * 10, ph = Rnd() * 9, im = Glow(Lsnow, Pal.Hex("#bfe9f0")) });
            visKey = "";
        }
        float lastW, lastH;

        // ================= agents =================
        int VisCount(int i)
        {
            long n = gc.S.own[i]; if (n <= 0) return 0;
            return (int)Mathf.Min(CAP[i], Mathf.Max(1, Mathf.Ceil(Mathf.Log(n + 1, 2) * (i == 0 ? 4 : i == 10 ? 3 : 1.3f))));
        }
        public void ResetAgents() { visKey = ""; }

        void RebuildAgents()
        {
            var S = gc.S;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 12; i++) { sb.Append(VisCount(i)); sb.Append(','); }
            sb.Append(Mathf.RoundToInt(W)); sb.Append('x'); sb.Append(Mathf.RoundToInt(H));
            string key = sb.ToString();
            if (key == visKey) return; visKey = key;
            var old = new List<Agent>(agents); agents.Clear();
            float sc = Mathf.Min(W, H) / 400f;
            for (int i = 0; i < 12; i++)
            {
                int n = VisCount(i);
                for (int k = 0; k < n; k++)
                {
                    var prev = old.Find(a => a.i == i && a.k == k);
                    if (prev != null) { old.Remove(prev); agents.Add(prev); continue; }
                    var a2 = new Agent { i = i, k = k, ph = Rnd(), dir = Rnd() < .5f ? -1 : 1, seed = 11 + k * 37 + i * 7, hue = k % 3 == 1 ? 1 : 0 };
                    a2.x = Rnd() * W; a2.y = H * (.12f + Rnd() * .65f);
                    if (i == 0) a2.s = (1.2f + Rnd() * 1.4f) * Mathf.Max(.8f, sc);
                    if (i == 1) { a2.s = (2.6f + Rnd()) * sc; a2.v = (18 + Rnd() * 18) * sc; }
                    if (i == 2) { a2.s = (5 + Rnd() * 2) * sc; a2.v = 6 * sc; }
                    if (i == 3) { a2.s = (3.6f + Rnd()) * sc; a2.v = 0; a2.y = H * (.15f + Rnd() * .5f); }
                    if (i == 4) { a2.s = (4.6f + Rnd()) * sc; a2.v = (8 + Rnd() * 6) * sc; a2.y = H * (.55f + Rnd() * .2f); }
                    if (STATIC.ContainsKey(i)) { var st = STATIC[i]; a2.x = W * st[k % st.Length]; a2.isStatic = true; }
                    if (i == 5) a2.s = (5.5f + (k % 3)) * sc;
                    if (i == 6) a2.s = (4.2f + (k % 2)) * sc;
                    if (i == 7) a2.s = (k > 0 ? 2.6f : 3.4f) * sc;
                    if (i == 8) { a2.s = (5 + k * 1.6f) * sc; a2.v = (10 + k * 4) * sc; a2.y = H * (.2f + k * .18f); }
                    if (i == 9) { a2.s = 5.6f * sc; a2.x = W * .5f; }
                    if (i == 10) { a2.s = (2 + Rnd() * 2.4f) * sc; a2.v = (8 + Rnd() * 10) * sc; a2.y = Rnd() * H; }
                    if (i == 11) { a2.s = 3.4f * sc; a2.isStatic = true; }
                    MakeAgentObjects(a2);
                    agents.Add(a2);
                    if (started && S.set.fx)
                        Burst(a2.isStatic ? a2.x : LX, a2.isStatic ? (i == 11 ? H * .2f : BedY(a2.x) - 20) : LY, Pal.Hex(GameData.P[i].col), 14);
                }
            }
            foreach (var a in old) Destroy(a.node.gameObject);
        }

        void MakeAgentObjects(Agent a)
        {
            RectTransform layer = a.i == 9 ? Lheart : a.i == 11 ? Leye : a.i == 10 ? Lstar : a.i == 8 ? Lwhale : (a.i >= 5 && a.i <= 7) ? Lstatic : Lswim;
            a.node = UIKit.RT("a" + a.i, layer); Pos(a.node, a.x, a.y); a.node.sizeDelta = Vector2.zero;
            CreatureArt ca = a.i == 5 ? CoralArt(a.seed * 1000 + a.hue) : art[a.i];
            if (a.i == 9) a.g1 = Glow(a.node, Pal.Hex("#ff6b7a"));
            if (a.i == 10) a.g1 = Glow(a.node, Pal.Hex("#fff7a8"));
            if (a.i == 11) a.g1 = Glow(a.node, Pal.Hex("#b6fff0"));
            if (a.i == 7)
            {
                a.beam = Add(Img(a.node, beamSp, Pal.Hex("#fff3c4")));
                a.beam.rectTransform.pivot = new Vector2(0, .5f);
            }
            a.body = UIKit.RT("body", a.node); a.body.anchorMin = a.body.anchorMax = new Vector2(.5f, .5f); a.body.sizeDelta = Vector2.zero;
            a.img = ArtImg(a.body, ca); SetArt(a.img, ca, a.s);
            if (a.i == 3) { a.g1 = Glow(a.body, Pal.Hex("#4f8dff")); }
            if (a.i == 4) { a.g1 = Glow(a.body, Pal.Hex("#ffe28a")); }
            if (a.i == 6)
            {
                a.g1 = Glow(a.node, Pal.Hex("#ff7a3a"));
                a.extra = new List<Image>();
                for (int k = 0; k < 7; k++) a.extra.Add(Glow(a.node, Pal.Hex("#ff9a5a")));
            }
            if (a.i == 11)
            {
                // 瞳：白目の形で切り抜く
                var mask = ArtImg(a.body, eyeArt[1]); SetArt(mask, eyeArt[1], a.s);
                var m = mask.gameObject.AddComponent<Mask>(); m.showMaskGraphic = false;
                var ir = ArtImg(mask.transform, eyeArt[2]); SetArt(ir, eyeArt[2], a.s);
                ir.rectTransform.anchorMin = ir.rectTransform.anchorMax = mask.rectTransform.pivot;
                a.iris = ir.rectTransform;
                a.g2 = Glow(a.node, Color.white);
            }
        }

        // ================= effects API =================
        public void Burst(float x, float y, Color col, int n, float spd = 1)
        {
            if (!gc.S.set.fx) return;
            for (int k = 0; k < n && parts.Count < 320; k++)
            {
                float an = Rnd() * Mathf.PI * 2, v = (30 + Rnd() * 120) * spd;
                AddPart(x, y, Mathf.Cos(an) * v, Mathf.Sin(an) * v - 20, .6f + Rnd() * .8f, 2 + Rnd() * 5, col);
            }
        }
        void AddPart(float x, float y, float vx, float vy, float max, float r, Color col)
        {
            if (parts.Count >= 320) return;
            var im = partPool.Count > 0 ? partPool.Pop() : Glow(Lpart, Color.white);
            im.gameObject.SetActive(true);
            parts.Add(new Part { x = x, y = y, vx = vx, vy = vy, max = max, r = r, col = col, im = im });
        }
        public void AddRing(float r0, float r1, float max, float w, Color col)
        {
            if (!gc.S.set.fx || rings.Count >= 12) return;
            var im = ringPool.Count > 0 ? ringPool.Pop() : Add(Img(Lring, UIKit.Ring, Color.white));
            im.gameObject.SetActive(true);
            rings.Add(new Ring { x = LX, y = LY - LR * .2f, r0 = r0, r1 = r1, max = max, w = w, col = col, im = im });
        }
        public void GoldRing() { AddRing(LR * .8f, LR * 2.4f, 1.1f, 5, Pal.Gold); }
        public void PopText(float x, float y, string text, bool big) { PopText(x, y, text, big, null, 1); }
        /// <summary>数字の演出。col で色、scale で大きさを変えられる（会心・レア個体用）</summary>
        public void PopText(float x, float y, string text, bool big, Color? col, float scale)
        {
            Text tx;
            if (popPool.Count > 0) tx = popPool.Pop();
            else
            {
                tx = UIKit.Txt(Lpop, "", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                tx.rectTransform.anchorMin = tx.rectTransform.anchorMax = new Vector2(0, 1); tx.rectTransform.sizeDelta = new Vector2(600, 60);
                tx.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o = tx.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, .04f, .055f, .75f); o.effectDistance = new Vector2(2, -2);
            }
            tx.gameObject.SetActive(true); tx.text = text;
            pops.Add(new Pop { x = x + (Rnd() - .5f) * 30, y = y, max = big ? 2.2f : 1.1f, big = big, tx = tx, col = col, scale = scale });
            if (pops.Count > 40) { var p0 = pops[0]; pops.RemoveAt(0); p0.tx.gameObject.SetActive(false); popPool.Push(p0.tx); }
        }
        public void ClearFx()
        {
            foreach (var p in parts) { p.im.gameObject.SetActive(false); partPool.Push(p.im); }
            parts.Clear();
            foreach (var p in pops) { p.tx.gameObject.SetActive(false); popPool.Push(p.tx); }
            pops.Clear();
            HideFish(); HideRare();
            visKey = "";
        }

        // ================= fish =================
        public void SpawnFish()
        {
            var S = gc.S;
            float dir = Rnd() < .5f ? 1 : -1;
            fish = new Fish { dir = dir, x = dir > 0 ? -100 : W + 10, y = H * (.18f + Rnd() * .5f), t = 0, dur = 13, rb = S.gold >= 3 && Rnd() < .08f };
            fishImg.sprite = fish.rb ? fishWhiteSp : fishSp;
            fishImg.color = Color.white;
            fishImg.gameObject.SetActive(true);
            PlaceFish(fish.y);
            if (gc.sfx != null) gc.sfx.FishAppear();
        }
        public void HideFish() { fish = null; if (fishImg != null) fishImg.gameObject.SetActive(false); }
        void PlaceFish(float y)
        {
            fishRt.anchoredPosition = new Vector2(fish.x + 48, -(y + 24));
            fishRt.localScale = new Vector3(-fish.dir, 1, 1);
        }
        void MoveFish(float dt)
        {
            if (fish == null) return;
            fish.t += dt;
            float f = fish.t / fish.dur;
            fish.x = fish.dir > 0 ? -100 + f * (W + 200) : W + 10 - f * (W + 200);
            float y = fish.y + Mathf.Sin(fish.t * 2.2f) * 18;
            PlaceFish(y);
            if (fish.rb) fishImg.color = Color.HSVToRGB((sceneT / 1.6f) % 1f, .55f, 1f);
            if (gc.S.set.fx && Rnd() < dt * 20) AddPart(fish.x + 48 - fish.dir * 40, y + 24, -fish.dir * 20, -10, .9f, 3, Pal.Gold);
            if (f >= 1) { HideFish(); gc.OnFishMissed(); }
        }

        // ================= frame =================
        void SkyColors(double d, out Color top, out Color bot)
        {
            double[] dp = { 0, 200, 1000, 4000, 6000, 11000 };
            string[] tp = { "#0f6a7d", "#0a4a60", "#073246", "#05202f", "#06142a", "#0b0a24" };
            string[] bt = { "#07384a", "#052736", "#031823", "#020d15", "#01060d", "#010208" };
            for (int i = 0; i < dp.Length - 1; i++)
                if (d <= dp[i + 1])
                {
                    float t = (float)((d - dp[i]) / (dp[i + 1] - dp[i]));
                    top = Color.Lerp(Pal.Hex(tp[i]), Pal.Hex(tp[i + 1]), t); bot = Color.Lerp(Pal.Hex(bt[i]), Pal.Hex(bt[i + 1]), t); return;
                }
            top = Pal.Hex(tp[5]); bot = Pal.Hex(bt[5]);
        }

        void Update()
        {
            if (!started || gc == null || gc.S == null) return;
            var r = root.rect;
            if (Mathf.Abs(r.width - lastW) > .5f || Mathf.Abs(r.height - lastH) > .5f) { lastW = r.width; lastH = r.height; Resize(); }
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime); sceneT += dt;
            float t = sceneT;
            var S = gc.S; var D = gc.D; double now = gc.now;
            pointer = null;
            if (tracker == null) tracker = sky.GetComponent<PointerTracker>();
            if (tracker != null && tracker.screenPos.HasValue) pointer = ScreenToScene(tracker.screenPos.Value);

            RebuildAgents();
            double dep = GameCore.Depth(S.life);
            if (Math.Abs(dep - lastSkyDepth) > 2)
            {
                lastSkyDepth = (float)dep; Color top, bot; SkyColors(dep, out top, out bot);
                var px = new Color[64]; for (int k = 0; k < 64; k++) px[k] = Color.Lerp(bot, top, k / 63f);
                skyTex.SetPixels(px); skyTex.Apply();
                vignette.color = new Color(0, .01f, .02f, Mathf.Lerp(VIG_MIN, VIG_MAX, Mathf.Clamp01((float)dep / 11000f)));
            }
            bool fz = now < S.fx.f, cf = now < S.fx.c;
            fever = Rogue.InFever(S, now);
            Color feverCol = Color.HSVToRGB((t * .12f) % 1f, .6f, 1f);

            // rays
            float ray = Mathf.Max(0, 1 - (float)dep / 1100);
            for (int k = 0; k < 5; k++)
            {
                var im = rays[k]; im.enabled = ray > 0; if (ray <= 0) continue;
                float x0 = W * (.1f + k * .21f) + Mathf.Sin(t * .2f + k) * 30, w = W * .07f;
                im.rectTransform.anchoredPosition = new Vector2(x0 + w * .5f - W * .02f, 0);
                im.rectTransform.sizeDelta = new Vector2(W * .21f, H * .8f);
                im.color = new Color(180 / 255f, 240 / 255f, 1, .09f * ray * 2.2f);
            }
            Dot(fzGlow, W / 2, H / 2, Mathf.Max(W, H) * .7f, fever ? feverCol : Pal.Coral, fever ? .2f + .07f * Mathf.Sin(t * 8) : fz ? .12f + .04f * Mathf.Sin(t * 4) : 0);
            Dot(cfGlow, LX, LY, Mathf.Max(W, H) * .5f, Pal.Gold, cf ? .12f : 0);

            // trench walls
            float wall = Mathf.Clamp01(((float)dep - 1000) / 5000);
            wallL.enabled = wallR.enabled = wall > 0;
            float per = H * 1.6f, off = (t * 7) % per;
            if (wall > 0)
            {
                float ww = (.06f + wall * .11f) * W;
                var wc = new Color(1 / 255f, 8 / 255f, 12 / 255f, .55f + wall * .35f);
                wallL.color = wallR.color = wc;
                wallL.rectTransform.pivot = new Vector2(0, 1); wallL.rectTransform.anchoredPosition = Vector2.zero; wallL.rectTransform.sizeDelta = new Vector2(ww, H);
                wallR.rectTransform.pivot = new Vector2(0, 1); wallR.rectTransform.anchoredPosition = new Vector2(W, 0); wallR.rectTransform.sizeDelta = new Vector2(ww, H);
                wallR.rectTransform.localScale = new Vector3(-1, 1, 1);
                wallL.uvRect = new Rect(0, -off / per, 1, H / per);
                wallR.uvRect = new Rect(0, .37f - off / per, 1, H / per);
            }
            for (int k = 0; k < specks.Count; k++)
            {
                var sp = speckData[k];
                float yy = ((sp[1] * per - off) % per + per) % per;
                float x0 = sp[0] < .5f ? sp[0] * .16f * W * wall : W - (sp[0] - .5f) * .16f * W * wall;
                Dot(specks[k], x0, yy, 5, speckCol[k % 4], wall > 0 && yy <= H ? (.35f + .3f * Mathf.Sin(t * 1.5f + sp[2])) * wall : 0);
            }

            // agents (背景の大物、星、雪、鯨、海底、泳ぐもの)
            foreach (var a in agents) UpdateAgent(a, t, dt);
            foreach (var s in snow)
            {
                s.y += s.v * dt; s.x += Mathf.Sin(t * .5f + s.ph) * 4 * dt;
                if (s.y > H) { s.y = -4; s.x = Rnd() * W; }
                Dot(s.im, s.x, s.y, s.r * 2.4f, Pal.Hex("#bfe9f0"), .18f + .1f * Mathf.Sin(t + s.ph));
            }

            UpdateLantern(t, dt, S, D, now, dep, fz, cf);

            // ripples
            for (int k = rings.Count - 1; k >= 0; k--)
            {
                var g = rings[k]; g.life += dt; float f = g.life / g.max;
                if (f >= 1) { g.im.gameObject.SetActive(false); ringPool.Push(g.im); rings.RemoveAt(k); continue; }
                float rr = g.r0 + f * g.r1;
                var c = g.col; c.a = (1 - f) * .55f + .1f * (1 - f) * g.w / 5f;
                var rt = g.im.rectTransform; rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = new Vector2(g.x, -g.y);
                rt.sizeDelta = new Vector2(rr * 2.05f, rr * 2.05f); g.im.color = c;
            }
            // particles
            for (int k = parts.Count - 1; k >= 0; k--)
            {
                var p = parts[k]; p.life += dt;
                if (p.life > p.max) { p.im.gameObject.SetActive(false); partPool.Push(p.im); parts.RemoveAt(k); continue; }
                p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= .96f; p.vy = p.vy * .96f - 6 * dt;
                Dot(p.im, p.x, p.y, p.r * 2, p.col, (1 - p.life / p.max) * .9f);
            }
            // pops
            for (int k = pops.Count - 1; k >= 0; k--)
            {
                var p = pops[k]; p.life += dt;
                if (p.life > p.max) { p.tx.gameObject.SetActive(false); popPool.Push(p.tx); pops.RemoveAt(k); continue; }
                float f = p.life / p.max, al = f < .7f ? 1 : 1 - (f - .7f) / .3f;
                int sz = Mathf.RoundToInt(p.big ? Mathf.Max(22, Mathf.Min(36, W / 16)) : Mathf.Max(15, Mathf.Min(21, W / 28))) + 4;
                // 大きい数字は出た瞬間にぽんと膨らむ（easeOutBack）
                float punch = p.scale > 1 ? 1 + (p.scale - 1) * EaseOutBack(Mathf.Clamp01(p.life / .25f)) : 1;
                p.tx.fontSize = Mathf.RoundToInt(sz * punch);
                p.tx.rectTransform.anchoredPosition = new Vector2(p.x, -(p.y - f * (p.big ? 50 : 70)));
                var c = p.col ?? (p.big ? Pal.Gold : Pal.Hex("#e8fffb")); c.a = al; p.tx.color = c;
            }
            MoveFish(dt);
            MoveRare(dt);
        }

        void UpdateAgent(Agent a, float t, float dt)
        {
            float s = a.s;
            switch (a.i)
            {
                case 9:
                    {
                        float beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.4f)), 8) + .6f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.4f - .5f)), 10);
                        float rr = s * (6 + beat * .9f);
                        Pos(a.node, a.x, H * .905f);
                        a.body.localScale = Vector3.one * (rr / (s * 6));
                        Dot(a.g1, 0, 0, rr * 3, Pal.Hex("#ff6b7a"), .25f + beat * .25f);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        break;
                    }
                case 11:
                    {
                        a.x = W * (W < 520 ? .8f : .78f); a.y = H * .2f; Pos(a.node, a.x, a.y);
                        float tx = pointer.HasValue ? pointer.Value.x : LX, ty = pointer.HasValue ? pointer.Value.y : LY;
                        float dx = tx - a.x, dy = ty - a.y, dl = Mathf.Sqrt(dx * dx + dy * dy); if (dl == 0) dl = 1;
                        a.lx += (dx / dl - a.lx) * .05f; a.ly += (dy / dl - a.ly) * .05f;
                        float blinkT = (t + a.ph * 10) % 9, open = blinkT < .25f ? Mathf.Abs(blinkT - .125f) * 8 : 1;
                        a.body.localScale = new Vector3(1, Mathf.Max(.02f, open), 1);
                        a.iris.anchoredPosition = new Vector2(a.lx * s * 2.5f, -a.ly * s * 1.2f);
                        Dot(a.g1, 0, 0, s * 9 * 1.5f, Pal.Hex("#b6fff0"), .12f);
                        Dot(a.g2, a.lx * s * 2.5f - s * 1.2f, a.ly * s * 1.2f - s * 1.2f, s * 1.2f, Color.white, .7f * open);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        a.g2.rectTransform.anchorMin = a.g2.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        break;
                    }
                case 10:
                    {
                        a.y -= a.v * dt; if (a.y < -10) { a.y = H + 10; a.x = Rnd() * W; }
                        Pos(a.node, a.x, a.y);
                        float tw = .5f + .5f * Mathf.Sin(t * 3 + a.ph * 13);
                        Dot(a.g1, 0, 0, s * 4, Pal.Hex("#fff7a8"), .4f * tw + .2f);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        a.body.localEulerAngles = new Vector3(0, 0, -(t * .5f + a.ph * 6) * Mathf.Rad2Deg);
                        a.body.localScale = Vector3.one * (.7f + .3f * tw);
                        a.img.color = new Color(1, 1, 1, .6f + .4f * tw);
                        break;
                    }
                case 8:
                    {
                        a.x += a.v * a.dir * dt; a.y += Mathf.Sin(t * .3f + a.ph * 6) * 3 * dt;
                        float m = s * 12; if (a.x > W + m) a.x = -m; if (a.x < -m) a.x = W + m;
                        Pos(a.node, a.x, a.y); a.body.localScale = new Vector3(a.dir, 1, 1);
                        a.body.localEulerAngles = new Vector3(0, 0, -Mathf.Sin(t * 1.4f + a.ph * 5) * 2f);
                        break;
                    }
                case 5:
                    Pos(a.node, a.x, BedY(a.x) + 4);
                    a.img.color = new Color(1, 1, 1, .8f + .2f * Mathf.Sin(t * 2 + a.seed));
                    break;
                case 6:
                    {
                        Pos(a.node, a.x, BedY(a.x) + 4);
                        float fl = .7f + .3f * Mathf.Sin(t * 5 + a.seed);
                        Dot(a.g1, 0, -s * 6.4f, s * 6, Pal.Hex("#ff7a3a"), .25f * fl);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        for (int k = 0; k < 7; k++)
                        {
                            float p = (t * .35f + k / 7f + a.seed) % 1f;
                            var im = a.extra[k];
                            Dot(im, Mathf.Sin(p * 6 + k) * s * (.6f + p * 2.5f), -s * 6.6f - p * s * 16, s * (1.6f + p * 3), Pal.Hex("#ff9a5a"), (1 - p) * .45f);
                            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        }
                        break;
                    }
                case 7:
                    {
                        Pos(a.node, a.x, BedY(a.x) + 4);
                        a.node.localEulerAngles = new Vector3(0, 0, .08f * Mathf.Rad2Deg);
                        float ang0 = t * .6f + a.seed, bx = Mathf.Cos(ang0), wid = Mathf.Abs(bx);
                        var brt = a.beam.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(.5f, .5f);
                        brt.anchoredPosition = new Vector2(0, s * 12 + s * 1.2f);
                        brt.sizeDelta = new Vector2(Mathf.Max(1, wid * s * 30), s * 8 * (.3f + wid));
                        brt.localScale = new Vector3(bx >= 0 ? 1 : -1, 1, 1);
                        break;
                    }
                default:
                    UpdateSwimmer(a, t, dt); break;
            }
        }

        void UpdateSwimmer(Agent a, float t, float dt)
        {
            float s = a.s;
            if (a.i == 0) { a.x += Mathf.Sin(t * .3f + a.ph * 20) * 6 * dt; a.y += Mathf.Cos(t * .25f + a.ph * 13) * 5 * dt; }
            else if (a.i == 1)
            {
                a.x += a.v * a.dir * dt; a.y += Mathf.Sin(t * 2 + a.ph * 9) * 8 * dt;
                if (gc.S.set.fx && Rnd() < dt * 3) AddPart(a.x - a.dir * s * 2, a.y, -a.dir * 8, -4, 1.4f, s * 1.2f, Pal.Hex("#3f9dff"));
            }
            else if (a.i == 2) { a.y += Mathf.Sin(t * .5f + a.ph * 7) * a.v * dt; a.x += Mathf.Cos(t * .2f + a.ph * 4) * 4 * dt; }
            else if (a.i == 3)
            {
                float jet = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 1.6f + a.ph * 9)), 6);
                a.x += a.dir * (6 + jet * 70) * (W / 600) * dt; a.y += Mathf.Sin(t * .7f + a.ph * 5) * 6 * dt;
            }
            else if (a.i == 4) { a.x += a.v * a.dir * dt; a.y += Mathf.Sin(t * .6f + a.ph * 3) * 4 * dt; }
            float m = 40; if (a.x > W + m) a.x = -m; if (a.x < -m) a.x = W + m;
            if (a.y < H * .06f) a.y = H * .06f; if (a.y > H * .84f) a.y = H * .84f;
            Pos(a.node, a.x, a.y);
            switch (a.i)
            {
                case 0:
                    {
                        float tw = .45f + .45f * Mathf.Sin(t * 2.3f + a.ph * 9);
                        a.img.color = new Color(1, 1, 1, Mathf.Clamp01(tw / .9f));
                        break;
                    }
                case 1:
                    a.body.localScale = new Vector3(a.dir, 1, 1);
                    a.img.color = new Color(1, 1, 1, .8f + .2f * Mathf.Sin(t * 6 + a.ph * 7));
                    break;
                case 2:
                    a.body.localEulerAngles = new Vector3(0, 0, -Mathf.Sin(t * .7f + a.ph * 5) * .25f * Mathf.Rad2Deg);
                    break;
                case 3:
                    {
                        float th = (a.dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2) - .2f * a.dir;
                        a.body.localEulerAngles = new Vector3(0, 0, -th * Mathf.Rad2Deg);
                        float b = .6f + .4f * Mathf.Sin(t * 7 + a.ph * 11);
                        Dot(a.g1, 0, -s * 1.8f, s * 2.4f, Pal.Hex("#4f8dff"), b * .6f);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        break;
                    }
                case 4:
                    {
                        a.body.localScale = new Vector3(a.dir, 1, 1);
                        a.body.anchoredPosition = new Vector2(0, -Mathf.Sin(t * 1.3f + a.ph * 4) * s * .3f);
                        float fl = .75f + .25f * Mathf.Sin(t * 3 + a.ph * 9);
                        Dot(a.g1, s * 3.4f, -s * 3.1f, s * 7, Pal.Hex("#ffe28a"), .25f * fl);
                        a.g1.rectTransform.anchorMin = a.g1.rectTransform.anchorMax = new Vector2(.5f, .5f);
                        break;
                    }
            }
        }

        static readonly string[] STAGE = { "#7df9e4", "#7df9e4", "#8ff0ff", "#a9c4ff", "#d4c8ff", "#f3e6ff" };
        void UpdateLantern(float t, float dt, GameState S, Derived D, double now, double dep, bool fz, bool cf)
        {
            pulse *= Mathf.Pow(.02f, dt);
            float power = Mathf.Min(1, (float)Math.Log10(1 + D.lps) / 14);
            int zi = GameCore.ZoneIndex(S.life);
            int st = Mathf.Min(5, S.end > 0 ? 5 : zi);
            Color col = Pal.Hex(STAGE[st]);
            string tint = gc.LanternTint();
            if (tint == "rainbow") col = Color.HSVToRGB(((t * 40) % 360) / 360f, .85f, 1f) * .5f + Color.white * .5f;
            else if (!string.IsNullOrEmpty(tint)) col = Pal.Hex(tint);
            if (cf) col = Pal.Gold; else if (fever) col = Color.Lerp(Color.HSVToRGB((t * .12f) % 1f, .6f, 1f), Color.white, .2f); else if (fz) col = Pal.Hex("#ff9e7a");
            if (fever) power = Mathf.Min(1.4f, power + .4f);
            col.a = 1;
            float r = LR, p = 1 + pulse * .12f;
            float y = LY + Mathf.Sin(t * 1.1f) * LR * .06f;
            lant.anchoredPosition = new Vector2(LX, -y);

            float halo = r * (2.2f + power * 1.6f + pulse * .6f);
            Dot(lHalo, 0, 0, halo, col, .22f + power * .18f + pulse * .2f); Center(lHalo);
            for (int hr = 0; hr < 2; hr++)
            {
                var im = lRings[hr]; im.enabled = st >= 4; if (!im.enabled) continue;
                Dot(im, 0, -r * .15f, r * (1.75f + hr * .4f), col, .22f - hr * .08f); Center(im);
                im.rectTransform.localEulerAngles = new Vector3(0, 0, -(hr == 0 ? t * .09f : t * (.09f - .12f)) * Mathf.Rad2Deg);
            }
            lArms.enabled = st >= 3;
            if (st >= 3)
            {
                SetArt(lArms, arms, r); Center(lArms);
                lArms.color = col; lArms.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 1.2f) * 3);
            }
            int fr = Mathf.FloorToInt(((t * 1.8f) % (Mathf.PI * 2)) / (Mathf.PI * 2) * 8) % 8;
            SetArt(lTent, tentacles[(8 - fr) % 8], r); Center(lTent);
            lTent.rectTransform.localScale = new Vector3(p, 1, 1);
            lTent.color = Color.Lerp(col, Color.white, .1f);

            bellGrp.localScale = new Vector3(p, p * (1 - pulse * .05f), 1);
            SetArt(lBell, bell, r); Center(lBell); lBell.color = col;
            Dot(lBellCore, 0, -r * .3f, r * .55f, Color.white, .75f); Center(lBellCore);
            lCrown.enabled = st >= 2;
            if (st >= 2) { SetArt(lCrown, crown, r); Center(lCrown); lCrown.color = col; }

            int nm = st >= 1 ? 2 + st * 2 : 0;
            for (int mo = 0; mo < motes.Count; mo++)
            {
                if (mo >= nm) { motes[mo].enabled = false; continue; }
                float an = t * (.5f + (mo % 3) * .15f) + mo / (float)nm * Mathf.PI * 2, rr = r * (1.25f + (mo % 2) * .3f);
                Dot(motes[mo], Mathf.Cos(an) * rr, -r * .15f + Mathf.Sin(an) * rr * .45f, r * .11f, mo % 2 == 1 ? Color.white : col, .75f); Center(motes[mo]);
            }
            float cp = .8f + .2f * Mathf.Sin(t * 2.2f);
            Dot(lCore1, 0, -r * .2f, r * .9f, col, .55f * cp + pulse * .4f); Center(lCore1);
            Dot(lCore2, 0, -r * .2f, r * .32f, Color.white, .95f); Center(lCore2);
        }
        static void Center(Image im) { im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(.5f, .5f); }
    }
}
