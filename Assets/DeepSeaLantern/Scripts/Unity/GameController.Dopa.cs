// 深海ランタン — 「ドパ」要素の画面と流れ（コンボ・会心・深海の大発光・レア個体・遺物ドラフト・臨時イベント）
// 計算は Core/Rogue.cs、ここでは見せ方（HUD・演出・ポストプロセス・パーティクル・音）を受け持つ。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DeepSeaLantern.Core;

namespace DeepSeaLantern
{
    public partial class GameController
    {
        public Camera UICam { get; private set; }
        PostFx postFx;
        FxParticles particles;

        // HUD
        Text feverLabel, comboTx, bannerTx, bannerSub; RectTransform feverFill, comboRt, bannerRt; Image feverFillImg;
        CanvasGroup comboCg, bannerCg; Coroutine bannerCo;
        RectTransform relicHud; string relicHudSig = "";
        Button draftChip; Text draftChipTx;
        // 演出の状態
        bool wasFever; double feverTotal = 20;
        float comboPunch, shakeAmp, caKick, flashAmt; Color flashCol = Color.white;
        readonly Vector3[] corners = new Vector3[4];
        // ドラフト
        GameObject draftRoot; Text draftTitle, draftSub, rerollTx; Button rerollBtn; RectTransform draftCol, draftCards;
        bool draftOpen, draftAuto;

        static readonly Color CritCol = new Color(1f, .62f, .86f);

        // ================= build =================
        void BuildDopa()
        {
            var pgo = new GameObject("FxParticles"); pgo.transform.SetParent(transform, false);
            particles = pgo.AddComponent<FxParticles>();
            particles.cam = UICam; particles.scene = sceneRt; particles.sortingOrder = canvas.sortingOrder + 1;
            particles.Build();

            var hud = (RectTransform)sceneRt.Find("Hud");
            // 大発光のゲージ
            var g = UIKit.RT("Fever", hud); g.anchorMin = g.anchorMax = new Vector2(.5f, 1); g.pivot = new Vector2(.5f, 1); g.sizeDelta = new Vector2(440, 26); g.anchoredPosition = new Vector2(0, -146);
            feverLabel = UIKit.Txt(g, "大発光", 16, Pal.Mut, TextAnchor.MiddleRight, FontStyle.Bold);
            var flr = feverLabel.rectTransform; flr.anchorMin = new Vector2(0, 0); flr.anchorMax = new Vector2(0, 1); flr.pivot = new Vector2(0, .5f); flr.sizeDelta = new Vector2(170, 0); flr.anchoredPosition = Vector2.zero;
            feverLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var fsh = feverLabel.gameObject.AddComponent<Shadow>(); fsh.effectColor = new Color(0, 0, 0, .7f);
            var bar = UIKit.Img(g, "Bar", UIKit.Round8, Pal.A(Color.white, .1f)); var brt = bar.rectTransform;
            brt.anchorMin = new Vector2(0, .5f); brt.anchorMax = new Vector2(1, .5f); brt.pivot = new Vector2(0, .5f); brt.offsetMin = new Vector2(182, -5); brt.offsetMax = new Vector2(0, 5);
            feverFillImg = UIKit.Img(bar.transform, "Fill", UIKit.Round8, Pal.Coral); feverFill = feverFillImg.rectTransform;
            feverFill.anchorMin = Vector2.zero; feverFill.anchorMax = new Vector2(0, 1); feverFill.offsetMin = feverFill.offsetMax = Vector2.zero;

            // コンボの数字（ランタンの右上に出る）
            comboTx = UIKit.Txt(sceneRt, "", 52, Pal.Glow, TextAnchor.MiddleLeft, FontStyle.Bold);
            comboRt = comboTx.rectTransform; comboRt.anchorMin = comboRt.anchorMax = new Vector2(0, 1); comboRt.pivot = new Vector2(0, .5f); comboRt.sizeDelta = new Vector2(320, 120);
            comboTx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var co = comboTx.gameObject.AddComponent<UnityEngine.UI.Outline>(); co.effectColor = new Color(0, .03f, .05f, .8f); co.effectDistance = new Vector2(2, -2);
            comboCg = comboTx.gameObject.AddComponent<CanvasGroup>(); comboCg.alpha = 0; comboCg.blocksRaycasts = false;

            // 大きな見出し（大発光・節目・臨時イベント）
            bannerRt = UIKit.RT("Banner", sceneRt); bannerRt.anchorMin = new Vector2(0, .64f); bannerRt.anchorMax = new Vector2(1, .64f); bannerRt.pivot = new Vector2(.5f, .5f); bannerRt.sizeDelta = new Vector2(-40, 120); bannerRt.anchoredPosition = Vector2.zero;
            bannerCg = bannerRt.gameObject.AddComponent<CanvasGroup>(); bannerCg.alpha = 0; bannerCg.blocksRaycasts = false;
            bannerTx = UIKit.Txt(bannerRt, "", 60, Pal.Gold, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(bannerTx.rectTransform, 0, 40, 0, 0);
            bannerTx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var bo = bannerTx.gameObject.AddComponent<UnityEngine.UI.Outline>(); bo.effectColor = new Color(0, .02f, .04f, .85f); bo.effectDistance = new Vector2(3, -3);
            bannerSub = UIKit.Txt(bannerRt, "", 22, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold); var bsr = bannerSub.rectTransform;
            bsr.anchorMin = new Vector2(0, 0); bsr.anchorMax = new Vector2(1, 0); bsr.pivot = new Vector2(.5f, 0); bsr.sizeDelta = new Vector2(0, 36); bsr.anchoredPosition = Vector2.zero;
            var bso = bannerSub.gameObject.AddComponent<UnityEngine.UI.Outline>(); bso.effectColor = new Color(0, .02f, .04f, .85f);

            // いまの遺物（左上）
            relicHud = UIKit.RT("Relics", sceneRt); relicHud.anchorMin = relicHud.anchorMax = new Vector2(0, 1); relicHud.pivot = new Vector2(0, 1); relicHud.anchoredPosition = new Vector2(16, -16); relicHud.sizeDelta = new Vector2(5 * 46, 200);
            var grid = relicHud.gameObject.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(40, 40); grid.spacing = new Vector2(6, 6);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 5; grid.startCorner = GridLayoutGroup.Corner.UpperLeft;

            // 遺物の3択が待っているときのボタン（右上）
            draftChip = UIKit.Btn(sceneRt, "✦ 遺物を選ぶ", 19, OpenDraftUI, out draftChipTx, Pal.Hex("#5a3d08"), 48);
            var dcr = (RectTransform)draftChip.transform; dcr.anchorMin = dcr.anchorMax = new Vector2(1, 1); dcr.pivot = new Vector2(1, 1); dcr.sizeDelta = new Vector2(210, 48); dcr.anchoredPosition = new Vector2(-16, -16);
            draftChipTx.color = Pal.Gold; draftChip.GetComponent<UnityEngine.UI.Outline>().effectColor = Pal.A(Pal.Gold, .8f);
            draftChip.gameObject.SetActive(false);

            BuildDraftPanel();
        }

        void BuildDraftPanel()
        {
            var ov = UIKit.Img(overlayRt, "Draft", UIKit.White, new Color(0, .02f, .04f, .82f), true); UIKit.Stretch(ov.rectTransform); draftRoot = ov.gameObject;
            var col = UIKit.VList(ov.transform, "Col", 18); draftCol = (RectTransform)col.transform;
            draftCol.anchorMin = draftCol.anchorMax = new Vector2(.5f, .5f); draftCol.pivot = new Vector2(.5f, .5f); draftCol.sizeDelta = new Vector2(1100, 0);
            col.childAlignment = TextAnchor.MiddleCenter;
            var fit = col.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            draftTitle = UIKit.Txt(col.transform, "遺物を選ぶ", 44, Pal.Gold, TextAnchor.UpperCenter, FontStyle.Bold);
            var to = draftTitle.gameObject.AddComponent<Shadow>(); to.effectColor = Pal.A(Pal.Gold, .45f); to.effectDistance = Vector2.zero;
            draftSub = UIKit.Txt(col.transform, "", 19, Pal.Hex("#cfe6e2"), TextAnchor.UpperCenter);
            draftCards = UIKit.RT("Cards", col.transform);
            var row = UIKit.HList(col.transform, "Buttons", 14); row.childAlignment = TextAnchor.MiddleCenter;
            rerollBtn = SmallBtn(row.transform, "引き直す", RerollDraft, out rerollTx);
            SmallBtn(row.transform, "あとで選ぶ", CloseDraft);
            draftRoot.SetActive(false);
        }

        // ================= frame =================
        void DopaFrame()
        {
            if (!started || S == null) return;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            bool fever = Rogue.InFever(S, now);
            if (fever != wasFever) { wasFever = fever; if (fever) OnFeverStart(); else OnFeverEnd(); }

            // ゲージ
            if (fever)
            {
                double left = Rogue.FeverLeft(S, now);
                var hc = Color.HSVToRGB((t * .25f) % 1f, .45f, 1f);
                feverLabel.text = "深海の大発光 ×" + S.rg.fvPow + " · " + Math.Ceiling(left) + "秒"; feverLabel.color = hc;
                feverFill.anchorMax = new Vector2(Mathf.Clamp01((float)(left / Math.Max(1, feverTotal))), 1); feverFillImg.color = hc;
            }
            else
            {
                float fv = (float)S.rg.fv, glow = fv > .85f ? .5f + .5f * Mathf.Sin(t * 10) : 0;
                feverLabel.text = "大発光 " + Mathf.FloorToInt(fv * 100) + "%"; feverLabel.color = Color.Lerp(Pal.Mut, Pal.Gold, glow);
                feverFill.anchorMax = new Vector2(fv, 1); feverFillImg.color = Color.Lerp(Color.Lerp(Pal.Coral, Pal.Gold, fv), Color.white, glow * .5f);
            }

            // コンボ
            int combo = S.rg.combo; bool live = combo >= 3 && now - S.rg.comboT <= Rogue.COMBO_GAP;
            comboCg.alpha = Mathf.MoveTowards(comboCg.alpha, live ? 1 : 0, dt * (live ? 12 : 3));
            if (live)
            {
                comboTx.text = combo + "<size=22> COMBO</size>\n<size=20>×" + Rogue.ComboMul(S, D).ToString("F2") + "</size>";
                comboTx.color = combo >= 100 ? Color.HSVToRGB((t * .4f) % 1f, .45f, 1f) : combo >= 25 ? Pal.Gold : Pal.Glow;
            }
            comboPunch = Mathf.MoveTowards(comboPunch, 0, dt * 5);
            comboRt.localScale = Vector3.one * (1 + .35f * SeaScene.EaseOutBack(comboPunch) * comboPunch);
            comboRt.anchoredPosition = new Vector2(Mathf.Min(scene.LX + scene.LR * 1.35f, scene.W - 200), -(scene.LY - scene.LR * .95f));

            // 遺物ボタン
            bool chip = S.rg.offer.Count > 0 && !draftOpen;
            if (draftChip.gameObject.activeSelf != chip) draftChip.gameObject.SetActive(chip);
            if (chip) draftChip.transform.localScale = Vector3.one * (1 + .05f * Mathf.Sin(t * 6));

            // ポストプロセスとパーティクル
            UpdPostFx(dt, t, fever);
            if (particles != null) { particles.on = S.set.fx; particles.Storm(fever ? 95 : 0); particles.Ambient(true); }

            if (draftOpen) DraftKeys();
        }

        void UpdPostFx(float dt, float t, bool fever)
        {
            shakeAmp *= Mathf.Exp(-dt * 10); caKick *= Mathf.Exp(-dt * 8); flashAmt *= Mathf.Exp(-dt * 6);
            if (postFx == null || !postFx.enabled) return;
            sceneRt.GetWorldCorners(corners);
            Vector3 a = UICam.WorldToScreenPoint(corners[0]), b = UICam.WorldToScreenPoint(corners[2]);
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            postFx.sceneUv = Rect.MinMaxRect(a.x / sw, a.y / sh, b.x / sw, b.y / sh);
            float beat = .5f + .5f * Mathf.Sin(t * Mathf.PI * 4); // 120BPM（大発光の曲と同じ）
            postFx.intensity = BloomOn ? (fever ? 1.1f + .2f * beat : .6f) + scene.pulse * .25f : 0;
            postFx.saturation = fever ? .3f : 0;
            bool fx = ShakeOn;
            postFx.aberration = fx ? (fever ? .002f + .0015f * beat : 0) + caKick : 0;
            postFx.vignette = fever ? .1f + .1f * beat : 0;
            var r = UnityEngine.Random.insideUnitCircle * shakeAmp;
            postFx.shake = fx ? new Vector2(r.x / sw, r.y / sh) : Vector2.zero;
            postFx.flash = flashCol; postFx.flashAmount = Mathf.Clamp01(flashAmt);
        }

        /// <summary>場面をゆらす（px は 1080p 換算）</summary>
        void Shake(float px) { shakeAmp = Mathf.Max(shakeAmp, px * Screen.height / 1080f); }
        void FlashFx(Color c, float amount) { flashCol = c; flashAmt = Mathf.Max(flashAmt, amount); }

        // ================= logic（0.1 秒ごと） =================
        void DopaLogic(double dt)
        {
            Rogue.Passive(S, D, dt, now);
            // レア個体
            if (scene.rare == null && now >= S.rg.rareNext && D.total > 0 && scene.W > 0)
            {
                var owned = new List<int>(); for (int i = 0; i < 12; i++) if (S.own[i] > 0) owned.Add(i);
                if (owned.Count > 0) scene.SpawnRare(owned[(int)(Rnd() * owned.Count) % owned.Count], Rogue.RollTier(Rnd()));
                S.rg.rareNext = now + Rogue.RareDelay(S, D, now, Rnd());
            }
            // 遺物ドラフト
            if (Rogue.DraftDue(S))
            {
                Rogue.OpenDraft(S, Rnd);
                if (S.rg.offer.Count > 0) { draftAuto = false; sfx.Draft(); scene.Burst(scene.LX, scene.LY, Pal.Gold, 24, 1.2f); scene.GoldRing(); }
            }
            // 連打のさなかには割り込まない：少し手が止まってから開く
            if (S.rg.offer.Count > 0 && !draftOpen && !draftAuto && !modalOpen && !transitioning && now - S.rg.comboT > 1500) { draftAuto = true; OpenDraftUI(); }
            // 臨時イベント
            if (now >= S.rg.evNext)
            {
                if (S.clicks >= 3 && D.lps > 0 && !Rogue.InFever(S, now)) RunEvent(Rogue.RollEvent(S, Rnd()));
                S.rg.evNext = now + Rogue.EventDelay(Rnd());
            }
            // 遺物の HUD
            string sig = string.Join(",", S.rg.rel.Select(kv => kv.Key + kv.Value));
            if (sig != relicHudSig) { relicHudSig = sig; RebuildRelicHud(); }
        }

        void RebuildRelicHud()
        {
            Clear(relicHud);
            foreach (var x in Rogue.R)
            {
                int lv = Rogue.Lv(S, x.id); if (lv <= 0) continue;
                var xx = x; Color rc = Pal.Hex(Rogue.RAR_COL[x.r]);
                var chip = UIKit.Img(relicHud, "Relic", UIKit.Round8, Pal.A(rc, .18f), true); UIKit.Outline(chip.gameObject, Pal.A(rc, .8f));
                var b = chip.gameObject.AddComponent<Button>(); b.targetGraphic = chip; b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => Toast(xx.n + (Rogue.Lv(S, xx.id) > 1 ? " Lv." + Rogue.Lv(S, xx.id) : ""), xx.d + "（" + Rogue.RAR_N[xx.r] + "・この潜航のあいだ）", "gl"));
                var gt = UIKit.Txt(chip.transform, x.g, 20, rc, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(gt.rectTransform);
                if (x.r == 3) gt.gameObject.AddComponent<RainbowTint>(); // 伝説は印が虹色にめぐる
                if (lv > 1) { var lt = UIKit.Txt(chip.transform, lv.ToString(), 12, Pal.Ink, TextAnchor.LowerRight, FontStyle.Bold); UIKit.Stretch(lt.rectTransform, 0, 1, 3, 0); }
            }
        }

        // ================= clicks =================
        void OnClickFx(ClickHit hit, float px, float py)
        {
            comboPunch = 1;
            if (hit.crit)
            {
                scene.PopText(px, py - 24, "会心！ +" + F(hit.v, true), true, CritCol, 1.5f);
                sfx.Crit(); if (particles != null) particles.Sparks(px, py, CritCol, 24, 340, 8, .7f);
                Shake(6); FlashFx(CritCol, .07f); caKick = Mathf.Max(caKick, .006f);
            }
            if (hit.milestone > 0)
            {
                sfx.Milestone(); scene.GoldRing();
                if (particles != null) particles.Sparks(scene.LX, scene.LY, Pal.Gold, 30, 380);
                Banner(hit.milestone + " COMBO!", "コンボ倍率 ×" + Rogue.ComboMul(S, D).ToString("F2"), hit.milestone >= 100 ? Pal.Hex("#ffb3e6") : Pal.Gold, .9f);
            }
        }

        // ================= fever =================
        void OnFeverStart()
        {
            feverTotal = Math.Max(1, Rogue.FeverLeft(S, now));
            sfx.FeverStart(); sfx.Fever(true);
            Banner("深海の大発光！", Math.Round(feverTotal) + "秒間、光もクリックも ×" + S.rg.fvPow, Pal.Hex("#ffb3e6"), 1.6f);
            if (particles != null) particles.Sparks(scene.LX, scene.LY, Pal.Hex("#ffd36b"), 60, 480, 10, 1.1f);
            scene.Burst(scene.LX, scene.LY, Pal.Hex("#ff9edb"), 40, 1.8f); scene.AddRing(scene.LR * .8f, scene.LR * 3.2f, 1.3f, 6, Pal.Hex("#ffb3e6"));
            scene.pulse = 1; Shake(12); FlashFx(Color.white, .35f);
        }
        void OnFeverEnd()
        {
            sfx.Fever(false); sfx.FeverEnd();
            if (particles != null) particles.Storm(0);
        }

        // ================= rare creatures =================
        public void OnRareClick(Vector2 pos)
        {
            var r = scene.rare; if (r == null || !started) return;
            int tier = r.tier, sp = r.i; scene.HideRare();
            var res = Rogue.RareHit(S, D, now, tier);
            Color c = Pal.Hex(Rogue.TIER_COL[tier]);
            string name = Rogue.TIER_N[tier] + "の" + P[sp].n;
            sfx.Rare(tier);
            scene.Burst(pos.x, pos.y, c, 24 + tier * 14, 1.3f + tier * .3f);
            if (particles != null) particles.Sparks(pos.x, pos.y, c, 20 + tier * 25, 300 + tier * 120, 9 + tier * 2, .9f + tier * .2f);
            scene.PopText(pos.x, pos.y - 40, Rogue.TIER_N[tier] + "！ +" + F(res.amt), true, c, 1.3f + tier * .3f);
            Shake(3 + tier * 5); FlashFx(c, .06f + tier * .1f);
            if (tier >= 2) Banner(tier == 3 ? "幻の個体！" : "激レア！", name + "をつかまえた · 光 +" + F(res.amt), c, 1.4f);
            Toast(name + "をつかまえた", "光 +" + F(res.amt) + (res.feverStart ? "　深海の大発光が始まった！" : ""), tier >= 2 ? "gold" : "");
        }
        public void OnRareMissed()
        {
            S.rg.rareNext = Math.Min(S.rg.rareNext, now + Rogue.RareDelay(S, D, now, Rnd()));
        }

        // ================= random events =================
        void RunEvent(string kind)
        {
            S.rg.evN++;
            switch (kind)
            {
                case "tide":
                    Toast("大潮がきた！", "臨時の大発光。12秒間、光もクリックも大きくなる。", "gold");
                    Rogue.StartFever(S, D, now, 12);
                    break;
                case "school":
                    Banner("光魚の群れ！", "幻の光魚が続けて泳いでくる", Pal.Gold, 1.2f); sfx.Gold();
                    if (scene.fish == null) scene.SpawnFish();
                    S.nextGold = now + 9000;
                    break;
                case "rush":
                    Banner("レア個体の大移動！", "しばらくのあいだ、レア個体が次々に現れる", Pal.Hex("#d49bff"), 1.2f); sfx.Draft();
                    S.rg.rushEnd = now + 25000; S.rg.rareNext = Math.Min(S.rg.rareNext, now + 1200);
                    break;
                default:
                    {
                        double amt = Math.Max(100, GameCore.LpsNow(S, D, now) * 90 + GameCore.ClickVal(S, D, now) * 30);
                        S.lux += amt; S.run += amt; S.life += amt;
                        sfx.Meteor();
                        var from = new Vector2(scene.W * (Rnd() < .5 ? .08f : .92f), -20); var to = new Vector2(scene.LX, scene.LY);
                        float dur = particles != null ? particles.Meteor(from, to, Pal.Hex("#fff3c4")) : 0;
                        StartCoroutine(After(dur, () =>
                        {
                            scene.Burst(to.x, to.y, Pal.Hex("#fff3c4"), 40, 1.6f); scene.PopText(to.x, to.y - 60, "流れ星 +" + F(amt), true, Pal.Hex("#fff3c4"), 1.5f);
                            if (particles != null) particles.Sparks(to.x, to.y, Pal.Hex("#fff3c4"), 40, 360);
                            sfx.Gold(); Shake(8); FlashFx(Pal.Hex("#fff3c4"), .25f); scene.pulse = 1;
                        }));
                        Toast("流れ星が落ちてきた", "光 +" + F(amt), "gold");
                        break;
                    }
            }
        }

        // ================= banner =================
        void Banner(string title, string sub, Color col, float hold)
        {
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerTx.text = title; bannerTx.color = col; bannerSub.text = sub;
            bannerCo = StartCoroutine(BannerAnim(hold));
        }
        IEnumerator BannerAnim(float hold)
        {
            for (float t = 0; t < .35f; t += Time.unscaledDeltaTime)
            {
                float k = t / .35f; bannerCg.alpha = k;
                bannerRt.localScale = Vector3.one * Mathf.LerpUnclamped(.55f, 1f, SeaScene.EaseOutBack(k));
                yield return null;
            }
            bannerCg.alpha = 1; bannerRt.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 0; t < .5f; t += Time.unscaledDeltaTime) { bannerCg.alpha = 1 - t / .5f; bannerRt.localScale = Vector3.one * (1 + .08f * t / .5f); yield return null; }
            bannerCg.alpha = 0; bannerCo = null;
        }

        // ================= relic draft =================
        void OpenDraftUI()
        {
            if (S.rg.offer.Count == 0 || transitioning) return;
            draftOpen = true; draftRoot.SetActive(true); draftRoot.transform.SetAsLastSibling();
            draftTitle.text = "遺物を選ぶ";
            draftSub.text = "海の底から、3つの遺物が流れてきた。ひとつだけ持っていける（この潜航のあいだ）。　" +
                C((S.rg.dr + 1) + " / " + Rogue.DRAFT_AT.Length + " 個目", Pal.GoldHex);
            RebuildCards();
        }
        void CloseDraft() { draftOpen = false; if (draftRoot != null) draftRoot.SetActive(false); }
        void RerollDraft()
        {
            if (Rogue.Reroll(S, Rnd)) { sfx.Draft(); RebuildCards(); } else sfx.No();
        }

        void RebuildCards()
        {
            // 横長は横並び、縦長は縦並び（LayoutGroup は1つの物に1つなので作り直す）
            int idx = draftCards.GetSiblingIndex();
            var old = draftCards.gameObject; old.SetActive(false); old.transform.SetParent(null, false); Destroy(old);
            bool wide = Screen.width >= Screen.height;
            draftCards = UIKit.RT("Cards", draftCol); draftCards.SetSiblingIndex(idx);
            HorizontalOrVerticalLayoutGroup lg = wide ? (HorizontalOrVerticalLayoutGroup)draftCards.gameObject.AddComponent<HorizontalLayoutGroup>() : draftCards.gameObject.AddComponent<VerticalLayoutGroup>();
            lg.spacing = 22; lg.childAlignment = TextAnchor.MiddleCenter; lg.childControlWidth = true; lg.childControlHeight = true; lg.childForceExpandWidth = !wide; lg.childForceExpandHeight = false;
            draftCol.sizeDelta = new Vector2(wide ? 1100 : 760, 0);
            var pops = new List<HoverPop>();
            for (int k = 0; k < S.rg.offer.Count; k++)
            {
                Relic x; if (!Rogue.RI.TryGetValue(S.rg.offer[k], out x)) continue;
                pops.Add(Card(draftCards, x, k, wide));
            }
            bool can = S.rg.rerolls < 1;
            rerollTx.text = can ? "引き直す（あと1回）" : "引き直し済み"; rerollBtn.interactable = can;
            StartCoroutine(CardsIn(pops));
        }

        HoverPop Card(Transform p, Relic x, int idx, bool wide)
        {
            Color rc = Pal.Hex(Rogue.RAR_COL[x.r]); string rh = Rogue.RAR_COL[x.r];
            var frame = UIKit.Img(p, "Card", UIKit.Round8, rc, true);
            if (wide) UIKit.LE(frame, 320, 400, 320, 400); else UIKit.LE(frame, -1, 168, -1, 168, 1);
            if (x.r == 3) frame.gameObject.AddComponent<RainbowTint>();
            var btn = frame.gameObject.AddComponent<Button>(); btn.targetGraphic = frame; btn.navigation = new Navigation { mode = Navigation.Mode.None };
            string id = x.id; btn.onClick.AddListener(() => PickRelic(id));
            var hp = frame.gameObject.AddComponent<HoverPop>(); hp.appear = 0;
            var inner = UIKit.Img(frame.transform, "Inner", UIKit.Round8, x.r >= 2 ? Pal.Hex("#0b1830") : Pal.Hex("#041c26")); UIKit.Stretch(inner.rectTransform, 3, 3, 3, 3);
            HorizontalOrVerticalLayoutGroup lg = wide ? (HorizontalOrVerticalLayoutGroup)inner.gameObject.AddComponent<VerticalLayoutGroup>() : inner.gameObject.AddComponent<HorizontalLayoutGroup>();
            lg.padding = new RectOffset(20, 20, 22, 18); lg.spacing = wide ? 10 : 18; lg.childAlignment = wide ? TextAnchor.UpperCenter : TextAnchor.MiddleLeft;
            lg.childControlWidth = true; lg.childControlHeight = true; lg.childForceExpandWidth = false; lg.childForceExpandHeight = false; // 印が横に伸びないように
            // 印
            var gl = UIKit.Img(inner.transform, "Glyph", UIKit.Circle, Pal.A(rc, .16f)); UIKit.Outline(gl.gameObject, Pal.A(rc, .9f));
            float gs = wide ? 104 : 92; UIKit.LE(gl, gs, gs, gs, gs, 0, 0); gl.preserveAspect = true;
            var gt = UIKit.Txt(gl.transform, x.g, wide ? 50 : 44, rc, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(gt.rectTransform);
            var halo = gl.gameObject.AddComponent<Shadow>(); halo.effectColor = Pal.A(rc, .5f); halo.effectDistance = Vector2.zero;
            // 文字
            var tv = UIKit.VList(inner.transform, "Text", 6); UIKit.LE(tv, -1, -1, -1, -1, 1);
            if (wide) tv.childAlignment = TextAnchor.UpperCenter;
            var anchor = wide ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            int lv = Rogue.Lv(S, x.id);
            UIKit.Txt(tv.transform, C(Rogue.RAR_N[x.r], rh) + (S.rg.seen.Contains(x.id) ? "" : "  " + C("NEW", "#ff8a6b")), 16, rc, anchor, FontStyle.Bold);
            UIKit.Txt(tv.transform, x.n, wide ? 27 : 24, Pal.Ink, anchor, FontStyle.Bold);
            UIKit.Txt(tv.transform, x.d, 18, Pal.Hex("#cfe6e2"), anchor);
            UIKit.Txt(tv.transform, (lv > 0 ? "Lv." + lv + " → " + (lv + 1) : "") + (x.max > 1 ? "（最大 Lv." + x.max + "）" : ""), 15, Pal.Mut, anchor);
            UIKit.Txt(tv.transform, "[" + (idx + 1) + "] で選ぶ", 14, Pal.A(Pal.Mut, .8f), anchor);
            return hp;
        }

        IEnumerator CardsIn(List<HoverPop> pops)
        {
            for (int k = 0; k < pops.Count; k++)
            {
                var hp = pops[k]; float delay = k * .09f;
                StartCoroutine(Appear(hp, delay));
            }
            yield break;
        }
        IEnumerator Appear(HoverPop hp, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            var cg = hp.GetComponent<CanvasGroup>(); if (cg == null) cg = hp.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < .4f; t += Time.unscaledDeltaTime)
            {
                if (hp == null) yield break;
                hp.appear = t / .4f; cg.alpha = Mathf.Clamp01(t / .2f); yield return null;
            }
            if (hp == null) yield break;
            hp.appear = 1; cg.alpha = 1;
        }

        void PickRelic(string id)
        {
            if (!draftOpen) return;
            var x = Rogue.Take(S, id); if (x == null) return;
            D = GameCore.Recalc(S); CloseDraft();
            Color rc = Pal.Hex(Rogue.RAR_COL[x.r]);
            sfx.Pick(x.r); scene.GoldRing(); scene.pulse = 1;
            scene.Burst(scene.LX, scene.LY, rc, 30 + x.r * 15, 1.4f);
            if (particles != null) particles.Sparks(scene.LX, scene.LY, rc, 30 + x.r * 20, 320 + x.r * 60);
            Banner("遺物「" + x.n + "」", x.d, rc, 1.1f); FlashFx(rc, .12f + .08f * x.r); Shake(2 + x.r * 3);
            relicHudSig = ""; relicSig = ""; upSig = "";
            Save();
        }

        void DraftKeys()
        {
            if (S.rg.offer.Count == 0) { CloseDraft(); return; }
            if (KeyDown(KeyCode.Escape)) { CloseDraft(); return; }
            if (KeyDown(KeyCode.R)) { RerollDraft(); return; }
            KeyCode[] keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
            for (int k = 0; k < keys.Length && k < S.rg.offer.Count; k++) if (KeyDown(keys[k])) { PickRelic(S.rg.offer[k]); return; }
        }
        static bool KeyDown(KeyCode k)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(k);
#elif ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return false;
            switch (k)
            {
                case KeyCode.Alpha1: return kb.digit1Key.wasPressedThisFrame;
                case KeyCode.Alpha2: return kb.digit2Key.wasPressedThisFrame;
                case KeyCode.Alpha3: return kb.digit3Key.wasPressedThisFrame;
                case KeyCode.Escape: return kb.escapeKey.wasPressedThisFrame;
                case KeyCode.R: return kb.rKey.wasPressedThisFrame;
            }
            return false;
#else
            return false;
#endif
        }

        // ================= abyss tab: relics =================
        Transform relicList; Text relicH, relicNext; string relicSig = "";
        void BuildRelicSection(Transform p)
        {
            var box = Box(p, Pal.Hex("#0b2230"), 18, 8); box.GetComponent<UnityEngine.UI.Outline>().effectColor = Pal.A(Pal.Gold, .35f);
            relicH = H3(box.transform, "この潜航の遺物");
            relicNext = SmallT(box.transform, "");
            relicList = UIKit.VList(box.transform, "Relics", 6).transform;
        }
        void UpdRelicSection()
        {
            var g = S.rg;
            relicNext.text = g.offer.Count > 0 ? C(B("遺物の3択が待っています（場面の右上のボタンから選べます）"), Pal.GoldHex)
                : g.dr < Rogue.DRAFT_AT.Length ? "次の遺物まで あと " + F(Math.Max(0, Rogue.DRAFT_AT[g.dr] - S.run)) + " の光（この潜航で集めた光）"
                : "この潜航で受け取れる遺物は、すべて受け取った。";
            string sig = string.Join(",", g.rel.Select(kv => kv.Key + kv.Value)) + "|" + g.seen.Count + "|" + S.set.fmt;
            if (sig == relicSig) return; relicSig = sig;
            Clear(relicList);
            int n = g.rel.Values.Sum();
            relicH.text = "この潜航の遺物（" + n + "）　" + C("<size=16>遺物図鑑 " + g.seen.Count + " / " + Rogue.R.Count + "</size>", Pal.MutHex);
            if (n == 0) { SmallT(relicList, "まだない。この潜航で光を集めると、節目ごとに3つの中から1つ選べる。潜航すると手放す。"); return; }
            foreach (var x in Rogue.R)
            {
                int lv = Rogue.Lv(S, x.id); if (lv <= 0) continue; Transform right;
                ListItem(relicList, x.n + (lv > 1 ? "  Lv." + lv : ""), x.d, x.r == 3 ? "act" : x.r == 2 ? "gl" : "got", out right);
                UIKit.Txt(right, Rogue.RAR_N[x.r], 15, Pal.Hex(Rogue.RAR_COL[x.r]), TextAnchor.MiddleRight, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }

        // ================= stats =================
        IEnumerable<string[]> DopaStatRows()
        {
            var g = S.rg;
            yield return new[] { "最高コンボ", G(g.comboMax) };
            yield return new[] { "会心", G(g.crits) + " 回" };
            yield return new[] { "深海の大発光", g.fvN + " 回" };
            yield return new[] { "つかまえたレア個体", string.Join(" / ", Enumerable.Range(0, 4).Select(t => Rogue.TIER_N[t] + " " + g.rareN[t])) };
            yield return new[] { "遺物図鑑", g.seen.Count + " / " + Rogue.R.Count };
            yield return new[] { "臨時イベント", g.evN + " 回" };
        }

        // ================= settings =================
        const string PREF_BLOOM = "DeepSeaLantern.bloom", PREF_SHAKE = "DeepSeaLantern.shake";
        bool BloomOn { get { return PlayerPrefs.GetInt(PREF_BLOOM, 1) == 1; } set { PlayerPrefs.SetInt(PREF_BLOOM, value ? 1 : 0); PlayerPrefs.Save(); } }
        bool ShakeOn { get { return PlayerPrefs.GetInt(PREF_SHAKE, 1) == 1; } set { PlayerPrefs.SetInt(PREF_SHAKE, value ? 1 : 0); PlayerPrefs.Save(); } }
        Text optBloomT, optShakeT;
        void BuildDopaSettings(Transform p)
        {
            if (postFx != null && postFx.Supported)
            {
                CheckBtn(p, "", () => { BloomOn = !BloomOn; SyncSettings(); }, out optBloomT);
                CheckBtn(p, "", () => { ShakeOn = !ShakeOn; SyncSettings(); if (ShakeOn) Shake(8); }, out optShakeT);
            }
        }
        void SyncDopaSettings()
        {
            if (optBloomT != null) optBloomT.text = (BloomOn ? "■ " : "□ ") + "光のにじみ（ブルーム）";
            if (optShakeT != null) optShakeT.text = (ShakeOn ? "■ " : "□ ") + "画面のゆれと色のずれ（会心・大発光）";
            if (particles != null && S != null) particles.on = S.set.fx;
        }

        // ================= load =================
        void DopaAfterLoad()
        {
            CloseDraft(); draftAuto = false; relicHudSig = ""; relicSig = "";
            wasFever = Rogue.InFever(S, now);
            if (wasFever) { feverTotal = Math.Max(1, Rogue.FeverLeft(S, now)); sfx.Fever(true); }
            else sfx.Fever(false);
            if (scene != null) scene.HideRare();
            if (particles != null) particles.Clear();
        }
    }

    /// <summary>カーソルを乗せるとふわっと大きくなる。appear（0→1）で出てくるときの弾みもつける</summary>
    public class HoverPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float hoverScale = 1.06f, appear = 1;
        float target = 1, cur = 1;
        public void OnPointerEnter(PointerEventData e) { target = hoverScale; }
        public void OnPointerExit(PointerEventData e) { target = 1; }
        void OnDisable() { target = 1; cur = 1; }
        void Update()
        {
            cur = Mathf.Lerp(cur, target, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 14));
            transform.localScale = Vector3.one * cur * Mathf.LerpUnclamped(.6f, 1f, SeaScene.EaseOutBack(Mathf.Clamp01(appear)));
        }
    }
}
