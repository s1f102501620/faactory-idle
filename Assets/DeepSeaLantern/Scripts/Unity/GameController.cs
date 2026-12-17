// 深海ランタン — 起動・画面・ゲームの流れ（ブラウザ版の UI スクリプトの移植）
// シーンに何も置かなくても、再生すると自動でこのオブジェクトが作られる。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DeepSeaLantern.Core;

namespace DeepSeaLantern
{
    public partial class GameController : MonoBehaviour
    {
        // ---------- state ----------
        [NonSerialized] public GameState S;
        [NonSerialized] public Derived D;
        public double now;
        public Sfx sfx;
        public SeaScene scene;
        readonly System.Random rng = new System.Random();
        double Rnd() { return rng.NextDouble(); }
        List<Producer> P { get { return GameData.P; } }

        const string SAVE_FILE = "deep-sea-lantern-save.json";

        // ---------- tunables（再生中に Inspector の DeepSeaLantern オブジェクトで調整できる） ----------
        [Header("Timing")]
        [Tooltip("自動保存の間隔（秒）")] [SerializeField, Min(1f)] float autosaveSec = 15f;
        [Tooltip("ゲームの計算と画面更新の間隔（秒）")] [SerializeField, Range(.02f, .5f)] float logicTickSec = .1f;
        [Tooltip("場面の下に出るひとことの間隔（秒）")] [SerializeField, Min(2f)] float tickerSec = 16f;
        [Tooltip("光/秒のグラフに記録する間隔（秒）")] [SerializeField, Min(1f)] float histSampleSec = 10f;
        [Header("Performance")]
        [Tooltip("前面にあるときの目標フレームレート")] [SerializeField, Range(15, 240)] int activeFps = 60;
        [Tooltip("ほかのウィンドウを見ているときのフレームレート（光の計算は実時間なので進みは変わらない）")] [SerializeField, Range(1, 60)] int backgroundFps = 10;
        string SavePath { get { return Path.Combine(Application.persistentDataPath, SAVE_FILE); } }

        // ---------- bootstrap ----------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Find<GameController>() != null) return;
            new GameObject("DeepSeaLantern").AddComponent<GameController>();
        }
        static T Find<T>() where T : UnityEngine.Object
        {
#if UNITY_2023_1_OR_NEWER
            return UnityEngine.Object.FindAnyObjectByType<T>();
#else
            return UnityEngine.Object.FindObjectOfType<T>();
#endif
        }

        string F(double n, bool dec = false) { return NumberFormat.Fmt(n, S.set.fmt, dec); }
        string Fc(double n) { return NumberFormat.Tidy(F(n)); }
        string Tm(double s) { return NumberFormat.Time(s); }
        string G(double n) { return NumberFormat.Group(n); }
        static string C(string s, string hex) { return "<color=" + hex + ">" + s + "</color>"; }
        static string B(string s) { return "<b>" + s + "</b>"; }

        // ================= UI refs =================
        // canvas = 海の場面（カメラに描かせてブルームをかける）/ overlay = パネル・上の帯・通知・ダイアログ（ブルームなし）
        Canvas canvas, overlay; RectTransform canvasRt, overlayRt, topRt, sceneRt, panelRt, mainRt, mainUiRt;
        Text zoneTx, sndTx, luxTx, lpsTx, buffTx, hintTx, introTitle, introSub, tickerTx, goalTx;
        RectTransform goalFill;
        CanvasGroup introCg, tickerCg, hintCg;
        Image flashImg;
        RectTransform toastRoot; readonly List<GameObject> toasts = new List<GameObject>();
        // tabs
        static readonly string[] TABS = { "life", "up", "abyss", "ach", "stat", "set" };
        static readonly string[] TABN = { "生物", "強化", "潜航", "実績", "記録", "設定" };
        readonly Dictionary<string, Image> tabBg = new Dictionary<string, Image>();
        readonly Dictionary<string, Image> tabLine = new Dictionary<string, Image>();
        readonly Dictionary<string, GameObject> pane = new Dictionary<string, GameObject>();
        readonly Dictionary<string, ScrollRect> paneScroll = new Dictionary<string, ScrollRect>();
        readonly Dictionary<string, Text> badge = new Dictionary<string, Text>();
        readonly Dictionary<string, Image> badgeBg = new Dictionary<string, Image>();
        Sprite iconFrame;

        // ================= boot =================
        bool started;
        float logicAcc;
        double lastAuto, lastReq, lastHist, lastSaveMs, nextTickMs;
        float lastSlow;
        int unseen;
        readonly HashSet<string> newAch = new HashSet<string>();
        string lastZone = "";
        readonly List<float> clickTimes = new List<float>();

        void Start()
        {
            Application.targetFrameRate = activeFps;
            SetupCameraAndEvents();
            sfx = gameObject.AddComponent<Sfx>();
            BuildUI();

            now = GameState.NowMs();
            string loadNotice;
            GameState saved = LoadSave(now, out loadNotice);
            bool fresh = saved == null;
            S = saved != null ? GameCore.FixState(saved, now) : GameCore.NewState(now);
            if (fresh) StartCoroutine(ShowIntro());
            AfterLoad();
            double away = (now - (S.last > 0 ? S.last : now)) / 1000;
            if (away > 60 && D.lps > 0)
            {
                var r = GameCore.Offline(S, D, away);
                Modal("おかえりなさい",
                    "留守にしていた " + Tm(away) + " のあいだに、生き物たちが光を集めていました。\n\n" + Big("+" + F(r.g) + " 光") + "\n\n" +
                    Small("留守中は効率 " + Math.Round(D.offEff * 100) + "%、最大 " + Fc(D.offCap / 3600) + "時間ぶん" + (r.capped ? "（上限に届きました）" : "") + "。深淵の記憶で伸ばせます。"),
                    new MBtn("つづける", "pri"));
            }
            if (loadNotice != null) Modal("セーブについて", loadNotice, new MBtn("わかった", "pri"));
            if (now > S.nextGold + 60000) S.nextGold = now + 20000;
            S.last = now;
            lastSaveMs = now; nextTickMs = now + 20000;
            started = true;
            scene.started = true;
        }

        void SetupCameraAndEvents()
        {
            // セットアップしたシーン（Scenes/DeepSea.unity）なら、そこに置いたカメラと演出の仕掛けを使う
            rig = Find<SceneRig>();
            var cam = rig != null && rig.cam != null ? rig.cam : Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>();
                cgo.transform.position = new Vector3(0, 0, -10);
            }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Pal.Bg;
            cam.orthographic = true; cam.nearClipPlane = .1f; cam.farClipPlane = 100;
            if (rig == null) { cam.orthographicSize = 5; cam.transform.position = new Vector3(0, 0, -10); cam.transform.rotation = Quaternion.identity; } // 仕掛けがあれば Cinemachine が動かす
            UICam = cam;
            if (rig != null) rig.Init();
            // URP では Volume がポストプロセスを受け持つ。Built-in のときだけ自前の PostFx を使う
            if (!SceneRig.UrpActive) { postFx = cam.GetComponent<PostFx>(); if (postFx == null) postFx = cam.gameObject.AddComponent<PostFx>(); }
            if (Find<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            if (Find<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        // ================= UI construction =================
        void BuildUI()
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform)); cgo.layer = 5; cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = UICam; canvas.planeDistance = 10; canvas.sortingOrder = 10;
            var cs = cgo.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = .5f;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)cgo.transform;
            // 仕掛けがあるときは場面を世界に置いて、Cinemachine の寄り・傾き・ゆれが効くようにする
            if (rig != null) { var fit = cgo.AddComponent<WorldCanvasFit>(); fit.baseOrtho = rig.baseOrtho; fit.Fit(); }
            var ogo = new GameObject("Overlay", typeof(RectTransform)); ogo.layer = 5; ogo.transform.SetParent(transform, false);
            overlay = ogo.AddComponent<Canvas>(); overlay.renderMode = RenderMode.ScreenSpaceOverlay; overlay.sortingOrder = 20;
            var ocs = ogo.AddComponent<CanvasScaler>(); ocs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            ocs.referenceResolution = new Vector2(1920, 1080); ocs.matchWidthOrHeight = .5f;
            ogo.AddComponent<GraphicRaycaster>();
            overlayRt = (RectTransform)ogo.transform;
            var bg = UIKit.Img(canvasRt, "Bg", UIKit.White, Pal.Bg); UIKit.Stretch(bg.rectTransform);
            iconFrame = ProcArt.Icon(null, 0, null);

            // top bar
            var top = UIKit.Img(overlayRt, "Top", UIKit.White, Pal.Top); topRt = top.rectTransform;
            topRt.anchorMin = new Vector2(0, 1); topRt.anchorMax = new Vector2(1, 1); topRt.pivot = new Vector2(.5f, 1); topRt.sizeDelta = new Vector2(0, 64); topRt.anchoredPosition = Vector2.zero;
            var tl = UIKit.Img(topRt, "Line", UIKit.White, Pal.Line); tl.rectTransform.anchorMin = Vector2.zero; tl.rectTransform.anchorMax = new Vector2(1, 0); tl.rectTransform.sizeDelta = new Vector2(0, 1);
            var title = UIKit.Txt(topRt, "深海ランタン", 28, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(title.rectTransform, 24, 0, 0, 0); title.rectTransform.anchorMax = new Vector2(0, 1); title.rectTransform.sizeDelta = new Vector2(260, 0);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tg = title.gameObject.AddComponent<Shadow>(); tg.effectColor = Pal.A(Pal.Glow, .5f); tg.effectDistance = new Vector2(0, 0);
            zoneTx = UIKit.Txt(topRt, "表層 · 0 m", 19, Pal.Mut, TextAnchor.MiddleLeft);
            UIKit.Stretch(zoneTx.rectTransform, 240, 0, 160, 0); zoneTx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tools = UIKit.HList(topRt, "Tools", 10); var trt = (RectTransform)tools.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(1, .5f); trt.pivot = new Vector2(1, .5f); trt.anchoredPosition = new Vector2(-16, 0); trt.sizeDelta = new Vector2(120, 48);
            tools.childControlWidth = false; tools.childControlHeight = false;
            var hb = UIKit.Btn(tools.transform, "？", 24, ShowHelp, null, 46); ((RectTransform)hb.transform).sizeDelta = new Vector2(48, 46);
            var sb = UIKit.Btn(tools.transform, "♪", 24, ToggleSound, out sndTx, null, 46); ((RectTransform)sb.transform).sizeDelta = new Vector2(48, 46);

            // main area
            mainRt = UIKit.Stretch(UIKit.RT("Main", canvasRt), 0, 0, 0, 64);
            var sceneImg = UIKit.Img(mainRt, "Scene", UIKit.White, Pal.Bg); sceneRt = sceneImg.rectTransform; sceneRt.pivot = new Vector2(0, 1);
            sceneImg.gameObject.AddComponent<RectMask2D>();
            mainUiRt = UIKit.Stretch(UIKit.RT("MainUI", overlayRt), 0, 0, 0, 64);
            var pimg = UIKit.Img(mainUiRt, "Panel", UIKit.White, Pal.Panel); panelRt = pimg.rectTransform;
            var pl = UIKit.Img(panelRt, "Edge", UIKit.White, Pal.Line); pl.rectTransform.anchorMin = Vector2.zero; pl.rectTransform.anchorMax = new Vector2(0, 1); pl.rectTransform.sizeDelta = new Vector2(1, 0); pl.rectTransform.pivot = new Vector2(0, .5f);
            ApplyLayout(true);

            scene = sceneRt.gameObject.AddComponent<SeaScene>();
            scene.gc = this; scene.root = sceneRt; scene.Build();
            BuildHud();
            BuildPanel();

            // toasts, modal, flash
            toastRoot = UIKit.RT("Toasts", overlayRt);
            toastRoot.anchorMin = toastRoot.anchorMax = new Vector2(1, 1); toastRoot.pivot = new Vector2(1, 1); toastRoot.anchoredPosition = new Vector2(-24, -78); toastRoot.sizeDelta = new Vector2(480, 600);
            var tv = toastRoot.gameObject.AddComponent<VerticalLayoutGroup>(); tv.spacing = 10; tv.childControlWidth = true; tv.childControlHeight = true; tv.childForceExpandHeight = false; tv.childAlignment = TextAnchor.UpperRight;
            BuildModal();
            flashImg = UIKit.Img(overlayRt, "Flash", UIKit.White, new Color(.75f, .94f, 1f, 0)); UIKit.Stretch(flashImg.rectTransform); flashImg.gameObject.SetActive(false);
            BuildDopa();
        }

        bool lastPortrait; bool layoutInit;
        void ApplyLayout(bool force)
        {
            bool portrait = Screen.width < Screen.height;
            if (!force && layoutInit && portrait == lastPortrait) return;
            layoutInit = true; lastPortrait = portrait;
            if (portrait)
            {
                sceneRt.anchorMin = new Vector2(0, .56f); sceneRt.anchorMax = new Vector2(1, 1);
                panelRt.anchorMin = new Vector2(0, 0); panelRt.anchorMax = new Vector2(1, .56f);
            }
            else
            {
                sceneRt.anchorMin = new Vector2(0, 0); sceneRt.anchorMax = new Vector2(.545f, 1);
                panelRt.anchorMin = new Vector2(.545f, 0); panelRt.anchorMax = new Vector2(1, 1);
            }
            sceneRt.offsetMin = sceneRt.offsetMax = Vector2.zero; panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;
        }

        void BuildHud()
        {
            var hud = UIKit.RT("Hud", sceneRt); hud.anchorMin = new Vector2(0, 1); hud.anchorMax = new Vector2(1, 1); hud.pivot = new Vector2(.5f, 1); hud.sizeDelta = new Vector2(0, 160); hud.anchoredPosition = new Vector2(0, -14);
            luxTx = UIKit.Txt(hud, "0", 60, Pal.Ink, TextAnchor.UpperCenter, FontStyle.Bold); UIKit.Stretch(luxTx.rectTransform); luxTx.rectTransform.sizeDelta = new Vector2(0, 0);
            luxTx.rectTransform.anchorMin = new Vector2(0, 1); luxTx.rectTransform.anchorMax = new Vector2(1, 1); luxTx.rectTransform.pivot = new Vector2(.5f, 1); luxTx.rectTransform.sizeDelta = new Vector2(0, 76); luxTx.rectTransform.anchoredPosition = Vector2.zero;
            var sh = luxTx.gameObject.AddComponent<Shadow>(); sh.effectColor = Pal.A(Pal.Glow, .45f); sh.effectDistance = new Vector2(0, -2);
            lpsTx = UIKit.Txt(hud, "毎秒 0", 22, Pal.Glow, TextAnchor.UpperCenter); var lr = lpsTx.rectTransform;
            lr.anchorMin = new Vector2(0, 1); lr.anchorMax = new Vector2(1, 1); lr.pivot = new Vector2(.5f, 1); lr.sizeDelta = new Vector2(0, 30); lr.anchoredPosition = new Vector2(0, -78);
            buffTx = UIKit.Txt(hud, "", 18, Pal.Ink, TextAnchor.UpperCenter, FontStyle.Bold); var br = buffTx.rectTransform;
            br.anchorMin = new Vector2(0, 1); br.anchorMax = new Vector2(1, 1); br.pivot = new Vector2(.5f, 1); br.sizeDelta = new Vector2(-40, 30); br.anchoredPosition = new Vector2(0, -112);

            hintTx = UIKit.Txt(sceneRt, "ランタンに触れて、光を集めよう", 20, Pal.Hex("#bfe9f0"), TextAnchor.MiddleCenter);
            var hr = hintTx.rectTransform; hr.anchorMin = new Vector2(0, .5f); hr.anchorMax = new Vector2(1, .5f); hr.sizeDelta = new Vector2(-40, 30); hr.anchoredPosition = new Vector2(0, -0.27f * 600);
            hintCg = hintTx.gameObject.AddComponent<CanvasGroup>(); hintCg.blocksRaycasts = false;

            var intro = UIKit.RT("Intro", sceneRt); intro.anchorMin = new Vector2(0, 1); intro.anchorMax = new Vector2(1, 1); intro.pivot = new Vector2(.5f, 1); intro.sizeDelta = new Vector2(0, 140); intro.anchoredPosition = new Vector2(0, -150);
            introCg = intro.gameObject.AddComponent<CanvasGroup>(); introCg.alpha = 0; introCg.blocksRaycasts = false;
            introTitle = UIKit.Txt(intro, "深 海 ラ ン タ ン", 44, Pal.Hex("#e9fbff"), TextAnchor.UpperCenter, FontStyle.Bold); UIKit.Stretch(introTitle.rectTransform);
            var ish = introTitle.gameObject.AddComponent<Shadow>(); ish.effectColor = Pal.A(Pal.Glow, .7f); ish.effectDistance = new Vector2(0, 0);
            introSub = UIKit.Txt(intro, "光の届かない海の底で、ひとつのランタンが目をさました。", 18, Pal.Hex("#bfe9f0"), TextAnchor.UpperCenter); UIKit.Stretch(introSub.rectTransform, 20, 0, 20, 64);

            tickerTx = UIKit.Txt(sceneRt, "", 17, Pal.Hex("#bfe4de"), TextAnchor.MiddleCenter);
            var kr = tickerTx.rectTransform; kr.anchorMin = new Vector2(.04f, 0); kr.anchorMax = new Vector2(.96f, 0); kr.pivot = new Vector2(.5f, 0); kr.sizeDelta = new Vector2(0, 28); kr.anchoredPosition = new Vector2(0, 62);
            tickerCg = tickerTx.gameObject.AddComponent<CanvasGroup>(); tickerCg.alpha = 0; tickerCg.blocksRaycasts = false;
            var ksh = tickerTx.gameObject.AddComponent<Shadow>(); ksh.effectColor = new Color(0, 0, 0, .8f);

            var goal = UIKit.RT("Goal", sceneRt); goal.anchorMin = new Vector2(.15f, 0); goal.anchorMax = new Vector2(.85f, 0); goal.pivot = new Vector2(.5f, 0); goal.sizeDelta = new Vector2(0, 40); goal.anchoredPosition = new Vector2(0, 14);
            goalTx = UIKit.Txt(goal, "", 16, Pal.Mut, TextAnchor.UpperCenter); UIKit.Stretch(goalTx.rectTransform, 0, 12, 0, 0);
            var gb = UIKit.Img(goal, "Bar", UIKit.Round8, Pal.A(Color.white, .1f)); var gbr = gb.rectTransform; gbr.anchorMin = Vector2.zero; gbr.anchorMax = new Vector2(1, 0); gbr.pivot = new Vector2(.5f, 0); gbr.sizeDelta = new Vector2(0, 6);
            var gf = UIKit.Img(gb.transform, "Fill", UIKit.Round8, Pal.Glow); goalFill = gf.rectTransform; goalFill.anchorMin = Vector2.zero; goalFill.anchorMax = new Vector2(0, 1); goalFill.offsetMin = goalFill.offsetMax = Vector2.zero;
        }

        IEnumerator ShowIntro()
        {
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { introCg.alpha = t / 1.6f; yield return null; }
            introCg.alpha = 1;
            yield return new WaitForSecondsRealtime(4.9f);
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { introCg.alpha = 1 - t / 1.6f; yield return null; }
            introCg.alpha = 0;
        }

        // ---------- small builders ----------
        Text H2(Transform p, string s) { return UIKit.Txt(p, s, 28, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold); }
        Text H3(Transform p, string s) { var t = UIKit.Txt(p, s, 21, Pal.Glow, TextAnchor.UpperLeft, FontStyle.Bold); return t; }
        Text Para(Transform p, string s, int size = 18) { return UIKit.Txt(p, s, size, Pal.Ink); }
        Text SmallT(Transform p, string s) { return UIKit.Txt(p, s, 16, Pal.Mut); }
        static string Big(string s) { return "<size=34><b>" + C(s, Pal.GoldHex) + "</b></size>"; }
        static string Small(string s) { return "<size=16>" + C(s, Pal.MutHex) + "</size>"; }

        VerticalLayoutGroup Box(Transform p, Color bg, int pad = 16, float spacing = 8)
        {
            var im = UIKit.Img(p, "Box", UIKit.Round8, bg); UIKit.Outline(im.gameObject, Pal.Line);
            var v = im.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(pad, pad, pad, pad); v.spacing = spacing;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }
        HorizontalLayoutGroup Row(Transform p, float spacing = 10)
        {
            var h = UIKit.HList(p, "Row", spacing); return h;
        }
        Button SmallBtn(Transform p, string label, Action fn, out Text tx, bool primary = false, int size = 18)
        {
            var b = UIKit.Btn(p, label, size, fn, out tx, primary ? Pal.Hex("#0e5a5e") : (Color?)null, 44);
            if (primary) tx.color = Pal.Hex("#eafffb");
            return b;
        }
        Button SmallBtn(Transform p, string label, Action fn, bool primary = false, int size = 18) { Text t; return SmallBtn(p, label, fn, out t, primary, size); }
        static void SetPrimary(Button b, bool on)
        {
            var im = b.GetComponent<Image>(); im.color = on ? Pal.Hex("#0e5a5e") : Pal.Panel2;
        }
        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); c.transform.SetParent(null, false); Destroy(c); }
        }
        RectTransform MakeIcon(Transform p, int i, float size)
        {
            var fr = UIKit.Img(p, "Icon", iconFrame, Color.white); fr.preserveAspect = true;
            UIKit.LE(fr, size, size, size, size, 0, 0);
            var a = scene.IconArt(i);
            var im = UIKit.Img(fr.transform, "Art", a.sprite, Color.white);
            var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.pivot = new Vector2(.5f, .5f);
            float k = size * .7f / Mathf.Max(a.sizeUnits.x, a.sizeUnits.y);
            rt.sizeDelta = a.sizeUnits * k; rt.anchoredPosition = Vector2.zero;
            return fr.rectTransform;
        }
        Text GlyphIcon(Transform p, string g, float size)
        {
            var fr = UIKit.Img(p, "Icon", iconFrame, Color.white); UIKit.LE(fr, size, size, size, size, 0, 0);
            var t = UIKit.Txt(fr.transform, g, (int)(size * .42f), Pal.Gold, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(t.rectTransform);
            return t;
        }
        // 一覧の1行（タイトル・説明・右側の要素）
        Transform ListItem(Transform p, string title, string desc, string state, out Transform right)
        {
            Color bg = state == "got" ? Pal.A(Pal.Glow, .06f) : state == "lock" ? Pal.A(Color.white, .015f) : state == "act" ? Pal.A(Pal.Gold, .07f) : state == "gl" ? Pal.A(Pal.Hex("#c8a6ff"), .07f) : Pal.A(Color.white, .03f);
            var im = UIKit.Img(p, "Item", UIKit.Round8, bg); UIKit.Outline(im.gameObject, state == "act" ? Pal.A(Pal.Gold, .5f) : state == "gl" ? Pal.A(Pal.Hex("#c8a6ff"), .45f) : Pal.Line);
            var h = im.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(16, 14, 12, 12); h.spacing = 12;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false; h.childAlignment = TextAnchor.MiddleLeft;
            var v = UIKit.VList(im.transform, "Text", 3); UIKit.LE(v, -1, -1, -1, -1, 1, -1);
            var t1 = UIKit.Txt(v.transform, title, 19, state == "lock" ? Pal.Mut : Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!string.IsNullOrEmpty(desc)) UIKit.Txt(v.transform, desc, 16, state == "lock" ? Pal.A(Pal.Mut, .8f) : Pal.Hex("#cfe6e2"));
            right = im.transform;
            return v.transform;
        }

        // ================= panel =================
        void BuildPanel()
        {
            var tabs = UIKit.RT("Tabs", panelRt); tabs.anchorMin = new Vector2(0, 1); tabs.anchorMax = new Vector2(1, 1); tabs.pivot = new Vector2(.5f, 1); tabs.sizeDelta = new Vector2(0, 62); tabs.anchoredPosition = Vector2.zero;
            var th = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); th.childControlWidth = true; th.childControlHeight = true; th.childForceExpandWidth = true; th.childForceExpandHeight = true; th.padding = new RectOffset(8, 8, 6, 0); th.spacing = 4;
            for (int k = 0; k < TABS.Length; k++)
            {
                string id = TABS[k];
                var im = UIKit.Img(tabs, "Tab-" + id, UIKit.Round8, new Color(0, 0, 0, 0), true);
                var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(() => SetTab(id));
                var t = UIKit.Txt(im.transform, TABN[k], 20, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(t.rectTransform);
                var line = UIKit.Img(im.transform, "Line", UIKit.White, Pal.Glow); var lrt = line.rectTransform; lrt.anchorMin = new Vector2(.15f, 0); lrt.anchorMax = new Vector2(.85f, 0); lrt.pivot = new Vector2(.5f, 0); lrt.sizeDelta = new Vector2(0, 3);
                tabBg[id] = im; tabLine[id] = line;
                if (id == "up" || id == "abyss" || id == "ach")
                {
                    var bd = UIKit.Img(im.transform, "Badge", UIKit.Circle, Pal.Coral); var brt = bd.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(.5f, .5f); brt.sizeDelta = new Vector2(24, 24); brt.anchoredPosition = new Vector2(34, 12);
                    var bt = UIKit.Txt(bd.transform, "", 14, Pal.Hex("#2a0b06"), TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(bt.rectTransform); bt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    bd.gameObject.SetActive(false); badge[id] = bt; badgeBg[id] = bd;
                }
            }
            var tl = UIKit.Img(panelRt, "TabLine", UIKit.White, Pal.Line); var tlr = tl.rectTransform; tlr.anchorMin = new Vector2(0, 1); tlr.anchorMax = new Vector2(1, 1); tlr.pivot = new Vector2(.5f, 1); tlr.sizeDelta = new Vector2(0, 1); tlr.anchoredPosition = new Vector2(0, -62);
            var body = UIKit.Stretch(UIKit.RT("Body", panelRt), 0, 0, 0, 63);
            foreach (var id in TABS)
            {
                ScrollRect sr; var v = UIKit.Scroll(body, "Pane-" + id, out sr);
                pane[id] = sr.gameObject; paneScroll[id] = sr;
                switch (id)
                {
                    case "life": BuildLife(v.transform); break;
                    case "up": BuildUp(v.transform); break;
                    case "abyss": BuildAbyss(v.transform); break;
                    case "ach": BuildAch(v.transform); break;
                    case "stat": BuildStat(v.transform); break;
                    case "set": BuildSet(v.transform); break;
                }
            }
        }

        // ---------- life ----------
        GameObject reqBox; Text reqT, reqP; RectTransform reqFill;
        readonly Dictionary<string, Button> segBtn = new Dictionary<string, Button>();
        class PRow { public GameObject go; public Image bg; public Text name, desc, cost, each, own; public RectTransform prog; public GameObject best; public Image icon; public RectTransform iconRt; public Image[] iconImgs; public int iconState = -1; }
        readonly PRow[] prow = new PRow[12];

        void BuildLife(Transform p)
        {
            var rb = Box(p, Pal.A(Pal.Glow, .06f), 14, 6); reqBox = rb.gameObject; ((Image)rb.GetComponent<Image>()).GetComponent<UnityEngine.UI.Outline>().effectColor = Pal.A(Pal.Glow, .35f);
            var rh = Row(rb.transform, 10);
            UIKit.LE(UIKit.Txt(rh.transform, "依頼", 16, Pal.Glow, TextAnchor.MiddleLeft, FontStyle.Bold), 44, -1, 44);
            reqT = UIKit.Txt(rh.transform, "", 18, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold); UIKit.LE(reqT, -1, -1, -1, -1, 1);
            var skip = UIKit.Btn(rh.transform, "見送る", 15, SkipReq, new Color(0, 0, 0, 0), 32); skip.GetComponentInChildren<Text>().color = Pal.Mut;
            UIKit.LE(skip, 80, 32, 80, 32);
            UIKit.Bar(rb.transform, 6, Pal.A(Color.white, .1f), Pal.Glow, out reqFill);
            reqP = SmallT(rb.transform, "");
            reqBox.SetActive(false);

            var seg = Row(p, 8);
            UIKit.LE(UIKit.Txt(seg.transform, "まとめ買い", 16, Pal.Mut, TextAnchor.MiddleLeft), 100, 40, 100);
            foreach (var a in new[] { "1", "10", "100", "max" })
            {
                string aa = a;
                var b = UIKit.Btn(seg.transform, a == "max" ? "最大" : "×" + a, 17, () => { S.set.amt = aa; SyncSeg(); }, null, 40);
                UIKit.LE(b, 80, 40, 80, 40); segBtn[a] = b;
            }

            for (int i = 0; i < 12; i++)
            {
                int ii = i; var r = new PRow();
                var im = UIKit.Img(p, "Producer" + i, UIKit.Round8, Pal.A(Color.white, .03f), true); r.bg = im; r.go = im.gameObject;
                UIKit.Outline(im.gameObject, Pal.Line); UIKit.LE(im, -1, 98, -1, 98);
                var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.ColorTint;
                b.onClick.AddListener(() => ClickProducer(ii));
                var holder = UIKit.RT("IconHolder", im.transform); holder.anchorMin = holder.anchorMax = new Vector2(0, .5f); holder.pivot = new Vector2(0, .5f); holder.anchoredPosition = new Vector2(14, 0); holder.sizeDelta = new Vector2(64, 64);
                var ic = MakeIcon(holder, i, 64); ic.anchorMin = Vector2.zero; ic.anchorMax = Vector2.one; ic.offsetMin = ic.offsetMax = Vector2.zero; r.iconRt = ic; r.icon = ic.GetComponent<Image>(); r.iconImgs = ic.GetComponentsInChildren<Image>(true);
                r.name = UIKit.Txt(im.transform, "", 20, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold); Place(r.name.rectTransform, 92, 10, 110, 28);
                r.desc = UIKit.Txt(im.transform, "", 15, Pal.Mut, TextAnchor.UpperLeft); Place(r.desc.rectTransform, 92, 38, 110, 22); r.desc.horizontalOverflow = HorizontalWrapMode.Wrap; r.desc.verticalOverflow = VerticalWrapMode.Truncate;
                r.cost = UIKit.Txt(im.transform, "", 17, Pal.Gold, TextAnchor.UpperLeft, FontStyle.Bold); Place(r.cost.rectTransform, 92, 64, 110, 24); r.cost.horizontalOverflow = HorizontalWrapMode.Overflow;
                r.each = UIKit.Txt(im.transform, "", 15, Pal.Mut, TextAnchor.UpperRight); Place(r.each.rectTransform, 92, 66, 110, 24); r.each.horizontalOverflow = HorizontalWrapMode.Overflow;
                r.own = UIKit.Txt(im.transform, "0", 34, Pal.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
                var ort = r.own.rectTransform; ort.anchorMin = new Vector2(1, 0); ort.anchorMax = new Vector2(1, 1); ort.pivot = new Vector2(1, .5f); ort.sizeDelta = new Vector2(100, 0); ort.anchoredPosition = new Vector2(-16, 0); r.own.horizontalOverflow = HorizontalWrapMode.Overflow;
                var pg = UIKit.Img(im.transform, "Prog", UIKit.White, Pal.A(Pal.Glow, .45f)); r.prog = pg.rectTransform; r.prog.anchorMin = Vector2.zero; r.prog.anchorMax = new Vector2(0, 0); r.prog.pivot = new Vector2(0, 0); r.prog.sizeDelta = new Vector2(0, 3); r.prog.anchoredPosition = Vector2.zero;
                var bt = UIKit.Img(im.transform, "Best", UIKit.Round8, Pal.Hex("#0e4a52")); var btr = bt.rectTransform; btr.anchorMin = btr.anchorMax = new Vector2(1, 1); btr.pivot = new Vector2(1, .5f); btr.sizeDelta = new Vector2(110, 24); btr.anchoredPosition = new Vector2(-12, 0);
                UIKit.Outline(bt.gameObject, Pal.A(Pal.Glow, .5f));
                var btt = UIKit.Txt(bt.transform, "効率がいい", 14, Pal.Glow, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(btt.rectTransform);
                r.best = bt.gameObject; r.best.SetActive(false);
                r.go.SetActive(false);
                prow[i] = r;
            }
        }
        /// <summary>アイコンを影絵（まだ見ぬ生き物）か元の色にする。変わったときだけ塗り直す</summary>
        static void SetIconLit(PRow r, bool lit)
        {
            int st = lit ? 1 : 0; if (r.iconState == st) return; r.iconState = st;
            var c = lit ? Color.white : new Color(.05f, .05f, .05f, 1);
            foreach (var im in r.iconImgs) im.color = c;
        }
        static void Place(RectTransform rt, float left, float top, float right, float h)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(left, -top - h); rt.offsetMax = new Vector2(-right, -top);
        }

        bool Unlocked(int i) { return i == 0 || S.own[i] > 0 || S.own[i - 1] > 0 || S.seenP >= i; }
        long AmtOf(int i)
        {
            string a = string.IsNullOrEmpty(S.set.amt) ? "1" : S.set.amt;
            if (a == "max") return Math.Max(1, GameCore.MaxP(S, D, i));
            long n; if (!long.TryParse(a, out n) || n < 1) n = 1;
            // 上限なしのとき D.cap は +∞。∞ を long にキャストすると Unity(Mono/IL2CPP) では
            // long.MinValue になり k が負 → BuyP が常に失敗していたので、double のまま比べる。
            double left = Math.Max(1, D.cap - S.own[i]);
            return left < n ? (long)left : n;
        }
        void SyncSeg()
        {
            string cur = string.IsNullOrEmpty(S.set.amt) ? "1" : S.set.amt;
            foreach (var kv in segBtn) { SetPrimary(kv.Value, kv.Key == cur); }
        }
        void ClickProducer(int i)
        {
            if (!Unlocked(i)) { sfx.No(); return; }
            long k = AmtOf(i);
            if (GameCore.BuyP(S, D, i, k)) { D = GameCore.Recalc(S); sfx.Buy(); scene.Burst(scene.LX, scene.LY, Pal.Hex(P[i].col), 12); }
            else sfx.No();
        }
        string WaitTxt(double c)
        {
            double l = GameCore.LpsNow(S, D, now); if (!(l > 0)) return "";
            double s = (c - S.lux) / l;
            if (s <= 0 || s > 86400 * 3) return "";
            return " · あと" + (s < 60 ? Math.Ceiling(s) + "秒" : s < 3600 ? Math.Ceiling(s / 60) + "分" : (s / 3600).ToString("F1") + "時間");
        }
        string ReqText(Request r)
        {
            if (r.k == "own") return P[r.i].n + "を " + G(r.goal) + " " + P[r.i].u + "にする";
            if (r.k == "click") return "ランタンに " + G(r.goal) + " 回触れる";
            if (r.k == "fish") return "幻の光魚を 1 匹つかまえる";
            if (r.k == "lux") return "光を " + Fc(r.goal) + " 集める";
            return "強化を " + G(r.goal) + " つ買う";
        }
        void UpdReq()
        {
            bool show = GameCore.ReqOpen(S) && S.req != null;
            if (reqBox.activeSelf != show) reqBox.SetActive(show);
            if (!show) return;
            var r = S.req; double pr = GameCore.ReqProg(S, r), cur = GameCore.ReqCur(S, r);
            reqT.text = ReqText(r);
            UIKit.SetBar(reqFill, (float)pr);
            reqP.text = (r.k == "lux" ? F(Math.Max(0, cur)) + " / " + Fc(r.goal) : G(Math.Max(0, cur)) + " / " + G(r.goal)) + " · お礼：光 " + F(Math.Max(50, D.lps * GameData.REQ_PAY)) + "（いまの2分ぶん）";
        }
        void ReqTick()
        {
            if (!GameCore.ReqOpen(S)) return;
            if (S.req == null && now >= S.reqNext)
            {
                S.req = GameCore.NewReq(S, D, now, Rnd);
                Toast("新しい依頼", ReqText(S.req), "");
            }
            else if (S.req != null && GameCore.ReqProg(S, S.req) >= 1)
            {
                double g = GameCore.ReqPay(S, D); S.req = null; S.reqNext = now + GameData.REQ_GAP;
                sfx.Up(); scene.Burst(scene.LX, scene.LY, Pal.Hex("#9ff7e8"), 30, 1.3f); scene.PopText(scene.LX, scene.LY - 60, "+" + F(g), true);
                Toast("依頼を果たした", "光 +" + F(g) + " を受け取った", "gold");
            }
        }
        void SkipReq()
        {
            if (S.req == null) return;
            S.req = null; S.reqNext = now + 60000; UpdReq();
            Toast("依頼を見送った", "1分後に別の依頼が届きます", "");
        }
        void UpdProducers()
        {
            bool shownMys = false; int best = -1; double bs = double.PositiveInfinity;
            for (int i = 0; i < 12; i++)
            {
                if (!Unlocked(i) || GameCore.Capped(S, D, i) || !(D.each[i] > 0)) continue;
                double sc = GameCore.CostP(S, D, i, 1) / D.each[i]; if (sc < bs) { bs = sc; best = i; }
            }
            for (int i = 0; i < 12; i++)
            {
                var r = prow[i]; var p = P[i]; bool un = Unlocked(i);
                if (!un && !shownMys && Unlocked(i - 1))
                {
                    shownMys = true; if (!r.go.activeSelf) r.go.SetActive(true);
                    double c1 = GameCore.CostP(S, D, i, 1);
                    r.name.text = "？？？"; r.desc.text = "まだ見ぬ深海の生き物";
                    r.cost.text = C(F(c1), S.lux < c1 ? Pal.BadHex : Pal.GoldHex); r.each.text = ""; r.own.text = "";
                    SetIconLit(r, false);
                    r.bg.color = Pal.A(Color.white, .015f); r.best.SetActive(false); r.prog.anchorMax = new Vector2(0, 0);
                    if (S.lux >= c1) { S.seenP = Math.Max(S.seenP, i); Toast("新しい生き物", p.n + "が姿を見せた", ""); }
                    continue;
                }
                if (r.go.activeSelf != un) r.go.SetActive(un);
                if (!un) continue;
                SetIconLit(r, true);
                long k = AmtOf(i); double c = GameCore.CostP(S, D, i, k); bool cap = GameCore.Capped(S, D, i), ok = S.lux >= c && !cap;
                r.bg.color = ok ? Pal.A(Pal.Glow, .07f) : Pal.A(Color.white, .025f);
                r.name.text = p.n; r.desc.text = p.d;
                bool isBest = i == best && D.total >= 3; if (r.best.activeSelf != isBest) r.best.SetActive(isBest);
                string ct = cap ? "試練の上限" : (k > 1 ? k + p.u + " " : "") + F(c) + (ok ? "" : WaitTxt(c));
                r.cost.text = C(ct, ok ? Pal.GoldHex : Pal.BadHex);
                float pp = cap || ok ? 0 : Mathf.Clamp01((float)(S.lux / c));
                r.prog.anchorMax = new Vector2(pp, 0);
                double share = D.lps > 0 ? D.contrib[i] / D.lps * 100 : 0;
                r.each.text = "1" + p.u + " +" + F(D.each[i], true) + "/秒" + (S.own[i] > 0 ? " · 全体の" + (share < 1 ? share.ToString("F1") : Math.Round(share).ToString()) + "%" : "");
                r.own.text = S.own[i].ToString();
            }
        }

        // ---------- upgrades ----------
        Transform ulist, soonList; Text soonH, doneS, udoneTx; Button buyAllBtn; bool doneOpen;
        string upSig = "";
        class UCard { public Upgrade u; public Image bg; public Text cost; }
        readonly List<UCard> ucards = new List<UCard>();

        void BuildUp(Transform p)
        {
            var row = Row(p, 10);
            var h = H2(row.transform, "強化"); UIKit.LE(h, -1, -1, -1, -1, 1);
            buyAllBtn = SmallBtn(row.transform, "買えるものをすべて買う", () => BuyAllUps(false));
            ulist = UIKit.VList(p, "UList", 10).transform;
            soonH = H3(p, "もうすぐ解放");
            soonList = UIKit.VList(p, "Soon", 6).transform;
            var db = UIKit.Btn(p, "購入済み", 17, () => { doneOpen = !doneOpen; upSig = ""; }, out doneS, new Color(0, 0, 0, 0), 40);
            doneS.alignment = TextAnchor.MiddleLeft; doneS.color = Pal.Mut;
            udoneTx = UIKit.Txt(p, "", 16, Pal.Hex("#cfe6e2"));
        }
        string UIconGlyph(Upgrade u)
        {
            switch (u.k) { case "click": return "指"; case "global": return "群"; case "syn": return "縁"; case "ach": return "記"; case "gold": return "魚"; default: return "光"; }
        }
        void UpdUpgrades(bool force)
        {
            var av = GameCore.AvailU(S).OrderBy(u => u.c).ToList();
            string sig = string.Join(",", av.Select(u => u.id)) + "|" + S.ups.Count + "|" + S.set.fmt + "|" + D.upM + "|" + doneOpen;
            if (sig != upSig || force)
            {
                upSig = sig; Clear(ulist); ucards.Clear();
                if (S.ch == "k4") SmallT(ulist, "試練「強化なき海」のあいだは、強化を買えません。");
                else if (av.Count == 0) SmallT(ulist, "いま買える強化はありません。生物を増やすと新しい強化が現れます。");
                else foreach (var u in av)
                    {
                        var uu = u;
                        var im = UIKit.Img(ulist, "Up-" + u.id, UIKit.Round8, Pal.A(Color.white, .03f), true); UIKit.Outline(im.gameObject, Pal.Line);
                        var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(() => ClickUpgrade(uu.id));
                        var hl = im.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset(12, 14, 10, 10); hl.spacing = 12; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false; hl.childAlignment = TextAnchor.MiddleLeft;
                        if (u.k == "prod" && u.ic >= 0) MakeIcon(im.transform, u.ic, 52); else GlyphIcon(im.transform, UIconGlyph(u), 52);
                        var v = UIKit.VList(im.transform, "T", 2); UIKit.LE(v, -1, -1, -1, -1, 1);
                        UIKit.Txt(v.transform, u.n, 18, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                        UIKit.Txt(v.transform, GameCore.UDesc(u, (x, d) => F(x, d)), 15, Pal.Hex("#cfe6e2"));
                        var ct = UIKit.Txt(v.transform, "", 16, Pal.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
                        ucards.Add(new UCard { u = u, bg = im, cost = ct });
                    }
                Clear(soonList);
                var soon = GameData.U.Where(u => !S.ups.Contains(u.id) && !u.need(S) && !string.IsNullOrEmpty(u.hint)).OrderBy(u => u.c).Take(4).ToList();
                foreach (var u in soon) UIKit.Txt(soonList, B(u.n) + "  " + C(u.hint + "で解放", Pal.MutHex), 16, Pal.Ink);
                soonH.gameObject.SetActive(soon.Count > 0);
                var bought = GameData.U.Where(u => S.ups.Contains(u.id)).ToList();
                doneS.text = (doneOpen ? "▼ " : "▶ ") + "購入済み " + bought.Count + "個";
                udoneTx.text = doneOpen ? string.Join("・", bought.Select(u => u.n)) : "";
                udoneTx.gameObject.SetActive(doneOpen && bought.Count > 0);
            }
            int n = 0;
            foreach (var c in ucards)
            {
                double cu = GameCore.CostU(S, D, c.u); bool ok = S.lux >= cu; if (ok) n++;
                c.bg.color = ok ? Pal.A(Pal.Glow, .07f) : Pal.A(Color.white, .025f);
                c.cost.text = C(F(cu) + (ok ? "" : WaitTxt(cu)), ok ? Pal.GoldHex : Pal.BadHex);
            }
            buyAllBtn.interactable = n > 0;
            SetBadge("up", n > 0 ? n.ToString() : null);
        }
        void ClickUpgrade(string id)
        {
            if (GameCore.BuyU(S, D, id)) { D = GameCore.Recalc(S); sfx.Up(); scene.Burst(scene.LX, scene.LY, Pal.Gold, 20); scene.GoldRing(); UpdUpgrades(true); }
            else sfx.No();
        }
        int BuyAllUps(bool silent)
        {
            int n = 0;
            for (int g = 0; g < 200; g++)
            {
                var av = GameCore.AvailU(S).Where(u => GameCore.CostU(S, D, u) <= S.lux).OrderBy(u => u.c).ToList();
                if (av.Count == 0) break;
                if (GameCore.BuyU(S, D, av[0].id)) { n++; D = GameCore.Recalc(S); } else break;
            }
            if (n > 0) { if (!silent) { sfx.Up(); scene.Burst(scene.LX, scene.LY, Pal.Gold, 30); scene.GoldRing(); } UpdUpgrades(true); }
            return n;
        }

        // ---------- abyss ----------
        Text pGain, pHave, pBonus, pNext, pTip, sGain, sHave, sBonus, sNext, kAvail, chInfo, tAvail;
        RectTransform pBar; Button diveBtn, retBtn; GameObject retSec, trialSec; Transform kList, chList, treeList, autos;
        string treeSig = "", kSig = "", chSig = ""; RectTransform chBarFill;

        Text NumRow(Transform p, string label)
        {
            var r = Row(p, 10);
            var l = UIKit.Txt(r.transform, label, 16, Pal.Mut, TextAnchor.MiddleLeft); UIKit.LE(l, -1, -1, -1, -1, 1);
            var v = UIKit.Txt(r.transform, "", 20, Pal.Ink, TextAnchor.MiddleRight, FontStyle.Bold); v.horizontalOverflow = HorizontalWrapMode.Overflow; UIKit.LE(v, 160, -1, 160);
            return v;
        }
        void BuildAbyss(Transform p)
        {
            BuildRelicSection(p);
            var box = Box(p, Pal.Hex("#06283a"), 20, 10);
            H2(box.transform, "潜航");
            Para(box.transform, "生物と強化を手放して、もっと深く潜り直す。真珠・実績・深淵の記憶は残る。真珠1粒ごとに光が増える。", 17);
            pGain = NumRow(box.transform, "いま潜ると"); pHave = NumRow(box.transform, "使える真珠 / 累計"); pBonus = NumRow(box.transform, "真珠の効果");
            UIKit.Bar(box.transform, 8, Pal.A(Color.white, .1f), Pal.Pearl, out pBar);
            pNext = SmallT(box.transform, "");
            diveBtn = SmallBtn(box.transform, "潜航する", ConfirmDive, true, 22); UIKit.LE(diveBtn, -1, 56, -1, 56);
            pTip = SmallT(box.transform, "");

            var ret = UIKit.VList(p, "Ret", 10); retSec = ret.gameObject;
            var rbox = Box(ret.transform, Pal.Hex("#151a40"), 20, 10); rbox.GetComponent<UnityEngine.UI.Outline>().effectColor = Pal.A(Pal.Hex("#c8b4ff"), .35f);
            H2(rbox.transform, "還流");
            Para(rbox.transform, "海溝の底に満ちた光を、海ごと水面へ還す。深度・真珠・深淵の記憶も手放すが、星砂が手に入る。星砂1粒ごとに光 +10%、真珠 +5%。実績・試練・図鑑・星座は残る。", 17);
            sGain = NumRow(rbox.transform, "いま還流すると"); sHave = NumRow(rbox.transform, "使える星砂 / 累計"); sBonus = NumRow(rbox.transform, "星砂の効果");
            sNext = SmallT(rbox.transform, "");
            retBtn = SmallBtn(rbox.transform, "還流する", ConfirmReturn, true, 22); UIKit.LE(retBtn, -1, 56, -1, 56);
            var kh = Row(ret.transform, 8); H3(kh.transform, "星座"); kAvail = SmallT(kh.transform, "");
            SmallT(ret.transform, "星砂で星座を結ぶと、還流のあとも続く力になる。好きな順に選べる。");
            kList = UIKit.VList(ret.transform, "KList", 8).transform;
            retSec.SetActive(false);

            autos = UIKit.VList(p, "Autos", 6).transform;

            var tr = UIKit.VList(p, "Trials", 10); trialSec = tr.gameObject;
            var chh = Row(tr.transform, 8); H3(chh.transform, "試練"); chInfo = SmallT(chh.transform, "");
            SmallT(tr.transform, "制限のある潜航で目標の光を集めると、ずっと続く報酬が手に入る。");
            chList = UIKit.VList(tr.transform, "ChList", 8).transform;
            trialSec.SetActive(false);

            var th = Row(p, 8); H3(th.transform, "深淵の記憶"); tAvail = SmallT(th.transform, "");
            treeList = UIKit.VList(p, "Tree", 8).transform;
        }
        void UpdAbyss(bool visible)
        {
            double g = GameCore.PearlGain(S);
            bool showBd = g > 0 && g >= Math.Max(3, S.pE * 0.75);
            SetBadge("abyss", showBd ? "!" : null);
            // ここから下はタブを開いているときだけ（見えない一覧を 0.1 秒ごとに組み立てない）
            if (!visible) return;
            UpdRelicSection();
            pGain.text = "+" + F(g) + " 粒";
            pHave.text = F(GameCore.TreeAvail(S)) + " / " + F(S.pE);
            pBonus.text = "光 +" + F(D.pe * GameCore.PearlEff(S.pE) * 100) + "%";
            double cur = GameCore.PearlsAt(S), lo = cur == 0 ? 0 : 1e6 * Math.Pow(cur / GameCore.PearlMul(S) / 3, 3), hi = GameCore.NextPearlAt(S);
            UIKit.SetBar(pBar, (float)Math.Max(0, Math.Min(1, (S.life - lo) / (hi - lo))));
            pNext.text = (g > 0 ? "次の真珠まで あと " : "最初の真珠まで あと ") + F(Math.Max(0, hi - S.life)) + " の光（累計）";
            diveBtn.interactable = g > 0 && !transitioning;
            pTip.text = showBd ? C(B("潜りどきです。真珠の効果が大きく伸びます。"), Pal.GoldHex) : S.pE == 0 ? "目安：最初は真珠が3粒たまったころが潜りどき。" : "目安：いま持っている真珠と同じくらい増えるころが潜りどき。";
            UpdTrials();
            UpdRet();
            string sig = string.Join(",", S.tree.OrderBy(x => x)) + "|" + GameCore.TreeAvail(S) + "|" + S.auto.u + S.auto.p + "|" + S.set.fmt + "|" + string.Join(",", S.cons.OrderBy(x => x));
            if (sig != treeSig)
            {
                treeSig = sig; Clear(treeList);
                bool nextFound = false; int ahead = 0, hidden = 0;
                foreach (var t in GameData.T)
                {
                    bool got = S.tree.Contains(t.id); Transform right;
                    if (!got && !nextFound)
                    {
                        nextFound = true; var tt = t;
                        ListItem(treeList, t.n, t.d, "", out right);
                        bool can = GameCore.TreeAvail(S) >= t.c;
                        var b = SmallBtn(right, "真珠 " + Fc(t.c), () => BuyTree(tt.id), can); b.interactable = can;
                    }
                    else if (!got)
                    {
                        if (++ahead > 2) { hidden++; continue; }
                        ListItem(treeList, t.n, t.d, "lock", out right); SmallT(right, "真珠 " + Fc(t.c));
                    }
                    else { ListItem(treeList, t.n, t.d, "got", out right); SmallT(right, "記憶済み"); }
                }
                if (hidden > 0) { Transform r2; ListItem(treeList, "さらに深い記憶が " + hidden + " つ", "手前の記憶を得ると見えてくる", "lock", out r2); }
                tAvail.text = "（使える真珠 " + F(GameCore.TreeAvail(S)) + "）";
                Clear(autos);
                if (GameCore.HasAuto(S, "u")) UIKit.Btn(autos, (S.auto.u ? "■ " : "□ ") + "強化を自動で購入する", 17, () => { S.auto.u = !S.auto.u; treeSig = ""; }, new Color(0, 0, 0, 0), 40).GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                if (GameCore.HasAuto(S, "p")) UIKit.Btn(autos, (S.auto.p ? "■ " : "□ ") + "生物を自動で購入する（効率のよい順）", 17, () => { S.auto.p = !S.auto.p; treeSig = ""; }, new Color(0, 0, 0, 0), 40).GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            }
        }
        void BuyTree(string id)
        {
            if (GameCore.BuyT(S, id))
            {
                D = GameCore.Recalc(S); sfx.Ach(); treeSig = "";
                var t = GameData.T.First(x => x.id == id); Toast("深淵の記憶", t.n + "：" + t.d, "gl");
            }
        }
        void UpdRet()
        {
            bool open = GameCore.RetOpen(S);
            if (retSec.activeSelf != open) retSec.SetActive(open);
            if (!open) return;
            double g = GameCore.SandAt(S);
            sGain.text = "+" + F(g) + " 粒";
            sHave.text = F(GameCore.SandAvail(S)) + " / " + F(S.sE);
            sBonus.text = "光 ×" + F(1 + 0.1 * GameCore.SandEff(S.sE), true) + "、真珠 ×" + F(1 + 0.05 * GameCore.SandEff(S.sE), true);
            sNext.text = g > 0 ? "次の星砂まで あと " + F(Math.Max(0, GameCore.NextSandAt(S) - S.life)) + " の光（累計）" : "星砂は、累計の光が 10垓（海溝の底）に届くと手に入る。あと " + F(Math.Max(0, 1e21 - S.life)) + " の光。";
            retBtn.interactable = g > 0 && !transitioning;
            string sig = string.Join(",", S.cons.OrderBy(x => x)) + "|" + GameCore.SandAvail(S) + "|" + S.lh;
            if (sig != kSig)
            {
                kSig = sig; Clear(kList);
                kAvail.text = "（使える星砂 " + F(GameCore.SandAvail(S)) + "）";
                foreach (var k in GameData.K)
                {
                    bool got = S.cons.Contains(k.id), can = GameCore.SandAvail(S) >= k.c; Transform right; var kk = k;
                    ListItem(kList, k.n, k.d, got ? "gl" : "", out right);
                    if (got) SmallT(right, "結んだ");
                    else { var b = SmallBtn(right, "星砂 " + G(k.c), () => BuyCons(kk.id), can); b.interactable = can; }
                }
                int lh = S.lh; double c = GameCore.LhCost(lh); bool can2 = GameCore.SandAvail(S) >= c; Transform r3;
                ListItem(kList, "星の灯台" + (lh > 0 ? " Lv." + lh : ""), "何度でも灯せる。1段ごとにすべての光 ×1.25" + (lh > 0 ? "（いま ×" + F(Math.Pow(1.25, lh), true) + "）" : ""), "", out r3);
                var lb = SmallBtn(r3, "星砂 " + G(c), BuyLighthouse, can2); lb.interactable = can2;
            }
        }
        void BuyLighthouse()
        {
            if (GameCore.BuyLh(S)) { D = GameCore.Recalc(S); sfx.Ach(); kSig = ""; Toast("星の灯台をともした", "Lv." + S.lh + "　すべての光 ×" + F(Math.Pow(1.25, S.lh), true), "gl"); scene.GoldRing(); }
        }
        void BuyCons(string id)
        {
            if (GameCore.BuyK(S, id))
            {
                D = GameCore.Recalc(S); sfx.Ach(); kSig = ""; treeSig = "";
                var k = GameData.KI[id]; Toast("星座を結んだ", k.n + "：" + k.d, "gl"); scene.GoldRing();
            }
        }
        void ConfirmReturn()
        {
            double g = GameCore.SandAt(S); if (g <= 0 || transitioning) return;
            Modal("還流しますか？",
                Big("星砂 +" + F(g) + " 粒") + "\n\n光 ×" + F(1 + 0.1 * S.sE, true) + " から " + B("×" + F(1 + 0.1 * (S.sE + g), true)) + " になります。\n\n" +
                "光・生物・強化・真珠・深度" + (S.cons.Contains("c1") ? "" : "・深淵の記憶") + "を手放して、水面からやり直します。実績・試練・図鑑・星座・星砂は残ります。",
                new MBtn("やめる"), new MBtn("還流する", "pri", (b, t) =>
                {
                    if (transitioning) return;
                    transitioning = true; DiveFx(); sfx.Dive();
                    StartCoroutine(After(.9f, () =>
                    {
                        transitioning = false;
                        double got = GameCore.DoReturn(S, now); D = GameCore.Recalc(S);
                        scene.ClearFx(); lastZone = "";
                        InvalidateViews();
                        Toast("還流した · 星砂 +" + F(got) + " 粒", "光は海をめぐり、また水面から始まる。" + (S.loops + 1) + "度目の海へ。", "gl");
                        Save();
                    }));
                }));
        }
        void UpdTrials()
        {
            bool open = GameCore.ChOpen(S);
            if (trialSec.activeSelf != open) trialSec.SetActive(open);
            if (!open) return;
            string sig = S.ch + "|" + string.Join(",", S.chDone.OrderBy(x => x)) + "|" + S.set.fmt;
            if (sig != chSig)
            {
                chSig = sig; Clear(chList); chBarFill = null;
                bool prevDone = true;
                int nd = GameData.C.Count(c => S.chDone.Contains(c.id));
                chInfo.text = "（" + nd + " / " + GameData.C.Count + "）";
                foreach (var c in GameData.C)
                {
                    bool done = S.chDone.Contains(c.id), act = S.ch == c.id, can = prevDone; prevDone = done; Transform right;
                    if (!done && !act && !can) { ListItem(chList, "？？？", "ひとつ前の試練を乗りこえると現れる", "lock", out right); continue; }
                    var txt = ListItem(chList, c.n, c.d, done ? "got" : act ? "act" : "", out right);
                    UIKit.Txt(txt, "目標：この潜航で光を " + Fc(c.g) + " 集める", 16, Pal.Ink);
                    UIKit.Txt(txt, "報酬：" + c.r, 16, Pal.Gold);
                    if (act) UIKit.Bar(txt, 6, Pal.A(Color.white, .1f), Pal.Hex("#c8a6ff"), out chBarFill);
                    var cc = c;
                    if (done) UIKit.Txt(right, "乗りこえた", 15, Pal.Gold, TextAnchor.MiddleRight, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
                    else if (act) SmallBtn(right, "あきらめる", QuitTrial);
                    else { var b = SmallBtn(right, "挑む", () => ConfirmTrial(cc.id), true); b.interactable = string.IsNullOrEmpty(S.ch); }
                }
            }
            Trial ct; if (!string.IsNullOrEmpty(S.ch) && GameData.CI.TryGetValue(S.ch, out ct) && chBarFill != null)
                UIKit.SetBar(chBarFill, (float)Math.Min(1, Math.Log10(1 + S.run) / Math.Log10(ct.g)));
        }
        void QuitTrial()
        {
            Modal("試練をあきらめますか？", "制限がなくなり、この潜航をそのまま続けられます。試練はあとでもう一度挑めます。",
                new MBtn("つづける"), new MBtn("あきらめる", "pri", (b, t) => { S.ch = ""; D = GameCore.Recalc(S); chSig = ""; upSig = ""; Toast("試練をやめた", "海はいつもどおりに戻った", ""); }));
        }
        void ConfirmTrial(string id)
        {
            Trial c; if (!GameData.CI.TryGetValue(id, out c) || !string.IsNullOrEmpty(S.ch) || transitioning) return;
            double g = GameCore.PearlGain(S);
            Modal("試練「" + c.n + "」に挑みますか？",
                B(c.d) + "\n\n目標：この潜航で光を " + Fc(c.g) + " 集める\n報酬：" + c.r + "\n\n" +
                Small("挑むと潜航します（真珠 +" + F(g) + " 粒）。生物・強化は手放します。途中でやめることもできます。"),
                new MBtn("やめる"), new MBtn("潜航して挑む", "pri", (b, t) => DoDive(id)));
        }
        void ConfirmDive()
        {
            double g = GameCore.PearlGain(S); if (g <= 0 || transitioning) return;
            double after = D.pe * GameCore.PearlEff(S.pE + g) * 100, before = D.pe * GameCore.PearlEff(S.pE) * 100;
            Modal("潜航しますか？",
                Big("真珠 +" + F(g) + " 粒") + "\n\n真珠の効果は 光 +" + F(before) + "% から " + B("+" + F(after) + "%") + " になります。\n\nいまの光・生物・強化は手放します。真珠・実績・深淵の記憶・累計の深度は残ります。" +
                (!string.IsNullOrEmpty(S.ch) ? "\n\n" + Small("挑戦中の試練は終わります。") : ""),
                new MBtn("やめる"), new MBtn("潜航する", "pri", (b, t) => DoDive(null)));
        }
        // 潜航・還流の演出中（0.9秒）は、もう一度潜れないようにする（二重潜航の防止）
        bool transitioning;
        void DoDive(string chId)
        {
            if (transitioning) return;
            transitioning = true; DiveFx(); sfx.Dive();
            StartCoroutine(After(.9f, () =>
            {
                transitioning = false;
                if (chId == null && GameCore.PearlGain(S) <= 0) return;
                double g = chId != null ? GameCore.StartCh(S, chId, now) : GameCore.Dive(S, now); D = GameCore.Recalc(S);
                scene.ClearFx();
                InvalidateViews();
                if (chId != null) Toast("試練「" + GameData.CI[chId].n + "」", GameData.CI[chId].d + "。真珠 +" + F(g) + " 粒", "gold");
                else Toast("潜航した · 真珠 +" + F(g) + " 粒", GameData.DIVE_LINES[(S.dives - 1) % GameData.DIVE_LINES.Length], "gl");
                Save();
            }));
        }

        // ---------- achievements ----------
        Text achH; Transform alist; string achSig = "";
        void BuildAch(Transform p)
        {
            achH = H2(p, "実績");
            alist = UIKit.VList(p, "AList", 6).transform;
        }
        void UpdAch(bool force)
        {
            int n = S.ach.Count;
            string sig = n + "|" + S.set.fmt + "|" + newAch.Count;
            if (sig == achSig && !force) return; achSig = sig;
            achH.text = "実績 " + n + " / " + GameData.A.Count + " · 光 +" + F((D.achM - 1) * 100) + "%";
            Clear(alist);
            foreach (var a in GameData.A)
            {
                bool got = S.ach.Contains(a.id), nw = newAch.Contains(a.id);
                var im = UIKit.Img(alist, "Ach", UIKit.Round8, got ? (nw ? Pal.A(Pal.Gold, .12f) : Pal.A(Pal.Gold, .05f)) : Pal.A(Color.white, .02f));
                UIKit.Outline(im.gameObject, got ? Pal.A(Pal.Gold, .35f) : Pal.Line);
                var h = im.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(14, 14, 8, 8); h.spacing = 12; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childAlignment = TextAnchor.MiddleLeft;
                var st = UIKit.Txt(im.transform, got ? "★" : "☆", 22, got ? Pal.Gold : Pal.A(Pal.Mut, .5f), TextAnchor.MiddleCenter); UIKit.LE(st, 28, -1, 28);
                var t = UIKit.Txt(im.transform, B(a.n) + "\n" + "<size=15>" + C(NumberFormat.Desc(a.d, S.set.fmt), got ? "#cfe6e2" : Pal.MutHex) + "</size>", 18, got ? Pal.Ink : Pal.Mut);
                UIKit.LE(t, -1, -1, -1, -1, 1);
            }
        }

        // ---------- stats ----------
        RawImage histImg; Texture2D histTex; Text histL, histM, histR, histEmpty;
        readonly List<Text[]> statRows = new List<Text[]>();
        Transform statBox, dlogBox, mixBox, dexBox; Text dlogH;
        string dlogSig = "", dexKey = "", mixKey = "";
        readonly List<double[]> hist = new List<double[]>();

        void BuildStat(Transform p)
        {
            H2(p, "記録");
            H3(p, "光/秒の移り変わり（最近30分）");
            var hb = Box(p, Pal.A(Color.white, .02f), 12, 4);
            histTex = new Texture2D(300, 60, TextureFormat.RGBA32, false); histTex.wrapMode = TextureWrapMode.Clamp;
            histImg = UIKit.RT("Graph", hb.transform).gameObject.AddComponent<RawImage>(); histImg.texture = histTex; histImg.raycastTarget = false; UIKit.LE(histImg, -1, 110, -1, 110);
            histEmpty = SmallT(hb.transform, "しばらく遊ぶと、ここに光/秒の移り変わりが描かれます。");
            var hl = Row(hb.transform, 4);
            histL = SmallT(hl.transform, ""); UIKit.LE(histL, -1, -1, -1, -1, 1);
            histM = UIKit.Txt(hl.transform, "", 16, Pal.Mut, TextAnchor.UpperCenter); UIKit.LE(histM, -1, -1, -1, -1, 1);
            histR = UIKit.Txt(hl.transform, "いま", 16, Pal.Mut, TextAnchor.UpperRight); UIKit.LE(histR, -1, -1, -1, -1, 1);
            statBox = UIKit.VList(p, "Stats", 2).transform;
            dlogH = H3(p, "最近の潜航");
            dlogBox = UIKit.VList(p, "DLog", 2).transform;
            H3(p, "光の内訳");
            mixBox = UIKit.VList(p, "Mix", 6).transform;
            H3(p, "深海図鑑");
            dexBox = UIKit.VList(p, "Dex", 8).transform;
        }
        Text[] StatRow(Transform p, int cols, float[] widths, bool head)
        {
            var r = Row(p, 8); var arr = new Text[cols];
            for (int k = 0; k < cols; k++)
            {
                var t = UIKit.Txt(r.transform, "", head ? 15 : 17, head || (cols == 2 && k == 0) ? Pal.Mut : Pal.Ink, k == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, head ? FontStyle.Bold : FontStyle.Normal);
                if (widths[k] < 0) UIKit.LE(t, -1, 30, -1, 30, 1); else UIKit.LE(t, widths[k], 30, widths[k], 30, 0);
                arr[k] = t;
            }
            var line = UIKit.Img(p, "Sep", UIKit.White, Pal.A(Pal.Glow, .06f)); UIKit.LE(line, -1, 1, -1, 1);
            return arr;
        }
        void SampleHist() { hist.Add(new[] { now, GameCore.LpsNow(S, D, now) }); if (hist.Count > 180) hist.RemoveAt(0); }
        void DrawHist()
        {
            bool has = hist.Count >= 2;
            histImg.gameObject.SetActive(has); histEmpty.gameObject.SetActive(!has); histL.transform.parent.gameObject.SetActive(has);
            if (!has) return;
            double lo = Math.Log10(Math.Max(1e-3, hist.Min(x => x[1] > 0 ? x[1] : 1e-3))), hi = Math.Log10(Math.Max(1e-3, hist.Max(x => x[1] > 0 ? x[1] : 1e-3)));
            double span = Math.Max(.5, hi - lo), t0 = hist[0][0], t1 = hist[hist.Count - 1][0], ts = Math.Max(1, t1 - t0);
            int w = histTex.width, h = histTex.height;
            var ys = new float[w];
            int j = 0;
            for (int x = 0; x < w; x++)
            {
                double tt = t0 + x / (double)(w - 1) * ts;
                while (j < hist.Count - 2 && hist[j + 1][0] < tt) j++;
                double a0 = hist[j][0], a1 = hist[j + 1][0], f = a1 > a0 ? (tt - a0) / (a1 - a0) : 0; f = Math.Max(0, Math.Min(1, f));
                double v0 = Math.Log10(Math.Max(1e-3, hist[j][1])), v1 = Math.Log10(Math.Max(1e-3, hist[j + 1][1]));
                ys[x] = (float)(4 + ((v0 + (v1 - v0) * f) - lo) / span * (h - 8));
            }
            var px = new Color32[w * h]; Color32 clear = new Color32(0, 0, 0, 0);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    float d = y - ys[x]; Color32 c = clear;
                    if (Mathf.Abs(d) <= 1.2f) c = new Color32(125, 249, 228, 255);
                    else if (d < 0) c = new Color32(125, 249, 228, (byte)(90 * (y / ys[x])));
                    px[y * w + x] = c;
                }
            histTex.SetPixels32(px); histTex.Apply();
            histL.text = Tm((t1 - t0) / 1000) + "前"; histM.text = "最高 " + F(Math.Pow(10, hi), true) + "/秒";
        }
        void UpdStats()
        {
            var rows = new List<string[]> {
                new[] { "光/秒", F(GameCore.LpsNow(S, D, now), true) }, new[] { "クリック1回", F(GameCore.ClickVal(S, D, now), true) },
                new[] { "この潜航で集めた光", F(S.run) }, new[] { "累計の光", F(S.life) },
                new[] { "深度", G(GameCore.Depth(S.life)) + " m（" + GameCore.Zone(S.life) + "）" },
                new[] { "生物の数", D.total + " 体" }, new[] { "強化", S.ups.Count + " / " + GameData.U.Count }, new[] { "実績", S.ach.Count + " / " + GameData.A.Count },
                new[] { "ランタンに触れた回数", G(S.clicks) + " 回" }, new[] { "クリックで得た光", F(S.clickLux) },
                new[] { "つかまえた光魚", S.gold + " 匹" + (S.rb > 0 ? "（うち虹 " + S.rb + "）" : "") }, new[] { "潜航", S.dives + " 回" }, new[] { "真珠（累計）", F(S.pE) + " 粒" },
                new[] { "果たした依頼", S.reqN + " 件" }, new[] { "還流", S.loops + " 回 · 星砂 " + F(S.sE) + " 粒" }, new[] { "乗りこえた試練", GameData.C.Count(c => S.chDone.Contains(c.id)) + " / " + GameData.C.Count }, new[] { "深淵の記憶", S.tree.Count + " / " + GameData.T.Count },
                new[] { "この潜航の時間", Tm((now - S.tRun) / 1000) }, new[] { "海溝の底まで", S.end > 0 ? Tm(S.endPlay > 0 ? S.endPlay : S.play) : "まだ" }, new[] { "遊んだ時間", Tm(S.play) }, new[] { "最高の光/秒", F(S.maxLps, true) }
            };
            rows.AddRange(DopaStatRows());
            while (statRows.Count < rows.Count) statRows.Add(StatRow(statBox, 2, new float[] { -1, 300 }, false));
            for (int k = 0; k < rows.Count; k++) { statRows[k][0].text = rows[k][0]; statRows[k][1].text = rows[k][1]; }
            DrawHist();
            var dl = S.dlog ?? new List<DiveLog>();
            dlogH.gameObject.SetActive(dl.Count > 0); dlogBox.gameObject.SetActive(dl.Count > 0);
            string dsig = string.Join(",", dl.Select(x => x.n)) + S.set.fmt;
            if (dsig != dlogSig)
            {
                dlogSig = dsig; Clear(dlogBox);
                var w = new float[] { 110, -1, 180, 140 };
                var hd = StatRow(dlogBox, 4, w, true); hd[0].text = "回"; hd[1].text = "時間"; hd[2].text = "集めた光"; hd[3].text = "真珠";
                for (int k = dl.Count - 1; k >= 0; k--)
                {
                    var x = dl[k]; var r = StatRow(dlogBox, 4, w, false);
                    r[0].text = x.n + (!string.IsNullOrEmpty(x.ch) ? " 試練" : ""); r[1].text = Tm(x.sec); r[2].text = F(x.run); r[3].text = "+" + F(x.g);
                }
            }
            string dk = string.Join(",", S.pmax) + "|" + string.Join(",", S.pl.Select(v => F(v)));
            if (dk != dexKey)
            {
                dexKey = dk; Clear(dexBox);
                for (int i = 0; i < 12; i++)
                {
                    var p = P[i]; bool seen = S.pmax[i] > 0;
                    var im = UIKit.Img(dexBox, "Dex", UIKit.Round8, Pal.A(Color.white, .02f)); UIKit.Outline(im.gameObject, Pal.Line);
                    var h = im.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(12, 12, 10, 10); h.spacing = 12; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childAlignment = TextAnchor.UpperLeft;
                    var ic = MakeIcon(im.transform, i, 60);
                    if (!seen) foreach (var g in ic.GetComponentsInChildren<Image>()) g.color = new Color(.05f, .05f, .05f, 1);
                    var t = UIKit.Txt(im.transform,
                        B(seen ? p.n : "？？？") + "\n<size=15>" + C(seen ? p.lore : "まだ出会っていない深海の生き物。", seen ? "#cfe6e2" : Pal.MutHex) + "</size>" +
                        (seen ? "\n<size=14>" + C("最多 " + G(S.pmax[i]) + " " + p.u + " · 生んだ光 " + F(S.pl[i]), Pal.MutHex) + "</size>" : ""), 18, Pal.Ink);
                    UIKit.LE(t, -1, -1, -1, -1, 1);
                }
            }
            var parts2 = new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>("真珠", D.pearlM), new KeyValuePair<string, double>("実績", D.achM), new KeyValuePair<string, double>("強化（全体）", D.gm) };
            if (S.sE > 0) parts2.Add(new KeyValuePair<string, double>("星砂と星座", D.sandM));
            double mx = D.lps > 0 ? D.lps : 1;
            string mk = string.Join(",", S.own) + "|" + Math.Round(D.lps, 6) + "|" + string.Join(",", parts2.Select(x => x.Value.ToString("G5")));
            if (mk != mixKey)
            {
                mixKey = mk; Clear(mixBox);
                for (int i = 0; i < 12; i++) if (S.own[i] > 0) MixRow(P[i].n, (float)(D.contrib[i] / mx), (D.contrib[i] / mx * 100).ToString("F1") + "%", Pal.Hex(P[i].col));
                foreach (var x in parts2) MixRow(x.Key, Mathf.Min(1, (float)(Math.Log10(x.Value) / 3)), "×" + F(x.Value, true), Pal.Pearl);
            }
        }
        void MixRow(string name, float frac, string val, Color col)
        {
            var r = Row(mixBox, 10);
            var n = UIKit.Txt(r.transform, name, 16, Pal.Ink, TextAnchor.MiddleLeft); UIKit.LE(n, 200, 26, 200, 26, 0);
            RectTransform fill; var bar = UIKit.Bar(r.transform, 10, Pal.A(Color.white, .08f), col, out fill); UIKit.LE(bar, -1, 10, -1, 10, 1);
            UIKit.SetBar(fill, frac);
            var v = UIKit.Txt(r.transform, val, 16, Pal.Mut, TextAnchor.MiddleRight); UIKit.LE(v, 110, 26, 110, 26, 0); v.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // ---------- settings ----------
        readonly Dictionary<string, Button> fmtBtn = new Dictionary<string, Button>();
        Text optSndT, optBgmT, optFxT, optMuteBgT, optFullT, savedAt, impMsg, copyT; Slider volSlider;
        Transform skinBox; string skinSig = "";
        InputField expField, impField;

        class Skin { public string id, n, col, how; public Func<bool> ok; }
        List<Skin> skins;
        void InitSkins()
        {
            skins = new List<Skin> {
                new Skin { id = "auto", n = "深さに合わせる", col = null, how = "", ok = () => true },
                new Skin { id = "sea", n = "青緑", col = "#7df9e4", how = "", ok = () => true },
                new Skin { id = "white", n = "真珠", col = "#f3e6ff", how = "海溝の底に届く", ok = () => S.end > 0 },
                new Skin { id = "gold", n = "金", col = "#ffe08a", how = "すべての試練を乗りこえる", ok = () => GameData.C.All(c => S.chDone.Contains(c.id)) },
                new Skin { id = "sakura", n = "桜", col = "#ffb3d1", how = "光魚を77回つかまえる", ok = () => S.gold >= 77 },
                new Skin { id = "violet", n = "菫", col = "#c8a6ff", how = "還流する", ok = () => S.loops >= 1 },
                new Skin { id = "rainbow", n = "虹", col = "rainbow", how = "虹の光魚をつかまえる", ok = () => S.rb >= 1 },
            };
        }
        public string LanternTint()
        {
            if (S == null || skins == null) return null;
            var sk = skins.Find(s => s.id == (S.set.skin ?? "auto"));
            return sk != null && sk.ok() ? sk.col : null;
        }

        Button CheckBtn(Transform p, string label, Action fn, out Text t)
        {
            var b = UIKit.Btn(p, label, 18, fn, out t, new Color(0, 0, 0, 0), 42); t.alignment = TextAnchor.MiddleLeft; return b;
        }
        InputField MakeInput(Transform parent, string placeholder, bool readOnly, float h)
        {
            var bg = UIKit.Img(parent, "Input", UIKit.Round8, new Color(0, 0, 0, .35f), true);
            UIKit.LE(bg, -1, h, -1, h); UIKit.Outline(bg.gameObject, Pal.Line2);
            var area = UIKit.Stretch(UIKit.RT("Area", bg.transform), 12, 8, 12, 8); area.gameObject.AddComponent<RectMask2D>();
            var t = UIKit.Txt(area, "", 15, Pal.Ink); UIKit.Stretch(t.rectTransform); t.supportRichText = false; t.verticalOverflow = VerticalWrapMode.Truncate;
            var ph = UIKit.Txt(area, placeholder, 15, Pal.Mut); UIKit.Stretch(ph.rectTransform);
            var f = bg.gameObject.AddComponent<InputField>(); f.textComponent = t; f.placeholder = ph; f.targetGraphic = bg;
            f.lineType = InputField.LineType.MultiLineNewline; f.readOnly = readOnly;
            return f;
        }
        void BuildSet(Transform p)
        {
            InitSkins();
            H2(p, "設定");
            var b1 = Box(p, Pal.A(Color.white, .02f)); H3(b1.transform, "数の表し方");
            var fr = Row(b1.transform, 8);
            foreach (var kv in new[] { new[] { "jp", "万・億・兆" }, new[] { "en", "K・M・B" }, new[] { "sci", "指数（1.23e45）" } })
            {
                string id = kv[0]; var b = UIKit.Btn(fr.transform, kv[1], 17, () => { S.set.fmt = id; SyncSettings(); InvalidateViews(); }, null, 42);
                fmtBtn[id] = b;
            }
            var b2 = Box(p, Pal.A(Color.white, .02f)); H3(b2.transform, "演出");
            CheckBtn(b2.transform, "", () => { S.set.snd = !S.set.snd; SyncSettings(); if (S.set.snd) sfx.Buy(); }, out optSndT);
            CheckBtn(b2.transform, "", () => { S.set.bgm = !S.set.bgm; SyncSettings(); }, out optBgmT);
            var vr = Row(b2.transform, 12); UIKit.LE(UIKit.Txt(vr.transform, "音量", 18, Pal.Ink, TextAnchor.MiddleLeft), 60, -1, 60);
            volSlider = UIKit.MakeSlider(vr.transform, (float)S_volDefault(), v => { if (S != null) { S.set.vol = Math.Round(v * 20) / 20; SyncSfx(); } });
            CheckBtn(b2.transform, "", () => { S.set.fx = !S.set.fx; SyncSettings(); }, out optFxT);
            CheckBtn(b2.transform, "", () => { MuteInBackground = !MuteInBackground; SyncSettings(); }, out optMuteBgT);
            BuildDopaSettings(b2.transform);
            if (!Application.isMobilePlatform) CheckBtn(b2.transform, "", ToggleFullscreen, out optFullT);
            var b3 = Box(p, Pal.A(Color.white, .02f)); H3(b3.transform, "ランタンの色");
            skinBox = UIKit.VList(b3.transform, "Skins", 6).transform;
            var b4 = Box(p, Pal.A(Color.white, .02f)); H3(b4.transform, "セーブ");
            SmallT(b4.transform, "この端末に自動で保存されます（" + Mathf.RoundToInt(autosaveSec) + "秒ごと）。別の端末やブラウザ版へ移すときは書き出しを使ってください。ブラウザ版で書き出した文字列も読み込めます。");
            var sr = Row(b4.transform, 10); SmallBtn(sr.transform, "いま保存する", () => Save());
#if UNITY_STANDALONE || UNITY_EDITOR
            SmallBtn(sr.transform, "保存先を開く", () => Application.OpenURL("file:///" + Application.persistentDataPath.Replace('\\', '/')));
#endif
            savedAt = SmallT(sr.transform, "");
            SmallT(b4.transform, "書き出し");
            expField = MakeInput(b4.transform, "", true, 90);
            var er = Row(b4.transform, 10);
            SmallBtn(er.transform, "書き出す", () => { Save(); expField.text = SaveCodec.Export(S); });
            SmallBtn(er.transform, "コピー", () =>
            {
                if (string.IsNullOrEmpty(expField.text)) expField.text = SaveCodec.Export(S);
                GUIUtility.systemCopyBuffer = expField.text; copyT.text = "コピーしました";
                StartCoroutine(After(1.6f, () => copyT.text = "コピー"));
            }, out copyT);
            SmallT(b4.transform, "読み込み");
            impField = MakeInput(b4.transform, "書き出した文字列を貼りつける", false, 90);
            var ir = Row(b4.transform, 10);
            SmallBtn(ir.transform, "貼りつけ", () => { impField.text = GUIUtility.systemCopyBuffer ?? ""; });
            SmallBtn(ir.transform, "読み込む", ImportSave);
            impMsg = SmallT(ir.transform, "");
            var b5 = Box(p, Pal.A(Color.white, .02f)); H3(b5.transform, "はじめから");
            var rb = SmallBtn(b5.transform, "すべてのデータを消す", ConfirmReset); rb.GetComponent<Image>().color = Pal.Hex("#4a1a20");
            SmallT(p, "深海ランタン — オリジナルのインクリメンタルゲーム（Unity版）");
        }
        double S_volDefault() { return S != null ? S.set.vol : 0.7; }
        void SyncSfx()
        {
            if (sfx == null || S == null) return;
            sfx.soundOn = S.set.snd; sfx.bgmOn = S.set.bgm; sfx.volume = (float)S.set.vol;
            if (S.set.snd && S.set.bgm) sfx.AmbStart(); else sfx.AmbStop();
        }
        void SyncSettings()
        {
            foreach (var kv in fmtBtn) SetPrimary(kv.Value, kv.Key == S.set.fmt);
            optSndT.text = (S.set.snd ? "■ " : "□ ") + "サウンド";
            optBgmT.text = (S.set.bgm ? "■ " : "□ ") + "環境音（海のざわめきと鐘の音）";
            optBgmT.color = S.set.snd ? Pal.Ink : Pal.Mut;
            optFxT.text = (S.set.fx ? "■ " : "□ ") + "光の粒と数字の演出";
            optMuteBgT.text = (MuteInBackground ? "■ " : "□ ") + "ほかのウィンドウを見ているときは音を消す";
            if (optFullT != null) optFullT.text = (!IsWindowed ? "■ " : "□ ") + "フルスクリーン（F11）";
            volSlider.SetValueWithoutNotify((float)S.set.vol); volSlider.interactable = S.set.snd;
            sndTx.text = S.set.snd ? "♪" : "×"; sndTx.color = S.set.snd ? Pal.Glow : Pal.Mut;
            SyncDopaSettings();
            SyncSfx();
        }
        void ToggleSound() { S.set.snd = !S.set.snd; SyncSettings(); if (S.set.snd) sfx.Buy(); }
        void UpdSkins()
        {
            string sig = string.Join("", skins.Select(s => s.ok() ? "1" : "0")) + (S.set.skin ?? "auto");
            if (sig == skinSig) return; skinSig = sig; Clear(skinBox);
            foreach (var s in skins)
            {
                bool ok = s.ok(), on = (S.set.skin ?? "auto") == s.id; var ss = s;
                var im = UIKit.Img(skinBox, "Skin", UIKit.Round8, on ? Pal.A(Pal.Glow, .08f) : new Color(0, 0, 0, 0), true);
                UIKit.Outline(im.gameObject, on ? Pal.Glow : Pal.Line); UIKit.LE(im, -1, 48, -1, 48);
                var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.interactable = ok;
                b.onClick.AddListener(() => { S.set.skin = ss.id; skinSig = ""; UpdSkins(); scene.pulse = 1; });
                var sw = UIKit.Img(im.transform, "Swatch", UIKit.Circle, SwatchColor(s.col)); var swr = sw.rectTransform; swr.anchorMin = swr.anchorMax = new Vector2(0, .5f); swr.pivot = new Vector2(0, .5f); swr.anchoredPosition = new Vector2(12, 0); swr.sizeDelta = new Vector2(28, 28);
                if (!ok) sw.color = new Color(.2f, .2f, .2f, 1);
                if (s.col == "rainbow" && ok) sw.gameObject.AddComponent<RainbowTint>();
                var t = UIKit.Txt(im.transform, ok ? B(s.n) : B("？？？") + "  " + C("<size=14>" + s.how + "</size>", Pal.MutHex), 18, ok ? Pal.Ink : Pal.Mut, TextAnchor.MiddleLeft);
                UIKit.Stretch(t.rectTransform, 52, 0, 12, 0);
            }
        }
        static Color SwatchColor(string col)
        {
            if (col == null) return Pal.Hex("#a9c4ff");
            if (col == "rainbow") return Color.white;
            return Pal.Hex(col);
        }
        void ImportSave()
        {
            GameState o;
            try { o = SaveCodec.Import(impField.text.Trim(), GameState.NowMs()); if (o == null) throw new Exception("empty"); }
            catch (Exception) { impMsg.text = "読み込めませんでした。文字列をもう一度確かめてください。"; return; }
            Modal("データを読み込みますか？", "いまの進み具合は、読み込んだデータで上書きされます。\n\n累計の光：" + F(o.life) + "、真珠：" + F(o.pE) + " 粒",
                new MBtn("やめる"), new MBtn("読み込む", "pri", (b, t) =>
                {
                    now = GameState.NowMs(); S = GameCore.FixState(o, now); S.last = now; AfterLoad(); Save();
                    impMsg.text = "読み込みました"; impField.text = "";
                }));
        }
        void ConfirmReset()
        {
            bool armed = false;
            Modal("すべてのデータを消しますか？", "真珠・実績・記憶も含めて、すべて最初からになります。元には戻せません。",
                new MBtn("やめる"), new MBtn("消す", "warn", (b, t) =>
                {
                    if (armed)
                    {
                        CloseModal(); var set = S.set; now = GameState.NowMs(); S = GameCore.NewState(now); S.set = set; AfterLoad(); Save();
                        Toast("はじめからになりました", "ランタンに触れて、光を集めよう", ""); hintCg.alpha = 1;
                    }
                    else { armed = true; t.text = "本当に消す"; }
                }) { keep = true });
        }

        // ================= tabs =================
        void SetTab(string t)
        {
            S.set.tab = t;
            foreach (var id in TABS)
            {
                bool on = id == t; pane[id].SetActive(on);
                tabBg[id].color = on ? Pal.A(Pal.Glow, .08f) : new Color(0, 0, 0, 0); tabLine[id].enabled = on;
            }
            if (t == "ach") { StartCoroutine(After(1.5f, () => { newAch.Clear(); achSig = ""; })); unseen = 0; SetBadge("ach", null); }
            paneScroll[t].verticalNormalizedPosition = 1;
            UpdAll(true);
        }
        void SetBadge(string id, string txt)
        {
            Image bg; if (!badgeBg.TryGetValue(id, out bg)) return;
            bool on = !string.IsNullOrEmpty(txt);
            if (bg.gameObject.activeSelf != on) bg.gameObject.SetActive(on);
            if (on) badge[id].text = txt;
        }

        // ================= HUD =================
        static readonly Dictionary<string, string> ZLINE = new Dictionary<string, string> {
            { "薄明層", "日の光が細くなり、生き物たちの灯りが目立ちはじめた。" }, { "漸深層", "太陽の光はもう届かない。ここから先は、生き物の光だけが頼り。" },
            { "深海層", "水圧が増し、静けさが深まる。ランタンの光が遠くまで伸びていく。" }, { "超深海層", "海溝へ。ここに光を灯した者は、まだいない。" } };
        void UpdHud()
        {
            luxTx.text = F(S.lux) + "<size=26> 光</size>";
            double l = GameCore.LpsNow(S, D, now);
            lpsTx.text = "毎秒 " + F(l, true) + (now < S.fx.f ? "（×7）" : "");
            double dep = GameCore.Depth(S.life); string z = GameCore.Zone(S.life);
            zoneTx.text = z + " · " + G(dep) + " m" + (S.loops > 0 ? " · " + (S.loops + 1) + "度目の海" : "");
            if (lastZone != "" && z != lastZone) { string zl; Toast(z + "に届いた", (ZLINE.TryGetValue(z, out zl) ? zl : "海の色が変わっていく……") + " ランタンも姿を変えた。", "gl"); }
            lastZone = z;
            var bl = new List<string>();
            if (now < S.fx.f) bl.Add(C("光の奔流 ×7 · " + Math.Ceiling((S.fx.f - now) / 1000) + "秒", "#ffb39e"));
            if (now < S.fx.c) bl.Add(C("閃光の指先 ×77 · " + Math.Ceiling((S.fx.c - now) / 1000) + "秒", Pal.GoldHex));
            Trial ct; if (!string.IsNullOrEmpty(S.ch) && GameData.CI.TryGetValue(S.ch, out ct)) bl.Add(C("試練「" + ct.n + "」 " + Math.Floor(Math.Min(1, Math.Log10(1 + S.run) / Math.Log10(ct.g)) * 100) + "%", "#ece2ff"));
            buffTx.text = string.Join("　", bl);
            // goal
            string gT = ""; double gp = 0;
            int nx = -1; for (int i = 0; i < 12; i++) if (S.own[i] == 0) { nx = i; break; }
            if (nx >= 0 && (nx == 0 || S.own[nx - 1] > 0))
            {
                double c = GameCore.CostP(S, D, nx, 1); gT = "次の生き物まで " + Math.Min(100, Math.Floor(S.lux / c * 100)) + "%"; gp = S.lux / c;
            }
            else
            {
                Upgrade bu = null; double bc = double.PositiveInfinity;
                foreach (var u in GameCore.AvailU(S)) { double cu = GameCore.CostU(S, D, u); if (cu > S.lux && cu < bc) { bc = cu; bu = u; } }
                if (bu != null) { gT = "次の強化「" + bu.n + "」まで"; gp = S.lux / bc; }
                else
                {
                    double g = GameCore.PearlGain(S), tg = Math.Max(3, S.pE * 0.75);
                    if (g >= tg) { gT = "潜りどき（潜航タブへ）"; gp = 1; } else { gT = "潜りどきまで"; gp = g / tg; }
                }
            }
            goalTx.text = gT; goalFill.anchorMax = new Vector2(Mathf.Clamp01((float)gp), 1);
        }

        void UpdAll(bool force)
        {
            UpdHud();
            string tab = string.IsNullOrEmpty(S.set.tab) ? "life" : S.set.tab;
            if (tab == "life" || force) { UpdProducers(); UpdReq(); }
            if (tab == "set" || force) { UpdSkins(); if (optFullT != null) optFullT.text = (!IsWindowed ? "■ " : "□ ") + "フルスクリーン（F11）"; }
            UpdUpgrades(force && tab == "up");
            UpdAbyss(tab == "abyss" || force);
            if (tab == "ach") UpdAch(force);
            if (tab == "stat" && (force || Time.unscaledTime - lastSlow > .9f)) { UpdStats(); lastSlow = Time.unscaledTime; }
        }

        // ================= clicks & fish =================
        public void OnLanternClick(Vector2 p) { DoClick(p.x, p.y); }
        void DoClick(float px, float py)
        {
            if (!started) return;
            var hit = Rogue.Click(S, D, now, Rnd()); double v = hit.v;
            scene.pulse = Mathf.Min(1, scene.pulse + .55f);
            float t = Time.unscaledTime; clickTimes.Add(t); while (clickTimes.Count > 0 && t - clickTimes[0] > 1) clickTimes.RemoveAt(0);
            if (clickTimes.Count > S.burst) S.burst = clickTimes.Count;
            bool cf = now < S.fx.c;
            if (!hit.crit) scene.PopText(px, py - 10, "+" + F(v, true), cf);
            scene.AddRing(scene.LR * .5f, scene.LR * 1.3f, .7f, 3, cf ? Pal.Gold : Pal.Glow);
            scene.Burst(px, py, cf ? Pal.Gold : Pal.Glow, 6, .8f);
            sfx.Combo(hit.combo); if (S.set.snd && S.set.bgm && !sfx.AmbRunning) sfx.AmbStart();
            OnClickFx(hit, px, py);
            if (S.clicks >= 3) { hintCg.alpha = 0; introCg.alpha = 0; }
        }
        public void OnFishClick(Vector2 pos)
        {
            var f = scene.fish; if (f == null) return;
            var res = f.rb ? GameCore.RainbowHit(S, D, now) : GameCore.GoldHit(S, D, now, Rnd());
            scene.HideFish();
            S.nextGold = now + GameCore.GoldDelay(D, Rnd());
            float x = pos.x, y = pos.y;
            scene.Burst(x, y, Pal.Gold, 40, 1.6f);
            sfx.Gold();
            if (res.k == "rainbow") { scene.Burst(x, y, Pal.Hex("#c8a6ff"), 40, 2); scene.Burst(x, y, Pal.Glow, 30, 1.4f); scene.PopText(x, y, "+" + F(res.amt), true); Toast("虹の光魚！", F(res.amt) + " の光と、" + Math.Round(res.d) + "秒間の光の奔流 ×7", "gold"); }
            else if (res.k == "lucky") { scene.PopText(x, y, "+" + F(res.amt), true); Toast("豊漁！", F(res.amt) + " の光を手に入れた", "gold"); }
            else if (res.k == "frenzy") { scene.PopText(x, y, "光の奔流 ×7", true); Toast("光の奔流！", Math.Round(res.d) + "秒間、光が7倍になる", "gold"); }
            else { scene.PopText(x, y, "閃光の指先 ×77", true); Toast("閃光の指先！", Math.Round(res.d) + "秒間、クリックの光が77倍になる", "gold"); }
            D = GameCore.Recalc(S);
        }
        public void OnFishMissed() { S.miss++; S.nextGold = now + GameCore.GoldDelay(D, Rnd()); }

        // ================= loop =================
        void Update()
        {
            if (!started) return;
            ApplyLayout(false);
            logicAcc += Time.unscaledDeltaTime;
            if (logicAcc >= logicTickSec) { logicAcc = 0; Logic(); }
            if (sfx != null) sfx.SetDepth(GameCore.Depth(S.life));
            DropButtonSelection();
            HandleKeys();
            DopaFrame();
        }

        // flavor lines
        List<KeyValuePair<Func<bool>, string>> tick;
        readonly List<int> tickLast = new List<int>();
        void InitTick()
        {
            Func<Func<bool>, string, KeyValuePair<Func<bool>, string>> K = (f, s) => new KeyValuePair<Func<bool>, string>(f, s);
            tick = new List<KeyValuePair<Func<bool>, string>> {
                K(() => true, "遠くで何かが、ちかりと光った。"), K(() => true, "泡がひとつ、ゆっくりと昇っていく。"), K(() => true, "海の静けさが、耳に心地いい。"),
                K(() => S.own[0] >= 10, "夜光虫たちが、ランタンのまわりで小さな輪をつくる。"), K(() => S.own[0] >= 100, "夜光虫の群れが、天の川みたいに流れていく。"),
                K(() => S.own[1] >= 1, "ウミホタルが青い煙を吐いた。驚かせてしまったかな。"), K(() => S.own[2] >= 1, "クシクラゲの虹が、暗闇に波をたてている。"),
                K(() => S.own[3] >= 25, "ホタルイカの群れが、海の中に星座をつくっている。"), K(() => S.own[4] >= 1, "チョウチンアンコウがこちらを見ている。光につられないように。"),
                K(() => S.own[5] >= 10, "サンゴがゆっくり明滅している。まるで寝息のよう。"), K(() => S.own[6] >= 1, "熱水噴出孔のまわりは、少しだけ温かい。"),
                K(() => S.own[7] >= 1, "沈んだ灯台のレンズが、ひとまわりした。"), K(() => S.own[8] >= 1, "鯨の歌が、海全体をふるわせた。"),
                K(() => S.own[9] >= 1, "どくん、と海の底が鳴った。"), K(() => S.own[10] >= 1, "下を向けば星空。上を向いても星空。"),
                K(() => S.own[11] >= 1, "巨大な瞳が、ゆっくりとまばたきをした。"), K(() => S.dives >= 1, "真珠の中で、前の海の光がゆらめいている。"),
                K(() => S.gold >= 1, "どこかで光魚が跳ねる音がした。"), K(() => GameCore.Depth(S.life) > 5000, "水圧でランタンの殻がきしむ。……気のせいだろうか。"),
                K(() => !string.IsNullOrEmpty(S.ch), "試練のさなか。海がいつもより冷たく感じる。"), K(() => S.clicks >= 1000, "ランタンが、あなたの手の温かさを覚えたようだ。"),
                K(() => D.lps >= 1e12, "あまりの明るさに、魚たちが朝と間違えて目を覚ました。"), K(() => GameCore.LocalHour(now) < 5, "地上はもう真夜中。深海はいつだって真夜中。"),
                K(() => S.end > 0, "海溝の底にも、光が届くようになった。")
            };
        }
        void TickerNext()
        {
            if (S.clicks < 3) return;
            if (tick == null) InitTick();
            var pool = new List<int>();
            for (int i = 0; i < tick.Count; i++) if (!tickLast.Contains(i) && tick[i].Key()) pool.Add(i);
            var pref = pool.Where(i => i >= 3).ToList();
            var src = pref.Count > 0 && Rnd() < .8 ? pref : pool;
            if (src.Count == 0) return;
            int pick = src[(int)(Rnd() * src.Count)];
            tickLast.Add(pick); if (tickLast.Count > 6) tickLast.RemoveAt(0);
            StartCoroutine(TickerFade(tick[pick].Value));
        }
        IEnumerator TickerFade(string s)
        {
            for (float t = 0; t < .6f; t += Time.unscaledDeltaTime) { tickerCg.alpha = Mathf.Min(tickerCg.alpha, .85f * (1 - t / .6f)); yield return null; }
            tickerTx.text = s;
            for (float t = 0; t < .6f; t += Time.unscaledDeltaTime) { tickerCg.alpha = .85f * t / .6f; yield return null; }
            tickerCg.alpha = .85f;
        }

        void Logic()
        {
            double t = GameState.NowMs();
            double dt = (t - now) / 1000; now = t;
            if (dt < 0) dt = 0;
            if (dt > 60)
            {
                double s2 = Math.Min(dt, D.offCap), g = GameCore.Tick(S, D, s2, now);
                if (g > 0 && dt > 300) Toast("離れていたあいだに", Tm(s2) + "で " + F(g) + " の光が集まった", "");
            }
            else GameCore.Tick(S, D, dt, now);
            DopaLogic(dt);
            // golden fish
            if (scene.fish == null && now >= S.nextGold && scene.W > 0 && S.ch != "k5") scene.SpawnFish();
            // auto
            if (now - lastAuto > 500)
            {
                lastAuto = now;
                if (GameCore.HasAuto(S, "u") && S.auto.u) BuyAllUps(true);
                if (GameCore.HasAuto(S, "p") && S.auto.p)
                {
                    for (int g = 0; g < 20; g++)
                    {
                        int best = -1; double bs = double.PositiveInfinity;
                        for (int i = 0; i < 12; i++)
                        {
                            if ((!Unlocked(i) && S.own[i - 1] == 0) || GameCore.Capped(S, D, i)) continue;
                            double c = GameCore.CostP(S, D, i, 1), sc = c / Math.Max(1e-9, D.each[i]);
                            if (c <= S.lux && sc < bs) { bs = sc; best = i; }
                        }
                        if (best < 0) break; GameCore.BuyP(S, D, best, 1); D = GameCore.Recalc(S);
                    }
                }
            }
            if (now - lastReq > 500) { lastReq = now; ReqTick(); }
            if (now >= nextTickMs) { nextTickMs = now + tickerSec * 1000; TickerNext(); }
            // trials
            var cdone = GameCore.CheckCh(S);
            if (cdone != null)
            {
                D = GameCore.Recalc(S); chSig = ""; upSig = ""; sfx.Ach();
                scene.Burst(scene.LX, scene.LY, Pal.Gold, 60, 1.8f); scene.pulse = 1;
                Modal("試練「" + cdone.n + "」を乗りこえた", Big(cdone.r) + "\n\nこの効果はずっと続きます。制限は解け、この潜航はそのまま続けられます。", new MBtn("つづける", "pri"));
            }
            // the bottom of the sea
            if (S.end > 0 && S.lb == 0 && S.loops > 0 && GameCore.Depth(S.life) >= 10994)
            {
                S.lb = 1; scene.Burst(scene.LX, scene.LY, Pal.Hex("#b6fff0"), 60, 1.8f); scene.pulse = 1; sfx.Ach();
                Toast("ふたたび海溝の底へ", (S.loops + 1) + "度目の海でも、光は底まで届いた。", "gl");
            }
            if (S.end <= 0 && GameCore.Depth(S.life) >= 10994)
            {
                S.end = now; S.endPlay = S.play; S.lb = 1; Save();
                Flash(); scene.Burst(scene.LX, scene.LY, Pal.Hex("#b6fff0"), 80, 2); scene.pulse = 1; sfx.Dive();
                Modal("海溝の底",
                    "深度 10,994 m。光の届かないはずの場所が、あなたの集めた光で満ちている。\n\n" +
                    "ランタンの奥で、何かがこちらを見て、ゆっくりと瞬いた。それはずっと昔から、ここで光を待っていたのかもしれない。\n\n" +
                    C("遊んだ時間", Pal.MutHex) + "  " + B(Tm(S.play)) + "\n" + C("潜航", Pal.MutHex) + "  " + B(S.dives + " 回") + "\n" + C("真珠", Pal.MutHex) + "  " + B(F(S.pE) + " 粒") + "\n" + C("実績", Pal.MutHex) + "  " + B(S.ach.Count + " / " + GameData.A.Count) + "\n\n" +
                    Small("ここで終わりではありません。潜航タブに「還流」が現れました。海ごと光を還して星砂を集めると、もう一度、より速く深みへ向かえます。"),
                    new MBtn("まだ光を集める", "pri"));
            }
            // achievements
            var got = GameCore.CheckAch(S, D, now);
            if (got.Count > 0)
            {
                D = GameCore.Recalc(S); sfx.Ach();
                foreach (var a in got.Take(3)) { newAch.Add(a.id); Toast(a.n, NumberFormat.Desc(a.d, S.set.fmt), "ach"); }
                if (got.Count > 3) Toast("ほかにも " + (got.Count - 3) + " 個の実績", "", "ach");
                if (S.set.tab != "ach") { unseen += got.Count; SetBadge("ach", unseen.ToString()); }
                achSig = "";
            }
            if (now - lastHist > histSampleSec * 1000) { lastHist = now; SampleHist(); }
            UpdAll(false);
            if (t - lastSaveMs > autosaveSec * 1000) { lastSaveMs = t; Save(); }
        }

        /// <summary>
        /// uGUI は押したボタンを「選択中」のまま残すので、初期設定では Space / Enter（決定）で
        /// 同じボタンがもう一度押されてしまう（生物の購入や「すべてのデータを消す」など）。入力欄以外は選択を外す。
        /// </summary>
        void DropButtonSelection()
        {
            var es = EventSystem.current; if (es == null) return;
            var sel = es.currentSelectedGameObject;
            if (sel != null && sel.GetComponent<InputField>() == null) es.SetSelectedGameObject(null);
        }

        void HandleKeys()
        {
            bool esc = false, space = false, tab = false, shift = false, buyAll = false, mute = false, help = false, full = false; int k = -1;
#if ENABLE_LEGACY_INPUT_MANAGER
            esc = Input.GetKeyDown(KeyCode.Escape);
            KeyCode[] keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus, KeyCode.Equals };
            for (int i = 0; i < keys.Length; i++) if (Input.GetKeyDown(keys[i])) { k = i; break; }
            space = Input.GetKeyDown(KeyCode.Space); tab = Input.GetKeyDown(KeyCode.Tab); buyAll = Input.GetKeyDown(KeyCode.B); mute = Input.GetKeyDown(KeyCode.M);
            help = Input.GetKeyDown(KeyCode.F1); full = Input.GetKeyDown(KeyCode.F11);
            shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool mod = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.LeftCommand);
#elif ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current; bool mod = false;
            if (kb != null)
            {
                esc = kb.escapeKey.wasPressedThisFrame;
                UnityEngine.InputSystem.Controls.KeyControl[] keys = { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key, kb.digit0Key, kb.minusKey, kb.equalsKey };
                for (int i = 0; i < keys.Length; i++) if (keys[i].wasPressedThisFrame) { k = i; break; }
                space = kb.spaceKey.wasPressedThisFrame; tab = kb.tabKey.wasPressedThisFrame; buyAll = kb.bKey.wasPressedThisFrame; mute = kb.mKey.wasPressedThisFrame;
                help = kb.f1Key.wasPressedThisFrame; full = kb.f11Key.wasPressedThisFrame;
                shift = kb.shiftKey.isPressed;
                mod = kb.ctrlKey.isPressed || kb.altKey.isPressed;
            }
#else
            bool mod = false;
#endif
            if (esc && modalOpen) { CloseModal(); return; }
            if (full) { ToggleFullscreen(); return; }
            if (mod || modalOpen || draftOpen) return;
            var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (sel != null && sel.GetComponent<InputField>() != null) return;
            if (help) { ShowHelp(); return; }
            if (space) { DoClick(scene.LX, scene.LY - scene.LR * .2f); return; }
            if (tab)
            {
                int cur = Array.IndexOf(TABS, string.IsNullOrEmpty(S.set.tab) ? "life" : S.set.tab);
                SetTab(TABS[((cur < 0 ? 0 : cur) + (shift ? TABS.Length - 1 : 1)) % TABS.Length]);
                return;
            }
            if (buyAll) { if (BuyAllUps(false) == 0) sfx.No(); return; }
            if (mute) { ToggleSound(); return; }
            if (k >= 0 && prow[k].go.activeSelf && Unlocked(k)) ClickProducer(k);
        }

        // ================= window & background =================
        const string PREF_MUTE_BG = "DeepSeaLantern.muteInBackground";
        bool MuteInBackground { get { return PlayerPrefs.GetInt(PREF_MUTE_BG, 1) == 1; } set { PlayerPrefs.SetInt(PREF_MUTE_BG, value ? 1 : 0); PlayerPrefs.Save(); } }
        int baseVSync = -1;
        static bool IsWindowed { get { return Screen.fullScreenMode == FullScreenMode.Windowed; } }
        void ToggleFullscreen()
        {
            if (Application.isMobilePlatform) return;
            var r = Screen.currentResolution;
            if (IsWindowed) Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Mathf.RoundToInt(r.width * .75f), Mathf.RoundToInt(r.height * .75f), FullScreenMode.Windowed);
            if (optFullT != null) optFullT.text = (IsWindowed ? "■ " : "□ ") + "フルスクリーン（F11）"; // 切り替えは次のフレームで反映されるので、先に表示だけ変える
        }
        /// <summary>裏に回ったら描画を落とし、必要なら音を消す。光の計算は実時間なので進み具合は変わらない</summary>
        void ApplyFocus(bool focus)
        {
            if (baseVSync < 0) baseVSync = QualitySettings.vSyncCount;
            if (focus) { QualitySettings.vSyncCount = baseVSync; Application.targetFrameRate = activeFps; }
            else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = backgroundFps; }
            AudioListener.volume = !focus && MuteInBackground ? 0f : 1f;
        }

        // ================= save =================
        void AfterLoad()
        {
            D = GameCore.Recalc(S);
            InvalidateViews(); lastZone = "";
            hist.Clear(); lastHist = 0;
            scene.ResetAgents();
            SyncSeg(); SyncSettings(); SetTab(string.IsNullOrEmpty(S.set.tab) ? "life" : S.set.tab);
            hintCg.alpha = S.clicks >= 3 ? 0 : 1;
            DopaAfterLoad();
        }
        /// <summary>一覧の「作り直し」の印をまとめて消す（次の更新で全部組み直される）</summary>
        void InvalidateViews()
        {
            upSig = ""; treeSig = ""; achSig = ""; kSig = ""; chSig = ""; skinSig = ""; dexKey = ""; dlogSig = ""; mixKey = ""; relicSig = ""; relicHudSig = "";
        }
        void Save()
        {
            if (S == null) return;
            try
            {
                S.last = GameState.NowMs();
                string tmp = SavePath + ".tmp", bak = SavePath + ".bak";
                File.WriteAllText(tmp, SaveCodec.ToJson(S));
                if (!File.Exists(SavePath)) File.Move(tmp, SavePath);
                else
                {
                    // 本体を消してから移すと、そのあいだに落ちたときにセーブがなくなる。
                    // File.Replace で入れ替え、前回の分は .bak に残す（使えない環境では同じことを手で行う）。
                    try { File.Replace(tmp, SavePath, bak, true); }
                    catch (Exception)
                    {
                        File.Copy(SavePath, bak, true);
                        File.Delete(SavePath);
                        File.Move(tmp, SavePath);
                    }
                }
                if (savedAt != null) savedAt.text = "保存しました（" + DateTime.Now.ToString("HH:mm:ss") + "）";
            }
            catch (Exception e) { Debug.LogWarning("深海ランタン: 保存できませんでした " + e.Message); }
        }
        /// <summary>
        /// 本体 → .bak（ひとつ前）→ .tmp（書きかけ）の順に読む。本体が読めなかったときは、
        /// 自動保存で上書きされる前に *.corrupt-日時 として残し、notice で知らせる。
        /// </summary>
        GameState LoadSave(double nowMs, out string notice)
        {
            notice = null;
            bool mainBroken = false; string keptAs = null;
            string[] paths = { SavePath, SavePath + ".bak", SavePath + ".tmp" };
            foreach (var p in paths)
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var st = SaveCodec.FromJson(File.ReadAllText(p), nowMs);
                    if (st != null)
                    {
                        if (p != SavePath)
                            notice = (mainBroken ? "セーブファイルが壊れていたので、" : "セーブファイルが見つからなかったので、") +
                                "ひとつ前に保存した内容から再開しました。" + (keptAs != null ? "\n\n" + Small("壊れていたファイルは " + keptAs + " として残してあります。") : "");
                        return st;
                    }
                }
                catch (Exception e) { Debug.LogWarning("深海ランタン: セーブを読めませんでした（" + Path.GetFileName(p) + "） " + e.Message); }
                if (p == SavePath)
                {
                    mainBroken = true;
                    try { keptAs = Path.GetFileName(SavePath) + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"); File.Copy(SavePath, Path.Combine(Application.persistentDataPath, keptAs), true); }
                    catch (Exception e) { keptAs = null; Debug.LogWarning("深海ランタン: 壊れたセーブを残せませんでした " + e.Message); }
                }
            }
            if (mainBroken)
                notice = "セーブファイルを読めなかったので、新しく始めました。" +
                    (keptAs != null ? "\n\n" + Small("元のファイルは " + keptAs + " として残してあります（設定タブの「保存先を開く」から見られます）。") : "");
            return null;
        }
        void OnApplicationPause(bool paused) { if (paused && started) Save(); }
        void OnApplicationFocus(bool focus) { if (!focus && started) Save(); ApplyFocus(focus); }
        void OnApplicationQuit() { if (started) Save(); }

        // ================= help =================
        void ShowHelp()
        {
            Modal("遊び方",
                Item(1, "ランタンに触れる", "クラゲのランタンをクリック（タップ）すると光が集まる。") +
                Item(2, "生き物を迎える", "光で発光生物を増やすと、毎秒ひとりでに光が集まる。「効率がいい」印が目安。") +
                Item(3, "強化を買う", "生き物が増えると強化が現れる。光をまとめて何倍にもしてくれる。") +
                Item(4, "幻の光魚", "ときどき金色の魚が泳いでくる。つかまえると光が大きく増える。まれに虹色の魚も。") +
                Item(5, "潜航する", "累計の光で真珠が手に入る。潜り直すと最初からだが、真珠1粒ごとに光が増え、深淵の記憶も覚えられる。") +
                Item(6, "依頼", "1回潜ると、ときどき依頼が届く。果たすと光のお礼がもらえる。") +
                Item(7, "試練と海溝の底", "5回潜ると試練が開く。目指すは深度 10,994 m。") +
                Item(8, "還流", "海溝の底に着くと開く。海ごと光を還して星砂を集め、星座を結ぶ。余った星砂は星の灯台に。") +
                Item(9, "コンボと会心", "続けて触れるとコンボが伸び、光が最大3倍に（遺物で上限が伸びる）。たまに会心が出ると ×10。") +
                Item(10, "深海の大発光", "触れたり待ったりするとゲージがたまり、満タンで大発光。20秒間、光もクリックも ×5。ときどき大潮などの臨時イベントも起きる。") +
                Item(11, "遺物とレア個体", "この潜航で集めた光が節目に届くと、遺物を3つから1つ選べる（潜航で消える）。光輪をまとったレア個体はつかまえると大きな光。光輪の色が珍しさのしるし。") +
                Small("キーボード：遺物を選ぶ画面では 1〜3 で選ぶ ／ Space でランタンに触れる ／ 1〜0、-、= で上から順に生き物を迎える ／ B で強化をまとめ買い ／ Tab でタブ切り替え ／ M で音のオン・オフ ／ F1 でこの画面 ／ F11 でフルスクリーン ／ Esc で閉じる") + "\n" +
                Small("閉じていても光はたまります。進み具合はこの端末に自動で保存されます。"),
                new MBtn("とじる", "pri"));
        }
        static string Item(int n, string title, string body) { return n + ". " + C(B(title), Pal.GlowHex) + "\n" + body + "\n\n"; }

        // ================= modal =================
        public class MBtn
        {
            public string label, cls; public bool keep; public Action<Button, Text> fn;
            public MBtn(string label, string cls = "", Action<Button, Text> fn = null) { this.label = label; this.cls = cls; this.fn = fn; }
        }
        GameObject modalRoot; Text mTitle, mBody; Transform mActions; bool modalOpen;
        readonly Queue<Action> modalQueue = new Queue<Action>();
        void BuildModal()
        {
            var ov = UIKit.Img(overlayRt, "Modal", UIKit.White, new Color(0, .02f, .03f, .72f), true); UIKit.Stretch(ov.rectTransform); modalRoot = ov.gameObject;
            var card = UIKit.Img(ov.transform, "Card", UIKit.Round, Pal.Hex("#05222c")); UIKit.Outline(card.gameObject, Pal.Line2);
            var crt = card.rectTransform; crt.anchorMin = crt.anchorMax = new Vector2(.5f, .5f); crt.pivot = new Vector2(.5f, .5f); crt.sizeDelta = new Vector2(680, 0);
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(30, 30, 26, 24); v.spacing = 16; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fit = card.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            mTitle = UIKit.Txt(card.transform, "", 28, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            mBody = UIKit.Txt(card.transform, "", 18, Pal.Hex("#d6efea"));
            var act = Row(card.transform, 10); act.childAlignment = TextAnchor.MiddleRight; mActions = act.transform;
            modalRoot.SetActive(false);
        }
        void Modal(string title, string body, params MBtn[] btns)
        {
            Action show = () =>
            {
                modalOpen = true; modalRoot.SetActive(true); modalRoot.transform.SetAsLastSibling();
                mTitle.text = title; mBody.text = body; Clear(mActions);
                var spacer = UIKit.RT("Space", mActions); UIKit.LE(spacer, 0, 0, 0, 0, 1);
                foreach (var mb in btns)
                {
                    var m = mb; Text tx = null; Button btn = null;
                    btn = SmallBtn(mActions, m.label, () =>
                    {
                        if (!m.keep) CloseModal();
                        if (m.fn != null) m.fn(btn, tx);
                    }, out tx, m.cls == "pri", 19);
                    if (m.cls == "warn") btn.GetComponent<Image>().color = Pal.Hex("#6a1f28");
                    UIKit.LE(btn, 130, 50, Mathf.Max(140, m.label.Length * 22 + 40), 50);
                }
            };
            if (modalOpen) modalQueue.Enqueue(show); else show();
        }
        void CloseModal()
        {
            modalOpen = false; modalRoot.SetActive(false);
            if (modalQueue.Count > 0) modalQueue.Dequeue()();
        }

        // ================= toasts & flash =================
        void Toast(string title, string body, string kind)
        {
            Color edge = kind == "gold" ? Pal.Gold : kind == "ach" ? Pal.Gold : kind == "gl" ? Pal.Hex("#c8a6ff") : Pal.Glow;
            var im = UIKit.Img(toastRoot, "Toast", UIKit.Round8, Pal.Hex("#05252f", .96f)); UIKit.Outline(im.gameObject, Pal.A(edge, .6f));
            var v = im.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(18, 18, 12, 12); v.spacing = 2; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;
            UIKit.Txt(im.transform, (kind == "ach" ? "★ " : "") + title, 19, kind == "gold" || kind == "ach" ? Pal.Gold : Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!string.IsNullOrEmpty(body)) UIKit.Txt(im.transform, body, 16, Pal.Hex("#cfe6e2"));
            var cg = im.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            toasts.Add(im.gameObject);
            while (toasts.Count > 4) { var o = toasts[0]; toasts.RemoveAt(0); if (o != null) Destroy(o); }
            StartCoroutine(ToastLife(im.gameObject, cg, string.IsNullOrEmpty(body) ? 3f : 4.6f));
        }
        IEnumerator ToastLife(GameObject go, CanvasGroup cg, float life)
        {
            for (float t = 0; t < .25f; t += Time.unscaledDeltaTime) { if (go == null) yield break; cg.alpha = t / .25f; yield return null; }
            if (go == null) yield break; cg.alpha = 1;
            yield return new WaitForSecondsRealtime(life);
            for (float t = 0; t < .4f; t += Time.unscaledDeltaTime) { if (go == null) yield break; cg.alpha = 1 - t / .4f; yield return null; }
            toasts.Remove(go); if (go != null) Destroy(go);
        }
        void Flash() { StopCoroutine("FlashAnim"); StartCoroutine("FlashAnim"); }
        /// <summary>潜航・還流の演出。シーンに Timeline があればカメラが沈むカットシーン、なければ白い光</summary>
        void DiveFx() { if (rig == null || !rig.PlayDive()) Flash(); }
        IEnumerator FlashAnim()
        {
            flashImg.gameObject.SetActive(true); flashImg.transform.SetAsLastSibling();
            var c = flashImg.color;
            for (float t = 0; t < .8f; t += Time.unscaledDeltaTime) { c.a = .95f * t / .8f; flashImg.color = c; yield return null; }
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime) { c.a = .95f * (1 - t); flashImg.color = c; yield return null; }
            c.a = 0; flashImg.color = c; flashImg.gameObject.SetActive(false);
        }
        IEnumerator After(float sec, Action a) { yield return new WaitForSecondsRealtime(sec); a(); }
    }

    /// <summary>虹色の見本：色相をゆっくり回す</summary>
    public class RainbowTint : MonoBehaviour
    {
        Graphic g;
        void Awake() { g = GetComponent<Graphic>(); }
        void Update() { if (g != null) g.color = Color.HSVToRGB((Time.unscaledTime / 9f) % 1f, .55f, 1f); }
    }
}
