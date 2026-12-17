// 深海ランタン — Unity の機能をまとめて組み立てるエディタ拡張
// メニュー「深海ランタン > URP・Cinemachine・Timeline をセットアップ」で、次のものを本物の Unity の資産として作る。
//   ・URP のパイプライン資産とレンダラー（Graphics / Quality に設定）
//   ・Volume のプロファイル 4つ（ふだん・大発光・会心の一瞬・フラッシュ）
//   ・遺物カードの AnimationClip 4つと AnimatorController、カードのプレハブ（Resources）
//   ・Timeline 2本（大発光の始まり・潜航のカットシーン）と Signal
//   ・シーン Scenes/DeepSea.unity（Cinemachine のカメラ4台・Impulse・Volume・PlayableDirector・SceneRig）
// すでにある資産は上書きしない（自分で調整した値が残る）。シーンだけは「シーンを作り直す」で作り直せる。
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.Cinemachine;

namespace DeepSeaLantern.EditorTools
{
    [InitializeOnLoad]
    public static class DeepSeaLanternSetup
    {
        const string ROOT = "Assets/DeepSeaLantern";
        const string SETTINGS = ROOT + "/Settings", SCENES = ROOT + "/Scenes", TIMELINE = ROOT + "/Timeline", ANIM = ROOT + "/Animation", RES = ROOT + "/Resources";
        public const string SCENE = SCENES + "/DeepSea.unity";
        const string URP = SETTINGS + "/DeepSeaLantern_URP.asset", RENDERER = SETTINGS + "/DeepSeaLantern_URP_Renderer.asset";
        const string CARD_CTRL = ANIM + "/RelicCard.controller", CARD_PREFAB = RES + "/" + RelicCardView.PREFAB + ".prefab";
        const string TL_FEVER = TIMELINE + "/FeverIntro.playable", TL_DIVE = TIMELINE + "/DiveCutscene.playable", SIGNAL = TIMELINE + "/Hit.signal";
        const string ASKED = "DeepSeaLantern.setupAsked", NEVER = "DeepSeaLantern.setupNever.";
        const string TITLE = "深海ランタン";

        // ---------- はじめて開いたときに一度だけ聞く ----------
        static DeepSeaLanternSetup() { EditorApplication.delayCall += AskOnce; }

        static void AskOnce()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(SCENE) || SessionState.GetBool(ASKED, false) || EditorPrefs.GetBool(NEVER + Application.dataPath, false)) return;
            SessionState.SetBool(ASKED, true);
            int r = EditorUtility.DisplayDialogComplex(TITLE,
                "URP（ブルームなどのポストプロセス）・Cinemachine（カメラの寄り・ゆれ）・Timeline（大発光と潜航のカットシーン）・Animator つきの遺物カードを使えるように、資産とシーンを作りますか？\n\n" +
                "グラフィックの設定が URP に切りかわります。あとでメニュー「深海ランタン」からも実行できます。",
                "セットアップする", "あとで", "もう聞かない");
            if (r == 0) Run();
            else if (r == 2) EditorPrefs.SetBool(NEVER + Application.dataPath, true);
        }

        // ---------- メニュー ----------
        [MenuItem("深海ランタン/URP・Cinemachine・Timeline をセットアップ", false, 1)]
        public static void Run() { Setup(false); }

        [MenuItem("深海ランタン/シーンを作り直す", false, 2)]
        public static void Rebuild() { Setup(true); }

        [MenuItem("深海ランタン/シーンを開く", false, 20)]
        public static void OpenScene()
        {
            if (!File.Exists(SCENE)) { Run(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(SCENE);
        }

        static void Setup(bool rebuildScene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog(TITLE, "再生を止めてから実行してください。", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                Progress("フォルダ", 0);
                Folders();
                Progress("URP のパイプライン", .1f);
                var urp = SetupUrp();
                Progress("Volume のプロファイル", .25f);
                var pBase = Profile("DSL_Base", BaseProfile);
                var pFever = Profile("DSL_Fever", FeverProfile);
                var pKick = Profile("DSL_Kick", KickProfile);
                var pFlash = Profile("DSL_Flash", FlashProfile);
                Progress("遺物カードの Animator とプレハブ", .4f);
                var card = CardPrefab();
                Progress("Timeline", .55f);
                var hit = SignalAssetAt(SIGNAL);
                var feverTl = FeverTimeline(hit);
                var diveTl = DiveTimeline(hit);
                Progress("シーン", .7f);
                if (rebuildScene || !File.Exists(SCENE))
                    BuildScene(pBase, pFever, pKick, pFlash, card, feverTl, diveTl, hit);
                AddToBuild();
                AssetDatabase.SaveAssets();
                Progress("仕上げ", .95f);
                EditorSceneManager.OpenScene(SCENE);
                Debug.Log("深海ランタン: セットアップしました（" + (urp != null ? AssetDatabase.GetAssetPath(urp) : "URP なし") + " / " + SCENE + "）");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog(TITLE, "セットアップの途中で止まりました。\n\n" + e.Message + "\n\nConsole に詳しい内容があります。", "OK");
                return;
            }
            finally { EditorUtility.ClearProgressBar(); }
            EditorUtility.DisplayDialog(TITLE, "できました。\n\nScenes/DeepSea.unity を開いたので、そのまま再生してください。\n" +
                "・大発光：Cinemachine のカメラが寄って傾き、Timeline の演出が入る\n・潜航：カメラが沈むカットシーン\n・会心：Impulse でゆれる\n・遺物カード：Animator で動く", "OK");
        }

        static void Progress(string what, float p) { EditorUtility.DisplayProgressBar(TITLE, what + " を作っています…", p); }

        static void Folders()
        {
            foreach (var f in new[] { SETTINGS, SCENES, TIMELINE, ANIM, RES })
                if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f));
        }

        // ================= URP =================
        static UniversalRenderPipelineAsset SetupUrp()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(URP);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create();
                AssetDatabase.CreateAsset(urp, URP);
                // 既定の Universal Renderer（ポストプロセスの資源つき）は Assets/UniversalRenderer.asset に作られるので、Settings に移す
                const string TMP = "Assets/UniversalRenderer.asset";
                string moved = null;
                if (File.Exists(TMP)) { moved = AssetDatabase.GenerateUniqueAssetPath(TMP); AssetDatabase.MoveAsset(TMP, moved); }
                urp.LoadBuiltinRendererData();
                string err = AssetDatabase.MoveAsset(TMP, RENDERER);
                if (!string.IsNullOrEmpty(err)) Debug.LogWarning("深海ランタン: レンダラーを移せませんでした: " + err);
                if (moved != null) AssetDatabase.MoveAsset(moved, TMP);
                urp.supportsHDR = true;
                EditorUtility.SetDirty(urp);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
            QualitySettings.SetQualityLevel(cur, false);
            return urp;
        }

        // ================= Volume =================
        static VolumeProfile Profile(string name, Action<VolumeProfile> fill)
        {
            string path = SETTINGS + "/" + name + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            fill(p);
            // 中の効果（Bloom など）は資産の中に入れておかないと保存されない
            foreach (var c in p.components)
            {
                c.name = c.GetType().Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            EditorUtility.SetDirty(p);
            return p;
        }

        static void BaseProfile(VolumeProfile p)
        {
            var b = p.Add<Bloom>(); b.threshold.Override(.78f); b.intensity.Override(.75f); b.scatter.Override(.7f); b.tint.Override(Pal.Hex("#c9f9ff")); b.highQualityFiltering.Override(true);
            var v = p.Add<Vignette>(); v.intensity.Override(.26f); v.smoothness.Override(.45f); v.color.Override(Pal.Hex("#00121a"));
            var g = p.Add<FilmGrain>(); g.type.Override(FilmGrainLookup.Thin1); g.intensity.Override(.14f); g.response.Override(.8f);
            var c = p.Add<ColorAdjustments>(); c.postExposure.Override(0); c.contrast.Override(6); c.saturation.Override(6);
        }
        static void FeverProfile(VolumeProfile p)
        {
            var b = p.Add<Bloom>(); b.threshold.Override(.6f); b.intensity.Override(1.5f); b.scatter.Override(.78f); b.tint.Override(Pal.Hex("#ffc6ec"));
            var c = p.Add<ColorAdjustments>(); c.saturation.Override(30); c.contrast.Override(12); c.colorFilter.Override(Pal.Hex("#fff0fb"));
            var v = p.Add<Vignette>(); v.intensity.Override(.38f); v.smoothness.Override(.55f); v.color.Override(Pal.Hex("#4a0a3a"));
            var l = p.Add<LensDistortion>(); l.intensity.Override(-.14f); l.scale.Override(1);
            var a = p.Add<ChromaticAberration>(); a.intensity.Override(.18f);
        }
        static void KickProfile(VolumeProfile p)
        {
            var a = p.Add<ChromaticAberration>(); a.intensity.Override(1);
            var l = p.Add<LensDistortion>(); l.intensity.Override(.28f); l.scale.Override(1);
        }
        static void FlashProfile(VolumeProfile p)
        {
            var c = p.Add<ColorAdjustments>(); c.postExposure.Override(2.2f); c.colorFilter.Override(Color.white);
        }

        // ================= 遺物カード：AnimationClip・AnimatorController・プレハブ =================
        static GameObject CardPrefab()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CARD_CTRL);
            if (ctrl == null)
            {
                var appear = Clip("RelicCard_Appear", .45f, false, c =>
                {
                    UiScale(c, K(0, .6f), K(.26f, 1.07f), K(.45f, 1));
                    Alpha(c, K(0, 0), K(.18f, 1));
                    UiRotZ(c, K(0, -5), K(.3f, 0));
                });
                var idle = Clip("RelicCard_Idle", 2.6f, true, c =>
                {
                    UiScale(c, K(0, 1), K(1.3f, 1.012f), K(2.6f, 1));
                    Alpha(c, K(0, 1), K(2.6f, 1));
                    UiRotZ(c, K(0, 0), K(.65f, .6f), K(1.95f, -.6f), K(2.6f, 0));
                });
                var pick = Clip("RelicCard_Pick", .4f, false, c =>
                {
                    UiScale(c, K(0, 1), K(.12f, 1.14f), K(.4f, 1.22f));
                    Alpha(c, K(0, 1), K(.1f, 1), K(.4f, 0));
                    UiRotZ(c, K(0, 0), K(.4f, 0));
                });
                var dismiss = Clip("RelicCard_Dismiss", .32f, false, c =>
                {
                    UiScale(c, K(0, 1), K(.32f, .86f));
                    Alpha(c, K(0, 1), K(.32f, 0));
                    UiRotZ(c, K(0, 0), K(.32f, 3));
                });
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(CARD_CTRL);
                ctrl.AddParameter("Pick", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Dismiss", AnimatorControllerParameterType.Trigger);
                var sm = ctrl.layers[0].stateMachine;
                var sAppear = sm.AddState("Appear"); sAppear.motion = appear; sm.defaultState = sAppear;
                var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
                var sPick = sm.AddState("Picked"); sPick.motion = pick;
                var sDis = sm.AddState("Dismissed"); sDis.motion = dismiss;
                var t = sAppear.AddTransition(sIdle); t.hasExitTime = true; t.exitTime = 1; t.duration = .05f;
                foreach (var pair in new[] { Tuple.Create(sPick, "Pick"), Tuple.Create(sDis, "Dismiss") })
                {
                    var a = sm.AddAnyStateTransition(pair.Item1);
                    a.AddCondition(AnimatorConditionMode.If, 0, pair.Item2);
                    a.hasExitTime = false; a.duration = 0; a.canTransitionToSelf = false;
                }
                EditorUtility.SetDirty(ctrl);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CARD_PREFAB);
            if (prefab != null) return prefab;
            var v = RelicCardView.Build(null);
            v.animator = v.gameObject.AddComponent<Animator>();
            v.animator.runtimeAnimatorController = ctrl;
            v.animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            prefab = PrefabUtility.SaveAsPrefabAsset(v.gameObject, CARD_PREFAB);
            UnityEngine.Object.DestroyImmediate(v.gameObject);
            return prefab;
        }

        static Keyframe K(float t, float v) { return new Keyframe(t, v, 0, 0); } // 傾き 0 = 山と谷でなめらかに止まる
        static AnimationClip Clip(string name, float len, bool loop, Action<AnimationClip> fill)
        {
            string path = ANIM + "/" + name + ".anim";
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (c != null) return c;
            c = new AnimationClip { name = name, frameRate = 60 };
            fill(c);
            var st = AnimationUtility.GetAnimationClipSettings(c); st.loopTime = loop; st.stopTime = len; AnimationUtility.SetAnimationClipSettings(c, st);
            AssetDatabase.CreateAsset(c, path);
            return c;
        }
        static void Curve(AnimationClip c, string path, Type type, string prop, params Keyframe[] k)
        {
            AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve(path, type, prop), new AnimationCurve(k));
        }
        static void UiScale(AnimationClip c, params Keyframe[] k)
        {
            Curve(c, "", typeof(RectTransform), "m_LocalScale.x", k);
            Curve(c, "", typeof(RectTransform), "m_LocalScale.y", k);
            Curve(c, "", typeof(RectTransform), "m_LocalScale.z", K(0, 1));
        }
        static void UiRotZ(AnimationClip c, params Keyframe[] k)
        {
            Curve(c, "", typeof(RectTransform), "localEulerAnglesRaw.x", K(0, 0));
            Curve(c, "", typeof(RectTransform), "localEulerAnglesRaw.y", K(0, 0));
            Curve(c, "", typeof(RectTransform), "localEulerAnglesRaw.z", k);
        }
        static void Alpha(AnimationClip c, params Keyframe[] k) { Curve(c, "", typeof(CanvasGroup), "m_Alpha", k); }

        // ================= Timeline =================
        static SignalAsset SignalAssetAt(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<SignalAsset>(path);
            if (s != null) return s;
            s = ScriptableObject.CreateInstance<SignalAsset>();
            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        // 大発光の始まり（2.4秒）：一瞬ぐっと寄って傾き、2拍目の「ドン」で光る
        static TimelineAsset FeverTimeline(SignalAsset hit)
        {
            var tl = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TL_FEVER);
            if (tl != null) return tl;
            var punch = Clip("Cam_FeverPunch", 1.2f, false, c =>
            {
                Curve(c, "PunchCam", typeof(CinemachineCamera), "Lens.OrthographicSize", K(0, 3.7f), K(1.2f, 4.4f));
                Curve(c, "PunchCam", typeof(CinemachineCamera), "Lens.Dutch", K(0, -6), K(.5f, -3), K(1.2f, -1));
            });
            tl = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(tl, TL_FEVER);
            var cam = tl.CreateTrack<CinemachineTrack>(null, "Camera");
            Shot(cam, "PunchCam", 0, 1.2, .08, .7);
            var an = tl.CreateTrack<AnimationTrack>(null, "PunchRig");
            AnimClip(an, punch, 0, 1.2);
            var fx = tl.CreateTrack<DslFxTrack>(null, "Fx");
            Fx(fx, 0, .9, .02, .8, bloom: 1.6f, flash: .55f, col: Pal.Hex("#ffd0ef"), ab: .7f);
            Fx(fx, .95, .65, .02, .6, bloom: .8f, flash: .25f, col: Pal.Hex("#ffe29a"), ab: .35f);
            var sig = tl.CreateTrack<SignalTrack>(null, "Signals");
            Emit(sig, .95, hit);
            EditorUtility.SetDirty(tl);
            return tl;
        }

        // 潜航（1.9秒）：カメラが沈みながら暗くなり、0.9秒で場面が入れかわって、上から光の中へ戻ってくる
        static TimelineAsset DiveTimeline(SignalAsset hit)
        {
            var tl = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TL_DIVE);
            if (tl != null) return tl;
            var dive = Clip("Cam_Dive", 1.9f, false, c =>
            {
                Curve(c, "DiveCam", typeof(Transform), "m_LocalPosition.x", K(0, 0));
                Curve(c, "DiveCam", typeof(Transform), "m_LocalPosition.y", K(0, 0), K(.9f, -3.2f), K(.92f, 3f), K(1.9f, 0));
                Curve(c, "DiveCam", typeof(Transform), "m_LocalPosition.z", K(0, -10));
                Curve(c, "DiveCam", typeof(CinemachineCamera), "Lens.OrthographicSize", K(0, 5), K(.9f, 3.4f), K(.92f, 6.2f), K(1.9f, 5));
                Curve(c, "DiveCam", typeof(CinemachineCamera), "Lens.Dutch", K(0, 0), K(.9f, -10), K(.92f, 8), K(1.9f, 0));
            });
            tl = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(tl, TL_DIVE);
            var cam = tl.CreateTrack<CinemachineTrack>(null, "Camera");
            Shot(cam, "DiveCam", 0, 1.9, .25, .5);
            var an = tl.CreateTrack<AnimationTrack>(null, "DiveRig");
            AnimClip(an, dive, 0, 1.9);
            var fx = tl.CreateTrack<DslFxTrack>(null, "Fx");
            Fx(fx, .3, .62, .5, .05, exposure: -3.5f);
            Fx(fx, .92, .6, .02, .55, bloom: 1f, flash: .6f, col: Pal.Hex("#b6fff0"));
            var sig = tl.CreateTrack<SignalTrack>(null, "Signals");
            Emit(sig, .92, hit);
            EditorUtility.SetDirty(tl);
            return tl;
        }

        static void Shot(CinemachineTrack t, string camName, double start, double dur, double easeIn, double easeOut)
        {
            var c = t.CreateClip<CinemachineShot>();
            c.start = start; c.duration = dur; c.easeInDuration = easeIn; c.easeOutDuration = easeOut; c.displayName = camName;
            var shot = (CinemachineShot)c.asset;
            shot.DisplayName = camName;
            shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase> { exposedName = new PropertyName(GUID.Generate().ToString()) };
        }
        static void AnimClip(AnimationTrack t, AnimationClip clip, double start, double dur)
        {
            var c = t.CreateClip<AnimationPlayableAsset>();
            ((AnimationPlayableAsset)c.asset).clip = clip;
            c.start = start; c.duration = dur; c.displayName = clip.name;
        }
        static void Fx(DslFxTrack t, double start, double dur, double easeIn, double easeOut, float bloom = 0, float flash = 0, Color? col = null, float ab = 0, float exposure = 0)
        {
            var c = t.CreateClip<DslFxClip>();
            c.start = start; c.duration = dur; c.easeInDuration = easeIn; c.easeOutDuration = easeOut;
            var a = (DslFxClip)c.asset;
            a.template.bloom = bloom; a.template.flash = flash; a.template.flashColor = col ?? Color.white; a.template.aberration = ab; a.template.exposure = exposure;
            c.displayName = exposure < 0 ? "暗く" : flash > 0 ? "光る" : "演出";
        }
        static void Emit(SignalTrack t, double time, SignalAsset s)
        {
            var m = t.CreateMarker<SignalEmitter>(time);
            m.asset = s; m.retroactive = false; m.emitOnce = false;
        }

        // ================= シーン =================
        static void BuildScene(VolumeProfile pBase, VolumeProfile pFever, VolumeProfile pKick, VolumeProfile pFlash, GameObject card, TimelineAsset feverTl, TimelineAsset diveTl, SignalAsset hit)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // カメラ（Cinemachine の Brain が動かす）
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 5; cam.nearClipPlane = .1f; cam.farClipPlane = 100;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Pal.Bg;
            camGo.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();
            var ad = cam.GetUniversalAdditionalCameraData(); ad.renderPostProcessing = true; // URP の追加データ（なければ作られる）
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, .7f);
            brain.IgnoreTimeScale = true;

            var cams = new GameObject("Cameras").transform;
            var idle = VCam("CM Idle", cams, 10, 5, 0, new Vector3(0, 0, -10));
            var fever = VCam("CM Fever", cams, 0, 4.6f, 1.6f, new Vector3(0, .12f, -10));
            var punchRig = new GameObject("PunchRig"); punchRig.transform.SetParent(cams, false); punchRig.AddComponent<Animator>();
            var punch = VCam("PunchCam", punchRig.transform, 0, 3.8f, -6, new Vector3(0, 0, -10));
            var diveRig = new GameObject("DiveRig"); diveRig.transform.SetParent(cams, false); diveRig.AddComponent<Animator>();
            var dive = VCam("DiveCam", diveRig.transform, 0, 5, 0, new Vector3(0, 0, -10));

            var impGo = new GameObject("Impulse"); impGo.transform.SetParent(cams, false);
            var imp = impGo.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            imp.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            imp.ImpulseDefinition.ImpulseDuration = .22f;
            imp.ImpulseDefinition.ImpulseChannel = 1;

            // Volume（全体にかかる。優先度の高いものが上に重なる）
            var vols = new GameObject("Volumes").transform;
            var vBase = Vol("Base", vols, pBase, 0, 1);
            var vFever = Vol("Fever", vols, pFever, 10, 0);
            var vKick = Vol("Kick", vols, pKick, 20, 0);
            var vFlash = Vol("Flash", vols, pFlash, 30, 0);

            // 仕掛け
            var rigGo = new GameObject("SceneRig");
            var rig = rigGo.AddComponent<SceneRig>();
            rig.cam = cam; rig.brain = brain; rig.idleCam = idle; rig.feverCam = fever; rig.punchCam = punch; rig.diveCam = dive; rig.impulse = imp;
            rig.baseVolume = vBase; rig.feverVolume = vFever; rig.kickVolume = vKick; rig.flashVolume = vFlash;
            rig.relicCardPrefab = card;
            var rcv = rigGo.AddComponent<SignalReceiver>();
            var ev = new UnityEvent(); UnityEventTools.AddVoidPersistentListener(ev, rig.TimelineHit);
            rcv.AddReaction(hit, ev);

            // Timeline
            var tls = new GameObject("Timelines").transform;
            rig.feverIntro = Director("FeverIntro", tls, feverTl, rig, brain, rcv, punchRig.GetComponent<Animator>(), diveRig.GetComponent<Animator>(), punch, dive);
            rig.diveCutscene = Director("DiveCutscene", tls, diveTl, rig, brain, rcv, punchRig.GetComponent<Animator>(), diveRig.GetComponent<Animator>(), punch, dive);

            // ゲーム本体（UI は実行したときに GameController がコードで組み立てる）
            new GameObject("DeepSeaLantern").AddComponent<GameController>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SCENE);
        }

        static CinemachineCamera VCam(string name, Transform parent, int priority, float ortho, float dutch, Vector3 pos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var c = go.AddComponent<CinemachineCamera>();
            c.Priority = priority;
            var lens = LensSettings.Default;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = ortho; lens.Dutch = dutch; lens.NearClipPlane = .1f; lens.FarClipPlane = 100;
            c.Lens = lens;
            var l = go.AddComponent<CinemachineImpulseListener>(); l.Gain = 1; l.ChannelMask = 1;
            return c;
        }

        static Volume Vol(string name, Transform parent, VolumeProfile p, float priority, float weight)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true; v.priority = priority; v.weight = weight; v.sharedProfile = p;
            return v;
        }

        /// <summary>Timeline の各トラックを、シーンの物につなぐ（作ったばかりでも、手で直した Timeline でも同じ規則でつなぐ）</summary>
        static PlayableDirector Director(string name, Transform parent, TimelineAsset tl, SceneRig rig, CinemachineBrain brain, SignalReceiver rcv,
            Animator punchRig, Animator diveRig, CinemachineCamera punch, CinemachineCamera dive)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var d = go.AddComponent<PlayableDirector>();
            d.playableAsset = tl; d.playOnAwake = false; d.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime; d.extrapolationMode = DirectorWrapMode.None;
            foreach (var t in tl.GetOutputTracks())
            {
                if (t is CinemachineTrack)
                {
                    d.SetGenericBinding(t, brain);
                    foreach (var c in t.GetClips())
                    {
                        var shot = c.asset as CinemachineShot; if (shot == null) continue;
                        var target = (shot.DisplayName ?? c.displayName) == "DiveCam" ? (CinemachineVirtualCameraBase)dive : punch;
                        d.SetReferenceValue(shot.VirtualCamera.exposedName, target);
                    }
                }
                else if (t is AnimationTrack) d.SetGenericBinding(t, t.name == "DiveRig" ? diveRig : punchRig);
                else if (t is DslFxTrack) d.SetGenericBinding(t, rig);
                else if (t is SignalTrack) d.SetGenericBinding(t, rcv);
            }
            return d;
        }

        static void AddToBuild()
        {
            var rest = EditorBuildSettings.scenes.Where(s => s.path != SCENE).ToList();
            rest.Insert(0, new EditorBuildSettingsScene(SCENE, true));
            EditorBuildSettings.scenes = rest.ToArray();
        }
    }
}
