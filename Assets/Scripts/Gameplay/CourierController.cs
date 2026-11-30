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

    /// <summary>
    /// One-button beat-locked parkour controller driving Courier's Humanoid Animator,
    /// alternating combo tricks, speed trails, and comic impact feel.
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
        int _nextObstacleIndex;
        float _bufferTimer;
        float _arcStartBeat;
        float _arcEndBeat;
        float _arcHeight;
        bool _inArc;
        bool _inStumble;
        float _stumbleTimer;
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

        public void RegisterCourse(List<ObstacleTrigger> obstacles)
        {
            _obstacles.Clear();
            if (obstacles != null) _obstacles.AddRange(obstacles);
            _obstacles.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));
            _nextObstacleIndex = 0;
        }

        public void ResetToStart()
        {
            transform.position = Vector3.zero;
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
            float y = 0f;

            if (_inArc)
            {
                float span = Mathf.Max(0.25f, _arcEndBeat - _arcStartBeat);
                float t = Mathf.Clamp01((beat - _arcStartBeat) / span);
                y = 4f * _arcHeight * t * (1f - t);

                // Subtle forward lean on jump arc
                if (modelVisual != null)
                {
                    float pitch = Mathf.Lerp(-10f, 14f, t);
                    modelVisual.localRotation = Quaternion.Euler(pitch, 90f, 0f);
                }

                if (t >= 1f)
                {
                    _inArc = false;
                    y = 0f;
                    if (modelVisual != null) modelVisual.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    OnLanded();
                }
            }
            else
            {
                int wholeBeat = Mathf.FloorToInt(beat);
                if (wholeBeat > _lastFootstepBeat && wholeBeat >= 0)
                {
                    _lastFootstepBeat = wholeBeat;
                    if (wholeBeat % 2 == 0)
                        ComicVfxPool.Instance?.EmitDust(transform.position);
                }
            }

            if (_speedTrail != null)
                _speedTrail.emitting = _inArc || GameManager.Instance.Combo >= 3;

            transform.position = new Vector3(x, y, 0f);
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

        void TryConsumeBufferedInput()
        {
            if (BeatConductor.Instance == null) return;
            float beat = BeatConductor.Instance.CurrentBeat;

            while (_nextObstacleIndex < _obstacles.Count && _obstacles[_nextObstacleIndex].Resolved)
                _nextObstacleIndex++;

            if (_nextObstacleIndex < _obstacles.Count)
            {
                var obs = _obstacles[_nextObstacleIndex];
                float delta = Mathf.Abs(beat - obs.targetBeat);
                if (delta <= goodWindowBeats)
                {
                    bool isPerfect = delta <= perfectWindowBeats;
                    ExecuteObstacleMove(obs, isPerfect ? TimingJudgment.Perfect : TimingJudgment.Good);
                    _bufferTimer = 0f;
                    return;
                }
            }

            if (!_inArc && !_inStumble)
            {
                StartArc(beat, beat + 1.0f, 1.35f);
                TriggerAnim(HashLeap);
                BeatConductor.Instance.PlaySFX(SynthAudioBank.GoodHit, 1.05f, 0.65f);
                ComicVfxPool.Instance?.EmitDust(transform.position);
                _bufferTimer = 0f;
            }
        }

        void ExecuteObstacleMove(ObstacleTrigger obs, TimingJudgment judgment)
        {
            obs.MarkResolved(true);
            _nextObstacleIndex++;
            _trickCycle++;

            float beat = BeatConductor.Instance.CurrentBeat;
            bool perfect = judgment == TimingJudgment.Perfect;
            bool alt = (_trickCycle % 2) == 0;

            switch (obs.moveType)
            {
                case ParkourMoveType.VaultSpeaker:
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? (alt ? HashVaultDive : HashVaultPerfect) : HashVault);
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
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? (alt ? HashLeapGainer : HashLeapPerfect) : HashLeap);
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    if (perfect) ComicVfxPool.Instance?.EmitSpeedLines(transform.position + Vector3.up * 1.0f);
                    break;

                case ParkourMoveType.SlideSign:
                    _inArc = false;
                    TriggerAnim(perfect ? HashSlideRoll : HashSlide);
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    if (perfect)
                        ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.5f, Palette.MagentaHot, 14, 4.8f, 0.22f);
                    break;

                case ParkourMoveType.WallKick:
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? (alt ? HashWallTicTac : HashWallKickPerfect) : HashWallKick);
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
                if (obs.Resolved)
                {
                    _nextObstacleIndex++;
                    continue;
                }

                if (beat > obs.targetBeat + goodWindowBeats * 0.75f)
                {
                    obs.MarkResolved(false);
                    _nextObstacleIndex++;
                    TriggerStumble();
                }
                else
                {
                    break;
                }
            }
        }

        void TriggerStumble()
        {
            _inArc = false;
            _inStumble = true;
            _stumbleTimer = 0.55f;
            if (modelVisual != null) modelVisual.localRotation = Quaternion.Euler(0f, 90f, 0f);
            TriggerAnim(HashStumble);
            BeatConductor.Instance?.TriggerStumbleDip();
            ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.7f, Palette.AccentRed, 16, 4.4f, 0.24f);
            impulseSource?.GenerateImpulse(0.32f);
            TriggerHitStop(0.06f);
            GameManager.Instance?.RegisterMoveResult(TimingJudgment.Miss, ParkourMoveType.VaultSpeaker, transform.position + Vector3.up * 2.0f);
        }

        void StartArc(float startBeat, float endBeat, float height)
        {
            _inArc = true;
            _arcStartBeat = startBeat;
            _arcEndBeat = endBeat;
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
