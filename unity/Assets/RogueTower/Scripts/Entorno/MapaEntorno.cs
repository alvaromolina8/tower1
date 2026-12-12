// Escenario del mapa: suelo con textura generada, desniveles de roca, decoración (modelos KayKit con
// respaldo por código), playa, agua animada, islotes y nubes. Es la otra mitad de la clase Mapa (Mapa.cs).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public partial class Mapa
    {
        /// <summary>El último mapa creado (para que el ambiente sepa el bioma y el nivel).</summary>
        public static Mapa Actual { get; private set; }
        public Bioma bioma { get; private set; }
        public int nivelMapa { get; private set; }
        public string modoMapa { get; private set; }

        readonly List<(Transform t, float vel)> nubes = new List<(Transform, float)>();
        Material matAgua, matEspuma;
        Vector2 despAgua;
        int semilla;

        const float NIVEL_AGUA = -0.42f;
        const float FONDO_PAREDES = -0.75f;

        static readonly string[] ARBOLES = { "tree_single_A", "tree_single_B" };
        static readonly string[] GRUPOS = { "trees_A_small", "trees_B_small" };
        static readonly string[] ROCAS = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
        static readonly string[] TOCONES = { "tree_single_A_cut", "tree_single_B_cut" };

        void IniciarEntorno(string modo, int nivel)
        {
            modoMapa = modo;
            nivelMapa = nivel;
            Actual = this;
            semilla = Random.Range(1, 1 << 20);
            if (esDesierto) bioma = Bioma.Desierto;
            else if (modo == "campana" && nivel == 1) bioma = Bioma.Claro;
            else if (modo == "campana" && nivel == 3) bioma = Bioma.Otono;
            else if (modo == "campana" && nivel == 4) bioma = Bioma.Sombrio;
            else bioma = Bioma.Bosque;
        }

        static Material MatTextura(Texture tex, float suavidad, string nombre)
        {
            var m = new Material(Materiales.Lit(new Color32(255, 255, 255, 255))) { name = nombre };
            m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", suavidad);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", suavidad);
            return m;
        }

        Color32 ColorRoca() => bioma switch
        {
            Bioma.Desierto => Datos.C(190, 150, 110),
            Bioma.Otono => Datos.C(138, 100, 66),
            Bioma.Sombrio => Datos.C(86, 80, 76),
            _ => Datos.C(126, 100, 74),
        };

        // ---------- Malla con varios submeshes ----------
        class Malla
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color32> col = new List<Color32>();
            public readonly List<int>[] subs;
            public Malla(int submeshes) { subs = new List<int>[submeshes]; for (int i = 0; i < submeshes; i++) subs[i] = new List<int>(); }

            /// <summary>Cuadrilátero a-b-c-d (en orden alrededor del borde) mirando hacia `normal`.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub,
                             Color32? ca = null, Color32? cb = null, Color32? cc = null, Color32? cd = null)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                var bl = new Color32(255, 255, 255, 255);
                col.Add(ca ?? bl); col.Add(cb ?? bl); col.Add(cc ?? bl); col.Add(cd ?? bl);
                // Unity: caras delanteras en sentido horario; si la normal geométrica no coincide, se invierte
                bool directo = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0;
                var s = subs[sub];
                if (directo) { s.Add(i); s.Add(i + 1); s.Add(i + 2); s.Add(i); s.Add(i + 2); s.Add(i + 3); }
                else { s.Add(i); s.Add(i + 2); s.Add(i + 1); s.Add(i); s.Add(i + 3); s.Add(i + 2); }
            }

            public GameObject Construir(Transform padre, string nombre, Material[] mats, bool sombras, bool normalesSuaves = false)
            {
                var m = new Mesh { name = nombre, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetColors(col);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i, false);
                if (normalesSuaves) m.RecalculateNormals(); else m.SetNormals(n);
                m.RecalculateBounds();
                var go = new GameObject(nombre);
                go.transform.SetParent(padre, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = sombras ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }
        }

        // ---------- Terreno: tapas con la textura del suelo (camino incluido) y paredes de roca ----------
        void ConstruirTerreno()
        {
            var camino = new bool[W, H];
            foreach (var c in celdasCamino) if (Dentro(c.x, c.y)) camino[c.x, c.y] = true;
            const int ppc = TexturasEntorno.PIXELES_CELDA;
            var px = TexturasEntorno.PintarSuelo(W, H, alturas, camino, sueloClaro, sueloOscuro, colorCamino, bioma, semilla, ppc);
            var texSuelo = TexturasEntorno.Crear(px, W * ppc, H * ppc, false, "Suelo");
            var texRoca = TexturasEntorno.Crear(TexturasEntorno.PintarRoca(256, ColorRoca(), semilla + 1), 256, 256, true, "Roca");

            var malla = new Malla(2);
            float paso = Datos.ALTURA_PASO;
            Vector2 UV(float x, float z) => new Vector2(x / W, z / H);
            for (int gx = 0; gx < W; gx++)
                for (int gy = 0; gy < H; gy++)
                {
                    int h = alturas[gx, gy];
                    float y = h * paso;
                    float x0 = gx, x1 = gx + 1, z0 = gy, z1 = gy + 1;
                    malla.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up,
                               UV(x0, z0), UV(x0, z1), UV(x1, z1), UV(x1, z0), 0);
                    for (int k = 0; k < 4; k++)
                    {
                        int dx = k == 0 ? 1 : k == 1 ? -1 : 0, dz = k == 2 ? 1 : k == 3 ? -1 : 0;
                        int nx = gx + dx, nz = gy + dz;
                        bool dentro = Dentro(nx, nz);
                        float abajo = dentro ? alturas[nx, nz] * paso : FONDO_PAREDES;
                        if (abajo >= y) continue;
                        // Extremos del borde compartido
                        Vector3 e0, e1;
                        if (dx != 0) { float ex = dx > 0 ? x1 : x0; e0 = new Vector3(ex, 0, z0); e1 = new Vector3(ex, 0, z1); }
                        else { float ez = dz > 0 ? z1 : z0; e0 = new Vector3(x0, 0, ez); e1 = new Vector3(x1, 0, ez); }
                        var fuera = new Vector3(dx, 0, dz);
                        // Alargar un poco el borde para que no queden rendijas en las esquinas
                        var alo = (e1 - e0).normalized * 0.035f;
                        e0 -= alo; e1 += alo;
                        float a0 = dx != 0 ? e0.z : e0.x, a1 = dx != 0 ? e1.z : e1.x;
                        // Pared de roca (con el labio de hierba encima, ligeramente salido)
                        float yPared = dentro ? y - 0.05f : y - 0.03f;
                        var off = fuera * 0.035f;
                        malla.Quad(e0 + off + Vector3.up * abajo, e0 + off + Vector3.up * yPared, e1 + off + Vector3.up * yPared, e1 + off + Vector3.up * abajo, fuera,
                                   new Vector2(a0 / 1.2f, abajo / 0.6f), new Vector2(a0 / 1.2f, yPared / 0.6f), new Vector2(a1 / 1.2f, yPared / 0.6f), new Vector2(a1 / 1.2f, abajo / 0.6f), 1);
                        // Labio de hierba: del borde de la tapa hacia fuera y abajo
                        var nLabio = (fuera + Vector3.up).normalized;
                        var uvA = UV(e0.x - dx * 0.02f, e0.z - dz * 0.02f); var uvB = UV(e1.x - dx * 0.02f, e1.z - dz * 0.02f);
                        malla.Quad(e0 + Vector3.up * y, e1 + Vector3.up * y, e1 + off * 1.6f + Vector3.up * (yPared - 0.02f), e0 + off * 1.6f + Vector3.up * (yPared - 0.02f), nLabio,
                                   uvA, uvB, uvB, uvA, 0);
                    }
                }
            var matSuelo = MatTextura(texSuelo, 0.05f, "Suelo");
            var matRoca = MatTextura(texRoca, 0.1f, "Roca");
            var go = malla.Construir(raiz, "Terreno", new[] { matSuelo, matRoca }, true);
            go.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        /// <summary>El camino ya va pintado en la textura del suelo; aquí solo quedan las piedras de los bordes.</summary>
        void ConstruirCamino() { }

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

        Transform raizModelos;

        bool Modelo(string nombre, Vector3 p, float alto, bool porAncho = false, float? giro = null)
        {
            if (raizModelos == null) raizModelos = Piezas.Nueva(raiz, "Modelos").transform;
            return ModelosEntorno.Poner(raizModelos, nombre, bioma, p, alto, giro ?? U(0, 360), true, porAncho) != null;
        }

        void ArbolModelo(Ensamblador d, Vector3 p)
        {
            if (!Modelo(Rnd.Elegir(ARBOLES), p, U(1.5f, 2.3f))) { if (Rnd.Valor < 0.5f) Pino(d, p); else Arbol(d, p); }
        }

        void GrupoArboles(Ensamblador d, Vector3 p)
        {
            if (!Modelo(Rnd.Elegir(GRUPOS), p, U(1.05f, 1.25f), porAncho: true)) Arbol(d, p);
        }

        void RocasModelo(Ensamblador d, Vector3 p, Color32 respaldo)
        {
            if (!ModelosEntorno.Disponible(ROCAS[0])) { Rocas(d, p, respaldo); return; }
            int n = Rnd.Entre(1, 3);
            for (int k = 0; k < n; k++)
            {
                var q = p + (k == 0 ? Vector3.zero : new Vector3(U(-0.3f, 0.3f), 0, U(-0.3f, 0.3f)));
                Modelo(Rnd.Elegir(ROCAS), q, (k == 0 ? U(0.55f, 0.85f) : U(0.25f, 0.45f)), porAncho: true);
            }
        }

        void Tocon(Ensamblador d, Vector3 p)
        {
            if (Modelo(Rnd.Elegir(TOCONES), p, U(0.3f, 0.45f))) { if (bioma != Bioma.Desierto) Arbusto(d, p + new Vector3(U(-0.3f, 0.3f), 0, U(-0.3f, 0.3f))); }
            else if (bioma == Bioma.Desierto) ArbustoSeco(d, p); else Arbusto(d, p);
        }

        void Decorar()
        {
            var d = new Ensamblador();
            int grandes = 150, intentos = 0;
            Color32 rocaProc = esDesierto ? Datos.C(196, 140, 96) : Datos.C(128, 128, 134);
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
                    if (r < 0.4f) Cactus(d, p);
                    else if (r < 0.7f) RocasModelo(d, p, rocaProc);
                    else if (r < 0.8f) ArbustoSeco(d, p);
                    else if (r < 0.92f) Palmera(d, p);
                    else Tocon(d, p);
                }
                else if (bioma == Bioma.Sombrio)
                {
                    if (r < 0.5f) ArbolModelo(d, p);
                    else if (r < 0.6f) GrupoArboles(d, p);
                    else if (r < 0.78f) RocasModelo(d, p, rocaProc);
                    else if (r < 0.9f) Tocon(d, p);
                    else Arbusto(d, p);
                }
                else
                {
                    if (r < 0.58f) ArbolModelo(d, p);
                    else if (r < 0.72f) GrupoArboles(d, p);
                    else if (r < 0.86f) RocasModelo(d, p, rocaProc);
                    else if (r < 0.92f) Tocon(d, p);
                    else Arbusto(d, p);
                }
            }
            // Detalles pequeños: no bloquean la construcción
            int detalles = esDesierto ? 500 : 1400;
            for (int i = 0; i < detalles; i++)
            {
                int gx = Rnd.Entre(1, W - 2), gy = Rnd.Entre(1, H - 2);
                var c = new Vector2Int(gx, gy);
                if (celdasCamino.Contains(c) || celdasCastillo.Contains(c) || celdasDeco.Contains(c)) continue;
                var p = PosCelda(gx, gy, Suelo(gx, gy)) + new Vector3(Rnd.Uniforme(-0.4f, 0.4f), 0, Rnd.Uniforme(-0.4f, 0.4f));
                float r = Rnd.Valor;
                if (esDesierto)
                {
                    if (r < 0.45f) Piedrita(d, p, Datos.C(205, 160, 115));
                    else if (r < 0.88f) Hierba(d, p, true);
                    else Hueso(d, p);
                }
                else
                {
                    float flores = bioma == Bioma.Claro ? 0.25f : bioma == Bioma.Sombrio ? 0.04f : 0.14f;
                    float setas = bioma == Bioma.Sombrio ? 0.12f : 0.03f;
                    if (r < flores) Flores(d, p);
                    else if (r < flores + setas) Seta(d, p);
                    else if (r < flores + setas + 0.06f) Piedrita(d, p, Datos.C(140, 140, 146));
                    else Hierba(d, p, false);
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

        // Mata de hierba: 5 briznas finas (con las dos caras)
        static Mesh mata;
        static Mesh Mata
        {
            get
            {
                if (mata != null) return mata;
                var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 72f * Mathf.Deg2Rad + (k & 1) * 0.4f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var lado = new Vector3(-dir.z, 0, dir.x) * 0.5f;
                    var baseP = dir * 0.15f;
                    var punta = dir * (0.55f + (k % 3) * 0.12f) + Vector3.up * (0.8f + (k % 2) * 0.25f);
                    int i = v.Count;
                    v.Add(baseP - lado * 0.12f); v.Add(baseP + lado * 0.12f); v.Add(punta);
                    v.Add(baseP - lado * 0.12f); v.Add(baseP + lado * 0.12f); v.Add(punta);
                    for (int j = 0; j < 6; j++) n.Add(Vector3.up);
                    t.Add(i); t.Add(i + 2); t.Add(i + 1);
                    t.Add(i + 3); t.Add(i + 4); t.Add(i + 5);
                }
                mata = new Mesh { name = "Mata" };
                mata.SetVertices(v); mata.SetNormals(n); mata.SetTriangles(t, 0);
                mata.RecalculateBounds();
                return mata;
            }
        }

        Color32[] tonosHierba;

        void Hierba(Ensamblador d, Vector3 p, bool seca)
        {
            if (tonosHierba == null)
            {
                var b = seca ? Datos.C(190, 160, 95) : sueloClaro;
                tonosHierba = new[] { Materiales.Tinte(b, -0.1f), Materiales.Tinte(b, -0.04f), Materiales.Tinte(b, 0.03f), Materiales.Tinte(b, 0.08f) };
            }
            float s = U(0.16f, 0.3f);
            d.Add(Mata, p, new Vector3(s, s * U(0.9f, 1.3f), s), tonosHierba[Rnd.Entre(0, tonosHierba.Length - 1)], rot: new Vector3(0, U(0, 360), 0));
        }

        // ---------- Piezas por código (respaldo y detalles) ----------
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

        void HierbaConos(Ensamblador d, Vector3 p)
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


        // ---------- Isla: playa, agua, rocas, plantas e islotes ----------
        void ConstruirIsla()
        {
            bool des = esDesierto;
            Color32 arena = des ? Datos.C(236, 206, 160) : bioma == Bioma.Sombrio ? Datos.C(170, 158, 130) : Datos.C(226, 208, 160);
            var texArena = TexturasEntorno.Crear(TexturasEntorno.PintarArena(256, arena, semilla + 2), 256, 256, true, "Arena");
            var matArena = MatTextura(texArena, 0.05f, "Arena");

            // Contorno: borde del mapa con las esquinas redondeadas hacia fuera
            var borde = new List<(Vector3 p, Vector3 dir)>();
            void Lado(Vector3 a, Vector3 b, Vector3 fuera, int pasos)
            {
                for (int i = 0; i < pasos; i++) borde.Add((Vector3.Lerp(a, b, (float)i / pasos), fuera));
            }
            void Esquina(Vector3 p, float angIni)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float a = (angIni + i * 15f) * Mathf.Deg2Rad;
                    borde.Add((p, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))));
                }
            }
            // Recorrido: abajo (z=0) de izquierda a derecha, derecha, arriba, izquierda
            Lado(new Vector3(0, 0, 0), new Vector3(W, 0, 0), Vector3.back, W);
            Esquina(new Vector3(W, 0, 0), -90);
            Lado(new Vector3(W, 0, 0), new Vector3(W, 0, H), Vector3.right, H);
            Esquina(new Vector3(W, 0, H), 0);
            Lado(new Vector3(W, 0, H), new Vector3(0, 0, H), Vector3.forward, W);
            Esquina(new Vector3(0, 0, H), 90);
            Lado(new Vector3(0, 0, H), new Vector3(0, 0, 0), Vector3.left, H);
            Esquina(new Vector3(0, 0, 0), 180);

            int n = borde.Count;
            var interior = new Vector3[n]; var medio = new Vector3[n]; var exterior = new Vector3[n]; var orilla = new Vector3[n]; var dirs = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var (p, dir) = borde[i];
                float t = (float)i / n;
                float ancho = 3.2f + Ruido2D.Fbm(t * 18f, 0.5f, semilla + 70, 3) * 4.5f;
                interior[i] = p + dir * 0.03f + Vector3.up * -0.06f;
                medio[i] = p + dir * (ancho * 0.55f) + Vector3.up * -0.34f;
                exterior[i] = p + dir * (ancho * 1.25f) + Vector3.up * -1.6f;
                // La orilla (donde la playa corta el agua) está un poco más allá del anillo medio
                float f = (NIVEL_AGUA - medio[i].y) / (exterior[i].y - medio[i].y);
                orilla[i] = Vector3.Lerp(medio[i], exterior[i], f);
                dirs[i] = dir;
            }
            var playa = new Malla(1);
            Vector2 UVa(Vector3 q) => new Vector2(q.x / 4f, q.z / 4f);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                playa.Quad(interior[i], medio[i], medio[j], interior[j], Vector3.up, UVa(interior[i]), UVa(medio[i]), UVa(medio[j]), UVa(interior[j]), 0);
                playa.Quad(medio[i], exterior[i], exterior[j], medio[j], Vector3.up, UVa(medio[i]), UVa(exterior[i]), UVa(exterior[j]), UVa(medio[j]), 0);
            }
            playa.Construir(raiz, "Playa", new[] { matArena }, false, normalesSuaves: true).GetComponent<MeshRenderer>().receiveShadows = true;

            // Fondo del mar (se ve a través del agua)
            var fondo = Piezas.P(raiz, Mallas.Cubo, new Vector3(W / 2f, -2.6f, H / 2f), new Vector3(900, 0.1f, 900),
                                 des ? Datos.C(40, 96, 104) : bioma == Bioma.Sombrio ? Datos.C(18, 40, 52) : Datos.C(22, 62, 98));
            fondo.shadowCastingMode = ShadowCastingMode.Off;

            CrearAgua();
            CrearEspuma(orilla, dirs);

            // Rocas en la orilla
            for (int i = 0; i < 46; i++)
            {
                int k = Rnd.Entre(0, n - 1);
                var q = orilla[k] + dirs[k] * U(-0.8f, 2.2f) + new Vector3(U(-0.5f, 0.5f), 0, U(-0.5f, 0.5f));
                q.y = NIVEL_AGUA - 0.15f;
                if (!Modelo(Rnd.Elegir(ROCAS), q, U(0.6f, 1.8f), porAncho: true))
                {
                    var e = new Ensamblador();
                    Rocas(e, q, des ? Datos.C(180, 130, 95) : Datos.C(120, 118, 125));
                    e.Construir(raiz, "RocaOrilla");
                }
            }
            // Nenúfares y plantas de agua (no en el desierto)
            if (!des)
                for (int i = 0; i < 36; i++)
                {
                    int k = Rnd.Entre(0, n - 1);
                    var q = orilla[k] + dirs[k] * U(0.8f, 4f);
                    q.y = NIVEL_AGUA - 0.01f;
                    if (Rnd.Valor < 0.65f) Modelo(Rnd.Valor < 0.5f ? "waterlily_A" : "waterlily_B", q, U(0.35f, 0.6f), porAncho: true);
                    else Modelo(Rnd.Elegir(new[] { "waterplant_A", "waterplant_B", "waterplant_C" }), q + Vector3.down * 0.05f, U(0.45f, 0.8f));
                }
            CrearIslotes();
        }

        void CrearAgua()
        {
            var profunda = esDesierto ? Datos.C(48, 140, 150) : bioma == Bioma.Sombrio ? Datos.C(30, 70, 86) : Datos.C(40, 108, 170);
            var clara = esDesierto ? Datos.C(120, 205, 195) : bioma == Bioma.Sombrio ? Datos.C(70, 120, 125) : Datos.C(95, 180, 205);
            var tex = TexturasEntorno.Crear(TexturasEntorno.PintarAgua(256, profunda, clara, semilla + 3), 256, 256, true, "Agua");
            matAgua = MaterialesEntorno.Agua(tex);
            var m = new Malla(1);
            float L = 450f;
            var c = new Vector3(W / 2f, NIVEL_AGUA, H / 2f);
            Vector2 UVw(Vector3 q) => new Vector2(q.x / 7f, q.z / 7f);
            var a = c + new Vector3(-L, 0, -L); var b = c + new Vector3(-L, 0, L); var cc = c + new Vector3(L, 0, L); var d = c + new Vector3(L, 0, -L);
            m.Quad(a, b, cc, d, Vector3.up, UVw(a), UVw(b), UVw(cc), UVw(d), 0);
            var go = m.Construir(raiz, "Agua", new[] { matAgua }, false);
            go.GetComponent<MeshRenderer>().receiveShadows = MaterialesEntorno.AguaOpaca;
        }

        void CrearEspuma(Vector3[] orilla, Vector3[] dirs)
        {
            matEspuma = new Material(Materiales.Unlit(new Color32(255, 255, 255, 150))) { name = "Espuma", renderQueue = 3010 };
            var m = new Malla(1);
            int n = orilla.Length;
            var transp = new Color32(255, 255, 255, 0); var opaco = new Color32(255, 255, 255, 255);
            float y = NIVEL_AGUA + 0.012f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 P(int k, float off) { var q = orilla[k] + dirs[k] * off; q.y = y; return q; }
                // Dentro (hacia la playa) -> línea -> fuera, con el alfa en los vértices
                m.Quad(P(i, -0.35f), P(i, 0.05f), P(j, 0.05f), P(j, -0.35f), Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, 0, transp, opaco, opaco, transp);
                m.Quad(P(i, 0.05f), P(i, 0.7f), P(j, 0.7f), P(j, 0.05f), Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, 0, opaco, transp, transp, opaco);
            }
            m.Construir(raiz, "Espuma", new[] { matEspuma }, false).GetComponent<MeshRenderer>().receiveShadows = false;
        }

        void CrearIslotes()
        {
            string[] modelos = esDesierto
                ? new[] { "mountain_A", "mountain_B", "mountain_C", "hills_A", "hills_B", "hills_C" }
                : new[] { "mountain_A_grass_trees", "mountain_B_grass_trees", "mountain_C_grass_trees", "hills_A_trees", "hills_B_trees", "hills_C_trees" };
            var arena = esDesierto ? Datos.C(230, 200, 150) : Datos.C(222, 204, 156);
            var colocados = new List<Vector3>();
            int total = 12, intentos = 0;
            while (colocados.Count < total && intentos++ < 400)
            {
                float a = U(0, 2 * Mathf.PI);
                float dist = U(16, 60);
                var q = new Vector3(W / 2f + Mathf.Cos(a) * (W / 2f + dist), NIVEL_AGUA - 0.05f, H / 2f + Mathf.Sin(a) * (H / 2f + dist));
                float ancho = U(7, 16);
                bool choca = false;
                foreach (var o in colocados) if ((o - q).sqrMagnitude < 20 * 20) choca = true;
                if (choca) continue;
                colocados.Add(q);
                Piezas.P(raiz, Mallas.Disco, q + Vector3.up * 0.02f, new Vector3(ancho * 1.25f, 1, ancho * 1.1f), arena,
                         rot: new Vector3(0, U(0, 180), 0)).shadowCastingMode = ShadowCastingMode.Off;
                if (!Modelo(Rnd.Elegir(modelos), q, ancho, porAncho: true))
                {
                    var e = new Ensamblador();
                    var verde = esDesierto ? Datos.C(196, 150, 104) : Materiales.Tinte(sueloOscuro, -0.05f);
                    e.Add(Mallas.Cono(9), q + Vector3.up * ancho * 0.3f, new Vector3(ancho * 0.8f, ancho * 0.6f, ancho * 0.8f), verde);
                    e.Construir(raiz, "Islote");
                }
            }
        }

        // ---------- Nubes ----------
        void CrearNubes()
        {
            int cuantas = esDesierto ? 5 : bioma == Bioma.Sombrio ? 22 : 14;
            for (int i = 0; i < cuantas; i++)
            {
                float borde = Rnd.Valor < 0.5f ? U(-28, -8) : U(H + 8, H + 28);
                var pos = new Vector3(U(-40, W + 40), U(13, 21), Rnd.Valor < 0.75f ? borde : U(-10, H + 10));
                Transform t = null;
                if (ModelosEntorno.Disponible("cloud_big"))
                {
                    if (raizModelos == null) raizModelos = Piezas.Nueva(raiz, "Modelos").transform;
                    t = ModelosEntorno.Poner(raiz, Rnd.Valor < 0.6f ? "cloud_big" : "cloud_small", bioma, pos, U(6, 12), U(0, 360), sombras: false, porAncho: true);
                    if (t != null && esDesierto) t.localScale = Vector3.Scale(t.localScale, new Vector3(1.4f, 0.45f, 1f));
                }
                if (t == null)
                {
                    var ens = new Ensamblador();
                    int k = Rnd.Entre(3, 5);
                    for (int j = 0; j < k; j++)
                        ens.Add(Mallas.Icosfera, new Vector3(U(-2.2f, 2.2f), U(-0.3f, 0.5f), U(-1, 1)),
                                new Vector3(U(1.2f, 2f), U(0.8f, 1.1f), U(1f, 1.5f)), Datos.C(250, 250, 255));
                    var nube = ens.Construir(raiz, "Nube", sombras: false);
                    nube.transform.position = pos;
                    t = nube.transform;
                }
                nubes.Add((t, U(0.5f, 1.2f)));
            }
        }

        void AnimarEntorno(float dt)
        {
            foreach (var (n, vel) in nubes)
            {
                if (n == null) continue;
                var p = n.position;
                p.x += dt * vel;
                if (p.x > W + 45) p.x = -45;
                n.position = p;
            }
            float t = Time.time;
            if (matAgua != null)
            {
                despAgua += new Vector2(0.012f, 0.007f) * dt;
                matAgua.mainTextureOffset = despAgua + new Vector2(Mathf.Sin(t * 0.35f) * 0.03f, Mathf.Cos(t * 0.27f) * 0.03f);
            }
            if (matEspuma != null)
                matEspuma.color = new Color(1, 1, 1, 0.4f + Mathf.Sin(t * 1.3f) * 0.15f);
        }
    }
}
