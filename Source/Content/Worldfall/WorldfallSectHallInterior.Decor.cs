#if S3COND2_WORLDFALL
using System;
using System.IO;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>给室内挂画接入固定彩色画面，沿用已经读取的各部件贴图坐标。</summary>
    /// <param name="roomModel">已经接好木纹的室内模型。</param>
    private static void ApplyHallDecor(MeshModel roomModel)
    {
        string surface = roomModel.Info("cultiway_decor_surface");
        if (surface == null) return;
        string[] slots = roomModel.Info("cultiway_decor_tiles").Split(',');
        int oldMapCount = roomModel.Textures.Length;
        Array.Resize(ref roomModel.Textures, oldMapCount + slots.Length);

        using BinaryReader reader = new(new MemoryStream(Convert.FromBase64String(surface), writable: false));
        for (int i = 0; i < slots.Length; i++)
        {
            string slot = slots[i];
            int width = reader.ReadInt32(), height = reader.ReadInt32();
            if (width is <= 0 or > 512 || height is <= 0 or > 512)
                throw new InvalidDataException("宗门大殿挂画的纹理尺寸不正确：" + slot);
            uint[] pixels = new uint[width * height];
            for (int pixel = 0; pixel < pixels.Length; pixel++) pixels[pixel] = reader.ReadUInt32();
            MeshTexture art = new() { Name = slot, Pixels = pixels, Width = width, Height = height };
            MeshTextures.Ready(art, pixels, width, height);
            roomModel.Textures[oldMapCount + i] = art;
            roomModel.SlotTexture[roomModel.SlotIndex(slot)] = oldMapCount + i;
        }
    }
}
#endif
