namespace BocaDelValle
{
    /// <summary>La mesa de mejoras dentro de la casa: abre la tienda.</summary>
    public class ShopStation : Interactable
    {
        public override string Prompt => "Mesa de mejoras";

        public override bool Available => GameManager.I != null && GameManager.I.IsPlaying;

        public override void Interact()
        {
            if (UIManager.I != null) UIManager.I.OpenShop();
        }
    }
}
