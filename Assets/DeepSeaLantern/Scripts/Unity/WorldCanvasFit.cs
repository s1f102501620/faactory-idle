// 深海ランタン — 場面の Canvas を世界に置いて、カメラにぴったり合わせる
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaLantern
{
    /// <summary>
    /// 場面の Canvas を「世界」に置き、カメラの大きさ（baseOrtho）にぴったり合わせる。
    /// Screen Space - Camera の Canvas はカメラについて動くので、カメラを寄せても傾けても見た目が変わらない。
    /// 世界に置けば、Cinemachine の寄り・傾き・ゆれが場面にそのまま効く。
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class WorldCanvasFit : MonoBehaviour
    {
        public Vector2 reference = new Vector2(1920, 1080);
        [Range(0, 1)] public float match = .5f;
        public float baseOrtho = 5;
        Canvas canvas; CanvasScaler scaler; RectTransform rt;
        int lastW, lastH;

        void Awake() { canvas = GetComponent<Canvas>(); scaler = GetComponent<CanvasScaler>(); rt = (RectTransform)transform; Fit(); }
        void LateUpdate() { if (Screen.width != lastW || Screen.height != lastH) Fit(); }

        public void Fit()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            lastW = w; lastH = h;
            // CanvasScaler の「Scale With Screen Size」と同じ式で、UI の 1 単位が画面の何ピクセルかを決める
            float s = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(w / reference.x, 2), Mathf.Log(h / reference.y, 2), match));
            canvas.renderMode = RenderMode.WorldSpace;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(w / s, h / s);
            rt.position = Vector3.zero; rt.rotation = Quaternion.identity;
            float k = 2 * baseOrtho / (h / s);
            rt.localScale = new Vector3(k, k, k);
            // 文字のにじみを防ぐ（世界の Canvas では文字の細かさを dynamicPixelsPerUnit で決める）
            if (scaler != null) scaler.dynamicPixelsPerUnit = s;
        }
    }
}
