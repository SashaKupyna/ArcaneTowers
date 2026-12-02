using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Controls all HUD elements (3:00 timer + 1:00 Overtime indicator, energy bar, 4-card hand + next card,
    /// fortress/tower HP & destroyed status icons, dynamic territory overlays, and Victory/Defeat/Draw screens).
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Top HUD")]
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text timerModeLabel;
        [SerializeField] private GameObject doubleEnergyBadge;
        [SerializeField] private Image overtimeVignette;
        [SerializeField] private TMP_Text playerHpSummaryText;
        [SerializeField] private TMP_Text enemyHpSummaryText;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private GameObject toastBanner;
        [SerializeField] private Image[] playerTowerStatusIcons = new Image[3]; // Left, King, Right
        [SerializeField] private Image[] enemyTowerStatusIcons = new Image[3];  // Left, King, Right
        [SerializeField] private Sprite blueTowerStatusSprite;
        [SerializeField] private Sprite redTowerStatusSprite;
        [SerializeField] private Sprite ruinedTowerStatusSprite;

        [Header("Top Utility Controls & Pause")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button muteButton;
        [SerializeField] private Image muteIconImage;
        [SerializeField] private Sprite audioOnSprite;
        [SerializeField] private Sprite audioOffSprite;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;

        [Header("Bottom Energy & Deck")]
        [SerializeField] private Image energyFillImage;
        [SerializeField] private Image[] energySegmentFills = new Image[10];
        [SerializeField] private TMP_Text energyValueText;
        [SerializeField] private CardSlotUI[] cardSlots = new CardSlotUI[4];
        [SerializeField] private Image nextCardIcon;
        [SerializeField] private TMP_Text nextCardCostText;

        [Header("End Match Overlay")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultReasonText;
        [SerializeField] private TMP_Text resultStatsText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Image[] resultCrownImages = new Image[3];
        [SerializeField] private Sprite goldCrownSprite;
        [SerializeField] private Sprite darkCrownSprite;
        [SerializeField] private TMP_Text crownsBadgeText;

        [Header("Start Menu Overlay")]
        [SerializeField] private GameObject startMenuPanel;
        [SerializeField] private Button startBattleButton;
        [SerializeField] private Button easyDiffButton;
        [SerializeField] private Button normalDiffButton;
        [SerializeField] private Button hardDiffButton;
        [SerializeField] private Button royalArenaButton;
        [SerializeField] private Button frozenArenaButton;
        [SerializeField] private TMP_Text opponentNameText;

        [Header("World Placement & Territory Visuals")]
        [SerializeField] private GameObject playerSpawnZoneOverlay;
        [SerializeField] private GameObject playerUnlockedLeftAimOverlay;
        [SerializeField] private GameObject playerUnlockedRightAimOverlay;
        [SerializeField] private GameObject enemyLockedLeftAimOverlay;
        [SerializeField] private GameObject enemyLockedRightAimOverlay;
        [SerializeField] private GameObject playerCapturedLeftVisual;
        [SerializeField] private GameObject playerCapturedRightVisual;
        [SerializeField] private GameObject enemyCapturedLeftVisual;
        [SerializeField] private GameObject enemyCapturedRightVisual;
        [SerializeField] private SpriteRenderer cursorPreviewRing;

        private GameManager gameManager;
        private Camera mainCam;
        private int selectedSlot = -1;
        private int lastCountdownSecond = -1;
        private bool isDraggingCard;
        private bool wasSelectedBeforePress;
        private bool isPaused;
        private float toastTimer;
        private TMP_Text energyMultiplierBadgeText;
        private Image energyMultiplierBadgeBg;
        private SpriteRenderer[] previewGhosts;
        private AIDifficulty chosenDifficulty = AIDifficulty.Normal;
        private bool suppressUiSound;

        private void Start()
        {
            gameManager = GameManager.Instance;
            mainCam = Camera.main;

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                    cardSlots[i].Bind(i, HandleCardPressed);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => gameManager?.RestartMatch());
            }

            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveAllListeners();
                pauseButton.onClick.AddListener(TogglePause);
            }

            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(() => SetPaused(false));
            }

            if (pauseRestartButton != null)
            {
                pauseRestartButton.onClick.RemoveAllListeners();
                pauseRestartButton.onClick.AddListener(() => gameManager?.RestartMatch());
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(HandleToggleMute);
            }

            if (startBattleButton != null)
            {
                startBattleButton.onClick.RemoveAllListeners();
                startBattleButton.onClick.AddListener(HandleStartBattleClicked);
            }

            if (easyDiffButton != null)
            {
                easyDiffButton.onClick.RemoveAllListeners();
                easyDiffButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Easy));
            }
            if (normalDiffButton != null)
            {
                normalDiffButton.onClick.RemoveAllListeners();
                normalDiffButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Normal));
            }
            if (hardDiffButton != null)
            {
                hardDiffButton.onClick.RemoveAllListeners();
                hardDiffButton.onClick.AddListener(() => SelectDifficulty(AIDifficulty.Hard));
            }
            if (royalArenaButton != null)
            {
                royalArenaButton.onClick.RemoveAllListeners();
                royalArenaButton.onClick.AddListener(() => SelectArenaTheme(ArenaTheme.RoyalArena));
            }
            if (frozenArenaButton != null)
            {
                frozenArenaButton.onClick.RemoveAllListeners();
                frozenArenaButton.onClick.AddListener(() => SelectArenaTheme(ArenaTheme.FrozenCitadel));
            }

            if (resultPanel != null)
                resultPanel.SetActive(false);

            if (pausePanel != null)
                pausePanel.SetActive(false);

            if (doubleEnergyBadge != null)
            {
                energyMultiplierBadgeText = doubleEnergyBadge.GetComponentInChildren<TMP_Text>(true);
                energyMultiplierBadgeBg = doubleEnergyBadge.GetComponent<Image>();
                doubleEnergyBadge.SetActive(false);
            }

            if (toastBanner != null)
                toastBanner.SetActive(false);
            else if (toastText != null)
                toastText.gameObject.SetActive(false);

            UpdateMuteVisual();
            BindVolumeSlider(musicVolumeSlider, AudioManager.Instance != null ? AudioManager.Instance.MusicVolume : 0.70f,
                v => AudioManager.Instance?.SetMusicVolume(v));
            BindVolumeSlider(sfxVolumeSlider, AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 0.85f,
                v => AudioManager.Instance?.SetSfxVolume(v));

            if (overtimeVignette != null)
                overtimeVignette.gameObject.SetActive(false);

            if (timerModeLabel != null)
            {
                timerModeLabel.text = "TIME LEFT";
                timerModeLabel.color = new Color(0.98f, 0.86f, 0.36f);
            }

            SetActiveSafe(playerSpawnZoneOverlay, false);
            SetActiveSafe(playerUnlockedLeftAimOverlay, false);
            SetActiveSafe(playerUnlockedRightAimOverlay, false);
            SetActiveSafe(enemyLockedLeftAimOverlay, false);
            SetActiveSafe(enemyLockedRightAimOverlay, false);
            SetActiveSafe(playerCapturedLeftVisual, false);
            SetActiveSafe(playerCapturedRightVisual, false);
            SetActiveSafe(enemyCapturedLeftVisual, false);
            SetActiveSafe(enemyCapturedRightVisual, false);

            if (cursorPreviewRing != null)
                cursorPreviewRing.gameObject.SetActive(false);

            if (gameManager != null)
            {
                gameManager.OnMatchEnded += HandleMatchEnded;
                gameManager.OnDoubleEnergyStarted += HandleDoubleEnergyStarted;
                gameManager.OnEnergyMultiplierChanged += HandleEnergyMultiplierChanged;
                gameManager.OnOvertimeStarted += HandleOvertimeStarted;
                gameManager.OnCrownsChanged += HandleStructureStatusChanged;
                gameManager.OnTerritoryUnlocked += HandleTerritoryUnlocked;
                gameManager.OnFortressActivated += HandleFortressActivated;

                if (gameManager.PlayerEnergy != null)
                {
                    gameManager.PlayerEnergy.OnEnergyChanged += (_, __) => RefreshDeckAndEnergy();
                    gameManager.PlayerEnergy.OnEnergySpent += HandleEnergySpent;
                }

                if (gameManager.PlayerDeck != null)
                    gameManager.PlayerDeck.OnDeckChanged += RefreshDeckAndEnergy;
            }

            RefreshDeckAndEnergy();
            HandleStructureStatusChanged();
            RefreshTerritoryVisuals(false);

            suppressUiSound = true;
            chosenDifficulty = gameManager != null ? gameManager.CurrentDifficulty : AIDifficulty.Normal;
            SelectDifficulty(chosenDifficulty);
            SelectArenaTheme(gameManager != null ? gameManager.CurrentArenaTheme : ArenaTheme.RoyalArena);
            suppressUiSound = false;

            if (startMenuPanel != null)
            {
                startMenuPanel.SetActive(true);
            }
            else if (gameManager != null)
            {
                gameManager.BeginMatch(chosenDifficulty);
                ShowToast("BATTLE!");
            }
        }

        private void SelectArenaTheme(ArenaTheme theme)
        {
            if (!suppressUiSound)
                AudioManager.Instance?.PlayUiClick();
            gameManager?.SetArenaTheme(theme);
            SetDifficultyButtonVisual(royalArenaButton, theme == ArenaTheme.RoyalArena);
            SetDifficultyButtonVisual(frozenArenaButton, theme == ArenaTheme.FrozenCitadel);
        }

        private void SelectDifficulty(AIDifficulty diff)
        {
            if (chosenDifficulty != diff)
                AudioManager.Instance?.PlayUiClick();
            chosenDifficulty = diff;
            gameManager?.SetDifficulty(diff);
            SetDifficultyButtonVisual(easyDiffButton, diff == AIDifficulty.Easy);
            SetDifficultyButtonVisual(normalDiffButton, diff == AIDifficulty.Normal);
            SetDifficultyButtonVisual(hardDiffButton, diff == AIDifficulty.Hard);
            if (opponentNameText != null)
                opponentNameText.text = $"AI ({diff.ToString().ToUpper()})";
        }

        private static void SetDifficultyButtonVisual(Button btn, bool active)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
                img.color = active ? new Color(1f, 1f, 1f, 1f) : new Color(0.46f, 0.52f, 0.66f, 0.82f);
            TMP_Text lbl = btn.GetComponentInChildren<TMP_Text>();
            if (lbl != null)
                lbl.color = active ? new Color(1f, 0.94f, 0.45f, 1f) : new Color(0.84f, 0.88f, 0.96f, 0.85f);
            btn.transform.localScale = active ? Vector3.one * 1.07f : Vector3.one * 0.96f;
        }

        private void HandleStartBattleClicked()
        {
            if (gameManager == null || gameManager.HasMatchStarted)
                return;
            if (startMenuPanel != null)
                startMenuPanel.SetActive(false);
            gameManager.BeginMatch(chosenDifficulty);
            ShowToast("BATTLE!");
        }

        private static void BindVolumeSlider(Slider slider, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
        {
            if (slider == null) return;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(Mathf.Clamp01(initialValue));
            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(onChanged);
        }

        private void OnDestroy()
        {
            if (gameManager != null)
            {
                gameManager.OnMatchEnded -= HandleMatchEnded;
                gameManager.OnDoubleEnergyStarted -= HandleDoubleEnergyStarted;
                gameManager.OnEnergyMultiplierChanged -= HandleEnergyMultiplierChanged;
                gameManager.OnOvertimeStarted -= HandleOvertimeStarted;
                gameManager.OnCrownsChanged -= HandleStructureStatusChanged;
                gameManager.OnTerritoryUnlocked -= HandleTerritoryUnlocked;
                gameManager.OnFortressActivated -= HandleFortressActivated;
                if (gameManager.PlayerEnergy != null)
                    gameManager.PlayerEnergy.OnEnergySpent -= HandleEnergySpent;
            }
        }

        private void Update()
        {
            if (gameManager == null)
                return;

            UpdateTimerAndTowerHud();
            UpdateToastTimer();

            if (gameManager.IsMatchEnded)
                return;

            // While Start Menu is active, allow Enter / Space to jump right into battle!
            if (!gameManager.HasMatchStarted)
            {
                Keyboard kbStart = Keyboard.current;
                if (kbStart != null && (kbStart.enterKey.wasPressedThisFrame || kbStart.spaceKey.wasPressedThisFrame))
                    HandleStartBattleClicked();
                return;
            }

            HandleKeyboardShortcuts();
            if (isPaused)
                return;

            if (doubleEnergyBadge != null && doubleEnergyBadge.activeSelf)
            {
                float speed = gameManager.IsTripleEnergyPhase ? 10.5f : 7.0f;
                float amp = gameManager.IsTripleEnergyPhase ? 0.10f : 0.06f;
                doubleEnergyBadge.transform.localScale = Vector3.one * (1f + amp * Mathf.Sin(Time.time * speed));
            }

            if (energyValueText != null && energyValueText.transform.parent != null && gameManager.PlayerEnergy != null)
            {
                bool capped = gameManager.PlayerEnergy.CurrentEnergy >= gameManager.PlayerEnergy.MaxEnergy - 0.02f;
                if (capped)
                {
                    float fullPulse = 1f + 0.055f * Mathf.Sin(Time.time * 8f);
                    energyValueText.transform.parent.localScale = Vector3.one * fullPulse;
                }
            }

            if (overtimeVignette != null && gameManager.IsOvertime)
            {
                float baseAlpha = gameManager.IsTripleEnergyPhase ? 0.30f : 0.20f;
                float pulseAlpha = gameManager.IsTripleEnergyPhase ? 0.18f : 0.13f;
                float a = baseAlpha + pulseAlpha * (0.5f + 0.5f * Mathf.Sin(Time.time * (gameManager.IsTripleEnergyPhase ? 7.2f : 5.0f)));
                overtimeVignette.color = gameManager.IsTripleEnergyPhase
                    ? new Color(1f, 0.22f, 0.42f, a)
                    : new Color(1f, 0.34f, 0.16f, a);
            }

            UpdatePlacementPreview();
            HandleArenaClick();
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (selectedSlot >= 0) ClearSelection();
                else TogglePause();
                return;
            }

            if (isPaused) return;

            if (kb.digit1Key.wasPressedThisFrame) HandleCardSelected(0);
            else if (kb.digit2Key.wasPressedThisFrame) HandleCardSelected(1);
            else if (kb.digit3Key.wasPressedThisFrame) HandleCardSelected(2);
            else if (kb.digit4Key.wasPressedThisFrame) HandleCardSelected(3);
        }

        private void TogglePause()
        {
            AudioManager.Instance?.PlayUiClick();
            SetPaused(!isPaused);
        }

        private void SetPaused(bool paused)
        {
            if (gameManager != null && gameManager.IsMatchEnded && paused)
                return;
            if (isPaused == paused)
                return;

            isPaused = paused;
            Time.timeScale = isPaused ? 0f : 1f;
            if (isPaused)
                ClearSelection();
            if (pausePanel != null)
                pausePanel.SetActive(isPaused);
        }

        private void HandleToggleMute()
        {
            if (AudioManager.Instance == null)
                return;
            AudioManager.Instance.ToggleMute();
            UpdateMuteVisual();
        }

        private void UpdateMuteVisual()
        {
            if (muteIconImage == null)
                return;
            bool muted = AudioManager.Instance != null && AudioManager.Instance.IsMuted;
            Sprite chosen = muted ? audioOffSprite : audioOnSprite;
            if (chosen != null)
                muteIconImage.sprite = chosen;
        }

        private void HandleCardSelected(int slotIndex)
        {
            if (gameManager == null || gameManager.IsMatchEnded || gameManager.PlayerDeck == null)
                return;

            CardData card = gameManager.PlayerDeck.GetHandCard(slotIndex);
            if (card == null || !gameManager.PlayerEnergy.CanAfford(card.energyCost))
                return;

            selectedSlot = (selectedSlot == slotIndex) ? -1 : slotIndex;
            isDraggingCard = false;
            AudioManager.Instance?.PlayCardSelect();
            RefreshDeckAndEnergy();
        }

        private void HandleCardPressed(int slotIndex)
        {
            if (gameManager == null || gameManager.IsMatchEnded || gameManager.PlayerDeck == null)
                return;

            CardData card = gameManager.PlayerDeck.GetHandCard(slotIndex);
            if (card == null || !gameManager.PlayerEnergy.CanAfford(card.energyCost))
                return;

            wasSelectedBeforePress = (selectedSlot == slotIndex);
            selectedSlot = slotIndex;
            isDraggingCard = true;
            if (!wasSelectedBeforePress)
                AudioManager.Instance?.PlayCardSelect();
            RefreshDeckAndEnergy();
        }

        private void ClearSelection()
        {
            selectedSlot = -1;
            isDraggingCard = false;
            RefreshTerritoryVisuals(false);
            if (cursorPreviewRing != null)
                cursorPreviewRing.gameObject.SetActive(false);
            HidePreviewGhosts();
            RefreshDeckAndEnergy();
        }

        private void EnsurePreviewGhosts()
        {
            if (previewGhosts != null)
                return;

            previewGhosts = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject g = new GameObject($"DeployPreviewGhost_{i}");
                SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 1965;
                g.SetActive(false);
                previewGhosts[i] = sr;
            }
        }

        private void HidePreviewGhosts()
        {
            if (previewGhosts == null)
                return;
            for (int i = 0; i < previewGhosts.Length; i++)
            {
                if (previewGhosts[i] != null && previewGhosts[i].gameObject.activeSelf)
                    previewGhosts[i].gameObject.SetActive(false);
            }
        }

        private void UpdateUnitGhostPreview(CardData card, Vector3 worldPos, bool valid)
        {
            if (card == null || card.cardKind != CardKind.Unit || card.unitData == null)
            {
                HidePreviewGhosts();
                return;
            }

            EnsurePreviewGhosts();
            Sprite spr = card.unitData.walkFrames != null && card.unitData.walkFrames.Length > 1 && card.unitData.walkFrames[1] != null
                ? card.unitData.walkFrames[1]
                : card.unitData.walkFrame0;
            int count = Mathf.Clamp(card.spawnCount, 1, 3);
            bool isAir = card.unitData.domain == EntityDomain.AirUnit;
            float yLift = isAir ? 0.56f : (-0.24f + 0.55f * card.unitData.visualScale);
            Color tint = valid
                ? new Color(0.68f, 1f, 0.80f, 0.68f)
                : new Color(1f, 0.42f, 0.42f, 0.52f);

            for (int i = 0; i < previewGhosts.Length; i++)
            {
                SpriteRenderer sr = previewGhosts[i];
                if (sr == null) continue;

                if (i < count && spr != null)
                {
                    Vector3 offset = count == 1
                        ? Vector3.zero
                        : (count == 2
                            ? new Vector3(i == 0 ? -0.28f : 0.28f, 0f, 0f)
                            : (i == 0 ? new Vector3(0f, 0.26f, 0f) : new Vector3(i == 1 ? -0.34f : 0.34f, -0.18f, 0f)));
                    sr.sprite = spr;
                    sr.color = tint;
                    sr.transform.position = worldPos + offset + new Vector3(0f, yLift, 0f);
                    sr.transform.localScale = Vector3.one * card.unitData.visualScale;
                    if (!sr.gameObject.activeSelf)
                        sr.gameObject.SetActive(true);
                }
                else if (sr.gameObject.activeSelf)
                {
                    sr.gameObject.SetActive(false);
                }
            }
        }

        private void UpdatePlacementPreview()
        {
            if (selectedSlot < 0 || gameManager.PlayerDeck == null)
            {
                RefreshTerritoryVisuals(false);
                if (cursorPreviewRing != null) cursorPreviewRing.gameObject.SetActive(false);
                HidePreviewGhosts();
                return;
            }

            CardData selectedCard = gameManager.PlayerDeck.GetHandCard(selectedSlot);
            if (selectedCard == null)
            {
                ClearSelection();
                return;
            }

            RefreshTerritoryVisuals(selectedCard.cardKind == CardKind.Unit);

            if (cursorPreviewRing != null && mainCam != null && Pointer.current != null)
            {
                Vector2 screenPos = Pointer.current.position.ReadValue();
                Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -mainCam.transform.position.z));
                worldPos.z = 0f;

                bool show = gameManager.IsInsideArena(worldPos);
                cursorPreviewRing.gameObject.SetActive(show);
                if (show)
                {
                    float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 9f);
                    cursorPreviewRing.transform.position = worldPos;
                    if (selectedCard.cardKind == CardKind.Unit)
                    {
                        bool valid = gameManager.IsValidPlayerUnitPosition(worldPos);
                        cursorPreviewRing.transform.localScale = Vector3.one * (0.72f * pulse);
                        cursorPreviewRing.color = valid
                            ? new Color(0.25f, 0.95f, 0.55f, 0.85f)
                            : new Color(1f, 0.3f, 0.3f, 0.85f);
                        UpdateUnitGhostPreview(selectedCard, worldPos, valid);
                    }
                    else
                    {
                        HidePreviewGhosts();
                        cursorPreviewRing.transform.localScale = Vector3.one * (selectedCard.spellRadius * 1.74f * pulse);
                        cursorPreviewRing.color = selectedCard.cardKind switch
                        {
                            CardKind.Fireball => new Color(1f, 0.45f, 0.15f, 0.8f),
                            CardKind.Arrows => new Color(0.78f, 0.90f, 1f, 0.8f),
                            _ => new Color(0.3f, 0.95f, 0.5f, 0.8f)
                        };
                    }
                }
                else
                {
                    HidePreviewGhosts();
                }
            }
        }

        private void HandleArenaClick()
        {
            if (Mouse.current == null || mainCam == null)
                return;

            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                ClearSelection();
                return;
            }

            if (isDraggingCard && Mouse.current.leftButton.wasReleasedThisFrame)
            {
                isDraggingCard = false;
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (overUi)
                {
                    if (wasSelectedBeforePress)
                        ClearSelection();
                    return;
                }

                TryDeployAtCursor();
                return;
            }

            if (!Mouse.current.leftButton.wasPressedThisFrame || selectedSlot < 0)
                return;

            // Ignore clicks over UI buttons/panels
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            TryDeployAtCursor();
        }

        private void TryDeployAtCursor()
        {
            Vector2 screenPos = Mouse.current.position.ReadValue();
            Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -mainCam.transform.position.z));
            worldPos.z = 0f;

            if (gameManager.TryPlayCardForPlayer(selectedSlot, worldPos, out string err))
            {
                ClearSelection();
            }
            else if (!string.IsNullOrEmpty(err))
            {
                AudioManager.Instance?.PlayError();
                ShowToast(err);
            }
        }

        private void RefreshDeckAndEnergy()
        {
            if (gameManager == null)
                return;

            float energy = gameManager.PlayerEnergy != null ? gameManager.PlayerEnergy.CurrentEnergy : 0f;
            float maxEnergy = gameManager.PlayerEnergy != null ? gameManager.PlayerEnergy.MaxEnergy : 10f;

            if (energyFillImage != null)
                energyFillImage.fillAmount = maxEnergy > 0f ? Mathf.Clamp01(energy / maxEnergy) : 0f;

            if (energySegmentFills != null && energySegmentFills.Length == 10)
            {
                int mult = gameManager.EnergyMultiplier;
                Color fullCol = mult >= 3
                    ? new Color(1f, 0.36f, 0.86f, 1f)
                    : (mult == 2 ? new Color(0.95f, 0.28f, 0.98f, 1f) : new Color(0.88f, 0.24f, 0.94f, 1f));
                Color chargeCol = mult >= 3
                    ? new Color(0.76f, 0.24f, 0.68f, 0.92f)
                    : new Color(0.60f, 0.16f, 0.72f, 0.90f);

                for (int i = 0; i < 10; i++)
                {
                    if (energySegmentFills[i] == null) continue;
                    float segFill = Mathf.Clamp01(energy - i);
                    energySegmentFills[i].fillAmount = segFill;
                    bool full = segFill >= 0.999f;
                    energySegmentFills[i].color = full ? fullCol : chargeCol;
                }
            }

            if (energyValueText != null)
                energyValueText.text = Mathf.FloorToInt(energy).ToString();

            if (gameManager.PlayerDeck != null)
            {
                for (int i = 0; i < cardSlots.Length; i++)
                {
                    if (cardSlots[i] == null) continue;
                    CardData card = gameManager.PlayerDeck.GetHandCard(i);
                    cardSlots[i].UpdateView(card, energy, i == selectedSlot);
                }

                CardData next = gameManager.PlayerDeck.NextCard;
                if (nextCardIcon != null)
                {
                    nextCardIcon.sprite = next != null ? next.icon : null;
                    nextCardIcon.enabled = next != null && next.icon != null;
                }
                if (nextCardCostText != null)
                    nextCardCostText.text = next != null ? next.energyCost.ToString() : "-";
            }
        }

        private void UpdateTimerAndTowerHud()
        {
            if (timerText != null)
            {
                float t = Mathf.Max(0f, gameManager.RemainingTime);
                int mins = Mathf.FloorToInt(t / 60f);
                int secs = Mathf.FloorToInt(t % 60f);
                timerText.text = $"{mins:00}:{secs:00}";

                if (!gameManager.IsMatchEnded && t <= 10.5f && t > 0f)
                {
                    int wholeSec = Mathf.CeilToInt(t);
                    if (wholeSec != lastCountdownSecond && wholeSec <= 10)
                    {
                        lastCountdownSecond = wholeSec;
                        AudioManager.Instance?.PlayCountdownTick();
                        StartCoroutine(AnimatePopScale(timerText.transform, 1.24f, 0.18f));
                    }
                    timerText.color = new Color(1f, 0.36f, 0.28f);
                }
                else
                {
                    lastCountdownSecond = -1;
                    timerText.color = gameManager.IsTripleEnergyPhase
                        ? new Color(1f, 0.56f, 0.92f)
                        : (gameManager.IsOvertime || gameManager.IsDoubleEnergyPhase
                            ? new Color(1f, 0.84f, 0.28f)
                            : Color.white);
                }
            }

            if (timerModeLabel != null && gameManager.IsOvertime)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f);
                timerModeLabel.color = new Color(1f, 0.44f * pulse + 0.2f, 0.22f);
            }

            if (playerHpSummaryText != null)
            {
                int pFort = gameManager.PlayerFortress != null ? Mathf.CeilToInt(gameManager.PlayerFortress.Health.CurrentHp) : 0;
                playerHpSummaryText.text = $"YOU: {pFort}";
            }

            if (enemyHpSummaryText != null)
            {
                int eFort = gameManager.EnemyFortress != null ? Mathf.CeilToInt(gameManager.EnemyFortress.Health.CurrentHp) : 0;
                enemyHpSummaryText.text = $"AI: {eFort}";
            }
        }

        private void HandleStructureStatusChanged()
        {
            if (crownsBadgeText != null && gameManager != null)
            {
                int pCrowns = gameManager.GetCrowns(Team.Player);
                int eCrowns = gameManager.GetCrowns(Team.Enemy);
                crownsBadgeText.text = $"{pCrowns} : {eCrowns}";
            }

            if (gameManager != null)
            {
                UpdateTowerStatusIcon(playerTowerStatusIcons, 0, gameManager.PlayerLeftTower, blueTowerStatusSprite);
                UpdateTowerStatusIcon(playerTowerStatusIcons, 1, gameManager.PlayerFortress, blueTowerStatusSprite);
                UpdateTowerStatusIcon(playerTowerStatusIcons, 2, gameManager.PlayerRightTower, blueTowerStatusSprite);
                UpdateTowerStatusIcon(enemyTowerStatusIcons, 0, gameManager.EnemyLeftTower, redTowerStatusSprite);
                UpdateTowerStatusIcon(enemyTowerStatusIcons, 1, gameManager.EnemyFortress, redTowerStatusSprite);
                UpdateTowerStatusIcon(enemyTowerStatusIcons, 2, gameManager.EnemyRightTower, redTowerStatusSprite);
            }
        }

        private void UpdateTowerStatusIcon(Image[] icons, int idx, Tower t, Sprite aliveSprite)
        {
            if (icons == null || idx >= icons.Length || icons[idx] == null || t == null || t.Health == null)
                return;

            bool alive = t.Health.IsAlive;
            icons[idx].sprite = alive ? aliveSprite : (ruinedTowerStatusSprite != null ? ruinedTowerStatusSprite : aliveSprite);
            icons[idx].color = alive ? Color.white : new Color(0.55f, 0.56f, 0.62f, 0.85f);
        }

        private void HandleTerritoryUnlocked(Team attacker, Lane lane)
        {
            bool aimingUnits = selectedSlot >= 0 && gameManager.PlayerDeck != null &&
                               gameManager.PlayerDeck.GetHandCard(selectedSlot)?.cardKind == CardKind.Unit;
            RefreshTerritoryVisuals(aimingUnits);

            GameObject unlockedVisual = attacker == Team.Player
                ? (lane == Lane.Left ? playerCapturedLeftVisual : playerCapturedRightVisual)
                : (lane == Lane.Left ? enemyCapturedLeftVisual : enemyCapturedRightVisual);
            if (unlockedVisual != null)
                StartCoroutine(AnimateTerritoryPulse(unlockedVisual));

            if (attacker == Team.Player)
                ShowToast(lane == Lane.Left ? "LEFT TERRITORY UNLOCKED!" : "RIGHT TERRITORY UNLOCKED!");
            else
                ShowToast(lane == Lane.Left ? "LEFT FLANK BREACHED!" : "RIGHT FLANK BREACHED!");
        }

        private void HandleFortressActivated(Team team)
        {
            ShowToast(team == Team.Player ? "YOUR KING FORTRESS ACTIVATED!" : "ENEMY KING FORTRESS ACTIVATED!");
        }

        private void HandleEnergySpent(int _)
        {
            if (energyValueText != null && energyValueText.transform.parent != null)
                StartCoroutine(AnimatePopScale(energyValueText.transform.parent, 1.24f, 0.16f));
        }

        private IEnumerator AnimateTerritoryPulse(GameObject overlay)
        {
            if (overlay == null) yield break;
            SpriteRenderer sr = overlay.GetComponent<SpriteRenderer>();
            Color baseCol = sr != null ? sr.color : Color.white;
            Vector3 baseScale = overlay.transform.localScale;
            float elapsed = 0f;
            const float dur = 0.65f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float pulse = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                overlay.transform.localScale = baseScale * (1f + 0.08f * Mathf.Abs(pulse));
                if (sr != null)
                    sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, Mathf.Clamp01(baseCol.a + 0.35f * (1f - t)));
                yield return null;
            }
            overlay.transform.localScale = baseScale;
            if (sr != null) sr.color = baseCol;
        }

        private void RefreshTerritoryVisuals(bool aimingUnits)
        {
            if (gameManager == null)
                return;

            bool pLeftOpen = gameManager.IsLanePocketUnlocked(Team.Player, Lane.Left);
            bool pRightOpen = gameManager.IsLanePocketUnlocked(Team.Player, Lane.Right);
            bool eLeftOpen = gameManager.IsLanePocketUnlocked(Team.Enemy, Lane.Left);
            bool eRightOpen = gameManager.IsLanePocketUnlocked(Team.Enemy, Lane.Right);

            SetActiveSafe(playerSpawnZoneOverlay, aimingUnits);
            SetActiveSafe(playerUnlockedLeftAimOverlay, aimingUnits && pLeftOpen);
            SetActiveSafe(playerUnlockedRightAimOverlay, aimingUnits && pRightOpen);
            SetActiveSafe(enemyLockedLeftAimOverlay, aimingUnits && !pLeftOpen);
            SetActiveSafe(enemyLockedRightAimOverlay, aimingUnits && !pRightOpen);

            SetActiveSafe(playerCapturedLeftVisual, pLeftOpen);
            SetActiveSafe(playerCapturedRightVisual, pRightOpen);
            SetActiveSafe(enemyCapturedLeftVisual, eLeftOpen);
            SetActiveSafe(enemyCapturedRightVisual, eRightOpen);
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }

        private void HandleDoubleEnergyStarted()
        {
            UpdateEnergyMultiplierBadge(2);
        }

        private void HandleEnergyMultiplierChanged(int multiplier)
        {
            UpdateEnergyMultiplierBadge(multiplier);
            if (multiplier == 2)
                ShowToast("2x ELIXIR!");
            else if (multiplier >= 3)
                ShowToast("3x ELIXIR! FINAL MINUTE!");
        }

        private void UpdateEnergyMultiplierBadge(int multiplier)
        {
            if (doubleEnergyBadge == null)
                return;

            doubleEnergyBadge.SetActive(multiplier >= 2);
            if (energyMultiplierBadgeText != null)
            {
                energyMultiplierBadgeText.text = multiplier >= 3 ? "3x" : "2x";
                energyMultiplierBadgeText.color = multiplier >= 3
                    ? new Color(1f, 0.94f, 0.42f)
                    : Color.white;
            }
            if (energyMultiplierBadgeBg != null)
            {
                energyMultiplierBadgeBg.color = multiplier >= 3
                    ? new Color(1f, 0.58f, 0.88f, 1f)
                    : Color.white;
            }
            if (multiplier >= 2)
                StartCoroutine(AnimatePopScale(doubleEnergyBadge.transform, 1.38f, 0.22f));
        }

        private void HandleOvertimeStarted()
        {
            lastCountdownSecond = -1;
            if (timerModeLabel != null)
                timerModeLabel.text = "OVERTIME";
            if (overtimeVignette != null)
                overtimeVignette.gameObject.SetActive(true);
            UpdateEnergyMultiplierBadge(gameManager != null ? gameManager.EnergyMultiplier : 2);
            ShowToast("OVERTIME! SUDDEN DEATH!");
        }

        private void HandleMatchEnded(MatchResult result, string reason)
        {
            SetPaused(false);
            ClearSelection();
            if (resultPanel == null)
                return;

            resultPanel.SetActive(true);
            if (resultTitleText != null)
            {
                resultTitleText.text = result switch
                {
                    MatchResult.Victory => "Victory",
                    MatchResult.Defeat => "Defeat",
                    _ => "Draw"
                };

                resultTitleText.color = result switch
                {
                    MatchResult.Victory => new Color(0.35f, 0.95f, 0.55f),
                    MatchResult.Defeat => new Color(1f, 0.35f, 0.35f),
                    _ => new Color(1f, 0.85f, 0.35f)
                };
            }

            if (resultReasonText != null)
                resultReasonText.text = reason;

            if (resultStatsText != null && gameManager != null)
            {
                int pTowers = gameManager.GetCrowns(Team.Player);
                int eTowers = gameManager.GetCrowns(Team.Enemy);
                int elapsed = Mathf.RoundToInt(gameManager.MatchElapsedSeconds);
                int mins = elapsed / 60;
                int secs = elapsed % 60;
                int dmg = Mathf.RoundToInt(gameManager.PlayerDamageDealt);
                resultStatsText.text =
                    $"Towers: {pTowers} - {eTowers}   |   AI: {gameManager.CurrentDifficulty}\n" +
                    $"Units: {gameManager.PlayerUnitsDeployed}   |   Damage: {dmg}   |   Time: {mins:00}:{secs:00}";
            }

            int pCrowns = gameManager != null ? gameManager.GetCrowns(Team.Player) : 0;
            for (int i = 0; i < resultCrownImages.Length; i++)
            {
                if (resultCrownImages[i] == null) continue;
                resultCrownImages[i].sprite = darkCrownSprite;
                resultCrownImages[i].color = new Color(0.75f, 0.78f, 0.86f, 0.7f);
            }

            Transform box = resultPanel.transform.Find("ResultBox");
            if (box != null)
                StartCoroutine(AnimatePopScale(box, 0.78f, 0.22f));
            StartCoroutine(StaggeredCrownPop(pCrowns));
        }

        private IEnumerator AnimatePopScale(Transform target, float startScale, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float overshoot = Mathf.Sin(t * Mathf.PI) * 0.06f;
                target.localScale = Vector3.one * (Mathf.Lerp(startScale, 1f, t) + overshoot);
                yield return null;
            }
            target.localScale = Vector3.one;
        }

        private IEnumerator StaggeredCrownPop(int earnedCrowns)
        {
            for (int i = 0; i < resultCrownImages.Length && i < earnedCrowns; i++)
            {
                yield return new WaitForSecondsRealtime(0.22f);
                if (resultCrownImages[i] == null) continue;
                resultCrownImages[i].sprite = goldCrownSprite;
                resultCrownImages[i].color = Color.white;
                StartCoroutine(AnimatePopScale(resultCrownImages[i].transform, 1.45f, 0.22f));
            }
        }

        private void ShowToast(string message)
        {
            if (toastText == null)
                return;

            toastText.text = message;
            if (toastBanner != null)
            {
                toastBanner.SetActive(true);
                StartCoroutine(AnimatePopScale(toastBanner.transform, 0.82f, 0.16f));
            }
            else
            {
                toastText.gameObject.SetActive(true);
            }
            toastTimer = 1.85f;
        }

        private void UpdateToastTimer()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f)
                {
                    if (toastBanner != null) toastBanner.SetActive(false);
                    else if (toastText != null) toastText.gameObject.SetActive(false);
                }
            }
        }

        public void WireUI(
            TMP_Text timer, GameObject doubleBadge, TMP_Text playerHp, TMP_Text enemyHp, TMP_Text toast,
            Image energyFill, TMP_Text energyVal, CardSlotUI[] slots, Image nextIcon, TMP_Text nextCost,
            GameObject resPanel, TMP_Text resTitle, TMP_Text resReason, Button restartBtn,
            GameObject spawnOverlay, SpriteRenderer previewRing,
            Image[] resCrowns = null, Sprite goldCrown = null, Sprite darkCrown = null,
            TMP_Text crownsText = null, Image[] segFills = null,
            GameObject toastBannerObj = null,
            Button pauseBtn = null, Button muteBtn = null, Image muteImg = null,
            Sprite audioOn = null, Sprite audioOff = null,
            GameObject pausePanelObj = null, Button resumeBtn = null, Button pauseRestartBtn = null,
            TMP_Text timerModeLbl = null, Image otVignette = null,
            Image[] pTowerIcons = null, Image[] eTowerIcons = null,
            Sprite blueTowerSpr = null, Sprite redTowerSpr = null, Sprite ruinsTowerSpr = null,
            GameObject pUnlockL = null, GameObject pUnlockR = null,
            GameObject eLockL = null, GameObject eLockR = null,
            GameObject pCapL = null, GameObject pCapR = null,
            GameObject eCapL = null, GameObject eCapR = null,
            Slider musicSlider = null, Slider sfxSlider = null,
            TMP_Text resStats = null, GameObject startPanel = null, Button startBtn = null,
            Button easyBtn = null, Button normalBtn = null, Button hardBtn = null, TMP_Text oppName = null,
            Button royalBtn = null, Button frozenBtn = null)
        {
            timerText = timer;
            timerModeLabel = timerModeLbl;
            overtimeVignette = otVignette;
            doubleEnergyBadge = doubleBadge;
            playerHpSummaryText = playerHp;
            enemyHpSummaryText = enemyHp;
            toastText = toast;
            toastBanner = toastBannerObj;
            energyFillImage = energyFill;
            if (segFills != null) energySegmentFills = segFills;
            energyValueText = energyVal;
            cardSlots = slots;
            nextCardIcon = nextIcon;
            nextCardCostText = nextCost;
            resultPanel = resPanel;
            resultTitleText = resTitle;
            resultReasonText = resReason;
            restartButton = restartBtn;
            playerSpawnZoneOverlay = spawnOverlay;
            cursorPreviewRing = previewRing;
            if (resCrowns != null) resultCrownImages = resCrowns;
            goldCrownSprite = goldCrown;
            darkCrownSprite = darkCrown;
            crownsBadgeText = crownsText;
            pauseButton = pauseBtn;
            muteButton = muteBtn;
            muteIconImage = muteImg;
            audioOnSprite = audioOn;
            audioOffSprite = audioOff;
            pausePanel = pausePanelObj;
            resumeButton = resumeBtn;
            pauseRestartButton = pauseRestartBtn;
            musicVolumeSlider = musicSlider;
            sfxVolumeSlider = sfxSlider;
            if (pTowerIcons != null) playerTowerStatusIcons = pTowerIcons;
            if (eTowerIcons != null) enemyTowerStatusIcons = eTowerIcons;
            blueTowerStatusSprite = blueTowerSpr;
            redTowerStatusSprite = redTowerSpr;
            ruinedTowerStatusSprite = ruinsTowerSpr;
            playerUnlockedLeftAimOverlay = pUnlockL;
            playerUnlockedRightAimOverlay = pUnlockR;
            enemyLockedLeftAimOverlay = eLockL;
            enemyLockedRightAimOverlay = eLockR;
            playerCapturedLeftVisual = pCapL;
            playerCapturedRightVisual = pCapR;
            enemyCapturedLeftVisual = eCapL;
            enemyCapturedRightVisual = eCapR;
            resultStatsText = resStats;
            startMenuPanel = startPanel;
            startBattleButton = startBtn;
            easyDiffButton = easyBtn;
            normalDiffButton = normalBtn;
            hardDiffButton = hardBtn;
            royalArenaButton = royalBtn;
            frozenArenaButton = frozenBtn;
            opponentNameText = oppName;
        }
    }
}
