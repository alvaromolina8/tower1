// Modelos de las torres y el castillo hechos con Blender (unity/Blender/arte_torres.py) a partir del pack
// KayKit Medieval Hexagon (CC0) y piezas propias. Cada modelo es un .bytes en Resources/ArteTorres con
// nodos con nombre (Cabeza, Canon, Boca, Nivel2...) que se animan por código, y todos comparten la textura
// paleta.png. Si falta el archivo o no se puede leer, Cargar devuelve null y se usa el modelo por código.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public sealed class ModeloArte
    {
        const string CARPETA = "ArteTorres/";
        const int TIPO_NORMAL = 0, TIPO_BRILLO = 1, TIPO_METAL = 2;

        sealed class Nodo
        {
            public string nombre;
            public int padre;
            public Vector3 pos;
            public Mesh malla;
            public Material[] mats;
            public bool sombras;
        }

        static readonly Dictionary<string, ModeloArte> cache = new Dictionary<string, ModeloArte>();
        static Material matNormal, matMetal;
        static bool sinPaleta;

        readonly List<Nodo> nodos = new List<Nodo>();
        public string Nombre { get; private set; }
        /// <summary>Altura total del modelo (en unidades del modelo, sin escalar).</summary>
        public float Alto { get; private set; }

        /// <summary>Carga (una vez) el modelo `nombre`. Devuelve null si no existe o está dañado.</summary>
        public static ModeloArte Cargar(string nombre)
        {
            if (cache.TryGetValue(nombre, out var m)) return m;
            m = null;
            try
            {
                var txt = Resources.Load<TextAsset>(CARPETA + nombre);
                if (txt != null && Materiales() != null) m = Leer(nombre, txt.bytes);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rogue Tower] No se pudo leer el modelo " + nombre + ": " + e.Message);
                m = null;
            }
            cache[nombre] = m;
            return m;
        }

        static Material Materiales()
        {
            if (matNormal != null) return matNormal;
            if (sinPaleta) return null;
            var tex = Resources.Load<Texture2D>(CARPETA + "paleta");
            if (tex == null) { sinPaleta = true; return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            matNormal = new Material(RogueTower.Materiales.Lit(new Color32(255, 255, 255, 255))) { name = "ArteTorres", mainTexture = tex };
            if (matNormal.HasProperty("_Smoothness")) matNormal.SetFloat("_Smoothness", 0.1f);
            if (matNormal.HasProperty("_Glossiness")) matNormal.SetFloat("_Glossiness", 0.1f);
            matNormal.enableInstancing = true;
            matMetal = new Material(matNormal) { name = "ArteTorres_Metal" };
            if (matMetal.HasProperty("_Smoothness")) matMetal.SetFloat("_Smoothness", 0.55f);
            if (matMetal.HasProperty("_Glossiness")) matMetal.SetFloat("_Glossiness", 0.55f);
            if (matMetal.HasProperty("_Metallic")) matMetal.SetFloat("_Metallic", 0.45f);
            return matNormal;
        }

        /// <summary>Lee el formato RTM2 que escribe kit.py (exportar).</summary>
        static ModeloArte Leer(string nombre, byte[] datos)
        {
            var m = new ModeloArte { Nombre = nombre };
            using (var br = new BinaryReader(new MemoryStream(datos)))
            {
                if (new string(br.ReadChars(4)) != "RTM2") throw new InvalidDataException("cabecera");
                int n = br.ReadInt32();
                var absolutos = new Vector3[n];
                float alto = 0;
                for (int i = 0; i < n; i++)
                {
                    var nodo = new Nodo();
                    int len = br.ReadInt32();
                    nodo.nombre = System.Text.Encoding.UTF8.GetString(br.ReadBytes(len));
                    nodo.padre = br.ReadInt32();
                    nodo.pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    absolutos[i] = nodo.pos + (nodo.padre >= 0 ? absolutos[nodo.padre] : Vector3.zero);
                    int nv = br.ReadInt32();
                    if (nv > 0)
                    {
                        nodo.malla = LeerMalla(br, nv, nombre + "_" + nodo.nombre, out nodo.mats, out nodo.sombras);
                        alto = Mathf.Max(alto, absolutos[i].y + nodo.malla.bounds.max.y);
                    }
                    m.nodos.Add(nodo);
                }
                m.Alto = alto;
            }
            return m;
        }

        static Mesh LeerMalla(BinaryReader br, int nv, string nombre, out Material[] mats, out bool sombras)
        {
            var mn = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var tam = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var v = new Vector3[nv];
            var nor = new Vector3[nv];
            var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++)
            {
                float x = br.ReadUInt16() / 65535f, y = br.ReadUInt16() / 65535f, z = br.ReadUInt16() / 65535f;
                v[i] = new Vector3(mn.x + x * tam.x, mn.y + y * tam.y, mn.z + z * tam.z);
                nor[i] = new Vector3(br.ReadSByte(), br.ReadSByte(), br.ReadSByte()).normalized;
                uv[i] = new Vector2(br.ReadUInt16() / 65535f, br.ReadUInt16() / 65535f);
            }
            int subs = br.ReadInt32();
            var malla = new Mesh { name = nombre };
            if (nv >= 65536) malla.indexFormat = IndexFormat.UInt32;
            malla.vertices = v;
            malla.normals = nor;
            malla.uv = uv;
            malla.subMeshCount = subs;
            mats = new Material[subs];
            sombras = false;
            for (int s = 0; s < subs; s++)
            {
                int tipo = br.ReadInt32();
                var col = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), 255);
                int ni = br.ReadInt32();
                var idx = new int[ni];
                for (int k = 0; k < ni; k++) idx[k] = nv < 65536 ? br.ReadUInt16() : br.ReadInt32();
                malla.SetTriangles(idx, s, false);
                if (tipo == TIPO_BRILLO) mats[s] = RogueTower.Materiales.Unlit(col);
                else { mats[s] = tipo == TIPO_METAL ? matMetal : matNormal; sombras = true; }
            }
            malla.RecalculateBounds();
            return malla;
        }

        /// <summary>Crea el modelo bajo `padre` (con su base en el origen del padre).</summary>
        public InstanciaArte Instanciar(Transform padre)
        {
            var inst = new InstanciaArte();
            var ts = new Transform[nodos.Count];
            for (int i = 0; i < nodos.Count; i++)
            {
                var nd = nodos[i];
                var go = new GameObject(nd.nombre);
                var t = go.transform;
                t.SetParent(nd.padre >= 0 ? ts[nd.padre] : padre, false);
                t.localPosition = nd.pos;
                ts[i] = t;
                if (nd.malla != null)
                {
                    go.AddComponent<MeshFilter>().sharedMesh = nd.malla;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = nd.mats;
                    r.shadowCastingMode = nd.sombras ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
                inst.Agregar(nd.nombre, t);
            }
            inst.raiz = ts.Length > 0 ? ts[0] : null;
            inst.alto = Alto;
            return inst;
        }
    }

    /// <summary>Un modelo colocado en la escena y sus nodos por nombre.</summary>
    public sealed class InstanciaArte
    {
        public Transform raiz;
        public float alto;
        readonly Dictionary<string, List<Transform>> porNombre = new Dictionary<string, List<Transform>>();
        static readonly List<Transform> vacia = new List<Transform>();

        public void Agregar(string nombre, Transform t)
        {
            if (!porNombre.TryGetValue(nombre, out var l)) porNombre[nombre] = l = new List<Transform>();
            l.Add(t);
        }

        public Transform Uno(string nombre) => porNombre.TryGetValue(nombre, out var l) && l.Count > 0 ? l[0] : null;
        public List<Transform> Todos(string nombre) => porNombre.TryGetValue(nombre, out var l) ? l : vacia;

        /// <summary>Muestra solo los nodos NivelN con N &lt;= nivel.</summary>
        public void MostrarNivel(int nivel)
        {
            for (int n = 2; n <= 5; n++)
                foreach (var t in Todos("Nivel" + n)) t.gameObject.SetActive(n <= nivel);
        }

        /// <summary>Animaciones de adorno comunes (banderas, llamas, giros, objetos flotantes, burbujas).
        /// Devuelve una función que se llama cada frame con el tiempo y la fuerza del último disparo (1 -> 0).</summary>
        public Action<float, float> Animaciones(float velGiro = 30f)
        {
            var acciones = new List<Action<float, float>>();
            int k = 0;
            foreach (var b in Todos("Bandera"))
            {
                float off = k++ * 1.7f;
                var t = b;
                acciones.Add((tt, d) => t.localEulerAngles = new Vector3(0, Mathf.Sin(tt * 2.6f + off) * 18f, 0));
            }
            foreach (var l in Todos("Llama"))
            {
                float off = k++ * 2.3f;
                var t = l;
                acciones.Add((tt, d) =>
                {
                    float f = 1 + Mathf.Sin(tt * 13 + off) * 0.12f + Mathf.Sin(tt * 7.3f + off * 2) * 0.08f + d * 0.6f;
                    t.localScale = new Vector3(1 + d * 0.25f, f, 1 + d * 0.25f);
                    t.localEulerAngles = new Vector3(0, tt * 50 + off * 40, 0);
                });
            }
            foreach (var g in Todos("Giro"))
            {
                var t = g;
                acciones.Add((tt, d) => { t.localEulerAngles = new Vector3(0, tt * velGiro, 0); t.localScale = Vector3.one * (1 + d * 0.15f); });
            }
            foreach (var f in Todos("Flota"))
            {
                var t = f;
                var p0 = f.localPosition;
                acciones.Add((tt, d) =>
                {
                    t.localPosition = p0 + new Vector3(0, Mathf.Sin(tt * 2.2f) * 0.06f, 0);
                    t.localEulerAngles = new Vector3(0, tt * 45, 0);
                    t.localScale = Vector3.one * (1 + d * 0.35f);
                });
            }
            foreach (var bu in Todos("Burbuja"))
            {
                float off = k++ * 0.33f;
                var t = bu;
                var p0 = bu.localPosition;
                acciones.Add((tt, d) =>
                {
                    float f = Mathf.Repeat(tt * (0.7f + d) + off, 1f);
                    t.localPosition = p0 + new Vector3(0, f * 0.35f, 0);
                    t.localScale = Vector3.one * (1.2f * (1 - f) + 0.2f);
                });
            }
            return (tt, d) => { foreach (var a in acciones) a(tt, d); };
        }
    }

    /// <summary>Castillo de Blender/KayKit. Se anima solo (banderas y antorchas).</summary>
    public class CastilloArte : MonoBehaviour
    {
        Action<float, float> animar;

        /// <summary>Pone el castillo en `pos`; devuelve false si el modelo no está (se usa el de código).</summary>
        public static bool Construir(Transform padre, Vector3 pos)
        {
            var m = ModeloArte.Cargar("castillo");
            if (m == null) return false;
            var go = new GameObject("Castillo");
            go.transform.SetParent(padre, false);
            go.transform.localPosition = pos;
            var inst = m.Instanciar(go.transform);
            go.AddComponent<CastilloArte>().animar = inst.Animaciones();
            // Luz cálida de las antorchas de la puerta (que mira al oeste, -X)
            var luz = Piezas.Nueva(go.transform, new Vector3(-3.0f, 1.2f, 0)).AddComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(1f, 0.65f, 0.3f); luz.range = 4f; luz.intensity = 2.5f;
            return true;
        }

        void Update() { animar?.Invoke(Time.time, 0f); }
    }
}
