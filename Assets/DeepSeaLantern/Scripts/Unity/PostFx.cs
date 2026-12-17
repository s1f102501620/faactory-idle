// 深海ランタン — カメラのポストプロセス（ブルーム・画面のゆれ・色収差・フラッシュ）
// Built-in レンダーパイプラインの OnRenderImage を使う。シェーダーが使えない環境では自分で切れる。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeepSeaLantern
{
    [RequireComponent(typeof(Camera))]
    public class PostFx : MonoBehaviour
    {
        [Header("Bloom")]
        [Range(0, 3)] public float intensity = .75f;
        [Range(0, 1)] public float threshold = .62f;
        [Range(.01f, 1)] public float knee = .35f;
        [Range(1, 8)] public int iterations = 6;
        [Header("場面の四角（画面の uv、左下原点）")]
        public Rect sceneUv = new Rect(0, 0, 1, 1);
        [Header("揺れ・色")]
        public Vector2 shake;           // uv
        [Range(0, .05f)] public float aberration;
        [Range(-1, 1)] public float saturation;
        [Range(0, 1)] public float vignette;
        public Color flash = Color.white;
        [Range(0, 1)] public float flashAmount;

        Material mat;
        readonly List<RenderTexture> chain = new List<RenderTexture>();
        static readonly int ID_Bloom = Shader.PropertyToID("_Bloom"), ID_Rect = Shader.PropertyToID("_Rect"), ID_Shake = Shader.PropertyToID("_Shake"),
            ID_Flash = Shader.PropertyToID("_Flash"), ID_Sat = Shader.PropertyToID("_Sat"), ID_BloomTex = Shader.PropertyToID("_BloomTex");

        public bool Supported { get; private set; }

        void Awake()
        {
            var sh = Resources.Load<Shader>("DeepSeaLanternPostFx");
            // URP / HDRP では OnRenderImage が呼ばれないので、何もしない
            Supported = sh != null && sh.isSupported && GraphicsSettings.currentRenderPipeline == null;
            if (Supported) mat = new Material(sh) { name = "DeepSeaLantern PostFx", hideFlags = HideFlags.HideAndDontSave };
            else { Debug.Log("深海ランタン: ポストプロセス（ブルーム）は使えない環境なので切ります"); enabled = false; }
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetVector(ID_Bloom, new Vector4(threshold, knee, intensity, 0));
            mat.SetVector(ID_Rect, new Vector4(sceneUv.xMin, sceneUv.yMin, sceneUv.xMax, sceneUv.yMax));
            mat.SetVector(ID_Shake, new Vector4(shake.x, shake.y, aberration, vignette));
            mat.SetVector(ID_Flash, new Vector4(flash.r, flash.g, flash.b, flashAmount));
            mat.SetFloat(ID_Sat, saturation);

            var fmt = src.format;
            int w = Mathf.Max(1, src.width / 2), h = Mathf.Max(1, src.height / 2);
            RenderTexture cur = null;
            if (intensity > 0.001f)
            {
                cur = RenderTexture.GetTemporary(w, h, 0, fmt);
                cur.filterMode = FilterMode.Bilinear;
                Graphics.Blit(src, cur, mat, 0);
                chain.Clear();
                for (int i = 1; i < iterations; i++)
                {
                    w /= 2; h /= 2; if (w < 2 || h < 2) break;
                    var next = RenderTexture.GetTemporary(w, h, 0, fmt); next.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(cur, next, mat, 1);
                    chain.Add(cur); cur = next;
                }
                // 小さい方から足し合わせながら戻る（加算のパス）
                for (int i = chain.Count - 1; i >= 0; i--)
                {
                    var up = chain[i];
                    Graphics.Blit(cur, up, mat, 2);
                    RenderTexture.ReleaseTemporary(cur);
                    cur = up;
                }
                chain.Clear();
                mat.SetTexture(ID_BloomTex, cur);
            }
            else mat.SetTexture(ID_BloomTex, Texture2D.blackTexture);
            Graphics.Blit(src, dst, mat, 3);
            if (cur != null) RenderTexture.ReleaseTemporary(cur);
        }
    }
}
