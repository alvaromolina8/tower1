// Partida: oleadas, economía, colocación de torres y bucle de simulación a 60 ticks/s
// (port de GameSession y GameUI de juego3d.py).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RogueTower
{
    public class Partida : MonoBehaviour
    {
        public string modo, dificultad;
        public int nivel;
        public int? maxWaves;
        public Mapa mapa;
        public Niebla niebla;
        public Efectos efectos;
        public Transform raizEnemigos, raizTorres, raizProyectiles;

        public int money, mana, capOro, capMana, lives, wave, goldEarned;
        public readonly List<Enemigo> enemigos = new List<Enemigo>();
        public readonly List<Torre> torres = new List<Torre>();
        public readonly List<Proyectil> proyectiles = new List<Proyectil>();
        readonly HashSet<Vector2Int> celdasTorre = new HashSet<Vector2Int>();
        public string state = "JUGANDO";
        public bool paused;
        public int speed = 1;
        public string towerChoice;
        public Torre selected;
        public Enemigo bossTarget;
        int spawnTimer, enemiesRemaining;
        float acc;
        bool oroCobrado;

        HudPartida hud;
        Transform ghost;
        MeshRenderer ghostCube;
        Transform ghostAro;
        TextMesh ghostTxt;
        CamaraRTS camara;

        Nivel DatosNivel => modo == "campana" && Caminos.NIVELES.ContainsKey(nivel) ? Caminos.NIVELES[nivel] : null;

        public static Partida Crear(string modo, int nivel, string dificultad, CamaraRTS camara)
        {
            var p = new GameObject("Partida").AddComponent<Partida>();
            p.modo = modo; p.nivel = nivel; p.dificultad = dificultad; p.camara = camara;
            if (modo == "campana") p.maxWaves = Caminos.OleadasNivel(nivel);
            p.Iniciar();
            return p;
        }

        void Iniciar()
        {
            mapa = new Mapa(transform, modo, nivel, dificultad);
            niebla = new Niebla(transform, mapa);
            efectos = new Efectos(transform);
            raizEnemigos = Piezas.Nueva(transform, "Enemigos").transform;
            raizTorres = Piezas.Nueva(transform, "Torres").transform;
            raizProyectiles = Piezas.Nueva(transform, "Proyectiles").transform;
            Ambiente.Aplicar(mapa.esDesierto, camara.cam);

            money = DatosNivel?.oroInicial ?? 450;
            mana = 30; capOro = 2000; capMana = 100; lives = 20; wave = 1;

            // Fantasma de colocación
            ghost = Piezas.Nueva(transform, "Fantasma").transform;
            ghostCube = Piezas.P(ghost, Mallas.Cubo, new Vector3(0, 0.45f, 0), 0.9f, Datos.C(120, 255, 120, 120), true);
            ghostAro = Piezas.Nueva(ghost, new Vector3(0, 0.07f, 0)).transform;
            Piezas.P(ghostAro, Mallas.Disco, Vector3.zero, Vector3.one, Datos.C(255, 255, 255, 40), true);
            Piezas.P(ghostAro, Mallas.Aro, new Vector3(0, 0.01f, 0), Vector3.one, Datos.C(255, 255, 255, 140), true);
            var txt = Piezas.Nueva(ghost, new Vector3(0, 1.6f, 0));
            ghostTxt = txt.AddComponent<TextMesh>();
            ghostTxt.font = Materiales.Fuente;
            if (ghostTxt.font != null) txt.GetComponent<MeshRenderer>().sharedMaterial = ghostTxt.font.material;
            ghostTxt.fontSize = 64; ghostTxt.characterSize = 0.04f; ghostTxt.anchor = TextAnchor.MiddleCenter;
            ghostTxt.fontStyle = FontStyle.Bold;
            ghost.gameObject.SetActive(false);

            hud = new HudPartida(this);
            camara.activa = true;
            camara.Colocar(niebla.CentroInicial, 0, 55, 40);
            StartWave();
        }

        // ---------------- Oleadas ----------------
        void StartWave()
        {
            bossTarget = null;
            if (modo == "campana" && wave > maxWaves)
            {
                state = "VICTORIA";
                var p = Perfil.Actual;
                if (nivel == p.niveles_desbloqueados) p.niveles_desbloqueados++;
                CobrarOro();
                hud.MostrarFin();
                return;
            }
            enemiesRemaining = Datos.EnemigosEnOleada(wave, DatosNivel?.enemigosX ?? 1f);
            string texto = "OLEADA " + wave + (Datos.EsOleadaJefe(wave) ? "  ·  ¡JEFE!" : "");
            // Las oleadas múltiplo de 5 son solo de jefe: el enemigo nuevo aparece en la siguiente
            int debut = wave - 1 + (DatosNivel?.adelanto ?? 0);
            if (Datos.DEBUTS.TryGetValue(debut, out var nombre)) texto += "  ·  ¡Nuevo enemigo: " + nombre + "!";
            hud.Anunciar(texto);
        }

        string ElegirTipoEnemigo()
        {
            int w = wave + (DatosNivel?.adelanto ?? 0);
            if (Datos.EsOleadaJefe(wave)) return "boss";
            if (w < 3) return "goblin";
            var pool = new List<(string, float)> { ("goblin", 26), ("orco", 20) };
            if (w >= 6) { pool.Add(("goblin_armor", 11)); pool.Add(("orco_armor", 9)); pool.Add(("golem", 13)); }
            if (w >= 8) pool.Add(("golem_armor", 8));
            if (w >= 10) pool.Add(("lobo", 14));
            if (w >= 15) pool.Add(("chaman", 9));
            if (w >= 20) pool.Add(("caja_ogros", 10));
            if (w >= 25) pool.Add(("coloso", 8));
            if (w >= 30) pool.Add(("espectro", 10));
            if (w >= 35) pool.Add(("jinete", 10));
            if (w >= 40) pool.Add(("nigromante", 8));
            if (w >= 45) pool.Add(("dragoncillo", 8));
            if (w >= 50) pool.Add(("titan", 6));
            float total = 0;
            foreach (var (_, peso) in pool) total += peso;
            float r = Rnd.Uniforme(0, total);
            foreach (var (tipo, peso) in pool)
            {
                r -= peso;
                if (r <= 0) return tipo;
            }
            return "goblin";
        }

        void EnemigoMuerto(Enemigo e)
        {
            var p = Perfil.Actual;
            int reward = Datos.Recompensa(e.data, p);
            reward = Mathf.Max(0, Mathf.Min(reward, capOro - money));
            money += reward;
            goldEarned += reward;
            Sonidos.Play("gold");
            bool jefe = e.tipo.Contains("boss");
            if (e.VisibleEnNiebla)
            {
                efectos.AddTexto(e.Pos, "+$" + reward, UI.ORO);
                efectos.AddBurst(e.Pos + new Vector3(0, e.r, 0), UI.ORO, jefe ? 10 : 5);
            }
            if (e == bossTarget) bossTarget = null;
            enemigos.Remove(e);
            e.eliminado = true;
            // Al morir, algunos enemigos liberan a otros (caja de ogros, nigromante...)
            if (e.data.spawnTipo != null && state == "JUGANDO")
            {
                for (int i = 0; i < e.data.spawnCantidad; i++)
                    enemigos.Add(new Enemigo(this, e.data.spawnTipo, wave, e.path, e.waypoint,
                        new Vector2(e.Pos.x + Rnd.Uniforme(-0.5f, 0.5f), e.Pos.z + Rnd.Uniforme(-0.5f, 0.5f))));
                if (e.VisibleEnNiebla) efectos.AddTexto(e.Pos + new Vector3(0, 0.8f, 0), "¡Se liberan!", Datos.C(255, 190, 110));
            }
            e.Morir();
        }

        // ---------------- Bucle ----------------
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            mapa.Animar(dt);
            float t = Time.time;
            foreach (var torre in torres) torre.Animar(t);
            if (state != "JUGANDO") return;
            ActualizarFantasma();
            ProcesarEntrada();
            if (!paused)
            {
                acc += dt * 60 * speed;
                int pasos = (int)acc;
                acc -= pasos;
                for (int i = 0; i < Mathf.Min(pasos, 5); i++) Paso();
            }
            hud.Refrescar();
        }

        void LateUpdate()
        {
            var rot = camara.cam.transform.rotation;
            foreach (var e in enemigos) e.RefrescarBarra(rot);
            efectos.Billboard(rot);
            if (ghostTxt) ghostTxt.transform.rotation = rot;
            niebla.OrientarTexto(rot);
        }

        void Paso()
        {
            if (state != "JUGANDO") return;
            if (enemiesRemaining > 0)
            {
                spawnTimer++;
                if (spawnTimer > 60)
                {
                    spawnTimer = 0;
                    var tipo = ElegirTipoEnemigo();
                    var e = new Enemigo(this, tipo, wave);
                    enemigos.Add(e);
                    if (Datos.EsJefe(tipo)) bossTarget = e;
                    enemiesRemaining--;
                }
            }
            else if (enemigos.Count == 0)
            {
                wave++;
                mana = Mathf.Min(capMana, mana + 10); // maná por oleada completada
                StartWave();
                if (state != "JUGANDO") return;
            }
            foreach (var torre in torres) torre.Paso();
            for (int i = proyectiles.Count - 1; i >= 0; i--)
            {
                var p = proyectiles[i];
                p.Paso();
                if (!p.activo) { p.Destruir(); proyectiles.RemoveAt(i); }
            }
            foreach (var e in enemigos.ToArray())
            {
                if (e.eliminado) continue;
                if (e.Muerto) { EnemigoMuerto(e); continue; }
                if (e.Paso())
                {
                    enemigos.Remove(e);
                    e.eliminado = true;
                    if (e == bossTarget) bossTarget = null;
                    lives -= Datos.VidasQueQuita(e.tipo, e.data);
                    e.Destruir();
                    if (lives <= 0)
                    {
                        lives = 0;
                        state = "DERROTA";
                        CobrarOro();
                        hud.MostrarFin();
                        return;
                    }
                }
            }
            efectos.Paso();
        }

        // ---------------- Colocación y selección ----------------
        Vector2Int? CeldaBajoRaton()
        {
            if (UI.RatonSobreUI) return null;
            var ray = camara.cam.ScreenPointToRay(Entrada.PosRaton);
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return null;
            // Primero contra el plano y=0 y luego se corrige la paralaje del terreno elevado
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return null;
            var q = ray.origin + ray.direction * t;
            int gx = Mathf.FloorToInt(q.x), gy = Mathf.FloorToInt(q.z);
            for (int i = 0; i < 3; i++)
            {
                if (!mapa.Dentro(gx, gy)) return null;
                float y = mapa.Suelo(gx, gy);
                t = (y - ray.origin.y) / ray.direction.y;
                q = ray.origin + ray.direction * t;
                gx = Mathf.FloorToInt(q.x); gy = Mathf.FloorToInt(q.z);
            }
            return mapa.Dentro(gx, gy) ? new Vector2Int(gx, gy) : (Vector2Int?)null;
        }

        void ActualizarFantasma()
        {
            Vector2Int? celda = null;
            if (towerChoice != null && selected == null) celda = CeldaBajoRaton();
            // Sin torre elegida, el ratón sobre la niebla enseña el precio de la zona
            niebla.ActualizarMarca(towerChoice == null && selected == null ? niebla.ZonaOscuraBajoRaton(camara.cam) : null, money);
            if (!celda.HasValue) { ghost.gameObject.SetActive(false); return; }
            var c = celda.Value;
            int h = mapa.Altura(c.x, c.y);
            ghost.gameObject.SetActive(true);
            ghost.position = Mapa.PosCelda(c, h * Datos.ALTURA_PASO);
            var d = Datos.Torres[towerChoice];
            float rango = d.rango * Datos.PX + (d.rango > 0 ? h : 0);
            float esc = Mathf.Max(rango * 2, 1.2f);
            ghostAro.localScale = new Vector3(esc, 1, esc);
            bool valido = PuedeConstruir(c);
            Piezas.Color(ghostCube, valido ? Datos.C(120, 255, 120, 120) : Datos.C(255, 90, 90, 120), true);
            if (h > 0 && d.rango > 0)
            {
                ghostTxt.text = "+" + h;
                ghostTxt.color = valido ? (Color)Datos.C(140, 255, 140) : Datos.C(255, 160, 120);
            }
            else ghostTxt.text = "";
        }

        bool PuedeConstruir(Vector2Int c)
        {
            if (towerChoice == null) return false;
            var d = Datos.Torres[towerChoice];
            return niebla.Visible(c) && !mapa.celdasCamino.Contains(c) && !celdasTorre.Contains(c) && !mapa.celdasDeco.Contains(c)
                && !mapa.celdasCastillo.Contains(c) && money >= d.costo && mana >= d.costoMana;
        }

        void ProcesarEntrada()
        {
            if (Entrada.Bajada(Tecla.Espacio)) paused = !paused;
            if (!Entrada.ClicIzq || UI.RatonSobreUI) return;
            var ray = camara.cam.ScreenPointToRay(Entrada.PosRaton);
            if (Physics.Raycast(ray, out var hit, 1000f))
            {
                var rt = hit.collider.GetComponent<RefTorre>();
                if (rt != null) { Seleccionar(rt.torre); return; }
            }
            if (selected != null) { Deseleccionar(); return; }
            if (towerChoice == null)
            {
                var zona = niebla.ZonaOscuraBajoRaton(camara.cam);
                if (zona.HasValue) { ComprarZona(zona.Value); return; }
            }
            var celda = CeldaBajoRaton();
            if (celda.HasValue) Construir(celda.Value);
        }

        public void Seleccionar(Torre t)
        {
            Sonidos.Play("click");
            if (selected != null) selected.Seleccionar(false);
            selected = t;
            t.Seleccionar(true);
            hud.RefrescarSeleccion();
        }

        public void Deseleccionar()
        {
            if (selected == null) return;
            selected.Seleccionar(false);
            selected = null;
            hud.RefrescarSeleccion();
        }

        void Construir(Vector2Int c)
        {
            if (!PuedeConstruir(c)) return;
            var d = Datos.Torres[towerChoice];
            torres.Add(new Torre(this, c.x, c.y, towerChoice));
            celdasTorre.Add(c);
            money -= d.costo;
            mana -= d.costoMana;
            int h = mapa.Altura(c.x, c.y);
            if (h > 0 && d.rango > 0) efectos.AddTexto(Mapa.PosCelda(c, h * Datos.ALTURA_PASO + 0.6f), "+" + h + " rango", Datos.C(255, 235, 130));
            // Tras construir hay que volver a elegir torre en la barra
            towerChoice = null;
            hud.MarcarEleccion();
        }

        void ComprarZona(Vector2Int z)
        {
            var pos = niebla.CentroZona(z) + new Vector3(0, 3.6f, 0);
            if (!niebla.Comprable(z)) { efectos.AddTexto(pos, "Desbloquea antes una zona vecina", Datos.C(255, 140, 120)); return; }
            int costo = niebla.CostoSiguiente;
            if (money < costo) { efectos.AddTexto(pos, "Faltan $" + (costo - money), Datos.C(255, 140, 120)); return; }
            money -= costo;
            niebla.Desbloquear(z);
            Sonidos.Play("buy_upgrade");
            efectos.AddTexto(niebla.CentroZona(z) + new Vector3(0, 1.5f, 0), "¡Zona desbloqueada! -$" + costo, UI.ORO);
            efectos.AddBurst(niebla.CentroZona(z) + new Vector3(0, 0.5f, 0), UI.ORO, 8);
        }

        public void ElegirTorre(string tipo)
        {
            Sonidos.Play("click");
            towerChoice = towerChoice == tipo ? null : tipo;
            Deseleccionar();
            hud.MarcarEleccion();
        }

        public void MejorarSeleccionada()
        {
            Sonidos.Play("click");
            if (selected == null) return;
            int cost = selected.CostoMejora;
            if (money >= cost) { money -= cost; selected.Mejorar(); }
            hud.RefrescarSeleccion();
        }

        void CobrarOro()
        {
            if (oroCobrado) return;
            oroCobrado = true;
            Perfil.Actual.oro_global += goldEarned;
            Perfil.Actual.Guardar();
        }

        /// <summary>Salir al menú (cobra el oro ganado si no se había cobrado).</summary>
        public void Salir()
        {
            CobrarOro();
            camara.activa = false;
            hud.Destruir();
            Destroy(gameObject);
            Juego.Instancia.MostrarMenu();
        }

        void OnApplicationQuit() => CobrarOro();
    }

    /// <summary>HUD de la partida (port de GameUI).</summary>
    public class HudPartida
    {
        readonly Partida s;
        readonly RectTransform root;
        readonly Text txtEstado, txtSel;
        readonly Button btnPausa, btnVel, btnUp;
        readonly Dictionary<string, Button> botones = new Dictionary<string, Button>();
        readonly Dictionary<string, Vector2> posBase = new Dictionary<string, Vector2>();
        readonly RectTransform panelSel, bossUI, bossFill, endUI, barra;
        Text anuncio;
        float anuncioHasta;
        string hudTxt;
        bool? pausaPrev;
        (int, int, string) claveBotones = (-1, -1, "?");

        public HudPartida(Partida s)
        {
            this.s = s;
            root = UI.Grupo(UI.Raiz, "HUD");
            float ar = (float)Screen.width / Mathf.Max(1, Screen.height);
            float izq = -Mathf.Min(ar, 2.2f) / 2f;
            UI.Panel(root, 0, 0.475f, 3f, 0.06f, Datos.C(25, 18, 10, 170));
            txtEstado = UI.Texto(root, "", izq + 0.03f, 0.475f, 1.1f, UI.TEXTO, -1);
            UI.Texto(root, "WASD mover | Clic der. rotar | Rueda zoom | ESPACIO pausa | Clic en zona oscura = comprarla", 0, -0.365f, 0.7f, Datos.C(225, 225, 225));
            UI.Boton(root, "MENU/X", izq + 0.08f, 0.41f, 0.13f, 0.045f, Datos.C(150, 50, 50), s.Salir, 0.6f);
            btnPausa = UI.Boton(root, "PAUSA", -izq - 0.19f, 0.475f, 0.12f, 0.045f, UI.BTN, () => { Sonidos.Play("click"); s.paused = !s.paused; }, 0.6f);
            btnVel = UI.Boton(root, "x1", -izq - 0.07f, 0.475f, 0.08f, 0.045f, UI.BTN, () =>
            {
                Sonidos.Play("click");
                s.speed = s.speed == 1 ? 2 : 1;
                UI.TextoBoton(btnVel, "x" + s.speed);
            }, 0.6f);

            // Barra de compra de torres
            var p = Perfil.Actual;
            var combate = Datos.TorresCombateDesbloqueadas(p);
            var economia = Datos.TorresEconomiaDesbloqueadas(p);
            const float ancho = 0.136f;
            float gap = economia.Count > 0 ? 0.035f : 0f;
            float total = (combate.Count + economia.Count - 1) * ancho + gap;
            float x = -total / 2;
            barra = UI.Grupo(root, "Barra");
            UI.Panel(barra, 0, -0.44f, total + 0.2f, 0.13f, Datos.C(25, 18, 10, 195));
            if (economia.Count > 0)
                UI.Panel(barra, x + (combate.Count - 0.5f) * ancho + gap / 2, -0.44f, 0.005f, 0.105f, UI.BORDE);
            var todos = new List<string>(combate);
            todos.AddRange(economia);
            foreach (var tipo in todos)
            {
                if (economia.Count > 0 && tipo == economia[0]) x += gap;
                var d = Datos.Torres[tipo];
                string extra = d.costoMana > 0 ? " +" + d.costoMana + "M" : "";
                string t = tipo;
                var b = UI.Boton(barra, d.nombre + "\n$" + d.costo + extra, x, -0.44f, 0.128f, 0.088f, d.colorSide, () => s.ElegirTorre(t), 0.55f);
                botones[tipo] = b;
                posBase[tipo] = ((RectTransform)b.transform).anchoredPosition;
                x += ancho;
            }

            // Panel de mejora (torre seleccionada)
            panelSel = UI.Grupo(root, "PanelSeleccion");
            UI.Panel(panelSel, 0, -0.43f, 1.15f, 0.1f, Datos.C(25, 18, 10, 195));
            txtSel = UI.Texto(panelSel, "", -0.35f, -0.43f, 1.0f, UI.TEXTO, 0, 0.4f);
            btnUp = UI.Boton(panelSel, "MEJORAR", 0, -0.43f, 0.22f, 0.06f, UI.BTN_MEJORA, s.MejorarSeleccionada, 0.75f);
            UI.Texto(panelSel, "Clic en el suelo para cancelar", 0.34f, -0.43f, 0.7f, Datos.C(190, 190, 190), 0, 0.4f);
            panelSel.gameObject.SetActive(false);

            // Barra del jefe
            bossUI = UI.Grupo(root, "Jefe");
            UI.Texto(bossUI, "¡¡REY OGRO!!", 0, 0.42f, 1.4f, Datos.C(220, 60, 60));
            UI.Panel(bossUI, 0, 0.385f, 0.52f, 0.028f, Datos.C(50, 0, 0));
            var fill = UI.Panel(bossUI, -0.25f, 0.385f, 0.5f, 0.02f, Datos.C(200, 0, 0));
            bossFill = fill.rectTransform;
            bossFill.pivot = new Vector2(0, 0.5f);
            bossUI.gameObject.SetActive(false);

            endUI = UI.Grupo(root, "Fin");
            endUI.gameObject.SetActive(false);
            MarcarEleccion();
        }

        public void Anunciar(string texto)
        {
            if (anuncio != null) Object.Destroy(anuncio.gameObject);
            anuncio = UI.Texto(root, texto, 0, 0.28f, 2.0f, UI.ORO, 0, 2.5f);
            anuncioHasta = Time.unscaledTime + 2.5f;
        }

        public void MarcarEleccion()
        {
            foreach (var kv in botones)
            {
                bool sel = kv.Key == s.towerChoice;
                ((RectTransform)kv.Value.transform).anchoredPosition = posBase[kv.Key] + (sel ? new Vector2(0, 0.014f * UI.ALTO_REF) : Vector2.zero);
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
                UI.PintarBoton(kv.Value, kv.Key == s.towerChoice ? d.colorTop : afford ? d.colorSide : Datos.C(48, 44, 40));
            }
        }

        public void RefrescarSeleccion()
        {
            var t = s.selected;
            panelSel.gameObject.SetActive(t != null);
            barra.gameObject.SetActive(t == null);
            if (t == null) return;
            int cost = t.CostoMejora;
            string info = t.stats.EsRecurso ? "" : "  Daño " + t.damage;
            txtSel.text = t.stats.nombre + " Lv" + t.level + info;
            UI.TextoBoton(btnUp, "MEJORAR $" + cost);
            UI.PintarBoton(btnUp, s.money >= cost ? UI.BTN_MEJORA : Datos.C(100, 100, 100));
        }

        public void Refrescar()
        {
            string texto = $"Oro {s.money}/{s.capOro}   Maná {s.mana}/{s.capMana}   Vida {s.lives}   Oleada {s.wave}" +
                           (s.maxWaves.HasValue ? "/" + s.maxWaves.Value : "") + (s.paused ? "  [PAUSA]" : "");
            if (texto != hudTxt) { hudTxt = texto; txtEstado.text = texto; }
            PintarBotones();
            if (s.selected != null) RefrescarSeleccion();
            if (pausaPrev != s.paused) { pausaPrev = s.paused; UI.TextoBoton(btnPausa, s.paused ? "SEGUIR" : "PAUSA"); }
            var jefe = s.bossTarget;
            if (jefe != null && !jefe.Muerto)
            {
                bossUI.gameObject.SetActive(true);
                bossFill.localScale = new Vector3(Mathf.Max(0f, jefe.health / jefe.maxHealth), 1, 1);
            }
            else bossUI.gameObject.SetActive(false);
            if (anuncio != null && Time.unscaledTime > anuncioHasta) { Object.Destroy(anuncio.gameObject); anuncio = null; }
        }

        public void MostrarFin()
        {
            endUI.gameObject.SetActive(true);
            UI.Fondo(endUI, Datos.C(0, 0, 0, 205));
            bool gano = s.state == "VICTORIA";
            UI.Texto(endUI, s.state, 0, 0.08f, 2.6f, gano ? Datos.C(120, 255, 120) : Datos.C(255, 90, 90));
            UI.Texto(endUI, "Oro conseguido: " + s.goldEarned, 0, -0.02f, 1.1f, UI.ORO);
            UI.Boton(endUI, "VOLVER AL MENÚ", 0, -0.12f, 0.3f, 0.07f, UI.BTN, s.Salir);
            Sonidos.Play(gano ? "buy_upgrade" : "boss_spawn");
        }

        public void Destruir() { if (root) Object.Destroy(root.gameObject); }
    }
}
