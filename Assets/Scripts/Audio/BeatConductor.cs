using System;
using UnityEngine;

namespace GigDash.Audio
{
    /// <summary>
    /// Audio-clock-locked beat conductor. Drop your custom music AudioClip + BPM into the Inspector;
    /// falls back to a procedural 136 BPM synth-rock loop when musicClip is unassigned.
    /// </summary>
    public class BeatConductor : MonoBehaviour
    {
        public static BeatConductor Instance { get; private set; }

        [Header("Music Track (Drop Your Song Here!)")]
        public AudioClip musicClip;
        public float bpm = 136f;
        public float firstBeatOffset = 0f;

        [Header("Audio Sources")]
        [SerializeField] AudioSource musicSource;
        [SerializeField] AudioSource sfxSource;
        [SerializeField] AudioSource ambientSource;
        [SerializeField] AudioLowPassFilter musicLowPass;

        const string PrefMusicVol = "GigDash_MusicVol";
        const string PrefSfxVol = "GigDash_SfxVol";

        float _musicVolume = 0.8f;
        float _sfxVolume = 0.9f;
        int _lastSamplePos;
        int _loopCount;
        int _lastWholeBeat = -1;
        bool _usingSynthLoop;
        float _stumbleDipTimer;
        bool _isPaused;
        bool _isPlaying;

        public float SecondsPerBeat => 60f / Mathf.Max(40f, bpm);
        public double SongTimeSeconds { get; private set; }
        public float CurrentBeat => (float)((SongTimeSeconds - firstBeatOffset) / SecondsPerBeat);
        public float BeatPhase01 => Mathf.Repeat(CurrentBeat, 1f);
        public bool IsPlaying => _isPlaying;

        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefMusicVol, _musicVolume);
                ApplyVolumes();
            }
        }

        public float SFXVolume
        {
            get => _sfxVolume;
            set
            {
                _sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefSfxVol, _sfxVolume);
                ApplyVolumes();
            }
        }

        public event Action<int> OnBeat;

        void Awake()
        {
            Instance = this;
            SynthAudioBank.EnsureInitialized();

            _musicVolume = PlayerPrefs.GetFloat(PrefMusicVol, 0.8f);
            _sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, 0.9f);

            EnsureAudioSources();
            ApplyVolumes();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void EnsureAudioSources()
        {
            if (musicSource == null)
            {
                var go = new GameObject("MusicSource");
                go.transform.SetParent(transform);
                musicSource = go.AddComponent<AudioSource>();
                musicSource.playOnAwake = false;
                musicSource.spatialBlend = 0f;
                musicLowPass = go.AddComponent<AudioLowPassFilter>();
                musicLowPass.cutoffFrequency = 22000f;
            }
            if (musicLowPass == null)
            {
                musicLowPass = musicSource.GetComponent<AudioLowPassFilter>();
                if (musicLowPass == null) musicLowPass = musicSource.gameObject.AddComponent<AudioLowPassFilter>();
                musicLowPass.cutoffFrequency = 22000f;
            }

            if (sfxSource == null)
            {
                var go = new GameObject("SFXSource");
                go.transform.SetParent(transform);
                sfxSource = go.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
            }

            if (ambientSource == null)
            {
                var go = new GameObject("AmbientSource");
                go.transform.SetParent(transform);
                ambientSource = go.AddComponent<AudioSource>();
                ambientSource.playOnAwake = false;
                ambientSource.loop = true;
                ambientSource.spatialBlend = 0f;
                ambientSource.clip = SynthAudioBank.AmbientBed;
            }
        }

        public void StartAmbient()
        {
            if (ambientSource != null && ambientSource.clip != null && !ambientSource.isPlaying)
                ambientSource.Play();
        }

        public void StartMusic()
        {
            EnsureAudioSources();
            _usingSynthLoop = musicClip == null;
            musicSource.clip = _usingSynthLoop ? SynthAudioBank.BuildBeatLoop(bpm) : musicClip;
            musicSource.loop = _usingSynthLoop;
            musicSource.timeSamples = 0;
            _lastSamplePos = 0;
            _loopCount = 0;
            _lastWholeBeat = -1;
            _stumbleDipTimer = 0f;
            _isPaused = false;
            _isPlaying = true;
            SongTimeSeconds = 0.0;

            ApplyVolumes();
            if (musicLowPass != null) musicLowPass.cutoffFrequency = 22000f;
            musicSource.Play();
        }

        public void StopMusic()
        {
            _isPlaying = false;
            if (musicSource != null) musicSource.Stop();
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            if (musicSource != null)
            {
                if (paused && musicSource.isPlaying) musicSource.Pause();
                else if (!paused && _isPlaying) musicSource.UnPause();
            }
            ApplyVolumes();
            if (musicLowPass != null)
                musicLowPass.cutoffFrequency = paused ? 900f : 22000f;
        }

        public void TriggerStumbleDip()
        {
            _stumbleDipTimer = 0.75f;
            PlaySFX(SynthAudioBank.RecordScratch, 1f);
        }

        public void PlaySFX(AudioClip clip, float pitch = 1f, float volumeScale = 1f)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, _sfxVolume * volumeScale);
        }

        public void PlayPickupBlip()
        {
            float pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            PlaySFX(SynthAudioBank.PickupBlip, pitch, 0.75f);
        }

        public void PlayUiClick()
        {
            PlaySFX(SynthAudioBank.UiClick, 1f, 0.7f);
        }

        void Update()
        {
            if (!_isPlaying || _isPaused || musicSource == null || musicSource.clip == null) return;

            int samples = musicSource.timeSamples;
            if (samples < _lastSamplePos)
                _loopCount++;
            _lastSamplePos = samples;

            double clipLen = (double)musicSource.clip.samples / musicSource.clip.frequency;
            SongTimeSeconds = _loopCount * clipLen + (double)samples / musicSource.clip.frequency;

            int wholeBeat = Mathf.FloorToInt(CurrentBeat);
            if (wholeBeat > _lastWholeBeat)
            {
                _lastWholeBeat = wholeBeat;
                OnBeat?.Invoke(wholeBeat);
            }

            if (_stumbleDipTimer > 0f)
            {
                _stumbleDipTimer -= Time.deltaTime;
                if (musicLowPass != null)
                    musicLowPass.cutoffFrequency = _stumbleDipTimer > 0f ? 850f : 22000f;
                ApplyVolumes();
            }
        }

        void ApplyVolumes()
        {
            float duck = _isPaused ? 0.5f : (_stumbleDipTimer > 0f ? 0.45f : 1f);
            if (musicSource != null) musicSource.volume = _musicVolume * duck;
            if (ambientSource != null) ambientSource.volume = _musicVolume * 0.25f;
            if (sfxSource != null) sfxSource.volume = _sfxVolume;
        }
    }
}
