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
        WallKick,
        RouteSplit
    }

    /// <summary>
    /// Beat-aligned parkour obstacle or route-fork trigger supporting multi-route tiers and elevation landings.
    /// </summary>
    public class ObstacleTrigger : MonoBehaviour
    {
        public ParkourMoveType moveType = ParkourMoveType.VaultSpeaker;
        public float targetBeat;
        public float arcDurationBeats = 1.4f;
        public float arcHeight = 2.0f;
        public float landingGroundY = 0f;

        [Header("Multi-Route Settings")]
        [Tooltip("-1 = shared across all routes, 0 = Low Alley, 1 = Main Roof, 2 = High Skyline")]
        public int routeTier = -1;
        [Tooltip("Target route tier after hitting this move (-1 keeps current route tier)")]
        public int nextRouteTier = -1;
        public float highRouteGroundY = 2.8f;
        public float lowRouteGroundY = -0.2f;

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
            if (beatDelta > 5.0f || beatDelta < -1.2f) return;

            float proximity = 1f - Mathf.Clamp01(Mathf.Abs(beatDelta) / 2.5f);
            float scale = Mathf.Lerp(1.55f, 0.85f, proximity);
            float pulse = 1f + Mathf.Sin(BeatConductor.Instance.BeatPhase01 * Mathf.PI * 2f) * 0.10f;
            beatRingTransform.localScale = new Vector3(scale * pulse, 0.08f, scale * pulse);

            if (beatMarkerRenderer != null)
            {
                Color cue;
                if (moveType == ParkourMoveType.RouteSplit)
                    cue = beatDelta > 0.10f ? Palette.AccentGold : Palette.CyanBeat;
                else
                    cue = moveType == ParkourMoveType.SlideSign ? Palette.MagentaHot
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
