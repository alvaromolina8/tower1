// Mallas procedurales, materiales y utilidades de construcción de modelos.
// Todo el arte del juego se genera por código (como en la versión Ursina): no hay modelos ni texturas.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public static class Mallas
    {
        static Mesh cubo, esfera, icosfera, quad, disco, aro, diamante;
        static readonly Dictionary<int, Mesh> cilindros = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> conos = new Dictionary<int, Mesh>();

        public static Mesh Cubo => cubo ? cubo : (cubo = CrearCubo());
        public static Mesh Esfera => esfera ? esfera : (esfera = CrearEsfera(14, 10));
        public static Mesh Icosfera => icosfera ? icosfera : (icosfera = CrearEsfera(7, 5));
        public static Mesh Quad => quad ? quad : (quad = CrearQuad());
        public static Mesh Disco => disco ? disco : (disco = CrearDisco(40, 0f));
        public static Mesh Aro => aro ? aro : (aro = CrearDisco(64, 0.93f));
        public static Mesh Diamante => diamante ? diamante : (diamante = CrearDiamante());

        /// <summary>Cilindro de radio 0.5 y altura 1, con la base en y=0 (como Cylinder de Ursina).</summary>
        public static Mesh Cilindro(int lados = 12)
        {
            if (!cilindros.TryGetValue(lados, out var m) || m == null) cilindros[lados] = m = CrearPrisma(lados, 0.5f);
            return m;
        }

        /// <summary>Cono de radio 0.5 y altura 1, centrado en el origen (como Cone de Ursina).</summary>
        public static Mesh Cono(int lados = 8)
        {
            if (!conos.TryGetValue(lados, out var m) || m == null) conos[lados] = m = CrearPrisma(lados, 0f);
            return m;
        }

        class Constructor
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<int> t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var nn = Vector3.Cross(b - a, c - a).normalized;
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                n.Add(nn); n.Add(nn); n.Add(nn);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

            public Mesh Mesh(string nombre)
            {
                var m = new Mesh { name = nombre };
                m.SetVertices(v);
                m.SetNormals(n);
                var cols = new Color32[v.Count];
                for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, 255);
                m.colors32 = cols;
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh CrearCubo()
        {
            var c = new Constructor();
            float h = 0.5f;
            Vector3 p(float x, float y, float z) => new Vector3(x * h, y * h, z * h);
            // Unity: triángulos en sentido horario vistos desde fuera
            c.Quad(p(-1, -1, -1), p(-1, 1, -1), p(1, 1, -1), p(1, -1, -1)); // -z
            c.Quad(p(1, -1, 1), p(1, 1, 1), p(-1, 1, 1), p(-1, -1, 1));     // +z
            c.Quad(p(-1, -1, 1), p(-1, 1, 1), p(-1, 1, -1), p(-1, -1, -1)); // -x
            c.Quad(p(1, -1, -1), p(1, 1, -1), p(1, 1, 1), p(1, -1, 1));     // +x
            c.Quad(p(-1, 1, -1), p(-1, 1, 1), p(1, 1, 1), p(1, 1, -1));     // +y
            c.Quad(p(-1, -1, 1), p(-1, -1, -1), p(1, -1, -1), p(1, -1, 1)); // -y
            return c.Mesh("Cubo");
        }

        static Mesh CrearEsfera(int seg, int anillos)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int r = 0; r <= anillos; r++)
            {
                float lat = Mathf.PI * r / anillos;
                for (int s = 0; s <= seg; s++)
                {
                    float lon = 2 * Mathf.PI * s / seg;
                    v.Add(new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon)) * 0.5f);
                }
            }
            for (int r = 0; r < anillos; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b);
                    t.Add(a + 1); t.Add(b + 1); t.Add(b);
                }
            var m = new Mesh { name = "Esfera" };
            m.SetVertices(v);
            var nor = new List<Vector3>();
            foreach (var x in v) nor.Add(x.normalized);
            m.SetNormals(nor);
            var cols = new Color32[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, 255);
            m.colors32 = cols;
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Prisma (radioArriba 0.5, base en y=0, como Cylinder de Ursina) o cono
        /// (radioArriba 0, centrado: y de -0.5 a 0.5, como Cone de Ursina). Caras planas.</summary>
        static Mesh CrearPrisma(int lados, float radioArriba)
        {
            var c = new Constructor();
            float y0 = radioArriba > 0 ? 0f : -0.5f, y1 = y0 + 1f;
            for (int i = 0; i < lados; i++)
            {
                float a0 = 2 * Mathf.PI * i / lados, a1 = 2 * Mathf.PI * (i + 1) / lados;
                var b0 = new Vector3(Mathf.Cos(a0) * 0.5f, y0, Mathf.Sin(a0) * 0.5f);
                var b1 = new Vector3(Mathf.Cos(a1) * 0.5f, y0, Mathf.Sin(a1) * 0.5f);
                var t0 = new Vector3(Mathf.Cos(a0) * radioArriba, y1, Mathf.Sin(a0) * radioArriba);
                var t1 = new Vector3(Mathf.Cos(a1) * radioArriba, y1, Mathf.Sin(a1) * radioArriba);
                if (radioArriba > 0)
                {
                    c.Quad(b1, b0, t0, t1);
                    c.Tri(new Vector3(0, y1, 0), t1, t0);
                }
                else c.Tri(b1, b0, new Vector3(0, y1, 0));
                c.Tri(new Vector3(0, y0, 0), b0, b1);
            }
            return c.Mesh(radioArriba > 0 ? "Cilindro" + lados : "Cono" + lados);
        }

        static Mesh CrearQuad()
        {
            var c = new Constructor();
            Vector3 a = new Vector3(-0.5f, -0.5f), b = new Vector3(-0.5f, 0.5f), d = new Vector3(0.5f, 0.5f), e = new Vector3(0.5f, -0.5f);
            c.Quad(a, b, d, e);
            c.Quad(e, d, b, a); // doble cara
            return c.Mesh("Quad");
        }

        /// <summary>Disco (o aro si interior > 0) de radio 0.5 en el plano XZ, visible por las dos caras.</summary>
        static Mesh CrearDisco(int seg, float interior)
        {
            var c = new Constructor();
            for (int i = 0; i < seg; i++)
            {
                float a0 = 2 * Mathf.PI * i / seg, a1 = 2 * Mathf.PI * (i + 1) / seg;
                var o0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.5f;
                var o1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.5f;
                if (interior <= 0)
                {
                    c.Tri(Vector3.zero, o1, o0);
                    c.Tri(Vector3.zero, o0, o1);
                }
                else
                {
                    var i0 = o0 * interior; var i1 = o1 * interior;
                    c.Quad(i0, i1, o1, o0);
                    c.Quad(o0, o1, i1, i0);
                }
            }
            return c.Mesh(interior > 0 ? "Aro" : "Disco");
        }

        static Mesh CrearDiamante()
        {
            var c = new Constructor();
            var arriba = new Vector3(0, 0.5f, 0); var abajo = new Vector3(0, -0.5f, 0);
            var pts = new[] { new Vector3(0.5f, 0, 0), new Vector3(0, 0, 0.5f), new Vector3(-0.5f, 0, 0), new Vector3(0, 0, -0.5f) };
            for (int i = 0; i < 4; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % 4];
                c.Tri(arriba, b, a);
                c.Tri(abajo, a, b);
            }
            return c.Mesh("Diamante");
        }
    }

    public static class Materiales
    {
        static readonly Dictionary<Color32, Material> lit = new Dictionary<Color32, Material>(new CmpColor());
        static readonly Dictionary<Color32, Material> unlit = new Dictionary<Color32, Material>(new CmpColor());
        static Material baseLit, baseUnlit, baseTransp;
        static Font fuente;

        class CmpColor : IEqualityComparer<Color32>
        {
            public bool Equals(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
            public int GetHashCode(Color32 c) => (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        public static bool EsURP => GraphicsSettings.currentRenderPipeline != null;

        static Material Plantilla(string recurso, params string[] shaders)
        {
            // Las plantillas en Resources/ (las crea el editor) garantizan que el shader entra en el .exe
            var m = Resources.Load<Material>(recurso);
            if (m != null && m.shader != null && m.shader.isSupported && ShaderCompatible(m.shader.name))
                return new Material(m);
            foreach (var s in shaders)
            {
                var sh = Shader.Find(s);
                if (sh != null && sh.isSupported) return new Material(sh);
            }
            Debug.LogWarning("[Rogue Tower] No encuentro shader para " + recurso);
            return new Material(Shader.Find("Hidden/InternalErrorShader"));
        }

        static bool ShaderCompatible(string nombre)
        {
            // Los shaders "Lit" dependen del pipeline; los unlit simples funcionan en los dos
            if (nombre == "Standard") return !EsURP;
            if (nombre.StartsWith("Universal Render Pipeline")) return EsURP;
            return true;
        }

        static void IniciarBases()
        {
            if (baseLit != null) return;
            baseLit = EsURP ? Plantilla("RT_Lit", "Universal Render Pipeline/Lit", "Standard")
                            : Plantilla("RT_Lit", "Standard", "Universal Render Pipeline/Lit");
            if (baseLit.HasProperty("_Smoothness")) baseLit.SetFloat("_Smoothness", 0.12f);
            if (baseLit.HasProperty("_Glossiness")) baseLit.SetFloat("_Glossiness", 0.12f);
            if (baseLit.HasProperty("_SpecularHighlights")) baseLit.SetFloat("_SpecularHighlights", 0f);
            baseLit.enableInstancing = true;
            baseUnlit = Plantilla("RT_Unlit", "Unlit/Color", "Universal Render Pipeline/Unlit");
            baseTransp = Plantilla("RT_Transparente", "Sprites/Default");
        }

        public static Material Lit(Color32 c)
        {
            if (c.a < 255) return Unlit(c);
            if (lit.TryGetValue(c, out var m)) return m;
            IniciarBases();
            m = new Material(baseLit) { color = c };
            lit[c] = m;
            return m;
        }

        public static Material Unlit(Color32 c)
        {
            if (unlit.TryGetValue(c, out var m)) return m;
            IniciarBases();
            m = new Material(c.a < 255 ? baseTransp : baseUnlit) { color = c };
            if (c.a < 255) m.renderQueue = 3000;
            unlit[c] = m;
            return m;
        }

        public static Material De(Color32 c, bool sinLuz) => sinLuz ? Unlit(c) : Lit(c);

        public static Font Fuente
        {
            get
            {
                if (fuente == null)
                {
                    try { fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                    if (fuente == null) { try { fuente = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
                }
                return fuente;
            }
        }

        public static Color32 Tinte(Color32 c, float t)
        {
            // Igual que color.tint de Ursina: suma `t` a cada canal (0..1)
            Color f = c;
            return new Color(Mathf.Clamp01(f.r + t), Mathf.Clamp01(f.g + t), Mathf.Clamp01(f.b + t), f.a);
        }

        public static Color32 ConAlfa(Color32 c, byte a) => new Color32(c.r, c.g, c.b, a);
    }

    public static class Piezas
    {
        public static GameObject Nueva(Transform padre, string nombre = "Pieza")
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            return go;
        }

        public static GameObject Nueva(Transform padre, Vector3 pos, Vector3 rot = default)
        {
            var go = Nueva(padre);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = rot;
            return go;
        }

        public static MeshRenderer P(Transform padre, Mesh malla, Vector3 pos, Vector3 escala, Color32 col,
                                      bool sinLuz = false, Vector3 rot = default)
        {
            var go = Nueva(padre, malla.name);
            var t = go.transform;
            t.localPosition = pos;
            t.localEulerAngles = rot;
            t.localScale = escala;
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Materiales.De(col, sinLuz);
            if (sinLuz || col.a < 255)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return r;
        }

        public static MeshRenderer P(Transform padre, Mesh malla, Vector3 pos, float escala, Color32 col,
                                      bool sinLuz = false, Vector3 rot = default)
            => P(padre, malla, pos, Vector3.one * escala, col, sinLuz, rot);

        public static void Color(Renderer r, Color32 c, bool sinLuz = false) => r.sharedMaterial = Materiales.De(c, sinLuz);
    }

    /// <summary>Junta muchas piezas estáticas en una sola malla (un submesh por color): muy pocas llamadas de dibujo.
    /// Es el equivalente de Entity.combine() de Ursina.</summary>
    public class Ensamblador
    {
        readonly Dictionary<(Color32, bool), List<CombineInstance>> grupos = new Dictionary<(Color32, bool), List<CombineInstance>>();
        readonly Stack<Matrix4x4> pila = new Stack<Matrix4x4>();
        Matrix4x4 actual = Matrix4x4.identity;
        public int Piezas { get; private set; }

        public void Push(Vector3 pos, Vector3 rot = default, Vector3? escala = null)
        {
            pila.Push(actual);
            actual = actual * Matrix4x4.TRS(pos, Quaternion.Euler(rot), escala ?? Vector3.one);
        }

        public void Pop() { actual = pila.Pop(); }

        public void Add(Mesh malla, Vector3 pos, Vector3 escala, Color32 col, bool sinLuz = false, Vector3 rot = default)
        {
            var clave = (col, sinLuz || col.a < 255);
            if (!grupos.TryGetValue(clave, out var l)) grupos[clave] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = malla, transform = actual * Matrix4x4.TRS(pos, Quaternion.Euler(rot), escala) });
            Piezas++;
        }

        public void Add(Mesh malla, Vector3 pos, float escala, Color32 col, bool sinLuz = false, Vector3 rot = default)
            => Add(malla, pos, Vector3.one * escala, col, sinLuz, rot);

        public GameObject Construir(Transform padre, string nombre, bool sombras = true)
        {
            if (Piezas == 0) return null;
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            var subs = new List<CombineInstance>();
            var mats = new List<Material>();
            var temporales = new List<Mesh>();
            foreach (var kv in grupos)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                temporales.Add(m);
                subs.Add(new CombineInstance { mesh = m, transform = Matrix4x4.identity });
                mats.Add(Materiales.De(kv.Key.Item1, kv.Key.Item2));
            }
            var final = new Mesh { name = nombre, indexFormat = IndexFormat.UInt32 };
            final.CombineMeshes(subs.ToArray(), false, false);
            final.RecalculateBounds();
            foreach (var t in temporales) Object.Destroy(t);
            go.AddComponent<MeshFilter>().sharedMesh = final;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats.ToArray();
            r.shadowCastingMode = sombras ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
