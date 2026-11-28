namespace BocaDelValle
{
    /// <summary>La cama: termina el día y pasa al resumen donde se cobra la cuota.</summary>
    public class Bed : Interactable
    {
        public override string Prompt =>
            GameManager.I.Phase == GamePhase.Night ? "Dormir" : "Dormir (terminar el día antes)";

        public override bool Available => GameManager.I != null && GameManager.I.IsPlaying;

        public override void Interact() => GameManager.I.Sleep();
    }
}
