// Arranque del juego, menús (principal, dificultad, campaña), árbol de habilidades y ambiente.
// No hace falta montar nada en la escena: al pulsar Play se crea todo por código.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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
            UI.Iniciar();
            camara = CamaraRTS.Crear();
            Ambiente.Aplicar(false, camara.cam);
            MostrarMenu();
        }

        void Update()
        {
            if (!Entrada.Bajada(Tecla.Escape)) return;
            if (partida != null) partida.Salir();
            else if (enHabilidades) MostrarMenu();
            else Salir();
        }

        void Limpiar()
        {
            if (pantalla != null) Destroy(pantalla.gameObject);
            pantalla = null;
            enHabilidades = false;
        }

        static void Salir()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- Menú principal ----------------
        public void MostrarMenu()
        {
            Sonidos.Play("click");
            Limpiar();
            partida = null;
            camara.activa = false;
            var p = Perfil.Actual;
            pantalla = UI.Grupo(UI.Raiz, "Menu");
            var fondo = Resources.Load<Texture2D>("menu");
            if (fondo != null)
            {
                UI.Imagen(pantalla, fondo);
                UI.Fondo(pantalla, Datos.C(0, 0, 0, 120)).raycastTarget = false;
            }
            else UI.Fondo(pantalla, UI.BG);
            UI.Texto(pantalla, "ROGUE TOWER 3D", 0.002f, 0.348f, 2.6f, Datos.C(0, 0, 0));
            UI.Texto(pantalla, "ROGUE TOWER 3D", 0, 0.35f, 2.6f, UI.BORDE);
            UI.Texto(pantalla, "MASTER EDITION — cámara libre: WASD + clic derecho + rueda", 0, 0.27f, 0.9f, Datos.C(200, 190, 170));
            float ar = (float)Screen.width / Mathf.Max(1, Screen.height);
            UI.Texto(pantalla, "Oro Global: " + p.oro_global, -Mathf.Min(ar, 2.2f) / 2 + 0.04f, 0.45f, 1.2f, UI.ORO, -1);

            var paginas = new Dictionary<string, RectTransform>();
            void Mostrar(string nombre)
            {
                Sonidos.Play("click");
                foreach (var kv in paginas) kv.Value.gameObject.SetActive(kv.Key == nombre);
            }
            Button Boton(Transform padre, string texto, float y, System.Action accion, bool activo = true)
            {
                var b = UI.Boton(padre, texto, 0, y, 0.42f, 0.075f, activo ? UI.BTN : Datos.C(30, 20, 10), activo ? accion : null);
                if (!activo) { b.interactable = false; UI.TextoBoton(b, texto, Datos.C(120, 120, 120)); }
                return b;
            }

            var principal = UI.Grupo(pantalla, "Principal");
            Boton(principal, "MODO INFINITO", 0.14f, () => Mostrar("dificultad"));
            Boton(principal, "CAMPAÑA", 0.03f, () => Mostrar("campana"));
            Boton(principal, "SKILL TREE", -0.08f, MostrarHabilidades);
            Boton(principal, "SALIR", -0.32f, Salir);
            paginas["principal"] = principal;

            var dif = UI.Grupo(pantalla, "Dificultad");
            UI.Texto(dif, "SELECCIONA DIFICULTAD", 0, 0.18f, 1.4f, UI.TEXTO);
            Boton(dif, "FÁCIL", 0.08f, () => IniciarPartida("infinito", 1, "facil"));
            Boton(dif, "MEDIO", -0.03f, () => IniciarPartida("infinito", 1, "medio"));
            Boton(dif, "DIFÍCIL", -0.14f, () => IniciarPartida("infinito", 1, "dificil"));
            Boton(dif, "VOLVER", -0.32f, () => Mostrar("principal"));
            paginas["dificultad"] = dif;

            var camp = UI.Grupo(pantalla, "Campana");
            for (int i = 0; i < 5; i++)
            {
                int nivel = i + 1;
                bool abierto = nivel <= p.niveles_desbloqueados;
                Boton(camp, abierto ? $"Nivel {nivel}: {Caminos.NombreNivel(nivel)}" : "BLOQUEADO", 0.16f - i * 0.09f,
                      () => IniciarPartida("campana", nivel, "facil"), abierto);
            }
            Boton(camp, "VOLVER", -0.36f, () => Mostrar("principal"));
            paginas["campana"] = camp;

            foreach (var kv in paginas) kv.Value.gameObject.SetActive(kv.Key == "principal");
        }

        void IniciarPartida(string modo, int nivel, string dificultad)
        {
            Limpiar();
            partida = Partida.Crear(modo, nivel, dificultad, camara);
        }

        // ---------------- Árbol de habilidades ----------------
        void MostrarHabilidades()
        {
            Limpiar();
            enHabilidades = true;
            pantalla = UI.Grupo(UI.Raiz, "Habilidades");
            UI.Fondo(pantalla, UI.BG);
            UI.Texto(pantalla, "ÁRBOL DE HABILIDADES", 0, 0.45f, 2f, UI.BORDE);
            var txtOro = UI.Texto(pantalla, "", 0, 0.39f, 1.1f, UI.ORO);
            UI.Boton(pantalla, "VOLVER AL MENÚ", 0, -0.45f, 0.3f, 0.06f, UI.BTN, MostrarMenu);
            var nodos = UI.Grupo(pantalla, "Nodos");
            float ar = (float)Screen.width / Mathf.Max(1, Screen.height);
            float izq = -Mathf.Min(ar, 1.9f) / 2 + 0.03f;

            void Refrescar()
            {
                foreach (Transform h in nodos) Destroy(h.gameObject);
                var p = Perfil.Actual;
                txtOro.text = "Oro: " + p.oro_global;
                for (int fi = 0; fi < Datos.RAMAS.Length; fi++)
                {
                    string key = Datos.RAMAS[fi];
                    float y = 0.31f - fi * 0.104f;
                    bool bloqueada = Bloqueada(key, p);
                    UI.Texto(nodos, Datos.TITULOS[key], izq, y, 0.85f, bloqueada ? Datos.C(140, 140, 140) : UI.TEXTO, -1, 0.4f);
                    int nivel = p.mejoras.Get(key);
                    var fila = Datos.Arboles[key];
                    float sep = fila.Length <= 3 ? 0.42f : 0.26f, bw = fila.Length <= 3 ? 0.38f : 0.245f;
                    for (int ci = 0; ci < fila.Length; ci++)
                    {
                        var nodo = fila[ci];
                        float x = -0.38f + ci * sep;
                        string estado = bloqueada ? "BLOQUEADO" : ci < nivel ? "COMPRADO" : ci == nivel ? "DISPONIBLE" : "BLOQUEADO";
                        Color32 col = estado == "COMPRADO" ? Datos.C(30, 80, 30) : estado == "DISPONIBLE" ? UI.BTN : Datos.C(30, 20, 20);
                        bool puede = p.oro_global >= nodo.costo;
                        string extra = estado == "COMPRADO" ? "  [OK]" : estado == "DISPONIBLE" ? "  $" + nodo.costo : "";
                        string k = key;
                        var b = UI.Boton(nodos, nodo.nombre + extra + "\n" + nodo.desc, x, y, bw, 0.095f, col,
                                         estado == "DISPONIBLE" && puede ? () => { Comprar(k, nodo); Refrescar(); } : (System.Action)null,
                                         fila.Length <= 3 ? 0.52f : 0.42f);
                        if (estado == "BLOQUEADO") UI.TextoBoton(b, nodo.nombre + extra + "\n" + nodo.desc, Datos.C(130, 130, 130));
                        else if (estado == "DISPONIBLE" && !puede) UI.TextoBoton(b, nodo.nombre + extra + "\n" + nodo.desc, Datos.C(200, 150, 140));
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

    /// <summary>Sol, luz ambiente, niebla y cielo según el bioma (valores de visual3d.py).</summary>
    public static class Ambiente
    {
        static Light sol;

        public static void Aplicar(bool desierto, Camera cam)
        {
            if (sol == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sol = l; break; }
                if (sol == null) sol = new GameObject("Sol").AddComponent<Light>();
                Object.DontDestroyOnLoad(sol.gameObject);
                sol.type = LightType.Directional;
                sol.shadows = LightShadows.Soft;
                sol.shadowStrength = 0.55f;
            }
            // sol_dir de visual3d.py apunta HACIA el sol: la luz viaja en sentido contrario
            sol.transform.rotation = Quaternion.LookRotation(-new Vector3(-0.45f, 0.8f, -0.4f).normalized);
            sol.color = desierto ? new Color(1f, 0.89f, 0.72f) : new Color(1f, 0.93f, 0.81f);
            sol.intensity = 1.25f;
            RenderSettings.sun = sol;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = desierto ? new Color(0.62f, 0.62f, 0.68f) : new Color(0.55f, 0.63f, 0.77f);
            RenderSettings.ambientEquatorColor = desierto ? new Color(0.55f, 0.48f, 0.4f) : new Color(0.45f, 0.48f, 0.5f);
            RenderSettings.ambientGroundColor = desierto ? new Color(0.3f, 0.24f, 0.17f) : new Color(0.22f, 0.19f, 0.16f);
            var niebla = desierto ? new Color(0.90f, 0.83f, 0.70f) : new Color(0.62f, 0.76f, 0.92f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = niebla;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 190f;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = desierto ? new Color(232 / 255f, 212 / 255f, 178 / 255f) : new Color(158 / 255f, 194 / 255f, 235 / 255f);
            }
            QualitySettings.shadowDistance = 120f;
        }
    }
}
