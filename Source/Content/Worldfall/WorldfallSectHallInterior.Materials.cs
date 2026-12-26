#if S3COND2_WORLDFALL
using System;
using System.IO;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    private static void ApplyHallWood(MeshModel roomModel)
    {
        string surface = roomModel.Info("cultiway_wood_surface");
        if (surface == null) return;
        using BinaryReader reader = new(new MemoryStream(Convert.FromBase64String(surface), writable: false));
        roomModel.Textures = [WorldfallHallSurfaces.ReadShadeTexture(reader, "sect_hall_wood_grain")];
        roomModel.SlotTexture = new int[roomModel.SlotNames.Length];
        for (int i = 0; i < roomModel.SlotTexture.Length; i++) roomModel.SlotTexture[i] = -1;
        foreach (string slot in roomModel.Info("cultiway_wood_slots").Split(','))
            roomModel.SlotTexture[roomModel.SlotIndex(slot)] = 0;

        foreach (MeshPart part in roomModel.Parts)
            WorldfallHallSurfaces.ReadPartUv(reader, part);
    }
}
#endif
