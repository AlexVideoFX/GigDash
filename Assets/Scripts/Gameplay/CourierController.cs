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
    /// One-button beat-locked parkour controller driving Courier's Humanoid Animator and arcs.
    /// </summary>
    public class CourierController : MonoBehaviour
    {
        [Header("Rhythm & Movement")]
        public float unitsPerBeat = 3.8f;
        public float perfectWindowBeats = 0.27f;
        public float goodWindowBeats = 0.58f;
        public float inputBufferSeconds = 0.14f;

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
        Vector3 _baseVisualScale = Vector3.one;
        Coroutine _squashRoutine;
        Coroutine _hitStopRoutine;

        static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
        static readonly int HashVault = Animator.StringToHash("Vault");
        static readonly int HashVaultPerfect = Animator.StringToHash("VaultPerfect");
        static readonly int HashSlide = Animator.StringToHash("Slide");
        static readonly int HashLeap = Animator.StringToHash("Leap");
        static readonly int HashLeapPerfect = Animator.StringToHash("LeapPerfect");
        static readonly int HashWallKick = Animator.StringToHash("WallKick");
        static readonly int HashWallKickPerfect = Animator.StringToHash("WallKickPerfect");
        static readonly int HashStumble = Animator.StringToHash("Stumble");

        public bool IsActionActive => _inArc;

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (modelVisual == null && animator != null) modelVisual = animator.transform;
            if (modelVisual != null) _baseVisualScale = modelVisual.localScale;
            if (impulseSource == null) impulseSource = GetComponent<CinemachineImpulseSource>();

            EnsurePhysicsCollider();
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
            col.radius = 0.35f;
            col.height = 1.65f;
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
            if (modelVisual != null) modelVisual.localScale = _baseVisualScale;
            if (animator != null) animator.SetBool(HashIsRunning, false);
        }

        public void SetRunning(bool running)
        {
            if (animator != null)
            {
                animator.SetBool(HashIsRunning, running);
                if (BeatConductor.Instance != null)
                {
                    // Scale sprint cadence subtly to song BPM (reference 136 BPM)
                    animator.speed = running ? Mathf.Clamp(BeatConductor.Instance.bpm / 136f, 0.85f, 1.35f) : 1f;
                }
            }
        }

        /// <summary>
        /// Public entry point for one-button action (keyboard/mouse or automated verification).
        /// </summary>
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
                if (t >= 1f)
                {
                    _inArc = false;
                    y = 0f;
                    OnLanded();
                }
            }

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

            // Freestyle hop if pressed on open rooftop (never punishes playful jumping)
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

            float beat = BeatConductor.Instance.CurrentBeat;
            bool perfect = judgment == TimingJudgment.Perfect;

            switch (obs.moveType)
            {
                case ParkourMoveType.VaultSpeaker:
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? HashVaultPerfect : HashVault);
                    ComicVfxPool.Instance?.EmitBurst(
                        obs.transform.position + Vector3.up * 0.8f,
                        perfect ? Palette.AccentGold : Palette.CyanBeat,
                        perfect ? 16 : 9, 5.2f, 0.24f);
                    break;

                case ParkourMoveType.LeapGap:
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? HashLeapPerfect : HashLeap);
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    break;

                case ParkourMoveType.SlideSign:
                    _inArc = false;
                    TriggerAnim(HashSlide);
                    ComicVfxPool.Instance?.EmitDust(transform.position);
                    if (perfect)
                        ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.5f, Palette.MagentaHot, 12, 4.5f, 0.22f);
                    break;

                case ParkourMoveType.WallKick:
                    StartArc(beat, beat + obs.arcDurationBeats, obs.arcHeight);
                    TriggerAnim(perfect ? HashWallKickPerfect : HashWallKick);
                    ComicVfxPool.Instance?.EmitBurst(
                        obs.transform.position + Vector3.up * 1.3f,
                        Palette.AccentGold,
                        perfect ? 20 : 12, 6.0f, 0.28f);
                    if (perfect) TriggerHitStop(0.055f);
                    break;
            }

            if (perfect)
            {
                BeatConductor.Instance?.PlaySFX(SynthAudioBank.PerfectHit, 1f, 0.9f);
                impulseSource?.GenerateImpulse(0.16f);
            }
            else
            {
                BeatConductor.Instance?.PlaySFX(SynthAudioBank.GoodHit, 1f, 0.8f);
            }

            GameManager.Instance?.RegisterMoveResult(judgment, obs.moveType, transform.position + Vector3.up * 1.9f);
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
            TriggerAnim(HashStumble);
            BeatConductor.Instance?.TriggerStumbleDip();
            ComicVfxPool.Instance?.EmitBurst(transform.position + Vector3.up * 0.7f, Palette.AccentRed, 14, 4.2f, 0.24f);
            impulseSource?.GenerateImpulse(0.32f);
            TriggerHitStop(0.06f);
            GameManager.Instance?.RegisterMoveResult(TimingJudgment.Miss, ParkourMoveType.VaultSpeaker, transform.position + Vector3.up * 1.9f);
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
            Vector3 squashed = new Vector3(_baseVisualScale.x * 1.12f, _baseVisualScale.y * 0.84f, _baseVisualScale.z * 1.12f);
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
