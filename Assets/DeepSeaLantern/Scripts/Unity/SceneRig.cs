// 深海ランタン — シーンの仕掛け（URP の Volume・Cinemachine のカメラと Impulse・Timeline）
// セットアップが作る Scenes/DeepSea.unity に置かれ、GameController はここから演出の道具を受け取る。
// このコンポーネントがないシーンでは、これまでどおりコードだけで組み立てる（Built-in のポストプロセスにもどる）。
using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Cinemachine;

namespace DeepSeaLantern
{
    /// <summary>Timeline の DslFxTrack が毎フレーム書き込む値（0 ならなにもしない）</summary>
    public struct FxFrame
    {
        public float bloom, flash, aberration, exposure;
        public Color flashColor;
    }

    [DisallowMultipleComponent]
    public class SceneRig : MonoBehaviour
    {
        [Header("カメラ（Cinemachine）")]
        public Camera cam;
        public CinemachineBrain brain;
        [Tooltip("ふだんのカメラ")] public CinemachineCamera idleCam;
        [Tooltip("大発光のあいだのカメラ（少し寄って傾く）")] public CinemachineCamera feverCam;
        [Tooltip("大発光の始まりに一瞬ぐっと寄るカメラ（Timeline が使う）")] public CinemachineCamera punchCam;
        [Tooltip("潜航の場面のカメラ（Timeline のアニメーションで沈む）")] public CinemachineCamera diveCam;
        [Tooltip("会心や大発光のゆれ")] public CinemachineImpulseSource impulse;

        [Header("ポストプロセス（URP の Volume）")]
        public Volume baseVolume;
        public Volume feverVolume;
        [Tooltip("会心の一瞬の色ずれ・ゆがみ")] public Volume kickVolume;
        [Tooltip("場面だけを白く光らせる（パネルは光らない）")] public Volume flashVolume;
        [Tooltip("大発光の重みが 0→1 になる速さ（1秒あたり）")] [Range(.5f, 10)] public float feverFade = 2.5f;

        [Header("Timeline")]
        public PlayableDirector feverIntro;
        public PlayableDirector diveCutscene;

        [Header("プレハブ")]
        public GameObject relicCardPrefab;

        [Header("場面の Canvas")]
        [Tooltip("ふだんのカメラの大きさ（場面の Canvas はこの大きさに合わせて世界に置く）")] public float baseOrtho = 5;

        /// <summary>Timeline の DslFxTrack が書く</summary>
        [NonSerialized] public FxFrame timeline;
        /// <summary>Timeline の Signal（「ドン」の拍）。GameController が受け取ってゆらしたり火花を出したりする</summary>
        public event Action Hit;
        public void TimelineHit() { if (Hit != null) Hit(); }

        public static bool UrpActive { get { return GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset; } }

        Bloom baseBloom, feverBloom; Vignette feverVig; LensDistortion feverLens; ColorAdjustments baseCol, flashCol;
        float baseBloomI, feverBloomI, feverVigI, feverLensI;
        bool inited;

        public void Init()
        {
            if (inited) return; inited = true;
            if (cam != null)
            {
                var ad = cam.GetUniversalAdditionalCameraData(); if (ad != null) ad.renderPostProcessing = true;
            }
            if (brain != null) brain.IgnoreTimeScale = true;
            foreach (var d in new[] { feverIntro, diveCutscene }) if (d != null) { d.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime; d.playOnAwake = false; }
            // .profile は実行中だけの写し（元の資産は書きかえない）
            if (baseVolume != null) { var p = baseVolume.profile; p.TryGet(out baseBloom); p.TryGet(out baseCol); }
            if (feverVolume != null) { var p = feverVolume.profile; p.TryGet(out feverBloom); p.TryGet(out feverVig); p.TryGet(out feverLens); feverVolume.weight = 0; }
            if (flashVolume != null) { flashVolume.profile.TryGet(out flashCol); flashVolume.weight = 0; }
            if (kickVolume != null) kickVolume.weight = 0;
            if (baseBloom != null) baseBloomI = baseBloom.intensity.value;
            if (feverBloom != null) feverBloomI = feverBloom.intensity.value;
            if (feverVig != null) feverVigI = feverVig.intensity.value;
            if (feverLens != null) feverLensI = feverLens.intensity.value;
        }

        /// <summary>毎フレームの演出の値をポストプロセスに渡す</summary>
        public void Drive(float dt, bool bloomOn, bool fxOn, bool fever, float beat, float pulse, float kick, float flash, Color flashColor)
        {
            if (!inited) Init();
            var tl = timeline;
            if (baseBloom != null) { baseBloom.active = bloomOn; baseBloom.intensity.value = baseBloomI + pulse * .45f + tl.bloom; }
            if (baseCol != null) baseCol.postExposure.value = tl.exposure;
            if (feverVolume != null)
            {
                feverVolume.weight = Mathf.MoveTowards(feverVolume.weight, fever ? 1 : 0, dt * feverFade);
                if (feverBloom != null) { feverBloom.active = bloomOn; feverBloom.intensity.value = feverBloomI * (.8f + .4f * beat) + tl.bloom; }
                if (feverVig != null) feverVig.intensity.value = feverVigI * (.7f + .6f * beat);
                if (feverLens != null) feverLens.active = fxOn;
                if (feverLens != null) feverLens.intensity.value = feverLensI * (.6f + .4f * beat);
            }
            if (kickVolume != null) kickVolume.weight = fxOn ? Mathf.Clamp01(kick + tl.aberration) : 0;
            if (flashVolume != null)
            {
                float w = Mathf.Clamp01(flash + tl.flash);
                flashVolume.weight = w;
                if (flashCol != null) flashCol.colorFilter.value = tl.flash > flash ? tl.flashColor : flashColor;
            }
        }

        /// <summary>カメラをゆらす（v は世界の単位。場面の高さが 2×baseOrtho）</summary>
        public void Impulse(Vector2 v)
        {
            if (impulse != null && v.sqrMagnitude > 1e-8f) impulse.GenerateImpulseWithVelocity(new Vector3(v.x, v.y, 0));
        }

        /// <summary>大発光のあいだは feverCam を一番にする（切りかえは Brain がなめらかにつなぐ）</summary>
        public void SetFever(bool on)
        {
            if (feverCam != null) feverCam.Priority = on ? 20 : 0;
        }

        public bool PlayFeverIntro() { return Play(feverIntro); }
        public bool PlayDive() { return Play(diveCutscene); }
        static bool Play(PlayableDirector d)
        {
            if (d == null || d.playableAsset == null) return false;
            d.time = 0; d.Play(); return true;
        }
    }
}
