using UnityEditor;
namespace Vicana.Editor
{
    public sealed class VicanaCardImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Vicana/Resources/Vicana/Cards/")) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Default;
            texture.mipmapEnabled = false;
            texture.isReadable = false;
            texture.maxTextureSize = 1024;
            texture.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
