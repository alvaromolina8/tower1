// Mapa de una partida: caminos, alturas, terreno, decoración, castillos y portales
// (port de GameSession._build_map y sus ayudantes en juego3d.py).
using System.Collections.Generic;
using UnityEngine;

namespace RogueTower
{
    public class Mapa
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

        readonly List<Transform> nubes = new List<Transform>();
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

        // ---------- Terreno: una malla con un submesh por tono ----------
        void ConstruirTerreno()
        {
            var ruido = Ruido(7);
            var ens = new Ensamblador();
            const int TONOS = 5;
            var tonos = new Color32[TONOS];
            for (int i = 0; i < TONOS; i++) tonos[i] = Color32.Lerp(sueloOscuro, sueloClaro, i / (TONOS - 1f));
            Color32 pared = Materiales.Tinte(esDesierto ? Datos.C(190, 150, 110) : Datos.C(126, 96, 66), 0);
            Color32 paredOsc = Materiales.Tinte(pared, -0.15f);
            Color32 borde = Materiales.Tinte(sueloClaro, 0.12f);
            var cuadro = Mallas.Cubo;
            for (int gx = 0; gx < W; gx++)
                for (int gy = 0; gy < H; gy++)
                {
                    if (celdasCamino.Contains(new Vector2Int(gx, gy))) continue;
                    int h = alturas[gx, gy];
                    float n = ruido(gx, gy);
                    int tono = Mathf.Clamp(Mathf.RoundToInt(n * (TONOS - 1) + (((gx + gy) & 1) == 0 ? 0.25f : -0.25f) + h * 0.12f), 0, TONOS - 1);
                    float y = h * Datos.ALTURA_PASO;
                    // Tapa superior
                    ens.Add(cuadro, new Vector3(gx + 0.5f, y - 0.05f, gy + 0.5f), new Vector3(1f, 0.1f, 1f), tonos[tono]);
                    // Paredes hacia vecinos más bajos (estratos a dos tonos)
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = gx + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = gy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        int hv = Dentro(nx, ny) ? alturas[nx, ny] : 0;
                        if (hv >= h) continue;
                        for (int lv = hv; lv < h; lv++)
                        {
                            float y0 = lv * Datos.ALTURA_PASO, y1 = (lv + 1) * Datos.ALTURA_PASO;
                            var c = new Vector3(gx + 0.5f + (nx - gx) * 0.5f, (y0 + y1) / 2 - 0.05f, gy + 0.5f + (ny - gy) * 0.5f);
                            var esc = nx != gx ? new Vector3(0.02f, y1 - y0, 1f) : new Vector3(1f, y1 - y0, 0.02f);
                            ens.Add(cuadro, c, esc, (lv & 1) == 0 ? pared : paredOsc);
                        }
                        // Borde iluminado arriba de la pared
                        var cb = new Vector3(gx + 0.5f + (nx - gx) * 0.44f, y + 0.005f, gy + 0.5f + (ny - gy) * 0.44f);
                        ens.Add(cuadro, cb, nx != gx ? new Vector3(0.12f, 0.02f, 1f) : new Vector3(1f, 0.02f, 0.12f), borde);
                    }
                }
            var go = ens.Construir(raiz, "Terreno");
            if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        void ConstruirCamino()
        {
            var ens = new Ensamblador();
            var bordeCol = Materiales.Tinte(colorCamino, -0.12f);
            var huella = Materiales.Tinte(colorCamino, -0.2f);
            foreach (var c in celdasCamino)
            {
                bool borde = false;
                for (int ox = -1; ox <= 1 && !borde; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                        if (!celdasCamino.Contains(new Vector2Int(c.x + ox, c.y + oy))) { borde = true; break; }
                ens.Add(Mallas.Cubo, new Vector3(c.x + 0.5f, -0.04f, c.y + 0.5f), new Vector3(1f, 0.1f, 1f), borde ? bordeCol : colorCamino);
                if (Rnd.Valor < 0.12f)
                    ens.Add(Mallas.Disco, new Vector3(c.x + Rnd.Uniforme(0.25f, 0.75f), 0.015f, c.y + Rnd.Uniforme(0.25f, 0.75f)),
                            new Vector3(0.18f, 1, 0.26f), huella, rot: new Vector3(0, Rnd.Uniforme(0, 180), 0));
            }
            var go = ens.Construir(raiz, "Camino");
            if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- Decoración ----------
        bool CeldaLibre(int gx, int gy, int margen = 0)
        {
            if (!(gx >= 1 && gx < W - 1 && gy >= 1 && gy < H - 1)) return false;
            var c = new Vector2Int(gx, gy);
            if (celdasDeco.Contains(c) || celdasCastillo.Contains(c)) return false;
            for (int ox = -margen; ox <= margen; ox++)
                for (int oy = -margen; oy <= margen; oy++)
                    if (celdasCamino.Contains(new Vector2Int(gx + ox, gy + oy))) return false;
            return true;
        }

        void Decorar()
        {
            var d = new Ensamblador();
            int grandes = 150, intentos = 0;
            while (grandes > 0 && intentos < 4000)
            {
                intentos++;
                int gx = Rnd.Entre(1, W - 2), gy = Rnd.Entre(1, H - 2);
                if (!CeldaLibre(gx, gy)) continue;
                bool cerca = false;
                foreach (int ox in new[] { -2, 0, 2 })
                    foreach (int oy in new[] { -2, 0, 2 })
                        if (celdasCamino.Contains(new Vector2Int(gx + ox, gy + oy))) cerca = true;
                if (cerca && Rnd.Valor < 0.7f) continue;
                celdasDeco.Add(new Vector2Int(gx, gy));
                grandes--;
                var p = PosCelda(gx, gy, Suelo(gx, gy)) + new Vector3(Rnd.Uniforme(-0.15f, 0.15f), 0, Rnd.Uniforme(-0.15f, 0.15f));
                float r = Rnd.Valor;
                if (esDesierto)
                {
                    if (r < 0.45f) Cactus(d, p);
                    else if (r < 0.75f) Rocas(d, p, Datos.C(196, 140, 96));
                    else if (r < 0.9f) ArbustoSeco(d, p);
                    else Palmera(d, p);
                }
                else
                {
                    if (r < 0.42f) Pino(d, p);
                    else if (r < 0.74f) Arbol(d, p);
                    else if (r < 0.88f) Rocas(d, p, Datos.C(128, 128, 134));
                    else Arbusto(d, p);
                }
            }
            // Detalles pequeños: no bloquean la construcción
            for (int i = 0; i < 420; i++)
            {
                int gx = Rnd.Entre(1, W - 2), gy = Rnd.Entre(1, H - 2);
                var c = new Vector2Int(gx, gy);
                if (celdasCamino.Contains(c) || celdasCastillo.Contains(c) || celdasDeco.Contains(c)) continue;
                var p = PosCelda(gx, gy, Suelo(gx, gy)) + new Vector3(Rnd.Uniforme(-0.4f, 0.4f), 0, Rnd.Uniforme(-0.4f, 0.4f));
                float r = Rnd.Valor;
                if (esDesierto)
                {
                    if (r < 0.7f) Piedrita(d, p, Datos.C(205, 160, 115)); else Hueso(d, p);
                }
                else
                {
                    if (r < 0.5f) Hierba(d, p);
                    else if (r < 0.85f) Flores(d, p);
                    else if (r < 0.95f) Piedrita(d, p, Datos.C(140, 140, 146));
                    else Seta(d, p);
                }
            }
            // Piedras sueltas en los bordes del camino
            foreach (var c in celdasCamino)
            {
                if (Rnd.Valor > 0.10f) continue;
                foreach (var v in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                {
                    var nb = c + v;
                    if (!celdasCamino.Contains(nb) && !celdasCastillo.Contains(nb) && Dentro(nb.x, nb.y))
                    {
                        Piedrita(d, new Vector3((c.x + nb.x) / 2f + 0.5f, 0, (c.y + nb.y) / 2f + 0.5f),
                                 esDesierto ? Datos.C(190, 150, 110) : Datos.C(165, 158, 148));
                        break;
                    }
                }
            }
            d.Construir(raiz, "Decoracion");
        }

        static float U(float a, float b) => Rnd.Uniforme(a, b);

        void Pino(Ensamblador d, Vector3 p)
        {
            float s = U(0.8f, 1.35f);
            var verde = Materiales.Tinte(Datos.C(38, 110, 58), U(-0.08f, 0.08f));
            d.Add(Mallas.Cilindro(6), p, new Vector3(0.18f, 0.5f, 0.18f) * s, Datos.C(96, 64, 38));
            for (int k = 0; k < 3; k++)
                d.Add(Mallas.Cono(8), p + new Vector3(0, (0.35f + k * 0.42f) * s, 0), new Vector3(1.1f - k * 0.27f, 0.75f, 1.1f - k * 0.27f) * s,
                      Materiales.Tinte(verde, k * 0.06f), rot: new Vector3(0, U(0, 90), 0));
        }

        void Arbol(Ensamblador d, Vector3 p)
        {
            float s = U(0.8f, 1.25f);
            var copa = Materiales.Tinte(esDesierto ? Datos.C(120, 140, 60) : Datos.C(64, 150, 64), U(-0.12f, 0.1f));
            d.Add(Mallas.Cilindro(6), p, new Vector3(0.2f, 0.75f, 0.2f) * s, Datos.C(110, 74, 44));
            d.Add(Mallas.Icosfera, p + new Vector3(0, 1.05f * s, 0), new Vector3(1.05f, 0.9f, 1.05f) * s, copa);
            d.Add(Mallas.Icosfera, p + new Vector3(0.28f * s, 1.3f * s, 0.1f * s), new Vector3(0.62f, 0.55f, 0.62f) * s, Materiales.Tinte(copa, 0.08f));
            d.Add(Mallas.Icosfera, p + new Vector3(-0.25f * s, 0.92f * s, -0.15f * s), new Vector3(0.6f, 0.5f, 0.6f) * s, Materiales.Tinte(copa, -0.06f));
        }

        void Arbusto(Ensamblador d, Vector3 p)
        {
            var c = Materiales.Tinte(sueloOscuro, -0.1f);
            for (int k = 0; k < 3; k++)
                d.Add(Mallas.Icosfera, p + new Vector3(U(-0.2f, 0.2f), 0.18f, U(-0.2f, 0.2f)), new Vector3(0.5f, 0.38f, 0.5f) * U(0.8f, 1.2f), Materiales.Tinte(c, k * 0.05f));
        }

        void Rocas(Ensamblador d, Vector3 p, Color32 col)
        {
            for (int k = 0; k < 3; k++)
            {
                float s = U(0.25f, 0.6f) * (k == 0 ? 1.3f : 1f);
                d.Add(Mallas.Icosfera, p + new Vector3(U(-0.25f, 0.25f), s * 0.3f, U(-0.25f, 0.25f)), new Vector3(s, s * 0.75f, s * 0.9f),
                      Materiales.Tinte(col, U(-0.1f, 0.08f)), rot: new Vector3(0, U(0, 180), 0));
            }
        }

        void Piedrita(Ensamblador d, Vector3 p, Color32 col)
        {
            float s = U(0.08f, 0.16f);
            d.Add(Mallas.Icosfera, p + new Vector3(0, s * 0.25f, 0), new Vector3(s, s * 0.6f, s * 0.85f), Materiales.Tinte(col, U(-0.08f, 0.06f)));
        }

        void Hierba(Ensamblador d, Vector3 p)
        {
            var c = Materiales.Tinte(sueloClaro, U(-0.12f, 0.1f));
            for (int k = 0; k < 3; k++)
            {
                float alto = U(0.14f, 0.26f);
                d.Add(Mallas.Cono(4), p + new Vector3(U(-0.08f, 0.08f), alto / 2, U(-0.08f, 0.08f)), new Vector3(0.05f, alto, 0.05f), c,
                      rot: new Vector3(U(-15, 15), 0, U(-15, 15)));
            }
        }

        void Flores(Ensamblador d, Vector3 p)
        {
            var colores = new[] { Datos.C(240, 80, 90), Datos.C(250, 220, 80), Datos.C(240, 240, 250), Datos.C(170, 110, 230) };
            var c = colores[Random.Range(0, colores.Length)];
            for (int k = 0; k < 3; k++)
            {
                var q = p + new Vector3(U(-0.12f, 0.12f), 0, U(-0.12f, 0.12f));
                d.Add(Mallas.Cilindro(4), q, new Vector3(0.015f, 0.14f, 0.015f), Datos.C(60, 120, 50));
                d.Add(Mallas.Icosfera, q + new Vector3(0, 0.15f, 0), 0.06f, c);
            }
        }

        void Seta(Ensamblador d, Vector3 p)
        {
            d.Add(Mallas.Cilindro(6), p, new Vector3(0.05f, 0.1f, 0.05f), Datos.C(235, 225, 205));
            d.Add(Mallas.Esfera, p + new Vector3(0, 0.11f, 0), new Vector3(0.16f, 0.08f, 0.16f), Datos.C(200, 50, 45));
        }

        void Cactus(Ensamblador d, Vector3 p)
        {
            float s = U(0.8f, 1.3f);
            var v = Materiales.Tinte(Datos.C(70, 140, 70), U(-0.08f, 0.08f));
            d.Add(Mallas.Cilindro(8), p, new Vector3(0.28f, 1.3f, 0.28f) * s, v);
            d.Add(Mallas.Esfera, p + new Vector3(0, 1.3f * s, 0), 0.28f * s, v);
            for (int k = -1; k <= 1; k += 2)
            {
                if (Rnd.Valor < 0.3f) continue;
                float hy = U(0.45f, 0.8f) * s;
                d.Add(Mallas.Cilindro(8), p + new Vector3(0.14f * k * s, hy, 0), new Vector3(0.3f, 0.14f, 0.14f) * s, v, rot: new Vector3(0, 0, 90 * k));
                d.Add(Mallas.Cilindro(8), p + new Vector3(0.32f * k * s, hy, 0), new Vector3(0.16f, 0.45f, 0.16f) * s, v);
            }
        }

        void ArbustoSeco(Ensamblador d, Vector3 p)
        {
            var c = Datos.C(140, 110, 70);
            for (int k = 0; k < 6; k++)
                d.Add(Mallas.Cilindro(4), p, new Vector3(0.03f, 0.45f, 0.03f), c, rot: new Vector3(U(-50, 50), U(0, 180), U(-50, 50)));
        }

        void Palmera(Ensamblador d, Vector3 p)
        {
            float s = U(0.9f, 1.2f);
            var tronco = Datos.C(150, 110, 70);
            for (int k = 0; k < 5; k++)
                d.Add(Mallas.Cilindro(6), p + new Vector3(k * 0.05f * s, k * 0.42f * s, 0), new Vector3(0.2f - k * 0.015f, 0.44f, 0.2f - k * 0.015f) * s,
                      Materiales.Tinte(tronco, (k & 1) * 0.08f), rot: new Vector3(0, 0, -4));
            var top = p + new Vector3(0.25f * s, 2.15f * s, 0);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60;
                d.Push(top, new Vector3(0, a, 0));
                d.Add(Mallas.Cubo, new Vector3(0.45f * s, -0.1f * s, 0), new Vector3(0.9f, 0.04f, 0.25f) * s, Datos.C(70, 150, 60), rot: new Vector3(0, 0, -22));
                d.Pop();
            }
            d.Add(Mallas.Esfera, top + new Vector3(0, -0.1f, 0), 0.18f * s, Datos.C(110, 80, 40));
        }

        void Hueso(Ensamblador d, Vector3 p)
        {
            var c = Datos.C(235, 228, 210);
            float a = U(0, 180);
            d.Push(p + new Vector3(0, 0.03f, 0), new Vector3(0, a, 0));
            d.Add(Mallas.Cubo, Vector3.zero, new Vector3(0.3f, 0.04f, 0.04f), c);
            d.Add(Mallas.Esfera, new Vector3(0.16f, 0, 0), 0.08f, c);
            d.Add(Mallas.Esfera, new Vector3(-0.16f, 0, 0), 0.08f, c);
            d.Pop();
        }

        // ---------- Isla, agua y nubes ----------
        void ConstruirIsla()
        {
            var tierra = esDesierto ? Datos.C(176, 132, 90) : Datos.C(112, 84, 58);
            var arena = esDesierto ? Datos.C(236, 210, 165) : Datos.C(226, 208, 160);
            var agua = esDesierto ? Datos.C(70, 150, 160) : Datos.C(46, 110, 165);
            var aguaClara = esDesierto ? Datos.C(110, 190, 185) : Datos.C(80, 165, 190);
            var ens = new Ensamblador();
            ens.Add(Mallas.Cubo, new Vector3(W / 2f, -1.6f, H / 2f), new Vector3(W, 3f, H), tierra);
            ens.Add(Mallas.Cubo, new Vector3(W / 2f, -0.52f, H / 2f), new Vector3(W + 2.4f, 0.56f, H + 2.4f), arena);
            for (int i = 0; i < 40; i++)
            {
                float x, z;
                if (Rnd.Entre(0, 3) < 2)
                {
                    x = U(-6, W + 6);
                    z = Rnd.Valor < 0.5f ? U(-7, -2.5f) : U(H + 2.5f, H + 7);
                }
                else
                {
                    z = U(-6, H + 6);
                    x = Rnd.Valor < 0.5f ? U(-7, -2.5f) : U(W + 2.5f, W + 7);
                }
                Rocas(ens, new Vector3(x, -0.45f, z), esDesierto ? Datos.C(180, 130, 95) : Datos.C(120, 118, 125));
            }
            ens.Construir(raiz, "Isla");
            Piezas.P(raiz, Mallas.Cubo, new Vector3(W / 2f, -0.42f, H / 2f), new Vector3(W + 16, 0.04f, H + 16), aguaClara).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Piezas.P(raiz, Mallas.Cubo, new Vector3(W / 2f, -0.46f, H / 2f), new Vector3(900, 0.04f, 900), agua).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void CrearNubes()
        {
            if (esDesierto) return;
            for (int i = 0; i < 12; i++)
            {
                var ens = new Ensamblador();
                int n = Rnd.Entre(3, 5);
                for (int k = 0; k < n; k++)
                    ens.Add(Mallas.Icosfera, new Vector3(U(-2.2f, 2.2f), U(-0.3f, 0.5f), U(-1, 1)),
                            new Vector3(U(1.2f, 2f), U(0.8f, 1.1f), U(1f, 1.5f)), Datos.C(250, 250, 255));
                var nube = ens.Construir(raiz, "Nube", sombras: false);
                float borde = Rnd.Valor < 0.5f ? U(-25, -8) : U(H + 8, H + 25);
                nube.transform.position = new Vector3(U(-30, W + 30), U(12, 17), borde);
                nubes.Add(nube.transform);
            }
        }

        public void Animar(float dt)
        {
            foreach (var n in nubes)
            {
                var p = n.position;
                p.x += dt * 0.8f;
                if (p.x > W + 35) p.x = -35;
                n.position = p;
            }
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
