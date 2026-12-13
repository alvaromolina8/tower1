// Enemigo: movimiento por el camino, estados (hielo, veneno, fuego), curación del chamán,
// animación y modelo procedural (port de la clase Enemy de juego3d.py).
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Enemigo
    {
        public readonly EnemigoDatos data;
        public readonly string tipo, baseTipo;
        public readonly Partida s;
        public readonly List<Vector2Int> path;
        public readonly Transform tr;
        public int waypoint;
        public int maxHealth;
        public float health;
        public float progress;
        public int freezeTimer, poisonStacks, poisonTimer, fireTimer;
        public float destello;
        public bool eliminado;
        public float r;      // altura a la que apuntan los proyectiles
        public float alto;   // altura total del modelo

        readonly float speedBase;
        float animFrame, damageTick, healTick, flota, u;
        string tinteActual = "";
        float barRatio = 1f;
        Color32 baseColor;
        Transform pivot, barPivot, barFillPivot, barLagPivot;
        MeshRenderer barFill;
        float barW, barLag = 1f;
        ModeloEnemigo modelo;   // modelo 3D animado (null = modelo hecho por código)
        float velActual;
        Renderer[] renders;     // para ocultarlo bajo la niebla
        /// <summary>False mientras está en una zona del mapa aún no desbloqueada (no se dibuja).</summary>
        public bool VisibleEnNiebla { get; private set; } = true;
        readonly List<Transform> legs = new List<Transform>(), arms = new List<Transform>(), alas = new List<Transform>();
        readonly List<(MeshRenderer r, float delta, float alfa)> tintables = new List<(MeshRenderer, float, float)>();

        public Vector3 Pos => tr.position;
        public bool Muerto => health <= 0;

        public Enemigo(Partida s, string tipo, int oleada, List<Vector2Int> path = null, int waypoint = 0, Vector2? pos = null)
        {
            this.s = s;
            this.tipo = tipo;
            data = Datos.Enemigos[tipo];
            this.path = path ?? Rnd.Elegir(s.mapa.caminos);
            this.waypoint = waypoint;
            tr = Piezas.Nueva(s.raizEnemigos, tipo).transform;
            tr.position = Mapa.PosCelda(this.path[0]);
            if (pos.HasValue) tr.position = new Vector3(pos.Value.x, 0, pos.Value.y);
            maxHealth = Datos.VidaMaxima(tipo, data, oleada);
            health = maxHealth;
            speedBase = data.vel * Datos.PX;
            animFrame = Rnd.Uniforme(0, 100);
            baseTipo = tipo.Split('_')[0];
            ConstruirCuerpo();
            if (Datos.EsJefe(tipo)) Sonidos.Play("boss_spawn");
        }

        // ---------------- Modelo ----------------
        MeshRenderer P(Transform padre, Mesh m, Vector3 pos, Vector3 esc, Color32 c, bool sinLuz = false, Vector3 rot = default)
            => Piezas.P(padre, m, pos, esc, c, sinLuz, rot);

        void ConstruirCuerpo()
        {
            var b = baseTipo;
            float mult;
            switch (b)
            {
                case "orco": mult = 1.4f; break;
                case "golem": mult = 1.8f; break;
                case "boss": mult = 3.1f; break;
                case "lobo": mult = 1.1f; break;
                case "chaman": mult = 1.15f; break;
                case "caja": mult = 1.9f; break;
                case "ogro": mult = 1.6f; break;
                case "coloso": mult = 2.3f; break;
                case "espectro": mult = 1.3f; break;
                case "jinete": mult = 1.25f; break;
                case "nigromante": mult = 1.5f; break;
                case "dragoncillo": mult = 1.4f; break;
                case "titan": mult = 2.7f; break;
                default: mult = 1f; break;
            }
            u = 0.34f * mult * 0.6f; // x0.6: tamaño acorde a las casillas (antes ocupaban demasiado)
            baseColor = Datos.COLORES_ENEMIGOS[b];
            pivot = Piezas.Nueva(tr, "Pivot").transform;
            modelo = ModeloEnemigo.Crear(pivot, b, data.blindado);
            if (modelo != null)
            {
                r = modelo.centro;
                alto = modelo.alto;
            }
            else
            {
                if (b == "lobo" || b == "jinete") CuerpoLobo(baseColor, b == "jinete");
                else if (b == "caja") CuerpoCaja(baseColor);
                else if (b == "espectro") CuerpoEspectro(baseColor);
                else if (b == "dragoncillo") CuerpoDragon(baseColor);
                else CuerpoHumanoide(baseColor, b);
                Detalles(baseColor, b);
            }
            // Sombra en el suelo
            float ancho = (b == "lobo" || b == "jinete") ? 1.9f : b == "dragoncillo" || b == "caja" ? 2.4f : 1.7f;
            bool largo = b == "lobo" || b == "jinete" || b == "dragoncillo";
            P(tr, Mallas.Disco, new Vector3(0, 0.035f, 0), new Vector3(ancho * u, 1, ancho * u * (largo ? 1.3f : 1)), Datos.C(0, 0, 0, 80), true);
            // Barra de vida (billboard). El jefe usa la barra grande del HUD.
            // Marco oscuro (gris acero si va blindado), fondo, daño reciente (se vacía con retraso) y vida.
            barW = modelo != null ? Mathf.Clamp(0.55f * alto, 0.5f, 1.1f) : 2.1f * u;
            barPivot = Piezas.Nueva(tr, new Vector3(0, alto + 0.3f, 0)).transform;
            if (!Datos.EsJefe(tipo))
            {
                const float H = 0.11f;
                var marco = data.blindado ? Datos.C(150, 160, 180) : Datos.C(12, 10, 10);
                P(barPivot, Mallas.Quad, new Vector3(0, 0, 0.01f), new Vector3(barW + 0.06f, H + 0.06f, 1), marco, true);
                P(barPivot, Mallas.Quad, Vector3.zero, new Vector3(barW, H, 1), Datos.C(45, 12, 12), true);
                barLagPivot = Piezas.Nueva(barPivot, new Vector3(-barW / 2, 0, -0.005f)).transform;
                P(barLagPivot, Mallas.Quad, new Vector3(barW / 2, 0, 0), new Vector3(barW, H, 1), Datos.C(255, 235, 200), true);
                barFillPivot = Piezas.Nueva(barPivot, new Vector3(-barW / 2, 0, -0.01f)).transform;
                barFill = P(barFillPivot, Mallas.Quad, new Vector3(barW / 2, 0, 0), new Vector3(barW, H, 1), Datos.C(60, 220, 60), true);
                // brillo superior
                P(barFillPivot, Mallas.Quad, new Vector3(barW / 2, H * 0.25f, -0.002f), new Vector3(barW, H * 0.3f, 1), Datos.C(255, 255, 255, 70), true);
            }
            barPivot.gameObject.SetActive(false);
            renders = tr.GetComponentsInChildren<Renderer>(true);
            ActualizarNiebla();
        }

        /// <summary>Oculta el enemigo (modelo, sombra y barra) mientras pisa una zona con niebla.</summary>
        void ActualizarNiebla()
        {
            var p = tr.position;
            bool vis = s.niebla == null || s.niebla.Visible(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)));
            if (vis == VisibleEnNiebla && renders != null && renders.Length > 0 && renders[0] != null && renders[0].enabled == vis) return;
            VisibleEnNiebla = vis;
            foreach (var r in renders) if (r) r.enabled = vis;
        }

        void CuerpoHumanoide(Color32 col, string b)
        {
            var piel2 = Materiales.Tinte(col, -0.12f);
            bool blindado = data.blindado && b != "boss";
            bool bloque = b == "golem" || b == "coloso" || b == "titan";
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var leg = Piezas.Nueva(tr, new Vector3(0.42f * u * sgn, 0.6f * u, 0)).transform;
                P(leg, Mallas.Cubo, new Vector3(0, -0.3f * u, 0), new Vector3(0.32f, 0.6f, 0.32f) * u, piel2);
                P(leg, Mallas.Cubo, new Vector3(0, -0.55f * u, 0.06f * u), new Vector3(0.38f, 0.16f, 0.48f) * u, Datos.C(70, 50, 34));
                legs.Add(leg);
            }
            float cuerpoY = 1.15f * u;
            r = cuerpoY;
            MeshRenderer body;
            if (b == "nigromante")
                body = P(pivot, Mallas.Cono(8), new Vector3(0, 0.35f * u, 0), new Vector3(1.5f, 1.9f, 1.2f) * u, col);
            else
                body = P(pivot, bloque ? Mallas.Cubo : Mallas.Esfera, new Vector3(0, cuerpoY, 0), new Vector3(1.5f, 1.3f, 1.05f) * u, col);
            tintables.Add((body, 0f, 1f));
            if (!bloque && b != "nigromante")
                P(body.transform, Mallas.Esfera, new Vector3(0, -0.1f, 0.42f), new Vector3(0.72f, 0.72f, 0.55f), Materiales.Tinte(col, 0.14f));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var arm = Piezas.Nueva(pivot, new Vector3(0.82f * u * sgn, 1.55f * u, 0)).transform;
                P(arm, Mallas.Cubo, new Vector3(0, -0.38f * u, 0), new Vector3(0.28f, 0.8f, 0.28f) * u, piel2);
                P(arm, Mallas.Esfera, new Vector3(0, -0.8f * u, 0), Vector3.one * 0.24f * u, Materiales.Tinte(piel2, 0.05f));
                arms.Add(arm);
            }
            float headY = cuerpoY + 1.0f * u;
            var colCabeza = b == "nigromante" ? Datos.C(225, 220, 205) : Materiales.Tinte(col, 0.08f);
            var head = P(pivot, bloque ? Mallas.Cubo : Mallas.Esfera, new Vector3(0, headY, 0), new Vector3(0.82f, 0.78f, 0.82f) * u, colCabeza);
            if (b != "nigromante") tintables.Add((head, 0.08f, 1f));
            var h = head.transform;
            var ojo = (b == "boss" || b == "titan" || b == "nigromante") ? Datos.C(255, 80, 60) : Datos.C(240, 255, 180);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                P(h, Mallas.Esfera, new Vector3(0.26f * sgn, 0.12f, 0.44f), Vector3.one * 0.2f, ojo, true);
                P(h, Mallas.Esfera, new Vector3(0.26f * sgn, 0.11f, 0.53f), Vector3.one * 0.09f, Datos.C(20, 15, 15));
                P(h, Mallas.Cubo, new Vector3(0.24f * sgn, 0.28f, 0.45f), new Vector3(0.3f, 0.07f, 0.08f), Materiales.Tinte(colCabeza, -0.35f), rot: new Vector3(0, 0, -18 * sgn));
            }
            P(h, Mallas.Cubo, new Vector3(0, -0.22f, 0.47f), new Vector3(0.32f, 0.05f, 0.05f), Datos.C(40, 20, 20));
            if (b == "goblin" || b == "chaman")
            {
                for (int sgn = -1; sgn <= 1; sgn += 2)
                    P(h, Mallas.Cono(4), new Vector3(0.6f * sgn, 0.15f, 0), new Vector3(0.3f, 0.75f, 0.16f), piel2, rot: new Vector3(0, 0, -72 * sgn));
                P(h, Mallas.Cono(4), new Vector3(0, -0.05f, 0.5f), new Vector3(0.16f, 0.35f, 0.16f), piel2, rot: new Vector3(90, 0, 0));
            }
            else if (b == "orco" || b == "boss" || b == "ogro")
            {
                for (int sgn = -1; sgn <= 1; sgn += 2)
                    P(h, Mallas.Cubo, new Vector3(0.2f * sgn, -0.34f, 0.42f), new Vector3(0.1f, 0.24f, 0.1f), Datos.C(240, 235, 210));
            }
            else if (bloque)
            {
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    P(pivot, Mallas.Cubo, new Vector3(0.85f * u * sgn, 1.7f * u, 0), new Vector3(0.5f, 0.4f, 0.5f) * u, piel2);
                    if (b == "coloso" || b == "titan")
                        P(pivot, Mallas.Cono(4), new Vector3(0.85f * u * sgn, 2.0f * u, 0), new Vector3(0.3f, 0.55f, 0.3f) * u, Materiales.Tinte(piel2, -0.08f));
                }
            }
            if (b == "chaman")
            {
                P(h, Mallas.Cono(6), new Vector3(0, 0.3f, 0), new Vector3(1.25f, 0.95f, 1.25f), Datos.C(95, 65, 140));
                var baston = P(arms[1], Mallas.Cubo, new Vector3(0, -0.3f * u, 0.15f * u), new Vector3(0.1f, 1.6f * u, 0.1f), Datos.C(90, 60, 30));
                P(baston.transform, Mallas.Esfera, new Vector3(0, 0.62f, 0), new Vector3(2.2f, 0.14f, 2.2f), Datos.C(120, 255, 140), true);
            }
            if (b == "nigromante")
            {
                var baston = P(arms[1], Mallas.Cubo, new Vector3(0, -0.3f * u, 0.15f * u), new Vector3(0.1f, 1.7f * u, 0.1f), Datos.C(60, 45, 60));
                P(baston.transform, Mallas.Esfera, new Vector3(0, 0.62f, 0), new Vector3(2.2f, 0.13f, 2.2f), Datos.C(200, 90, 255), true);
                P(h, Mallas.Cono(6), new Vector3(0, 0.3f, -0.05f), new Vector3(1.3f, 1.0f, 1.3f), Datos.C(45, 38, 60)); // capucha
            }
            if (blindado)
            {
                P(h, Mallas.Cono(6), new Vector3(0, 0.35f, 0), new Vector3(1.2f, 0.75f, 1.2f), Datos.C(150, 150, 165));
                P(pivot, Mallas.Cubo, new Vector3(0, cuerpoY + 0.18f * u, 0), new Vector3(1.56f, 0.6f, 1.12f) * u, Datos.C(140, 140, 155));
            }
            if (b == "boss")
                P(h, Mallas.Cono(8), new Vector3(0, 0.48f, 0), new Vector3(0.72f, 0.55f, 0.72f), Datos.C(255, 215, 0), true);
            alto = headY + 0.8f * u;
        }

        void CuerpoLobo(Color32 col, bool jinete)
        {
            var piel2 = Materiales.Tinte(col, -0.12f);
            foreach (var (sx, sz) in new[] { (-0.5f, -0.7f), (0.5f, -0.7f), (-0.5f, 0.7f), (0.5f, 0.7f) })
            {
                var leg = Piezas.Nueva(tr, new Vector3(sx * u, 0.55f * u, sz * u)).transform;
                P(leg, Mallas.Cubo, new Vector3(0, -0.28f * u, 0), new Vector3(0.24f, 0.55f, 0.24f) * u, piel2);
                legs.Add(leg);
            }
            float cy = 0.85f * u;
            r = cy;
            var body = P(pivot, Mallas.Esfera, new Vector3(0, cy, 0), new Vector3(1.1f, 0.9f, 2.2f) * u, col);
            tintables.Add((body, 0f, 1f));
            var head = P(pivot, Mallas.Esfera, new Vector3(0, cy + 0.35f * u, 1.15f * u), new Vector3(0.65f, 0.6f, 0.85f) * u, Materiales.Tinte(col, 0.08f));
            tintables.Add((head, 0.08f, 1f));
            var h = head.transform;
            P(h, Mallas.Cono(4), new Vector3(0, -0.1f, 0.5f), new Vector3(0.35f, 0.5f, 0.3f), piel2, rot: new Vector3(90, 0, 0));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                P(h, Mallas.Cono(4), new Vector3(0.3f * sgn, 0.45f, -0.1f), new Vector3(0.22f, 0.5f, 0.16f), piel2);
                P(h, Mallas.Esfera, new Vector3(0.26f * sgn, 0.15f, 0.42f), Vector3.one * 0.16f, Datos.C(255, 220, 100), true);
                P(h, Mallas.Cono(4), new Vector3(0.12f * sgn, -0.3f, 0.5f), new Vector3(0.07f, 0.18f, 0.07f), Datos.C(245, 240, 225), rot: new Vector3(180, 0, 0));
            }
            P(pivot, Mallas.Cono(4), new Vector3(0, cy + 0.3f * u, -1.2f * u), new Vector3(0.25f, 1.0f, 0.25f) * u, piel2, rot: new Vector3(-60, 0, 0));
            alto = cy + 1.0f * u;
            if (jinete)
            {
                var verde = Datos.C(120, 130, 55);
                var torso = P(pivot, Mallas.Esfera, new Vector3(0, cy + 0.85f * u, -0.2f * u), new Vector3(0.75f, 0.85f, 0.6f) * u, verde);
                tintables.Add((torso, 0f, 1f));
                var cab = P(pivot, Mallas.Esfera, new Vector3(0, cy + 1.5f * u, -0.2f * u), Vector3.one * 0.5f * u, Materiales.Tinte(verde, 0.08f));
                tintables.Add((cab, 0.08f, 1f));
                P(cab.transform, Mallas.Cono(6), new Vector3(0, 0.3f, 0), new Vector3(1.2f, 0.8f, 1.2f), Datos.C(150, 150, 165));
                // Lanza
                P(pivot, Mallas.Cubo, new Vector3(0.45f * u, cy + 1.1f * u, 0.3f * u), new Vector3(0.05f, 0.05f, 2.2f * u), Datos.C(105, 72, 40), rot: new Vector3(-10, 0, 0));
                P(pivot, Mallas.Cono(4), new Vector3(0.45f * u, cy + 1.3f * u, 1.4f * u), new Vector3(0.12f, 0.3f, 0.12f), Datos.C(160, 162, 172), rot: new Vector3(80, 0, 0));
                alto = cy + 2.0f * u;
            }
        }

        void CuerpoCaja(Color32 col)
        {
            float lado = 2.0f * u, cy = lado * 0.55f + 0.05f;
            r = cy;
            var body = P(pivot, Mallas.Cubo, new Vector3(0, cy, 0), new Vector3(lado, lado * 1.1f, lado), col);
            tintables.Add((body, 0f, 1f));
            var bt = body.transform;
            foreach (float k in new[] { -0.38f, 0.38f })
                P(bt, Mallas.Cubo, new Vector3(0, k, 0), new Vector3(1.05f, 0.12f, 1.05f), Materiales.Tinte(col, -0.25f));
            P(bt, Mallas.Cubo, new Vector3(0, 0.12f, 0), new Vector3(0.75f, 0.18f, 1.02f), Datos.C(22, 15, 8));
            foreach (float sx in new[] { -0.3f, -0.14f, 0.14f, 0.3f })
                P(bt, Mallas.Esfera, new Vector3(sx, 0.12f, 0.52f), Vector3.one * 0.08f, Datos.C(255, 90, 50), true);
            alto = cy + lado * 0.65f;
        }

        void CuerpoEspectro(Color32 col)
        {
            flota = 0.5f;
            float cy = 0.9f * u;
            r = flota + cy;
            var body = P(pivot, Mallas.Esfera, new Vector3(0, cy, 0), new Vector3(1.3f, 1.5f, 1.3f) * u, Materiales.ConAlfa(col, 173));
            tintables.Add((body, 0f, 0.68f));
            var cola = P(pivot, Mallas.Cono(6), new Vector3(0, cy - 1.2f * u, 0), new Vector3(1.0f, 1.3f, 1.0f) * u, Materiales.ConAlfa(Materiales.Tinte(col, -0.05f), 115), rot: new Vector3(180, 0, 0));
            tintables.Add((cola, -0.05f, 0.45f));
            for (int sgn = -1; sgn <= 1; sgn += 2)
                P(body.transform, Mallas.Esfera, new Vector3(0.24f * sgn, 0.15f, 0.42f), Vector3.one * 0.2f, Datos.C(25, 30, 70), true);
            alto = flota + cy + 1.0f * u;
        }

        void CuerpoDragon(Color32 col)
        {
            var piel2 = Materiales.Tinte(col, -0.12f);
            flota = 1.1f;
            float cy = 0.6f * u;
            r = flota + cy;
            var body = P(pivot, Mallas.Esfera, new Vector3(0, cy, 0), new Vector3(1.0f, 0.9f, 2.0f) * u, col);
            tintables.Add((body, 0f, 1f));
            var head = P(pivot, Mallas.Esfera, new Vector3(0, cy + 0.3f * u, 1.1f * u), new Vector3(0.6f, 0.55f, 0.75f) * u, Materiales.Tinte(col, 0.08f));
            tintables.Add((head, 0.08f, 1f));
            var h = head.transform;
            P(h, Mallas.Cono(4), new Vector3(0, -0.08f, 0.5f), new Vector3(0.35f, 0.55f, 0.3f), piel2, rot: new Vector3(90, 0, 0));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                P(h, Mallas.Esfera, new Vector3(0.24f * sgn, 0.15f, 0.4f), Vector3.one * 0.16f, Datos.C(255, 230, 120), true);
                P(h, Mallas.Cono(4), new Vector3(0.2f * sgn, 0.45f, -0.2f), new Vector3(0.1f, 0.35f, 0.1f), Datos.C(235, 220, 190), rot: new Vector3(-30, 0, 0));
            }
            P(pivot, Mallas.Cono(4), new Vector3(0, cy + 0.2f * u, -1.3f * u), new Vector3(0.22f, 1.4f, 0.22f) * u, piel2, rot: new Vector3(-75, 0, 0));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var ala = Piezas.Nueva(pivot, new Vector3(0.3f * u * sgn, cy + 0.35f * u, 0)).transform;
                P(ala, Mallas.Cubo, new Vector3(0.9f * u * sgn, 0, 0), new Vector3(1.8f, 0.07f, 0.95f) * u, piel2);
                P(ala, Mallas.Cubo, new Vector3(1.5f * u * sgn, 0, 0.15f * u), new Vector3(0.9f, 0.09f, 0.5f) * u, Materiales.Tinte(piel2, -0.06f));
                alas.Add(ala);
            }
            alto = flota + cy + 1.0f * u;
        }

        void Detalles(Color32 col, string b)
        {
            Color32 cuero = Datos.C(92, 62, 38), metal = Datos.C(160, 162, 172), madera = Datos.C(105, 72, 40);
            Transform mano = arms.Count > 1 ? Piezas.Nueva(arms[1], new Vector3(0, -0.8f * u, 0.08f * u)).transform : null;
            bool humanoide = !(b == "lobo" || b == "jinete" || b == "caja" || b == "espectro" || b == "dragoncillo");
            if (humanoide && b != "nigromante")
            {
                P(pivot, Mallas.Cilindro(12), new Vector3(0, r - 0.42f * u, 0), new Vector3(1.42f, 0.16f, 1.0f) * u, cuero);
                P(pivot, Mallas.Cubo, new Vector3(0, r - 0.34f * u + 0.08f * u, 0.5f * u), new Vector3(0.2f, 0.16f, 0.06f) * u, Datos.C(220, 180, 70));
            }
            if (b == "goblin" && mano)
            {
                P(mano, Mallas.Cubo, new Vector3(0, 0, 0.04f), new Vector3(0.06f, 0.06f, 0.14f), cuero);
                P(mano, Mallas.Cubo, new Vector3(0, 0, 0.24f), new Vector3(0.04f, 0.02f, 0.32f), metal);
            }
            else if (b == "orco" && mano)
            {
                P(mano, Mallas.Cubo, new Vector3(0, 0, 0.25f), new Vector3(0.06f, 0.06f, 0.9f * u + 0.2f), madera);
                P(mano, Mallas.Cubo, new Vector3(0, 0.08f, 0.5f * u + 0.2f), new Vector3(0.03f, 0.28f, 0.2f), metal);
            }
            else if ((b == "ogro" || b == "boss") && mano)
            {
                var maza = Piezas.Nueva(mano, Vector3.zero, new Vector3(70, 0, 0)).transform;
                P(maza, Mallas.Cono(7), new Vector3(0, 0.75f * u, 0), new Vector3(0.32f, 1.5f, 0.32f) * u, madera);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 1.25f;
                    P(maza, Mallas.Cono(4), new Vector3(Mathf.Cos(a) * 0.12f * u, (1.0f + 0.1f * k) * u, Mathf.Sin(a) * 0.12f * u),
                      new Vector3(0.08f, 0.2f, 0.08f) * u, metal, rot: new Vector3(Mathf.Sin(a) * 80, 0, -Mathf.Cos(a) * 80));
                }
            }
            else if ((b == "golem" || b == "coloso" || b == "titan") && mano)
            {
                P(mano, Mallas.Cilindro(7), Vector3.zero, new Vector3(0.3f, 1.3f, 0.3f) * u, b == "golem" ? madera : Materiales.Tinte(col, -0.2f), rot: new Vector3(80, 0, 0));
            }
            if (b == "golem")
                for (int k = 0; k < 4; k++)
                    P(pivot, Mallas.Icosfera, new Vector3(Mathf.Cos(k * 1.7f) * 0.6f * u, r + 0.45f * u, Mathf.Sin(k * 1.7f) * 0.35f * u),
                      new Vector3(0.2f, 0.1f, 0.2f) * u, Datos.C(80, 120, 60));
            if (b == "coloso" || b == "titan")
                for (int k = 0; k < 5; k++)
                    P(pivot, Mallas.Cubo, new Vector3((k - 2) * 0.25f * u, r + (k % 3 - 1) * 0.3f * u, 0.54f * u), new Vector3(0.06f * u, 0.4f * u, 0.02f),
                      Datos.C(255, 120, 40), true, new Vector3(0, 0, (k - 2) * 20));
            if (data.blindado && b != "boss" && b != "jinete" && b != "titan" && arms.Count > 1)
            {
                var escudo = Piezas.Nueva(arms[0], new Vector3(-0.2f * u, -0.5f * u, 0.25f * u), new Vector3(0, -70, 0)).transform;
                P(escudo, Mallas.Cilindro(12), Vector3.zero, new Vector3(0.8f * u, 0.08f * u, 0.8f * u), Datos.C(120, 40, 36), rot: new Vector3(90, 0, 0));
                P(escudo, Mallas.Cilindro(12), new Vector3(0, 0, -0.01f), new Vector3(0.88f * u, 0.05f * u, 0.88f * u), metal, rot: new Vector3(90, 0, 0));
                P(escudo, Mallas.Esfera, new Vector3(0, 0, 0.08f * u), Vector3.one * 0.2f * u, Materiales.Tinte(metal, 0.1f));
            }
            if (b == "boss")
            {
                var capa = P(pivot, Mallas.Quad, new Vector3(0, r + 0.1f * u, -0.6f * u), new Vector3(1.5f * u, 1.9f * u, 1), Datos.C(150, 25, 35), rot: new Vector3(-12, 0, 0));
                tintables.Add((capa, -0.3f, 1f));
                for (int sx = -1; sx <= 1; sx += 2)
                    P(pivot, Mallas.Esfera, new Vector3(0.8f * u * sx, r + 0.55f * u, 0), new Vector3(0.5f, 0.32f, 0.5f) * u, Datos.C(212, 175, 55));
            }
            if (b == "lobo" || b == "jinete")
                for (int k = 0; k < 4; k++)
                    P(pivot, Mallas.Cono(4), new Vector3(0, r + 0.45f * u, (0.6f - k * 0.35f) * u), new Vector3(0.2f, 0.4f, 0.2f) * u,
                      Materiales.Tinte(col, -0.25f), rot: new Vector3(-35, 0, 0));
        }

        // ---------------- Lógica (1 tick = 1/60 s) ----------------
        public bool Paso()
        {
            animFrame += 1;
            damageTick += 1;
            var mej = Perfil.Actual;
            if (damageTick >= Datos.TICK_ESTADOS)
            {
                damageTick = 0;
                if (poisonTimer > 0)
                {
                    int dmg = Datos.DanoVeneno(poisonStacks, mej);
                    health -= dmg;
                    if (VisibleEnNiebla) s.efectos.AddTexto(Pos, dmg.ToString(), Datos.C(100, 255, 100));
                    poisonTimer -= Datos.TICK_ESTADOS;
                    if (poisonTimer <= 0) poisonStacks = 0;
                }
                if (fireTimer > 0)
                {
                    health -= Datos.DANO_FUEGO;
                    if (VisibleEnNiebla) s.efectos.AddTexto(Pos, Datos.DANO_FUEGO.ToString(), Datos.C(255, 150, 0));
                    fireTimer -= Datos.TICK_ESTADOS;
                }
            }
            float speed = speedBase;
            if (freezeTimer > 0) { speed *= Datos.FACTOR_CONGELADO; freezeTimer -= 1; }
            velActual = speed;

            Animar();

            if (data.cura > 0)
            {
                healTick += 1;
                if (healTick >= 180)
                {
                    healTick = 0;
                    int curados = 0;
                    foreach (var e in s.enemigos)
                    {
                        if (e == this || e.Muerto || e.health >= e.maxHealth) continue;
                        float dx = e.Pos.x - Pos.x, dz = e.Pos.z - Pos.z;
                        if (dx * dx + dz * dz < 3.5f * 3.5f) { e.health = Mathf.Min(e.maxHealth, e.health + data.cura); curados++; }
                    }
                    if (curados > 0 && VisibleEnNiebla)
                    {
                        s.efectos.AddTexto(Pos + new Vector3(0, alto, 0), "+" + data.cura, Datos.C(120, 255, 120));
                        s.efectos.AddBurst(Pos + new Vector3(0, r, 0), Datos.C(120, 255, 120), 4);
                    }
                }
            }

            ActualizarTinte();
            if (((int)animFrame) % 6 == 0) ActualizarNiebla();

            if (waypoint < path.Count - 1)
            {
                var target = Mapa.PosCelda(path[waypoint + 1]);
                var p = tr.position;
                float dx = target.x - p.x, dz = target.z - p.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                progress = waypoint * 1000 + (1000 - dist * 32);
                if (dist < speed || dist == 0)
                {
                    tr.position = new Vector3(target.x, 0, target.z);
                    waypoint++;
                }
                else
                {
                    tr.position = new Vector3(p.x + dx / dist * speed, 0, p.z + dz / dist * speed);
                    // Mejora: giro suave en vez de instantáneo
                    var objetivo = Quaternion.Euler(0, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0);
                    tr.rotation = Quaternion.RotateTowards(tr.rotation, objetivo, 12f);
                }
                return false;
            }
            return true;
        }

        void Animar()
        {
            if (modelo != null)
            {
                modelo.Paso(velActual, alto);
                // Los voladores se balancean un poco arriba y abajo
                if (ModeloEnemigo.Tabla.TryGetValue(baseTipo, out var cfg) && cfg.flota > 0)
                    pivot.localPosition = new Vector3(0, Mathf.Sin(animFrame * 0.09f) * 0.08f * cfg.alto, 0);
                return;
            }
            float swing = Mathf.Sin(animFrame * 0.28f) * 30;
            for (int i = 0; i < legs.Count; i++) legs[i].localEulerAngles = new Vector3(swing * (i % 3 == 0 ? 1 : -1), 0, 0);
            for (int i = 0; i < arms.Count; i++) arms[i].localEulerAngles = new Vector3(swing * (i == 0 ? -0.7f : 0.7f), 0, 0);
            var lp = pivot.localPosition;
            lp.y = flota > 0 ? flota + Mathf.Sin(animFrame * 0.14f) * 0.14f : Mathf.Abs(Mathf.Sin(animFrame * 0.28f)) * 0.1f * u;
            pivot.localPosition = lp;
            if (baseTipo == "caja") pivot.localEulerAngles = new Vector3(0, 0, Mathf.Sin(animFrame * 0.14f) * 5);
            if (alas.Count == 2)
            {
                float f = Mathf.Sin(animFrame * 0.45f) * 32;
                alas[0].localEulerAngles = new Vector3(0, 0, -20 - f);
                alas[1].localEulerAngles = new Vector3(0, 0, 20 + f);
            }
        }

        void ActualizarTinte()
        {
            if (destello > 0) destello -= 1;
            string estado = destello > 0 ? "golpe" : freezeTimer > 0 ? "hielo" : fireTimer > 0 ? "fuego" : poisonTimer > 0 ? "veneno" : "";
            if (estado == tinteActual) return;
            tinteActual = estado;
            if (modelo != null) { modelo.Tinte(estado); return; }
            Color32 baseC;
            switch (estado)
            {
                case "golpe": baseC = Datos.C(255, 255, 255); break;
                case "hielo": baseC = Datos.C(140, 200, 255); break;
                case "fuego": baseC = Datos.C(255, 150, 90); break;
                case "veneno": baseC = Datos.C(150, 255, 130); break;
                default: baseC = baseColor; break;
            }
            foreach (var (rend, delta, alfa) in tintables)
            {
                var c = Materiales.Tinte(baseC, delta);
                c.a = (byte)Mathf.RoundToInt(alfa * 255);
                Piezas.Color(rend, c, alfa < 1f);
            }
        }

        /// <summary>Cada frame: barra de vida mirando a la cámara.</summary>
        public void RefrescarBarra(Quaternion rotCamara)
        {
            if (barFill == null || health >= maxHealth || eliminado || !VisibleEnNiebla) return;
            barPivot.rotation = rotCamara;
            float ratio = Mathf.Max(0f, health / maxHealth);
            // La parte clara (daño reciente) baja poco a poco hasta la vida actual
            if (barLag > ratio) { barLag = Mathf.Max(ratio, barLag - Time.unscaledDeltaTime * 0.6f); barLagPivot.localScale = new Vector3(barLag, 1, 1); }
            else barLag = ratio;
            if (Mathf.Abs(ratio - barRatio) < 0.005f) return;
            if (!barPivot.gameObject.activeSelf) { barPivot.gameObject.SetActive(true); barLag = barRatio; barLagPivot.localScale = new Vector3(barLag, 1, 1); }
            barRatio = ratio;
            barFillPivot.localScale = new Vector3(ratio, 1, 1);
            Piezas.Color(barFill, ratio > 0.5f ? Datos.C(70, 215, 70) : ratio > 0.25f ? Datos.C(235, 195, 45) : Datos.C(230, 60, 40), true);
        }

        /// <summary>Lo llama el proyectil al impactar: destello y reacción del modelo.</summary>
        public void Golpeado()
        {
            destello = 4;
            modelo?.Golpe();
        }

        /// <summary>Muerte con animación: el cuerpo se queda unos instantes (cae, se hunde) y luego desaparece.</summary>
        public void Morir()
        {
            if (!tr) return;
            if (barPivot) barPivot.gameObject.SetActive(false);
            if (!VisibleEnNiebla) { Destruir(); return; }   // muere dentro de la niebla: sin cuerpo ni efectos
            var centro = Pos + new Vector3(0, r, 0);
            s.efectos.AddMuerte(centro, alto, Datos.EsJefe(tipo) || alto > 1.3f);
            modelo?.IniciarMuerte();
            s.efectos.AddCadaver(tr, pivot, modelo, alto);
        }

        public void Destruir() { if (tr) Object.Destroy(tr.gameObject); }
    }
}
