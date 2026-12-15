using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Combat;

/// <summary>随世界保存正式战斗造成的焦痕，沿用原版的消退。</summary>
internal static class CombatScorches
{
    private static readonly HashSet<WorldTile> Tiles = new();
    /// <summary>普通火烧和雷灼共用原版焦痕等级，雷灼另有自己的显示。</summary>
    private static readonly HashSet<WorldTile> Lightning = new();

    internal static void Initialize()
    {
        ModClass.I.WorldSaves.WorldCleared += Clear;
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, Archive>(
            "fireball_scorches", "战斗焦痕", 2, _ => Capture(), Restore,
            archive =>
            {
                if (archive.Tiles == null) throw new InvalidDataException("缺少战斗焦痕记录");
            }, migrations: new ISaveMigration[] { new ScorchesV1ToV2() }));
    }

    /// <summary>换世界时回收上一张图的焦痕数据和地表资源。</summary>
    private static void Clear()
    {
        LightningScorchLayer.Clear();
        Lightning.Clear();
        Tiles.Clear();
    }

    /// <summary>提高原版的烤焦程度，已有更深焦痕时保留该程度。</summary>
    /// <param name="tile">本次受影响的地块。</param>
    /// <param name="stage">本次造成的原版焦痕等级。</param>
    /// <param name="lightning">余留的是雷灼外观。</param>
    /// <returns>实际新增的焦痕等级。</returns>
    internal static int Mark(WorldTile tile, int stage = 5, bool lightning = false)
    {
        if (!SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Surface) || SkillV4.WorldInfluence.Protected(tile) ||
            tile.Type.road && !SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Roads)) return 0;
        int before = tile.burned_stages;
        if (before <= 0) Lightning.Remove(tile);
        Tiles.Add(tile);
        if (stage > before) tile.setBurnedStage(stage);
        World.world.burned_layer.setTileDirty(tile);
        if (lightning && tile.burned_stages > before)
        {
            Lightning.Add(tile);
            LightningScorchLayer.Track(World.world, tile);
        }
        return tile.burned_stages - before;
    }

    /// <summary>雷灼显示只反映仍然存在的实际痕迹。</summary>
    internal static int VisibleLightningStage(WorldTile tile) => tile != null && Lightning.Contains(tile) &&
        !tile.Type.liquid && !tile.Type.block && !tile.Type.lava && !tile.isTemporaryFrozen() ? tile.burned_stages : 0;

    private static Archive Capture()
    {
        Tiles.RemoveWhere(tile => tile.burned_stages <= 0);
        Lightning.RemoveWhere(tile => !Tiles.Contains(tile));
        if (Tiles.Count == 0) return null;
        var archive = new Archive();
        foreach (WorldTile tile in Tiles)
            archive.Tiles.Add(new Scorch { X = tile.pos.x, Y = tile.pos.y, Stage = tile.burned_stages, Lightning = Lightning.Contains(tile) });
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
            if (record.Lightning)
            {
                Lightning.Add(tile);
                LightningScorchLayer.Track(map, tile);
            }
        }
    }

    private sealed class Archive
    {
        public List<Scorch> Tiles = new();
    }

    private struct Scorch
    {
        public int X, Y, Stage;
        public bool Lightning;
    }

    /// <summary>旧版记录按原来的火烧焦痕显示，原坐标和等级原样保留。</summary>
    private sealed class ScorchesV1ToV2 : ISaveMigration
    {
        public int FromVersion => 1;
        public JObject Apply(JObject data) => data;
    }
}
