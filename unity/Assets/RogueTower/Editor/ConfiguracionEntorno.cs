// Ajustes del escenario que solo se pueden hacer desde el editor:
//  - Materiales plantilla del cielo (Skybox/Procedural) y del agua transparente en Resources/
//    (así sus shaders y variantes entran en el .exe).
//  - URP: HDR, sombras con cascadas y oclusión ambiental (SSAO) en el renderer.
//  - Importación de los modelos y texturas de Art/Entorno (sin materiales propios, atlas sin comprimir).
// Se repite con el menú "Rogue Tower > Configurar entorno".
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower.Editor
{
    [InitializeOnLoad]
    public static class ConfiguracionEntorno
    {
        const string RESOURCES = "Assets/RogueTower/Resources";
        const string CLAVE = "RogueTower.ConfiguracionEntorno.v1";

        static ConfiguracionEntorno()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SessionState.GetBool(CLAVE, false)) return;
                // Si URP aún no está activo (se está instalando), se repite tras la recarga
                if (Configurar()) SessionState.SetBool(CLAVE, true);
            };
        }

        [MenuItem("Rogue Tower/Configurar entorno (cielo, agua, SSAO)")]
        public static void Menu() => Configurar();

        static bool Configurar()
        {
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            try { CrearMateriales(urp); }
            catch (Exception e) { Debug.LogWarning("[Rogue Tower] No se pudieron crear los materiales del entorno: " + e.Message); }
            if (urp)
            {
                try { AjustarURP(); }
                catch (Exception e) { Debug.LogWarning("[Rogue Tower] No se pudo ajustar URP (sombras/SSAO): " + e.Message); }
            }
            AssetDatabase.SaveAssets();
            return urp;
        }

        static void CrearMateriales(bool urp)
        {
            if (!AssetDatabase.IsValidFolder(RESOURCES)) return; // lo crea ConfiguracionInicial
            var cielo = Shader.Find("Skybox/Procedural");
            if (cielo != null) Material(RESOURCES + "/RT_Cielo.mat", cielo, null);
            var lit = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            if (lit != null) Material(RESOURCES + "/RT_Agua.mat", lit, m =>
            {
                MaterialesEntorno.ConfigurarTransparente(m);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
            });
        }

        static void Material(string ruta, Shader sh, Action<Material> preparar)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null)
            {
                m = new Material(sh);
                preparar?.Invoke(m);
                AssetDatabase.CreateAsset(m, ruta);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
                preparar?.Invoke(m);
                EditorUtility.SetDirty(m);
            }
        }

        static void AjustarURP()
        {
            var asset = GraphicsSettings.defaultRenderPipeline;
            var so = new SerializedObject(asset);
            void B(string p, bool v) { var x = so.FindProperty(p); if (x != null) x.boolValue = v; }
            void I(string p, int v) { var x = so.FindProperty(p); if (x != null) x.intValue = v; }
            void F(string p, float v) { var x = so.FindProperty(p); if (x != null) x.floatValue = v; }
            B("m_SupportsHDR", true);
            B("m_SoftShadowsSupported", true);
            B("m_MainLightShadowsSupported", true);
            F("m_ShadowDistance", 120f);
            I("m_ShadowCascadeCount", 4);
            I("m_MainLightShadowmapResolution", 4096);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Renderer por defecto
            var lista = so.FindProperty("m_RendererDataList");
            if (lista == null || lista.arraySize == 0) return;
            var datos = lista.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableObject;
            if (datos == null) return;
            var campo = datos.GetType().GetProperty("rendererFeatures", BindingFlags.Public | BindingFlags.Instance);
            var features = campo?.GetValue(datos) as IList;
            if (features == null) return;
            foreach (var f in features)
                if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") return; // ya está

            var tSsao = Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (tSsao == null) return;
            var ssao = ScriptableObject.CreateInstance(tSsao);
            ssao.name = "SSAO";
            AssetDatabase.AddObjectToAsset(ssao, datos);
            features.Add(ssao);
            // Ajustes suaves: el mapa se ve desde lejos
            var sf = new SerializedObject(ssao);
            var p = sf.FindProperty("m_Settings.Intensity"); if (p != null) p.floatValue = 1.2f;
            p = sf.FindProperty("m_Settings.Radius"); if (p != null) p.floatValue = 0.35f;
            p = sf.FindProperty("m_Settings.DirectLightingStrength"); if (p != null) p.floatValue = 0.2f;
            sf.ApplyModifiedPropertiesWithoutUndo();
            // Mapa de identificadores de las features (lo usa URP para validar la lista)
            var sd = new SerializedObject(datos);
            var mapa = sd.FindProperty("m_RendererFeatureMap");
            if (mapa != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long id))
            {
                mapa.arraySize++;
                mapa.GetArrayElementAtIndex(mapa.arraySize - 1).longValue = id;
                sd.ApplyModifiedPropertiesWithoutUndo();
            }
            datos.GetType().GetMethod("SetDirty", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)?.Invoke(datos, null);
            EditorUtility.SetDirty(datos);
            Debug.Log("[Rogue Tower] Añadida la oclusión ambiental (SSAO) al renderer de URP.");
        }
    }

    /// <summary>Importación de los assets de Art/Entorno: los materiales se ponen por código.</summary>
    public class ImportadorEntorno : AssetPostprocessor
    {
        const string CARPETA = "/Art/Entorno/";

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.Contains(CARPETA)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.animationType = ModelImporterAnimationType.None;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains(CARPETA)) return;
            var ti = (TextureImporter)assetImporter;
            // Atlas de degradados de color: sin compresión para que no salgan bandas
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
