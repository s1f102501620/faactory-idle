// 深海ランタン — 遺物カード（プレハブにする部品）
// 「深海ランタン > URP・Cinemachine・Timeline をセットアップ」で Resources/DeepSeaLanternRelicCard.prefab として保存される。
// 動き（出てくる・ゆらぐ・選ばれる・消える）は Animator が受け持つ。プレハブがなければコードで同じ形を組み立てて、コードで動かす。
using System;
using UnityEngine;
using UnityEngine.UI;
using DeepSeaLantern.Core;

namespace DeepSeaLantern
{
    [DisallowMultipleComponent]
    public class RelicCardView : MonoBehaviour
    {
        public const string PREFAB = "DeepSeaLanternRelicCard";
        public static readonly int PICK = Animator.StringToHash("Pick"), DISMISS = Animator.StringToHash("Dismiss");

        [Header("部品")]
        public LayoutElement layout;
        public CanvasGroup group;
        public Animator animator;
        public Image body, inner, glyph;
        public Button button;
        public HoverPop hover;
        public Text glyphText, rarityText, nameText, descText, levelText, keyText;
        public RectTransform textCol;

        public bool Animated { get { return animator != null && animator.runtimeAnimatorController != null; } }

        /// <summary>カードの形をコードで組み立てる（セットアップでプレハブを作るときにも使う）</summary>
        public static RelicCardView Build(Transform parent)
        {
            var root = UIKit.RT("RelicCard", parent);
            var v = root.gameObject.AddComponent<RelicCardView>();
            v.layout = root.gameObject.AddComponent<LayoutElement>();
            v.group = root.gameObject.AddComponent<CanvasGroup>();
            // Animator は根の大きさ・回転・透明度を、HoverPop は Body の大きさを動かす（同じものを2つで取り合わないように分ける）
            v.body = UIKit.Img(root, "Body", UIKit.Round8, Color.white, true); UIKit.Stretch(v.body.rectTransform);
            v.button = v.body.gameObject.AddComponent<Button>(); v.button.targetGraphic = v.body; v.button.navigation = new Navigation { mode = Navigation.Mode.None };
            v.hover = v.body.gameObject.AddComponent<HoverPop>();
            v.inner = UIKit.Img(v.body.transform, "Inner", UIKit.Round8, Color.black); UIKit.Stretch(v.inner.rectTransform, 3, 3, 3, 3);
            v.glyph = UIKit.Img(v.inner.transform, "Glyph", UIKit.Circle, Color.white); v.glyph.preserveAspect = true;
            UIKit.Outline(v.glyph.gameObject, Color.white);
            v.glyphText = UIKit.Txt(v.glyph.transform, "", 50, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold); UIKit.Stretch(v.glyphText.rectTransform);
            var halo = v.glyph.gameObject.AddComponent<Shadow>(); halo.effectDistance = Vector2.zero;
            var tv = UIKit.VList(v.inner.transform, "Text", 6); UIKit.LE(tv, -1, -1, -1, -1, 1); v.textCol = (RectTransform)tv.transform;
            v.rarityText = UIKit.Txt(tv.transform, "", 16, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
            v.nameText = UIKit.Txt(tv.transform, "", 27, Pal.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            v.descText = UIKit.Txt(tv.transform, "", 18, Pal.Hex("#cfe6e2"), TextAnchor.UpperCenter);
            v.levelText = UIKit.Txt(tv.transform, "", 15, Pal.Mut, TextAnchor.UpperCenter);
            v.keyText = UIKit.Txt(tv.transform, "", 14, Pal.A(Pal.Mut, .8f), TextAnchor.UpperCenter);
            v.SetWide(true);
            return v;
        }

        /// <summary>横長の画面では縦長のカードを横に並べ、縦長の画面では横長のカードを縦に積む</summary>
        public void SetWide(bool wide)
        {
            if (wide) { layout.minWidth = layout.preferredWidth = 320; layout.minHeight = layout.preferredHeight = 400; layout.flexibleWidth = -1; }
            else { layout.minWidth = layout.preferredWidth = -1; layout.minHeight = layout.preferredHeight = 168; layout.flexibleWidth = 1; }
            // 中の並べ方（LayoutGroup は1つの物に1つなので、向きが違えば入れ替える）
            var old = inner.GetComponent<HorizontalOrVerticalLayoutGroup>();
            bool ok = old != null && (wide ? old is VerticalLayoutGroup : old is HorizontalLayoutGroup);
            if (!ok)
            {
                if (old != null) DestroyImmediate(old);
                if (wide) inner.gameObject.AddComponent<VerticalLayoutGroup>(); else inner.gameObject.AddComponent<HorizontalLayoutGroup>();
            }
            var lg = inner.GetComponent<HorizontalOrVerticalLayoutGroup>();
            lg.padding = new RectOffset(20, 20, 22, 18); lg.spacing = wide ? 10 : 18; lg.childAlignment = wide ? TextAnchor.UpperCenter : TextAnchor.MiddleLeft;
            lg.childControlWidth = true; lg.childControlHeight = true; lg.childForceExpandWidth = false; lg.childForceExpandHeight = false; // 印が横に伸びないように
            float gs = wide ? 104 : 92; UIKit.LE(glyph, gs, gs, gs, gs, 0, 0);
            glyphText.fontSize = wide ? 50 : 44; nameText.fontSize = wide ? 27 : 24;
            var anchor = wide ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            textCol.GetComponent<VerticalLayoutGroup>().childAlignment = anchor;
            foreach (var t in new[] { rarityText, nameText, descText, levelText, keyText }) t.alignment = anchor;
        }

        /// <summary>遺物の中身を入れる</summary>
        public void Bind(Relic x, int lv, bool seen, int idx, Action onPick)
        {
            Color rc = Pal.Hex(Rogue.RAR_COL[x.r]);
            // 実行中に作る絵（スプライト）はプレハブに保存できないので、ここで付け直す
            body.sprite = UIKit.Round8; inner.sprite = UIKit.Round8; glyph.sprite = UIKit.Circle;
            body.color = rc;
            inner.color = x.r >= 2 ? Pal.Hex("#0b1830") : Pal.Hex("#041c26");
            glyph.color = Pal.A(rc, .16f);
            var ol = glyph.GetComponent<UnityEngine.UI.Outline>(); if (ol != null) ol.effectColor = Pal.A(rc, .9f);
            foreach (var s in glyph.GetComponents<Shadow>()) if (!(s is UnityEngine.UI.Outline)) s.effectColor = Pal.A(rc, .5f);
            if (x.r == 3 && body.GetComponent<RainbowTint>() == null) body.gameObject.AddComponent<RainbowTint>(); // 伝説は枠が虹色にめぐる
            glyphText.text = x.g; glyphText.color = rc;
            rarityText.text = "<color=" + Rogue.RAR_COL[x.r] + ">" + Rogue.RAR_N[x.r] + "</color>" + (seen ? "" : "  <color=#ff8a6b>NEW</color>");
            rarityText.color = rc;
            nameText.text = x.n; descText.text = x.d;
            levelText.text = (lv > 0 ? "Lv." + lv + " → " + (lv + 1) : "") + (x.max > 1 ? "（最大 Lv." + x.max + "）" : "");
            keyText.text = "[" + (idx + 1) + "] で選ぶ";
            button.onClick.RemoveAllListeners();
            if (onPick != null) button.onClick.AddListener(() => onPick());
        }

        /// <summary>出てくる前の状態にしておく（Animator は有効にした瞬間に Appear から始まる）</summary>
        public void Hide()
        {
            group.alpha = 0;
            if (animator != null) animator.enabled = false;
        }
        public void Show()
        {
            if (Animated) { animator.updateMode = AnimatorUpdateMode.UnscaledTime; animator.enabled = true; }
        }
        public void Pick() { group.interactable = false; if (Animated) animator.SetTrigger(PICK); }
        public void Dismiss() { group.interactable = false; if (Animated) animator.SetTrigger(DISMISS); }
    }
}
