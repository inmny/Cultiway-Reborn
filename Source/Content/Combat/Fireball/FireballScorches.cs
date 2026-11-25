using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Persistence;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>记录火球造成的焦痕。着火和消退仍由原版处理。</summary>
internal static class FireballScorches
{
    private static readonly HashSet<WorldTile> Tiles = new();

    internal static void Initialize()
    {
        ModClass.I.WorldSaves.WorldCleared += Tiles.Clear;
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, Archive>(
            "fireball_scorches", "火球术焦痕", 1, _ => Capture(), Restore,
            archive =>
            {
                if (archive.Tiles == null) throw new InvalidDataException("缺少火球术焦痕记录");
            }));
    }

    internal static void Mark(WorldTile tile)
    {
        tile.setBurnedStage(System.Math.Max(tile.burned_stages, 5));
        World.world.burned_layer.setTileDirty(tile);
        Tiles.Add(tile);
    }

    private static Archive Capture()
    {
        Tiles.RemoveWhere(tile => tile.burned_stages <= 0);
        if (Tiles.Count == 0) return null;
        var archive = new Archive();
        foreach (WorldTile tile in Tiles)
            archive.Tiles.Add(new Scorch { X = tile.pos.x, Y = tile.pos.y, Stage = tile.burned_stages });
        return archive;
    }

    private static void Restore(MapBox map, Archive archive)
    {
        foreach (var record in archive.Tiles)
        {
            WorldTile tile = map.GetTileSimple(record.X, record.Y);
            if (record.Stage is < 1 or > 15 || tile == null || tile.Type.liquid || tile.Type.block || tile.Type.lava)
                continue;
            tile.setBurnedStage(record.Stage);
            map.burned_layer.setTileDirty(tile);
            Tiles.Add(tile);
        }
    }

    private sealed class Archive
    {
        public List<Scorch> Tiles = new();
    }

    private struct Scorch
    {
        public int X, Y, Stage;
    }
}
