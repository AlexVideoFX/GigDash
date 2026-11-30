using System.Collections;
using GigDash.Audio;
using GigDash.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GigDash.UI
{
    /// <summary>
    /// Palette-styled ScreenSpaceCamera shell featuring comic-arcade logo, Fever Flow badge,
    /// dynamic combo popups, pause audio sliders, and end-of-run milestone screens.
    /// </summary>
    public class GameShellUI : MonoBehaviour
    {
        Canvas _canvas;
        Sprite _whiteSprite;

        GameObject _titleGroup;
        TextMeshProUGUI _titlePromptText;
        Image[] _levelBtnImages;

        GameObject _hudGroup;
        TextMeshProUGUI _scoreText;
        TextMeshProUGUI _comboText;
        TextMeshProUGUI _heartsText;
        TextMeshProUGUI _routeText;
        Image _progressFill;
        RectTransform _beatPulseBar;
        int _lastComboShown;
        Coroutine _comboPopRoutine;

        GameObject _pauseGroup;
        Slider _musicSlider;
        Slider _sfxSlider;

        GameObject _endGroup;
        TextMeshProUGUI _endTitleText;
        TextMeshProUGUI _endStatsText;
        Button _nextLevelBtn;
        RectTransform _endBannerRect;

        Image _flashOverlay;
        Transform _popupContainer;

        void Awake()
        {
            EnsureEventSystem();
            _whiteSprite = CreateSolidSprite();
            BuildCanvas();
        }

        void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StateChanged += OnStateChanged;
                GameManager.Instance.StatsChanged += RefreshStats;
            }
        }

        void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StateChanged -= OnStateChanged;
                GameManager.Instance.StateChanged += OnStateChanged;
                GameManager.Instance.StatsChanged -= RefreshStats;
                GameManager.Instance.StatsChanged += RefreshStats;
                OnStateChanged(GameManager.Instance.State);
                RefreshStats();
            }
        }

        void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StateChanged -= OnStateChanged;
                GameManager.Instance.StatsChanged -= RefreshStats;
            }
        }

        void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var cols = new[] { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        }

        void BuildCanvas()
        {
            var go = new GameObject("GameShellCanvas");
            go.transform.SetParent(transform);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = Camera.main;
            _canvas.planeDistance = 5f;
            _canvas.sortingOrder = 50;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            _popupContainer = CreatePanel(go.transform, "ComicPopups", Color.clear).transform;
            StretchFull(_popupContainer.GetComponent<RectTransform>());

            BuildTitlePanel(go.transform);
            BuildHudPanel(go.transform);
            BuildPausePanel(go.transform);
            BuildEndPanel(go.transform);

            var flashGo = CreatePanel(go.transform, "MilestoneFlash", Palette.AccentGold);
            _flashOverlay = flashGo.GetComponent<Image>();
            _flashOverlay.raycastTarget = false;
            var fc = Palette.AccentGold;
            fc.a = 0f;
            _flashOverlay.color = fc;
            StretchFull(flashGo.GetComponent<RectTransform>());
        }

        void BuildTitlePanel(Transform root)
        {
            _titleGroup = CreatePanel(root, "TitleScreen", WithAlpha(Palette.NightIndigo, 0.36f));
            StretchFull(_titleGroup.GetComponent<RectTransform>());

            // Comic lightning accent bars matching the gigDash banner
            var boltTop = CreatePanel(_titleGroup.transform, "LogoBoltTop", Palette.MagentaHot);
            PlaceNormalized(boltTop.GetComponent<RectTransform>(), new Vector2(0.5f, 0.72f), new Vector2(440f, 10f));
            boltTop.transform.localRotation = Quaternion.Euler(0f, 0f, -2.5f);

            var boltBot = CreatePanel(_titleGroup.transform, "LogoBoltBot", Palette.MagentaHot);
            PlaceNormalized(boltBot.GetComponent<RectTransform>(), new Vector2(0.5f, 0.53f), new Vector2(440f, 10f));
            boltBot.transform.localRotation = Quaternion.Euler(0f, 0f, -2.5f);

            // Offset magenta comic drop-shadow behind gigDash
            var titleShadow = CreateText(_titleGroup.transform, "TitleLogoShadow", "gigDash", 104, Palette.MagentaHot, FontStyles.Bold | FontStyles.Italic);
            PlaceNormalized(titleShadow.rectTransform, new Vector2(0.5f, 0.625f), new Vector2(720f, 140f));
            titleShadow.rectTransform.anchoredPosition = new Vector2(6f, -6f);

            var title = CreateText(_titleGroup.transform, "TitleLogo", "gigDash", 104, Palette.CreamText, FontStyles.Bold | FontStyles.Italic);
            PlaceNormalized(title.rectTransform, new Vector2(0.5f, 0.625f), new Vector2(720f, 140f));

            var sub = CreateText(_titleGroup.transform, "TitleSub", "DELIVER THE VINYL TO THE DJ", 26, Palette.AccentGold, FontStyles.Bold);
            PlaceNormalized(sub.rectTransform, new Vector2(0.5f, 0.45f), new Vector2(700f, 45f));

            _titlePromptText = CreateText(_titleGroup.transform, "TitlePrompt", "PRESS SPACE OR CLICK TO RUN", 24, Palette.CyanBeat, FontStyles.Bold);
            PlaceNormalized(_titlePromptText.rectTransform, new Vector2(0.5f, 0.34f), new Vector2(650f, 40f));

            string[] lvlNames = { "1: SPECIAL ORDER", "2: ROOFTOP SHORTCUT", "3: NEEDLE DROP" };
            _levelBtnImages = new Image[lvlNames.Length];
            for (int i = 0; i < lvlNames.Length; i++)
            {
                int idx = i;
                var lBtn = CreateButton(_titleGroup.transform, $"LevelBtn_{i}", lvlNames[i], Palette.SkyTwilight, Palette.CreamText, () =>
                {
                    BeatConductor.Instance?.PlayUiClick();
                    GameManager.Instance?.SelectLevel(idx);
                });
                _levelBtnImages[i] = lBtn.GetComponent<Image>();
                var lbl = lBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null) lbl.fontSize = 15;
                PlaceNormalized(lBtn.GetComponent<RectTransform>(), new Vector2(0.24f + i * 0.26f, 0.24f), new Vector2(230f, 38f));
            }

            var startBtn = CreateButton(_titleGroup.transform, "StartButton", "DROP THE NEEDLE", Palette.AccentGold, Palette.InkOutline, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.StartRun();
            });
            PlaceNormalized(startBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.12f), new Vector2(280f, 52f));
        }

        void BuildHudPanel(Transform root)
        {
            _hudGroup = CreatePanel(root, "PlayingHUD", Color.clear);
            StretchFull(_hudGroup.GetComponent<RectTransform>());

            var topBar = CreatePanel(_hudGroup.transform, "HudTopScrim", WithAlpha(Palette.InkOutline, 0.78f));
            var topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.sizeDelta = new Vector2(0f, 70f);
            topRect.anchoredPosition = Vector2.zero;

            var goal = CreateText(topBar.transform, "GoalText", "DELIVER VINYL", 20, Palette.CreamText, FontStyles.Bold);
            goal.alignment = TextAlignmentOptions.Left;
            PlaceAnchor(goal.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 12f), new Vector2(240f, 28f));

            _heartsText = CreateText(topBar.transform, "HeartsText", "VINYL: ● ● ●", 20, Palette.MagentaHot, FontStyles.Bold);
            _heartsText.alignment = TextAlignmentOptions.Left;
            PlaceAnchor(_heartsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, -14f), new Vector2(220f, 28f));

            _routeText = CreateText(topBar.transform, "RouteText", "ROUTE: MAIN ROOF", 17, Palette.CyanBeat, FontStyles.Bold);
            _routeText.alignment = TextAlignmentOptions.Center;
            PlaceNormalized(_routeText.rectTransform, new Vector2(0.5f, 0.22f), new Vector2(360f, 24f));

            var barBg = CreatePanel(topBar.transform, "ProgressBg", Palette.SkyTwilight);
            PlaceNormalized(barBg.GetComponent<RectTransform>(), new Vector2(0.5f, 0.65f), new Vector2(360f, 16f));
            var barFillObj = CreatePanel(barBg.transform, "ProgressFill", Palette.CyanBeat);
            _progressFill = barFillObj.GetComponent<Image>();
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;
            StretchFull(barFillObj.GetComponent<RectTransform>());

            _scoreText = CreateText(topBar.transform, "ScoreText", "SCORE: 0", 24, Palette.AccentGold, FontStyles.Bold);
            _scoreText.alignment = TextAlignmentOptions.Right;
            PlaceAnchor(_scoreText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, 11f), new Vector2(280f, 32f));

            _comboText = CreateText(topBar.transform, "ComboText", "ON BEAT", 20, Palette.CyanBeat, FontStyles.Bold | FontStyles.Italic);
            _comboText.alignment = TextAlignmentOptions.Right;
            PlaceAnchor(_comboText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, -15f), new Vector2(280f, 28f));

            var pauseBtn = CreateButton(topBar.transform, "PauseBtn", "||", Palette.PropSteel, Palette.CreamText, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            PlaceAnchor(pauseBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(54f, 40f));

            var beatStrip = CreatePanel(_hudGroup.transform, "BeatPulseStrip", Palette.MagentaHot);
            _beatPulseBar = beatStrip.GetComponent<RectTransform>();
            PlaceNormalized(_beatPulseBar, new Vector2(0.5f, 0.05f), new Vector2(260f, 10f));
        }

        void BuildPausePanel(Transform root)
        {
            _pauseGroup = CreatePanel(root, "PauseOverlay", WithAlpha(Palette.InkOutline, 0.85f));
            StretchFull(_pauseGroup.GetComponent<RectTransform>());

            var card = CreatePanel(_pauseGroup.transform, "PauseCard", Palette.SkyTwilight);
            PlaceNormalized(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(440f, 360f));

            var header = CreateText(card.transform, "PauseHeader", "PAUSED", 42, Palette.AccentGold, FontStyles.Bold);
            PlaceNormalized(header.rectTransform, new Vector2(0.5f, 0.85f), new Vector2(360f, 54f));

            var musicLabel = CreateText(card.transform, "MusicLabel", "MUSIC VOLUME", 18, Palette.CreamText, FontStyles.Bold);
            PlaceNormalized(musicLabel.rectTransform, new Vector2(0.5f, 0.67f), new Vector2(320f, 26f));
            _musicSlider = CreateSlider(card.transform, "MusicSlider", BeatConductor.Instance ? BeatConductor.Instance.MusicVolume : 0.8f, val =>
            {
                if (BeatConductor.Instance != null) BeatConductor.Instance.MusicVolume = val;
            });
            PlaceNormalized(_musicSlider.GetComponent<RectTransform>(), new Vector2(0.5f, 0.59f), new Vector2(300f, 24f));

            var sfxLabel = CreateText(card.transform, "SfxLabel", "SFX VOLUME", 18, Palette.CreamText, FontStyles.Bold);
            PlaceNormalized(sfxLabel.rectTransform, new Vector2(0.5f, 0.48f), new Vector2(320f, 26f));
            _sfxSlider = CreateSlider(card.transform, "SfxSlider", BeatConductor.Instance ? BeatConductor.Instance.SFXVolume : 0.9f, val =>
            {
                if (BeatConductor.Instance != null) BeatConductor.Instance.SFXVolume = val;
            });
            PlaceNormalized(_sfxSlider.GetComponent<RectTransform>(), new Vector2(0.5f, 0.40f), new Vector2(300f, 24f));

            var resumeBtn = CreateButton(card.transform, "ResumeBtn", "RESUME", Palette.CyanBeat, Palette.InkOutline, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            PlaceNormalized(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.24f), new Vector2(240f, 44f));

            var restartBtn = CreateButton(card.transform, "RestartBtn", "RESTART", Palette.AccentGold, Palette.InkOutline, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.RestartRun();
            });
            PlaceNormalized(restartBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.10f), new Vector2(240f, 44f));
        }

        void BuildEndPanel(Transform root)
        {
            _endGroup = CreatePanel(root, "EndOverlay", WithAlpha(Palette.InkOutline, 0.82f));
            StretchFull(_endGroup.GetComponent<RectTransform>());

            var card = CreatePanel(_endGroup.transform, "EndCard", Palette.SkyTwilight);
            _endBannerRect = card.GetComponent<RectTransform>();
            PlaceNormalized(_endBannerRect, new Vector2(0.5f, 0.5f), new Vector2(540f, 360f));

            _endTitleText = CreateText(card.transform, "EndTitle", "SET SAVED!", 48, Palette.AccentGold, FontStyles.Bold | FontStyles.Italic);
            PlaceNormalized(_endTitleText.rectTransform, new Vector2(0.5f, 0.80f), new Vector2(480f, 70f));

            _endStatsText = CreateText(card.transform, "EndStats", "", 22, Palette.CreamText, FontStyles.Normal);
            PlaceNormalized(_endStatsText.rectTransform, new Vector2(0.5f, 0.48f), new Vector2(460f, 130f));

            var replayBtn = CreateButton(card.transform, "ReplayBtn", "RUN IT BACK (R)", Palette.CyanBeat, Palette.InkOutline, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.RestartRun();
            });
            PlaceNormalized(replayBtn.GetComponent<RectTransform>(), new Vector2(0.32f, 0.16f), new Vector2(220f, 48f));

            _nextLevelBtn = CreateButton(card.transform, "NextLevelBtn", "NEXT TRACK >>", Palette.AccentGold, Palette.InkOutline, () =>
            {
                BeatConductor.Instance?.PlayUiClick();
                GameManager.Instance?.NextLevel();
            });
            PlaceNormalized(_nextLevelBtn.GetComponent<RectTransform>(), new Vector2(0.70f, 0.16f), new Vector2(210f, 48f));
        }

        void OnStateChanged(GameState state)
        {
            _titleGroup.SetActive(state == GameState.Title);
            _hudGroup.SetActive(state == GameState.Playing || state == GameState.Paused);
            _pauseGroup.SetActive(state == GameState.Paused);
            _endGroup.SetActive(state == GameState.Won || state == GameState.Lost);

            if (state == GameState.Paused && BeatConductor.Instance != null)
            {
                _musicSlider.SetValueWithoutNotify(BeatConductor.Instance.MusicVolume);
                _sfxSlider.SetValueWithoutNotify(BeatConductor.Instance.SFXVolume);
            }
            else if (state == GameState.Won || state == GameState.Lost)
            {
                StartCoroutine(PlayMilestoneSequence(state == GameState.Won));
            }
        }

        void RefreshStats()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            _scoreText.text = $"SCORE: {gm.Score}";
            if (gm.Combo >= 3)
            {
                _comboText.text = $"{gm.Combo}x FEVER FLOW!";
                _comboText.color = Palette.AccentGold;
            }
            else if (gm.Combo > 1)
            {
                _comboText.text = $"{gm.Combo}x FLOW!";
                _comboText.color = Palette.CyanBeat;
            }
            else
            {
                _comboText.text = "ON BEAT";
                _comboText.color = Palette.CyanBeat;
            }

            if (gm.Combo > _lastComboShown && gm.Combo > 1)
            {
                if (_comboPopRoutine != null) StopCoroutine(_comboPopRoutine);
                _comboPopRoutine = StartCoroutine(PopRect(_comboText.rectTransform));
            }
            _lastComboShown = gm.Combo;

            _heartsText.text = "VINYL: " + new string('●', gm.VinylHearts) + new string('○', Mathf.Max(0, gm.maxVinylHearts - gm.VinylHearts));
            if (_progressFill != null) _progressFill.fillAmount = gm.Progress01;

            if (_routeText != null && gm.courier != null)
            {
                int tier = gm.courier.ActiveRouteTier;
                _routeText.text = tier == 2 ? "ROUTE: HIGH SKYLINE" : (tier == 0 ? "ROUTE: LOW ALLEY" : "ROUTE: MAIN ROOF");
                _routeText.color = tier == 2 ? Palette.AccentGold : (tier == 0 ? Palette.MagentaHot : Palette.CyanBeat);
            }

            if (_levelBtnImages != null)
            {
                for (int i = 0; i < _levelBtnImages.Length; i++)
                {
                    if (_levelBtnImages[i] != null)
                        _levelBtnImages[i].color = i == GameManager.SelectedLevelIndex ? Palette.MagentaHot : Palette.SkyTwilight;
                }
            }

            if (gm.State == GameState.Won || gm.State == GameState.Lost)
            {
                _endTitleText.text = gm.State == GameState.Won ? "SET SAVED!" : "VINYL SCRATCHED!";
                _endTitleText.color = gm.State == GameState.Won ? Palette.AccentGold : Palette.AccentRed;
                _endStatsText.text =
                    $"SCORE: {gm.Score}   |   MAX COMBO: {gm.MaxCombo}x\n" +
                    $"PERFECT: {gm.PerfectCount}   GOOD: {gm.GoodCount}   MISS: {gm.MissCount}\n" +
                    $"{gm.LiveRankDisplay}";
            }
        }

        IEnumerator PopRect(RectTransform rect)
        {
            yield return Ease.Tween(0.16f, t =>
            {
                float s = Mathf.Lerp(1.32f, 1f, t);
                if (rect != null) rect.localScale = Vector3.one * s;
            }, Ease.OutBack, unscaled: false);
        }

        void Update()
        {
            if (_titleGroup != null && _titleGroup.activeSelf && _titlePromptText != null)
            {
                float alpha = Mathf.Lerp(0.5f, 1.0f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
                var c = Palette.CyanBeat;
                c.a = alpha;
                _titlePromptText.color = c;
            }

            if (_hudGroup != null && _hudGroup.activeSelf && _beatPulseBar != null && BeatConductor.Instance != null)
            {
                float pulse = 1f + (1f - BeatConductor.Instance.BeatPhase01) * 0.25f;
                _beatPulseBar.localScale = new Vector3(pulse, 1f, 1f);
            }
        }

        public void SpawnComicPopup(Vector3 worldPos, string label, Color color, float scale = 1f)
        {
            if (_popupContainer == null || Camera.main == null) return;
            var txt = CreateText(_popupContainer, "ComicPopup", label, 30, color, FontStyles.Bold | FontStyles.Italic);
            txt.raycastTarget = false;
            var rect = txt.rectTransform;
            rect.sizeDelta = new Vector2(300f, 95f);
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(Camera.main, worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _popupContainer.GetComponent<RectTransform>(), screenPos, Camera.main, out var localPt);
            rect.anchoredPosition = localPt;
            StartCoroutine(AnimatePopup(txt, rect, localPt, scale));
        }

        IEnumerator AnimatePopup(TextMeshProUGUI txt, RectTransform rect, Vector2 startPos, float targetScale)
        {
            yield return Ease.Tween(0.16f, t =>
            {
                rect.localScale = Vector3.one * (t * targetScale);
            }, Ease.OutBack, unscaled: false);

            Color c = txt.color;
            yield return Ease.Tween(0.52f, t =>
            {
                rect.anchoredPosition = startPos + Vector2.up * (64f * t);
                c.a = 1f - t;
                txt.color = c;
            }, Ease.OutCubic, unscaled: false);

            Destroy(txt.gameObject);
        }

        IEnumerator PlayMilestoneSequence(bool won)
        {
            Color flashCol = won ? Palette.AccentGold : Palette.AccentRed;
            yield return Ease.Tween(0.12f, t =>
            {
                flashCol.a = Mathf.Lerp(0.55f, 0f, t);
                _flashOverlay.color = flashCol;
            }, Ease.OutCubic, unscaled: true);

            if (_endBannerRect != null)
            {
                _endBannerRect.localScale = Vector3.zero;
                yield return Ease.Tween(0.35f, t =>
                {
                    _endBannerRect.localScale = Vector3.one * t;
                }, Ease.OutBack, unscaled: true);
            }
        }

        GameObject CreatePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = color;
            return go;
        }

        TextMeshProUGUI CreateText(Transform parent, string name, string content, float fontSize, Color color, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            return tmp;
        }

        Button CreateButton(Transform parent, string name, string label, Color bg, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(parent, name, bg);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText(go.transform, "Label", label, 22, textColor, FontStyles.Bold);
            StretchFull(txt.rectTransform);
            return btn;
        }

        Slider CreateSlider(Transform parent, string name, float initial, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var root = CreatePanel(parent, name, Palette.InkOutline);
            var slider = root.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initial;
            slider.onValueChanged.AddListener(onChanged);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());

            var fill = CreatePanel(fillArea.transform, "Fill", Palette.CyanBeat);
            StretchFull(fill.GetComponent<RectTransform>());
            slider.fillRect = fill.GetComponent<RectTransform>();

            var handle = CreatePanel(root.transform, "Handle", Palette.AccentGold);
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 28f);
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            return slider;
        }

        static void StretchFull(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        static void PlaceNormalized(RectTransform r, Vector2 anchor, Vector2 size)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = Vector2.zero;
        }

        static void PlaceAnchor(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = anchor;
            r.sizeDelta = size;
            r.anchoredPosition = pos;
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
