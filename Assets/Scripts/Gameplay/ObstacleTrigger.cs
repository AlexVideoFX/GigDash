using GigDash.Audio;
using GigDash.Core;
using UnityEngine;

namespace GigDash.Gameplay
{
    public enum ParkourMoveType
    {
        VaultSpeaker,
        LeapGap,
        SlideSign,
        WallKick
    }

    /// <summary>
    /// Beat-aligned parkour obstacle trigger supporting multi-elevation rooftop landings.
    /// </summary>
    public class ObstacleTrigger : MonoBehaviour
    {
        public ParkourMoveType moveType = ParkourMoveType.VaultSpeaker;
        public float targetBeat;
        public float arcDurationBeats = 1.4f;
        public float arcHeight = 2.0f;
        public float landingGroundY = 0f;

        [Header("Visual Cue")]
        public Renderer beatMarkerRenderer;
        public Transform beatRingTransform;

        public bool Resolved { get; private set; }
        public bool WasHit { get; private set; }

        MaterialPropertyBlock _mpb;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        public void ResetState()
        {
            Resolved = false;
            WasHit = false;
        }

        public void MarkResolved(bool hitSuccess)
        {
            Resolved = true;
            WasHit = hitSuccess;
            if (beatRingTransform != null)
                beatRingTransform.gameObject.SetActive(false);
        }

        void Update()
        {
            if (Resolved || beatRingTransform == null || BeatConductor.Instance == null) return;

            float beatDelta = targetBeat - BeatConductor.Instance.CurrentBeat;
            if (beatDelta > 4.5f || beatDelta < -1f) return;

            float proximity = 1f - Mathf.Clamp01(Mathf.Abs(beatDelta) / 2.5f);
            float scale = Mathf.Lerp(1.55f, 0.85f, proximity);
            float pulse = 1f + Mathf.Sin(BeatConductor.Instance.BeatPhase01 * Mathf.PI * 2f) * 0.08f;
            beatRingTransform.localScale = new Vector3(scale * pulse, 0.08f, scale * pulse);

            if (beatMarkerRenderer != null)
            {
                Color cue = moveType == ParkourMoveType.SlideSign ? Palette.MagentaHot
                    : moveType == ParkourMoveType.WallKick ? Palette.AccentGold
                    : Palette.CyanBeat;
                if (Mathf.Abs(beatDelta) < 0.25f) cue = Palette.AccentGold;
                beatMarkerRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", cue);
                beatMarkerRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
