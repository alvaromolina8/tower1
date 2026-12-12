// Prepara el proyecto la primera vez que se abre en Unity:
//  1. Activa URP (crea el asset de URP si el proyecto no tiene ninguno).
//  2. Crea los materiales plantilla en Resources/ (así los shaders entran en el .exe).
//  3. Crea la escena Assets/RogueTower/Escenas/Juego.unity y la añade a la lista de build.
//  4. Ajusta nombre del juego y ventana.
// Se puede repetir con el menú "Rogue Tower > Configurar proyecto".
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueTower.Editor
{
    [InitializeOnLoad]
    public static class ConfiguracionInicial
    {
        const string CARPETA = "Assets/RogueTower";
        const string RESOURCES = CARPETA + "/Resources";
        const string RENDER = CARPETA + "/Render";
        const string ESCENA = CARPETA + "/Escenas/Juego.unity";
        const string CLAVE = "RogueTower.ConfiguracionHecha.v1";

        static ConfiguracionInicial()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SessionState.GetBool(CLAVE, false)) return;
                // Si se está instalando URP, se repite tras la recarga que provoca la instalación
                if (Configurar(false)) SessionState.SetBool(CLAVE, true);
            };
        }

        [MenuItem("Rogue Tower/Configurar proyecto")]
        public static void ConfigurarMenu() => Configurar(true);

        /// <summary>Devuelve false si queda trabajo pendiente (URP instalándose).</summary>
        static bool Configurar(bool forzar)
        {
            bool terminado = true;
            try { terminado = ActivarURP(); }
            catch (Exception e) { Debug.LogWarning("[Rogue Tower] No se pudo activar URP automáticamente (el juego funciona igual con el pipeline integrado): " + e.Message); }
            try { CrearMateriales(); }
            catch (Exception e) { Debug.LogWarning("[Rogue Tower] No se pudieron crear los materiales: " + e.Message); }
            try { CrearEscena(forzar); }
            catch (Exception e) { Debug.LogWarning("[Rogue Tower] No se pudo crear la escena: " + e.Message); }
            if (PlayerSettings.productName != "Rogue Tower 3D")
            {
                PlayerSettings.productName = "Rogue Tower 3D";
                PlayerSettings.companyName = "RogueTower";
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.resizableWindow = true;
            }
            AssetDatabase.SaveAssets();
            if (terminado) Debug.Log("[Rogue Tower] Proyecto listo. Abre la escena " + ESCENA + " y pulsa Play.");
            return terminado;
        }

        static void Carpeta(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            var padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
            Carpeta(padre);
            AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
        }

        // Por reflexión: así este script compila aunque el paquete de URP no esté instalado.
        static bool ActivarURP()
        {
            if (GraphicsSettings.defaultRenderPipeline != null) return true;
            var tAsset = Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime");
            var tRenderer = Type.GetType("UnityEngine.Rendering.Universal.UniversalRendererData, Unity.RenderPipelines.Universal.Runtime");
            if (tAsset == null || tRenderer == null)
            {
                const string INSTALANDO = "RogueTower.InstalandoURP";
                if (SessionState.GetBool(INSTALANDO, false))
                {
                    Debug.LogWarning("[Rogue Tower] URP no se pudo instalar: se usa el pipeline integrado.");
                    return true;
                }
                SessionState.SetBool(INSTALANDO, true);
                // Sin versión: Unity elige la que corresponde a este Editor
                UnityEditor.PackageManager.Client.Add("com.unity.render-pipelines.universal");
                Debug.Log("[Rogue Tower] Instalando URP (Universal Render Pipeline)... se configurará solo al terminar.");
                return false;
            }
            Carpeta(RENDER);
            var rendererPath = RENDER + "/RogueTower_Renderer.asset";
            var rendererData = AssetDatabase.LoadAssetAtPath(rendererPath, tRenderer) as ScriptableObject;
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance(tRenderer);
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }
            var assetPath = RENDER + "/RogueTower_URP.asset";
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                var crear = tAsset.GetMethod("Create", new[] { rendererData.GetType().BaseType ?? tRenderer });
                if (crear == null)
                    foreach (var m in tAsset.GetMethods())
                        if (m.Name == "Create" && m.IsStatic && m.GetParameters().Length == 1) { crear = m; break; }
                asset = (RenderPipelineAsset)crear.Invoke(null, new object[] { rendererData });
                AssetDatabase.CreateAsset(asset, assetPath);
                // Sombras suaves y a buena distancia (el mapa es grande)
                var so = new SerializedObject(asset);
                var p = so.FindProperty("m_ShadowDistance"); if (p != null) p.floatValue = 120f;
                p = so.FindProperty("m_SoftShadowsSupported"); if (p != null) p.boolValue = true;
                p = so.FindProperty("m_MSAA"); if (p != null) p.intValue = 4;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            QualitySettings.renderPipeline = asset;
            Debug.Log("[Rogue Tower] URP activado con " + assetPath);
            return true;
        }

        static void CrearMateriales()
        {
            Carpeta(RESOURCES);
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            CrearMaterial(RESOURCES + "/RT_Lit.mat", urp ? "Universal Render Pipeline/Lit" : "Standard");
            CrearMaterial(RESOURCES + "/RT_Unlit.mat", "Unlit/Color");
            CrearMaterial(RESOURCES + "/RT_Transparente.mat", "Sprites/Default");
        }

        static void CrearMaterial(string ruta, string shader)
        {
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogWarning("[Rogue Tower] No encuentro el shader " + shader); return; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) AssetDatabase.CreateAsset(new Material(sh), ruta);
            else if (m.shader != sh) { m.shader = sh; EditorUtility.SetDirty(m); }
        }

        static void CrearEscena(bool forzar)
        {
            bool existe = File.Exists(ESCENA);
            if (!existe)
            {
                if (EditorSceneManager.GetActiveScene().isDirty) return; // no tocar el trabajo sin guardar
                Carpeta(Path.GetDirectoryName(ESCENA).Replace('\\', '/'));
                var escena = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(escena, ESCENA);
            }
            var lista = EditorBuildSettings.scenes;
            bool enLista = false;
            foreach (var s in lista) if (s.path == ESCENA) enLista = true;
            if (!enLista)
            {
                var nueva = new EditorBuildSettingsScene[lista.Length + 1];
                nueva[0] = new EditorBuildSettingsScene(ESCENA, true);
                Array.Copy(lista, 0, nueva, 1, lista.Length);
                EditorBuildSettings.scenes = nueva;
            }
            if ((!existe || forzar) && EditorSceneManager.GetActiveScene().path != ESCENA && !EditorSceneManager.GetActiveScene().isDirty)
                EditorSceneManager.OpenScene(ESCENA);
        }
    }
}
