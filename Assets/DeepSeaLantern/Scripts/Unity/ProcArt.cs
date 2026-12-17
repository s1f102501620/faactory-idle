// 深海ランタン — 生き物やランタンの絵を、起動時にCPUで描いてスプライトにする
// （ブラウザ版の canvas 描画を、止まった1コマの絵として移したもの。動きは SeaScene で付ける）
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSeaLantern
{
    /// <summary>2倍で描いて縮める、ごく小さなソフトウェア描画器（y は下向き）</summary>
    public class Raster
    {
        public readonly int W, H; // 内部（2倍）の大きさ
        readonly float[] r, g, b, a;
        // 単位 → 内部ピクセル
        readonly float k, x0, y0;

        public Raster(float ux0, float ux1, float uy0, float uy1, float pxPerUnit)
        {
            k = pxPerUnit * 2; x0 = ux0; y0 = uy0;
            W = Mathf.Max(4, Mathf.CeilToInt((ux1 - ux0) * k / 2) * 2);
            H = Mathf.Max(4, Mathf.CeilToInt((uy1 - uy0) * k / 2) * 2);
            r = new float[W * H]; g = new float[W * H]; b = new float[W * H]; a = new float[W * H];
        }

        public Vector2 Pivot { get { return new Vector2((0 - x0) * k / W, 1 - (0 - y0) * k / H); } }
        float PX(float x) { return (x - x0) * k; }
        float PY(float y) { return (y - y0) * k; }
        float UX(float px) { return px / k + x0; }
        float UY(float py) { return py / k + y0; }

        void Over(int i, Color c, float al)
        {
            if (al <= 0.0005f) return;
            if (al > 1) al = 1;
            float da = a[i], oa = al + da * (1 - al);
            if (oa <= 0) return;
            r[i] = (c.r * al + r[i] * da * (1 - al)) / oa;
            g[i] = (c.g * al + g[i] * da * (1 - al)) / oa;
            b[i] = (c.b * al + b[i] * da * (1 - al)) / oa;
            a[i] = oa;
        }

        void Box(float ux0, float uy0, float ux1, float uy1, out int ix0, out int iy0, out int ix1, out int iy1)
        {
            ix0 = Mathf.Clamp(Mathf.FloorToInt(PX(ux0)) - 1, 0, W - 1); ix1 = Mathf.Clamp(Mathf.CeilToInt(PX(ux1)) + 1, 0, W - 1);
            iy0 = Mathf.Clamp(Mathf.FloorToInt(PY(uy0)) - 1, 0, H - 1); iy1 = Mathf.Clamp(Mathf.CeilToInt(PY(uy1)) + 1, 0, H - 1);
        }

        /// <summary>色を位置ごとに決めて塗る（多角形、偶奇規則）</summary>
        public void FillPoly(List<Vector2> pts, Func<float, float, Color> shader)
        {
            if (pts.Count < 3) return;
            float mnx = 1e9f, mny = 1e9f, mxx = -1e9f, mxy = -1e9f;
            foreach (var p in pts) { mnx = Mathf.Min(mnx, p.x); mny = Mathf.Min(mny, p.y); mxx = Mathf.Max(mxx, p.x); mxy = Mathf.Max(mxy, p.y); }
            int ix0, iy0, ix1, iy1; Box(mnx, mny, mxx, mxy, out ix0, out iy0, out ix1, out iy1);
            int n = pts.Count;
            var px = new float[n]; var py = new float[n];
            for (int i = 0; i < n; i++) { px[i] = PX(pts[i].x); py[i] = PY(pts[i].y); }
            var xs = new List<float>();
            for (int y = iy0; y <= iy1; y++)
            {
                float sy = y + .5f; xs.Clear();
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    if ((py[i] > sy) != (py[j] > sy)) xs.Add(px[i] + (sy - py[i]) / (py[j] - py[i]) * (px[j] - px[i]));
                }
                xs.Sort();
                for (int q = 0; q + 1 < xs.Count; q += 2)
                {
                    int xa = Mathf.Max(ix0, Mathf.CeilToInt(xs[q] - .5f)), xb = Mathf.Min(ix1, Mathf.FloorToInt(xs[q + 1] - .5f));
                    for (int x = xa; x <= xb; x++)
                    {
                        var c = shader(UX(x + .5f), UY(sy));
                        Over(y * W + x, c, c.a);
                    }
                }
            }
        }
        public void FillPoly(List<Vector2> pts, Color c) { FillPoly(pts, (x, y) => c); }

        public void FillEllipse(float cx, float cy, float rx, float ry, float rot, Func<float, float, Color> shader)
        {
            var pts = new List<Vector2>();
            int n = 64; float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            for (int i = 0; i < n; i++)
            {
                float an = i * Mathf.PI * 2 / n, ex = Mathf.Cos(an) * rx, ey = Mathf.Sin(an) * ry;
                pts.Add(new Vector2(cx + ex * cr - ey * sr, cy + ex * sr + ey * cr));
            }
            FillPoly(pts, shader);
        }
        public void FillEllipse(float cx, float cy, float rx, float ry, float rot, Color c) { FillEllipse(cx, cy, rx, ry, rot, (x, y) => c); }
        public void FillCircle(float cx, float cy, float rr, Color c) { FillEllipse(cx, cy, rr, rr, 0, c); }

        /// <summary>太さのある折れ線（丸い端）</summary>
        public void Stroke(List<Vector2> pts, float w, Color c)
        {
            if (pts.Count < 2) return;
            float hw = Mathf.Max(0.5f, w * k / 2);
            for (int s = 0; s + 1 < pts.Count; s++)
            {
                float ax = PX(pts[s].x), ay = PY(pts[s].y), bx = PX(pts[s + 1].x), by = PY(pts[s + 1].y);
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ax, bx) - hw - 1), 0, W - 1), ix1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ax, bx) + hw + 1), 0, W - 1);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ay, by) - hw - 1), 0, H - 1), iy1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ay, by) + hw + 1), 0, H - 1);
                float dx = bx - ax, dy = by - ay, ll = dx * dx + dy * dy;
                for (int y = iy0; y <= iy1; y++)
                    for (int x = ix0; x <= ix1; x++)
                    {
                        float qx = x + .5f - ax, qy = y + .5f - ay;
                        float t = ll > 0 ? Mathf.Clamp01((qx * dx + qy * dy) / ll) : 0;
                        float ex = qx - t * dx, ey = qy - t * dy, d = Mathf.Sqrt(ex * ex + ey * ey);
                        float cov = Mathf.Clamp01(hw - d + .5f);
                        if (cov <= 0) continue;
                        int i = y * W + x;
                        // 同じ線を重ねて濃くならないよう、既存より濃いときだけ塗る（近似）
                        Over(i, c, c.a * cov * (s > 0 && t < 0.02f ? 0.5f : 1));
                    }
            }
        }

        /// <summary>ブラウザ版 dot()：中心25%まで不透明で外へ消える光</summary>
        public void Glow(float cx, float cy, float rr, Color c, float al)
        {
            if (al <= 0 || rr <= 0) return;
            int ix0, iy0, ix1, iy1; Box(cx - rr, cy - rr, cx + rr, cy + rr, out ix0, out iy0, out ix1, out iy1);
            float pcx = PX(cx), pcy = PY(cy), pr = rr * k;
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = x + .5f - pcx, dy = y + .5f - pcy, d = Mathf.Sqrt(dx * dx + dy * dy) / pr;
                    if (d >= 1) continue;
                    float f = d < .25f ? 1 : 1 - (d - .25f) / .75f;
                    Over(y * W + x, c, Mathf.Min(1, al) * f * f);
                }
        }

        public void Rect(float x, float y, float w, float h, Color c)
        {
            FillPoly(new List<Vector2> { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, c);
        }

        public Sprite ToSprite(string name = "art")
        {
            int w = W / 2, h = H / 2;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sr = 0, sg = 0, sb = 0, sa = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        int i = (y * 2 + (q >> 1)) * W + x * 2 + (q & 1);
                        sr += r[i] * a[i]; sg += g[i] * a[i]; sb += b[i] * a[i]; sa += a[i];
                    }
                    var c = sa > 0 ? new Color(sr / sa, sg / sa, sb / sa, sa / 4) : new Color(0, 0, 0, 0);
                    px[(h - 1 - y) * w + x] = c; // y を上向きへ
                }
            tex.SetPixels(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear; tex.name = name;
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), Pivot, 100, 0, SpriteMeshType.FullRect);
            sp.name = name;
            return sp;
        }

        // ---------- curve helpers ----------
        public static void Quad(List<Vector2> l, Vector2 p0, Vector2 c, Vector2 p1, int n = 14)
        {
            for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; l.Add(u * u * p0 + 2 * u * t * c + t * t * p1); }
        }
        public static void Cubic(List<Vector2> l, Vector2 p0, Vector2 c1, Vector2 c2, Vector2 p1, int n = 20)
        {
            for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; l.Add(u * u * u * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * p1); }
        }
    }

    public class CreatureArt
    {
        public Sprite sprite;
        public Vector2 pivot;      // 0..1
        public Vector2 sizeUnits;  // 1単位 = 生き物の大きさ s
    }

    public static class ProcArt
    {
        static Color C(string h, float a = 1) { return Pal.Hex(h, a); }
        static Color Rgba(int r, int g, int b, float a) { return new Color(r / 255f, g / 255f, b / 255f, a); }
        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        static Color Lerp3(float t, Color c0, float s1, Color c1, Color c2)
        {
            t = Mathf.Clamp01(t);
            return t < s1 ? Color.Lerp(c0, c1, t / s1) : Color.Lerp(c1, c2, (t - s1) / (1 - s1));
        }

        static CreatureArt Make(Raster R, float x0, float x1, float y0, float y1, string name)
        {
            return new CreatureArt { sprite = R.ToSprite(name), pivot = R.Pivot, sizeUnits = new Vector2(x1 - x0, y1 - y0) };
        }

        // ---------- creatures (t = 0.6 の1コマ) ----------
        public static CreatureArt Noc()
        {
            float x0 = -5, x1 = 5, y0 = -5, y1 = 5; var R = new Raster(x0, x1, y0, y1, 12);
            R.Glow(0, 0, 5, C("#7df9e4"), .63f); R.Glow(0, 0, 1.4f, C("#e8fffb"), .95f);
            return Make(R, x0, x1, y0, y1, "noc");
        }

        public static CreatureArt Ost()
        {
            float x0 = -7.4f, x1 = 3, y0 = -5, y1 = 5; var R = new Raster(x0, x1, y0, y1, 14);
            R.Glow(-2.2f, 0, 5, C("#3f9dff"), .7f);
            R.FillEllipse(0, 0, 1.6f, 1.1f, 0, C("#0f3a55"));
            var ring = new List<Vector2>(); for (int i = 0; i <= 48; i++) { float an = i / 48f * Mathf.PI * 2; ring.Add(V(Mathf.Cos(an) * 1.6f, Mathf.Sin(an) * 1.1f)); }
            R.Stroke(ring, .25f, Rgba(150, 215, 255, .6f));
            for (int k = -1; k <= 1; k += 2) R.Stroke(new List<Vector2> { V(1.2f, k * .4f), V(2.4f, k * 1.05f) }, .25f, Rgba(150, 215, 255, .5f));
            R.Glow(.7f, -.2f, .9f, Color.white, .9f);
            return Make(R, x0, x1, y0, y1, "ost");
        }

        public static CreatureArt Cte()
        {
            float x0 = -4.4f, x1 = 4.4f, y0 = -4.4f, y1 = 4.4f; var R = new Raster(x0, x1, y0, y1, 14);
            float w = 2.2f, h = 3.2f;
            R.FillEllipse(0, 0, w, h, 0, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + (y + h * .2f) * (y + h * .2f)) / h;
                return Color.Lerp(Rgba(220, 200, 255, .28f), Rgba(120, 90, 220, .05f), d);
            });
            var ring = new List<Vector2>(); for (int i = 0; i <= 48; i++) { float an = i / 48f * Mathf.PI * 2; ring.Add(V(Mathf.Cos(an) * w, Mathf.Sin(an) * h)); }
            R.Stroke(ring, .18f, Rgba(230, 220, 255, .45f));
            for (int m = 0; m < 4; m++)
            {
                float mx = (m - 1.5f) / 1.5f;
                for (int kk = 0; kk < 7; kk++)
                {
                    float yy = (kk / 6f - .5f) * h * 1.6f, xx = mx * w * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(yy / h, 2))) * .85f;
                    float hue = ((.6f * 140 + kk * 40 + m * 30 + .3f * 360) % 360) / 360f;
                    var c = Color.HSVToRGB(hue, .55f, 1f); c.a = .9f;
                    R.FillCircle(xx, yy, .32f, c);
                }
            }
            R.Glow(0, 0, 4, C("#b892ff"), .25f);
            return Make(R, x0, x1, y0, y1, "cte");
        }

        /// <summary>ホタルイカ（上向きに描く。場面で横へ回す）</summary>
        public static CreatureArt Sqd()
        {
            float x0 = -2.8f, x1 = 2.8f, y0 = -4.6f, y1 = 5; var R = new Raster(x0, x1, y0, y1, 14);
            var body = new List<Vector2> { V(0, -3.2f) };
            Raster.Quad(body, V(0, -3.2f), V(1.4f, -.6f), V(.9f, .8f)); body.Add(V(-.9f, .8f));
            Raster.Quad(body, V(-.9f, .8f), V(-1.4f, -.6f), V(0, -3.2f));
            R.FillPoly(body, Rgba(70, 110, 200, .55f));
            R.Stroke(body, .18f, Rgba(170, 200, 255, .7f));
            for (int k = 0; k < 6; k++)
            {
                float ox = (k - 2.5f) * .3f; var l = new List<Vector2> { V(ox, .8f) };
                Raster.Quad(l, V(ox, .8f), V(ox + Mathf.Sin(3 + k) * .6f, 2), V(ox * 1.4f, 2.6f + (k % 2) * .6f));
                R.Stroke(l, .18f, Rgba(160, 190, 255, .55f));
            }
            float bb = .85f;
            R.Glow(0, -1.8f, 2.2f, C("#4f8dff"), bb); R.Glow(-.5f, -.6f, 1.6f, C("#4f8dff"), bb); R.Glow(.5f, -.6f, 1.6f, C("#4f8dff"), bb);
            R.Glow(0, 2.8f, 2, C("#8fd0ff"), bb * .8f);
            return Make(R, x0, x1, y0, y1, "sqd");
        }

        public static CreatureArt Ang()
        {
            float x0 = -4.6f, x1 = 8.6f, y0 = -8.4f, y1 = 3; var R = new Raster(x0, x1, y0, y1, 12);
            float lx = 3.4f, ly = -3.1f;
            var lure = new List<Vector2> { V(.6f, -2) }; Raster.Quad(lure, V(.6f, -2), V(2.6f, -4.4f), V(lx, ly));
            R.Stroke(lure, .25f, Rgba(120, 90, 110, .9f));
            R.Glow(lx, ly, 5, C("#ffe28a"), .35f); R.Glow(lx, ly, 2.2f, C("#fff6cf"), .95f);
            R.FillEllipse(0, 0, 3, 2.4f, 0, (x, y) => Color.Lerp(C("#5b4057"), C("#1b1020"), Mathf.Clamp01((Mathf.Sqrt((x - 1.2f) * (x - 1.2f) + (y + 1.5f) * (y + 1.5f)) - .3f) / 3.1f)));
            R.FillPoly(new List<Vector2> { V(-2.6f, 0), V(-4.4f, -1.4f), V(-4.4f, 1.4f) }, C("#1b1020"));
            var mouth = new List<Vector2> { V(.8f, .3f) }; Raster.Quad(mouth, V(.8f, .3f), V(2.8f, .4f), V(3, -.3f)); Raster.Quad(mouth, V(3, -.3f), V(2.6f, 1.6f), V(.8f, .3f));
            R.FillPoly(mouth, C("#05030a"));
            for (int k = 0; k < 5; k++) { float tx = 1.1f + k * .38f; R.FillPoly(new List<Vector2> { V(tx, .35f), V(tx + .14f, .85f), V(tx + .28f, .38f) }, C("#e9e3d6")); }
            R.FillCircle(1.3f, -.9f, .42f, C("#d9f6ff")); R.FillCircle(1.38f, -.9f, .2f, C("#05030a"));
            return Make(R, x0, x1, y0, y1, "ang");
        }

        public static CreatureArt Coral(int seed0, int hueSel)
        {
            float x0 = -8, x1 = 8, y0 = -11.5f, y1 = 1; var R = new Raster(x0, x1, y0, y1, 10);
            int seed = seed0;
            Func<float> rnd = () => { seed = (seed * 9301 + 49297) % 233280; return seed / 233280f; };
            var tips = new List<Vector2>();
            Action<float, float, float, float, float, int> br = null;
            var stem = C("#5a2148");
            br = (bx, by, ang, len, w, depth) =>
            {
                float ex = bx + Mathf.Cos(ang) * len, ey = by + Mathf.Sin(ang) * len;
                var l = new List<Vector2> { V(bx, by) };
                Raster.Quad(l, V(bx, by), V((bx + ex) / 2 + Mathf.Sin(.5f + depth + seed0) * w * .4f, (by + ey) / 2), V(ex, ey), 8);
                R.Stroke(l, w, stem);
                if (depth <= 0) { tips.Add(V(ex, ey)); return; }
                int n = 2 + (rnd() < .3f ? 1 : 0);
                for (int q = 0; q < n; q++) br(ex, ey, ang + (q - (n - 1) / 2f) * .55f + (rnd() - .5f) * .3f, len * (.62f + rnd() * .15f), w * .68f, depth - 1);
            };
            br(0, 0, -Mathf.PI / 2 + (rnd() - .5f) * .3f, 3.2f, .9f, 3);
            var col = hueSel == 1 ? C("#7df9e4") : C("#ff8fc8");
            for (int i = 0; i < tips.Count; i++)
            {
                float tw = .55f + .45f * Mathf.Sin(1.2f + i * 1.7f + seed0);
                R.Glow(tips[i].x, tips[i].y, 2.2f, col, tw * .75f); R.Glow(tips[i].x, tips[i].y, .6f, Color.white, tw);
            }
            return Make(R, x0, x1, y0, y1, "coral" + seed0);
        }

        public static CreatureArt Vent()
        {
            float x0 = -6.2f, x1 = 6.2f, y0 = -12.6f, y1 = .6f; var R = new Raster(x0, x1, y0, y1, 10);
            var body = new List<Vector2> { V(-2.6f, 0), V(-1.1f, -6), V(-.7f, -6.6f), V(.8f, -6.4f), V(1.2f, -5.8f), V(2.8f, 0) };
            R.FillPoly(body, (x, y) => Lerp3((x + 2) / 4, C("#120c0a"), .6f, C("#3a2620"), C("#140d0b")));
            R.Glow(0, -6.4f, 6, C("#ff7a3a"), .38f); R.Glow(0, -6.4f, 1.6f, C("#ffe0a0"), .85f);
            return Make(R, x0, x1, y0, y1, "vent");
        }

        public static CreatureArt Rui()
        {
            float x0 = -5.2f, x1 = 5.2f, y0 = -18.6f, y1 = .6f; var R = new Raster(x0, x1, y0, y1, 9);
            float h = 12;
            R.FillPoly(new List<Vector2> { V(-2.2f, 0), V(-1.3f, -h), V(1.3f, -h), V(2.2f, 0) }, C("#1b2a33"));
            for (int k = 0; k < 3; k++) { float yy = -h * (.2f + k * .28f), ww = Mathf.Lerp(2.2f, 1.3f, .2f + k * .28f); R.Rect(-ww, yy - .9f, ww * 2, 1.4f, C("#2b3f4a")); }
            R.Rect(-1.8f, -h - .4f, 3.6f, .7f, C("#0d171d"));
            R.Rect(-1.1f, -h - 2.4f, 2.2f, 2, C("#26363f"));
            R.FillPoly(new List<Vector2> { V(-1.4f, -h - 2.4f), V(0, -h - 3.6f), V(1.4f, -h - 2.4f) }, C("#26363f"));
            R.Glow(0, -h - 1.4f, 5, C("#fff3c4"), .55f); R.Glow(0, -h - 1.4f, 1.2f, Color.white, 1);
            for (int w = 0; w < 4; w++)
            {
                float wx = (w - 1.5f) * 1.2f; var l = new List<Vector2> { V(wx, 0) };
                Raster.Quad(l, V(wx, 0), V(wx + Mathf.Sin(.6f + w), -2), V(wx + Mathf.Sin(.8f + w) * 1.5f, -(3 + w % 2)));
                R.Stroke(l, .3f, Rgba(60, 110, 90, .7f));
            }
            return Make(R, x0, x1, y0, y1, "rui");
        }

        public static CreatureArt Whl()
        {
            float x0 = -10.3f, x1 = 7.6f, y0 = -3.8f, y1 = 3.8f; var R = new Raster(x0, x1, y0, y1, 12);
            var body = new List<Vector2> { V(7, 0) };
            Raster.Cubic(body, V(7, 0), V(7, -3.2f), V(1, -3.4f), V(-3.5f, -1.4f));
            Raster.Quad(body, V(-3.5f, -1.4f), V(-6, -.4f), V(-7.4f, 0));
            Raster.Quad(body, V(-7.4f, 0), V(-6, .6f), V(-3.5f, 1.6f));
            Raster.Cubic(body, V(-3.5f, 1.6f), V(1, 3.4f), V(7, 2.8f), V(7, 0));
            Func<float, float, Color> grad = (x, y) => Color.Lerp(C("#16415a"), C("#0a2233"), (y + 3) / 6);
            R.FillPoly(body, grad);
            float tx = -7.2f; var tail = new List<Vector2> { V(tx, 0) };
            Raster.Quad(tail, V(tx, 0), V(tx - 1.4f, -2.4f), V(tx - 2.8f, -2.4f)); Raster.Quad(tail, V(tx - 2.8f, -2.4f), V(tx - 1.6f, -.6f), V(tx - 1.2f, 0));
            Raster.Quad(tail, V(tx - 1.2f, 0), V(tx - 1.6f, .6f), V(tx - 2.8f, 2.4f)); Raster.Quad(tail, V(tx - 2.8f, 2.4f), V(tx - 1.4f, 2.4f), V(tx, 0));
            R.FillPoly(tail, grad);
            R.FillEllipse(1.5f, 2.4f, 1.8f, .5f, .5f, C("#0a2030"));
            for (int k = 0; k < 4; k++)
            {
                var l = new List<Vector2> { V(6.2f, .6f + k * .35f) }; Raster.Quad(l, V(6.2f, .6f + k * .35f), V(2, 2 + k * .3f), V(-2, .9f + k * .15f));
                R.Stroke(l, .16f, Rgba(159, 240, 255, .35f));
            }
            for (int j = 0; j < 9; j++)
            {
                float tw = .5f + .5f * Mathf.Sin(1.2f + j * 1.3f + 2.4f);
                R.Glow(5 - j * 1.1f, -(1.6f - Mathf.Abs(j - 4) * .12f) + .4f, 1.2f, C("#9ff0ff"), .4f + tw * .5f);
            }
            R.FillCircle(4.8f, .3f, .35f, C("#cfffff"));
            return Make(R, x0, x1, y0, y1, "whl");
        }

        public static CreatureArt Hrt()
        {
            float x0 = -14.5f, x1 = 14.5f, y0 = -14.5f, y1 = 14.5f; var R = new Raster(x0, x1, y0, y1, 6);
            float r = 6;
            for (int k = 0; k < 8; k++)
            {
                float an = k / 8f * Mathf.PI * 2 + .3f;
                var l = new List<Vector2> { V(Mathf.Cos(an) * r * .8f, Mathf.Sin(an) * r * .8f) };
                Raster.Quad(l, l[0], V(Mathf.Cos(an + .3f) * r * 1.6f, Mathf.Sin(an + .3f) * r * 1.6f), V(Mathf.Cos(an + .1f) * r * 2.3f, Mathf.Sin(an + .1f) * r * 2.3f));
                R.Stroke(l, .4f, Rgba(255, 107, 122, .25f));
            }
            R.FillCircle(0, 0, r, Color.white);
            R.FillEllipse(0, 0, r, r, 0, (x, y) => Lerp3(Mathf.Clamp01((Mathf.Sqrt((x + .3f * r) * (x + .3f * r) + (y + .3f * r) * (y + .3f * r)) - .1f * r) / (r * 1.1f)), C("#ffc2c8"), .45f, C("#e03a55"), C("#4a0b1c")));
            R.Glow(0, 0, r * 1.1f, C("#ff9aa6"), .3f);
            return Make(R, x0, x1, y0, y1, "hrt");
        }

        public static CreatureArt Star()
        {
            float x0 = -4, x1 = 4, y0 = -4, y1 = 4; var R = new Raster(x0, x1, y0, y1, 12);
            R.Glow(0, 0, 4, C("#fff7a8"), .6f);
            var pts = new List<Vector2>();
            for (int k = 0; k < 8; k++) { float rr = k % 2 == 1 ? .35f : 1.6f, an = k / 8f * Mathf.PI * 2; pts.Add(V(Mathf.Cos(an) * rr, Mathf.Sin(an) * rr)); }
            R.FillPoly(pts, Rgba(255, 252, 220, 1));
            return Make(R, x0, x1, y0, y1, "star");
        }

        static List<Vector2> Almond(float w, float h)
        {
            var l = new List<Vector2> { V(-w, 0) };
            Raster.Quad(l, V(-w, 0), V(0, -h * 1.6f), V(w, 0), 24); Raster.Quad(l, V(w, 0), V(0, h * 1.6f), V(-w, 0), 24);
            return l;
        }
        /// <summary>深淵の瞳：外側・マスク・虹彩の3枚</summary>
        public static CreatureArt[] Eye()
        {
            float w = 9, h = 4.2f;
            float x0 = -9.5f, x1 = 9.5f, y0 = -7, y1 = 7;
            var R = new Raster(x0, x1, y0, y1, 8);
            var al = Almond(w, h);
            R.FillPoly(al, Rgba(3, 20, 24, .85f)); R.Stroke(al, .4f, Rgba(182, 255, 240, .55f));
            var M = new Raster(x0, x1, y0, y1, 8); M.FillPoly(Almond(w - .2f, h - .1f), Color.white);
            float ir = 3.6f; var I = new Raster(-ir, ir, -ir, ir, 14);
            I.FillCircle(0, 0, ir, Color.black);
            I.FillEllipse(0, 0, ir, ir, 0, (x, y) => { float d = Mathf.Sqrt(x * x + y * y) / ir; return d < .25f ? Color.Lerp(Color.white, C("#7df9e4"), d / .25f) : d < .7f ? Color.Lerp(C("#7df9e4"), C("#1a8f9a"), (d - .25f) / .45f) : Color.Lerp(C("#1a8f9a"), C("#03282e"), (d - .7f) / .3f); });
            I.FillEllipse(0, 0, .7f, 2.4f, 0, C("#010608"));
            return new[] { Make(R, x0, x1, y0, y1, "eye"), Make(M, x0, x1, y0, y1, "eyeMask"), Make(I, -ir, ir, -ir, ir, "iris") };
        }

        // ---------- lantern parts（白で描き、色は Image.color で付ける）----------
        public static CreatureArt LanternBell()
        {
            float x0 = -1.2f, x1 = 1.2f, y0 = -.9f, y1 = .56f; var R = new Raster(x0, x1, y0, y1, 140);
            var l = new List<Vector2> { V(-1, .25f) };
            Raster.Cubic(l, V(-1, .25f), V(-1.05f, -.9f), V(1.05f, -.9f), V(1, .25f), 40);
            Vector2 cur = V(1, .25f);
            for (int j = 8; j >= 0; j--) { float fx = j / 8f * 2 - 1; Raster.Quad(l, cur, V(fx + .125f, .42f + .06f * Mathf.Sin(1.8f + j)), V(fx, .25f), 6); cur = V(fx, .25f); }
            R.FillPoly(l, (x, y) =>
            {
                float d = Mathf.Clamp01(Mathf.Sqrt(x * x + (y + .1f) * (y + .1f)) / 1.1f);
                float a = d < .25f ? Mathf.Lerp(.95f, .75f, d / .25f) : d < .75f ? Mathf.Lerp(.75f, .18f, (d - .25f) / .5f) : Mathf.Lerp(.18f, .04f, (d - .75f) / .25f);
                return new Color(1, 1, 1, a);
            });
            R.Stroke(l, .03f, new Color(1, 1, 1, .6f));
            for (int m = -2; m <= 2; m++)
            {
                var rib = new List<Vector2> { V(m * .08f, -.62f) }; Raster.Quad(rib, V(m * .08f, -.62f), V(m * .32f, -.2f), V(m * .4f, .25f));
                R.Stroke(rib, .02f, new Color(1, 1, 1, .22f));
            }
            return Make(R, x0, x1, y0, y1, "bell");
        }

        public static CreatureArt LanternTentacles(float phase)
        {
            float x0 = -1.05f, x1 = 1.05f, y0 = .2f, y1 = 2.3f; var R = new Raster(x0, x1, y0, y1, 110);
            for (int i = 0; i < 9; i++)
            {
                float ox = (i - 4) / 4f * .78f, len = 1.3f + (i % 3) * .35f;
                var l = new List<Vector2> { V(ox, .28f) };
                for (int s = 1; s <= 10; s++) { float f = s / 10f; l.Add(V(ox * (1 - f * .3f) + Mathf.Sin(phase - f * 3 + i) * .14f * f, .28f + f * len)); }
                R.Stroke(l, i % 2 == 1 ? .035f : .06f, new Color(1, 1, 1, .34f));
                R.Glow(l[l.Count - 1].x, l[l.Count - 1].y, .09f, Color.white, .7f);
            }
            return Make(R, x0, x1, y0, y1, "tentacles");
        }

        public static CreatureArt LanternArms()
        {
            float x0 = -.7f, x1 = .7f, y0 = .2f, y1 = 2.9f; var R = new Raster(x0, x1, y0, y1, 110);
            for (int oa = 0; oa < 4; oa++)
            {
                float ax = (oa - 1.5f) * .22f, alen = 2.1f + (oa % 2) * .4f;
                var l = new List<Vector2> { V(ax, .3f) };
                for (int s = 1; s <= 14; s++) { float f = s / 14f; l.Add(V(ax + Mathf.Sin(.7f - f * 4 + oa * 1.7f) * .22f * f, .3f + f * alen)); }
                R.Stroke(l, .12f, new Color(1, 1, 1, .2f)); R.Stroke(l, .02f, new Color(1, 1, 1, .2f));
            }
            return Make(R, x0, x1, y0, y1, "arms");
        }

        public static CreatureArt LanternCrown()
        {
            float x0 = -1, x1 = 1, y0 = -1, y1 = 0; var R = new Raster(x0, x1, y0, y1, 140);
            for (int cr = -3; cr <= 3; cr++)
            {
                float ca = cr / 3f * .9f, bx = Mathf.Sin(ca) * .62f, by = -Mathf.Cos(ca) * .62f + .02f, ln = .16f + .05f * Mathf.Sin(1.2f + cr);
                R.Stroke(new List<Vector2> { V(bx, by), V(bx + Mathf.Sin(ca) * ln, by - Mathf.Cos(ca) * ln) }, .03f, new Color(1, 1, 1, .75f));
                R.Glow(bx + Mathf.Sin(ca) * ln, by - Mathf.Cos(ca) * ln, .08f, Color.white, .85f);
            }
            return Make(R, x0, x1, y0, y1, "crown");
        }

        public static Sprite DashedRing()
        {
            int n = 256; float rr = n / 2f - 4;
            var t = UIKit.Tex(n, n, (x, y) =>
            {
                float dx = x + .5f - n / 2f, dy = y + .5f - n / 2f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float cov = Mathf.Clamp01(1.6f - Mathf.Abs(d - rr));
                float ang = Mathf.Atan2(dy, dx) + Mathf.PI, arc = ang * rr; // 円周上の長さ
                float period = rr * (0.30f / 1.75f) * 1.0f;            // 0.12 + 0.18 を半径1.75に合わせる
                float ph = arc % period;
                return new Color(1, 1, 1, ph < period * .4f ? cov : 0);
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }

        // ---------- golden fish (SVG viewBox 120x60) ----------
        public static Sprite Fish(bool white)
        {
            var R = new Raster(0, 120, 0, 60, 2.4f);
            Func<string, Color> col = h => { var c = C(h); if (!white) return c; float l = .55f + .45f * c.grayscale; return new Color(l, l, l, 1); };
            R.FillPoly(new List<Vector2> { V(100, 30), V(118, 12), V(114, 30), V(118, 48) }, Pal.A(col("#ffb347"), .9f));
            var body = new List<Vector2> { V(8, 30) };
            Raster.Cubic(body, V(8, 30), V(20, 6), V(70, 4), V(100, 30), 30); Raster.Cubic(body, V(100, 30), V(70, 56), V(20, 54), V(8, 30), 30);
            R.FillPoly(body, (x, y) =>
            {
                float dx = (x - 8 - 92 * .4f) / 46f, dy = (y - 4 - 50 * .4f) / 25f, d = Mathf.Sqrt(dx * dx + dy * dy);
                return Lerp3(d, col("#fffbe6"), .5f, col("#ffd36b"), col("#ff8a3c"));
            });
            var fin = new List<Vector2> { V(48, 12) }; Raster.Cubic(fin, V(48, 12), V(58, 2), V(72, 4), V(78, 16));
            R.Stroke(fin, 3, Pal.A(col("#ffe7a1"), .8f));
            R.FillCircle(28, 26, 5, white ? C("#2b2b2b") : C("#2b1700")); R.FillCircle(26.5f, 24.5f, 1.7f, Color.white);
            var gill = new List<Vector2> { V(44, 22) }; Raster.Cubic(gill, V(44, 22), V(52, 30), V(52, 38), V(44, 44));
            R.Stroke(gill, 2.5f, Pal.A(col("#ff9a3c"), .7f));
            return R.ToSprite(white ? "fishWhite" : "fish");
        }

        // ---------- environment ----------
        public static Sprite Beam()
        {
            int w = 256, h = 64;
            var t = UIKit.Tex(w, h, (x, y) =>
            {
                float fx = (x + .5f) / w, fy = Mathf.Abs((y + .5f) / h - .5f) * 2;
                float half = .08f + .92f * fx;
                float cov = Mathf.Clamp01((half - fy) * h * .5f);
                return new Color(1, 1, 1, cov * .55f * (1 - fx));
            });
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0, .5f), 100);
        }

        public static Sprite Ray()
        {
            int w = 128, h = 256;
            var t = UIKit.Tex(w, h, (x, y) =>
            {
                float fy = 1 - (y + .5f) / h; // 0 = 上
                float l = Mathf.Lerp(.42f, .0f, fy), r = Mathf.Lerp(.58f, 1f, fy), fx = (x + .5f) / w;
                float cov = Mathf.Clamp01(Mathf.Min(fx - l, r - fx) * w * .5f);
                return new Color(1, 1, 1, cov * (1 - fy));
            });
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, 1), 100);
        }

        /// <summary>海底の高さ（場面の高さに対する比、x は 0..1）— ブラウザ版の bed と同じ形</summary>
        public static float BedN(float xn)
        {
            float k = Mathf.Clamp(xn * 40, 0, 39.999f); int i = Mathf.FloorToInt(k); float f = k - i;
            Func<int, float> by = q => .9f + Mathf.Sin(q * .7f) * .018f + Mathf.Sin(q * .23f + 1) * .03f;
            return by(i) * (1 - f) + by(i + 1) * f;
        }
        public const float BedTop = .78f; // 海底テクスチャが受け持つ範囲の上端（場面の高さに対する比）

        public static Texture2D Bed(bool back)
        {
            int w = 512, h = 160;
            Color top = C("#04161c"), bot = C("#010608");
            return UIKit.Tex(w, h, (x, y) =>
            {
                float yn = BedTop + (1 - (y + .5f) / h) * (1 - BedTop); // 場面での高さの比
                float bn = BedN((x + .5f) / w) - (back ? .035f : 0);
                float px = (1 - BedTop) / h;
                float cov = Mathf.Clamp01((yn - bn) / px + .5f);
                if (back) return new Color(0, 0, 0, .35f * cov);
                var c = Color.Lerp(top, bot, Mathf.Clamp01((yn - .86f) / .14f)); c.a = cov; return c;
            });
        }

        public static Texture2D Wall()
        {
            int w = 64, h = 512;
            float[] N = new float[32];
            for (int k = 0; k < 32; k++) N[k] = .5f + .5f * Mathf.Sin(k * 1.7f) * Mathf.Cos(k * .63f);
            var t = UIKit.Tex(w, h, (x, y) =>
            {
                float ph = (y + .5f) / h * 32; int i = Mathf.FloorToInt(ph) % 32; float f = ph - Mathf.Floor(ph);
                float n = N[i] * (1 - f) + N[(i + 1) % 32] * f;
                float edge = (.55f + .45f * n) * w;
                return new Color(1, 1, 1, Mathf.Clamp01(edge - (x + .5f) + .5f));
            });
            t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        // ---------- icons（丸い枠に生き物）----------
        public static Sprite Icon(CreatureArt[] arts, int i, CreatureArt[] eyeParts)
        {
            float x0 = -32, x1 = 32, y0 = -32, y1 = 32; var R = new Raster(x0, x1, y0, y1, 1.6f);
            R.FillEllipse(0, 0, 31, 31, 0, (x, y) => Color.Lerp(C("#0d3f4d"), C("#03161d"), Mathf.Clamp01(Mathf.Sqrt(x * x + (y + 6) * (y + 6)) / 32)));
            var ring = new List<Vector2>(); for (int q = 0; q <= 64; q++) { float an = q / 64f * Mathf.PI * 2; ring.Add(V(Mathf.Cos(an) * 30.5f, Mathf.Sin(an) * 30.5f)); }
            R.Stroke(ring, 1.5f, Rgba(125, 249, 228, .35f));
            return R.ToSprite("icon" + i);
        }
    }
}
