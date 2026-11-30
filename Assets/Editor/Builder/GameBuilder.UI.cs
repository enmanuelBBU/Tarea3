using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BocaDelValle.EditorTools
{
    /// <summary>Construye la interfaz uGUI completa (Canvas escalable + SafeArea).</summary>
    public static partial class GameBuilder
    {
        static Font uiFont;
        static Sprite sprRound, sprKnob;

        static readonly Color PanelColor = new Color(0.08f, 0.1f, 0.09f, 0.88f);
        static readonly Color Gold = new Color(1f, 0.84f, 0.32f);
        static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f);

        static RectTransform UIRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var rt = UIRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rt;
        }

        static Image Img(RectTransform rt, Color c, Sprite s = null, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.sprite = s;
            if (s != null) img.type = Image.Type.Sliced;
            img.raycastTarget = raycast;
            return img;
        }

        static Text Txt(Transform parent, string name, string text, int size, Color col, TextAnchor align,
                        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta, bool bold = false, bool outline = true)
        {
            var rt = UIRect(name, parent, aMin, aMax, pivot, pos, sizeDelta);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.text = text;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.75f);
                o.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        static Text CenterTxt(Transform parent, string name, string text, int size, Color col, Vector2 pos, Vector2 sizeDelta, bool bold = false)
            => Txt(parent, name, text, size, col, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, sizeDelta, bold);

        static Button Btn(Transform parent, string name, string label, Vector2 pos, Vector2 size, int fontSize = 36)
        {
            var rt = UIRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var img = Img(rt, Color.white, sprRound, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = new Color(0.22f, 0.33f, 0.2f);
            cb.highlightedColor = new Color(0.4f, 0.6f, 0.3f);
            cb.selectedColor = new Color(0.5f, 0.72f, 0.32f);
            cb.pressedColor = new Color(0.15f, 0.25f, 0.12f);
            cb.disabledColor = new Color(0.3f, 0.3f, 0.3f);
            b.colors = cb;
            Txt(rt, "Texto", label, fontSize, Cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            return b;
        }

        /// <summary>Barra de volumen (uGUI Slider 0..1). Con gamepad/teclado se mueve con izquierda/derecha.</summary>
        static Slider VolumeSlider(Transform parent, string name, Vector2 pos)
        {
            var rt = UIRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(400, 44));
            var bg = UIRect("Fondo", rt, new Vector2(0, 0.25f), new Vector2(1, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Img(bg, new Color(0, 0, 0, 0.55f), sprRound);
            var fillArea = UIRect("AreaRelleno", rt, new Vector2(0, 0.25f), new Vector2(1, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(-10, 0), new Vector2(-20, 0));
            var fill = UIRect("Relleno", fillArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(5, 0), new Vector2(10, 0));
            Img(fill, new Color(0.5f, 0.78f, 0.35f), sprRound);
            var handleArea = UIRect("AreaManija", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 0));
            var handle = UIRect("Manija", handleArea, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 0));
            var hImg = Img(handle, Color.white, sprKnob, true);
            hImg.type = Image.Type.Simple;
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f; slider.wholeNumbers = false;
            slider.value = 1f;
            var cb = slider.colors;
            cb.normalColor = new Color(0.9f, 0.9f, 0.85f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = new Color(1f, 0.85f, 0.35f);
            cb.pressedColor = new Color(0.8f, 0.7f, 0.3f);
            slider.colors = cb;
            return slider;
        }

        static RectTransform Panel(string name, Transform parent, Vector2 size)
        {
            var rt = UIRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Img(rt, PanelColor, sprRound, true);
            return rt;
        }

        static RectTransform Overlay(string name, Transform parent, float alpha)
        {
            var rt = Stretch(name, parent);
            Img(rt, new Color(0, 0, 0, alpha), null, true);
            return rt;
        }

        static Image Bar(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var bg = UIRect(name, parent, aMin, aMax, pivot, pos, size);
            Img(bg, new Color(0, 0, 0, 0.5f), sprRound);
            var f = UIRect("Relleno", bg, Vector2.zero, Vector2.one, new Vector2(0, 0.5f), Vector2.zero, new Vector2(-6, -6));
            var img = Img(f, fill, sprRound);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            return img;
        }

        static void TouchButton(Transform parent, string name, string label, string controlPath, Vector2 pos, float size, Color color)
        {
            var rt = UIRect(name, parent, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            Img(rt, color, sprKnob, true).type = Image.Type.Simple;
            var osb = rt.gameObject.AddComponent<OnScreenButton>();
            osb.controlPath = controlPath;
            Txt(rt, "Texto", label, 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        }

        static void BuildUI(Ctx c, PlayerController player)
        {
            uiFont = c.font;
            sprRound = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            sprKnob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<EventSystem>().sendNavigationEvents = true;

            var canvasGo = new GameObject("UI", typeof(RectTransform)) { layer = 5 };
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var ui = canvasGo.AddComponent<UIManager>();
            ui.interactor = player.GetComponent<Interactor>();
            ui.vacuum = player.GetComponent<Vacuum>();
            ui.hands = player.GetComponent<PlayerHands>();

            var safe = Stretch("AreaSegura", canvasGo.transform);
            safe.gameObject.AddComponent<SafeArea>();

            // ---------------- Controles táctiles (detrás del HUD)
            var touch = Stretch("ControlesTactiles", safe);
            ui.touchPanel = touch.gameObject;
            var look = UIRect("ZonaCamara", touch, new Vector2(0.35f, 0f), Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Img(look, new Color(0, 0, 0, 0), null, true);
            look.gameObject.AddComponent<TouchLookArea>();
            // Joystick flotante: toda la parte izquierda (bajo el HUD superior) capta el dedo y el
            // joystick aparece donde se toca; en reposo se queda abajo a la izquierda como guía.
            var stickZone = UIRect("ZonaJoystick", touch, Vector2.zero, new Vector2(0.35f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Img(stickZone, new Color(0, 0, 0, 0), null, true);
            var stickBg = UIRect("Joystick", stickZone, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(230, 230), new Vector2(300, 300));
            Img(stickBg, new Color(1, 1, 1, 0.18f), sprKnob, false).type = Image.Type.Simple;
            var knob = UIRect("Palanca", stickBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
            Img(knob, new Color(1, 1, 1, 0.55f), sprKnob, false).type = Image.Type.Simple;
            var stick = stickZone.gameObject.AddComponent<FloatingJoystick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.stickBase = stickBg;
            stick.knob = knob;
            stick.movementRange = 110f;
            var touchStart = touch.childCount;
            TouchButton(touch, "BtnSaltar", "Saltar", "<Gamepad>/buttonSouth", new Vector2(-170, 190), 190, new Color(0.9f, 0.7f, 0.3f, 0.6f));
            TouchButton(touch, "BtnAgarrar", "Agarrar", "<Gamepad>/buttonWest", new Vector2(-400, 150), 170, new Color(0.35f, 0.75f, 0.35f, 0.6f));
            TouchButton(touch, "BtnLanzar", "Lanzar", "<Gamepad>/rightShoulder", new Vector2(-600, 110), 150, new Color(0.35f, 0.55f, 0.9f, 0.6f));
            TouchButton(touch, "BtnAspirar", "Aspirar", "<Gamepad>/rightTrigger", new Vector2(-190, 410), 165, new Color(0.3f, 0.8f, 0.8f, 0.6f));
            TouchButton(touch, "BtnLlamar", "Llamar\nagujero", "<Gamepad>/buttonNorth", new Vector2(-400, 360), 150, new Color(0.6f, 0.35f, 0.85f, 0.6f));
            var pauseRt = UIRect("BtnPausa", touch, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-70, -230), new Vector2(100, 100));
            var pauseImg = Img(pauseRt, new Color(1, 1, 1, 0.35f), sprKnob, true);
            pauseImg.type = Image.Type.Simple;
            ui.touchPauseButton = pauseRt.gameObject.AddComponent<Button>();
            // Botones de acción: se ocultan en el modo mudanza (ahí solo sirve el joystick)
            var actionButtons = new System.Collections.Generic.List<GameObject>();
            for (int i = touchStart; i < touch.childCount; i++) actionButtons.Add(touch.GetChild(i).gameObject);
            ui.touchActionButtons = actionButtons.ToArray();
            Txt(pauseRt, "Texto", "II", 40, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);

            // ---------------- HUD
            var hud = Stretch("HUD", safe);
            ui.hudPanel = hud.gameObject;
            var tl = UIRect("Dia", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(560, 150));
            Img(tl, new Color(0, 0, 0, 0.45f), sprRound);
            ui.dayText = Txt(tl, "TextoDia", "Día 1", 40, Cream, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -10), new Vector2(520, 50), true);
            ui.phaseText = Txt(tl, "TextoFase", "DÍA", 28, Gold, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -60), new Vector2(520, 40));
            ui.timeFill = Bar(tl, "BarraTiempo", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -108), new Vector2(520, 24), new Color(1f, 0.85f, 0.4f));

            // Reloj: la aguja sale de las 12, da una vuelta completa y vuelve a las 12 cuando termina el día
            var clock = UIRect("Reloj", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(600, -24), new Vector2(150, 150));
            Img(clock, new Color(0, 0, 0, 0.45f), sprKnob).type = Image.Type.Simple;
            Vector2 mid = new Vector2(0.5f, 0.5f);
            var face = UIRect("Esfera", clock, mid, mid, mid, Vector2.zero, new Vector2(126, 126));
            ui.clockFace = Img(face, new Color(0.96f, 0.93f, 0.82f), sprKnob);
            ui.clockFace.type = Image.Type.Simple;
            var elapsed = UIRect("Transcurrido", clock, mid, mid, mid, Vector2.zero, new Vector2(126, 126));
            var ef = Img(elapsed, new Color(1f, 0.55f, 0.15f, 0.8f), sprKnob);
            ef.type = Image.Type.Filled;
            ef.fillMethod = Image.FillMethod.Radial360;
            ef.fillOrigin = (int)Image.Origin360.Top;
            ef.fillClockwise = true;
            ef.fillAmount = 0f;
            ui.clockFill = ef;
            for (int i = 0; i < 12; i++)
            {
                bool big = i % 3 == 0;
                float a = -30f * i * Mathf.Deg2Rad;
                var tick = UIRect("Marca" + i, clock, mid, mid, mid, new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * 52f, big ? new Vector2(6, 14) : new Vector2(3, 8));
                tick.localRotation = Quaternion.Euler(0, 0, -30f * i);
                Img(tick, new Color(0.2f, 0.17f, 0.15f), null);
            }
            Txt(clock, "Doce", "12", 20, new Color(0.2f, 0.17f, 0.15f), TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, 32), new Vector2(40, 24), true, false);
            var hand = UIRect("Aguja", clock, mid, mid, new Vector2(0.5f, 0.08f), Vector2.zero, new Vector2(7, 54));
            Img(hand, new Color(0.7f, 0.15f, 0.1f), null);
            ui.clockHand = hand;
            var pin = UIRect("Centro", clock, mid, mid, mid, Vector2.zero, new Vector2(14, 14));
            Img(pin, new Color(0.2f, 0.17f, 0.15f), sprKnob).type = Image.Type.Simple;
            // Tiempo que queda, al lado del reloj (debajo choca con el texto de la aspiradora)
            ui.clockText = Txt(clock, "Restante", "", 30, Cream, TextAnchor.MiddleLeft, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(220, 80), true);

            var tr = UIRect("Economia", hud, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(600, 150));
            Img(tr, new Color(0, 0, 0, 0.45f), sprRound);
            ui.coinsText = Txt(tr, "TextoMonedas", "Monedas 0 / cuota 10", 36, Gold, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -10), new Vector2(560, 50), true);
            ui.quotaFill = Bar(tr, "BarraCuota", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -62), new Vector2(560, 24), new Color(0.95f, 0.6f, 0.2f));
            ui.pointsText = Txt(tr, "TextoPuntos", "Puntos 0", 32, new Color(0.6f, 0.85f, 1f), TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -96), new Vector2(560, 46), true);

            ui.vacuumText = Txt(hud, "TextoAspiradora", "", 28, new Color(0.6f, 1f, 0.9f), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -184), new Vector2(700, 40));
            ui.promptText = Txt(hud, "Aviso", "", 36, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1000, 60), true);
            ui.messageText = Txt(hud, "Mensaje", "", 38, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(1300, 110), true);
            ui.toastTexts = new Text[4];
            for (int i = 0; i < 4; i++)
                ui.toastTexts[i] = Txt(hud, "Notificacion" + i, "", 30, Color.white, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 120 - i * 44), new Vector2(700, 44), true);
            // Mira: punto central + 4 trazos con borde oscuro para que se lea sobre cielo claro y de noche
            var cross = UIRect("Mira", hud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            void CrossPart(string n, Vector2 pos, Vector2 size)
            {
                var sh = UIRect(n + "_Borde", cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size + new Vector2(4, 4));
                Img(sh, new Color(0, 0, 0, 0.55f), null).raycastTarget = false;
                var p = UIRect(n, cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
                Img(p, new Color(1, 1, 1, 0.9f), null).raycastTarget = false;
            }
            CrossPart("Centro", Vector2.zero, new Vector2(4, 4));
            CrossPart("Arriba", new Vector2(0, 14), new Vector2(3, 12));
            CrossPart("Abajo", new Vector2(0, -14), new Vector2(3, 12));
            CrossPart("Izq", new Vector2(-14, 0), new Vector2(12, 3));
            CrossPart("Der", new Vector2(14, 0), new Vector2(12, 3));
            ui.crosshair = cross.gameObject;

            // ---------------- Menú principal
            var menu = Overlay("MenuPrincipal", safe, 0.45f);
            ui.menuPanel = menu.gameObject;
            CenterTxt(menu, "Titulo", "BOCA DEL VALLE", 110, Gold, new Vector2(0, 370), new Vector2(1600, 140), true);
            CenterTxt(menu, "Historia",
                "Una mañana apareció un agujero hambriento en medio del valle.\nTomás, el recolector, debe alimentarlo cada día... o se tragará todo.",
                32, Cream, new Vector2(0, 250), new Vector2(1500, 110));
            ui.demoButton = Btn(menu, "BtnDemo", "Demo  (3 días)", new Vector2(0, 110), new Vector2(560, 96), 40);
            ui.normalButton = Btn(menu, "BtnNormal", "Normal  (infinito)", new Vector2(0, 0), new Vector2(560, 96), 40);
            ui.menuSettingsButton = Btn(menu, "BtnAjustes", "Ajustes", new Vector2(0, -100), new Vector2(560, 84), 36);
            ui.quitButton = Btn(menu, "BtnSalir", "Salir", new Vector2(0, -195), new Vector2(560, 84), 36);
            ui.recordText = CenterTxt(menu, "Record", "", 28, new Color(0.7f, 0.85f, 1f), new Vector2(0, -268), new Vector2(1000, 44));
            CenterTxt(menu, "Controles",
                "Gamepad: stick izq. mover · stick der. cámara · A saltar · X agarrar/usar · RB lanzar · RT aspirar · Y llamar agujero · Start pausa\n" +
                "Teclado: WASD · mouse · Espacio saltar · E · clic izq. · clic der. · Q · Esc      (F1 muestra los controles táctiles)",
                24, new Color(0.85f, 0.85f, 0.8f), new Vector2(0, -380), new Vector2(1800, 90));

            // ---------------- Tienda
            var shopOverlay = Overlay("Tienda", safe, 0.5f);
            ui.shopPanel = shopOverlay.gameObject;
            var shop = Panel("Panel", shopOverlay, new Vector2(1400, 900));
            CenterTxt(shop, "Titulo", "Mesa de mejoras", 54, Gold, new Vector2(0, 395), new Vector2(1200, 70), true);
            ui.shopBalanceText = CenterTxt(shop, "Saldo", "", 30, Cream, new Vector2(0, 340), new Vector2(1300, 44));
            var scrollRt = UIRect("Lista", shop, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1340, 640));
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var viewport = Stretch("Viewport", scrollRt);
            Img(viewport, new Color(1, 1, 1, 0.01f), null, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = UIRect("Contenido", viewport, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10; vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlHeight = false; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            ui.shopContent = content; ui.shopScroll = scroll;

            var rowRt = UIRect("FilaPlantilla", content, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 118));
            var rowBg = Img(rowRt, new Color(0.15f, 0.15f, 0.17f, 0.95f), sprRound);
            var row = rowRt.gameObject.AddComponent<ShopRow>();
            row.background = rowBg;
            row.titleText = Txt(rowRt, "Nombre", "Mejora", 34, Cream, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -12), new Vector2(700, 46), true);
            row.descText = Txt(rowRt, "Descripcion", "", 24, new Color(0.8f, 0.8f, 0.75f), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -58), new Vector2(760, 56), false, false);
            row.levelText = Txt(rowRt, "Nivel", "", 26, new Color(0.75f, 0.9f, 0.75f), TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-330, 0), new Vector2(220, 40));
            var buy = Btn(rowRt, "Comprar", "", Vector2.zero, new Vector2(290, 84), 28);
            var buyRt = (RectTransform)buy.transform;
            buyRt.anchorMin = buyRt.anchorMax = new Vector2(1, 0.5f); buyRt.pivot = new Vector2(1, 0.5f); buyRt.anchoredPosition = new Vector2(-20, 0);
            row.buyButton = buy;
            row.costText = buy.GetComponentInChildren<Text>();
            ui.rowTemplate = row;
            ui.closeShopButton = Btn(shop, "BtnCerrar", "Cerrar  (B / Esc)", new Vector2(0, -395), new Vector2(460, 80), 32);

            // ---------------- Resumen del día
            var sumOverlay = Overlay("Resumen", safe, 0.6f);
            ui.summaryPanel = sumOverlay.gameObject;
            var sum = Panel("Panel", sumOverlay, new Vector2(1000, 700));
            ui.summaryTitle = CenterTxt(sum, "Titulo", "Fin del día", 58, Gold, new Vector2(0, 280), new Vector2(900, 80), true);
            ui.summaryBody = CenterTxt(sum, "Cuerpo", "", 34, Cream, new Vector2(0, 20), new Vector2(900, 400));
            ui.summaryContinue = Btn(sum, "BtnContinuar", "Continuar", new Vector2(0, -270), new Vector2(420, 90), 38);
            ui.summaryRelocate = Btn(sum, "BtnMudanza", "Mover la casa", new Vector2(230, -270), new Vector2(420, 90), 38);

            // ---------------- Mudanza (mover la casa)
            var reloc = Stretch("Mudanza", safe);
            ui.relocatePanel = reloc.gameObject;
            var banner = UIRect("Cartel", reloc, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1500, 210));
            Img(banner, new Color(0, 0, 0, 0.55f), sprRound);
            CenterTxt(banner, "Titulo", "Mover la casa", 54, Gold, new Vector2(0, 60), new Vector2(1400, 70), true);
            CenterTxt(banner, "Ayuda", "Mover: stick izq. / WASD / joystick / clic en el mapa  ·  Girar: LB-RB / Q-E\nConfirmar: A / Espacio / Enter  ·  Cancelar: B / Esc", 26, Cream, new Vector2(0, -8), new Vector2(1440, 70));
            ui.relocateStatus = CenterTxt(banner, "Estado", "", 32, Color.white, new Vector2(0, -72), new Vector2(1440, 46), true);
            Button CornerBtn(string n, string label, Vector2 pos, Vector2 size)
            {
                var b = Btn(reloc, n, label, Vector2.zero, size, 34);
                var brt = (RectTransform)b.transform;
                brt.anchorMin = brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0.5f); brt.anchoredPosition = pos;
                return b;
            }
            ui.relocateConfirm = CornerBtn("BtnConfirmar", "Confirmar", new Vector2(-240, 370), new Vector2(400, 100));
            ui.relocateCancel = CornerBtn("BtnCancelar", "Cancelar", new Vector2(-240, 255), new Vector2(400, 90));
            ui.relocateRotLeft = CornerBtn("BtnGirarIzq", "<  Girar", new Vector2(-340, 140), new Vector2(190, 90));
            ui.relocateRotRight = CornerBtn("BtnGirarDer", "Girar  >", new Vector2(-140, 140), new Vector2(190, 90));

            // ---------------- Derrota
            var goOverlay = Overlay("Derrota", safe, 0.75f);
            ui.gameOverPanel = goOverlay.gameObject;
            CenterTxt(goOverlay, "Titulo", "DERROTA", 130, new Color(0.95f, 0.3f, 0.25f), new Vector2(0, 260), new Vector2(1400, 160), true);
            ui.gameOverBody = CenterTxt(goOverlay, "Cuerpo", "", 36, Cream, new Vector2(0, 40), new Vector2(1500, 260));
            ui.gameOverRetry = Btn(goOverlay, "BtnReiniciar", "Reiniciar", new Vector2(-250, -220), new Vector2(420, 100), 40);
            ui.gameOverMenu = Btn(goOverlay, "BtnMenu", "Menú principal", new Vector2(250, -220), new Vector2(420, 100), 40);

            // ---------------- Victoria
            var vOverlay = Overlay("Victoria", safe, 0.55f);
            ui.victoryPanel = vOverlay.gameObject;
            CenterTxt(vOverlay, "Titulo", "¡GANASTE!", 130, Gold, new Vector2(0, 260), new Vector2(1400, 160), true);
            ui.victoryBody = CenterTxt(vOverlay, "Cuerpo", "", 36, Cream, new Vector2(0, 40), new Vector2(1500, 260));
            ui.victoryContinue = Btn(vOverlay, "BtnOtraVez", "Jugar de nuevo", new Vector2(-250, -220), new Vector2(420, 100), 40);
            ui.victoryMenu = Btn(vOverlay, "BtnMenu", "Menú principal", new Vector2(250, -220), new Vector2(420, 100), 40);

            // ---------------- Pausa
            var pOverlay = Overlay("Pausa", safe, 0.6f);
            ui.pausePanel = pOverlay.gameObject;
            CenterTxt(pOverlay, "Titulo", "Pausa", 90, Cream, new Vector2(0, 250), new Vector2(800, 120), true);
            ui.pauseResume = Btn(pOverlay, "BtnContinuar", "Continuar", new Vector2(0, 140), new Vector2(480, 92), 40);
            ui.pauseHome = Btn(pOverlay, "BtnVolverCasa", "Volver a casa", new Vector2(0, 35), new Vector2(480, 92), 40);
            ui.pauseSettingsButton = Btn(pOverlay, "BtnAjustes", "Ajustes", new Vector2(0, -70), new Vector2(480, 92), 40);
            ui.pauseRestart = Btn(pOverlay, "BtnReiniciar", "Reiniciar", new Vector2(0, -175), new Vector2(480, 92), 40);
            ui.pauseMenu = Btn(pOverlay, "BtnMenu", "Menú principal", new Vector2(0, -280), new Vector2(480, 92), 40);

            // ---------------- Ajustes (desde el menú principal o la pausa)
            var sOverlay = Overlay("Ajustes", safe, 0.7f);
            ui.settingsPanel = sOverlay.gameObject;
            var sPanel = Panel("Panel", sOverlay, new Vector2(1100, 860));
            CenterTxt(sPanel, "Titulo", "Ajustes", 66, Cream, new Vector2(0, 375), new Vector2(900, 80), true);
            CenterTxt(sPanel, "Ayuda", "Elige qué pueden tomar la aspiradora y la mano (para no llevarte piedras ni sillas por accidente).", 26, new Color(0.85f, 0.85f, 0.8f), new Vector2(0, 308), new Vector2(1000, 64));
            ui.settingsVacuumButton = Btn(sPanel, "BtnAspiradora", "Aspiradora: atrae todo", new Vector2(0, 220), new Vector2(760, 88), 36);
            ui.settingsHandsButton = Btn(sPanel, "BtnMano", "Mano: agarra todo", new Vector2(0, 120), new Vector2(760, 88), 36);
            CenterTxt(sPanel, "Sonido", "Sonido", 40, Gold, new Vector2(0, 38), new Vector2(600, 56), true);
            ui.settingsMusicToggle = Btn(sPanel, "BtnMusica", "Música: sí", new Vector2(-290, -45), new Vector2(340, 86), 34);
            ui.settingsMusicSlider = VolumeSlider(sPanel, "VolumenMusica", new Vector2(140, -45));
            ui.settingsMusicValue = Txt(sPanel, "ValorMusica", "100%", 32, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, -45), new Vector2(150, 50), true);
            ui.settingsSfxToggle = Btn(sPanel, "BtnEfectos", "Efectos: sí", new Vector2(-290, -150), new Vector2(340, 86), 34);
            ui.settingsSfxSlider = VolumeSlider(sPanel, "VolumenEfectos", new Vector2(140, -150));
            ui.settingsSfxValue = Txt(sPanel, "ValorEfectos", "100%", 32, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, -150), new Vector2(150, 50), true);
            CenterTxt(sPanel, "AyudaVolumen", "Con gamepad o teclado: arriba/abajo para elegir, izquierda/derecha para subir o bajar el volumen.", 22, new Color(0.75f, 0.75f, 0.7f), new Vector2(0, -235), new Vector2(1000, 40));
            ui.settingsBack = Btn(sPanel, "BtnVolver", "Volver  (B / Esc)", new Vector2(0, -330), new Vector2(460, 86), 36);

            foreach (var p in new[] { ui.settingsPanel, ui.relocatePanel, ui.shopPanel, ui.summaryPanel, ui.gameOverPanel, ui.victoryPanel, ui.pausePanel, ui.touchPanel, ui.hudPanel })
                p.SetActive(false);
        }
    }
}
