using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BocaDelValle
{
    /// <summary>
    /// Toda la interfaz uGUI: menú principal, HUD (día, tiempo, monedas/cuota, puntos, aspiradora,
    /// avisos), tienda, resumen del día, derrota, victoria, pausa y controles táctiles.
    /// El Canvas usa CanvasScaler (1920x1080, match 0.5) y SafeArea para adaptarse a cualquier pantalla.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager I { get; private set; }

        [Header("Paneles")]
        public GameObject menuPanel;
        public GameObject hudPanel;
        public GameObject shopPanel;
        public GameObject summaryPanel;
        public GameObject gameOverPanel;
        public GameObject victoryPanel;
        public GameObject pausePanel;
        public GameObject touchPanel;
        public GameObject relocatePanel;

        [Header("Menú")]
        public Button demoButton;
        public Button normalButton;
        public Button quitButton;
        public Text recordText;

        [Header("HUD")]
        public Text dayText;
        public Text phaseText;
        public Image timeFill;
        public Text coinsText;
        public Image quotaFill;
        public Text pointsText;
        public Text vacuumText;
        public Text promptText;
        public Text messageText;
        public Text[] toastTexts = new Text[0];
        public GameObject crosshair;
        public Image clockFace;
        public Image clockFill;
        public RectTransform clockHand;
        public Text clockText;

        [Header("Tienda")]
        public RectTransform shopContent;
        public ShopRow rowTemplate;
        public Text shopBalanceText;
        public Button closeShopButton;
        public ScrollRect shopScroll;

        [Header("Resumen / fin")]
        public Text summaryTitle;
        public Text summaryBody;
        public Button summaryContinue;
        public Button summaryRelocate;
        public Text gameOverBody;
        public Button gameOverRetry;
        public Button gameOverMenu;
        public Text victoryBody;
        public Button victoryContinue;
        public Button victoryMenu;
        public Button pauseResume;
        public Button pauseRestart;
        public Button pauseHome;
        public Button pauseMenu;
        public Button touchPauseButton;
        public GameObject[] touchActionButtons = new GameObject[0];

        [Header("Ajustes")]
        public GameObject settingsPanel;
        public Button menuSettingsButton;
        public Button pauseSettingsButton;
        public Button settingsVacuumButton;
        public Button settingsHandsButton;
        public Button settingsBack;
        public Button settingsMusicToggle;
        public Button settingsSfxToggle;
        public Slider settingsMusicSlider;
        public Slider settingsSfxSlider;
        public Text settingsMusicValue;
        public Text settingsSfxValue;
        float lastSfxPreview;

        [Header("Mudanza")]
        public Text relocateStatus;
        public Button relocateConfirm;
        public Button relocateCancel;
        public Button relocateRotLeft;
        public Button relocateRotRight;

        [Header("Referencias")]
        public Interactor interactor;
        public Vacuum vacuum;
        public PlayerHands hands;

        readonly List<ShopRow> rows = new List<ShopRow>();
        readonly List<(string text, Color color, float time)> toasts = new List<(string, Color, float)>();
        float messageTime = -10f;
        bool paused;
        bool forceTouch;
        Image doomBlackout;
        Text doomText;
        MeltingTextEffect doomMelting;
        GameObject introPanel;
        Button introStartButton;
        GameObject controlsPanel;
        Text controlsBody;
        Button controlsKeyboardBtn, controlsGamepadBtn, controlsPhoneBtn, controlsBackBtn;
        GameObject controlsReturnPanel;
        Button controlsReturnButton;
        Button menuControlsButton, pauseControlsButton;

        public bool ControlsOpen => controlsPanel != null && controlsPanel.activeSelf;
        public bool IntroOpen => introPanel != null && introPanel.activeSelf;

        void Awake()
        {
            I = this;
            demoButton.onClick.AddListener(() => StartMode(GameManager.I.demoMode));
            normalButton.onClick.AddListener(() => StartMode(GameManager.I.normalMode));
            quitButton.onClick.AddListener(Application.Quit);
            closeShopButton.onClick.AddListener(CloseShop);
            summaryContinue.onClick.AddListener(() => GameManager.I.ContinueAfterSummary(false));
            if (summaryRelocate != null) summaryRelocate.onClick.AddListener(() => { AudioManager.Play(Sfx.Click); GameManager.I.ContinueAfterSummary(true); });
            if (relocateConfirm != null) relocateConfirm.onClick.AddListener(() => HouseMover.I?.Confirm());
            if (relocateCancel != null) relocateCancel.onClick.AddListener(() => HouseMover.I?.Cancel());
            if (relocateRotLeft != null) relocateRotLeft.onClick.AddListener(() => HouseMover.I?.Rotate(-1));
            if (relocateRotRight != null) relocateRotRight.onClick.AddListener(() => HouseMover.I?.Rotate(1));
            gameOverRetry.onClick.AddListener(() => GameManager.I.RestartSameMode());
            gameOverMenu.onClick.AddListener(() => GameManager.I.GoToMenu());
            victoryContinue.onClick.AddListener(() => GameManager.I.RestartSameMode());
            victoryMenu.onClick.AddListener(() => GameManager.I.GoToMenu());
            pauseResume.onClick.AddListener(TogglePause);
            pauseRestart.onClick.AddListener(() => GameManager.I.RestartSameMode());
            if (pauseHome != null) pauseHome.onClick.AddListener(() => { TogglePause(); GameManager.I.RescuePlayer(); });
            pauseMenu.onClick.AddListener(() => GameManager.I.GoToMenu());
            if (touchPauseButton != null) touchPauseButton.onClick.AddListener(TogglePause);
            if (menuSettingsButton != null) menuSettingsButton.onClick.AddListener(() => OpenSettings(menuPanel, menuSettingsButton));
            if (pauseSettingsButton != null) pauseSettingsButton.onClick.AddListener(() => OpenSettings(pausePanel, pauseSettingsButton));
            if (settingsVacuumButton != null) settingsVacuumButton.onClick.AddListener(() =>
            {
                GameSettings.VacuumFruitOnly = !GameSettings.VacuumFruitOnly;
                AudioManager.Play(Sfx.Click);
                RefreshSettingsLabels();
            });
            if (settingsHandsButton != null) settingsHandsButton.onClick.AddListener(() =>
            {
                GameSettings.HandsFruitOnly = !GameSettings.HandsFruitOnly;
                AudioManager.Play(Sfx.Click);
                RefreshSettingsLabels();
            });
            if (settingsBack != null) settingsBack.onClick.AddListener(CloseSettings);
            if (settingsMusicToggle != null) settingsMusicToggle.onClick.AddListener(() =>
            {
                GameSettings.MusicOn = !GameSettings.MusicOn;
                AudioManager.Play(Sfx.Click);
                RefreshSettingsLabels();
            });
            if (settingsSfxToggle != null) settingsSfxToggle.onClick.AddListener(() =>
            {
                GameSettings.SfxOn = !GameSettings.SfxOn;
                AudioManager.Play(Sfx.Click); // si se acaban de encender, se escucha la confirmación
                RefreshSettingsLabels();
            });
            if (settingsMusicSlider != null) settingsMusicSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.MusicVolume = v;
                if (v > 0.001f && !GameSettings.MusicOn) GameSettings.MusicOn = true; // subir el volumen la vuelve a encender
                RefreshSettingsLabels();
            });
            if (settingsSfxSlider != null) settingsSfxSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.SfxVolume = v;
                if (v > 0.001f && !GameSettings.SfxOn) GameSettings.SfxOn = true;
                RefreshSettingsLabels();
                // Muestra de cómo suena con el volumen nuevo (sin saturar al arrastrar)
                if (Time.unscaledTime - lastSfxPreview > 0.12f)
                {
                    lastSfxPreview = Time.unscaledTime;
                    AudioManager.Play(Sfx.Coin);
                }
            });
            rowTemplate.gameObject.SetActive(false);
            forceTouch = Application.isMobilePlatform;
        }

        void Start()
        {
            var gm = GameManager.I;
            gm.PhaseChanged += OnPhase;
            gm.Changed += Refresh;
            gm.Message += ShowMessage;
            gm.Toast += (t, c) => toasts.Add((t, c, Time.unscaledTime));
            gm.NightDoomStarted += OnNightDoomStarted;
            gm.IntroOpened += OpenIntro;
            CreateNightDoomUI();
            CreateIntroUI();
            CreateControlsUI();
            foreach (var def in gm.catalog.upgrades)
            {
                var row = Instantiate(rowTemplate, shopContent);
                row.gameObject.SetActive(true);
                row.Bind(def);
                rows.Add(row);
            }
            OnPhase(gm.Phase);
            Refresh();
            if (gm.IntroOpen) OpenIntro();
        }

        void CreateNightDoomUI()
        {
            Transform parent = gameOverPanel != null ? gameOverPanel.transform.parent : transform;
            int insertIdx = gameOverPanel != null ? gameOverPanel.transform.GetSiblingIndex() : parent.childCount;

            // Velo negro de pantalla completa (queda debajo del panel de Derrota, pero encima del HUD y del 3D)
            var bgGo = new GameObject("ApagonNocturno", typeof(RectTransform)) { layer = 5 };
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.SetParent(parent, false);
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(-200f, -200f);
            bgRt.offsetMax = new Vector2(200f, 200f);
            bgRt.SetSiblingIndex(insertIdx);
            doomBlackout = bgGo.AddComponent<Image>();
            doomBlackout.color = new Color(0f, 0f, 0f, 0f);
            doomBlackout.raycastTarget = false;
            bgGo.SetActive(false);

            // Letras rojas derritiéndose en el medio arriba de la pantalla
            var txtGo = new GameObject("TextoDerrotaNocturna", typeof(RectTransform)) { layer = 5 };
            var txtRt = (RectTransform)txtGo.transform;
            txtRt.SetParent(parent, false);
            txtRt.anchorMin = new Vector2(0.5f, 1f);
            txtRt.anchorMax = new Vector2(0.5f, 1f);
            txtRt.pivot = new Vector2(0.5f, 1f);
            txtRt.anchoredPosition = new Vector2(0f, -185f);
            txtRt.sizeDelta = new Vector2(1420f, 180f);
            txtRt.SetSiblingIndex(insertIdx + 1);
            doomText = txtGo.AddComponent<Text>();
            doomText.font = messageText != null && messageText.font != null
                ? messageText.font
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            doomText.fontSize = 52;
            doomText.fontStyle = FontStyle.Bold;
            doomText.alignment = TextAnchor.UpperCenter;
            doomText.horizontalOverflow = HorizontalWrapMode.Wrap;
            doomText.verticalOverflow = VerticalWrapMode.Overflow;
            doomText.color = new Color(1f, 0.12f, 0.1f, 1f);
            doomText.raycastTarget = false;
            var sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.15f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(3f, -4f);
            doomMelting = txtGo.AddComponent<MeltingTextEffect>();
            txtGo.SetActive(false);
        }

        void OnNightDoomStarted(string message, float duration)
        {
            if (messageText != null) messageText.text = "";
            if (shopPanel != null && shopPanel.activeSelf)
            {
                shopPanel.SetActive(false);
                GameManager.I.UIBlocking = false;
            }
            if (doomText != null && doomMelting != null)
            {
                doomText.text = message;
                doomMelting.Play(duration);
            }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            Time.timeScale = 1f;
        }

        void StartMode(ModeConfig mode)
        {
            AudioManager.Play(Sfx.Click);
            GameManager.I.StartGame(mode);
        }

        // ------------------------------------------------------------------ fases

        void OnPhase(GamePhase p)
        {
            var gm = GameManager.I;
            menuPanel.SetActive(p == GamePhase.Menu);
            hudPanel.SetActive(p == GamePhase.Day || p == GamePhase.Night || p == GamePhase.Summary);
            if (p != GamePhase.Day && p != GamePhase.Night) messageText.text = "";
            summaryPanel.SetActive(p == GamePhase.Summary);
            gameOverPanel.SetActive(p == GamePhase.GameOver);
            victoryPanel.SetActive(p == GamePhase.Victory);
            if (relocatePanel != null) relocatePanel.SetActive(p == GamePhase.Relocate);
            if (p != GamePhase.Day && p != GamePhase.Night) { shopPanel.SetActive(false); gm.UIBlocking = false; }
            if (p == GamePhase.Menu || p == GamePhase.Day)
            {
                if (doomMelting != null) doomMelting.StopAndHide();
                if (doomBlackout != null) doomBlackout.gameObject.SetActive(false);
            }

            switch (p)
            {
                case GamePhase.Menu:
                    recordText.text = $"Récord en modo Normal: {gm.RecordFor(gm.normalMode)} días";
                    Select(demoButton);
                    break;
                case GamePhase.Summary:
                    int quota = gm.CurrentQuota;
                    bool ok = gm.CanPayQuota;
                    summaryTitle.text = $"Fin del día {gm.Day}";
                    summaryBody.text =
                        $"Monedas ganadas hoy: {gm.CoinsEarnedToday}\nPuntos ganados hoy: {gm.PointsEarnedToday}\n\n" +
                        $"Tienes {gm.Coins} monedas\nCuota del agujero: {quota} monedas\n\n" +
                        (ok ? $"<color=#9f9>El agujero queda satisfecho. Te quedan {gm.Coins - quota} monedas.</color>"
                            : $"<color=#f88>No alcanza... faltan {quota - gm.Coins} monedas.</color>");
                    bool canMove = summaryRelocate != null && gm.CanRelocate && gm.DayContinuesAfterSummary;
                    if (canMove && gm.NewZoneToMoveInto) summaryBody.text += "\n\n<color=#ffd75a>¡Abriste una zona nueva! Puedes mover tu casa (y el agujero) antes de empezar el día.</color>";
                    if (summaryRelocate != null) summaryRelocate.gameObject.SetActive(canMove);
                    ((RectTransform)summaryContinue.transform).anchoredPosition = new Vector2(canMove ? -230f : 0f, -270f);
                    Select(summaryContinue);
                    break;
                case GamePhase.Relocate:
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                    break;
                case GamePhase.GameOver:
                    gameOverBody.text = $"No cumpliste la cuota del día {gm.Day} ({gm.Coins}/{gm.CurrentQuota} monedas).\n" +
                                        $"El agujero despertó con hambre y se tragó el valle entero.\n\n" +
                                        $"Días completados: {gm.Day - 1}" +
                                        (gm.Mode.Infinite ? $"   ·   Récord: {gm.Record}" : "");
                    Select(gameOverRetry);
                    break;
                case GamePhase.Victory:
                    victoryBody.text = $"Alimentaste al agujero durante {gm.Mode.daysToWin} días.\n" +
                                       "El valle está a salvo... por ahora.\n\nPrueba el modo Normal: es infinito.";
                    Select(victoryContinue);
                    break;
            }
        }

        // ------------------------------------------------------------------ actualización

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;

            if (IntroOpen)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                var gp = UnityEngine.InputSystem.Gamepad.current;
                if (GameInput.I.PausePressed ||
                    (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                    (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame)))
                    CloseIntro();
            }
            else if (ControlsOpen)
            {
                var gp = UnityEngine.InputSystem.Gamepad.current;
                if (GameInput.I.PausePressed || (gp != null && gp.buttonEast.wasPressedThisFrame)) CloseControls();
            }
            else if (SettingsOpen)
            {
                var gp = UnityEngine.InputSystem.Gamepad.current;
                if (GameInput.I.PausePressed || (gp != null && gp.buttonEast.wasPressedThisFrame)) CloseSettings();
            }
            else if (GameInput.I.PausePressed)
            {
                if (shopPanel.activeSelf) CloseShop();
                else if (gm.IsPlaying && !gm.NightDoomActive) TogglePause();
            }
            if (GameInput.I.ToggleTouchPressed) forceTouch = !forceTouch;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (shopPanel.activeSelf && pad != null && pad.buttonEast.wasPressedThisFrame) CloseShop();

            if (gm.Phase == GamePhase.Summary) phaseText.text = "Durmiendo...";
            if (gm.Mode != null && gm.IsPlaying)
            {
                bool night = gm.Phase == GamePhase.Night;
                phaseText.text = night ? (gm.CanPayQuota ? "NOCHE: ve a dormir" : "NOCHE: recoge tus monedas") : "DÍA";
                phaseText.color = night ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.9f, 0.5f);
                timeFill.fillAmount = night ? 0f : 1f - gm.DayElapsed / gm.DayDuration;
                UpdateClock(gm, night);
            }

            var cur = interactor != null ? interactor.Current : null;
            if (gm.CanControl && cur != null && (hands == null || !hands.IsHolding))
                promptText.text = (Application.isMobilePlatform || forceTouch ? "[Agarrar] " : "[X / E] ") + cur.Prompt;
            else promptText.text = "";

            if (vacuum != null && gm.HasVacuum)
                vacuumText.text = $"Aspiradora {vacuum.StoredCount}/{gm.VacuumCapacity}  ·  potencia {gm.VacuumPower}" +
                                  (GameSettings.VacuumFruitOnly ? "  ·  solo frutas" : "");
            else vacuumText.text = "";
            if (crosshair != null) crosshair.SetActive(gm.CanControl);

            float mAge = Time.unscaledTime - messageTime;
            messageText.color = new Color(1f, 1f, 1f, Mathf.Clamp01(4f - mAge));

            toasts.RemoveAll(t => Time.unscaledTime - t.time > 2.5f);
            for (int i = 0; i < toastTexts.Length; i++)
            {
                int idx = toasts.Count - 1 - i;
                if (idx >= 0)
                {
                    var t = toasts[idx];
                    toastTexts[i].text = t.text;
                    var c = t.color;
                    c.a = Mathf.Clamp01(2.5f - (Time.unscaledTime - t.time));
                    toastTexts[i].color = c;
                }
                else toastTexts[i].text = "";
            }

            if (shopPanel.activeSelf)
            {
                foreach (var r in rows) r.Refresh();
                shopBalanceText.text = $"Monedas: {gm.Coins} (puedes gastar {gm.SpendableCoins}, el resto es para la cuota de hoy: {gm.CurrentQuota})   ·   Puntos: {gm.Points}";
                KeepSelectionVisible();
            }

            bool relocating = gm.Phase == GamePhase.Relocate;
            bool showTouch = forceTouch && (gm.CanControl || relocating);
            if (touchPanel.activeSelf != showTouch) touchPanel.SetActive(showTouch);
            foreach (var b in touchActionButtons)
                if (b != null && b.activeSelf == relocating) b.SetActive(!relocating);

            if (relocating && relocateStatus != null && HouseMover.I != null)
            {
                string problem = HouseMover.I.Problem;
                relocateStatus.text = problem == null ? "Buen lugar: confirma para mudarte" : problem;
                relocateStatus.color = problem == null ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.5f, 0.45f);
            }

            if (doomBlackout != null)
            {
                bool showBlack = gm.Blackout01 > 0.001f;
                if (doomBlackout.gameObject.activeSelf != showBlack) doomBlackout.gameObject.SetActive(showBlack);
                if (showBlack) doomBlackout.color = new Color(0f, 0f, 0f, gm.Blackout01);
                if (gm.NightDoomActive && gm.Blackout01 >= 0.85f && hudPanel.activeSelf) hudPanel.SetActive(false);
            }

            bool needCursor = !gm.CanControl || Application.isMobilePlatform || forceTouch;
            Cursor.lockState = needCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = needCursor;
        }

        /// <summary>Reloj del día: una vuelta completa desde las 12 hasta las 12 (fin del día).</summary>
        void UpdateClock(GameManager gm, bool night)
        {
            float t = night ? 1f : Mathf.Clamp01(gm.DayElapsed / gm.DayDuration);
            if (clockFill != null) clockFill.fillAmount = night ? 0f : t; // de noche se ve la esfera azul
            if (clockHand != null) clockHand.localRotation = Quaternion.Euler(0f, 0f, -360f * t);
            if (clockFace != null) clockFace.color = night ? new Color(0.25f, 0.3f, 0.5f) : new Color(0.96f, 0.93f, 0.82f);
            if (clockText != null)
            {
                if (night)
                {
                    clockText.text = "Noche";
                    clockText.color = new Color(0.6f, 0.7f, 1f);
                }
                else
                {
                    float left = Mathf.Max(0f, gm.DayDuration - gm.DayElapsed);
                    clockText.text = $"{Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
                    // Último minuto en ámbar, últimos 30 s en rojo
                    clockText.color = left < 30f ? new Color(1f, 0.45f, 0.35f) : left < 60f ? new Color(1f, 0.8f, 0.4f) : new Color(0.96f, 0.93f, 0.85f);
                }
            }
        }

        void Refresh()
        {
            var gm = GameManager.I;
            if (gm.Mode == null) return;
            dayText.text = gm.Mode.Infinite ? $"Día {gm.Day}   (récord {gm.Record})" : $"Día {gm.Day} de {gm.Mode.daysToWin}";
            int quota = gm.CurrentQuota;
            coinsText.text = $"Monedas {gm.Coins} / cuota {quota}";
            quotaFill.fillAmount = quota > 0 ? Mathf.Clamp01(gm.Coins / (float)quota) : 1f;
            quotaFill.color = gm.Coins >= quota ? new Color(0.45f, 0.85f, 0.35f) : new Color(0.95f, 0.6f, 0.2f);
            pointsText.text = $"Puntos {gm.Points}";
        }

        void ShowMessage(string msg)
        {
            messageText.text = msg;
            messageTime = Time.unscaledTime;
        }

        // ------------------------------------------------------------------ tienda y pausa

        public void OpenShop()
        {
            if (!GameManager.I.IsPlaying) return;
            shopPanel.SetActive(true);
            GameManager.I.UIBlocking = true;
            foreach (var r in rows) r.Refresh();
            if (shopScroll != null) shopScroll.verticalNormalizedPosition = 1f;
            Select(rows.Count > 0 ? rows[0].buyButton : closeShopButton);
            AudioManager.Play(Sfx.Click);
        }

        public void CloseShop()
        {
            shopPanel.SetActive(false);
            GameManager.I.UIBlocking = paused;
            AudioManager.Play(Sfx.Click);
        }

        public void TogglePause()
        {
            paused = !paused;
            pausePanel.SetActive(paused);
            Time.timeScale = paused ? 0f : 1f;
            GameManager.I.UIBlocking = paused || shopPanel.activeSelf;
            if (paused) Select(pauseResume);
        }

        // ------------------------------------------------------------------ ajustes

        GameObject settingsReturnPanel;
        Button settingsReturnButton;

        public bool SettingsOpen => settingsPanel != null && settingsPanel.activeSelf;

        void OpenSettings(GameObject from, Button fromButton)
        {
            if (settingsPanel == null) return;
            settingsReturnPanel = from;
            settingsReturnButton = fromButton;
            if (from != null) from.SetActive(false);
            settingsPanel.SetActive(true);
            RefreshSettingsLabels();
            AudioManager.Play(Sfx.Click);
            Select(settingsVacuumButton);
        }

        void CloseSettings()
        {
            if (!SettingsOpen) return;
            settingsPanel.SetActive(false);
            GameSettings.Flush(); // guarda los volúmenes en disco
            // Vuelve al panel de origen solo si todavía corresponde (menú en fase Menú, pausa si sigue en pausa)
            if (settingsReturnPanel != null)
            {
                bool stillValid = settingsReturnPanel == menuPanel ? GameManager.I.Phase == GamePhase.Menu : paused;
                if (stillValid) settingsReturnPanel.SetActive(true);
            }
            AudioManager.Play(Sfx.Click);
            Select(settingsReturnButton);
        }

        void RefreshSettingsLabels()
        {
            if (settingsVacuumButton != null)
                settingsVacuumButton.GetComponentInChildren<Text>().text = GameSettings.VacuumFruitOnly ? "Aspiradora: solo frutas" : "Aspiradora: atrae todo";
            if (settingsHandsButton != null)
                settingsHandsButton.GetComponentInChildren<Text>().text = GameSettings.HandsFruitOnly ? "Mano: solo frutas" : "Mano: agarra todo";
            SoundRow(settingsMusicToggle, settingsMusicSlider, settingsMusicValue, "Música", GameSettings.MusicOn, GameSettings.MusicVolume);
            SoundRow(settingsSfxToggle, settingsSfxSlider, settingsSfxValue, "Efectos", GameSettings.SfxOn, GameSettings.SfxVolume);
        }

        static void SoundRow(Button toggle, Slider slider, Text value, string label, bool on, float volume)
        {
            if (toggle != null) toggle.GetComponentInChildren<Text>().text = $"{label}: {(on ? "sí" : "no")}";
            if (slider != null) slider.SetValueWithoutNotify(volume);
            if (value != null)
            {
                value.text = on ? $"{Mathf.RoundToInt(volume * 100f)}%" : "apagado";
                value.color = on ? new Color(0.96f, 0.93f, 0.85f) : new Color(0.6f, 0.6f, 0.6f);
            }
        }

        void Select(Selectable s)
        {
            if (EventSystem.current == null || s == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        // ------------------------------------------------------------------ instrucciones iniciales y controles

        Font UiFont => messageText != null && messageText.font != null
            ? messageText.font
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Sprite RoundSprite
        {
            get
            {
                if (menuSettingsButton != null)
                {
                    var img = menuSettingsButton.GetComponent<Image>();
                    if (img != null && img.sprite != null) return img.sprite;
                }
                return null;
            }
        }

        Button MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, int fontSize = 34)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = RoundSprite;
            if (img.sprite != null) img.type = Image.Type.Sliced;
            img.color = Color.white;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = new Color(0.22f, 0.33f, 0.2f);
            cb.highlightedColor = new Color(0.4f, 0.6f, 0.3f);
            cb.selectedColor = new Color(0.5f, 0.72f, 0.32f);
            cb.pressedColor = new Color(0.15f, 0.25f, 0.12f);
            btn.colors = cb;

            var txtGo = new GameObject("Texto", typeof(RectTransform)) { layer = 5 };
            var txtRt = (RectTransform)txtGo.transform;
            txtRt.SetParent(rt, false);
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero; txtRt.offsetMax = Vector2.zero;
            var t = txtGo.AddComponent<Text>();
            t.font = UiFont;
            t.text = label;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.96f, 0.93f, 0.85f);
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var o = txtGo.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.75f);
            o.effectDistance = new Vector2(2, -2);
            return btn;
        }

        Text MakeLabel(Transform parent, string name, string text, int size, Color col, TextAnchor align, Vector2 pos, Vector2 sizeDelta, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = go.AddComponent<Text>();
            t.font = UiFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.7f);
            o.effectDistance = new Vector2(2, -2);
            return t;
        }

        RectTransform MakeModalOverlay(string name, Transform parent, Vector2 panelSize, float overlayAlpha)
        {
            var ov = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var ovRt = (RectTransform)ov.transform;
            ovRt.SetParent(parent, false);
            ovRt.anchorMin = Vector2.zero; ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero; ovRt.offsetMax = Vector2.zero;
            ov.AddComponent<Image>().color = new Color(0f, 0f, 0f, overlayAlpha);

            var pGo = new GameObject("Panel", typeof(RectTransform)) { layer = 5 };
            var pRt = (RectTransform)pGo.transform;
            pRt.SetParent(ovRt, false);
            pRt.anchorMin = pRt.anchorMax = pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.anchoredPosition = Vector2.zero;
            pRt.sizeDelta = panelSize;
            var pImg = pGo.AddComponent<Image>();
            pImg.sprite = RoundSprite;
            if (pImg.sprite != null) pImg.type = Image.Type.Sliced;
            pImg.color = new Color(0.08f, 0.1f, 0.09f, 0.94f);
            return pRt;
        }

        void CreateIntroUI()
        {
            Transform safeParent = menuPanel != null ? menuPanel.transform.parent : transform;
            var panel = MakeModalOverlay("InstruccionesInicio", safeParent, new Vector2(1260f, 780f), 0.72f);
            introPanel = panel.parent.gameObject;

            MakeLabel(panel, "Titulo", "¿Cómo jugar?", 64, new Color(1f, 0.84f, 0.32f), TextAnchor.MiddleCenter, new Vector2(0f, 320f), new Vector2(1140f, 80f), true);
            MakeLabel(panel, "Cuerpo",
                "<color=#ffd652><b>1. Alimenta al agujero con frutas</b></color>\n" +
                "Lleva bayas, manzanas o calabazas al agujero para que escupa <color=#ffd652>monedas</color> y cumple la cuota diaria antes de que caiga la noche.\n\n" +
                "<color=#8cd8ff><b>2. Dale objetos para ganar puntos y mejorar</b></color>\n" +
                "Tira piedras, hongos, cajas, barriles o árboles al agujero para ganar <color=#8cd8ff>puntos</color>. Con ellos mejora el agujero, consigue la aspiradora o derrumba muros en la <color=#9ff09f>mesa de mejoras</color> dentro de la casa.\n\n" +
                "<color=#9ff09f><b>3. Duerme para avanzar de día</b></color>\n" +
                "Al cumplir la cuota, vuelve a la <color=#9ff09f>cama</color> de la casa para dormir. Si cae la noche sin poder cumplir la cuota... enfrentarás las consecuencias.\n\n" +
                "<color=#c8c8be><i>Cerca del agujero hay un letrero con los controles. También puedes verlos en Menú → Controles.</i></color>",
                29, new Color(0.96f, 0.93f, 0.85f), TextAnchor.UpperLeft, new Vector2(0f, 15f), new Vector2(1140f, 500f));

            introStartButton = MakeButton(panel, "BtnEmpezar", "¡Entendido, empezar!", new Vector2(0f, -315f), new Vector2(480f, 88f), 36);
            introStartButton.onClick.AddListener(CloseIntro);
            introPanel.SetActive(false);
        }

        void OpenIntro()
        {
            if (introPanel == null) return;
            if (messageText != null) messageText.text = "";
            introPanel.SetActive(true);
            Select(introStartButton);
        }

        void CloseIntro()
        {
            if (introPanel != null) introPanel.SetActive(false);
            if (GameManager.I != null) GameManager.I.CloseIntro();
        }

        void CreateControlsUI()
        {
            // Agregar botón "Controles" junto a "Ajustes" en el menú principal y en pausa
            if (menuPanel != null && menuSettingsButton != null)
            {
                var sRt = (RectTransform)menuSettingsButton.transform;
                sRt.anchoredPosition = new Vector2(-145f, sRt.anchoredPosition.y);
                sRt.sizeDelta = new Vector2(270f, sRt.sizeDelta.y);
                menuControlsButton = MakeButton(menuPanel.transform, "BtnControles", "Controles", new Vector2(145f, sRt.anchoredPosition.y), new Vector2(270f, sRt.sizeDelta.y), 36);
                menuControlsButton.onClick.AddListener(() => OpenControls(menuPanel, menuControlsButton));
            }
            if (pausePanel != null && pauseSettingsButton != null)
            {
                var pRt = (RectTransform)pauseSettingsButton.transform;
                pRt.anchoredPosition = new Vector2(-124f, pRt.anchoredPosition.y);
                pRt.sizeDelta = new Vector2(232f, pRt.sizeDelta.y);
                pauseControlsButton = MakeButton(pausePanel.transform, "BtnControles", "Controles", new Vector2(124f, pRt.anchoredPosition.y), new Vector2(232f, pRt.sizeDelta.y), 36);
                pauseControlsButton.onClick.AddListener(() => OpenControls(pausePanel, pauseControlsButton));
            }

            Transform safeParent = settingsPanel != null ? settingsPanel.transform.parent : transform;
            var panel = MakeModalOverlay("ControlesPanel", safeParent, new Vector2(1260f, 880f), 0.74f);
            controlsPanel = panel.parent.gameObject;

            MakeLabel(panel, "Titulo", "Controles", 64, new Color(1f, 0.84f, 0.32f), TextAnchor.MiddleCenter, new Vector2(0f, 375f), new Vector2(1100f, 80f), true);
            MakeLabel(panel, "Subtitulo", "Selecciona tu plataforma para ver qué hace cada tecla o botón:", 28, new Color(0.9f, 0.88f, 0.82f), TextAnchor.MiddleCenter, new Vector2(0f, 310f), new Vector2(1140f, 44f));

            controlsKeyboardBtn = MakeButton(panel, "BtnTeclado", "Teclado", new Vector2(-350f, 232f), new Vector2(310f, 80f), 34);
            controlsGamepadBtn = MakeButton(panel, "BtnMando", "Mando", new Vector2(0f, 232f), new Vector2(310f, 80f), 34);
            controlsPhoneBtn = MakeButton(panel, "BtnTelefono", "Teléfono", new Vector2(350f, 232f), new Vector2(310f, 80f), 34);
            controlsKeyboardBtn.onClick.AddListener(() => ShowPlatformControls(0));
            controlsGamepadBtn.onClick.AddListener(() => ShowPlatformControls(1));
            controlsPhoneBtn.onClick.AddListener(() => ShowPlatformControls(2));

            // Caja interior donde se listan los controles de la plataforma elegida
            var boxGo = new GameObject("CajaControles", typeof(RectTransform)) { layer = 5 };
            var boxRt = (RectTransform)boxGo.transform;
            boxRt.SetParent(panel, false);
            boxRt.anchorMin = boxRt.anchorMax = boxRt.pivot = new Vector2(0.5f, 0.5f);
            boxRt.anchoredPosition = new Vector2(0f, -55f);
            boxRt.sizeDelta = new Vector2(1150f, 470f);
            var boxImg = boxGo.AddComponent<Image>();
            boxImg.sprite = RoundSprite;
            if (boxImg.sprite != null) boxImg.type = Image.Type.Sliced;
            boxImg.color = new Color(0.03f, 0.04f, 0.04f, 0.72f);

            controlsBody = MakeLabel(boxRt, "TextoControles", "", 27, new Color(0.96f, 0.93f, 0.85f), TextAnchor.UpperLeft, Vector2.zero, new Vector2(1080f, 420f));

            controlsBackBtn = MakeButton(panel, "BtnVolver", "Volver  (B / Esc)", new Vector2(0f, -365f), new Vector2(460f, 82f), 36);
            controlsBackBtn.onClick.AddListener(CloseControls);
            controlsPanel.SetActive(false);
        }

        void OpenControls(GameObject from, Button fromButton)
        {
            if (controlsPanel == null) return;
            controlsReturnPanel = from;
            controlsReturnButton = fromButton;
            if (from != null) from.SetActive(false);
            controlsPanel.SetActive(true);
            SetPlatformButtonHighlight(-1);
            controlsBody.alignment = TextAnchor.MiddleCenter;
            controlsBody.text = "<color=#c8c8be>Pulsa <color=#ffd652><b>Teclado</b></color>, <color=#ffd652><b>Mando</b></color> o <color=#ffd652><b>Teléfono</b></color> arriba para ver los controles y qué hace cada botón.</color>";
            AudioManager.Play(Sfx.Click);
            Select(controlsKeyboardBtn);
        }

        void CloseControls()
        {
            if (!ControlsOpen) return;
            controlsPanel.SetActive(false);
            if (controlsReturnPanel != null)
            {
                bool stillValid = controlsReturnPanel == menuPanel ? GameManager.I.Phase == GamePhase.Menu : paused;
                if (stillValid) controlsReturnPanel.SetActive(true);
            }
            AudioManager.Play(Sfx.Click);
            Select(controlsReturnButton);
        }

        void SetPlatformButtonHighlight(int selected)
        {
            Button[] btns = { controlsKeyboardBtn, controlsGamepadBtn, controlsPhoneBtn };
            for (int i = 0; i < btns.Length; i++)
            {
                if (btns[i] == null) continue;
                var cb = btns[i].colors;
                cb.normalColor = i == selected ? new Color(0.46f, 0.66f, 0.28f) : new Color(0.22f, 0.33f, 0.2f);
                btns[i].colors = cb;
            }
        }

        void ShowPlatformControls(int platform)
        {
            AudioManager.Play(Sfx.Click);
            SetPlatformButtonHighlight(platform);
            controlsBody.alignment = TextAnchor.UpperLeft;
            switch (platform)
            {
                case 0: // Teclado y Mouse
                    controlsBody.text =
                        "<color=#ffd652><b>W A S D / Flechas</b></color>  —  Mover al personaje\n" +
                        "<color=#ffd652><b>Mouse</b></color>  —  Mover la cámara y apuntar\n" +
                        "<color=#ffd652><b>Espacio</b></color>  —  Saltar  (en mudanza: confirmar lugar)\n" +
                        "<color=#ffd652><b>E</b></color>  —  Agarrar / soltar objetos, dormir en la cama o abrir la mesa de mejoras\n" +
                        "<color=#ffd652><b>Clic izquierdo</b></color>  —  Lanzar objeto en mano o disparar con la aspiradora\n" +
                        "<color=#ffd652><b>Clic derecho (mantener)</b></color>  —  Aspirar frutas, monedas y objetos\n" +
                        "<color=#ffd652><b>Q</b></color>  —  Llamar al agujero  (en mudanza: girar casa con Q / E)\n" +
                        "<color=#ffd652><b>Esc</b></color>  —  Pausa / cerrar menús\n" +
                        "<color=#ffd652><b>F1</b></color>  —  Mostrar u ocultar controles táctiles en pantalla";
                    break;
                case 1: // Mando (Gamepad)
                    controlsBody.text =
                        "<color=#ffd652><b>Stick izquierdo</b></color>  —  Mover al personaje\n" +
                        "<color=#ffd652><b>Stick derecho</b></color>  —  Mover la cámara y apuntar\n" +
                        "<color=#ffd652><b>A (Sur)</b></color>  —  Saltar  (en mudanza: confirmar lugar)\n" +
                        "<color=#ffd652><b>X (Oeste)</b></color>  —  Agarrar / soltar objetos, dormir en la cama o abrir la mesa de mejoras\n" +
                        "<color=#ffd652><b>RB (R1)</b></color>  —  Lanzar objeto / disparar aspiradora  (mudanza: LB / RB girar)\n" +
                        "<color=#ffd652><b>RT (R2, mantener)</b></color>  —  Aspirar frutas, monedas y objetos\n" +
                        "<color=#ffd652><b>Y (Norte)</b></color>  —  Llamar al agujero para que se acerque\n" +
                        "<color=#ffd652><b>B (Este)</b></color>  —  Volver / cerrar tienda o cancelar mudanza\n" +
                        "<color=#ffd652><b>Start</b></color>  —  Pausa";
                    break;
                case 2: // Teléfono (Táctil)
                    controlsBody.text =
                        "<color=#ffd652><b>Tocar y arrastrar en el lado izquierdo</b></color>  —  Joystick: mover al personaje (o la casa en mudanza)\n" +
                        "<color=#ffd652><b>Deslizar lado derecho</b></color>  —  Mover la cámara y apuntar\n" +
                        "<color=#ffd652><b>Botón Saltar</b></color>  —  Saltar\n" +
                        "<color=#ffd652><b>Botón Agarrar</b></color>  —  Agarrar / soltar objetos, usar la cama o la mesa de mejoras\n" +
                        "<color=#ffd652><b>Botón Lanzar</b></color>  —  Lanzar objeto en mano o disparar con la aspiradora\n" +
                        "<color=#ffd652><b>Botón Aspirar (mantener)</b></color>  —  Aspirar frutas, monedas y objetos\n" +
                        "<color=#ffd652><b>Botón Llamar agujero</b></color>  —  Llamar al agujero para que se acerque\n" +
                        "<color=#ffd652><b>Botón II (arriba derecha)</b></color>  —  Pausa";
                    break;
            }
        }

        /// <summary>Con gamepad, desplaza la lista de la tienda para que la fila seleccionada se vea.</summary>
        void KeepSelectionVisible()
        {
            if (shopScroll == null || EventSystem.current == null) return;
            var sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || !sel.transform.IsChildOf(shopContent)) return;
            var row = sel.GetComponentInParent<ShopRow>();
            if (row == null) return;
            int idx = rows.IndexOf(row);
            if (idx < 0 || rows.Count <= 1) return;
            float target = 1f - idx / (float)(rows.Count - 1);
            shopScroll.verticalNormalizedPosition = Mathf.Lerp(shopScroll.verticalNormalizedPosition, target, Time.unscaledDeltaTime * 10f);
        }
    }
}
