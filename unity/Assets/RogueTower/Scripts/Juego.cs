// Arranque del juego, menús (principal, dificultad, campaña, opciones), árbol de habilidades y ambiente.
// No hace falta montar nada en la escena: al pulsar Play se crea todo por código.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RogueTower
{
    public class Juego : MonoBehaviour
    {
        public static Juego Instancia { get; private set; }
        CamaraRTS camara;
        Partida partida;
        RectTransform pantalla;
        bool enHabilidades;

        // Estado del menú principal (para que Esc sepa qué cerrar)
        readonly Dictionary<string, RectTransform> paginas = new Dictionary<string, RectTransform>();
        string paginaActual;
        RectTransform ventanaOpciones, ventanaConfirmar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (Instancia != null || FindAnyObjectByType<Juego>() != null) return;
            new GameObject("RogueTower").AddComponent<Juego>();
        }

        void Awake()
        {
            Instancia = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 120;
            Perfil.Cargar();
            Sonidos.Crear(gameObject);
            Opciones.Cargar();
            UI.Iniciar();
            camara = CamaraRTS.Crear();
            Ambiente.Aplicar(false, camara.cam);
            MostrarMenu();
        }

        void Update()
        {
            if (!Entrada.Bajada(Tecla.Escape)) return;
            if (partida != null) { partida.Escape(); return; }
            Sonidos.Play("click");
            if (enHabilidades) { MostrarMenu(); return; }
            if (ventanaConfirmar != null) { Destroy(ventanaConfirmar.gameObject); ventanaConfirmar = null; return; }
            if (ventanaOpciones != null) { Opciones.Guardar(); Destroy(ventanaOpciones.gameObject); ventanaOpciones = null; return; }
            if (paginaActual != null && paginaActual != "principal") { MostrarPagina("principal"); return; }
            PreguntarSalir();
        }

        void Limpiar()
        {
            if (pantalla != null) Destroy(pantalla.gameObject);
            pantalla = null;
            enHabilidades = false;
            paginas.Clear();
            paginaActual = null;
            ventanaOpciones = ventanaConfirmar = null;
        }

        public static void SalirDelJuego()
        {
            Opciones.Guardar();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void PreguntarSalir()
        {
            if (pantalla == null || ventanaConfirmar != null) return;
            ventanaConfirmar = UI.Confirmar(pantalla, "¿Salir del juego?", "Tu progreso ya está guardado.", "SALIR", SalirDelJuego,
                                            () => ventanaConfirmar = null);
        }

        void AbrirOpciones()
        {
            if (pantalla == null || ventanaOpciones != null) return;
            ventanaOpciones = Opciones.Ventana(pantalla, () => ventanaOpciones = null);
        }

        void MostrarPagina(string nombre)
        {
            paginaActual = nombre;
            foreach (var kv in paginas)
            {
                bool activa = kv.Key == nombre;
                kv.Value.gameObject.SetActive(activa);
            }
        }

        /// <summary>Fondo común de las pantallas de menú: la ilustración con un velo oscuro.</summary>
        static void FondoMenu(RectTransform padre, bool velo)
        {
            var fondo = Resources.Load<Texture2D>("menu");
            if (fondo != null)
            {
                UI.Imagen(padre, fondo);
                UI.Fondo(padre, Datos.C(10, 6, 2, (byte)(velo ? 190 : 70))).raycastTarget = false;
            }
            else UI.Fondo(padre, UI.BG);
            // Degradado oscuro a la izquierda (donde va la columna de botones) y abajo
            UI.Degradado(padre, Datos.C(14, 9, 4, 235), true);
            var abajo = UI.Degradado(padre, Datos.C(0, 0, 0, 150), false).rectTransform;
            abajo.localScale = new Vector3(1, -1, 1);
        }

        // ---------------- Menú principal ----------------
        public void MostrarMenu()
        {
            Limpiar();
            partida = null;
            camara.activa = false;
            var p = Perfil.Actual;
            pantalla = UI.Grupo(UI.Raiz, "Menu");
            FondoMenu(pantalla, false);

            float izq = -Mathf.Min(UI.Aspecto, 2.2f) / 2f, der = -izq;
            float col = izq + 0.38f;           // centro de la columna de botones
            const float BW = 0.46f, BH = 0.078f, PASO = 0.094f;

            // Cabecera
            UI.Titulo(pantalla, "ROGUE TOWER", col, 0.36f, 2.9f, 0, 1f);
            UI.Texto(pantalla, "3D  ·  MASTER EDITION", col, 0.275f, 1f, UI.PERGAMINO, 0, 0.8f).fontStyle = FontStyle.Bold;
            UI.Separador(pantalla, col, 0.235f, 0.5f);
            UI.Chip(pantalla, "Oro global  " + p.oro_global, der - 0.04f, 0.455f, 0.3f, UI.ORO, 1);
            UI.Texto(pantalla, "Cámara: WASD mover  ·  clic derecho girar  ·  rueda zoom", der - 0.04f, -0.465f, 0.6f, UI.TEXTO_SUAVE, 1, 1.2f);

            Button Boton(Transform padre, string texto, float y, Color32 color, System.Action accion, bool activo = true, float esc = 0.85f)
            {
                var b = UI.Boton(padre, texto, col, y, BW, BH, color, activo ? accion : null, esc);
                if (!activo) UI.Desactivar(b);
                return b;
            }

            // Página principal
            var principal = UI.Grupo(pantalla, "Principal");
            float y = 0.15f;
            Boton(principal, "JUGAR", y, UI.BTN_VERDE, () => MostrarPagina("dificultad"), true, 1f); y -= PASO;
            Boton(principal, "CAMPAÑA", y, UI.BTN, () => MostrarPagina("campana")); y -= PASO;
            Boton(principal, "ÁRBOL DE HABILIDADES", y, UI.BTN, MostrarHabilidades); y -= PASO;
            Boton(principal, "OPCIONES", y, UI.BTN, AbrirOpciones); y -= PASO + 0.03f;
            Boton(principal, "SALIR", y, UI.BTN_ROJO, PreguntarSalir);
            paginas["principal"] = principal;

            // Dificultad (modo infinito)
            var dif = UI.Grupo(pantalla, "Dificultad");
            UI.Texto(dif, "MODO INFINITO  ·  ELIGE DIFICULTAD", col, 0.175f, 0.85f, UI.PERGAMINO, 0, 0.6f).fontStyle = FontStyle.Bold;
            y = 0.095f;
            Boton(dif, "FÁCIL\n<size=17>Un solo camino hacia el castillo</size>", y, UI.BTN_VERDE, () => IniciarPartida("infinito", 1, "facil")); y -= PASO;
            Boton(dif, "MEDIO\n<size=17>Dos caminos que se unen</size>", y, UI.BTN, () => IniciarPartida("infinito", 1, "medio")); y -= PASO;
            Boton(dif, "DIFÍCIL\n<size=17>Tres caminos a la vez</size>", y, UI.BTN_ROJO, () => IniciarPartida("infinito", 1, "dificil")); y -= PASO + 0.03f;
            Boton(dif, "VOLVER", y, UI.BTN_GRIS, () => MostrarPagina("principal"));
            paginas["dificultad"] = dif;

            // Campaña
            var camp = UI.Grupo(pantalla, "Campana");
            UI.Texto(camp, "CAMPAÑA", col, 0.175f, 0.85f, UI.PERGAMINO, 0, 0.6f).fontStyle = FontStyle.Bold;
            y = 0.105f;
            for (int i = 0; i < 5; i++)
            {
                int nivel = i + 1;
                bool abierto = nivel <= p.niveles_desbloqueados;
                string texto = abierto
                    ? $"{nivel}. {Caminos.NombreNivel(nivel)}\n<size=16>{Caminos.OleadasNivel(nivel)} oleadas</size>"
                    : $"{nivel}. BLOQUEADO\n<size=16>Supera el nivel {nivel - 1}</size>";
                Boton(camp, texto, y, UI.BTN, () => IniciarPartida("campana", nivel, "facil"), abierto, 0.72f);
                y -= 0.085f;
            }
            Boton(camp, "VOLVER", y - 0.02f, UI.BTN_GRIS, () => MostrarPagina("principal"));
            paginas["campana"] = camp;

            MostrarPagina("principal");
        }

        void IniciarPartida(string modo, int nivel, string dificultad)
        {
            Limpiar();
            partida = Partida.Crear(modo, nivel, dificultad, camara);
        }

        /// <summary>Empieza otra partida directamente (botón Reiniciar/Reintentar).</summary>
        public void NuevaPartida(string modo, int nivel, string dificultad) => IniciarPartida(modo, nivel, dificultad);

        // ---------------- Árbol de habilidades ----------------
        void MostrarHabilidades()
        {
            Limpiar();
            enHabilidades = true;
            pantalla = UI.Grupo(UI.Raiz, "Habilidades");
            FondoMenu(pantalla, true);
            float izq = -Mathf.Min(UI.Aspecto, 2.2f) / 2f, der = -izq;
            UI.Titulo(pantalla, "ÁRBOL DE HABILIDADES", 0, 0.445f, 1.9f);
            var txtOro = UI.Chip(pantalla, "", der - 0.04f, 0.455f, 0.26f, UI.ORO, 1);
            UI.Boton(pantalla, "VOLVER", izq + 0.12f, 0.455f, 0.18f, 0.058f, UI.BTN_GRIS, MostrarMenu, 0.75f);
            UI.Marco(pantalla, 0, -0.035f, Mathf.Min(UI.Aspecto, 2.2f) - 0.04f, 0.8f, Datos.C(24, 16, 9, 200));
            var nodos = UI.Grupo(pantalla, "Nodos");
            float xTitulos = -Mathf.Min(UI.Aspecto, 1.9f) / 2 + 0.04f;

            void Refrescar()
            {
                foreach (Transform h in nodos) Destroy(h.gameObject);
                var p = Perfil.Actual;
                txtOro.text = "Oro  " + p.oro_global;
                for (int fi = 0; fi < Datos.RAMAS.Length; fi++)
                {
                    string key = Datos.RAMAS[fi];
                    float y = 0.31f - fi * 0.104f;
                    bool bloqueada = Bloqueada(key, p);
                    var titulo = UI.Texto(nodos, Datos.TITULOS[key], xTitulos, y, 0.85f, bloqueada ? Datos.C(140, 130, 120) : UI.PERGAMINO, -1, 0.4f);
                    titulo.fontStyle = FontStyle.Bold;
                    int nivel = p.mejoras.Get(key);
                    var fila = Datos.Arboles[key];
                    float sep = fila.Length <= 3 ? 0.42f : 0.26f, bw = fila.Length <= 3 ? 0.38f : 0.245f;
                    for (int ci = 0; ci < fila.Length; ci++)
                    {
                        var nodo = fila[ci];
                        float x = -0.38f + ci * sep;
                        string estado = bloqueada ? "BLOQUEADO" : ci < nivel ? "COMPRADO" : ci == nivel ? "DISPONIBLE" : "BLOQUEADO";
                        Color32 col = estado == "COMPRADO" ? Datos.C(46, 96, 40) : estado == "DISPONIBLE" ? UI.BTN : Datos.C(40, 30, 24);
                        bool puede = p.oro_global >= nodo.costo;
                        string extra = estado == "COMPRADO" ? "  · OK" : estado == "DISPONIBLE" ? "  $" + nodo.costo : "";
                        string k = key;
                        string texto = nodo.nombre + extra + "\n<size=" + (fila.Length <= 3 ? 14 : 12) + ">" + nodo.desc + "</size>";
                        var b = UI.Boton(nodos, texto, x, y, bw, 0.092f, col,
                                         estado == "DISPONIBLE" && puede ? () => { Comprar(k, nodo); Refrescar(); } : (System.Action)null,
                                         fila.Length <= 3 ? 0.56f : 0.46f);
                        if (estado == "BLOQUEADO") UI.TextoBoton(b, texto, Datos.C(130, 122, 112));
                        else if (estado == "DISPONIBLE" && !puede) UI.TextoBoton(b, texto, Datos.C(220, 160, 150));
                    }
                }
            }
            Refrescar();
        }

        static bool Bloqueada(string key, Perfil p)
        {
            int m = p.mejoras.torres;
            return (key == "upg_veneno" && m < 3) || (key == "upg_fuego" && m < 4) || (key == "upg_arcana" && m < 5);
        }

        static void Comprar(string key, NodoMejora nodo)
        {
            var p = Perfil.Actual;
            if (p.oro_global < nodo.costo) return;
            p.oro_global -= nodo.costo;
            p.mejoras.Subir(key);
            p.Guardar();
            Sonidos.Play("buy_upgrade");
        }
    }
}
