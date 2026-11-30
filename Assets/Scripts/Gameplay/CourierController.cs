using System.Collections;
using System.Collections.Generic;
using GigDash.Audio;
using GigDash.Core;
using GigDash.VFX;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GigDash.Gameplay
{
    public enum TimingJudgment { Perfect, Good, Miss }

    public struct RooftopSpan
    {
        public float startBeat;
        public float endBeat;
        public float topY;
        public int routeTier; // -1 = shared/converged, 0 = Low Alley, 1 = Mid Roof, 2 = High Skyline
    }

    /// <summary>
    /// One-button beat-locked parkour controller with multi-elevation rooftop support,
    /// alternating combo animations, speed trail, and comic impact feel.
    /// </summary>
    public class CourierController : MonoBehaviour
    {
        [Header("Rhythm & Movement")]
        public float unitsPerBeat = 3.8f;
        public float perfectWindowBeats = 0.28f;
        public float goodWindowBeats = 0.60f;
        public float inputBufferSeconds = 0.15f;

        [Header("References")]
        public Animator animator;
        public Transform modelVisual;
        public CinemachineImpulseSource impulseSource;

        readonly List<ObstacleTrigger> _obstacles = new();
        readonly List<RooftopSpan> _rooftops = new();

        int _nextObstacleIndex;
        float _bufferTimer;
        float _arcStartBeat;
        float _arcEndBeat;
        float _arcStartY;
        float _arcEndY;
        float _arcHeight;
        bool _inArc;
        bool _inStumble;
        float _stumbleTimer;
        float _currentY;
        float _verticalVel;
        int _trickCycle;
        int _lastFootstepBeat = -1;
        Vector3 _baseVisualScale = Vector3.one;
        TrailRenderer _speedTrail;
        Coroutine _squashRoutine;
        Coroutine _hitStopRoutine;

        static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
        static readonly int HashVault = Animator.StringToHash("Vault");
        static readonly int HashVaultPerfect = Animator.StringToHash("VaultPerfect");
        static readonly int HashVaultDive = Animator.StringToHash("VaultDive");
        static readonly int HashSlide = Animator.StringToHash("Slide");
        static readonly int HashSlideRoll = Animator.StringToHash("SlideRoll");
        static readonly int HashLeap = Animator.StringToHash("Leap");
        static readonly int HashLeapPerfect = Animator.StringToHash("LeapPerfect");
        static readonly int HashLeapGainer = Animator.StringToHash("LeapGainer");
        static readonly int HashWallKick = Animator.StringToHash("WallKick");
        static readonly int HashWallKickPerfect = Animator.StringToHash("WallKickPerfect");
        static readonly int HashWallTicTac = Animator.StringToHash("WallTicTac");
        static readonly int HashStumble = Animator.StringToHash("Stumble");

        public bool IsActionActive => _inArc;
        public int ActiveRouteTier { get; private set; } = 1;

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (modelVisual == null && animator != null) modelVisual = animator.transform;
            if (modelVisual != null) _baseVisualScale = modelVisual.localScale;
            if (impulseSource == null) impulseSource = GetComponent<CinemachineImpulseSource>();

            EnsurePhysicsCollider();
            EnsureSpeedTrail();
        }

        void EnsurePhysicsCollider()
        {
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var col = GetComponent<CapsuleCollider>();
            if (col == null) col = gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.85f, 0f);
            col.radius = 0.38f;
            col.height = 1.65f;
        }

        void EnsureSpeedTrail()
        {
            var existing = transform.Find("SpeedTrail");
            if (existing != null)
            {
                _speedTrail = existing.GetComponent<TrailRenderer>();
                return;
            }

            var go = new GameObject("SpeedTrail");
            go.transform.SetParent(transform);
            go.transform.localPosition = new Vector3(0f, 0.95f, 0.05f);

            _speedTrail = go.AddComponent<TrailRenderer>();
            _speedTrail.time = 0.28f;
            _speedTrail.minVertexDistance = 0.1f;
            _speedTrail.widthCurve = AnimationCurve.Linear(0f, 0.28f, 1f, 0f);
            _speedTrail.sharedMaterial = new Material(Shader.Find("Sprites/Default"));

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Palette.CyanBeat, 0f), new GradientColorKey(Palette.MagentaHot, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            _speedTrail.colorGradient = grad;
            _speedTrail.emitting = false;
        }

        public void RegisterCourse(List<ObstacleTrigger> obstacles, List<RooftopSpan> rooftops)
        {
            _obstacles.Clear();
            if (obstacles != null) _obstacles.AddRange(obstacles);
            _obstacles.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));

            _rooftops.Clear();
            if (rooftops != null) _rooftops.AddRange(rooftops);

            _nextObstacleIndex = 0;
        }

        public float GetGroundYAtBeat(float beat)
        {
            float sharedMatch = -99f;
            float anyMatch = -99f;
            for (int i = 0; i < _rooftops.Count; i++)
            {
                var span = _rooftops[i];
                if (beat >= span.startBeat - 0.15f && beat <= span.endBeat + 0.15f)
                {
                    if (span.routeTier == ActiveRouteTier)
                        return span.topY;
                    if (span.routeTier < 0 && sharedMatch < -50f)
                        sharedMatch = span.topY;
                    if (anyMatch < -50f)
                        anyMatch = span.topY;
                }
            }
            if (sharedMatch > -50f) return sharedMatch;
            if (anyMatch > -50f) return anyMatch;
            return -6f;
        }

        void SyncSharedRouteAtBeat(float beat)
        {
            if (ActiveRouteTier == 1) return;
            bool hasCurrentTier = false;
            bool hasShared = false;
            for (int i = 0; i < _rooftops.Count; i++)
            {
                var span = _rooftops[i];
                if (beat < span.startBeat || beat > span.endBeat) continue;
                if (span.routeTier == ActiveRouteTier) hasCurrentTier = true;
                else if (span.routeTier < 0) hasShared = true;
            }
            if (!hasCurrentTier && hasShared)
                ActiveRouteTier = 1;
        }

        public void ResetToStart()
        {
            ActiveRouteTier = 1;
            float startY = GetGroundYAtBeat(0f);
            if (startY < -5f) startY = 0f;
            _currentY = startY;
            _verticalVel = 0f;
            transform.position = new Vector3(0f, _currentY, 0f);
            _nextObstacleIndex = 0;
            _bufferTimer = 0f;
            _inArc = false;
            _inStumble = false;
            _stumbleTimer = 0f;
            _trickCycle = 0;
            _lastFootstepBeat = -1;
            if (modelVisual != null)
            {
                modelVisual.localScale = _baseVisualScale;
                modelVisual.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
            if (_speedTrail != null)
            {
                _speedTrail.Clear();
                _speedTrail.emitting = false;
            }
            if (animator != null) animator.SetBool(HashIsRunning, false);
        }

        public void SetRunning(bool running)
        {
            if (animator != null)
            {
                animator.SetBool(HashIsRunning, running);
                if (BeatConductor.Instance != null)
                    animator.speed = running ? Mathf.Clamp(BeatConductor.Instance.bpm / 136f, 0.85f, 1.35f) : 1f;
            }
            if (_speedTrail != null && !running)
                _speedTrail.emitting = false;
        }

        public void TriggerActionInput()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
            _bufferTimer = inputBufferSeconds;
            TryConsumeBufferedInput();
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
                return;

            PollInput();

            if (BeatConductor.Instance == null || !BeatConductor.Instance.IsPlaying)
                return;

            float beat = BeatConductor.Instance.CurrentBeat;
            float x = Mathf.Max(0f, beat * unitsPerBeat);

            if (_inArc)
            {
                float span = Mathf.Max(0.25f, _arcEndBeat - _arcStartBeat);
                float t = Mathf.Clamp01((beat - _arcStartBeat) / span);
                _currentY = Mathf.Lerp(_arcStartY, _arcEndY, t) + 4f * _arcHeight * t * (1f - t);

                if (modelVisual != null)
                {
                    float pitch = Mathf.Lerp(-10f, 14f, t);
                    modelVisual.localRotation = Quaternion.Euler(pitch, 90f, 0f);
                }

                if (t >= 1f)
                {
                    _inArc = false;
                    float landGround = GetGroundYAtBeat(beat);
                    _currentY = landGround > -5f ? landGround : _arcEndY;
                    _verticalVel = 0f;
                    if (modelVisual != null) modelVisual.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    OnLanded();
                }
            }
            else
            {
                float groundY = GetGroundYAtBeat(beat);
                if (_currentY > groundY + 0.05f)
                {
                    // Smooth gravity drop between rooftop elevations
                    _verticalVel -= 26f * Time.deltaTime;
                    _currentY += _verticalVel * Time.deltaTime;
                    if (_currentY <= groundY && groundY > -5f)
                    {
                        _currentY = groundY;
                        _verticalVel = 0f;
                        OnLanded();
                    }
                    else if (_currentY < -3.2f)
                    {
                        // Rescue climb back onto upcoming rooftop after chasm fall
                        float nextGround = GetGroundYAtBeat(beat + 2.5f);
                        _currentY = nextGround > -5f ? nextGround : 0f;
                        _verticalVel = 0f;
                    }
                }
                else if (groundY > -5f)
                {
                    _currentY = groundY;
                    _verticalVel = 0f;
                    SyncSharedRouteAtBeat(beat);
                }

                int wholeBeat = Mathf.FloorToInt(beat);
                if (wholeBeat > _lastFootstepBeat && wholeBeat >= 0)
                {
                    _lastFootstepBeat = wholeBeat;
                    if (wholeBeat % 2 == 0)
                        ComicVfxPool.Instance?.EmitDust(new Vector3(x, _currentY, 0f));
                }
            }

            if (_speedTrail != null)
                _speedTrail.emitting = _inArc || GameManager.Instance.Combo >= 3;

            transform.position = new Vector3(x, _currentY, 0f);
            ComicVfxPool.Instance?.FollowX(x);

            if (_bufferTimer > 0f)
            {
                _bufferTimer -= Time.deltaTime;
                TryConsumeBufferedInput();
            }

            if (_inStumble)
            {
                _stumbleTimer -= Time.deltaTime;
                if (_stumbleTimer <= 0f) _inStumble = false;
            }

            CheckMissedObstacles(beat);
        }

        void PollInput()
        {
            bool pressed = false;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                pressed = true;

            var mouse = Mouse.current;
            if (!pressed && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi) pressed = true;
            }

            if (pressed) TriggerActionInput();
        }

        void AdvancePastIrrelevantObstacles()
        {
            while (_nextObstacleIndex < _obstacles.Count)
            {
                var obs = _obstacles[_nextObstacleIndex];
                if (obs.Resolved || (obs.routeTier >= 0 && obs.routeTier != ActiveRouteTier))
                {
                    if (!obs.Resolved) obs.MarkResolved(true);
                    _nextObstacleIndex++;
                    continue;
                }
                break;
            }
        }

        void TryConsumeBufferedInput()
        {
            if (BeatConductor.Instance == null) return;
            float beat = BeatConductor.Instance.CurrentBeat;

            AdvancePastIrrelevantObstacles();

            if (_nextObstacleIndex < _obstacles.Count)
            {
                var obs = _obstacles[_nextObstacleIndex];
                float signedDelta = beat - obs.targetBeat;
                float absDelta = Mathf.Abs(signedDelta);
                float window = obs.moveType == ParkourMoveType.RouteSplit ? goodWindowBeats * 1.25f : goodWindowBeats;
                if (absDelta <= window)
                {
                    bool isPerfect = absDelta <= perfectWindowBeats;
                    ExecuteObstacleMove(obs, isPerfect ? TimingJudgment.Perfect : TimingJudgment.Good, signedDelta);
                    _bufferTimer = 0f;
                    return;
                }
            }

            if (!_inArc && !_inStumble)
            {
                float landY = GetGroundYAtBeat(beat + 1.0f);
                if (landY < -5f) landY = _currentY;
                float beatPhase = Mathf.Abs(Mathf.Repeat(beat + 0.5f, 1f) - 0.5f);
                bool onBeat = beatPhase < 0.22f;
                StartArc(beat, beat + 1.0f, _currentY, landY, onBeat ? 1.45f : 1.25f);
                TriggerAnim(onBeat ? HashLeapPerfect : HashLeap);
                BeatConductor.Instance.PlaySFX(SynthAudioBank.GoodHit, onBeat ? 1.12f : 1.0f, 0.65f);
                ComicVfxPool.Instance?.EmitDust(transform.position);
                _bufferTimer = 0f;
            }
        }

        void ExecuteObstacleMove(ObstacleTrigger obs, TimingJudgment judgment, float signedDelta)
        {
            obs.MarkResolved(true);
            _nextObstacleIndex++;
            _trickCycle++;

            float beat = BeatConductor.Instance.CurrentBeat;
            bool perfect = judgment == TimingJudgment.Perfect;
            bool early = signedDelta < -0.10f;
            bool alt = (_trickCycle % 2) == 0;

            float endBeat = beat + obs.arcDurationBeats;
            float landY = obs.landingGroundY;
            if (obs.nextRouteTier >= 0)
                ActiveRouteTier = obs.nextRouteTier;

            switch (obs.moveType)
            {
                case ParkourMoveType.RouteSplit:
                    if (early || perfect)
                    {
                        ActiveRouteTier = 2; // High Skyline Route
                        float climbHeight = Mathf.Max(obs.arcHeight, obs.highRouteGroundY - _currentY + 1.35f);
                        StartArc(beat, endBeat, _currentY, obs.highRouteGroundY, climbHeight);
                        TriggerAnim(early ? HashLeapGainer : HashWallKickPerfect);
                        ComicVfxPool.Instance?.EmitStarburst(obs.transform.position + Vector3.up * 1.4f);
                        ComicVfxPool.Instance?.EmitSpeedLines(transform.position + Vector3.up * 1.1f);
                        GameManager.Instance?.SpawnRoutePopup(transform.position + Vector3.up * 2.4f, "HIGH ROUTE!", Palette.AccentGold);
                    }
                    else
                    {
                        ActiveRouteTier = 1; // Main Rooftop Route
                        StartArc(beat, endBeat, _currentY, obs.landingGroundY, obs.arcHeight);
                        TriggerAnim(alt ? HashVaultPerfect : HashLeapPerfect);
                        ComicVfxPool.Instance?.EmitBurst(obs.transform.position + Vector3.up * 0.9f, Palette.CyanBeat, 14, 4.8f, 0.24f);
                        GameManager.Instance?.SpawnRoutePopup(transform.position + Vector3.up * 2.2f, "MAIN ROUTE!", Palette.CyanBeat);
                    }
                    break;

                case ParkourMoveType.VaultSpeaker:
                    StartArc(beat, endBeat, _currentY, landY, early ? obs.arcHeight * 1.16f : obs.arcHeight);
                    TriggerAnim(early ? HashVaultDive : (perfect ? HashVaultPerfect : HashVault));
                    if (perfect)
                    {
                        ComicVfxPool.Instance?.EmitStarburst(obs.transform.position + Vector3.up * 0.9f);
                        ComicVfxPool.Instance?.EmitSpeedLines(transform.position + Vector3.up * 1.1f);
                    }
                    else
                    {
                        ComicVfxPool.Instance?.EmitBurst(obs.transform.position + Vector3.up * 0.8f, Palette.CyanBeat, 10, 4.5f, 0.22f);
                    }
                    break;

                case ParkourMoveType.LeapGap:
                    StartArc(beat, endBeat, _currentY, landY, early ? obs.arcHeight * 1.14f : obs.arcHeight);
                    TriggerAnim(early ? HashLeapGainer : (perfect ? HashLeapPerfect : HashLeap));
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    if (perfect || early) ComicVfxPool.Instance?.EmitSpeedLines(transform.position + Vector3.up * 1.0f);
                    break;

                case ParkourMoveType.SlideSign:
                    _inArc = false;
                    TriggerAnim((perfect || alt) ? HashSlideRoll : HashSlide);
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    if (perfect)
                        ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.5f, Palette.MagentaHot, 14, 4.8f, 0.22f);
                    break;

                case ParkourMoveType.WallKick:
                    StartArc(beat, endBeat, _currentY, landY, early ? obs.arcHeight * 1.12f : obs.arcHeight);
                    TriggerAnim(early ? HashWallTicTac : (perfect ? HashWallKickPerfect : HashWallKick));
                    ComicVfxPool.Instance?.EmitStarburst(obs.transform.position + Vector3.up * 1.3f);
                    if (perfect) TriggerHitStop(0.055f);
                    break;
            }

            if (perfect)
            {
                BeatConductor.Instance?.PlaySFX(SynthAudioBank.PerfectHit, 1f, 0.9f);
                impulseSource?.GenerateImpulse(0.18f);
            }
            else
            {
                BeatConductor.Instance?.PlaySFX(SynthAudioBank.GoodHit, 1f, 0.8f);
            }

            GameManager.Instance?.RegisterMoveResult(judgment, obs.moveType, transform.position + Vector3.up * 2.0f);
        }

        void CheckMissedObstacles(float beat)
        {
            while (_nextObstacleIndex < _obstacles.Count)
            {
                var obs = _obstacles[_nextObstacleIndex];
                if (obs.Resolved || (obs.routeTier >= 0 && obs.routeTier != ActiveRouteTier))
                {
                    if (!obs.Resolved) obs.MarkResolved(true);
                    _nextObstacleIndex++;
                    continue;
                }

                float cutoff = obs.moveType == ParkourMoveType.RouteSplit ? goodWindowBeats * 0.65f : goodWindowBeats * 0.75f;
                if (beat > obs.targetBeat + cutoff)
                {
                    if (obs.moveType == ParkourMoveType.RouteSplit)
                    {
                        // Choosing not to jump at a split cleanly drops onto the Lower Alley route!
                        obs.MarkResolved(true);
                        _nextObstacleIndex++;
                        ActiveRouteTier = 0;
                        StartArc(beat, beat + 1.1f, _currentY, obs.lowRouteGroundY, 0.25f);
                        TriggerAnim(HashSlideRoll);
                        BeatConductor.Instance?.PlaySFX(SynthAudioBank.GoodHit, 0.85f, 0.75f);
                        ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.4f, Palette.MagentaHot, 12, 4.2f, 0.22f);
                        GameManager.Instance?.SpawnRoutePopup(transform.position + Vector3.up * 2.0f, "LOW ALLEY!", Palette.MagentaHot);
                        GameManager.Instance?.RegisterMoveResult(TimingJudgment.Good, ParkourMoveType.SlideSign, transform.position + Vector3.up * 1.5f);
                    }
                    else
                    {
                        obs.MarkResolved(false);
                        _nextObstacleIndex++;
                        TriggerStumble(obs);
                    }
                }
                else
                {
                    break;
                }
            }
        }

        void TriggerStumble(ObstacleTrigger missedObs)
        {
            _inArc = false;
            _inStumble = true;
            _stumbleTimer = 0.55f;
            if (missedObs != null && missedObs.landingGroundY > _currentY)
                _currentY = missedObs.landingGroundY;
            if (modelVisual != null) modelVisual.localRotation = Quaternion.Euler(0f, 90f, 0f);
            TriggerAnim(HashStumble);
            BeatConductor.Instance?.TriggerStumbleDip();
            ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.7f, Palette.AccentRed, 16, 4.4f, 0.24f);
            impulseSource?.GenerateImpulse(0.32f);
            TriggerHitStop(0.06f);
            GameManager.Instance?.RegisterMoveResult(TimingJudgment.Miss, ParkourMoveType.VaultSpeaker, transform.position + Vector3.up * 2.0f);
        }

        void StartArc(float startBeat, float endBeat, float startY, float endY, float height)
        {
            _inArc = true;
            _arcStartBeat = startBeat;
            _arcEndBeat = endBeat;
            _arcStartY = startY;
            _arcEndY = endY;
            _arcHeight = height;
        }

        void OnLanded()
        {
            ComicVfxPool.Instance?.EmitDust(transform.position);
            if (modelVisual == null) return;
            if (_squashRoutine != null) StopCoroutine(_squashRoutine);
            _squashRoutine = StartCoroutine(LandingSquash());
        }

        IEnumerator LandingSquash()
        {
            Vector3 squashed = new Vector3(_baseVisualScale.x * 1.13f, _baseVisualScale.y * 0.83f, _baseVisualScale.z * 1.13f);
            modelVisual.localScale = squashed;
            yield return Ease.Tween(0.11f, t =>
            {
                if (modelVisual != null)
                    modelVisual.localScale = Vector3.Lerp(squashed, _baseVisualScale, t);
            }, Ease.OutCubic, unscaled: false);
            _squashRoutine = null;
        }

        void TriggerHitStop(float unscaledSeconds)
        {
            if (_hitStopRoutine != null) StopCoroutine(_hitStopRoutine);
            _hitStopRoutine = StartCoroutine(HitStopRoutine(unscaledSeconds));
        }

        IEnumerator HitStopRoutine(float unscaledSeconds)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(unscaledSeconds);
            if (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing)
                Time.timeScale = 1f;
            _hitStopRoutine = null;
        }

        void TriggerAnim(int triggerHash)
        {
            if (animator != null) animator.SetTrigger(triggerHash);
        }
    }
}
