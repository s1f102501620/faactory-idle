// 深海ランタン — 海の場面：レア個体（たまに泳いでくる光る生き物。光輪の色で珍しさがわかる）
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DeepSeaLantern.Core;

namespace DeepSeaLantern
{
    public partial class SeaScene
    {
        public class Rare { public int i, tier; public float x, y, baseY, t, dur, dir; }
        [NonSerialized] public Rare rare;
        bool fever;
        RectTransform Lrare, rareRt, rareBody; Image rareHalo, rareImg, rareRing; Text rareMark;
        readonly List<Image> rareSparks = new List<Image>();

        public static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2);
        }
        static Color TierColor(int tier) { return Pal.Hex(Rogue.TIER_COL[Mathf.Clamp(tier, 0, 3)]); }

        void BuildRare()
        {
            Lrare = UIKit.Stretch(UIKit.RT("Rare", root));
            Lrare.SetSiblingIndex(Lfish.GetSiblingIndex()); // 光魚のすぐ下、ランタンの当たり判定より上
            rareRt = UIKit.RT("RareNode", Lrare); Pos(rareRt, 0, 0); rareRt.sizeDelta = Vector2.zero;
            rareHalo = Glow(rareRt, Color.white); Center(rareHalo);
            rareRing = Add(Img(rareRt, dashed, Color.white)); Center(rareRing);
            for (int k = 0; k < 6; k++) { var g = Glow(rareRt, Color.white); Center(g); rareSparks.Add(g); }
            rareBody = UIKit.RT("Body", rareRt); rareBody.anchorMin = rareBody.anchorMax = new Vector2(.5f, .5f); rareBody.sizeDelta = Vector2.zero;
            rareImg = ArtImg(rareBody, art[0]);
            rareMark = UIKit.Txt(rareRt, "✦", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var mr = rareMark.rectTransform; mr.anchorMin = mr.anchorMax = new Vector2(.5f, .5f); mr.sizeDelta = new Vector2(60, 40);
            rareMark.raycastTarget = false;
            // 当たり判定は見た目より大きめに（動くので押しやすく）
            var hitImg = UIKit.Img(rareRt, "RareHit", UIKit.Circle, new Color(0, 0, 0, 0), true);
            var hr = hitImg.rectTransform; hr.anchorMin = hr.anchorMax = new Vector2(.5f, .5f); hr.sizeDelta = new Vector2(150, 150);
            var b = hitImg.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (rare != null) gc.OnRareClick(new Vector2(rare.x, rare.y)); });
            Lrare.gameObject.SetActive(false);
        }

        /// <summary>レア個体を出す。species = 生き物の番号、tier = 0 コモン … 3 幻</summary>
        public void SpawnRare(int species, int tier)
        {
            float dir = Rnd() < .5f ? 1 : -1;
            rare = new Rare { i = species, tier = tier, dir = dir, x = dir > 0 ? -80 : W + 80, baseY = H * (.2f + Rnd() * .45f), dur = 11 + tier * 1.5f };
            rare.y = rare.baseY;
            var a = species == 5 ? CoralArt(7 * 1000) : art[species];
            float k = (64 + tier * 12) / Mathf.Max(1, Mathf.Max(a.sizeUnits.x, a.sizeUnits.y));
            SetArt(rareImg, a, k);
            rareRing.enabled = tier >= 2;
            Lrare.gameObject.SetActive(true);
            if (gc.sfx != null) gc.sfx.RareSeen();
        }
        public void HideRare() { rare = null; if (Lrare != null) Lrare.gameObject.SetActive(false); }

        void MoveRare(float dt)
        {
            if (rare == null) return;
            var r = rare; r.t += dt;
            float f = r.t / r.dur;
            r.x = r.dir > 0 ? -80 + f * (W + 160) : W + 80 - f * (W + 160);
            r.y = r.baseY + Mathf.Sin(r.t * 1.7f) * 22;
            Pos(rareRt, r.x, r.y);
            Color c = r.tier == 3 ? Color.HSVToRGB((sceneT * .5f) % 1f, .5f, 1f) : TierColor(r.tier);
            float beat = .5f + .5f * Mathf.Sin(sceneT * (4 + r.tier * 2));
            Dot(rareHalo, 0, 0, 52 + r.tier * 14 + beat * 10, c, .45f + .2f * beat); Center(rareHalo);
            if (rareRing.enabled)
            {
                Dot(rareRing, 0, 0, 58 + r.tier * 10, c, .5f); Center(rareRing);
                rareRing.rectTransform.localEulerAngles = new Vector3(0, 0, -sceneT * 70);
            }
            int ns = 2 + r.tier;
            for (int k = 0; k < rareSparks.Count; k++)
            {
                if (k >= ns) { rareSparks[k].enabled = false; continue; }
                float an = sceneT * (1.6f + r.tier * .3f) + k / (float)ns * Mathf.PI * 2, rr = 46 + r.tier * 8;
                Dot(rareSparks[k], Mathf.Cos(an) * rr, Mathf.Sin(an) * rr * .6f, 5 + r.tier, k % 2 == 0 ? Color.white : c, .9f); Center(rareSparks[k]);
            }
            rareBody.localScale = new Vector3(r.dir, 1, 1) * (1 + .06f * beat);
            rareImg.color = Color.Lerp(Color.white, c, .35f);
            rareMark.color = Pal.A(c, .7f + .3f * beat);
            rareMark.rectTransform.anchoredPosition = new Vector2(0, 52 + r.tier * 8 + beat * 4);
            if (gc.S.set.fx && Rnd() < dt * (8 + r.tier * 6)) AddPart(r.x - r.dir * 30, r.y, -r.dir * 20, -8, 1f, 3 + r.tier, c);
            if (f >= 1) { HideRare(); gc.OnRareMissed(); }
        }
    }
}
