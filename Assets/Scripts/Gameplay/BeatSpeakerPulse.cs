using GigDash.Audio;
using UnityEngine;

namespace GigDash.Gameplay
{
    /// <summary>
    /// Makes speaker props thump visually in sync with BeatConductor beats.
    /// </summary>
    public class BeatSpeakerPulse : MonoBehaviour
    {
        Vector3 _baseScale;
        float _pulseTimer;

        void Awake()
        {
            _baseScale = transform.localScale;
        }

        void OnEnable()
        {
            if (BeatConductor.Instance != null)
                BeatConductor.Instance.OnBeat += HandleBeat;
        }

        void Start()
        {
            if (BeatConductor.Instance != null)
            {
                BeatConductor.Instance.OnBeat -= HandleBeat;
                BeatConductor.Instance.OnBeat += HandleBeat;
            }
        }

        void OnDisable()
        {
            if (BeatConductor.Instance != null)
                BeatConductor.Instance.OnBeat -= HandleBeat;
        }

        void HandleBeat(int beat)
        {
            _pulseTimer = 1f;
        }

        void Update()
        {
            if (_pulseTimer > 0f)
            {
                _pulseTimer = Mathf.Max(0f, _pulseTimer - Time.deltaTime * 6f);
                float bump = 1f + _pulseTimer * 0.14f;
                transform.localScale = new Vector3(_baseScale.x * bump, _baseScale.y * (1f + _pulseTimer * 0.09f), _baseScale.z * bump);
            }
            else if (transform.localScale != _baseScale)
            {
                transform.localScale = _baseScale;
            }
        }
    }
}
