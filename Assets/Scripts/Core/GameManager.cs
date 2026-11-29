using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BocaDelValle
{
    /// <summary>
    /// Estado central de la partida: modo, día, fase (día/noche/resumen), monedas, puntos y mejoras.
    /// Los demás sistemas leen sus propiedades y se suscriben a sus eventos.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        /// <summary>Modo a iniciar automáticamente después de recargar la escena (botón Reiniciar).</summary>
        public static ModeConfig PendingMode;

        public const int GoldenMultiplier = 5;

        [Header("Datos")]
        public ModeConfig demoMode;
        public ModeConfig normalMode;
        public UpgradeCatalog catalog;

        [Header("Escena")]
        public PlayerController player;
        public Transform wakePoint;

        public ModeConfig Mode { get; private set; }
        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        public int Day { get; private set; }
        public int Coins { get; private set; }
        public int Points { get; private set; }
        public float DayElapsed { get; private set; }
        /// <summary>True mientras la tienda o la pausa están abiertas (bloquea el control del personaje).</summary>
        public bool UIBlocking { get; set; }
        public int CoinsEarnedToday { get; private set; }
        public int PointsEarnedToday { get; private set; }

        readonly Dictionary<UpgradeId, int> levels = new Dictionary<UpgradeId, int>();

        public event Action Changed;
        public event Action<GamePhase> PhaseChanged;
        public event Action<string> Message;
        public event Action<string, Color> Toast;
        public event Action<UpgradeId, int> UpgradeBought;
        /// <summary>Se dispara cuando cae la noche y ni con las monedas del piso alcanza la cuota (texto, duración en s).</summary>
        public event Action<string, float> NightDoomStarted;
        /// <summary>Se dispara al comenzar una partida para mostrar las instrucciones antes de que corra el tiempo.</summary>
        public event Action IntroOpened;

        public bool IntroOpen { get; private set; }
        public bool NightDoomActive { get; private set; }
        /// <summary>Multiplicador de la luz de la linterna (1 normal -> 0 apagada durante la derrota nocturna).</summary>
        public float LanternDimMultiplier { get; private set; } = 1f;
        /// <summary>Oscurecimiento total de la escena y la pantalla (0 normal -> 1 todo negro).</summary>
        public float Blackout01 { get; private set; } = 0f;

        float nightStartedAt;
        float nextDoomCheck;
        Coroutine doomRoutine;

        // ------------------------------------------------------------------ ciclo de vida

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            SetupPhysicsLayers();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        static void SetupPhysicsLayers()
        {
            // El "tapón" del agujero solo choca con el jugador (para que no camine sobre el vacío).
            for (int l = 0; l < 32; l++)
                Physics.IgnoreLayerCollision(Layers.HoleBlocker, l, l != Layers.Player);
            // Las monedas no empujan al jugador: se recogen por distancia.
            Physics.IgnoreLayerCollision(Layers.Coin, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Coin, Layers.Coin, true);
        }

        void Start()
        {
            if (PendingMode != null)
            {
                var m = PendingMode;
                PendingMode = null;
                StartGame(m);
            }
            else
            {
                SetPhase(GamePhase.Menu);
            }
        }

        ZoneMap zones;

        void Update()
        {
            if (IntroOpen) return;
            // DEBUG temporal para pruebas (descomentar para activar): N = +500 monedas, M = +500 puntos
            if (IsPlaying)
            {
                // var kb = UnityEngine.InputSystem.Keyboard.current;
                // if (kb != null)
                // {
                //     if (kb.nKey.wasPressedThisFrame) { AddCoins(500); ShowToast("+500 monedas (debug)", new Color(1f, 0.85f, 0.3f)); }
                //     if (kb.mKey.wasPressedThisFrame) AddPoints(500, "debug");
                // }
                CheckPlayerTrapped();
            }
            if (Phase == GamePhase.Night && !NightDoomActive && Time.time >= nextDoomCheck)
            {
                nextDoomCheck = Time.time + 0.25f;
                CheckNightDoom();
            }
            if (Phase != GamePhase.Day) return;
            DayElapsed += Time.deltaTime;
            if (DayElapsed >= DayDuration)
                StartNight();
        }

        // ------------------------------------------------------------------ flujo de la partida

        /// <summary>Lleva al jugador de vuelta a la casa (botón de la pausa, o automático si quedó atrapado).</summary>
        public void RescuePlayer()
        {
            if (!IsPlaying || player == null || wakePoint == null) return;
            player.TeleportTo(wakePoint);
            Say("De vuelta en casa");
        }

        /// <summary>Red de seguridad: si el jugador cae fuera del mapa o aparece dentro de una zona cerrada, vuelve a casa.</summary>
        void CheckPlayerTrapped()
        {
            if (player == null || wakePoint == null) return;
            if (zones == null) zones = FindAnyObjectByType<ZoneMap>();
            Vector3 p = player.transform.position;
            bool fell = p.y < -10f;
            bool locked = false;
            if (zones != null)
            {
                float h = zones.mapSize * 0.5f;
                bool clearOfLine = Mathf.Abs(p.x - h) > 2f && Mathf.Abs(p.z - h) > 2f; // no justo frente a un muro
                locked = clearOfLine && !zones.IsUnlocked(zones.ZoneAt(p));
            }
            if (fell || locked) RescuePlayer();
        }

        public void StartGame(ModeConfig mode)
        {
            if (doomRoutine != null) { StopCoroutine(doomRoutine); doomRoutine = null; }
            NightDoomActive = false;
            LanternDimMultiplier = 1f;
            Blackout01 = 0f;
            Mode = mode;
            Day = 1;
            Coins = mode.startCoins;
            Points = mode.startPoints;
            levels.Clear();
            RelocationsAvailable = 0;
            if (player != null && wakePoint != null) player.TeleportTo(wakePoint);
            StartDay();
            // Pausa el tiempo al iniciar hasta que el jugador cierre las instrucciones iniciales
            IntroOpen = true;
            UIBlocking = true;
            Time.timeScale = 0f;
            IntroOpened?.Invoke();
        }

        /// <summary>Cierra las instrucciones iniciales y deja correr el tiempo del Día 1.</summary>
        public void CloseIntro()
        {
            if (!IntroOpen) return;
            IntroOpen = false;
            UIBlocking = false;
            Time.timeScale = 1f;
            AudioManager.Play(Sfx.Click);
            Say($"Día {Day}: el agujero pide {CurrentQuota} monedas antes de dormir");
            Changed?.Invoke();
        }

        void StartDay()
        {
            DayElapsed = 0f;
            CoinsEarnedToday = 0;
            PointsEarnedToday = 0;
            SetPhase(GamePhase.Day);
            Say($"Día {Day}: el agujero pide {CurrentQuota} monedas antes de dormir");
            Changed?.Invoke();
        }

        void StartNight()
        {
            DayElapsed = DayDuration;
            nightStartedAt = Time.time;
            nextDoomCheck = Time.time + 0.6f;
            SetPhase(GamePhase.Night);
            bool hopeless = !CanPayQuota && (Hole.Instance == null || !Hole.Instance.HasFallingFruit) && Coins + AvailableGroundCoins() < CurrentQuota;
            if (!hopeless)
                Say("Cae la noche. El agujero duerme: recoge tus monedas y vuelve a la cama");
            AudioManager.Play(Sfx.Night);
        }

        /// <summary>Valor total de monedas que siguen en el piso (o por salir del agujero).</summary>
        public int AvailableGroundCoins()
        {
            int sum = Hole.Instance != null ? Hole.Instance.PendingCoinValue : 0;
            foreach (var c in FindObjectsByType<Coin>())
                if (c != null && c.gameObject.activeInHierarchy) sum += c.value;
            return sum;
        }

        void CheckNightDoom()
        {
            if (Phase != GamePhase.Night || NightDoomActive || CanPayQuota) return;
            if (Hole.Instance != null && Hole.Instance.HasFallingFruit) return;
            if (Coins + AvailableGroundCoins() >= CurrentQuota) return;
            TriggerNightDoom();
        }

        public void TriggerNightDoom()
        {
            if (NightDoomActive || Phase == GamePhase.GameOver) return;
            doomRoutine = StartCoroutine(NightDoomSequence());
        }

        System.Collections.IEnumerator NightDoomSequence()
        {
            NightDoomActive = true;
            Say("");
            const float textDuration = 5f;
            const float dimStart = 1.5f;
            const float dimEnd = 8f; // 3 s extra tras irse las letras mientras muere la linterna y todo queda negro
            const float pitchBlackWait = 3f;

            NightDoomStarted?.Invoke("No cumpliste la cuota,\nahora te enfrentarás a las consecuencias", textDuration);

            float t = 0f;
            while (t < dimEnd)
            {
                t += Time.deltaTime;
                if (t > dimStart)
                {
                    float u = Mathf.Clamp01((t - dimStart) / (dimEnd - dimStart));
                    float baseDim = Mathf.Pow(1f - u, 1.25f);
                    // Parpadeos inquietantes mientras la linterna se queda sin luz
                    float flicker = 1f;
                    if (u > 0.30f && u < 0.38f) flicker = Mathf.Lerp(1f, 0.3f, Mathf.Sin((u - 0.30f) / 0.08f * Mathf.PI));
                    else if (u > 0.58f && u < 0.67f) flicker = Mathf.Lerp(1f, 0.12f, Mathf.Sin((u - 0.58f) / 0.09f * Mathf.PI));
                    else if (u > 0.78f && u < 0.88f) flicker = Mathf.Lerp(1f, 0.04f, Mathf.Sin((u - 0.78f) / 0.10f * Mathf.PI));
                    LanternDimMultiplier = u >= 0.96f ? 0f : Mathf.Clamp01(baseDim * flicker);

                    // Después de que se van las letras (t > 5 s), todo se funde gradualmente en negro total
                    float b = Mathf.InverseLerp(0.55f, 1f, u);
                    Blackout01 = Mathf.SmoothStep(0f, 1f, b);
                }
                yield return null;
            }

            LanternDimMultiplier = 0f;
            Blackout01 = 1f;
            UIBlocking = true;

            yield return new WaitForSeconds(pitchBlackWait);

            NightDoomActive = false;
            doomRoutine = null;
            SetPhase(GamePhase.GameOver);
        }

        /// <summary>La cama termina el día (o la noche) y pasa al resumen donde se cobra la cuota (solo si se cumplió).</summary>
        public void Sleep()
        {
            if (Phase != GamePhase.Day && Phase != GamePhase.Night) return;
            if (NightDoomActive) return;
            if (!CanPayQuota)
            {
                int faltan = CurrentQuota - Coins;
                Say($"No puedes dormir sin cumplir la cuota (te faltan {faltan} moneda{(faltan == 1 ? "" : "s")})");
                AudioManager.Play(Sfx.Error);
                return;
            }
            AudioManager.Play(Sfx.Sleep);
            SetPhase(GamePhase.Summary);
        }

        public bool CanPayQuota => Coins >= CurrentQuota;

        /// <summary>
        /// Mudanzas disponibles: cada muro derrumbado (zona nueva) permite, al dormir, mover la casa
        /// (y con ella el agujero) a cualquier lugar del valle ya abierto. Se guardan hasta usarlas.
        /// </summary>
        public int RelocationsAvailable { get; private set; }
        /// <summary>Siempre se puede mudar la casa al dormir; RelocationsAvailable solo cuenta zonas nuevas aún sin visitar (para el aviso).</summary>
        public bool CanRelocate => true;
        public bool NewZoneToMoveInto => RelocationsAvailable > 0;
        /// <summary>True si al cobrar la cuota de hoy la partida sigue (no es derrota ni el último día de la Demo).</summary>
        public bool DayContinuesAfterSummary => CanPayQuota && (Mode == null || Mode.Infinite || Day < Mode.daysToWin);

        /// <summary>Se llama desde el botón "Continuar" del resumen; con relocate=true, antes del día se abre el modo mudanza.</summary>
        public void ContinueAfterSummary() => ContinueAfterSummary(false);

        public void ContinueAfterSummary(bool relocate)
        {
            if (Phase != GamePhase.Summary) return;
            int quota = CurrentQuota;
            if (Coins < quota)
            {
                SetPhase(GamePhase.GameOver);
                return;
            }
            Coins -= quota;
            SaveRecord(Day);
            if (!Mode.Infinite && Day >= Mode.daysToWin)
            {
                SetPhase(GamePhase.Victory);
                AudioManager.Play(Sfx.Victory);
                Changed?.Invoke();
                return;
            }
            Day++;
            if (relocate && CanRelocate)
            {
                // Amanece mientras se elige el lugar nuevo de la casa
                DayElapsed = 0f;
                CoinsEarnedToday = 0;
                PointsEarnedToday = 0;
                SetPhase(GamePhase.Relocate);
                return;
            }
            WakeUp();
        }

        /// <summary>Termina el modo mudanza (moved = se confirmó un lugar nuevo) y empieza el día.</summary>
        public void FinishRelocation(bool moved)
        {
            if (Phase != GamePhase.Relocate) return;
            if (moved) RelocationsAvailable = Mathf.Max(0, RelocationsAvailable - 1);
            WakeUp();
        }

        void WakeUp()
        {
            if (player != null && wakePoint != null) player.TeleportTo(wakePoint);
            AudioManager.Play(Sfx.Morning);
            StartDay();
        }

        public void RestartSameMode()
        {
            PendingMode = Mode;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void GoToMenu()
        {
            PendingMode = null;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void SetPhase(GamePhase p)
        {
            Phase = p;
            PhaseChanged?.Invoke(p);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ récord (modo infinito)

        string RecordKey => "record_" + (Mode != null ? Mode.name : "none");

        public int Record => Mode == null ? 0 : PlayerPrefs.GetInt(RecordKey, 0);

        public int RecordFor(ModeConfig m) => m == null ? 0 : PlayerPrefs.GetInt("record_" + m.name, 0);

        void SaveRecord(int daysCompleted)
        {
            if (daysCompleted > Record)
            {
                PlayerPrefs.SetInt(RecordKey, daysCompleted);
                PlayerPrefs.Save();
            }
        }

        // ------------------------------------------------------------------ economía

        public int CurrentQuota => Mode == null ? 0 : Mode.QuotaForDay(Day);

        public bool IsProducing => Phase == GamePhase.Day;
        public bool IsPlaying => Phase == GamePhase.Day || Phase == GamePhase.Night;
        public bool CanControl => IsPlaying && !UIBlocking;

        public void AddCoins(int amount)
        {
            Coins += amount;
            CoinsEarnedToday += amount;
            Changed?.Invoke();
        }

        public void AddPoints(int amount, string source = null)
        {
            Points += amount;
            PointsEarnedToday += amount;
            ShowToast(source == null ? $"+{amount} puntos" : $"+{amount} puntos ({source})", new Color(0.55f, 0.85f, 1f));
            Changed?.Invoke();
        }

        public void Say(string msg) => Message?.Invoke(msg);

        public void ShowToast(string msg, Color c) => Toast?.Invoke(msg, c);

        // ------------------------------------------------------------------ mejoras

        public int Level(UpgradeId id) => levels.TryGetValue(id, out var l) ? l : 0;

        public UpgradeDef Def(UpgradeId id) => catalog != null ? catalog.Get(id) : null;

        public bool IsMaxed(UpgradeId id)
        {
            var d = Def(id);
            return d == null || Level(id) >= d.MaxLevel;
        }

        public int Cost(UpgradeId id) => IsMaxed(id) ? -1 : Def(id).costs[Level(id)];

        public bool RequirementsMet(UpgradeId id)
        {
            var d = Def(id);
            if (d == null) return false;
            foreach (var r in d.requires)
                if (Level(r) <= 0) return false;
            return true;
        }

        public int Balance(Currency c) => c == Currency.Coins ? Coins : Points;

        /// <summary>Monedas que se pueden gastar sin quedar por debajo de la cuota de hoy.</summary>
        public int SpendableCoins => Mathf.Max(0, Coins - CurrentQuota);

        /// <summary>True si la mejora se paga con monedas y comprarla dejaría el saldo bajo la cuota.</summary>
        public bool BlockedByQuota(UpgradeId id)
        {
            var d = Def(id);
            return d != null && d.currency == Currency.Coins && !IsMaxed(id) && RequirementsMet(id) &&
                   Coins >= Cost(id) && Coins - Cost(id) < CurrentQuota;
        }

        public bool CanBuy(UpgradeId id)
        {
            if (!IsPlaying || IsMaxed(id) || !RequirementsMet(id)) return false;
            if (Balance(Def(id).currency) < Cost(id)) return false;
            return !BlockedByQuota(id);
        }

        public bool TryBuy(UpgradeId id)
        {
            if (!CanBuy(id)) return false;
            var d = Def(id);
            int cost = Cost(id);
            if (d.currency == Currency.Coins) Coins -= cost; else Points -= cost;
            levels[id] = Level(id) + 1;
            if (id == UpgradeId.BreakWall) GrantRelocation();
            UpgradeBought?.Invoke(id, levels[id]);
            Changed?.Invoke();
            return true;
        }

        // Efectos de cada mejora (todos los valores de juego salen de aquí).
        static readonly int[] VacuumCapacities = { 3, 5, 8, 12, 16, 20, 25, 30, 40 };
        static readonly float[] HoleRanges = { 8f, 12f, 16f, 21f, 27f, 34f, 42f, 9999f };

        public float PlayerSpeed => 5f + 0.6f * Level(UpgradeId.Speed);
        public float FruitRateMultiplier => 1f + 0.25f * Level(UpgradeId.MoreFruit);
        public int FruitsPerBush => 2 + (Level(UpgradeId.MoreFruit) + 1) / 2;
        public float GoldenChance => 0.03f * Level(UpgradeId.GoldenChance);
        public bool HasVacuum => Level(UpgradeId.Vacuum) > 0;
        public int VacuumCapacity => VacuumCapacities[Mathf.Min(VacuumCapacities.Length - 1, Level(UpgradeId.VacuumCapacity))];
        /// <summary>Tamaño máximo que aspira (misma escala 1..5 que el agujero); los niveles siguientes dan alcance y fuerza.</summary>
        public int VacuumPower => Mathf.Min(5, 1 + Level(UpgradeId.VacuumPower));
        public float VacuumRange => 7f + 0.8f * Level(UpgradeId.VacuumPower);
        public float VacuumPull => 1f + 0.12f * Level(UpgradeId.VacuumPower);
        public int HoleLevel => 1 + Level(UpgradeId.HoleSize);
        public float HoleRange => HoleRanges[Mathf.Min(HoleRanges.Length - 1, Level(UpgradeId.HoleRange))];
        public int FruitTier => Level(UpgradeId.FruitType);
        public int WallsBroken => Level(UpgradeId.BreakWall);

        /// <summary>
        /// Duración del día en segundos: empieza en 1 minuto y la mejora "Días más largos" la sube
        /// en partes iguales hasta la duración completa del modo (Normal 3:30, Demo 2:30).
        /// </summary>
        public float DayDuration
        {
            get
            {
                if (Mode == null) return 60f;
                float min = Mathf.Min(MinDayDuration, Mode.dayDuration);
                var def = Def(UpgradeId.DayLength);
                int max = def != null ? def.MaxLevel : 0;
                return max <= 0 ? Mode.dayDuration : Mathf.Lerp(min, Mode.dayDuration, Level(UpgradeId.DayLength) / (float)max);
            }
        }

        public const float MinDayDuration = 60f;

        /// <summary>Solo para pruebas automáticas (AutoTest).</summary>
        void GrantRelocation()
        {
            RelocationsAvailable++;
            ShowToast("Zona nueva: al dormir puedes mudar tu casa ahí", new Color(1f, 0.84f, 0.4f));
        }

        public void DebugSetLevel(UpgradeId id, int level)
        {
            if (id == UpgradeId.BreakWall && level > Level(id)) GrantRelocation();
            levels[id] = level;
            UpgradeBought?.Invoke(id, level);
            Changed?.Invoke();
        }

        public void DebugForceNight() { if (Phase == GamePhase.Day) StartNight(); }
    }
}
