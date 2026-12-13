// Partida: oleadas, economía, colocación de torres y bucle de simulación a 60 ticks/s
// (port de GameSession y GameUI de juego3d.py).
using System.Collections.Generic;
using UnityEngine;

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
        bool cerrada;
        public CamaraRTS Camara => camara;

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
            if (cerrada || state != "JUGANDO") return;
            if (hud.MenuAbierto) { hud.Refrescar(); return; }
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
            if (!Cerrar()) return;
            Juego.Instancia.MostrarMenu();
        }

        /// <summary>Empieza de nuevo la misma partida (mismo modo, nivel y dificultad).</summary>
        public void Reiniciar()
        {
            if (!Cerrar()) return;
            Juego.Instancia.NuevaPartida(modo, nivel, dificultad);
        }

        bool Cerrar()
        {
            if (cerrada) return false;
            cerrada = true;
            CobrarOro();
            camara.activa = false;
            hud.Destruir();
            Destroy(gameObject);
            return true;
        }

        /// <summary>Tecla Esc: cierra ventanas, cancela la torre elegida o abre el menú de pausa.</summary>
        public void Escape()
        {
            if (cerrada) return;
            if (hud.Escape()) return;
            if (state != "JUGANDO") { Salir(); return; }
            if (towerChoice != null) { towerChoice = null; hud.MarcarEleccion(); return; }
            if (selected != null) { Deseleccionar(); return; }
            hud.AbrirPausa();
        }

        void OnApplicationQuit() => CobrarOro();
    }
}
