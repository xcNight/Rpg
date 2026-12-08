// 自製美術圖與聲音的匯入設定，不必手動一張張調：
// - Resources/Art/ 的 PNG：像素風需要的格式（點取樣不模糊、不壓縮、不產生縮圖、保留原尺寸）。
// - Resources/Audio/music/：串流播放（不整首解壓進記憶體；一首 3 分鐘的音樂解壓後約 30 MB，手機吃不消）。
// - Resources/Audio/sfx/：短音效載入時解壓，播放沒有延遲。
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

        void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/BorderLord/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            bool music = path.Contains("/Audio/music/");
            var s = ai.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.quality = music ? 0.6f : 0.7f;
            ai.defaultSampleSettings = s;
            ai.loadInBackground = music;
        }
    }
}
