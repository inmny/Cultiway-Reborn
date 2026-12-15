using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Combat;

/// <summary>随世界保存正式战斗造成的焦痕，沿用原版的消退。</summary>
internal static class CombatScorches
{
    private static readonly HashSet<WorldTile> Tiles = new();

    internal static void Initialize()
    {
        ModClass.I.WorldSaves.WorldCleared += Tiles.Clear;
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, Archive>(
            "fireball_scorches", "战斗焦痕", 2, _ => Capture(), Restore,
            archive =>
            {
                if (archive.Tiles == null) throw new InvalidDataException("缺少战斗焦痕记录");
            }, migrations: new ISaveMigration[] { new ScorchesV1ToV2() }));
    }

    /// <summary>提高原版的烤焦程度，已有更深焦痕时保留该程度。</summary>
    /// <param name="tile">本次受影响的地块。</param>
    /// <param name="stage">本次造成的原版焦痕等级。</param>
    /// <returns>实际新增的焦痕等级。</returns>
    internal static int Mark(WorldTile tile, int stage = 5)
    {
        if (!SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Surface) || SkillV4.WorldInfluence.Protected(tile) ||
            tile.Type.road && !SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Roads)) return 0;
        int before = tile.burned_stages;
        if (stage <= before) return 0;
        Tiles.Add(tile);
        tile.setBurnedStage(stage);
        World.world.burned_layer.setTileDirty(tile);
        return tile.burned_stages - before;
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

    /// <summary>旧记录和雷灼记录统一按位置和原版烧焦阶段读回。</summary>
    private sealed class ScorchesV1ToV2 : ISaveMigration
    {
        public int FromVersion => 1;
        public JObject Apply(JObject data) => data;
    }
}
