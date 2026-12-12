// Ajustes de importación de los modelos de enemigos (Art/Enemigos/Resources/Enemigos/*.fbx):
//  - animación Legacy (el juego la controla a mano con el componente Animation, sin Animator ni controllers),
//  - clips con nombre corto (idle, andar, golpe, muerte) y en bucle los de andar/idle,
//  - sin cámaras ni luces.
// Los FBX salen de unity/Herramientas/preparar_enemigos.py (Blender).
using UnityEditor;
using UnityEngine;

namespace RogueTower.Editor
{
    public class ImportarEnemigos : AssetPostprocessor
    {
        static bool EsEnemigo(string ruta) => ruta.Replace('\\', '/').Contains("/Art/Enemigos/") && ruta.ToLowerInvariant().EndsWith(".fbx");

        void OnPreprocessModel()
        {
            if (!EsEnemigo(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.importAnimation = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        }

        void OnPreprocessAnimation()
        {
            if (!EsEnemigo(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                var corto = NombreCorto(c.name);
                c.name = corto;
                bool bucle = corto == "andar" || corto == "idle";
                c.loopTime = bucle;
                c.wrapMode = bucle ? WrapMode.Loop : WrapMode.ClampForever;
            }
            mi.clipAnimations = clips;
        }

        // Los clips de Blender llegan como "Armature|andar" o "Armature|Armature|andar"
        public static string NombreCorto(string n)
        {
            int i = n.LastIndexOf('|');
            return i >= 0 ? n.Substring(i + 1) : n;
        }
    }
}
