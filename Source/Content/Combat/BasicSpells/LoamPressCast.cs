using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片泥在点选格错时翻落，合拢时只把原版裸砂换成裸土。</summary>
/// <param name="site">受理时确认过的目标格。</param>
/// <param name="scope">本次地块作用的许可。</param>
/// <param name="appearance">阵位可使用的巨相外观。</param>
internal sealed class LoamPressCast(WorldTile site, ConstructionWorldScope scope, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LoamPress", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ba936d")
        {
            DistinctTiles = true, TileCentre = true, Release = FirstLanding, Effect = ContactTime,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, _, look, _) =>
                SelectTile(input.Source, target) is { } tile ? new LoamPressCast(tile, target.WorldScope, look) : null,
        },
    };

    /// <summary>能力登记和地块许可共用的编号。</summary>
    internal const string AbilityId = "basic.loam_press";

    /// <summary>一次施放的灵力代价和距离格心的上限。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>第一片落稳、第二片合缝、实土露出和空收结束的世界秒数。</summary>
    internal const float FirstLanding = .30f, ContactTime = .44f, SettleTime = .52f, EmptyTime = .14f;

    /// <summary>巨相抬起和压落用更长的节拍，给双脊的起落留下时间。</summary>
    private const float GrandApproach = 2.4f, GrandSettle = 1.65f;

    /// <summary>在受理时固定的格子编号、坐标和中心。</summary>
    private readonly int tileId = site.tile_id;
    private readonly Vector2Int cell = site.pos;
    private readonly Vector2 centre = (Vector2)site.pos + Actor.sprite_offset;

    /// <summary>只用于记录的来向，以及这次施放的像素画层。</summary>
    private Vector2 direction;
    private LoamPressDrawing drawing;

    /// <summary>巨相独立绘制大泥脊，脚下实际改地反馈仍沿用单格画层。</summary>
    private LoamPressGrandDrawing grand;

    /// <summary>第一片是否落稳、最近一次画形的时点，以及确认结果的时点。</summary>
    private bool firstLanded;
    private float approachTime, resolvedAt = -1f;

    /// <summary>只在同一格确实变成裸土时提供结果。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>实际改过的格子和原版裸土地表。</summary>
    /// <param name="tile">触地结算后读回的目标格。</param>
    internal readonly struct TileReceipt(WorldTile tile)
    {
        /// <summary>原版格号与坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>结算后的底层与表层编号。裸土没有表层。</summary>
        public readonly string MainType = tile.main_type.id;
        public readonly string TopType = tile.top_type?.id;
    }

    /// <summary>支付前确认点到的是近处、获准改地的原版普通裸砂。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式入口收到的点选与许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>按正式入口的点选建立施放，并锁定实际格子。</summary>
    /// <param name="input">正式施放的来源。</param>
    /// <param name="target">正式入口收到的点选与许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        SelectTile(input.Source, target) is { } tile ? new LoamPressCast(tile, target.WorldScope) : null;

    /// <summary>只读点到的格子，用格心量起手距离。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="target">原版点选和改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int pos = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(pos.x, pos.y);
        Vector2 centre = (Vector2)pos + Actor.sprite_offset;
        return (centre - source.current_position).sqrMagnitude <= Range * Range &&
            CanPress(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>确认本格是裸砂，并同时遵守原版地形保护和本次改地许可。</summary>
    /// <param name="tile">点选格的当前原版资料。</param>
    /// <param name="scope">本次地块作用的许可。</param>
    internal static bool CanPress(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.sand && tile.top_type == null &&
        tile.Type == TileLibrary.sand && !tile.isFrozen() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>把泥片固定在点选格内，沿用原版人物的动作。</summary>
    /// <param name="input">正式施放的起手资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = (centre - Source.current_position).normalized;
        drawing = Own(new LoamPressDrawing(Root, centre, unchecked((int)Id)));
        if (appearance.Target > 1f)
            grand = Own(new LoamPressGrandDrawing(Root, centre, unchecked((int)Id)));
        Note("培土拢泥", 0f, EffectEventKind.Preparing);
    }

    /// <summary>翻落时持续复核同一格，合缝只结算一次，随后收掉临时画层。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        float motion = grand == null ? elapsed : elapsed / GrandApproach;
        if (resolvedAt < 0f)
        {
            WorldTile tile = Map.GetTile(cell.x, cell.y);
            if (!CanPress(tile, scope))
            {
                resolvedAt = elapsed;
                Note("培土空收", elapsed, EffectEventKind.WorldResult);
            }
            else
            {
                if (!firstLanded && motion >= FirstLanding)
                {
                    firstLanded = true;
                    Note("培土先片落下", elapsed, EffectEventKind.Released);
                    if (grand != null) Note("培土巨相双脊翻泥", elapsed, EffectEventKind.Released);
                }

                if (motion < ContactTime)
                {
                    approachTime = motion;
                    drawing.Approach(motion);
                    grand?.Approach(motion, appearance.At(motion, appearance.Seconds));
                    return;
                }

                Press(tile, elapsed);
            }
        }

        float age = elapsed - resolvedAt;
        float visualAge = grand == null ? age : age / GrandSettle;
        if (Receipt.HasValue ? visualAge >= SettleTime : age >= EmptyTime)
        {
            Note("培土收尽", elapsed, EffectEventKind.Completed);
            Complete();
        }
        else if (Receipt.HasValue)
        {
            drawing.Settle(visualAge);
            grand?.Collapse(visualAge, appearance.At(ContactTime, appearance.Seconds));
        }
        else
        {
            drawing.Approach(approachTime, 1f - age / EmptyTime);
            grand?.Approach(approachTime, appearance.At(approachTime, appearance.Seconds), 1f - age / EmptyTime);
        }
    }

    /// <summary>用原版单格入口改成低土，以实际读回的裸土确认成功。</summary>
    /// <param name="tile">合缝时复核过的同一格裸砂。</param>
    /// <param name="elapsed">实际合缝的世界时点。</param>
    private void Press(WorldTile tile, float elapsed)
    {
        approachTime = ContactTime;
        resolvedAt = elapsed;
        Note("培土合缝触地", elapsed, EffectEventKind.Contact);
        MapAction.terraformMain(tile, TileLibrary.soil_low, TerraformLibrary.nothing);
        if (tile.main_type == TileLibrary.soil_low && tile.top_type == null && tile.Type == TileLibrary.soil_low)
        {
            Receipt = new TileReceipt(tile);
            Note("培土裸砂变裸土", elapsed, EffectEventKind.WorldResult, 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, 1f);
        }
        else
        {
            Note("培土空收", elapsed, EffectEventKind.WorldResult);
        }
    }

    /// <summary>记录实机事件及同一格的位置，供实录定位。</summary>
    /// <param name="phase">事件名。</param>
    /// <param name="elapsed">本次施放的经过世界秒数。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="changed">实际改成裸土的格数。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float changed = 0f) =>
        Report(phase, centre, elapsed, direction, target: tileId, kind: kind, strength: changed);
}
