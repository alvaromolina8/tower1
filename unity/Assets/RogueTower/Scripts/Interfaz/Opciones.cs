// Opciones del jugador (volumen, calidad gráfica, pantalla completa, ayuda) y su ventana.
// Se guardan con PlayerPrefs, aparte de la partida (que comparte archivo con la versión Python).
using System;
using UnityEngine;

namespace RogueTower
{
    public static class Opciones
    {
        public static float VolumenGeneral = 1f, VolumenEfectos = 0.8f;
        public static int Calidad = -1;
        public static bool PantallaCompleta = true, MostrarAyuda = true;

        public static void Cargar()
        {
            VolumenGeneral = PlayerPrefs.GetFloat("rt_volumen", 1f);
            VolumenEfectos = PlayerPrefs.GetFloat("rt_efectos", 0.8f);
            Calidad = PlayerPrefs.GetInt("rt_calidad", QualitySettings.GetQualityLevel());
            PantallaCompleta = PlayerPrefs.GetInt("rt_completa", Screen.fullScreen ? 1 : 0) == 1;
            MostrarAyuda = PlayerPrefs.GetInt("rt_ayuda", 1) == 1;
            Aplicar();
        }

        public static void Guardar()
        {
            PlayerPrefs.SetFloat("rt_volumen", VolumenGeneral);
            PlayerPrefs.SetFloat("rt_efectos", VolumenEfectos);
            PlayerPrefs.SetInt("rt_calidad", Calidad);
            PlayerPrefs.SetInt("rt_completa", PantallaCompleta ? 1 : 0);
            PlayerPrefs.SetInt("rt_ayuda", MostrarAyuda ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void Aplicar()
        {
            AudioListener.volume = Mathf.Clamp01(VolumenGeneral);
            Sonidos.Volumen = Mathf.Clamp01(VolumenEfectos);
            var nombres = QualitySettings.names;
            if (nombres.Length > 0)
            {
                Calidad = Mathf.Clamp(Calidad, 0, nombres.Length - 1);
                if (QualitySettings.GetQualityLevel() != Calidad)
                {
                    QualitySettings.SetQualityLevel(Calidad, true);
                    QualitySettings.shadowDistance = 120f; // lo que pide Ambiente
                }
            }
#if !UNITY_EDITOR
            if (Screen.fullScreen != PantallaCompleta) Screen.fullScreen = PantallaCompleta;
#endif
        }

        static string NombreCalidad(string n)
        {
            switch (n)
            {
                case "Very Low": return "Muy baja";
                case "Low": return "Baja";
                case "Medium": return "Media";
                case "High": return "Alta";
                case "Very High": return "Muy alta";
                case "Ultra": return "Ultra";
                case "Mobile": return "Ligera";
                case "PC": return "Alta";
                default: return n;
            }
        }

        /// <summary>
        /// Ventana de opciones encima de `padre`. `alCerrar` se llama al pulsar VOLVER
        /// (o desde fuera, con Esc, destruyendo la ventana devuelta).
        /// </summary>
        public static RectTransform Ventana(Transform padre, Action alCerrar)
        {
            var raiz = UI.Grupo(padre, "Opciones");
            UI.Fondo(raiz, Datos.C(0, 0, 0, 140));
            var m = UI.Marco(raiz, 0, 0, 0.82f, 0.7f);
            UI.Titulo(m, "OPCIONES", 0, 0.29f, 1.6f, 0, 0.8f);
            UI.Separador(m, 0, 0.235f, 0.5f);

            float xEtiqueta = -0.36f, xControl = 0.15f, wControl = 0.4f;
            float y = 0.165f;
            const float paso = 0.085f;

            void Fila(string etiqueta) => UI.Texto(m, etiqueta, xEtiqueta, y, 0.85f, UI.TEXTO, -1, 0.3f);

            Fila("Volumen general");
            var pctG = UI.Texto(m, "", 0.375f, y, 0.75f, UI.TEXTO_SUAVE, 1, 0.08f);
            void PctG(float v) => pctG.text = Mathf.RoundToInt(v * 100) + "%";
            UI.Deslizador(m, xControl - 0.03f, y, wControl - 0.08f, VolumenGeneral, v => { VolumenGeneral = v; PctG(v); Aplicar(); });
            PctG(VolumenGeneral);
            y -= paso;

            Fila("Efectos de sonido");
            var pctE = UI.Texto(m, "", 0.375f, y, 0.75f, UI.TEXTO_SUAVE, 1, 0.08f);
            void PctE(float v) => pctE.text = Mathf.RoundToInt(v * 100) + "%";
            UI.Deslizador(m, xControl - 0.03f, y, wControl - 0.08f, VolumenEfectos, v => { VolumenEfectos = v; PctE(v); Aplicar(); Sonidos.Play("gold"); });
            PctE(VolumenEfectos);
            y -= paso;

            Fila("Calidad gráfica");
            var nombres = QualitySettings.names;
            var traducidos = new string[nombres.Length];
            for (int i = 0; i < nombres.Length; i++) traducidos[i] = NombreCalidad(nombres[i]);
            UI.Selector(m, xControl, y, wControl, traducidos, QualitySettings.GetQualityLevel(), i => { Calidad = i; Aplicar(); });
            y -= paso;

            string[] siNo = { "No", "Sí" };
            Fila("Pantalla completa");
            UI.Selector(m, xControl, y, wControl, siNo, PantallaCompleta ? 1 : 0, i => { PantallaCompleta = i == 1; Aplicar(); });
            y -= paso;

            Fila("Ayuda de controles");
            UI.Selector(m, xControl, y, wControl, siNo, MostrarAyuda ? 1 : 0, i => { MostrarAyuda = i == 1; Cambio?.Invoke(); });

            UI.Boton(m, "VOLVER", 0, -0.27f, 0.3f, 0.07f, UI.BTN, () =>
            {
                Guardar();
                UnityEngine.Object.Destroy(raiz.gameObject);
                alCerrar?.Invoke();
            }, 0.85f);
            UI.Animar(m);
            return raiz;
        }

        /// <summary>Se dispara cuando cambia algo que la interfaz en pantalla debe reflejar (p. ej. la ayuda).</summary>
        public static event Action Cambio;
    }
}
