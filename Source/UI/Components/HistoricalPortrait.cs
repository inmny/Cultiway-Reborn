using Cultiway.Content.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>只为故人志和已留存的异象提供旧像，人物志始终显示在场生物。</summary>
internal static class HistoricalPortrait
{
    /// <summary>故人志按留存的肤色和衣染绘制旧像，贴图由当前页面持有。</summary>
    internal static Texture2D Paint(bool female, int phenotypeIndex, int shade, Color dye)
    {
        var pixels = PaintPixels(female,phenotypeIndex,shade,dye);
        if (pixels == null) return null;
        var texture = new Texture2D(512, 224, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>卷内整幅或世界中单帧投影共用衣染，不为单帧上传临时纹理。</summary>
    internal static Color32[] PaintPixels(bool female, int phenotypeIndex, int shade, Color dye)
    {
        var figure = UiResources.GetSprite(UiInk.Folder + (female ? "scholar_f" : "scholar_m"));
        var phenotype = AssetManager.phenotype_library.getAssetByPhenotypeIndex(phenotypeIndex);
        if (figure == null || phenotype == null) return null;
        Color32 skin = phenotype.colors[Mathf.Clamp(shade, 0, phenotype.colors.Length - 1)];
        // 读取整幅图集，透明边缘也属于帧。Unity 会裁短 sprite.textureRect。
        var source = figure.texture;
        if (!source.isReadable || source.width != 512 || source.height != 224) return null;
        var pixels = source.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            if (pixel.a == 0) continue;
            int tone = pixel.r << 16 | pixel.g << 8 | pixel.b;
            if (tone is 0xffd195 or 0xffbb83 or 0xffdfac or 0xbd704f or 0xffc58c)
                pixels[i] = Color32.Lerp(pixel, skin, tone == 0xbd704f ? .35f : .76f);
            if (tone is 0x217374 or 0x6ba295 or 0x154758 or 0x85bcb3)
                pixels[i] = Color32.Lerp(pixel, dye, .34f);
        }
        return pixels;
    }

    /// <summary>旧像与原身共用装备帧、染色和握持角度。</summary>
    internal static void BindWeapon(Image target, EquipmentAsset asset, ColorAsset color)
    {
        target.sprite = EquippedWeaponVisualService.ResolveSprite(asset, color);
        target.enabled = target.sprite != null;
        if (target.enabled)
            target.rectTransform.localRotation = Quaternion.Euler(0, 0, 65 + EquippedWeaponVisualService.ResolveSpriteAngle(target.sprite));
    }

    /// <summary>站立与盘坐各占图集两行。</summary>
    internal static Rect PoseFrame(int frame) => new(frame % 8 / 8f, (3 - frame / 8) / 4f, 1 / 8f, 1 / 4f);

    internal static void PaintPose(RawImage painting, float time, bool sitting, ref int paintedFrame)
    {
        if (!painting.enabled) return;
        int frame = Mathf.FloorToInt(time * 5) % 16 + (sitting ? 16 : 0);
        if (frame == paintedFrame) return;
        paintedFrame = frame;
        painting.uvRect = PoseFrame(frame);
    }
}
