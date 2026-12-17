// 深海ランタン — Timeline の自作トラック「深海の演出」
// クリップを置くと、そのあいだブルーム・フラッシュ・色ずれ・明るさを SceneRig に足す。
// クリップの Ease In / Ease Out がそのまま強さの山になるので、Timeline の上で演出の形を描ける。
using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace DeepSeaLantern
{
    [TrackColor(1f, .45f, .78f)]
    [TrackClipType(typeof(DslFxClip))]
    [TrackBindingType(typeof(SceneRig))]
    public class DslFxTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<DslFxMixer>.Create(graph, inputCount);
        }
    }

    public class DslFxMixer : PlayableBehaviour
    {
        SceneRig rig;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            rig = playerData as SceneRig; if (rig == null) return;
            var f = new FxFrame(); Color c = Color.black; float cw = 0;
            int n = playable.GetInputCount();
            for (int i = 0; i < n; i++)
            {
                float w = playable.GetInputWeight(i); if (w <= 0) continue;
                var b = ((ScriptPlayable<DslFxBehaviour>)playable.GetInput(i)).GetBehaviour(); if (b == null) continue;
                f.bloom += w * b.bloom; f.flash += w * b.flash; f.aberration += w * b.aberration; f.exposure += w * b.exposure;
                c += b.flashColor * (w * b.flash); cw += w * b.flash;
            }
            f.flashColor = cw > 1e-4f ? c / cw : Color.white;
            rig.timeline = f;
        }

        // 再生が終わったら足した分を消す
        public override void OnPlayableDestroy(Playable playable) { if (rig != null) rig.timeline = default(FxFrame); }
    }
}
