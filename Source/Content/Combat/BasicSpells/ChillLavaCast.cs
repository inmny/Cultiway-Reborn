using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出贴地的短水团，碰到点选格时调用一次原版岩浆冷却。</summary>
/// <param name="order">正式点选提供的目标与世界许可。</param>
/// <param name="repeat">第一拍确认降温后是否在同一格补送一团水。</param>
/// <param name="appearance">本阵位的水脊和蒸汽外观。</param>
internal sealed class ChillLavaCast(ActiveAbilityTarget order, bool repeat = false, SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChillLava", "element_root/water",
        Cost, Range, 0f, target => new ChillLavaCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#a0dde9")
        {
            DistinctTiles = true,
            TileCentre = true,
            Release = GatherTime,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, _) => new ChillLavaCast(aim, part.Slot.Power == 2f, look),
        },
    };

    /// <summary>正式登记与地块许可共用的能力编号。</summary>
    internal const string AbilityId = "basic.chill_lava";

    /// <summary>消耗的灵力与离目标格心的最远距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>聚水、行进、成功退场和空收的世界秒数。</summary>
    internal const float GatherTime = .16f, TravelTime = .28f, SettleTime = .58f, GrandSettleTime = .88f, EmptyTime = .12f;

    /// <summary>点选格、受理时的岩浆级别与格心。</summary>
    private Vector2Int cell;
    private TileTypeBase initial;
    private Vector2 centre;

    /// <summary>出手来向、出手点与水团停止处。</summary>
    private Vector2 direction;
    private Vector3 hand, stop;

    /// <summary>本次画层，以及实际出手和结束接触的时点。</summary>
    private ChillLavaDrawing drawing;
    private float releasedAt = -1f, resolvedAt = -1f;

    /// <summary>第二拍的起始时点，以及首拍实际留下的地表。</summary>
    private float beatStartedAt;
    private TileType nextLava;

    /// <summary>真实冷却后读回的格子结果。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>一次原版冷却的实际格子与前后地表。</summary>
    /// <param name="tile">冷却后读回的同一格。</param>
    /// <param name="before">触地前的原版岩浆。</param>
    internal readonly struct TileReceipt(WorldTile tile, TileTypeBase before)
    {
        /// <summary>原版格号与地图坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>冷却前的岩浆和冷却后的实读地表。</summary>
        public readonly string Before = before.id;
        public readonly string After = tile.Type.id;
    }

    /// <summary>支付前只接受近处有冷却余地的原版岩浆点选。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选与世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanCool(source, tile, target.WorldScope);
    }

    /// <summary>复用原版最低级的凝固条件，其余级别依原版冷却链退一级。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    private static bool CanCool(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanCoolTile(tile, scope) && ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanCoolTile(WorldTile tile, ConstructionWorldScope scope)
    {
        if (!GeneralSettings.EnableSkillSystems || tile?.Type is not TileType type ||
            (type != TileLibrary.lava0 && type != TileLibrary.lava1 &&
             type != TileLibrary.lava2 && type != TileLibrary.lava3))
            return false;

        if (type == TileLibrary.lava0 && (WorldLawLibrary.world_law_forever_lava.isEnabled() ||
                                        WorldLawLibrary.world_law_gaias_covenant.isEnabled()))
            return false;

        return scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>记住点选时的地面，从人物前方聚水。</summary>
    /// <param name="input">正式入口交付的点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = Vector2Int.FloorToInt(input.Target);
        centre = (Vector2)cell + Actor.sprite_offset;
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        initial = tile?.Type;
        Aim();
        drawing = Own(new ChillLavaDrawing(Root, centre, unchecked((int)Id), appearance));
        Note("淬岩聚水", hand, 0f, EffectEventKind.Preparing, tile?.tile_id ?? 0);
    }

    /// <summary>先聚水再行进。每次推进先核对原格，触地后只推进退场画面。</summary>
    /// <param name="elapsed">受理后实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        if (resolvedAt < 0f)
        {
            if (releasedAt < 0f) Aim();

            float travel = releasedAt < 0f ? 0f : Mathf.Clamp01((elapsed - releasedAt) / TravelTime);
            Vector3 water = WaterPoint(travel);
            if (tile?.Type != initial || !CanCool(Source, tile, order.WorldScope))
            {
                ResolveEmpty(water, elapsed, tile);
            }
            else if (releasedAt < 0f)
            {
                if (elapsed - beatStartedAt >= GatherTime)
                {
                    releasedAt = elapsed;
                    Note("淬岩送出", hand, elapsed, EffectEventKind.Released, tile.tile_id);
                }
                drawing.Gather(hand, direction, Mathf.Clamp01((elapsed - beatStartedAt) / GatherTime));
                return;
            }
            else if (travel < 1f)
            {
                drawing.Approach(water, direction, travel);
                return;
            }
            else
            {
                Cool(tile, elapsed);
            }
        }

        float age = elapsed - resolvedAt;
        float settleTime = appearance.Target > 1f ? GrandSettleTime : SettleTime;
        if (age >= (Receipt.HasValue ? settleTime : EmptyTime))
        {
            if (nextLava != null && tile?.Type == nextLava && CanCool(Source, tile, order.WorldScope))
            {
                initial = nextLava;
                nextLava = null;
                Receipt = null;
                beatStartedAt = elapsed;
                releasedAt = resolvedAt = -1f;
                Aim();
                drawing.ClearCrust();
                drawing.Gather(hand, direction, 0f);
                Note("淬岩复聚", hand, elapsed, EffectEventKind.Preparing, tile.tile_id);
                return;
            }

            Note("淬岩收尽", stop, elapsed, EffectEventKind.Completed, tile?.tile_id ?? 0);
            Complete();
        }
        else if (Receipt is { } cooled)
        {
            drawing.Settle(direction, age, tile?.Type.id == cooled.After);
        }
        else
        {
            drawing.Empty(stop, direction, age);
        }
    }

    /// <summary>聚水时跟随人物，固定短水团出手的来向与低位起点。</summary>
    private void Aim()
    {
        Vector2 delta = centre - Source.current_position;
        direction = delta.sqrMagnitude > .0001f ? delta.normalized : Source.flip ? Vector2.right : Vector2.left;
        Vector2 ahead = Source.current_position + direction * Mathf.Min(.34f, delta.magnitude * .55f);
        hand = new Vector3(ahead.x, ahead.y, .30f);
    }

    /// <summary>水团前半段低飞，末段压到真正的地面接触点。</summary>
    /// <param name="travel">从离手到触地的比例。</param>
    private Vector3 WaterPoint(float travel)
    {
        Vector2 point = Vector2.Lerp(hand, centre, travel * (1.2f - .2f * travel));
        float height = hand.z * (1f - travel * travel);
        return new Vector3(point.x, point.y, height);
    }

    /// <summary>确认接触，再调用一次原版冷却，以同一格的回读结果开启暗壳与蒸汽。</summary>
    /// <param name="tile">本次实际接触的原版格。</param>
    /// <param name="elapsed">水团实际触地的世界秒数。</param>
    private void Cool(WorldTile tile, float elapsed)
    {
        TileTypeBase before = tile.Type;
        TileType expected = string.IsNullOrEmpty(before.lava_decrease)
            ? before.increase_to
            : AssetManager.tiles.get(before.lava_decrease);

        Note("淬岩水团触熔面", centre, elapsed, EffectEventKind.Contact, tile.tile_id);
        LavaHelper.coolDownLava(tile);
        if (tile.Type == before || tile.Type != expected)
        {
            ResolveEmpty(centre, elapsed, tile);
            return;
        }

        resolvedAt = elapsed;
        stop = centre;
        Receipt = new TileReceipt(tile, before);
        drawing.ReadSurface(tile.getColor());
        Note("淬岩地格降温", centre, elapsed, EffectEventKind.WorldResult, tile.tile_id, 1f);
        if (tile.Type == TileLibrary.hills)
        {
            Note("淬岩结丘", centre, elapsed, EffectEventKind.WorldResult, tile.tile_id, 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, 1f);
        }
        else if (repeat && beatStartedAt == 0f && CanCool(Source, tile, order.WorldScope))
        {
            nextLava = expected;
        }
    }

    /// <summary>在水团当时所在的位置空收，熔面没有成功反馈。</summary>
    /// <param name="point">空收时水团的真实位置与高度。</param>
    /// <param name="elapsed">发现失效的时点。</param>
    /// <param name="tile">原点选格。</param>
    private void ResolveEmpty(Vector3 point, float elapsed, WorldTile tile)
    {
        resolvedAt = elapsed;
        stop = point;
        Note("淬岩空收", point, elapsed, EffectEventKind.WorldResult, tile?.tile_id ?? 0);
    }

    /// <summary>向实录交付本次阶段的世界时点、格号、坐标与高度。</summary>
    /// <param name="phase">本次事件名。</param>
    /// <param name="point">事件的地图位置与高度。</param>
    /// <param name="elapsed">受理后经过的秒数。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="tileId">相关原版格号。</param>
    /// <param name="strength">已确认冷却的格数。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, int tileId,
        float strength = 0f) =>
        Report(phase, point, elapsed, direction, target: tileId, height: point.z, kind: kind, strength: strength);
}
