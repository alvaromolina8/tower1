// Mapa de una partida: caminos, alturas, terreno, decoración, castillos y portales
// (port de GameSession._build_map y sus ayudantes en juego3d.py).
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public partial class Mapa
    {
        public const int W = Datos.GRID_W, H = Datos.GRID_H;
        public readonly List<List<Vector2Int>> caminos;
        public readonly HashSet<Vector2Int> celdasCamino = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> celdasCastillo = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> celdasDeco = new HashSet<Vector2Int>();
        public readonly int[,] alturas = new int[W, H];
        public readonly bool esDesierto;
        public Color32 sueloClaro, sueloOscuro, colorCamino;
        public readonly Transform raiz;

        readonly List<(Transform anillo, Transform nucleo, Transform[] chispas)> portales = new List<(Transform, Transform, Transform[])>();

        public static Vector3 PosCelda(int gx, int gy, float y = 0) => new Vector3(gx + 0.5f, y, gy + 0.5f);
        public static Vector3 PosCelda(Vector2Int c, float y = 0) => PosCelda(c.x, c.y, y);

        public bool Dentro(int gx, int gy) => gx >= 0 && gx < W && gy >= 0 && gy < H;
        public int Altura(int gx, int gy) => Dentro(gx, gy) ? alturas[gx, gy] : 0;
        public float Suelo(int gx, int gy) => Altura(gx, gy) * Datos.ALTURA_PASO;

        public Mapa(Transform padre, string modo, int nivel, string dificultad)
        {
            raiz = Piezas.Nueva(padre, "Mapa").transform;
            esDesierto = modo == "campana" && nivel == 5;
            IniciarEntorno(modo, nivel);
            if (modo == "infinito") caminos = Caminos.CaminosInfinitos(dificultad);
            else if (esDesierto) caminos = Caminos.CaminosDesierto();
            else caminos = Caminos.CaminosNivel(nivel);

            foreach (var c in caminos) foreach (var p in c) celdasCamino.Add(p);
            foreach (var c in caminos)
            {
                var m = c[c.Count - 1];
                for (int ox = -3; ox <= 3; ox++)
                    for (int oy = -3; oy <= 3; oy++) celdasCastillo.Add(new Vector2Int(m.x + ox, m.y + oy));
            }

            if (esDesierto) { sueloClaro = Datos.C(237, 201, 175); sueloOscuro = Datos.C(210, 180, 140); colorCamino = Datos.C(180, 150, 120); }
            else if (modo == "campana" && Caminos.NIVELES.ContainsKey(nivel))
            {
                var n = Caminos.NIVELES[nivel];
                sueloClaro = n.sueloClaro; sueloOscuro = n.sueloOscuro; colorCamino = n.camino;
            }
            else { sueloClaro = Datos.C(58, 163, 68); sueloOscuro = Datos.C(45, 135, 55); colorCamino = Datos.C(194, 178, 128); }

            GenerarAlturas();
            ConstruirTerreno();
            ConstruirCamino();
            Decorar();
            ConstruirIsla();
            CrearNubes();

            var metas = new List<Vector2Int>();
            foreach (var c in caminos) if (!metas.Contains(c[c.Count - 1])) metas.Add(c[c.Count - 1]);
            foreach (var g in metas) ConstruirCastillo(PosCelda(g));
            var inicios = new List<Vector2Int>();
            foreach (var c in caminos)
                if (!inicios.Contains(c[0])) { inicios.Add(c[0]); ConstruirPortal(PosCelda(c[0]), c); }
        }

        // ---------- Alturas ----------
        void GenerarAlturas()
        {
            const int paso = 9;
            int cw = W / paso + 3, ch = H / paso + 3;
            var coarse = new float[cw, ch];
            for (int x = 0; x < cw; x++) for (int y = 0; y < ch; y++) coarse[x, y] = Rnd.Uniforme(-1.5f, 6.5f);
            for (int gx = 0; gx < W; gx++)
                for (int gy = 0; gy < H; gy++)
                {
                    float fx = (float)gx / paso, fy = (float)gy / paso;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    float v = (coarse[x0, y0] * (1 - tx) + coarse[x0 + 1, y0] * tx) * (1 - ty)
                            + (coarse[x0, y0 + 1] * (1 - tx) + coarse[x0 + 1, y0 + 1] * tx) * ty;
                    alturas[gx, gy] = Mathf.Clamp(Mathf.RoundToInt(v), 0, 5);
                }
            foreach (var c in celdasCamino) alturas[c.x, c.y] = 0;
            foreach (var c in celdasCastillo) if (Dentro(c.x, c.y)) alturas[c.x, c.y] = 0;
        }

        static Func2 Ruido(int paso)
        {
            int cw = W / paso + 3, ch = H / paso + 3;
            var coarse = new float[cw, ch];
            for (int x = 0; x < cw; x++) for (int y = 0; y < ch; y++) coarse[x, y] = Rnd.Valor;
            return (gx, gy) =>
            {
                float fx = gx / paso, fy = gy / paso;
                int x0 = Mathf.Clamp((int)fx, 0, cw - 2), y0 = Mathf.Clamp((int)fy, 0, ch - 2);
                float tx = fx - x0, ty = fy - y0;
                return (coarse[x0, y0] * (1 - tx) + coarse[x0 + 1, y0] * tx) * (1 - ty)
                     + (coarse[x0, y0 + 1] * (1 - tx) + coarse[x0 + 1, y0 + 1] * tx) * ty;
            };
        }

        delegate float Func2(float x, float y);

        public void Animar(float dt)
        {
            AnimarEntorno(dt);
            float t = Time.time;
            foreach (var (anillo, nucleo, chispas) in portales)
            {
                anillo.Rotate(0, 0, dt * 90, Space.Self);
                nucleo.Rotate(0, 0, -dt * 140, Space.Self);
                float s = 1 + Mathf.Sin(t * 3) * 0.06f;
                nucleo.localScale = new Vector3(1.05f * s, 1.5f * s, 1);
                for (int k = 0; k < chispas.Length; k++)
                {
                    float a = t * 1.6f + k * (2 * Mathf.PI / chispas.Length);
                    chispas[k].localPosition = new Vector3(Mathf.Cos(a) * 0.75f, 1.0f + Mathf.Sin(a) * 0.95f, 0);
                }
            }
        }

        // ---------- Castillo y portal ----------
        void ConstruirCastillo(Vector3 p)
        {
            // Modelo de Blender/KayKit (Scripts/Torres/ModeloArte.cs); si no está, el castillo por código de abajo
            if (CastilloArte.Construir(raiz, p)) return;
            Color32 piedra = Datos.C(118, 116, 126), piedraC = Datos.C(150, 148, 160), techo = Datos.C(178, 48, 44), madera = Datos.C(101, 67, 33);
            var e = new Ensamblador();
            e.Push(p);
            e.Add(Mallas.Cubo, new Vector3(0, 0.08f, 0), new Vector3(6.2f, 0.16f, 6.2f), Materiales.Tinte(piedra, -0.2f));
            e.Add(Mallas.Cubo, new Vector3(0, 0.2f, 0), new Vector3(5.6f, 0.16f, 5.6f), Materiales.Tinte(piedra, -0.1f));
            var muros = new[] { (0f, -2.4f, 4.6f, 0.55f), (0f, 2.4f, 4.6f, 0.55f), (-2.4f, 0f, 0.55f, 4.6f), (2.4f, 0f, 0.55f, 4.6f) };
            foreach (var (ox, oz, sx, sz) in muros)
            {
                e.Add(Mallas.Cubo, new Vector3(ox, 1.05f, oz), new Vector3(sx, 1.8f, sz), piedra);
                e.Add(Mallas.Cubo, new Vector3(ox, 1.75f, oz), new Vector3(sx + 0.04f, 0.12f, sz + 0.04f), piedraC);
                e.Add(Mallas.Cubo, new Vector3(ox, 0.4f, oz), new Vector3(sx + 0.06f, 0.3f, sz + 0.06f), Materiales.Tinte(piedra, -0.12f));
                for (int k = 0; k < 6; k++)
                {
                    float f = (k / 5f - 0.5f) * (sx > sz ? sx - 0.4f : 0);
                    float fz = (k / 5f - 0.5f) * (sz > sx ? sz - 0.4f : 0);
                    e.Add(Mallas.Cubo, new Vector3(ox + f, 2.05f, oz + fz), new Vector3(0.3f, 0.36f, 0.3f), piedraC);
                }
            }
            foreach (float sx in new[] { -2.4f, 2.4f })
                foreach (float sz in new[] { -2.4f, 2.4f })
                {
                    var q = new Vector3(sx, 0, sz);
                    e.Add(Mallas.Cilindro(12), q, new Vector3(1.3f, 3f, 1.3f), piedraC);
                    e.Add(Mallas.Cilindro(12), q + new Vector3(0, 0.2f, 0), new Vector3(1.45f, 0.4f, 1.45f), Materiales.Tinte(piedra, -0.1f));
                    e.Add(Mallas.Cilindro(12), q + new Vector3(0, 2.9f, 0), new Vector3(1.55f, 0.3f, 1.55f), piedra);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4;
                        e.Add(Mallas.Cubo, q + new Vector3(Mathf.Cos(a) * 0.68f, 3.3f, Mathf.Sin(a) * 0.68f), new Vector3(0.22f, 0.25f, 0.22f), piedraC,
                              rot: new Vector3(0, -a * Mathf.Rad2Deg, 0));
                    }
                    e.Add(Mallas.Cono(12), q + new Vector3(0, 3.95f, 0), new Vector3(1.45f, 1.4f, 1.45f), techo);
                    e.Add(Mallas.Cubo, q + new Vector3(0, 5.0f, 0), new Vector3(0.06f, 0.8f, 0.06f), madera);
                    e.Add(Mallas.Quad, q + new Vector3(0.3f, 5.15f, 0), new Vector3(0.5f, 0.3f, 1), Datos.C(200, 45, 45), true);
                    e.Add(Mallas.Quad, q + new Vector3(0, 2.0f, sz < 0 ? -0.66f : 0.66f), new Vector3(0.18f, 0.32f, 1), Datos.C(255, 210, 110), true);
                }
            e.Add(Mallas.Cilindro(14), Vector3.zero, new Vector3(2.1f, 4.4f, 2.1f), piedra);
            e.Add(Mallas.Cilindro(14), new Vector3(0, 2.2f, 0), new Vector3(2.18f, 0.14f, 2.18f), piedraC);
            e.Add(Mallas.Cilindro(14), new Vector3(0, 4.25f, 0), new Vector3(2.4f, 0.3f, 2.4f), piedraC);
            e.Add(Mallas.Cono(14), new Vector3(0, 5.35f, 0), new Vector3(2.5f, 2.0f, 2.5f), techo);
            e.Add(Mallas.Cubo, new Vector3(0, 6.7f, 0), new Vector3(0.08f, 1f, 0.08f), madera);
            e.Add(Mallas.Quad, new Vector3(0.4f, 6.95f, 0), new Vector3(0.7f, 0.42f, 1), Datos.C(255, 215, 0), true);
            foreach (int ang in new[] { 0, 90, 180, 270 })
            {
                float rad = ang * Mathf.Deg2Rad;
                e.Add(Mallas.Quad, new Vector3(Mathf.Sin(rad) * 1.06f, 3.1f, Mathf.Cos(rad) * 1.06f), new Vector3(0.3f, 0.5f, 1), Datos.C(255, 215, 120), true,
                      new Vector3(0, ang, 0));
            }
            // Puerta mirando al oeste (de donde vienen los enemigos)
            e.Add(Mallas.Cubo, new Vector3(-2.48f, 0.85f, 0), new Vector3(0.2f, 1.3f, 1.1f), madera);
            e.Add(Mallas.Cilindro(12), new Vector3(-2.48f, 1.45f, 0), new Vector3(1.0f, 0.2f, 1.0f), madera, rot: new Vector3(0, 0, 90));
            foreach (float k in new[] { -0.3f, 0f, 0.3f })
                e.Add(Mallas.Cubo, new Vector3(-2.6f, 1.0f, k), new Vector3(0.05f, 1.6f, 0.06f), Datos.C(70, 45, 20));
            e.Add(Mallas.Cubo, new Vector3(-2.62f, 0.95f, 0), new Vector3(0.04f, 0.08f, 1.05f), Datos.C(60, 60, 66));
            foreach (float k in new[] { -0.85f, 0.85f })
            {
                e.Add(Mallas.Cubo, new Vector3(-2.75f, 1.3f, k), new Vector3(0.07f, 0.4f, 0.07f), madera);
                e.Add(Mallas.Cono(6), new Vector3(-2.75f, 1.6f, k), new Vector3(0.14f, 0.26f, 0.14f), Datos.C(255, 170, 50), true);
            }
            e.Pop();
            e.Construir(raiz, "Castillo");
            // Mejora: luz cálida de antorchas en la puerta
            var luz = Piezas.Nueva(raiz, p + new Vector3(-3.1f, 1.6f, 0)).AddComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(1f, 0.65f, 0.3f); luz.range = 4f; luz.intensity = 2.5f;
        }

        void ConstruirPortal(Vector3 p, List<Vector2Int> camino)
        {
            var portal = Piezas.Nueva(raiz, "Portal").transform;
            portal.position = p;
            if (camino.Count > 1)
            {
                float dx = camino[1].x - camino[0].x, dz = camino[1].y - camino[0].y;
                portal.eulerAngles = new Vector3(0, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0);
            }
            var piedra = Datos.C(92, 86, 104);
            var e = new Ensamblador();
            foreach (float sx in new[] { -0.75f, 0.75f })
                for (int k = 0; k < 4; k++)
                    e.Add(Mallas.Cubo, new Vector3(sx + U(-0.03f, 0.03f), 0.22f + k * 0.42f, 0), new Vector3(0.42f, 0.4f, 0.46f), Materiales.Tinte(piedra, U(-0.06f, 0.06f)));
            for (int k = 0; k < 7; k++)
            {
                float a = Mathf.PI * k / 6;
                e.Add(Mallas.Cubo, new Vector3(Mathf.Cos(a) * 0.78f, 1.8f + Mathf.Sin(a) * 0.6f, 0), new Vector3(0.4f, 0.34f, 0.48f), Materiales.Tinte(piedra, 0.05f),
                      rot: new Vector3(0, 0, -a * Mathf.Rad2Deg + 90));
            }
            e.Add(Mallas.Diamante, new Vector3(0, 2.55f, 0), new Vector3(0.3f, 0.4f, 0.3f), Datos.C(190, 110, 255), true);
            e.Add(Mallas.Cubo, new Vector3(0, 0.04f, 0), new Vector3(2.1f, 0.08f, 1.0f), Materiales.Tinte(piedra, -0.15f));
            e.Construir(portal, "PortalPiedra");
            // Remolino: discos verticales (Disco está en XZ: girado 90 en X)
            var anillo = Piezas.Nueva(portal, new Vector3(0, 1.15f, 0)).transform;
            Piezas.P(anillo, Mallas.Disco, Vector3.zero, new Vector3(1.2f, 1, 1.75f), Datos.C(120, 40, 200), true, new Vector3(90, 0, 0));
            var nucleo = Piezas.Nueva(portal, new Vector3(0, 1.15f, -0.01f)).transform;
            Piezas.P(nucleo, Mallas.Disco, Vector3.zero, Vector3.one, Datos.C(190, 100, 250), true, new Vector3(90, 0, 0));
            Piezas.P(portal, Mallas.Disco, new Vector3(0, 1.15f, -0.02f), new Vector3(0.55f, 1, 0.8f), Datos.C(245, 215, 255), true, new Vector3(90, 0, 0));
            var chispas = new Transform[5];
            for (int i = 0; i < 5; i++) chispas[i] = Piezas.P(portal, Mallas.Diamante, Vector3.zero, 0.09f, Datos.C(230, 180, 255), true).transform;
            var luz = Piezas.Nueva(portal, new Vector3(0, 1.2f, -0.6f)).AddComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(0.7f, 0.4f, 1f); luz.range = 5f; luz.intensity = 2f;
            portales.Add((anillo, nucleo, chispas));
        }
    }
}
