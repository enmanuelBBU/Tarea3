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
            foreach (var def in gm.catalog.upgrades)
            {
                var row = Instantiate(rowTemplate, shopContent);
                row.gameObject.SetActive(true);
                row.Bind(def);
                rows.Add(row);
            }
            OnPhase(gm.Phase);
            Refresh();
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

            if (SettingsOpen)
            {
                var gp = UnityEngine.InputSystem.Gamepad.current;
                if (GameInput.I.PausePressed || (gp != null && gp.buttonEast.wasPressedThisFrame)) CloseSettings();
            }
            else if (GameInput.I.PausePressed)
            {
                if (shopPanel.activeSelf) CloseShop();
                else if (gm.IsPlaying) TogglePause();
            }
            if (GameInput.I.ToggleTouchPressed) forceTouch = !forceTouch;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (shopPanel.activeSelf && pad != null && pad.buttonEast.wasPressedThisFrame) CloseShop();

            if (gm.Phase == GamePhase.Summary) phaseText.text = "Durmiendo...";
            if (gm.Mode != null && gm.IsPlaying)
            {
                bool night = gm.Phase == GamePhase.Night;
                phaseText.text = night ? "NOCHE: ve a dormir" : "DÍA";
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
