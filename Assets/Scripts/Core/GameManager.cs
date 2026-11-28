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

        void Update()
        {
            if (Phase != GamePhase.Day) return;
            DayElapsed += Time.deltaTime;
            if (DayElapsed >= DayDuration)
                StartNight();
        }

        // ------------------------------------------------------------------ flujo de la partida

        public void StartGame(ModeConfig mode)
        {
            Mode = mode;
            Day = 1;
            Coins = mode.startCoins;
            Points = mode.startPoints;
            levels.Clear();
            RelocationsAvailable = 0;
            if (player != null && wakePoint != null) player.TeleportTo(wakePoint);
            StartDay();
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
            SetPhase(GamePhase.Night);
            Say("Cae la noche. El agujero duerme: recoge tus monedas y vuelve a la cama");
            AudioManager.Play(Sfx.Night);
        }

        /// <summary>La cama termina el día (o la noche) y pasa al resumen donde se cobra la cuota.</summary>
        public void Sleep()
        {
            if (Phase != GamePhase.Day && Phase != GamePhase.Night) return;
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
                AudioManager.Play(Sfx.Defeat);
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
        /// <summary>Tamaño máximo que aspira (los objetos llegan a tamaño 5); los niveles siguientes dan alcance y fuerza.</summary>
        public int VacuumPower => Mathf.Min(5, 2 + Level(UpgradeId.VacuumPower));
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
