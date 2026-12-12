// Ayudantes para montar la interfaz uGUI por código (sin escenas ni prefabs).
// Las posiciones usan las unidades de la UI de Ursina: el alto de la pantalla mide 1,
// el centro es (0,0), y=+0.5 arriba. Así se pudo copiar la maqueta del original tal cual.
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

        public static Color32 BG = Datos.C(43, 29, 14), BORDE = Datos.C(181, 142, 58), TEXTO = Datos.C(255, 250, 240),
            BTN = Datos.C(60, 40, 20), BTN_HOVER = Datos.C(80, 50, 30), BTN_MEJORA = Datos.C(50, 100, 180), ORO = Datos.C(255, 215, 0);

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

        public static RectTransform Grupo(Transform padre, string nombre = "Grupo")
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static RectTransform Rect(Transform padre, string nombre, float x, float y, float w, float h, Vector2? pivote = null)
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

        /// <summary>Panel que cubre toda la pantalla.</summary>
        public static Image Fondo(Transform padre, Color32 col)
        {
            var rt = Grupo(padre, "Fondo");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = col;
            return img;
        }

        public static Image Panel(Transform padre, float x, float y, float w, float h, Color32 col)
        {
            var img = Rect(padre, "Panel", x, y, w, h).gameObject.AddComponent<Image>();
            img.color = col;
            return img;
        }

        /// <summary>Texto. `escala` 1 ≈ tamaño normal de Ursina. alineado: -1 izquierda, 0 centro.</summary>
        public static Text Texto(Transform padre, string texto, float x, float y, float escala, Color32 col, int alineado = 0, float ancho = 1.6f)
        {
            var rt = Rect(padre, "Texto", x, y, ancho, 0.12f * escala + 0.02f, alineado < 0 ? new Vector2(0, 0.5f) : (Vector2?)null);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Materiales.Fuente;
            t.text = texto;
            t.fontSize = Mathf.RoundToInt(28 * escala);
            t.color = col;
            t.alignment = alineado < 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sombra = rt.gameObject.AddComponent<Shadow>();
            sombra.effectColor = new Color(0, 0, 0, 0.6f);
            sombra.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static Button Boton(Transform padre, string texto, float x, float y, float w, float h, Color32 col, Action alPulsar, float escalaTexto = 0.8f)
        {
            var rt = Rect(padre, "Boton", x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            PintarBoton(b, col);
            // Borde fino dorado, como los botones del original
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(BORDE.r / 255f, BORDE.g / 255f, BORDE.b / 255f, 0.55f);
            outline.effectDistance = new Vector2(2, -2);
            var t = Texto(rt, texto, 0, 0, escalaTexto, TEXTO, 0, w);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (alPulsar != null) b.onClick.AddListener(() => alPulsar());
            return b;
        }

        public static void PintarBoton(Button b, Color32 col)
        {
            var cb = b.colors;
            cb.normalColor = col;
            cb.highlightedColor = Materiales.Tinte(col, 0.12f);
            cb.selectedColor = col;
            cb.pressedColor = Materiales.Tinte(col, -0.1f);
            cb.disabledColor = Datos.C(48, 44, 40);
            cb.colorMultiplier = 1;
            cb.fadeDuration = 0.06f;
            b.colors = cb;
        }

        public static void TextoBoton(Button b, string texto, Color32? col = null)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t == null) return;
            t.text = texto;
            if (col.HasValue) t.color = col.Value;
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
    }
}
