// Modelos 3D animados de los enemigos (FBX de Quaternius y KayKit, CC0) cargados desde
// Art/Enemigos/Resources/Enemigos/. Si un modelo no está o no se puede cargar, Enemigo usa
// su modelo hecho por código como siempre.
//
// Las animaciones (idle, andar, golpe, muerte) son "Legacy" (las configura Editor/ImportarEnemigos.cs)
// y se mueven a mano con el reloj de la partida: así respetan la pausa y la velocidad x2/x3.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower
{
    public class ModeloEnemigo
    {
        /// <summary>Qué modelo usa cada enemigo y cómo se ajusta.</summary>
        public class Config
        {
            public string modelo;
            public float alto = 1f;        // altura en unidades del mundo
            public Color32 tinte = new Color32(255, 255, 255, 255);
            public float flota;            // se dibuja separado del suelo (voladores)
            public string jinete;          // otro modelo montado encima
            public float ritmo = 1f;       // velocidad extra de la animación de andar
        }

        static Config C(string m, float alto, float flota = 0, Color32? tinte = null, string jinete = null, float ritmo = 1f)
            => new Config { modelo = m, alto = alto, flota = flota, tinte = tinte ?? new Color32(255, 255, 255, 255), jinete = jinete, ritmo = ritmo };

        // Clave: tipo base del enemigo (la parte antes de "_": goblin_armor -> goblin)
        public static readonly Dictionary<string, Config> Tabla = new Dictionary<string, Config>
        {
            // Alturas en casillas (1 casilla = 1 unidad). El camino tiene 1-3 casillas de ancho.
            {"goblin",      C("duende", 0.55f)},
            {"orco",        C("orco", 0.75f)},
            {"golem",       C("yeti", 0.95f)},                                     // Troll
            {"boss",        C("rey", 1.5f, 0.15f)},                               // Rey Ogro
            {"lobo",        C("lobo", 0.6f, ritmo: 0.8f)},
            {"chaman",      C("tribal", 0.65f, 0.2f)},
            {"ogro",        C("orco", 0.9f, tinte: new Color32(235, 170, 140, 255))},
            {"coloso",      C("golem", 1.15f, 0.12f, new Color32(175, 180, 200, 255))},
            {"espectro",    C("fantasma", 0.7f, 0.3f)},
            {"jinete",      C("lobo", 0.7f, jinete: "duende", ritmo: 0.8f)},
            {"nigromante",  C("esqueleto_mago", 0.8f)},
            {"dragoncillo", C("dragon", 0.7f, 0.5f)},
            {"titan",       C("demonio", 1.4f, 0.2f)},
            // "caja" (Caja de Ogros) sigue con su modelo por código
        };

        // ---------------- Caché por modelo ----------------
        class Plantilla
        {
            public GameObject prefab;
            public float minY, altura = 1f, cx, cz;
            public bool medido;
            public readonly Dictionary<Material, Material> mats = new Dictionary<Material, Material>();
        }
        static readonly Dictionary<string, Plantilla> plantillas = new Dictionary<string, Plantilla>();
        static MaterialPropertyBlock mpb;

        static Plantilla Cargar(string nombre)
        {
            if (plantillas.TryGetValue(nombre, out var p)) return p;
            p = null;
            try
            {
                var go = Resources.Load<GameObject>("Enemigos/" + nombre);
                if (go != null && go.GetComponentInChildren<Renderer>(true) != null) p = new Plantilla { prefab = go };
            }
            catch (System.Exception e) { Debug.LogWarning("[Rogue Tower] No se pudo cargar el modelo " + nombre + ": " + e.Message); }
            if (p == null) Debug.Log("[Rogue Tower] Modelo de enemigo '" + nombre + "' no encontrado: se usa el modelo por código.");
            plantillas[nombre] = p;
            return p;
        }

        // ---------------- Instancia ----------------
        public readonly Transform raiz;
        public readonly float alto, centro;
        readonly Animation anim;
        readonly AnimationState sAndar, sIdle, sGolpe, sMuerte;
        readonly List<Renderer> renders = new List<Renderer>();
        readonly List<Color[]> basesColor = new List<Color[]>();
        readonly ModeloEnemigo montura; // jinete
        readonly float ritmoBase;
        float tGolpe = -1, tMuerte = -1;
        Color tinteActual = Color.white; float brilloActual;

        public bool Muriendo => tMuerte >= 0;
        public bool MuerteTerminada => sMuerte == null ? tMuerte > 0.4f : tMuerte >= sMuerte.length;

        public static ModeloEnemigo Crear(Transform padre, string tipoBase, bool blindado)
        {
            if (!Tabla.TryGetValue(tipoBase, out var cfg)) return null;
            var p = Cargar(cfg.modelo);
            if (p == null) return null;
            try
            {
                var m = new ModeloEnemigo(padre, p, cfg.alto, cfg.flota, cfg.tinte, cfg.ritmo);
                if (cfg.jinete != null) m.Montar(cfg.jinete, cfg.alto);
                if (blindado && tipoBase != "boss" && tipoBase != "titan") m.Armadura(tipoBase == "jinete");
                return m;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Rogue Tower] Error creando el modelo " + cfg.modelo + ": " + e.Message);
                return null;
            }
        }

        ModeloEnemigo(Transform padre, Plantilla p, float altoMundo, float flota, Color32 tinte, float ritmo)
        {
            ritmoBase = ritmo;
            var inst = Object.Instantiate(p.prefab, padre, false);
            inst.name = p.prefab.name;
            raiz = inst.transform;
            anim = inst.GetComponentInChildren<Animation>();
            // Si se importó con Animator (no Legacy), se quita para que no fuerce la pose de reposo
            foreach (var a in inst.GetComponentsInChildren<Animator>()) Object.Destroy(a);
            if (anim != null)
            {
                anim.playAutomatically = false;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                sAndar = Estado("andar"); sIdle = Estado("idle"); sGolpe = Estado("golpe"); sMuerte = Estado("muerte");
                foreach (AnimationState st in anim) { st.enabled = false; st.weight = 0; st.speed = 0; }
                var andar = sAndar ?? sIdle;
                if (andar != null) { andar.wrapMode = WrapMode.Loop; andar.layer = 0; andar.enabled = true; andar.weight = 1; andar.time = Rnd.Uniforme(0, andar.length); }
                if (sIdle != null) sIdle.wrapMode = WrapMode.Loop;
                if (sGolpe != null) { sGolpe.layer = 1; sGolpe.wrapMode = WrapMode.ClampForever; }
                if (sMuerte != null) { sMuerte.layer = 2; sMuerte.wrapMode = WrapMode.ClampForever; }
                anim.Sample();
            }
            if (!p.medido) { if (!MedirConMarcas(p, inst)) Medir(p, inst); p.medido = true; }
            float s = altoMundo / Mathf.Max(0.01f, p.altura);
            raiz.localScale = Vector3.one * s;
            raiz.localPosition = new Vector3(-p.cx * s, -p.minY * s + flota, -p.cz * s);
            alto = altoMundo + flota;
            centro = flota + altoMundo * 0.5f;

            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var originales = r.sharedMaterials;
                var nuevos = new Material[originales.Length];
                var cols = new Color[originales.Length];
                for (int i = 0; i < originales.Length; i++)
                {
                    nuevos[i] = Convertir(p, originales[i]);
                    cols[i] = nuevos[i] != null ? nuevos[i].color * (Color)tinte : Color.white;
                }
                r.sharedMaterials = nuevos;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                renders.Add(r);
                basesColor.Add(cols);
            }
            AplicarTinte(Color.white, 0f, true);
        }

        AnimationState Estado(string n)
        {
            if (anim == null) return null;
            var st = anim[n];
            if (st != null) return st;
            foreach (AnimationState x in anim)
                if (x.name.EndsWith("|" + n) || x.name.EndsWith(n)) return x;
            return null;
        }

        /// <summary>
        /// Medida exacta: el script de Blender deja dos huesos sin pesos, rt_suelo y rt_techo, en la base y
        /// la parte de arriba del modelo. Son Transform normales, así que no dependen de cómo Unity
        /// importe la escala de las mallas.
        /// </summary>
        static bool MedirConMarcas(Plantilla p, GameObject inst)
        {
            Transform suelo = null, techo = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "rt_suelo") suelo = t;
                else if (t.name == "rt_techo") techo = t;
            }
            if (suelo == null || techo == null) return false;
            var a = inst.transform.InverseTransformPoint(suelo.position);
            var b = inst.transform.InverseTransformPoint(techo.position);
            float h = b.y - a.y;
            if (h < 1e-4f) return false;
            p.minY = a.y; p.altura = h; p.cx = a.x; p.cz = a.z;
            return true;
        }

        /// <summary>Medida aproximada (si el FBX no trae marcas): caja de las mallas.</summary>
        static void Medir(Plantilla p, GameObject inst)
        {
            var inv = inst.transform.worldToLocalMatrix;
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            var tmp = new Mesh();
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                Vector3[] vs = null;
                Matrix4x4 m;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.BakeMesh(tmp, true);
                    vs = tmp.vertices;
                    m = inv * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                {
                    vs = mf.sharedMesh.vertices;
                    m = inv * r.transform.localToWorldMatrix;
                }
                else
                {
                    var b = r.bounds;
                    vs = new[] { b.min, b.max };
                    m = inv;
                }
                foreach (var v0 in vs)
                {
                    var v = m.MultiplyPoint3x4(v0);
                    minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                    minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                    minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z);
                }
            }
            Object.Destroy(tmp);
            if (maxY > minY)
            {
                p.minY = minY; p.altura = maxY - minY;
                p.cx = (minX + maxX) / 2; p.cz = (minZ + maxZ) / 2;
            }
        }

        /// <summary>Cambia el material importado por uno del juego (Lit de URP o Standard) con el mismo color y textura.</summary>
        static Material Convertir(Plantilla p, Material orig)
        {
            if (orig == null) return Materiales.Lit(new Color32(200, 200, 200, 255));
            if (p.mats.TryGetValue(orig, out var m)) return m;
            Color col = Color.white;
            if (orig.HasProperty("_BaseColor")) col = orig.GetColor("_BaseColor");
            else if (orig.HasProperty("_Color")) col = orig.GetColor("_Color");
            Texture tex = null;
            if (orig.HasProperty("_BaseMap")) tex = orig.GetTexture("_BaseMap");
            if (tex == null && orig.HasProperty("_MainTex")) tex = orig.GetTexture("_MainTex");
            // Los ojos "Glow" de KayKit y similares: sin luz para que brillen
            bool brillo = orig.name.ToLowerInvariant().Contains("glow");
            m = new Material(brillo ? Materiales.Unlit(new Color32(255, 255, 255, 255)) : Materiales.Lit(new Color32(255, 255, 255, 255)))
            {
                name = "RT_" + orig.name,
                color = new Color(col.r, col.g, col.b, 1f),
            };
            if (tex != null) m.mainTexture = tex;
            if (!brillo && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            p.mats[orig] = m;
            return m;
        }

        // ---------------- Extras ----------------
        static readonly string[] HUESOS_CABEZA = { "head", "cabeza", "skull" };
        static readonly string[] HUESOS_MANO_IZQ = { "hand.l", "wrist.l", "lowerarm.l", "handslot.l", "forearm.l", "frontlowerleg.l" };
        static readonly string[] HUESOS_LOMO = { "torso", "back", "body", "spine", "chest" };

        Transform Hueso(string[] nombres)
        {
            foreach (var n in nombres)
                foreach (var t in raiz.GetComponentsInChildren<Transform>())
                    if (t.name.ToLowerInvariant() == n || t.name.ToLowerInvariant().EndsWith(":" + n)) return t;
            return null;
        }

        /// <summary>Pieza hecha por código pegada a un hueso (sigue la animación).</summary>
        void Pegar(Transform hueso, Mesh malla, Vector3 posMundo, Vector3 escalaMundo, Color32 col, Vector3 rotLocalPadre)
        {
            var r = Piezas.P(raiz.parent, malla, Vector3.zero, Vector3.one, col);
            var t = r.transform;
            t.position = posMundo;
            t.rotation = raiz.parent.rotation * Quaternion.Euler(rotLocalPadre);
            t.localScale = Vector3.Scale(escalaMundo, new Vector3(1 / raiz.parent.lossyScale.x, 1 / raiz.parent.lossyScale.y, 1 / raiz.parent.lossyScale.z));
            t.SetParent(hueso != null ? hueso : raiz, true);
            renders.Add(r);
            basesColor.Add(new[] { (Color)col });
        }

        /// <summary>Casco y escudo para las versiones blindadas.</summary>
        void Armadura(bool montado)
        {
            Color32 metal = Datos.C(150, 152, 165), oscuro = Datos.C(95, 97, 110), rojo = Datos.C(130, 36, 34);
            var cab = Hueso(HUESOS_CABEZA);
            float a = alto;
            var arriba = raiz.parent.up;
            Vector3 pc = cab != null ? cab.position + arriba * a * 0.08f : raiz.parent.position + arriba * (alto - a * 0.12f);
            Pegar(cab, Mallas.Esfera, pc, new Vector3(0.36f, 0.22f, 0.36f) * a, metal, Vector3.zero);
            Pegar(cab, Mallas.Cono(6), pc + arriba * a * 0.1f, new Vector3(0.1f, 0.14f, 0.1f) * a, oscuro, Vector3.zero);
            Pegar(cab, Mallas.Cubo, pc + raiz.parent.forward * a * 0.16f - arriba * a * 0.02f, new Vector3(0.05f, 0.14f, 0.03f) * a, oscuro, Vector3.zero);
            if (montado) return;
            var mano = Hueso(HUESOS_MANO_IZQ);
            var lado = -raiz.parent.right;
            Vector3 pm = mano != null ? mano.position + lado * a * 0.06f : raiz.parent.position + arriba * a * 0.45f + lado * a * 0.35f;
            Pegar(mano, Mallas.Cilindro(14), pm, new Vector3(0.36f, 0.04f, 0.36f) * a, rojo, new Vector3(0, 0, 90));
            Pegar(mano, Mallas.Cilindro(14), pm + lado * a * 0.012f, new Vector3(0.4f, 0.025f, 0.4f) * a, metal, new Vector3(0, 0, 90));
            Pegar(mano, Mallas.Esfera, pm + lado * a * 0.03f, Vector3.one * 0.08f * a, Materiales.Tinte(metal, 0.1f), Vector3.zero);
        }

        /// <summary>Jinete: otro modelo pequeño sobre el lomo, en pose idle.</summary>
        void Montar(string nombre, float altoMontura)
        {
            var p = Cargar(nombre);
            if (p == null) return;
            var lomo = Hueso(HUESOS_LOMO);
            var soporte = Piezas.Nueva(raiz.parent, "Jinete").transform;
            var arriba = raiz.parent.up;
            soporte.position = (lomo != null ? lomo.position : raiz.parent.position + arriba * altoMontura * 0.6f) + arriba * altoMontura * 0.05f;
            soporte.rotation = raiz.parent.rotation;
            var j = new ModeloEnemigo(soporte, p, altoMontura * 0.62f, 0, new Color32(255, 255, 255, 255), 1f);
            if (j.anim != null && j.sIdle != null)
            {
                foreach (AnimationState st in j.anim) { st.enabled = false; st.weight = 0; }
                j.sIdle.enabled = true; j.sIdle.weight = 1; j.sIdle.layer = 0;
            }
            if (lomo != null) soporte.SetParent(lomo, true);
            renders.AddRange(j.renders);
            basesColor.AddRange(j.basesColor);
            jinetes.Add(j);
        }
        readonly List<ModeloEnemigo> jinetes = new List<ModeloEnemigo>();

        // ---------------- Animación (1 tick = 1/60 s de partida) ----------------
        /// <summary>Avanza la animación de andar. velocidad = unidades del mundo por tick.</summary>
        public void Paso(float velocidad, float altoModelo)
        {
            const float DT = 1f / 60f;
            if (anim == null) return;
            var andar = sAndar ?? sIdle;
            if (andar != null && !Muriendo)
            {
                // Ciclos por segundo proporcionales a la velocidad: los pies no "patinan"
                float uPorSeg = velocidad * 60f;
                float ciclos = uPorSeg / Mathf.Max(0.3f, altoModelo * 1.3f);
                float ritmo = Mathf.Clamp(ciclos * andar.length, 0.45f, 2.6f) * ritmoBase;
                andar.time = (andar.time + DT * ritmo) % Mathf.Max(0.01f, andar.length);
            }
            if (sGolpe != null && tGolpe >= 0)
            {
                tGolpe += DT;
                float dur = Mathf.Max(0.15f, sGolpe.length);
                sGolpe.time = Mathf.Min(tGolpe, dur);
                // Entra rápido y se mezcla de vuelta con el andar
                float w = tGolpe < dur * 0.25f ? tGolpe / (dur * 0.25f) : 1f - (tGolpe - dur * 0.25f) / (dur * 0.75f);
                sGolpe.weight = Mathf.Clamp01(w) * 0.75f;
                if (tGolpe >= dur) { tGolpe = -1; sGolpe.enabled = false; sGolpe.weight = 0; }
            }
            foreach (var j in jinetes) j.PasoIdle();
        }

        void PasoIdle()
        {
            if (sIdle == null) return;
            sIdle.time = (sIdle.time + 1f / 60f) % Mathf.Max(0.01f, sIdle.length);
        }

        /// <summary>Reacción al recibir un impacto (no interrumpe si ya está reaccionando).</summary>
        public void Golpe()
        {
            if (sGolpe == null || Muriendo || (tGolpe >= 0 && tGolpe < sGolpe.length * 0.6f)) return;
            tGolpe = 0;
            sGolpe.enabled = true;
            sGolpe.time = 0;
        }

        public void IniciarMuerte()
        {
            tMuerte = 0;
            AplicarTinte(Color.white, 0f, true);
            if (anim == null || sMuerte == null) return;
            foreach (AnimationState st in anim) { st.enabled = false; st.weight = 0; }
            sMuerte.enabled = true; sMuerte.weight = 1; sMuerte.time = 0;
        }

        /// <summary>Un tick de la animación de muerte.</summary>
        public void PasoMuerte()
        {
            tMuerte += 1f / 60f;
            if (sMuerte != null) sMuerte.time = Mathf.Min(tMuerte, sMuerte.length);
            foreach (var j in jinetes) j.PasoIdle();
        }

        // ---------------- Color de estado (golpe, hielo, veneno, fuego) ----------------
        public void Tinte(string estado)
        {
            switch (estado)
            {
                case "golpe": AplicarTinte(new Color(1f, 0.92f, 0.92f), 0.55f); break;
                case "hielo": AplicarTinte(new Color(0.62f, 0.85f, 1.25f), 0.08f); break;
                case "fuego": AplicarTinte(new Color(1.25f, 0.72f, 0.5f), 0.12f); break;
                case "veneno": AplicarTinte(new Color(0.68f, 1.15f, 0.6f), 0.04f); break;
                default: AplicarTinte(Color.white, 0f); break;
            }
        }

        void AplicarTinte(Color mult, float brillo, bool forzar = false)
        {
            if (!forzar && mult == tinteActual && Mathf.Approximately(brillo, brilloActual)) return;
            tinteActual = mult; brilloActual = brillo;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            var em = (Color)Datos.C(255, 240, 230) * brillo;
            if (mult.b > 1.1f) em = new Color(0.25f, 0.5f, 0.9f) * brillo;
            else if (mult.r > 1.1f) em = new Color(1f, 0.45f, 0.1f) * brillo;
            else if (mult.g > 1.1f) em = new Color(0.3f, 0.9f, 0.2f) * brillo;
            for (int k = 0; k < renders.Count; k++)
            {
                var r = renders[k];
                if (r == null) continue;
                var cols = basesColor[k];
                for (int i = 0; i < cols.Length && i < r.sharedMaterials.Length; i++)
                {
                    mpb.Clear();
                    var c = cols[i] * mult; c.a = 1f;
                    mpb.SetColor("_BaseColor", c);
                    mpb.SetColor("_Color", c);
                    mpb.SetColor("_EmissionColor", em);
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }
    }
}
