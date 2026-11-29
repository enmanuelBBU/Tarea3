namespace BocaDelValle
{
    /// <summary>La cama: termina el día y pasa al resumen donde se cobra la cuota (solo si ya se alcanzó).</summary>
    public class Bed : Interactable
    {
        public override string Prompt
        {
            get
            {
                var gm = GameManager.I;
                if (gm == null) return "Dormir";
                if (!gm.CanPayQuota)
                {
                    int faltan = gm.CurrentQuota - gm.Coins;
                    return $"Dormir (faltan {faltan} moneda{(faltan == 1 ? "" : "s")} para la cuota)";
                }
                return gm.Phase == GamePhase.Night ? "Dormir" : "Dormir (terminar el día antes)";
            }
        }

        public override bool Available => GameManager.I != null && GameManager.I.IsPlaying && !GameManager.I.NightDoomActive;

        public override void Interact() => GameManager.I.Sleep();
    }
}
