// 深海ランタン — Unity の ParticleSystem で描く演出（大発光の光の嵐・会心の火花・泡・流れ星）
// 海の場面を描くカメラの前に置き、Overlay のパネルより下に描かれる。座標は場面の座標（左上原点、y 下向き）で受け取る。
using UnityEngine;

namespace DeepSeaLantern
{
    public class FxParticles : MonoBehaviour
    {
        public Camera cam;
        public RectTransform scene;     // 場面の四角（pivot 左上）
        public int sortingOrder = 11;
        public bool on = true;

        ParticleSystem storm, sparks, bubbles;
        Material mat;
        float lastW = -1, lastH = -1;
        public bool Ready { get { return mat != null; } }

        public void Build()
        {
            var sh = Resources.Load<Shader>("DeepSeaLanternParticleAdd");
            if (sh == null || !sh.isSupported) { Debug.Log("深海ランタン: パーティクル用のシェーダーが使えないので、Unity のパーティクル演出は切ります"); return; }
            mat = new Material(sh) { name = "DeepSeaLantern Particles", mainTexture = UIKit.Glow.texture };
            storm = Make("FeverStorm", 600, true);
            sparks = Make("Sparks", 500, false);
            bubbles = Make("Bubbles", 80, true);
            SetupStorm(); SetupSparks(); SetupBubbles();
        }

        ParticleSystem Make(string name, int max, bool loop)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = loop; m.playOnAwake = false; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy; m.duration = 5;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = mat; r.renderMode = ParticleSystemRenderMode.Billboard; r.sortingOrder = sortingOrder;
            r.minParticleSize = 0; r.maxParticleSize = 1;
            return ps;
        }

        static ParticleSystem.MinMaxGradient Colors(params string[] hex)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[hex.Length]; for (int i = 0; i < hex.Length; i++) ck[i] = new GradientColorKey(Pal.Hex(hex[i]), hex.Length == 1 ? 0 : i / (float)(hex.Length - 1));
            g.SetKeys(ck, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }
        static Gradient FadeInOut(float peak = 1)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, .2f), new GradientAlphaKey(peak * .8f, .7f), new GradientAlphaKey(0, 1) });
            return g;
        }

        void SetupStorm()
        {
            var m = storm.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f); m.startSpeed = 0;
            m.startColor = Colors("#ff8a6b", "#ffd36b", "#7df9e4", "#ff9edb");
            var sh = storm.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            var col = storm.colorOverLifetime; col.enabled = true; col.color = FadeInOut(.9f);
            var sz = storm.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .4f, 1, 1.1f));
            var no = storm.noise; no.enabled = true; no.frequency = .6f; no.scrollSpeed = .4f; no.quality = ParticleSystemNoiseQuality.Medium;
            var vel = storm.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            storm.Play();
        }
        void SetupSparks()
        {
            var m = sparks.main; m.startLifetime = 1; m.startSpeed = 0; m.gravityModifier = 0;
            var lv = sparks.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 2.2f; lv.dampen = .08f; lv.limit = 1000;
            var col = sparks.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.9f, .5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = sparks.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .2f));
            var tr = sparks.trails; tr.enabled = true; tr.ratio = .55f; tr.lifetime = .22f; tr.minVertexDistance = .02f; tr.dieWithParticles = true;
            tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0)); tr.inheritParticleColor = true;
            var r = sparks.GetComponent<ParticleSystemRenderer>(); r.trailMaterial = mat;
            sparks.Play();
        }
        void SetupBubbles()
        {
            var m = bubbles.main; m.startLifetime = new ParticleSystem.MinMaxCurve(6, 10); m.startSpeed = 0;
            m.startColor = new ParticleSystem.MinMaxGradient(Pal.A(Pal.Hex("#bfe9f0"), .35f), Pal.A(Pal.Hex("#7df9e4"), .2f));
            var sh = bubbles.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            var col = bubbles.colorOverLifetime; col.enabled = true; col.color = FadeInOut();
            var no = bubbles.noise; no.enabled = true; no.frequency = .3f; no.quality = ParticleSystemNoiseQuality.Low;
            var vel = bubbles.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            var em = bubbles.emission; em.rateOverTime = 2.5f;
            bubbles.Play();
        }

        // ---------- coordinates ----------
        float W { get { return Mathf.Max(1, scene.rect.width); } }
        float H { get { return Mathf.Max(1, scene.rect.height); } }
        /// <summary>場面の 1 単位（キャンバスの px）が、ワールドで何単位か</summary>
        float Unit { get { return scene.lossyScale.y; } }
        /// <summary>場面の座標 → カメラの前（キャンバスより手前）のワールド座標</summary>
        public Vector3 ToWorld(float x, float y)
        {
            var p = scene.TransformPoint(new Vector3(x - scene.pivot.x * W, -y + (1 - scene.pivot.y) * H, 0));
            if (cam != null) { var z = cam.transform.position + cam.transform.forward * Mathf.Max(cam.nearClipPlane + .5f, 2f); p.z = z.z; }
            return p;
        }

        void Update()
        {
            if (mat == null || scene == null) return;
            if (Mathf.Abs(W - lastW) > .5f || Mathf.Abs(H - lastH) > .5f || transformChanged()) { lastW = W; lastH = H; Fit(); }
        }
        Vector3 lastScale;
        bool transformChanged() { if (scene.lossyScale == lastScale) return false; lastScale = scene.lossyScale; return true; }

        void Fit()
        {
            float u = Unit;
            // 光の嵐：場面の下の縁から湧いて、上へ流れる
            var ss = storm.shape; ss.position = Vector3.zero; ss.rotation = Vector3.zero;
            storm.transform.position = ToWorld(W * .5f, H * 1.02f); ss.scale = new Vector3(W * .92f * u, 1 * u, .01f);
            var m = storm.main; m.startSize = new ParticleSystem.MinMaxCurve(6 * u, 22 * u);
            var v = storm.velocityOverLifetime; v.x = new ParticleSystem.MinMaxCurve(-18 * u, 18 * u); v.y = new ParticleSystem.MinMaxCurve(H * .28f * u, H * .42f * u); v.z = new ParticleSystem.MinMaxCurve(0, 0); // 3軸とも同じ種類の値にする（混ぜると Unity がエラーを出す）
            var no = storm.noise; no.strength = 40 * u;
            var bs = bubbles.shape; bs.position = Vector3.zero;
            bubbles.transform.position = ToWorld(W * .5f, H * .95f); bs.scale = new Vector3(W * .9f * u, H * .1f * u, .01f);
            var bm = bubbles.main; bm.startSize = new ParticleSystem.MinMaxCurve(3 * u, 8 * u);
            var bv = bubbles.velocityOverLifetime; bv.x = new ParticleSystem.MinMaxCurve(0, 0); bv.y = new ParticleSystem.MinMaxCurve(14 * u, 30 * u); bv.z = new ParticleSystem.MinMaxCurve(0, 0);
            var bn = bubbles.noise; bn.strength = 10 * u;
            var tr = sparks.trails; tr.minVertexDistance = 2 * u;
        }

        // ---------- api ----------
        /// <summary>大発光の嵐の強さ（0 = 止める）</summary>
        public void Storm(float rate)
        {
            if (mat == null) return;
            var em = storm.emission; em.rateOverTime = on ? rate : 0;
        }
        public void Ambient(bool enable)
        {
            if (mat == null) return;
            var em = bubbles.emission; em.rateOverTime = enable && on ? 2.5f : 0;
        }
        /// <summary>火花を (x, y) から放射状に散らす</summary>
        public void Sparks(float x, float y, Color col, int n, float speed = 260, float size = 9, float life = .9f)
        {
            if (mat == null || !on) return;
            float u = Unit; var pos = ToWorld(x, y);
            var p = new ParticleSystem.EmitParams();
            for (int k = 0; k < n; k++)
            {
                float a = Random.value * Mathf.PI * 2, s = speed * (.35f + Random.value * .9f);
                p.position = pos; p.velocity = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * s * u;
                var c = Color.Lerp(col, Color.white, Random.value * .35f); c.a = 1; p.startColor = c;
                p.startSize = size * (.5f + Random.value) * u; p.startLifetime = life * (.6f + Random.value * .7f);
                sparks.Emit(p, 1);
            }
        }
        /// <summary>流れ星：from から to へ光の粒が飛ぶ（尾つき）</summary>
        public float Meteor(Vector2 from, Vector2 to, Color col)
        {
            if (mat == null || !on) return 0;
            float u = Unit, dur = .9f; var a = ToWorld(from.x, from.y); var b = ToWorld(to.x, to.y);
            var p = new ParticleSystem.EmitParams { position = a, velocity = (b - a) / dur, startColor = col, startSize = 26 * u, startLifetime = dur };
            sparks.Emit(p, 1);
            for (int k = 0; k < 14; k++)
            {
                p.position = a + (b - a) * (k / 40f); p.startSize = (14 - k) * 1.2f * u; p.startLifetime = dur * (1 - k / 40f);
                sparks.Emit(p, 1);
            }
            return dur;
        }
        public void Clear() { if (mat == null) return; sparks.Clear(); storm.Clear(); }
    }
}
