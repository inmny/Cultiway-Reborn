using System;
using System.Collections.Generic;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按实际作用独立授权。主动治理不占用战斗破坏额度。</summary>
[Flags]
public enum WorldImpact
{
    None = 0, Marks = 1, Surface = 2, Fire = 4, Spread = 8, Freeze = 16, Wet = 32, Pollution = 64,
    Trees = 128, Herbs = 256, Crops = 512, Minerals = 1024, Energy = 2048, Direct = 4096, Collateral = 8192,
    Allies = 16384, Roads = 32768, Devices = 65536, Relief = 131072, Mountains = 262144, Coast = 524288,
    Recover = 1048576, Cities = 2097152, Sects = 4194304, Biomes = 8388608, Lava = 16777216,
    Fill = 33554432, Rain = 67108864
}

/// <summary>当前存档的术法规则，首次载入没有资料的地图时按轻度保护。</summary>
public sealed class WorldImpactRules
{
    public WorldImpact Allowed;
    public float Strength = 1f, Radius = 12f, Recovery = 1f, Threshold = 1.65f;
    public int Levels = 1;

    /// <summary>生成独立设置，切换预设时同时重置数值。</summary>
    public static WorldImpactRules Preset(int index)
    {
        const WorldImpact light = WorldImpact.Marks | WorldImpact.Surface | WorldImpact.Wet | WorldImpact.Direct |
            WorldImpact.Recover | WorldImpact.Cities | WorldImpact.Sects;
        const WorldImpact natural = light | WorldImpact.Fire | WorldImpact.Trees | WorldImpact.Energy | WorldImpact.Minerals |
            WorldImpact.Rain | WorldImpact.Freeze | WorldImpact.Relief | WorldImpact.Mountains | WorldImpact.Collateral | WorldImpact.Pollution;
        return index switch
        {
            0 => new() { Allowed = WorldImpact.Marks },
            1 => new() { Allowed = light },
            2 => new() { Allowed = natural },
            3 => new() { Allowed = (WorldImpact)((1 << 27) - 1), Strength = 1.45f, Threshold = 1.15f, Levels = 2 },
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}

/// <summary>由真实触点进入，按同一地块的当前材料、接触强度与地图许可决定世界变化。</summary>
public static partial class WorldInfluence
{
    public static WorldImpactRules Rules { get; private set; } = WorldImpactRules.Preset(2);
    public static int Contacts { get; private set; }
    public static int Changed { get; private set; }
    public static int Broken { get; private set; }
    public static int Repaired { get; private set; }
    public static bool Allows(WorldImpact flag) => (Rules.Allowed & flag) == flag;
    /// <summary>飞行生物与法术读取相同的保护区、建筑和表土权限。</summary>
    internal static bool ChangeSurface(Core.SubWorlds.Runtime.SubWorldRuntime domain, int tile, string material)
    {
        if (domain.Layer == null || !Allows(WorldImpact.Surface)) return false;
        if (domain.IsProtectedLocalTile(tile) || domain.Buildings.TryGetAtTile(tile, out _) ||
            domain.Grid.GetTile(tile).MainAssetId != "soil_high" || domain.Grid.GetTile(tile).TopAssetId == "road" ||
            domain.Layer.Doors.Exists(door => door.Tile == tile)) return false;
        var top = domain.Grid.GetTopType(tile);
        if (top == null || top.block) return false;
        var cover = material switch
        {
            Poison when Allows(WorldImpact.Pollution) => TopTileTypes.Mire,
            Fire when Allows(WorldImpact.Fire) => TopTileTypes.Cinder,
            Ice when Allows(WorldImpact.Freeze) => TopTileTypes.FrostBed,
            Water when Allows(WorldImpact.Wet) => TopTileTypes.Reef,
            Wood when Allows(WorldImpact.Recover) => TopTileTypes.MossFloor,
            _ => null
        };
        if (cover == null || top == cover) return false;
        domain.Grid.SetTile(tile, new Core.SubWorlds.Model.SubWorldTile("soil_high", cover.id));
        domain.Layer.AffectedTiles++;
        return true;
    }

    /// <summary>一次作用只打每座建筑一次。覆盖完成后统一通知寻路和视图。</summary>
    internal struct SurfaceContact(Core.SubWorlds.Runtime.SubWorldRuntime domain, Core.SubWorlds.Runtime.SubWorldCombat scene)
    {
        private HashSet<int> structures;
        private bool changed;

        internal void Apply(int tile, float power, string material, bool terrain = true)
        {
            if (domain.Buildings.TryGetAtTile(tile, out _))
            {
                if (ContactBuilding(domain, tile, power * Rules.Strength, material, ref structures) && scene != null)
                    scene.ObjectChanges++;
            }
            else if (terrain && ChangeSurface(domain, tile, material)) changed = true;
        }

        internal void Publish()
        {
            if (changed) domain.PublishTerrain();
        }
    }

    public static void Select(int index) => Rules = WorldImpactRules.Preset(index);

    /// <summary>同地图保存设置与待修复地形。换世界释放所有短时接触。</summary>
    internal static void Initialize()
    {
        WorldSpellCast.RegisterFlights();
        ModClass.I.WorldSaves.WorldCleared += Clear;
        ModClass.I.WorldSaves.WorldRestored += () => { if (!restored) Select(1); };
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, Archive>("spell_land", "术法与世界", 1,
            map => Capture(map), Restore, data =>
            {
                if (data.Rules == null || !(data.Rules.Strength >= 0 && data.Rules.Strength <= 4) ||
                    !(data.Rules.Radius >= 1 && data.Rules.Radius <= 40) || !(data.Rules.Recovery > 0 && data.Rules.Recovery <= 10) ||
                    !(data.Rules.Threshold >= .5f && data.Rules.Threshold <= 5) || data.Rules.Levels is < 1 or > 3)
                    throw new System.IO.InvalidDataException("术法环境设置超出范围");
            }));
    }

    /// <summary>保护入口和地图边界，工程另行使用原操作权限。</summary>
    internal static bool Protected(WorldTile tile) => tile?.data == null ||
        ModClass.I.SubWorldManager?.IsProtectedEntranceTile(tile) == true;

    /// <summary>施放级的地格采样。落区按实际接触体计量，地块后招从距作用中心最近的成功格起手。</summary>
    internal static void Contact(SpellEffectContext effect, in SpellGroundFootprint area,
        IReadOnlyList<GroundCoverageV4.Site> active = null, bool skim = false)
    {
        var world = (WorldSpellCast)effect.World;
        var part = effect.Part;
        if (world.Local != null && world.Local.Runtime == null || part.InTransit || world.Order.WorldScope != null || part.RemainingForce <= 0f) return;
        string material = part.Recipe.Material;
        if (string.IsNullOrEmpty(material)) return;
        // 破坏性的木质落物只传递冲击，疗愈法域才有复苏能力。
        if (material == Wood && part.Step.Shape is not GroundAreaV4.AreaShape { Friendly: true }) material = Earth;
        float scale = SpellScale.Horizontal(part.Frame.ContactSize);
        float power = Sqrt(Max(.01f, part.RemainingForce * world.EffectScale * part.Recipe.Potency)) *
            (1f + Log(Max(1f, scale), 2f) * .62f);
        if (part.Step.Shape is ISpellOverheadStrike && effect.Result.Kind == SpellEventKind.Ground)
            power *= Clamp01(effect.Result.Amount);
        if (part.Step.Shape is GroundAreaV4.AreaShape surface && surface.Provides(Water) && material == Earth)
            material = Water;
        if (world.Local?.Runtime is { } domain)
        {
            if (skim || power * Rules.Strength < Rules.Threshold) return;
            if (active == null)
            {
                var coverage = new GroundCoverageV4.Field(world, area, part.Step.FollowPermission);
                coverage.Refresh();
                active = coverage.Active;
            }
            var contact = new SurfaceContact(domain, world.Local);
            foreach (var site in active)
                if (world.Local.Contains(site.Point)) contact.Apply(world.Local.Site(site.Point), power, material);
            contact.Publish();
            return;
        }
        var changes = Apply(area, material, skim ? Min(.5f, .34f * power) : power, world.Caster,
            tile => world.Allows(tile, part.Step.FollowPermission), active,
            affectResidents: !skim && part.Step.Shape is not GroundAreaV4.AreaShape && (part.Recipe.BlastRadius != null ||
                part.Step.Shape is ISpellOverheadStrike or IWorldSpellGroundBurst),
            healing: part.Step.Shape is GroundAreaV4.AreaShape { Friendly: true });
        if (changes == null) return;
        var cells = new HashSet<Vector2Int>();
        var origin = changes[0].Point;
        foreach (var change in changes)
        {
            cells.Add(Vector2Int.FloorToInt(change.Point));
            if ((change.Point - area.Volume.Centre).sqrMagnitude < (origin - area.Volume.Centre).sqrMagnitude)
                origin = change.Point;
        }
        var actual = area.ChangedCells(cells);
        effect.Emit(new SpellEvent(SpellEventKind.TileBatch, origin, amount: changes.Count,
            subject: SpellSubject.Tile, tiles: changes, ground: actual));
        foreach (var change in changes)
            if (change.Operation is "ignite" or "extinguish")
                effect.Emit(new SpellEvent(change.Operation == "ignite" ? SpellEventKind.Ignited : SpellEventKind.Extinguished,
                    change.Point, change.TileId, 1f, subject: SpellSubject.Tile, tiles: new[] { change },
                    ground: SpellGroundFootprint.Circle(change.Point, .5f, area.Volume.Forward)));
    }

    /// <summary>实体落地或四代足迹进入同一个裁剪入口，传入活跃地格时不再扩圆。</summary>
    internal static List<SpellTileChange> Apply(in SpellGroundFootprint area, string material, float power,
        Actor source, Func<WorldTile, bool> allowed = null, IReadOnlyList<GroundCoverageV4.Site> active = null,
        bool affectResidents = true, bool healing = false)
    {
        if (power <= 0f || World.world == null) return null;
        Autonomy.PopulationRegister.Incident incident = null;
        List<SpellTileChange> changes = null;
        if (area.Pieces == null)
            ApplyPiece(area, active, null, null);
        else
        {
            var visited = new HashSet<Vector2Int>();
            HashSet<Vector2Int> eligible = null;
            if (active != null)
            {
                eligible = new();
                foreach (var site in active) eligible.Add(site.Cell);
            }
            foreach (var piece in area.Pieces) ApplyPiece(piece, null, visited, eligible);
        }
        incident?.Commit();
        return changes;

        void ApplyPiece(in SpellGroundFootprint piece, IReadOnlyList<GroundCoverageV4.Site> sites,
            HashSet<Vector2Int> visited, HashSet<Vector2Int> eligible)
        {
            Vector2 centre = piece.Volume.Centre;
            var axis = piece.Volume.Forward;
            var half = piece.Volume.Half;
            var side = Vector2.Perpendicular(axis);
            bool round = piece.Volume.Round;
            if (sites == null && piece.Cells == null)
            {
                var field = new GroundCoverageV4.Field(piece, allowed ?? (_ => true),
                    GroundCoverageV4.Surface.OpenAir, includeRim: true);
                field.Refresh();
                sites = field.Active;
            }
            // 已确认的边缘格和窄带按原集合执行，禁止再用格心或隔格抽样筛第二遍。
            if (sites != null)
                foreach (var site in sites) ApplyCell(site.Cell, site.Point);
            else
                foreach (var cell in piece.Cells) ApplyCell(cell, (Vector2)cell + Vector2.one * .5f);

            void ApplyCell(Vector2Int cell, Vector2 point)
            {
                if (eligible?.Contains(cell) == false || visited?.Add(cell) == false) return;
                var tile = World.world.GetTile(cell.x, cell.y);
                if (Protected(tile) || allowed?.Invoke(tile) == false) return;
                Vector2 delta = point - centre;
                float x = Abs(Vector2.Dot(delta, side)) / Max(.5f, half.x);
                float y = Abs(Vector2.Dot(delta, axis)) / Max(.5f, half.y);
                float distance = Clamp01(round ? Sqrt(x * x + y * y) : Max(x, y));
                float variation = PixelFx.PixelMotion.Noise(cell.x * 79 + cell.y * 31, 75);
                float intensity = power * (1f - .38f * distance * distance) * (.94f + .12f * variation);
                if (affectResidents && source != null && tile.zone?.city != null && (healing || Allows(WorldImpact.Collateral | WorldImpact.Cities)))
                    (incident ??= new(source, healing, fire: material == Fire)).Touch(tile, intensity);
                var before = new SurfaceSnapshot(tile);
                string result = React(tile, material, intensity, delta, axis, source);
                if (result == null) return;
                Changed++;
                (changes ??= new()).Add(new SpellTileChange(tile.tile_id, GroundCoverageV4.Centre(tile), result,
                    before.ToString(), new SurfaceSnapshot(tile).ToString()));
            }
        }
    }

    /// <summary>只为成功回执格式化前后状态。掠空、无效和受保护的接触没有字符串分配。</summary>
    private readonly struct SurfaceSnapshot(WorldTile tile)
    {
        private readonly string type = tile.Type.id;
        private readonly int scorch = tile.burned_stages, health = tile.building?.getHealth() ?? 0;
        private readonly bool fire = tile.isOnFire() || Burning(tile), frost = tile.isFrozen();
        private readonly bool wet = WetSurface.Contains(World.world, tile);
        public override string ToString() => $"{type}/{scorch}/{fire}/{frost}/{wet}/{health}";
    }
}
