// Modelos 3D del escenario (KayKit Medieval Hexagon Pack, CC0) cargados desde Resources/Entorno/KayKit.
// Si un modelo no está (o falla al importarse), Disponible() devuelve false y el mapa usa los modelos por código.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public static class ModelosEntorno
    {
        const string CARPETA = "Entorno/KayKit/";
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Bounds> limites = new Dictionary<string, Bounds>();
        static readonly Dictionary<Bioma, Material> materiales = new Dictionary<Bioma, Material>();

        public static GameObject Prefab(string nombre)
        {
            if (prefabs.TryGetValue(nombre, out var p)) return p;
            try { p = Resources.Load<GameObject>(CARPETA + nombre); }
            catch (System.Exception e) { Debug.LogWarning("[Rogue Tower] No se pudo cargar " + nombre + ": " + e.Message); p = null; }
            if (p != null && p.GetComponentInChildren<MeshFilter>() == null) p = null;
            prefabs[nombre] = p;
            return p;
        }

        public static bool Disponible(string nombre) => Prefab(nombre) != null;

        /// <summary>Material con el atlas de colores de KayKit; cada bioma tiene su versión recoloreada.</summary>
        public static Material Material(Bioma bioma)
        {
            if (materiales.TryGetValue(bioma, out var m) && m != null) return m;
            string sufijo = bioma == Bioma.Otono ? "_otono" : bioma == Bioma.Sombrio ? "_sombrio" : bioma == Bioma.Desierto ? "_desierto" : "";
            var tex = Resources.Load<Texture2D>(CARPETA + "hexagons_medieval" + sufijo) ?? Resources.Load<Texture2D>(CARPETA + "hexagons_medieval");
            m = new Material(Materiales.Lit(new Color32(255, 255, 255, 255))) { name = "KayKit_" + bioma };
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            m.enableInstancing = true;
            materiales[bioma] = m;
            return m;
        }

        /// <summary>Límites del modelo tal como viene (pivote en el origen).</summary>
        static Bounds Limites(string nombre, GameObject prefab)
        {
            if (limites.TryGetValue(nombre, out var b)) return b;
            bool hay = false;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                // Las 8 esquinas, con el giro y la escala propios del prefab pero sin su posición
                var mat = Matrix4x4.Translate(-prefab.transform.position) * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var esq = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = mat.MultiplyPoint3x4(esq);
                    if (!hay) { b = new Bounds(w, Vector3.zero); hay = true; } else b.Encapsulate(w);
                }
            }
            if (!hay) b = new Bounds(Vector3.up * 0.5f, Vector3.one);
            limites[nombre] = b;
            return b;
        }

        /// <summary>Coloca el modelo con su base en `pos`. `alto` = altura final en unidades del mapa
        /// (si `porAncho`, es el ancho mayor en planta).</summary>
        public static Transform Poner(Transform padre, string nombre, Bioma bioma, Vector3 pos, float alto, float giroY,
                                      bool sombras = true, bool porAncho = false)
        {
            var prefab = Prefab(nombre);
            if (prefab == null) return null;
            var b = Limites(nombre, prefab);
            float tam = porAncho ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            float esc = tam > 1e-4f ? alto / tam : 1f;
            var go = Object.Instantiate(prefab, padre, false);
            go.name = nombre;
            var t = go.transform;
            t.localScale = prefab.transform.localScale * esc;
            t.localRotation = Quaternion.Euler(0, giroY, 0) * prefab.transform.localRotation;
            t.localPosition = pos;
            var mat = Material(bioma);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = sombras ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = sombras;
            }
            // Fuera colisionadores, animaciones o luces que pudiera traer el modelo
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) Object.Destroy(a);
            return t;
        }
    }
}
