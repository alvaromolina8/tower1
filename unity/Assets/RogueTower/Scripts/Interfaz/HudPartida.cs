// HUD de la partida (port de GameUI) y menú de pausa (Esc).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RogueTower
{
    public class HudPartida
    {
        readonly Partida s;
        readonly RectTransform root;
        readonly Text txtOro, txtMana, txtVida, txtOleada, txtSel, txtAyuda;
        readonly Button btnPausa, btnVel, btnUp;
        readonly Dictionary<string, Button> botones = new Dictionary<string, Button>();
        readonly Dictionary<string, Vector2> posBase = new Dictionary<string, Vector2>();
        readonly RectTransform panelSel, bossUI, bossFill, endUI, barra, ayuda, marcaPausa;
        RectTransform anuncio;
        Text anuncioTxt;
        CanvasGroup anuncioAlfa;
        float anuncioHasta;
        (int, int, int, int, int?, bool) claveEstado = (-1, -1, -1, -1, null, false);
        bool? pausaPrev;
        (int, int, string) claveBotones = (-1, -1, "?");

        // Menú de pausa
        RectTransform pausa, opciones, confirmar;
        bool pausaAntes;
        public bool MenuAbierto => pausa != null;

        public HudPartida(Partida s)
        {
            this.s = s;
            root = UI.Grupo(UI.Raiz, "HUD");
            float izq = -Mathf.Min(UI.Aspecto, 2.2f) / 2f, der = -izq;

            // ---- Barra superior ----
            var sombraArriba = UI.Degradado(root, Datos.C(0, 0, 0, 130), false).rectTransform;
            sombraArriba.anchorMin = new Vector2(0, 0.86f);
            UI.Boton(root, "MENÚ", izq + 0.07f, 0.455f, 0.11f, 0.055f, UI.BTN, AbrirPausa, 0.7f);
            float x = izq + 0.14f;
            txtOro = UI.Chip(root, "", x, 0.455f, 0.21f, UI.ORO, -1); x += 0.22f;
            txtMana = UI.Chip(root, "", x, 0.455f, 0.18f, Datos.C(140, 200, 255), -1); x += 0.19f;
            txtVida = UI.Chip(root, "", x, 0.455f, 0.13f, Datos.C(255, 130, 120), -1); x += 0.14f;
            txtOleada = UI.Chip(root, "", x, 0.455f, 0.19f, UI.TEXTO, -1);

            btnVel = UI.Boton(root, "x1", der - 0.05f, 0.455f, 0.07f, 0.055f, UI.BTN, () =>
            {
                s.speed = s.speed == 1 ? 2 : 1;
                UI.TextoBoton(btnVel, "x" + s.speed);
            }, 0.75f);
            btnPausa = UI.Boton(root, "II", der - 0.13f, 0.455f, 0.07f, 0.055f, UI.BTN, () => s.paused = !s.paused, 0.8f);

            // Cartel "PAUSA" (pausa con ESPACIO, sin menú)
            marcaPausa = UI.Marco(root, 0, 0.36f, 0.34f, 0.07f, Datos.C(28, 20, 12, 220), false);
            UI.Texto(marcaPausa, "EN PAUSA  ·  ESPACIO", 0, 0, 0.8f, UI.TEXTO, 0, 0.34f).fontStyle = FontStyle.Bold;
            marcaPausa.gameObject.SetActive(false);

            // ---- Ayuda de controles ----
            ayuda = UI.Grupo(root, "Ayuda");
            txtAyuda = UI.Texto(ayuda, "WASD mover  ·  Clic der. rotar  ·  Rueda zoom  ·  ESPACIO pausa  ·  ESC menú  ·  Clic en zona oscura: comprarla",
                                0, -0.355f, 0.62f, Datos.C(230, 225, 215), 0, 2f);
            ayuda.gameObject.SetActive(Opciones.MostrarAyuda);
            Opciones.Cambio += AlCambiarOpciones;

            // ---- Barra de compra de torres ----
            var p = Perfil.Actual;
            var combate = Datos.TorresCombateDesbloqueadas(p);
            var economia = Datos.TorresEconomiaDesbloqueadas(p);
            const float ancho = 0.136f;
            float gap = economia.Count > 0 ? 0.035f : 0f;
            float total = (combate.Count + economia.Count - 1) * ancho + gap;
            x = -total / 2;
            barra = UI.Grupo(root, "Barra");
            UI.Marco(barra, 0, -0.44f, total + 0.18f, 0.135f);
            if (economia.Count > 0)
                UI.Panel(barra, x + (combate.Count - 0.5f) * ancho + gap / 2, -0.44f, 0.004f, 0.1f, UI.BORDE);
            var todos = new List<string>(combate);
            todos.AddRange(economia);
            foreach (var tipo in todos)
            {
                if (economia.Count > 0 && tipo == economia[0]) x += gap;
                var d = Datos.Torres[tipo];
                string extra = d.costoMana > 0 ? " +" + d.costoMana + "M" : "";
                string t = tipo;
                var b = UI.Boton(barra, d.nombre + "\n$" + d.costo + extra, x, -0.44f, 0.126f, 0.09f, d.colorSide, () => s.ElegirTorre(t), 0.52f);
                botones[tipo] = b;
                posBase[tipo] = ((RectTransform)b.transform).anchoredPosition;
                x += ancho;
            }

            // ---- Panel de mejora (torre seleccionada) ----
            panelSel = UI.Grupo(root, "PanelSeleccion");
            UI.Marco(panelSel, 0, -0.43f, 1.15f, 0.11f);
            txtSel = UI.Texto(panelSel, "", -0.35f, -0.43f, 0.95f, UI.TEXTO, 0, 0.4f);
            txtSel.fontStyle = FontStyle.Bold;
            btnUp = UI.Boton(panelSel, "MEJORAR", 0, -0.43f, 0.24f, 0.07f, UI.BTN_MEJORA, s.MejorarSeleccionada, 0.75f);
            UI.Texto(panelSel, "ESC o clic en el suelo: cancelar", 0.35f, -0.43f, 0.62f, UI.TEXTO_SUAVE, 0, 0.4f);
            panelSel.gameObject.SetActive(false);

            // ---- Barra del jefe ----
            bossUI = UI.Grupo(root, "Jefe");
            UI.Titulo(bossUI, "¡¡REY OGRO!!", 0, 0.405f, 1.2f).color = Datos.C(235, 70, 60);
            UI.Marco(bossUI, 0, 0.365f, 0.56f, 0.034f, Datos.C(40, 8, 6, 230), false);
            var fill = UI.Panel(bossUI, -0.265f, 0.365f, 0.53f, 0.016f, Datos.C(210, 30, 24));
            bossFill = fill.rectTransform;
            bossFill.pivot = new Vector2(0, 0.5f);
            bossFill.anchoredPosition = new Vector2(-0.265f * UI.ALTO_REF, 0.365f * UI.ALTO_REF);
            bossUI.gameObject.SetActive(false);

            endUI = UI.Grupo(root, "Fin");
            endUI.gameObject.SetActive(false);
            MarcarEleccion();
        }

        void AlCambiarOpciones()
        {
            if (ayuda != null) ayuda.gameObject.SetActive(Opciones.MostrarAyuda);
        }

        public void Anunciar(string texto)
        {
            if (anuncio != null) Object.Destroy(anuncio.gameObject);
            float w = Mathf.Clamp(texto.Length * 0.028f + 0.2f, 0.5f, 1.7f);
            anuncio = UI.Marco(root, 0, 0.27f, w, 0.1f, Datos.C(28, 20, 12, 215));
            anuncioTxt = UI.Titulo(anuncio, texto, 0, 0, 1.3f, 0, w);
            anuncioAlfa = anuncio.gameObject.AddComponent<CanvasGroup>();
            anuncioAlfa.blocksRaycasts = false;
            UI.Animar(anuncio);
            anuncioHasta = Time.unscaledTime + 2.8f;
        }

        public void MarcarEleccion()
        {
            foreach (var kv in botones)
            {
                bool sel = kv.Key == s.towerChoice;
                ((RectTransform)kv.Value.transform).anchoredPosition = posBase[kv.Key] + (sel ? new Vector2(0, 0.016f * UI.ALTO_REF) : Vector2.zero);
            }
            claveBotones = (-1, -1, "?");
            PintarBotones();
        }

        void PintarBotones()
        {
            var clave = (s.money, s.mana, s.towerChoice);
            if (clave == claveBotones) return;
            claveBotones = clave;
            foreach (var kv in botones)
            {
                var d = Datos.Torres[kv.Key];
                bool afford = s.money >= d.costo && s.mana >= d.costoMana;
                UI.PintarBoton(kv.Value, kv.Key == s.towerChoice ? d.colorTop : afford ? d.colorSide : Datos.C(52, 46, 40));
                var t = kv.Value.GetComponentInChildren<Text>();
                if (t != null) t.color = afford || kv.Key == s.towerChoice ? (Color)UI.TEXTO : Datos.C(160, 150, 140);
            }
        }

        public void RefrescarSeleccion()
        {
            var t = s.selected;
            panelSel.gameObject.SetActive(t != null);
            barra.gameObject.SetActive(t == null);
            if (t == null) return;
            int cost = t.CostoMejora;
            string info = t.stats.EsRecurso ? "" : "  ·  Daño " + t.damage;
            txtSel.text = t.stats.nombre + "  Nv " + t.level + info;
            UI.TextoBoton(btnUp, "MEJORAR  $" + cost);
            UI.PintarBoton(btnUp, s.money >= cost ? UI.BTN_MEJORA : UI.BTN_GRIS);
        }

        public void Refrescar()
        {
            var clave = (s.money, s.mana, s.lives, s.wave, s.maxWaves, s.paused);
            if (clave != claveEstado)
            {
                claveEstado = clave;
                txtOro.text = "Oro  " + s.money + " / " + s.capOro;
                txtMana.text = "Maná  " + s.mana + " / " + s.capMana;
                txtVida.text = "Vida  " + s.lives;
                txtOleada.text = "Oleada  " + s.wave + (s.maxWaves.HasValue ? " / " + s.maxWaves.Value : "");
            }
            PintarBotones();
            if (s.selected != null) RefrescarSeleccion();
            if (pausaPrev != s.paused)
            {
                pausaPrev = s.paused;
                UI.TextoBoton(btnPausa, s.paused ? ">" : "II");
            }
            marcaPausa.gameObject.SetActive(s.paused && !MenuAbierto && s.state == "JUGANDO");
            var jefe = s.bossTarget;
            if (jefe != null && !jefe.Muerto)
            {
                bossUI.gameObject.SetActive(true);
                bossFill.localScale = new Vector3(Mathf.Max(0f, jefe.health / jefe.maxHealth), 1, 1);
            }
            else bossUI.gameObject.SetActive(false);
            if (anuncio != null)
            {
                float ahora = Time.unscaledTime;
                if (ahora > anuncioHasta) { Object.Destroy(anuncio.gameObject); anuncio = null; }
                else if (anuncioAlfa != null)
                    anuncioAlfa.alpha = Mathf.Clamp01((anuncioHasta - ahora) / 0.5f); // se desvanece al final
            }
        }

        // ---------------- Fin de partida ----------------
        public void MostrarFin()
        {
            CerrarPausa();
            endUI.gameObject.SetActive(true);
            UI.Fondo(endUI, Datos.C(0, 0, 0, 170));
            bool gano = s.state == "VICTORIA";
            var m = UI.Marco(endUI, 0, 0, 0.7f, 0.48f);
            var titulo = UI.Titulo(m, gano ? "¡VICTORIA!" : "DERROTA", 0, 0.16f, 2.3f, 0, 0.7f);
            titulo.color = gano ? Datos.C(140, 255, 120) : Datos.C(255, 96, 86);
            UI.Separador(m, 0, 0.085f, 0.46f);
            UI.Texto(m, "Oleada alcanzada: " + s.wave + (s.maxWaves.HasValue ? " / " + s.maxWaves.Value : ""), 0, 0.035f, 0.95f, UI.TEXTO);
            UI.Texto(m, "Oro conseguido: " + s.goldEarned, 0, -0.025f, 1.1f, UI.ORO).fontStyle = FontStyle.Bold;
            UI.Boton(m, gano ? "JUGAR OTRA VEZ" : "REINTENTAR", -0.155f, -0.15f, 0.28f, 0.075f, UI.BTN_VERDE, s.Reiniciar, 0.8f);
            UI.Boton(m, "MENÚ PRINCIPAL", 0.155f, -0.15f, 0.28f, 0.075f, UI.BTN, s.Salir, 0.8f);
            UI.Animar(m);
            Sonidos.Play(gano ? "buy_upgrade" : "boss_spawn");
        }

        // ---------------- Menú de pausa ----------------
        public void AbrirPausa()
        {
            if (pausa != null || s.state != "JUGANDO") return;
            pausaAntes = s.paused;
            s.paused = true;
            s.Camara.activa = false;
            pausa = UI.Grupo(root, "Pausa");
            UI.Fondo(pausa, Datos.C(0, 0, 0, 150));
            var m = UI.Marco(pausa, 0, 0, 0.52f, 0.7f);
            UI.Titulo(m, "PAUSA", 0, 0.27f, 2f, 0, 0.5f);
            string modo = s.modo == "campana" ? "Campaña · Nivel " + s.nivel : "Modo infinito · " + NombreDificultad(s.dificultad);
            UI.Texto(m, modo, 0, 0.2f, 0.72f, UI.TEXTO_SUAVE, 0, 0.5f);
            UI.Separador(m, 0, 0.165f, 0.36f);
            const float w = 0.38f, h = 0.072f;
            UI.Boton(m, "CONTINUAR", 0, 0.1f, w, h, UI.BTN_VERDE, CerrarPausa, 0.85f);
            UI.Boton(m, "OPCIONES", 0, 0.015f, w, h, UI.BTN, AbrirOpciones, 0.85f);
            UI.Boton(m, "REINICIAR PARTIDA", 0, -0.07f, w, h, UI.BTN, () =>
                confirmar = UI.Confirmar(pausa, "¿Reiniciar la partida?", "Se guarda el oro conseguido hasta ahora.", "REINICIAR", s.Reiniciar), 0.85f);
            UI.Boton(m, "MENÚ PRINCIPAL", 0, -0.155f, w, h, UI.BTN, () =>
                confirmar = UI.Confirmar(pausa, "¿Volver al menú?", "Se guarda el oro conseguido hasta ahora.", "SALIR AL MENÚ", s.Salir), 0.85f);
            UI.Boton(m, "SALIR DEL JUEGO", 0, -0.255f, w, h, UI.BTN_ROJO, () =>
                confirmar = UI.Confirmar(pausa, "¿Salir del juego?", "Se guarda el oro conseguido hasta ahora.", "SALIR", Juego.SalirDelJuego), 0.85f);
            UI.Animar(m);
        }

        void AbrirOpciones()
        {
            if (pausa == null) return;
            opciones = Opciones.Ventana(pausa, () => opciones = null);
        }

        public void CerrarPausa()
        {
            if (pausa == null) return;
            Object.Destroy(pausa.gameObject);
            pausa = opciones = confirmar = null;
            s.paused = pausaAntes;
            s.Camara.activa = true;
        }

        /// <summary>Esc: cierra lo que esté abierto encima. Devuelve false si no había nada.</summary>
        public bool Escape()
        {
            if (pausa == null) return false;
            if (confirmar != null) { Object.Destroy(confirmar.gameObject); confirmar = null; }
            else if (opciones != null) { Opciones.Guardar(); Object.Destroy(opciones.gameObject); opciones = null; }
            else CerrarPausa();
            Sonidos.Play("click");
            return true;
        }

        static string NombreDificultad(string d) => d == "facil" ? "Fácil" : d == "medio" ? "Medio" : d == "dificil" ? "Difícil" : d;

        public void Destruir()
        {
            Opciones.Cambio -= AlCambiarOpciones;
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
