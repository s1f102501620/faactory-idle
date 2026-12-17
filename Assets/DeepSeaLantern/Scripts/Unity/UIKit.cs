// 深海ランタン — uGUI をコードから組み立てるための小さな道具箱
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeepSeaLantern
{
    public static class Pal
    {
        public static readonly Color Bg = Hex("#021118");
        public static readonly Color Panel = Hex("#04202a");
        public static readonly Color Panel2 = Hex("#062b37");
        public static readonly Color Top = Hex("#021017");
        public static readonly Color Line = new Color(125 / 255f, 249 / 255f, 228 / 255f, 0.14f);
        public static readonly Color Line2 = new Color(125 / 255f, 249 / 255f, 228 / 255f, 0.3f);
        public static readonly Color Ink = Hex("#e3fbf6");
        public static readonly Color Mut = Hex("#8fb7b2");
        public static readonly Color Glow = Hex("#7df9e4");
        public static readonly Color Coral = Hex("#ff8a6b");
        public static readonly Color Gold = Hex("#ffd36b");
        public static readonly Color Pearl = Hex("#f3eefc");
        public static readonly Color Bad = Hex("#ff7a85");
        public const string GoldHex = "#ffd36b", BadHex = "#ff7a85", GlowHex = "#7df9e4", MutHex = "#8fb7b2", InkHex = "#e3fbf6";

        // ColorUtility.TryParseHtmlString は MonoBehaviour のコンストラクタ（フィールド初期化子）や
        // 静的初期化からは呼べず UnityException になるため、Unity API を使わずに自前で読む。
        // 対応: #rgb / #rrggbb / #rrggbbaa（先頭の # は省略可）。読めなければ白。
        public static Color Hex(string h, float a = 1f)
        {
            Color c = Color.white;
            if (!string.IsNullOrEmpty(h))
            {
                string s = h[0] == '#' ? h.Substring(1) : h;
                if (s.Length == 3) s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
                uint v;
                if ((s.Length == 6 || s.Length == 8) &&
                    uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v))
                {
                    if (s.Length == 6) v = (v << 8) | 0xFF;
                    c = new Color(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
                }
            }
            c.a = a; return c;
        }
        public static Color A(Color c, float a) { c.a = a; return c; }
    }

    /// <summary>押した瞬間に呼ばれるボタン（ランタン用）</summary>
    public class PointerDownRelay : MonoBehaviour, IPointerDownHandler
    {
        public Action<PointerEventData> onDown;
        public void OnPointerDown(PointerEventData e) { if (onDown != null) onDown(e); }
    }

    /// <summary>ポインタの位置を知らせる（深淵の瞳が追う）</summary>
    // IPointerMoveHandler は Unity 2021.2 以降にしかないので、入っている間は毎フレーム位置を読む
    public class PointerTracker : MonoBehaviour, IPointerExitHandler, IPointerEnterHandler
    {
        [NonSerialized] public Vector2? screenPos;
        bool inside;
        public void OnPointerEnter(PointerEventData e) { inside = true; screenPos = e.position; }
        public void OnPointerExit(PointerEventData e) { inside = false; screenPos = null; }
        void Update()
        {
            if (!inside) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            screenPos = (Vector2)Input.mousePosition;
#elif ENABLE_INPUT_SYSTEM
            var m = UnityEngine.InputSystem.Pointer.current;
            if (m != null) screenPos = m.position.ReadValue();
#endif
        }
    }

    public static class UIKit
    {
        static Font font;
        static Sprite round, round8, circle, white, glow, ring;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                string[] names = { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "BIZ UDPGothic", "MS UI Gothic", "MS Gothic", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP", "Noto Sans JP", "Arial Unicode MS" };
                try { font = Font.CreateDynamicFontFromOSFont(names, 32); } catch (Exception) { font = null; }
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { }
                    if (font == null) try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { }
                }
                return font;
            }
        }

        // ---------- sprites ----------
        public static Sprite White { get { if (white == null) white = Sprite.Create(Tex(4, 4, (x, y) => Color.white), new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 100); return white; } }
        public static Sprite Round { get { if (round == null) round = RoundRect(64, 18); return round; } }
        public static Sprite Round8 { get { if (round8 == null) round8 = RoundRect(32, 8); return round8; } }
        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    int n = 128; float r = n / 2f;
                    circle = Sprite.Create(Tex(n, n, (x, y) => { float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r)); return new Color(1, 1, 1, Mathf.Clamp01(r - 1 - d + .5f)); }), new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
                }
                return circle;
            }
        }
        /// <summary>ブラウザ版 glow() と同じ：中心25%まで不透明、外へ向かって透明に</summary>
        public static Sprite Glow
        {
            get
            {
                if (glow == null)
                {
                    int n = 128; float r = n / 2f;
                    glow = Sprite.Create(Tex(n, n, (x, y) =>
                    {
                        float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r)) / r;
                        float a = d < .25f ? 1 : Mathf.Clamp01(1 - (d - .25f) / .75f);
                        return new Color(1, 1, 1, a * a);
                    }), new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
                }
                return glow;
            }
        }
        public static Sprite Ring
        {
            get
            {
                if (ring == null)
                {
                    int n = 256; float r = n / 2f;
                    ring = Sprite.Create(Tex(n, n, (x, y) =>
                    {
                        float d = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
                        return new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(d - (r - 6)) / 3f));
                    }), new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
                }
                return ring;
            }
        }

        public static Texture2D Tex(int w, int h, Func<int, int, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px); t.Apply(); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            return t;
        }

        static Sprite RoundRect(int n, int rad)
        {
            var t = Tex(n, n, (x, y) =>
            {
                float cx = Mathf.Clamp(x + .5f, rad, n - rad), cy = Mathf.Clamp(y + .5f, rad, n - rad);
                float d = Mathf.Sqrt((x + .5f - cx) * (x + .5f - cx) + (y + .5f - cy) * (y + .5f - cy));
                return new Color(1, 1, 1, Mathf.Clamp01(rad - d + .5f));
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(rad + 1, rad + 1, rad + 1, rad + 1));
        }

        // ---------- objects ----------
        public static RectTransform RT(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>左上を原点（y は下向き）として配置するための設定</summary>
        public static RectTransform TopLeft(RectTransform rt, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = pivot;
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sp, Color c, bool raycast = false)
        {
            var rt = RT(name, parent);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sp; im.color = c; im.raycastTarget = raycast;
            if (sp != null && sp.border != Vector4.zero) im.type = Image.Type.Sliced;
            return im;
        }

        public static Text Txt(Transform parent, string s, int size, Color c, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = RT("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.color = c; t.alignment = anchor; t.fontStyle = style;
            t.text = s; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            return t;
        }

        public static Button Btn(Transform parent, string label, int size, Action onClick, out Text text, Color? bg = null, float minH = 52)
        {
            var im = Img(parent, "Button", Round8, bg ?? Pal.Panel2, true);
            var b = im.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None }; // キーボードの矢印で見えない選択が動かないように
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cb.pressedColor = new Color(.85f, .85f, .85f); cb.disabledColor = new Color(1, 1, 1, .45f); cb.fadeDuration = .06f; b.colors = cb;
            Outline(im.gameObject, Pal.Line2);
            text = Txt(im.transform, label, size, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(text.rectTransform, 12, 4, 12, 4);
            var le = im.gameObject.AddComponent<LayoutElement>(); le.minHeight = minH; le.preferredHeight = minH;
            le.preferredWidth = Mathf.Max(minH * 1.6f, label.Length * size + 36);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static Button Btn(Transform parent, string label, int size, Action onClick, Color? bg = null, float minH = 52)
        {
            Text t; return Btn(parent, label, size, onClick, out t, bg, minH);
        }

        public static void Outline(GameObject go, Color c)
        {
            var o = go.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = c; o.effectDistance = new Vector2(1, -1); o.useGraphicAlpha = true;
        }

        public static VerticalLayoutGroup VList(Transform parent, string name, float spacing, RectOffset pad = null)
        {
            var rt = RT(name, parent);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.padding = pad ?? new RectOffset(0, 0, 0, 0);
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HList(Transform parent, string name, float spacing, RectOffset pad = null)
        {
            var rt = RT(name, parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.padding = pad ?? new RectOffset(0, 0, 0, 0);
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.MiddleLeft;
            return h;
        }

        public static LayoutElement LE(Component c, float minW = -1, float minH = -1, float prefW = -1, float prefH = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.minWidth = minW; le.minHeight = minH; le.preferredWidth = prefW; le.preferredHeight = prefH; le.flexibleWidth = flexW; le.flexibleHeight = flexH;
            return le;
        }

        /// <summary>縦スクロールする領域を作り、中身を並べる VerticalLayoutGroup を返す</summary>
        public static VerticalLayoutGroup Scroll(Transform parent, string name, out ScrollRect sr)
        {
            var root = Stretch(RT(name, parent));
            var bg = root.gameObject.AddComponent<Image>(); bg.color = new Color(0, 0, 0, 0); bg.raycastTarget = true;
            sr = root.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40; sr.inertia = true;
            var vp = Stretch(RT("Viewport", root));
            vp.gameObject.AddComponent<RectMask2D>();
            var content = RT("Content", vp);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.offsetMin = new Vector2(0, 0); content.offsetMax = new Vector2(0, 0);
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.padding = new RectOffset(22, 22, 18, 36); v.spacing = 12;
            var f = content.gameObject.AddComponent<ContentSizeFitter>(); f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp; sr.content = content;
            return v;
        }

        /// <summary>細い進み具合のバー。戻り値の Image の幅を 0〜1 で変える</summary>
        public static RectTransform Bar(Transform parent, float h, Color back, Color fill, out RectTransform fillRt)
        {
            var bg = Img(parent, "Bar", Round8, back);
            LE(bg, -1, h, -1, h);
            var f = Img(bg.transform, "Fill", Round8, fill);
            fillRt = f.rectTransform;
            fillRt.anchorMin = new Vector2(0, 0); fillRt.anchorMax = new Vector2(0, 1); fillRt.pivot = new Vector2(0, .5f);
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            return bg.rectTransform;
        }
        public static void SetBar(RectTransform fill, float p) { fill.anchorMax = new Vector2(Mathf.Clamp01(p), 1); }

        public static Slider MakeSlider(Transform parent, float value, Action<float> onChange)
        {
            var root = RT("Slider", parent);
            LE(root, 200, 36, 320, 36);
            var s = root.gameObject.AddComponent<Slider>();
            var bg = Img(root, "Back", Round8, Pal.A(Color.white, .12f)); Stretch(bg.rectTransform, 0, 13, 0, 13);
            var fa = Stretch(RT("FillArea", root), 8, 13, 8, 13);
            var fill = Img(fa, "Fill", Round8, Pal.Glow); fill.rectTransform.sizeDelta = Vector2.zero;
            var ha = Stretch(RT("HandleArea", root), 12, 0, 12, 0);
            var handle = Img(ha, "Handle", Circle, Pal.Ink, true); handle.rectTransform.sizeDelta = new Vector2(28, 0);
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.minValue = 0; s.maxValue = 1; s.value = value;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        public static string Esc(string s) { return s ?? ""; }
        public static string Col(string s, string hex) { return "<color=" + hex + ">" + s + "</color>"; }
    }
}
