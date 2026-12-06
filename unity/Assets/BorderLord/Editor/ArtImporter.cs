// 自製美術圖的匯入設定：放進 Assets/BorderLord/Resources/Art/ 的 PNG 會自動設成像素風需要的格式
// （點取樣不模糊、不壓縮、不產生縮圖、保留原尺寸），不必手動一張張調。
using UnityEditor;
using UnityEngine;

namespace BorderLord.EditorTools
{
    public sealed class ArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/BorderLord/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            // 讀地面與牆的圖時要逐點取色
            ti.isReadable = true;
        }
    }
}
