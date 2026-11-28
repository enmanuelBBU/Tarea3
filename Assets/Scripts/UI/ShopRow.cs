using UnityEngine;
using UnityEngine.UI;

namespace BocaDelValle
{
    /// <summary>Una fila de la tienda: nombre, descripción, nivel y botón de compra.</summary>
    public class ShopRow : MonoBehaviour
    {
        public Text titleText;
        public Text descText;
        public Text levelText;
        public Text costText;
        public Button buyButton;
        public Image background;

        UpgradeId id;

        public void Bind(UpgradeDef def)
        {
            id = def.id;
            titleText.text = def.title;
            descText.text = def.description;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(Buy);
        }

        void Buy()
        {
            var gm = GameManager.I;
            if (gm.TryBuy(id))
            {
                AudioManager.Play(Sfx.Buy);
                gm.ShowToast($"Comprado: {gm.Def(id).title}", new Color(0.6f, 1f, 0.6f));
            }
            else
            {
                AudioManager.Play(Sfx.Error);
                if (gm.BlockedByQuota(id))
                    gm.ShowToast($"No alcanza: guarda {gm.CurrentQuota} monedas para la cuota de hoy", new Color(1f, 0.5f, 0.45f));
            }
        }

        public void Refresh()
        {
            var gm = GameManager.I;
            var def = gm.Def(id);
            int lvl = gm.Level(id);
            levelText.text = def.MaxLevel > 1 ? $"Nivel {lvl}/{def.MaxLevel}" : (lvl > 0 ? "Comprado" : "");
            string unit = def.currency == Currency.Coins ? "monedas" : "puntos";
            if (gm.IsMaxed(id))
            {
                costText.text = "MÁX";
            }
            else if (!gm.RequirementsMet(id))
            {
                costText.text = "Necesita aspiradora";
            }
            else
            {
                costText.text = $"{gm.Cost(id)} {unit}";
            }
            bool can = gm.CanBuy(id);
            if (gm.BlockedByQuota(id))
            {
                // Hay monedas, pero gastarlas dejaría sin pagar la cuota de hoy
                costText.text = $"{gm.Cost(id)} {unit}\n<size=20>reservadas para la cuota</size>";
                costText.color = new Color(1f, 0.5f, 0.45f);
                if (background != null) background.color = new Color(0.15f, 0.15f, 0.17f, 0.95f);
                return;
            }
            costText.color = can ? (def.currency == Currency.Coins ? new Color(1f, 0.85f, 0.3f) : new Color(0.55f, 0.85f, 1f)) : new Color(0.6f, 0.6f, 0.6f);
            if (background != null) background.color = can ? new Color(0.2f, 0.27f, 0.2f, 0.95f) : new Color(0.15f, 0.15f, 0.17f, 0.95f);
        }
    }
}
