// 深海ランタン — Timeline の「深海の演出」クリップ（ブルーム・フラッシュ・色ずれ・明るさを足す）
using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace DeepSeaLantern
{
    [Serializable]
    public class DslFxBehaviour : PlayableBehaviour
    {
        [Tooltip("ブルームに足す強さ")] public float bloom;
        [Tooltip("場面を光らせる強さ（0〜1）")] [Range(0, 1)] public float flash;
        public Color flashColor = Color.white;
        [Tooltip("色ずれ・ゆがみの強さ（0〜1）")] [Range(0, 1)] public float aberration;
        [Tooltip("明るさ（マイナスで暗くなる）")] public float exposure;
    }

    [Serializable]
    public class DslFxClip : PlayableAsset, ITimelineClipAsset
    {
        public DslFxBehaviour template = new DslFxBehaviour();
        public ClipCaps clipCaps { get { return ClipCaps.Blending; } }
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return ScriptPlayable<DslFxBehaviour>.Create(graph, template);
        }
    }
}
