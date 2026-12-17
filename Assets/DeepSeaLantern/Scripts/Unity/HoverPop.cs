// 深海ランタン — カーソルを乗せると少し大きくなる（遺物カードの Body に付く。プレハブに入るので1ファイル1クラス）
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeepSeaLantern
{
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
