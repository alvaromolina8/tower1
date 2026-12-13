// Ayudantes para montar la interfaz uGUI por código (sin escenas ni prefabs).
// Las posiciones usan las unidades de la UI de Ursina: el alto de la pantalla mide 1,
// el centro es (0,0), y=+0.5 arriba. Así se pudo copiar la maqueta del original tal cual.
//
// Estilo "medieval de madera y oro": paneles y botones con esquinas redondeadas, borde dorado,
// brillo arriba / sombra abajo y una sombra suave debajo. Los sprites se dibujan por código al
// arrancar, así que no hace falta ningún archivo de imagen.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace RogueTower
{
    public static class UI
    {
        public const float ALTO_REF = 1080f;
        public static RectTransform Raiz { get; private set; }

        // Paleta
        public static Color32 BG = Datos.C(43, 29, 14), BORDE = Datos.C(201, 160, 72), TEXTO = Datos.C(255, 248, 232),
            BTN = Datos.C(92, 62, 34), BTN_HOVER = Datos.C(112, 76, 42), BTN_MEJORA = Datos.C(46, 98, 168), ORO = Datos.C(255, 215, 0),
            BTN_VERDE = Datos.C(58, 112, 48), BTN_ROJO = Datos.C(140, 44, 38), BTN_GRIS = Datos.C(62, 56, 50),
            PANEL = Datos.C(38, 26, 16, 236), PANEL_CLARO = Datos.C(70, 50, 30, 220), TEXTO_SUAVE = Datos.C(214, 198, 170),
            PERGAMINO = Datos.C(236, 220, 180);

        public static void Iniciar()
        {
            if (Raiz != null) return;
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var esc = go.GetComponent<CanvasScaler>();
            esc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            esc.referenceResolution = new Vector2(1920, ALTO_REF);
            esc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            esc.matchWidthOrHeight = 1f; // escala por alto, igual que Ursina
            esc.referencePixelsPerUnit = 100;
            Raiz = (RectTransform)go.transform;
            UnityEngine.Object.DontDestroyOnLoad(go);
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
                UnityEngine.Object.DontDestroyOnLoad(es);
            }
        }

        /// <summary>¿Está el ratón sobre algún elemento de la interfaz?</summary>
        public static bool RatonSobreUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Ancho visible en unidades de UI (el alto mide 1).</summary>
        public static float Aspecto => (float)Screen.width / Mathf.Max(1, Screen.height);

        // ---------------- Sprites generados ----------------
        const int TAM = 64, CORTE = 22;
        static Sprite sRedondo, sAro, sBrillo, sSombra, sDegradadoH, sDegradadoV;

        static float DistRedondo(float px, float py, float tam, float radio)
        {
            // Distancia con signo a un rectángulo redondeado que ocupa toda la textura
            float h = tam / 2f;
            float qx = Mathf.Abs(px - h) - (h - radio), qy = Mathf.Abs(py - h) - (h - radio);
            float fuera = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
            return fuera + Mathf.Min(Mathf.Max(qx, qy), 0) - radio;
        }

        static Sprite Crear(string nombre, int tam, int corte, Func<float, float, Color> pintar)
        {
            var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { name = nombre, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[tam * tam];
            for (int y = 0; y < tam; y++)
                for (int x = 0; x < tam; x++)
                    px[y * tam + x] = pintar(x + 0.5f, y + 0.5f);
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                                 new Vector4(corte, corte, corte, corte));
        }

        static void CrearSprites()
        {
            if (sRedondo != null) return;
            const float R = 15f;
            sRedondo = Crear("Redondo", TAM, CORTE, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(0.5f - DistRedondo(x, y, TAM, R))));
            // Aro: solo el borde (3 px)
            sAro = Crear("Aro", TAM, CORTE, (x, y) =>
            {
                float d = DistRedondo(x, y, TAM, R);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(0.5f + d + 3f));
            });
            // Brillo: claro arriba y oscuro abajo (efecto de relieve)
            sBrillo = Crear("Brillo", TAM, CORTE, (x, y) =>
            {
                float a = Mathf.Clamp01(0.5f - DistRedondo(x, y, TAM, R));
                float v = y / TAM;
                return v > 0.5f ? new Color(1, 1, 1, a * Mathf.Pow((v - 0.5f) * 2f, 1.6f) * 0.32f)
                                : new Color(0, 0, 0, a * Mathf.Pow((0.5f - v) * 2f, 1.4f) * 0.38f);
            });
            // Sombra difuminada
            sSombra = Crear("Sombra", TAM, 28, (x, y) =>
            {
                float d = DistRedondo(x, y, TAM, 24f);
                return new Color(0, 0, 0, Mathf.Clamp01(-d / 14f));
            });
            sDegradadoH = Crear("DegradadoH", TAM, 0, (x, y) => new Color(1, 1, 1, Mathf.SmoothStep(1, 0, x / TAM)));
            sDegradadoV = Crear("DegradadoV", TAM, 0, (x, y) => new Color(1, 1, 1, Mathf.SmoothStep(0, 1, y / TAM)));
        }

        static Image Img(Transform padre, string nombre, Sprite sprite, Color col, bool raycast = false)
        {
            CrearSprites();
            var rt = Grupo(padre, nombre);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = col;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Reduce las esquinas en piezas pequeñas para que no se deformen.</summary>
        static void AjustarEsquinas(Image img, float wPx, float hPx)
        {
            img.pixelsPerUnitMultiplier = Mathf.Max(1f, 2f * CORTE / Mathf.Max(1f, Mathf.Min(wPx, hPx)));
        }

        // ---------------- Piezas básicas ----------------
        public static RectTransform Grupo(Transform padre, string nombre = "Grupo")
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Rect(Transform padre, string nombre, float x, float y, float w, float h, Vector2? pivote = null)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivote ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w * ALTO_REF, h * ALTO_REF);
            rt.anchoredPosition = new Vector2(x * ALTO_REF, y * ALTO_REF);
            return rt;
        }

        /// <summary>Panel que cubre toda la pantalla (bloquea los clics al mundo).</summary>
        public static Image Fondo(Transform padre, Color32 col)
        {
            var rt = Grupo(padre, "Fondo");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = col;
            return img;
        }

        /// <summary>Degradado a pantalla completa: de `col` (izquierda/abajo) a transparente.</summary>
        public static Image Degradado(Transform padre, Color32 col, bool horizontal)
        {
            CrearSprites();
            var rt = Grupo(padre, "Degradado");
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = horizontal ? sDegradadoH : sDegradadoV;
            img.type = Image.Type.Simple;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Rectángulo redondeado sencillo.</summary>
        public static Image Panel(Transform padre, float x, float y, float w, float h, Color32 col)
        {
            CrearSprites();
            var rt = Rect(padre, "Panel", x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sRedondo;
            img.type = Image.Type.Sliced;
            img.color = col;
            AjustarEsquinas(img, w * ALTO_REF, h * ALTO_REF);
            return img;
        }

        /// <summary>Panel con marco dorado, relieve y sombra: para ventanas y barras.</summary>
        public static RectTransform Marco(Transform padre, float x, float y, float w, float h, Color32? col = null, bool sombra = true)
        {
            var rt = Rect(padre, "Marco", x, y, w, h);
            float wp = w * ALTO_REF, hp = h * ALTO_REF;
            if (sombra)
            {
                var s = Img(rt, "Sombra", sSombra, new Color(0, 0, 0, 0.55f));
                s.rectTransform.offsetMin = new Vector2(-14, -20);
                s.rectTransform.offsetMax = new Vector2(14, 8);
            }
            var fondo = Img(rt, "Fondo", sRedondo, col ?? PANEL, true);
            AjustarEsquinas(fondo, wp, hp);
            var brillo = Img(rt, "Relieve", sBrillo, new Color(1, 1, 1, 0.6f));
            AjustarEsquinas(brillo, wp, hp);
            var aro = Img(rt, "Borde", sAro, (Color)BORDE);
            AjustarEsquinas(aro, wp, hp);
            // Segundo filete interior, más tenue
            var aro2 = Img(rt, "Filete", sAro, new Color(BORDE.r / 255f, BORDE.g / 255f, BORDE.b / 255f, 0.25f));
            aro2.rectTransform.offsetMin = new Vector2(7, 7);
            aro2.rectTransform.offsetMax = new Vector2(-7, -7);
            AjustarEsquinas(aro2, wp - 14, hp - 14);
            return rt;
        }

        /// <summary>Línea decorativa dorada con un rombo en el centro.</summary>
        public static void Separador(Transform padre, float x, float y, float w)
        {
            var c = new Color(BORDE.r / 255f, BORDE.g / 255f, BORDE.b / 255f, 0.8f);
            var izq = Rect(padre, "Linea", x - w / 4 - 0.008f, y, w / 2 - 0.016f, 0.003f).gameObject.AddComponent<Image>();
            izq.color = c; izq.raycastTarget = false;
            var der = Rect(padre, "Linea", x + w / 4 + 0.008f, y, w / 2 - 0.016f, 0.003f).gameObject.AddComponent<Image>();
            der.color = c; der.raycastTarget = false;
            var rombo = Rect(padre, "Rombo", x, y, 0.012f, 0.012f);
            rombo.localRotation = Quaternion.Euler(0, 0, 45);
            var r = rombo.gameObject.AddComponent<Image>();
            r.color = (Color)ORO; r.raycastTarget = false;
        }

        /// <summary>Texto. `escala` 1 ≈ tamaño normal de Ursina. alineado: -1 izquierda, 0 centro, 1 derecha.</summary>
        public static Text Texto(Transform padre, string texto, float x, float y, float escala, Color32 col, int alineado = 0, float ancho = 1.6f)
        {
            Vector2? piv = alineado < 0 ? new Vector2(0, 0.5f) : alineado > 0 ? new Vector2(1, 0.5f) : (Vector2?)null;
            var rt = Rect(padre, "Texto", x, y, ancho, 0.12f * escala + 0.02f, piv);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Materiales.Fuente;
            t.text = texto;
            t.fontSize = Mathf.RoundToInt(28 * escala);
            t.color = col;
            t.alignment = alineado < 0 ? TextAnchor.MiddleLeft : alineado > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sombra = rt.gameObject.AddComponent<Shadow>();
            sombra.effectColor = new Color(0, 0, 0, 0.6f);
            sombra.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>Título grande dorado con contorno oscuro.</summary>
        public static Text Titulo(Transform padre, string texto, float x, float y, float escala, int alineado = 0, float ancho = 1.6f)
        {
            var t = Texto(padre, texto, x, y, escala, ORO, alineado, ancho);
            t.fontStyle = FontStyle.Bold;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.16f, 0.08f, 0.02f, 0.95f);
            o.effectDistance = new Vector2(3, -3);
            var s = t.GetComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.7f);
            s.effectDistance = new Vector2(5, -6);
            return t;
        }

        /// <summary>Botón con relieve, borde dorado, animación al pasar el ratón y sonido.</summary>
        public static Button Boton(Transform padre, string texto, float x, float y, float w, float h, Color32 col, Action alPulsar, float escalaTexto = 0.8f)
        {
            var rt = Rect(padre, "Boton", x, y, w, h);
            float wp = w * ALTO_REF, hp = h * ALTO_REF;
            var sombra = Img(rt, "Sombra", sSombra, new Color(0, 0, 0, 0.5f));
            sombra.rectTransform.offsetMin = new Vector2(-6, -11);
            sombra.rectTransform.offsetMax = new Vector2(6, 2);
            var fondo = Img(rt, "Fondo", sRedondo, Color.white, true);
            AjustarEsquinas(fondo, wp, hp);
            var brillo = Img(rt, "Relieve", sBrillo, Color.white);
            AjustarEsquinas(brillo, wp, hp);
            var aro = Img(rt, "Borde", sAro, new Color(BORDE.r / 255f, BORDE.g / 255f, BORDE.b / 255f, 0.75f));
            AjustarEsquinas(aro, wp, hp);

            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = fondo;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            PintarBoton(b, col);
            var t = Texto(rt, texto, 0, 0, escalaTexto, TEXTO, 0, w);
            t.fontStyle = FontStyle.Bold;
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(8, 2); t.rectTransform.offsetMax = new Vector2(-8, -2);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var vivo = rt.gameObject.AddComponent<BotonVivo>();
            vivo.boton = b; vivo.borde = aro;
            if (alPulsar != null) b.onClick.AddListener(() => { Sonidos.Play("click"); alPulsar(); });
            return b;
        }

        public static void PintarBoton(Button b, Color32 col)
        {
            var cb = b.colors;
            cb.normalColor = col;
            cb.highlightedColor = Materiales.Tinte(col, 0.1f);
            cb.selectedColor = col;
            cb.pressedColor = Materiales.Tinte(col, -0.08f);
            cb.disabledColor = Datos.C(52, 46, 40);
            cb.colorMultiplier = 1;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
        }

        public static void TextoBoton(Button b, string texto, Color32? col = null)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t == null) return;
            t.text = texto;
            if (col.HasValue) t.color = col.Value;
        }

        /// <summary>Botón apagado (gris, sin acción).</summary>
        public static void Desactivar(Button b)
        {
            b.interactable = false;
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = Datos.C(140, 132, 120);
        }

        public static RawImage Imagen(Transform padre, Texture tex)
        {
            var rt = Grupo(padre, "Imagen");
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            // Rellenar la pantalla manteniendo la proporción
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
            return img;
        }

        /// <summary>Etiqueta con fondo redondeado (para oro, vidas...). Devuelve el texto para actualizarlo.</summary>
        public static Text Chip(Transform padre, string texto, float x, float y, float w, Color32 colTexto, int alineado = 0)
        {
            float h = 0.05f;
            float cx = alineado < 0 ? x + w / 2 : alineado > 0 ? x - w / 2 : x;
            var m = Marco(padre, cx, y, w, h, Datos.C(28, 20, 12, 225), false);
            var t = Texto(m, texto, 0, 0, 0.85f, colTexto, 0, w);
            t.fontStyle = FontStyle.Bold;
            return t;
        }

        // ---------------- Controles de opciones ----------------
        /// <summary>Barra deslizante 0..1 con relleno dorado.</summary>
        public static Slider Deslizador(Transform padre, float x, float y, float w, float valor, Action<float> alCambiar)
        {
            CrearSprites();
            float h = 0.036f;
            var rt = Rect(padre, "Deslizador", x, y, w, h);
            var fondo = Img(rt, "Fondo", sRedondo, new Color(0.08f, 0.05f, 0.03f, 0.9f), true);
            AjustarEsquinas(fondo, w * ALTO_REF, h * ALTO_REF);
            fondo.rectTransform.offsetMin = new Vector2(0, 8); fondo.rectTransform.offsetMax = new Vector2(0, -8);
            var aro = Img(fondo.rectTransform, "Borde", sAro, new Color(BORDE.r / 255f, BORDE.g / 255f, BORDE.b / 255f, 0.6f));
            AjustarEsquinas(aro, w * ALTO_REF, h * ALTO_REF - 16);

            var areaRelleno = Grupo(rt, "AreaRelleno");
            areaRelleno.offsetMin = new Vector2(4, 12); areaRelleno.offsetMax = new Vector2(-4, -12);
            var relleno = Img(areaRelleno, "Relleno", sRedondo, (Color)ORO);
            AjustarEsquinas(relleno, w * ALTO_REF, h * ALTO_REF - 24);

            var areaTirador = Grupo(rt, "AreaTirador");
            areaTirador.offsetMin = new Vector2(12, 0); areaTirador.offsetMax = new Vector2(-12, 0);
            var tirador = Img(areaTirador, "Tirador", sRedondo, (Color)PERGAMINO, true);
            tirador.rectTransform.anchorMin = new Vector2(0, 0); tirador.rectTransform.anchorMax = new Vector2(0, 1);
            tirador.rectTransform.sizeDelta = new Vector2(h * ALTO_REF, 0);
            AjustarEsquinas(tirador, h * ALTO_REF, h * ALTO_REF);
            var aroT = Img(tirador.rectTransform, "Borde", sAro, (Color)BORDE);
            AjustarEsquinas(aroT, h * ALTO_REF, h * ALTO_REF);

            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = relleno.rectTransform;
            s.handleRect = tirador.rectTransform;
            s.targetGraphic = tirador;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1;
            var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            var cb = s.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1, 0.95f, 0.8f); cb.pressedColor = new Color(0.9f, 0.85f, 0.7f);
            cb.selectedColor = Color.white; cb.colorMultiplier = 1; cb.fadeDuration = 0.08f;
            s.colors = cb;
            s.value = valor;
            if (alCambiar != null) s.onValueChanged.AddListener(v => alCambiar(v));
            return s;
        }

        /// <summary>Selector "&lt; valor &gt;" para elegir entre varias opciones.</summary>
        public static Text Selector(Transform padre, float x, float y, float w, string[] opciones, int indice, Action<int> alCambiar)
        {
            var rt = Rect(padre, "Selector", x, y, w, 0.05f);
            var caja = Marco(rt, 0, 0, w - 0.11f, 0.046f, Datos.C(28, 20, 12, 225), false);
            int i = Mathf.Clamp(indice, 0, Mathf.Max(0, opciones.Length - 1));
            var t = Texto(caja, opciones.Length > 0 ? opciones[i] : "-", 0, 0, 0.8f, TEXTO, 0, w - 0.12f);
            t.fontStyle = FontStyle.Bold;
            void Mover(int d)
            {
                if (opciones.Length == 0) return;
                i = (i + d + opciones.Length) % opciones.Length;
                t.text = opciones[i];
                alCambiar?.Invoke(i);
            }
            Boton(rt, "<", -w / 2 + 0.024f, 0, 0.046f, 0.046f, BTN, () => Mover(-1), 0.85f);
            Boton(rt, ">", w / 2 - 0.024f, 0, 0.046f, 0.046f, BTN, () => Mover(1), 0.85f);
            return t;
        }

        /// <summary>Ventana de confirmación modal. Devuelve su raíz (para cerrarla desde fuera).</summary>
        public static RectTransform Confirmar(Transform padre, string pregunta, string detalle, string textoSi, Action si, Action no = null)
        {
            var modal = Grupo(padre, "Confirmar");
            Fondo(modal, Datos.C(0, 0, 0, 150));
            var m = Marco(modal, 0, 0, 0.62f, 0.3f);
            Titulo(m, pregunta, 0, 0.08f, 1.15f, 0, 0.6f);
            if (!string.IsNullOrEmpty(detalle)) Texto(m, detalle, 0, 0.015f, 0.72f, TEXTO_SUAVE, 0, 0.58f);
            Boton(m, textoSi, -0.14f, -0.075f, 0.24f, 0.068f, BTN_ROJO, () => { UnityEngine.Object.Destroy(modal.gameObject); si?.Invoke(); });
            Boton(m, "CANCELAR", 0.14f, -0.075f, 0.24f, 0.068f, BTN, () => { UnityEngine.Object.Destroy(modal.gameObject); no?.Invoke(); });
            Animar(m);
            return modal;
        }

        /// <summary>Pequeña animación de entrada (crece y aparece).</summary>
        public static void Animar(RectTransform rt)
        {
            if (rt == null) return;
            if (rt.GetComponent<Aparecer>() == null) rt.gameObject.AddComponent<Aparecer>();
        }
    }

    /// <summary>Hace que el botón crezca un poco al pasar el ratón, se hunda al pulsarlo y suene.</summary>
    public class BotonVivo : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Button boton;
        public Image borde;
        bool encima, pulsado;
        float escala = 1f;
        Color bordeBase;

        void Start() { if (borde != null) bordeBase = borde.color; }

        public void OnPointerEnter(PointerEventData e)
        {
            encima = true;
            if (boton != null && boton.interactable) Sonidos.Play("hover");
        }
        public void OnPointerExit(PointerEventData e) { encima = false; pulsado = false; }
        public void OnPointerDown(PointerEventData e) { pulsado = true; }
        public void OnPointerUp(PointerEventData e) { pulsado = false; }

        void OnDisable() { encima = pulsado = false; escala = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            bool activo = boton == null || boton.interactable;
            float objetivo = !activo ? 1f : pulsado ? 0.96f : encima ? 1.045f : 1f;
            escala = Mathf.MoveTowards(escala, objetivo, Time.unscaledDeltaTime * 0.9f);
            transform.localScale = new Vector3(escala, escala, 1);
            if (borde != null)
            {
                var c = encima && activo ? new Color(1f, 0.88f, 0.45f, 1f) : bordeBase;
                borde.color = Color.Lerp(borde.color, c, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
            }
        }
    }

    /// <summary>Animación de entrada de ventanas.</summary>
    public class Aparecer : MonoBehaviour
    {
        float t;
        void OnEnable() { t = 0; transform.localScale = Vector3.one * 0.92f; }
        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime * 7f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
        }
    }
}
