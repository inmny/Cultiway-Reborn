using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两侧土盖在点选格合压，只熄灭这次碰到的原版地块火。</summary>
/// <param name="order">正式点选提供的目标和世界许可。</param>
/// <param name="guardRekindle">首次熄火后是否等候一次复燃。</param>
/// <param name="appearance">阵位土盖的外观与生长时间。</param>
internal sealed class SmotherTileCast(ActiveAbilityTarget order, bool guardRekindle = false, SpellAppearance? appearance = null)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SmotherTile", "element_root/earth",
        3f, Range, 0f, target => new SmotherTileCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#bc9971")
        {
            DistinctTiles = true,
            Effect = PressTime,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, _) => new SmotherTileCast(aim, part.Slot.Power >= 2f, look),
        },
    };

    /// <summary>登记和世界许可共用的能力编号。</summary>
    internal const string AbilityId = "basic.smother_tile";

    /// <summary>施术者离目标格心的最远距离。</summary>
    internal const float Range = 3.5f;

    /// <summary>从拢土到合压触地的世界秒数。</summary>
    internal const float PressTime = .27f;

    /// <summary>从首次熄火起，最多等多久才决定是否二次合土。</summary>
    private const float GuardTime = 1.1f;

    /// <summary>点选时固定的地图格、格心和施法方向。</summary>
    private Vector2Int cell;
    private Vector2 centre, direction;

    /// <summary>这次土盖与碎屑的画层。</summary>
    private SmotherTileDrawing drawing;

    /// <summary>远景中同一格土盖抬起的地表与高面。</summary>
    private SmotherTileGiantDrawing giant;

    /// <summary>实际熄火的时点，负值表示土盖尚未合压。</summary>
    private float pressedAt = -1f;

    /// <summary>当前合土起手的时点，以及是否已经响应过一次复燃。</summary>
    private float gatherAt;
    private bool guardSpent;

    /// <summary>原版火确实熄灭后，从同一格读回的结果。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>一次真实熄火的格子与保留下来的地表。</summary>
    /// <param name="tile">灭火后读回的原版格。</param>
    internal readonly struct TileReceipt(WorldTile tile)
    {
        /// <summary>原版格号和格坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>底层地形编号与可为空的表层编号。</summary>
        public readonly string MainType = tile.main_type.id;
        public readonly string TopType = tile.top_type?.id;

        /// <summary>灭火后实际剩余的焦黑程度。</summary>
        public readonly int BurnedStages = tile.burned_stages;
    }

    /// <summary>支付前确认点到的是近处确实着火的干地格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选和本次世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanPress(source, tile, target.WorldScope);
    }

    /// <summary>受理、守火和触地共用格心距离、地表和许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    private static bool CanReach(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTile(tile, scope) && ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    private static bool CanReachTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false } &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>只有仍可触及且有原版火的干地能被土盖压熄。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    internal static bool CanPress(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReach(source, tile, scope) && tile.isOnFire();

    internal static bool CanExtinguishTile(WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTile(tile, scope) && tile.isOnFire();

    /// <summary>把两侧土盖都放在这次点选的真实格子里。</summary>
    /// <param name="input">正式入口交付的点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = Vector2Int.FloorToInt(input.Target);
        centre = (Vector2)cell + Actor.sprite_offset;
        direction = (centre - Source.current_position).normalized;
        drawing = Own(new SmotherTileDrawing(Root, centre, unchecked((int)Id)));
        if (appearance is { Target: > 1f } look)
            giant = Own(new SmotherTileGiantDrawing(Root, centre, unchecked((int)Id), look));
        drawing.Gather(0f);
        Report("压熄合土", centre, 0f, direction, kind: EffectEventKind.Preparing);
    }

    /// <summary>先合土熄火，再收土盖。守火分支随后留土等候，遇到一次真实复燃才重新合土。</summary>
    /// <param name="elapsed">正式受理后走过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (pressedAt < 0f)
        {
            WorldTile tile = Map.GetTile(cell.x, cell.y);
            if (!CanPress(Source, tile, order.WorldScope))
            {
                FinishEmpty(elapsed);
                return;
            }
            float gatherAge = elapsed - gatherAt;
            if (gatherAge < PressTime)
            {
                drawing.Gather(gatherAge / PressTime);
                giant?.Gather(gatherAge, PressTime);
                return;
            }

            int previousBurn = tile.burned_stages;
            tile.stopFire();
            if (tile.burned_stages != previousBurn) tile.setBurnedStage(previousBurn);
            if (tile.isOnFire())
            {
                FinishEmpty(elapsed);
                return;
            }

            pressedAt = elapsed;
            Receipt = new TileReceipt(tile);
            Report("压熄土盖触地", centre, elapsed, direction, target: tile.tile_id, kind: EffectEventKind.Contact);
            Report(guardSpent ? "压熄复燃再灭" : "压熄地块熄灭", centre, elapsed, direction, target: tile.tile_id,
                kind: EffectEventKind.WorldResult, strength: 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, 1f);
        }

        float age = elapsed - pressedAt;
        if (age < SmotherTileDrawing.SettleTime)
        {
            drawing.Settle(age);
            giant?.Settle(age);
            return;
        }
        giant?.Hide();
        if (guardRekindle && !guardSpent && age < GuardTime && Guard(elapsed, age)) return;

        Report("压熄收尽", centre, elapsed, direction, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>保留同一格的待用土片，发现复燃时再起手一次。</summary>
    /// <param name="elapsed">本次施放已经经过的世界秒数。</param>
    /// <param name="age">第一次压灭火后经过的世界秒数。</param>
    private bool Guard(float elapsed, float age)
    {
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        if (!CanReach(Source, tile, order.WorldScope)) return false;
        if (!tile.isOnFire())
        {
            drawing.Watch(Mathf.InverseLerp(SmotherTileDrawing.SettleTime, GuardTime, age));
            return true;
        }

        guardSpent = true;
        pressedAt = -1f;
        gatherAt = elapsed;
        drawing.Gather(0f);
        Report("压熄复燃合土", centre, elapsed, direction, target: tile.tile_id, kind: EffectEventKind.Preparing);
        return true;
    }

    /// <summary>付费后失去合适目标时收掉土盖，留下空收记录。</summary>
    /// <param name="elapsed">发现目标已经失效的时点。</param>
    private void FinishEmpty(float elapsed)
    {
        Report("压熄空收", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 0f);
        Complete();
    }
}
