using System;
using System.Threading.Tasks;
using GigDash.Audio;
using GigDash.Gameplay;
using GigDash.UI;
using GigDash.VFX;
using Unity.Cinemachine;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GigDash.Core
{
    public enum GameState { Title, Playing, Paused, Won, Lost }

    [Serializable]
    public struct LevelTrackConfig
    {
        public string title;
        public AudioClip musicClip;
        public float bpm;
        public float firstBeatOffset;
    }

    [Serializable]
    public class GigDashSaveData
    {
        public int bestScore;
        public int deliveriesCompleted;
    }

    /// <summary>
    /// Single owner of GigDash run state, Fever Flow camera dynamics, multi-level track sync, and live services integration.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public static int SelectedLevelIndex { get; private set; } = 0;

        [Header("Scene References")]
        public CourierController courier;
        public CourseGenerator courseGenerator;
        public BeatConductor beatConductor;
        public GameShellUI shellUI;
        public CinemachineCamera sideCam;

        [Header("Level Soundtracks")]
        public LevelTrackConfig[] levels = new LevelTrackConfig[0];

        [Header("Run Rules")]
        public int maxVinylHearts = 3;
        public string leaderboardId = "gigdash-highscore";

        public GameState State { get; private set; } = GameState.Title;
        public int Score { get; private set; }
        public int BestScore { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int PerfectCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int VinylHearts { get; private set; }
        public float Progress01 { get; private set; }
        public string LiveRankDisplay { get; private set; } = "Offline / Local";

        public event Action<GameState> StateChanged;
        public event Action StatsChanged;

        const string PrefBestScore = "GigDash_BestScore";
        Transform _titlePanAnchor;
        Transform _runnerAnchor;
        float _titlePanX;
        float _baseOrthoSize = 4.2f;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            BestScore = PlayerPrefs.GetInt(PrefBestScore, 0);
            VinylHearts = maxVinylHearts;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (courier == null) courier = FindAnyObjectByType<CourierController>();
            if (courseGenerator == null) courseGenerator = FindAnyObjectByType<CourseGenerator>();
            if (beatConductor == null) beatConductor = FindAnyObjectByType<BeatConductor>();
            if (shellUI == null) shellUI = FindAnyObjectByType<GameShellUI>();
            if (sideCam == null) sideCam = FindAnyObjectByType<CinemachineCamera>();

            if (sideCam != null) _baseOrthoSize = sideCam.Lens.OrthographicSize;

            SelectLevel(SelectedLevelIndex);

            if (courier != null)
                _runnerAnchor = courier.transform.Find("RunnerAnchor") ?? courier.transform;

            var panGo = new GameObject("TitlePanAnchor");
            panGo.transform.position = new Vector3(1.6f, 1.8f, 0f);
            _titlePanAnchor = panGo.transform;

            EnterTitle();
            _ = LoadCloudBestAsync();
        }

        public void SelectLevel(int index)
        {
            int count = levels != null ? levels.Length : 0;
            SelectedLevelIndex = count > 0 ? Mathf.Clamp(index, 0, count - 1) : Mathf.Clamp(index, 0, 2);

            if (beatConductor != null && levels != null && SelectedLevelIndex < levels.Length)
            {
                var cfg = levels[SelectedLevelIndex];
                if (cfg.musicClip != null) beatConductor.musicClip = cfg.musicClip;
                if (cfg.bpm > 40f) beatConductor.bpm = cfg.bpm;
                beatConductor.firstBeatOffset = cfg.firstBeatOffset;
            }

            if (courseGenerator != null && courier != null)
            {
                var (obs, rooftops) = courseGenerator.BuildCourse(SelectedLevelIndex);
                courier.unitsPerBeat = courseGenerator.unitsPerBeat;
                courier.RegisterCourse(obs, rooftops);
                courier.ResetToStart();
            }

            StatsChanged?.Invoke();
        }

        public void NextLevel()
        {
            int count = (levels != null && levels.Length > 0) ? levels.Length : 3;
            SelectedLevelIndex = (SelectedLevelIndex + 1) % count;
            RestartRun();
        }

        public void SpawnRoutePopup(Vector3 worldPos, string label, Color color)
        {
            shellUI?.SpawnComicPopup(worldPos, label, color, 1.25f);
        }

        void EnterTitle()
        {
            SetState(GameState.Title);
            _titlePanX = 1.6f;
            if (sideCam != null && _titlePanAnchor != null)
            {
                _titlePanAnchor.position = new Vector3(_titlePanX, 1.8f, 0f);
                sideCam.Target.TrackingTarget = _titlePanAnchor;
            }
            beatConductor?.StartAmbient();
        }

        public void StartRun()
        {
            if (State != GameState.Title) return;

            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            PerfectCount = 0;
            GoodCount = 0;
            MissCount = 0;
            VinylHearts = maxVinylHearts;
            Progress01 = 0f;

            if (sideCam != null && _runnerAnchor != null)
                sideCam.Target.TrackingTarget = _runnerAnchor;

            courier?.ResetToStart();
            courier?.SetRunning(true);
            beatConductor?.StartMusic();

            SetState(GameState.Playing);
            StatsChanged?.Invoke();
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                Time.timeScale = 0f;
                beatConductor?.SetPaused(true);
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                Time.timeScale = 1f;
                beatConductor?.SetPaused(false);
                SetState(GameState.Playing);
            }
        }

        public void RestartRun()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void RegisterMoveResult(TimingJudgment judgment, ParkourMoveType moveType, Vector3 popupWorldPos)
        {
            if (State != GameState.Playing) return;

            switch (judgment)
            {
                case TimingJudgment.Perfect:
                    Combo++;
                    PerfectCount++;
                    int pPts = 250 * Mathf.Max(1, Combo);
                    Score += pPts;
                    string pLabel = moveType == ParkourMoveType.WallKick ? "SHRED!"
                        : (Combo >= 4 ? "FEVER!" : "PERFECT!");
                    shellUI?.SpawnComicPopup(popupWorldPos, $"{pLabel}\n+{pPts}", Palette.AccentGold, 1.2f);
                    break;

                case TimingJudgment.Good:
                    Combo++;
                    GoodCount++;
                    int gPts = 100 * Mathf.Max(1, Combo);
                    Score += gPts;
                    shellUI?.SpawnComicPopup(popupWorldPos, $"GOOD!\n+{gPts}", Palette.CyanBeat, 0.95f);
                    break;

                case TimingJudgment.Miss:
                    Combo = 0;
                    MissCount++;
                    VinylHearts = Mathf.Max(0, VinylHearts - 1);
                    shellUI?.SpawnComicPopup(popupWorldPos, "SCRATCH!", Palette.AccentRed, 1.15f);
                    if (VinylHearts <= 0)
                    {
                        LoseRun();
                        return;
                    }
                    break;
            }

            if (Combo > MaxCombo) MaxCombo = Combo;
            UpdateBestScore();
            StatsChanged?.Invoke();
        }

        public void CollectBeatDiamond(int baseValue, Vector3 worldPos)
        {
            if (State != GameState.Playing) return;
            int pts = baseValue * Mathf.Max(1, Combo);
            Score += pts;
            UpdateBestScore();
            shellUI?.SpawnComicPopup(worldPos + Vector3.up * 0.6f, $"+{pts}", Palette.CyanBeat, 0.85f);
            StatsChanged?.Invoke();
        }

        public void WinRun()
        {
            if (State != GameState.Playing) return;

            Progress01 = 1f;
            Score += 1000 + VinylHearts * 300;
            UpdateBestScore();

            courier?.SetRunning(false);
            beatConductor?.StopMusic();
            beatConductor?.PlaySFX(SynthAudioBank.MilestoneSting, 1f, 0.95f);
            if (courier != null)
                ComicVfxPool.Instance?.EmitWinConfetti(courier.transform.position + Vector3.up * 1.4f);

            SetState(GameState.Won);
            StatsChanged?.Invoke();
            _ = PersistAndSubmitScoreAsync(won: true);
        }

        public void LoseRun()
        {
            if (State != GameState.Playing) return;

            courier?.SetRunning(false);
            beatConductor?.StopMusic();
            beatConductor?.PlaySFX(SynthAudioBank.FailSting, 1f, 0.9f);

            SetState(GameState.Lost);
            StatsChanged?.Invoke();
            _ = PersistAndSubmitScoreAsync(won: false);
        }

        void UpdateBestScore()
        {
            if (Score > BestScore)
            {
                BestScore = Score;
                PlayerPrefs.SetInt(PrefBestScore, BestScore);
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (State == GameState.Title)
            {
                _titlePanX = 1.6f + Mathf.PingPong(Time.unscaledTime * 0.45f, 2.2f);
                if (_titlePanAnchor != null)
                    _titlePanAnchor.position = new Vector3(_titlePanX, 1.8f, 0f);
                courseGenerator?.UpdateParallax(_titlePanX);

                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    StartRun();
                return;
            }

            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                if (State == GameState.Playing || State == GameState.Paused)
                    TogglePause();
            }

            if ((State == GameState.Won || State == GameState.Lost) && kb != null && kb.rKey.wasPressedThisFrame)
                RestartRun();

            if (State == GameState.Playing && courier != null && courseGenerator != null)
            {
                Progress01 = Mathf.Clamp01(courier.transform.position.x / Mathf.Max(1f, courseGenerator.FinishWorldX));
                courseGenerator.UpdateParallax(courier.transform.position.x);

                // Subtle Fever Flow camera zoom & beat kick
                if (sideCam != null && beatConductor != null)
                {
                    float feverZoom = Combo >= 3 ? 0.35f : 0f;
                    float beatBump = (1f - beatConductor.BeatPhase01) * -0.05f;
                    float targetOrtho = _baseOrthoSize + feverZoom + beatBump;
                    sideCam.Lens.OrthographicSize = Mathf.Lerp(sideCam.Lens.OrthographicSize, targetOrtho, Time.deltaTime * 6f);
                }

                StatsChanged?.Invoke();
            }
        }

        void SetState(GameState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        async Task LoadCloudBestAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsSignedIn)
                    return;
                if (!await LiveOps.IsEnabledAsync()) return;
                var loaded = await PlayerSave.LoadAsync(new GigDashSaveData());
                if (loaded != null && loaded.bestScore > BestScore)
                {
                    BestScore = loaded.bestScore;
                    PlayerPrefs.SetInt(PrefBestScore, BestScore);
                    StatsChanged?.Invoke();
                }
            }
            catch { }
        }

        async Task PersistAndSubmitScoreAsync(bool won)
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsSignedIn)
                {
                    LiveRankDisplay = "Local Best: " + BestScore;
                    StatsChanged?.Invoke();
                    return;
                }

                if (!await LiveOps.IsEnabledAsync())
                {
                    LiveRankDisplay = "Live features paused";
                    StatsChanged?.Invoke();
                    return;
                }

                await PlayerSave.SaveAsync(new GigDashSaveData
                {
                    bestScore = BestScore,
                    deliveriesCompleted = won ? 1 : 0
                });

                var entry = await LeaderboardsService.Instance.AddPlayerScoreAsync(leaderboardId, Score);
                LiveRankDisplay = $"Rank #{entry.Rank + 1} (Best: {BestScore})";
                StatsChanged?.Invoke();
            }
            catch
            {
                LiveRankDisplay = $"Local Best: {BestScore}";
                StatsChanged?.Invoke();
            }
        }
    }
}
