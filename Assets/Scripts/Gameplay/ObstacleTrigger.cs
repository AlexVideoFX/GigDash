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
    /// Beat-aligned parkour obstacle trigger with pulsing ground/air beat marker.
    /// </summary>
    public class ObstacleTrigger : MonoBehaviour
    {
        public ParkourMoveType moveType = ParkourMoveType.VaultSpeaker;
        public float targetBeat;
        public float arcDurationBeats = 1.4f;
        public float arcHeight = 2.0f;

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
            if (beatDelta > 4f || beatDelta < -1f) return;

            // Converge ring cleanly onto target beat
            float proximity = 1f - Mathf.Clamp01(Mathf.Abs(beatDelta) / 2.5f);
            float scale = Mathf.Lerp(1.65f, 0.85f, proximity);
            float pulse = 1f + Mathf.Sin(BeatConductor.Instance.BeatPhase01 * Mathf.PI * 2f) * 0.08f;
            beatRingTransform.localScale = new Vector3(scale * pulse, 0.1f, scale * pulse);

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
