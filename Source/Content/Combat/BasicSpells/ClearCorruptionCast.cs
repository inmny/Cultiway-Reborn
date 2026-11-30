using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将一片清光送到选定的腐化低土，触地时洗回原版草皮。</summary>
/// <param name="site">受理时选中的原版地格。</param>
/// <param name="scope">本次施放的改地许可。</param>
/// <param name="needsGrassEdge">是否必须从朝向施术者的草边接着清洗。</param>
/// <param name="appearance">只改变折光画法及成功后的收光时长。</param>
internal sealed class ClearCorruptionCast(WorldTile site, ConstructionWorldScope scope, bool needsGrassEdge = false,
    SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClearCorruption", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ebdc9d")
        {
            DistinctTiles = true,
            Release = ReleaseAt,
            Effect = ContactAt,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, look, _) => SelectTile(input.Source, aim) is { } tile
                ? new ClearCorruptionCast(tile, aim.WorldScope, part.Slot.Primary, look) : null,
        },
    };

    /// <summary>登记编号、灵力消耗和点选格心的最远距离。</summary>
    internal const string AbilityId = "basic.clear_corruption";
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>出手、触地、成功收光和空收所用的世界秒数。</summary>
    internal const float ReleaseAt = .13f, ContactAt = .37f, ClearFor = .33f, EmptyFor = .14f;

    /// <summary>巨相在确认还草后保留一段翻卷、展开和回落的时间。</summary>
    private const float GrandClearFor = 1.26f;

    /// <summary>只在放大配方给每片清光画出完整翻折。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>锁定原格及其改地时点。</summary>
    private readonly WorldTile tile = site;
    private readonly double originalChange = site.timestamp_type_changed;

    /// <summary>光片从手边送到选定格的近缘，收势仍用实际停下的位置。</summary>
    private Vector3 launch, tip, ground;
    private Vector2 direction;
    /// <summary>要沿草边推进时，锁定光片来向一侧的相邻格。</summary>
    private Vector2Int grassEdge;
    private ClearCorruptionDrawing drawing;
    private bool released, cleared;
    private float resolvedAt = -1f;

    /// <summary>付费前检查点选距离、原版腐化低土和改地许可。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">地图点选及可选的任务边界。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>共用施法入口为完全符合条件的一格建立施放。</summary>
    /// <param name="input">共用入口提供的施术者。</param>
    /// <param name="target">本次点选和改地许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        SelectTile(input.Source, target) is { } tile ? new ClearCorruptionCast(tile, target.WorldScope) : null;

    /// <summary>以地块中心量距，并固定本次作用的原版地格。</summary>
    /// <param name="source">用于量距的人物。</param>
    /// <param name="target">地图点选及改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)cell + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;

        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return CanWash(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>只接受原版低土上仍露出的腐化表层，检查冻火、建筑和改地许可。</summary>
    /// <param name="tile">待洗的原版地格。</param>
    /// <param name="scope">当前的实际世界许可。</param>
    private static bool CanWash(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.corruption_low &&
        tile.Type == TopTileLibrary.corruption_low && !tile.isFrozen() && !tile.isOnFire() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>取近缘触点，沿真实来向在手边聚光。</summary>
    /// <param name="input">同格点选时使用的备用朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 centre = (Vector2)tile.pos + Actor.sprite_offset;
        direction = (centre - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        if (needsGrassEdge)
        {
            grassEdge = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
                ? new Vector2Int(direction.x > 0f ? -1 : 1, 0)
                : new Vector2Int(0, direction.y > 0f ? -1 : 1);
        }
        float edge = .43f / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
        ground = centre - direction * edge;
        drawing = Own(new ClearCorruptionDrawing(Root, centre, (Vector2)ground, direction, IsGrand));
        tip = launch = ReadHand();
        Note("洗蚀聚光", 0f, EffectEventKind.Preparing);
    }

    /// <summary>推进光片并复核原格，只有真实触地时提交一次表层改动，然后按结果收光。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt >= 0f)
        {
            float age = elapsed - resolvedAt;
            float clearFor = IsGrand ? GrandClearFor : ClearFor;
            if (age >= (cleared ? clearFor : EmptyFor))
            {
                Note("洗蚀收尽", elapsed, EffectEventKind.Completed);
                Complete();
            }
            else if (cleared)
            {
                drawing.Wash(ground, age);
                if (IsGrand)
                    drawing.LiftFold(ground, age / GrandClearFor, appearance.At(age, appearance.Seconds));
            }
            else drawing.Sliver(tip, .28f, .10f, 1f - age / EmptyFor);
            return;
        }

        if (Map.GetTile(tile.x, tile.y) != tile || tile.timestamp_type_changed != originalChange || !CanWash(tile, scope) ||
            needsGrassEdge && Map.GetTile(tile.x + grassEdge.x, tile.y + grassEdge.y)?.Type != TopTileLibrary.grass_low)
        {
            Resolve(elapsed);
            return;
        }

        if (!released)
        {
            tip = launch = ReadHand();
            if (elapsed >= ReleaseAt)
            {
                released = true;
                Note("洗蚀送片", elapsed, EffectEventKind.Released);
            }
        }

        if (elapsed < ReleaseAt)
        {
            float gather = Mathf.InverseLerp(.018f, ReleaseAt, elapsed);
            drawing.Sliver(tip, .22f + .24f * gather, .08f + .07f * gather, gather);
            if (IsGrand) drawing.ApproachFold(launch, ground, .48f * gather);
            return;
        }

        float flight = Mathf.InverseLerp(ReleaseAt, ContactAt, elapsed);
        tip = Vector3.Lerp(launch, ground, flight) + Vector3.forward * (.11f * Mathf.Sin(flight * Mathf.PI));
        if (flight < 1f)
        {
            drawing.Sliver(tip, .46f + .27f * flight, .15f + .08f * flight, 1f);
            if (IsGrand) drawing.ApproachFold(launch, ground, Mathf.Lerp(.48f, 1f, flight));
            return;
        }

        tip = ground;
        Note("洗蚀触地", elapsed, EffectEventKind.Contact);
        MapAction.terraformTile(tile, null, TopTileLibrary.grass_low, TerraformLibrary.nothing);
        cleared = tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.grass_low &&
                  tile.Type == TopTileLibrary.grass_low;
        Resolve(elapsed);
        if (cleared)
        {
            ReportResult(SpellResultKind.GroundContact, (Vector2)tile.pos + Actor.sprite_offset,
                direction, tile.tile_id, 1f);
            if (IsGrand) Note("洗蚀巨相翻卷", elapsed, EffectEventKind.Active);
            drawing.Wash(ground, 0f);
        }
    }

    /// <summary>从原版人物的实际手边送光，同格时把起点留在触点上方。</summary>
    private Vector3 ReadHand()
    {
        Vector3 hand = SpatialActorPose.Hand(Source, direction, .20f);
        return Vector2.Dot((Vector2)(ground - hand), direction) > 0f
            ? hand
            : new Vector3(ground.x, ground.y, hand.z);
    }

    /// <summary>只记录一次确认清洗或空收。</summary>
    /// <param name="elapsed">这次结算的实际世界秒数。</param>
    private void Resolve(float elapsed)
    {
        resolvedAt = elapsed;
        if (IsGrand) drawing.ClearApproach();
        Note(cleared ? "洗蚀还草" : "洗蚀空收", elapsed, EffectEventKind.WorldResult, cleared ? 1f : 0f);
    }

    /// <summary>将真实前缘的位置、高度与原格编号交给实录。</summary>
    /// <param name="phase">已发生的施放阶段。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="kind">记录的种类。</param>
    /// <param name="changed">确认洗净的格数。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float changed = 0f) =>
        Report(phase, tip, elapsed, direction, target: tile.tile_id, kind: kind, strength: changed, height: tip.z);
}
