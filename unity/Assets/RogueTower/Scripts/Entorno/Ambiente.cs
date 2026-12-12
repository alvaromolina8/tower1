// Ambiente de cada bioma: sol, luz ambiente, niebla, cielo (Skybox/Procedural) y post-procesado de URP
// (tonos, bloom, color, viñeta). El post-procesado se monta por reflexión para que el código compile
// y funcione igual sin URP (con el pipeline integrado simplemente no hay post-procesado).
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RogueTower
{
    public class PresetAmbiente
    {
        public Color sol; public float intensidad; public Vector3 haciaSol;
        public Color ambCielo, ambHorizonte, ambSuelo;
        public Color niebla; public float nieblaIni, nieblaFin;
        public Color cieloTinte, cieloSuelo; public float atmosfera, exposicionCielo;
        public float exposicion, contraste, saturacion, temperatura, vineta, bloom;
        public Color filtro = Color.white;
        public float sombra = 0.6f;

        public static PresetAmbiente De(Bioma b)
        {
            switch (b)
            {
                case Bioma.Claro:
                    return new PresetAmbiente
                    {
                        sol = new Color(1f, 0.96f, 0.88f), intensidad = 1.4f, haciaSol = new Vector3(-0.6f, 0.7f, -0.25f),
                        ambCielo = new Color(0.58f, 0.66f, 0.8f), ambHorizonte = new Color(0.48f, 0.52f, 0.52f), ambSuelo = new Color(0.24f, 0.22f, 0.17f),
                        niebla = new Color(0.68f, 0.81f, 0.95f), nieblaIni = 65, nieblaFin = 220,
                        cieloTinte = new Color(0.42f, 0.6f, 0.9f), cieloSuelo = new Color(0.42f, 0.42f, 0.4f), atmosfera = 0.85f, exposicionCielo = 1.3f,
                        exposicion = 0.12f, contraste = 10, saturacion = 18, temperatura = -3, vineta = 0.18f, bloom = 0.3f,
                    };
                case Bioma.Otono:
                    return new PresetAmbiente
                    {
                        sol = new Color(1f, 0.8f, 0.55f), intensidad = 1.45f, haciaSol = new Vector3(-0.75f, 0.45f, -0.4f),
                        ambCielo = new Color(0.62f, 0.56f, 0.52f), ambHorizonte = new Color(0.55f, 0.45f, 0.36f), ambSuelo = new Color(0.25f, 0.18f, 0.12f),
                        niebla = new Color(0.93f, 0.76f, 0.56f), nieblaIni = 50, nieblaFin = 185,
                        cieloTinte = new Color(0.72f, 0.55f, 0.42f), cieloSuelo = new Color(0.45f, 0.36f, 0.3f), atmosfera = 1.5f, exposicionCielo = 1.2f,
                        exposicion = 0.05f, contraste = 15, saturacion = 10, temperatura = 14, vineta = 0.25f, bloom = 0.4f,
                        filtro = new Color(1f, 0.97f, 0.92f), sombra = 0.65f,
                    };
                case Bioma.Sombrio:
                    return new PresetAmbiente
                    {
                        sol = new Color(0.72f, 0.75f, 0.95f), intensidad = 0.85f, haciaSol = new Vector3(0.35f, 0.6f, -0.6f),
                        ambCielo = new Color(0.34f, 0.38f, 0.52f), ambHorizonte = new Color(0.26f, 0.28f, 0.34f), ambSuelo = new Color(0.1f, 0.1f, 0.12f),
                        niebla = new Color(0.3f, 0.34f, 0.44f), nieblaIni = 30, nieblaFin = 145,
                        cieloTinte = new Color(0.32f, 0.32f, 0.48f), cieloSuelo = new Color(0.2f, 0.2f, 0.24f), atmosfera = 2.3f, exposicionCielo = 0.7f,
                        exposicion = -0.05f, contraste = 18, saturacion = -12, temperatura = -12, vineta = 0.36f, bloom = 0.6f,
                        filtro = new Color(0.93f, 0.95f, 1f), sombra = 0.5f,
                    };
                case Bioma.Desierto:
                    return new PresetAmbiente
                    {
                        sol = new Color(1f, 0.9f, 0.72f), intensidad = 1.5f, haciaSol = new Vector3(-0.3f, 0.85f, -0.35f),
                        ambCielo = new Color(0.66f, 0.64f, 0.68f), ambHorizonte = new Color(0.6f, 0.52f, 0.42f), ambSuelo = new Color(0.34f, 0.27f, 0.19f),
                        niebla = new Color(0.92f, 0.85f, 0.72f), nieblaIni = 55, nieblaFin = 200,
                        cieloTinte = new Color(0.6f, 0.6f, 0.65f), cieloSuelo = new Color(0.55f, 0.47f, 0.38f), atmosfera = 1.6f, exposicionCielo = 1.35f,
                        exposicion = 0.08f, contraste = 10, saturacion = 4, temperatura = 10, vineta = 0.22f, bloom = 0.35f,
                        sombra = 0.55f,
                    };
                default: // Bosque
                    return new PresetAmbiente
                    {
                        sol = new Color(1f, 0.94f, 0.83f), intensidad = 1.35f, haciaSol = new Vector3(-0.45f, 0.8f, -0.4f),
                        ambCielo = new Color(0.55f, 0.63f, 0.77f), ambHorizonte = new Color(0.45f, 0.48f, 0.5f), ambSuelo = new Color(0.22f, 0.19f, 0.16f),
                        niebla = new Color(0.64f, 0.77f, 0.92f), nieblaIni = 60, nieblaFin = 210,
                        cieloTinte = new Color(0.45f, 0.58f, 0.85f), cieloSuelo = new Color(0.38f, 0.36f, 0.34f), atmosfera = 0.95f, exposicionCielo = 1.25f,
                        exposicion = 0.08f, contraste = 12, saturacion = 12, temperatura = 0, vineta = 0.2f, bloom = 0.35f,
                    };
            }
        }
    }

    /// <summary>Sol, luz ambiente, niebla, cielo y post-procesado según el bioma del mapa actual.</summary>
    public static class Ambiente
    {
        static Light sol;
        static Material cielo;
        static GameObject volumen;
        static ScriptableObject perfil;

        public static void Aplicar(bool desierto, Camera cam)
        {
            var mapa = Mapa.Actual;
            var bioma = mapa != null && mapa.esDesierto == desierto ? mapa.bioma : desierto ? Bioma.Desierto : Bioma.Bosque;
            Aplicar(bioma, cam);
        }

        public static void Aplicar(Bioma bioma, Camera cam)
        {
            var p = PresetAmbiente.De(bioma);
            if (sol == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sol = l; break; }
                if (sol == null) sol = new GameObject("Sol").AddComponent<Light>();
                Object.DontDestroyOnLoad(sol.gameObject);
                sol.type = LightType.Directional;
                sol.shadows = LightShadows.Soft;
            }
            sol.shadowStrength = p.sombra;
            sol.shadowBias = 0.05f;
            sol.shadowNormalBias = 0.4f;
            // haciaSol apunta HACIA el sol: la luz viaja en sentido contrario
            sol.transform.rotation = Quaternion.LookRotation(-p.haciaSol.normalized);
            sol.color = p.sol;
            sol.intensity = p.intensidad;
            RenderSettings.sun = sol;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambCielo;
            RenderSettings.ambientEquatorColor = p.ambHorizonte;
            RenderSettings.ambientGroundColor = p.ambSuelo;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.niebla;
            RenderSettings.fogStartDistance = p.nieblaIni;
            RenderSettings.fogEndDistance = p.nieblaFin;
            QualitySettings.shadowDistance = 120f;

            if (cielo == null) cielo = MaterialesEntorno.Cielo();
            if (cielo != null)
            {
                if (cielo.HasProperty("_SkyTint")) cielo.SetColor("_SkyTint", p.cieloTinte);
                if (cielo.HasProperty("_GroundColor")) cielo.SetColor("_GroundColor", p.cieloSuelo);
                if (cielo.HasProperty("_AtmosphereThickness")) cielo.SetFloat("_AtmosphereThickness", p.atmosfera);
                if (cielo.HasProperty("_Exposure")) cielo.SetFloat("_Exposure", p.exposicionCielo);
                if (cielo.HasProperty("_SunSize")) cielo.SetFloat("_SunSize", 0.035f);
                if (cielo.HasProperty("_SunSizeConvergence")) cielo.SetFloat("_SunSizeConvergence", 6f);
                RenderSettings.skybox = cielo;
            }
            if (cam != null)
            {
                cam.clearFlags = cielo != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = p.niebla;
            }
            try { PostProceso(p, cam); }
            catch (Exception e) { Debug.LogWarning("[Rogue Tower] Post-procesado no disponible: " + e.Message); }
        }

        // ---------- Post-procesado de URP por reflexión ----------
        const string CORE = ", Unity.RenderPipelines.Core.Runtime";
        const string URP = ", Unity.RenderPipelines.Universal.Runtime";

        static void PostProceso(PresetAmbiente p, Camera cam)
        {
            if (!Materiales.EsURP) return;
            var tVolume = Type.GetType("UnityEngine.Rendering.Volume" + CORE);
            var tPerfil = Type.GetType("UnityEngine.Rendering.VolumeProfile" + CORE);
            if (tVolume == null || tPerfil == null) return;

            if (cam != null)
            {
                var tDatos = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData" + URP);
                if (tDatos != null)
                {
                    var datos = cam.GetComponent(tDatos) ?? cam.gameObject.AddComponent(tDatos);
                    Poner(datos, "renderPostProcessing", true);
                }
            }

            if (volumen == null)
            {
                volumen = new GameObject("PostProceso");
                Object.DontDestroyOnLoad(volumen);
                var vol = volumen.AddComponent(tVolume);
                perfil = ScriptableObject.CreateInstance(tPerfil);
                perfil.name = "RogueTower_PostProceso";
                Poner(vol, "isGlobal", true);
                Poner(vol, "priority", 10f);
                Poner(vol, "sharedProfile", perfil);
            }

            var tono = Componente("Tonemapping");
            Param(tono, "mode", 1); // Neutral: respeta los colores del juego
            var bloom = Componente("Bloom");
            Param(bloom, "threshold", 0.95f);
            Param(bloom, "intensity", p.bloom);
            Param(bloom, "scatter", 0.65f);
            var color = Componente("ColorAdjustments");
            Param(color, "postExposure", p.exposicion);
            Param(color, "contrast", p.contraste);
            Param(color, "saturation", p.saturacion);
            Param(color, "colorFilter", p.filtro);
            var balance = Componente("WhiteBalance");
            Param(balance, "temperature", p.temperatura);
            var vineta = Componente("Vignette");
            Param(vineta, "intensity", p.vineta);
            Param(vineta, "smoothness", 0.45f);
        }

        static object Componente(string nombre)
        {
            var t = Type.GetType("UnityEngine.Rendering.Universal." + nombre + URP);
            if (t == null || perfil == null) return null;
            var tPerfil = perfil.GetType();
            // ¿Ya está en el perfil?
            var lista = tPerfil.GetField("components")?.GetValue(perfil) as System.Collections.IList;
            if (lista != null) foreach (var c in lista) if (c != null && c.GetType() == t) return c;
            var add = tPerfil.GetMethod("Add", new[] { typeof(Type), typeof(bool) });
            return add?.Invoke(perfil, new object[] { t, true });
        }

        static void Param(object comp, string campo, object valor)
        {
            if (comp == null) return;
            var f = comp.GetType().GetField(campo, BindingFlags.Public | BindingFlags.Instance);
            var par = f?.GetValue(comp);
            if (par == null) return;
            var tp = par.GetType();
            tp.GetProperty("overrideState", BindingFlags.Public | BindingFlags.Instance)?.SetValue(par, true);
            PropertyInfo pv = null;
            for (var t = tp; t != null && pv == null; t = t.BaseType)
                pv = t.GetProperty("value", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (pv == null || !pv.CanWrite) return;
            pv.SetValue(par, Convertir(valor, pv.PropertyType));
        }

        static object Convertir(object v, Type destino)
        {
            if (v == null) return null;
            if (destino.IsInstanceOfType(v)) return v;
            if (destino.IsEnum) return Enum.ToObject(destino, Convert.ToInt32(v));
            return Convert.ChangeType(v, destino);
        }

        static void Poner(object obj, string nombre, object valor)
        {
            if (obj == null) return;
            var t = obj.GetType();
            var p = t.GetProperty(nombre, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(obj, Convertir(valor, p.PropertyType)); return; }
            var f = t.GetField(nombre, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) f.SetValue(obj, Convertir(valor, f.FieldType));
        }
    }

    /// <summary>Materiales especiales del entorno: cielo y agua transparente.</summary>
    public static class MaterialesEntorno
    {
        public static bool AguaOpaca { get; private set; }

        public static Material Cielo()
        {
            var plantilla = Resources.Load<Material>("RT_Cielo");
            if (plantilla != null && plantilla.shader != null && plantilla.shader.isSupported) return new Material(plantilla);
            var sh = Shader.Find("Skybox/Procedural");
            return sh != null && sh.isSupported ? new Material(sh) : null;
        }

        public static Material Agua(Texture tex)
        {
            Material m;
            var plantilla = Resources.Load<Material>("RT_Agua");
            if (plantilla != null && plantilla.shader != null && plantilla.shader.isSupported &&
                (plantilla.shader.name.StartsWith("Universal") == Materiales.EsURP))
                m = new Material(plantilla);
            else
            {
                m = new Material(Materiales.Lit(new Color32(255, 255, 255, 255)));
                AguaOpaca = !ConfigurarTransparente(m);
            }
            m.name = "Agua";
            m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.9f);
            return m;
        }

        /// <summary>Pasa un material Lit (URP) o Standard a transparente con mezcla alfa.</summary>
        public static bool ConfigurarTransparente(Material m)
        {
            if (m == null || m.shader == null) return false;
            if (m.shader.name.StartsWith("Universal Render Pipeline"))
            {
                m.SetFloat("_Surface", 1);
                m.SetFloat("_Blend", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("ShadowCaster", false);
                m.renderQueue = (int)RenderQueue.Transparent;
                return true;
            }
            if (m.shader.name == "Standard")
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)RenderQueue.Transparent;
                return true;
            }
            return false;
        }
    }
}
