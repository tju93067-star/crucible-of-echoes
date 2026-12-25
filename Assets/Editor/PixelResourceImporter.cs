#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Resources/Heroes 与 Resources/UI 下的像素图统一导入设置：点采样、不压缩、按用途设置九宫格与脚底轴心；版画立绘用平滑采样；配乐压缩为 Vorbis。</summary>
public class PixelResourceImporter : AssetPostprocessor
{
    /// <summary>改了导入规则就加一，Unity 会自动重新导入旧图。</summary>
    public override uint GetVersion() => 5;

    private void OnPreprocessTexture()
    {
        bool hero = assetPath.Contains("/Resources/Heroes/");
        bool ui = assetPath.Contains("/Resources/UI/");
        bool weapon = assetPath.Contains("/Resources/Weapons/");
        bool rig = assetPath.Contains("/Resources/Rigs/");
        bool living = assetPath.Contains("/Resources/Portraits/");
        bool abyss = assetPath.Contains("/Resources/Abyss/"); // 房间底下的远景：四方连续，缩小时不闪
        bool mark = assetPath.Contains("/Resources/Marks/"); // 炉印卡面
        if (!hero && !ui && !weapon && !rig && !living && !abyss && !mark) return;

        var ti = (TextureImporter)assetImporter;
        if (rig || living || abyss || mark)
        {
            // 部件图集：每个像素已放大四倍，用双线性采样，转动时边缘不闪；动态立绘带多级纹理
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = !abyss && !mark;
            ti.filterMode = living || abyss || mark ? FilterMode.Trilinear : FilterMode.Bilinear;
            ti.mipmapEnabled = living || abyss || mark;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; // BC7：像素图几乎看不出差别，显存只要四分之一
            ti.maxTextureSize = 4096;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = abyss ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            return;
        }
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        bool portrait = hero && assetPath.Contains("portrait");
        ti.filterMode = portrait ? FilterMode.Trilinear : (weapon ? FilterMode.Bilinear : FilterMode.Point); // 武器会转动，像素已放大四倍
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = portrait;
        ti.npotScale = TextureImporterNPOTScale.None;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        if (hero && !portrait)
        {
            s.spritePixelsPerUnit = 34f;
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = new Vector2(0.5f, 0.40f);
        }
        else if (weapon)
        {
            s.spritePixelsPerUnit = 128f;
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = new Vector2(0.24f, 0.5f);
        }
        else if (ui && assetPath.Contains("/ic_"))
        {
            s.spritePixelsPerUnit = 96f;
            if (assetPath.Contains("ic_plate")) s.spriteBorder = new Vector4(12f, 12f, 12f, 12f);
        }
        else if (ui && assetPath.Contains("/ui_"))
        {
            s.spritePixelsPerUnit = 50f;
            s.spriteBorder = new Vector4(10f, 10f, 10f, 10f);
        }
        ti.SetTextureSettings(s);
    }

    private void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/Resources/Music/")) return;
        var ai = (AudioImporter)assetImporter;
        ai.loadInBackground = false;
        AudioImporterSampleSettings s = ai.defaultSampleSettings;
        s.loadType = AudioClipLoadType.CompressedInMemory;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.7f;
        s.preloadAudioData = true;
        ai.defaultSampleSettings = s;
    }
}
#endif
