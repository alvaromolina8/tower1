// Importación de Art/Torres (modelos de torres y castillo hechos con unity/Blender/arte_torres.py):
// la paleta va sin compresión ni mipmaps para que los colores lisos no se mezclen con los vecinos.
using UnityEditor;
using UnityEngine;

namespace RogueTower.Editor
{
    public class ImportadorArteTorres : AssetPostprocessor
    {
        const string CARPETA = "/Art/Torres/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains(CARPETA)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
        }
    }
}
