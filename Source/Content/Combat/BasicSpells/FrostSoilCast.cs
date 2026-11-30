using Cultiway.Content.Combat;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一口短冰息触到点选格后，只用原版规则冻结这一格。</summary>
/// <param name="order">点选目标和本次世界作用的许可。</param>
/// <param name="appearance">确认冻结后晶脊的外观倍率和长成时间。</param>
internal sealed class FrostSoilCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostSoil", "element_root/water",
        Cost, Range, 0f, target => new FrostSoilCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#b6eaff")
        {
            DistinctTiles = true, Release = GatherTime, Results = [SpellResultKind.GroundContact],
            VisualScale = true, VisualGrowth = true,
            Create = (_, aim, _, look, _) => new FrostSoilCast(aim, look),
        },
    };

    /// <summary>公共登记和地格许可共用的编号。</summary>
    internal const string AbilityId = "basic.frost_soil";

    /// <summary>一次施放的灵力代价和距格心的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>吸气、冰息下落、晶脊回落和空收的世界秒数。</summary>
    internal const float GatherTime = .14f, TravelTime = .24f, SettleTime = .50f, EmptyTime = .12f;

    /// <summary>巨相多留一拍，使长成的晶面和回落动作都能在远景读清。</summary>
    private float SettleDuration => appearance.Target > 1f ? SettleTime + .62f + appearance.Seconds : SettleTime;

    /// <summary>受理时选中的原版格及其原有两层。</summary>
    private WorldTile selected;
    private TileType main;
    private TopTileType top;

    /// <summary>格心、冰息来向和格内的真实触点。</summary>
    private Vector2 centre, direction, contact;

    /// <summary>出手时的嘴边起点和停在空中或地面的实际位置。</summary>
    private Vector3 mouth, stop;

    /// <summary>本次施放的画层以及结算成功后应仍可见的原版冻层。</summary>
    private FrostSoilDrawing drawing;
    private TopTileType frozenSurface;

    /// <summary>世界时钟及出手、停止的时点。负值表示尚未发生。</summary>
    private float lastTime, releasedAt = -1f, stoppedAt = -1f;

    /// <summary>付费前核对点选、距离、许可及可单独冻结的原版地表。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">玩家点中的位置与本次世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return InRange(source, CentreOf(cell)) && CanFreezeTile(tile, target.WorldScope);
    }

    /// <summary>只认可原版两种普通土及相配的普通草皮，并读出可自然解冻的原版冻层。</summary>
    /// <param name="tile">当前世界里待核对的原版地格。</param>
    internal static TopTileType FreezeSurface(WorldTile tile)
    {
        if (tile?.main_type is not { soil: true, ground: true, liquid: false, lava: false, block: false,
                can_be_frozen: true } ||
            tile.Type is not { ground: true, liquid: false, lava: false, block: false, fast_freeze: false } ||
            tile.hasBuilding() || !tile.canBeFrozen())
            return null;

        TopTileType grass, frozen;
        if (tile.main_type == TileLibrary.soil_low)
        {
            grass = TopTileLibrary.grass_low;
            frozen = TopTileLibrary.frozen_low;
        }
        else if (tile.main_type == TileLibrary.soil_high)
        {
            grass = TopTileLibrary.grass_high;
            frozen = TopTileLibrary.frozen_high;
        }
        else return null;

        if (tile.top_type != null && tile.top_type != grass) return null;

        return frozen is { ground: true, liquid: false, lava: false, block: false, fast_freeze: false,
                   can_be_unfrozen: true, forever_frozen: false } &&
               tile.main_type.freeze_to_id == frozen.id ? frozen : null;
    }

    /// <summary>读取任务仍有效且允许作用于这一格。</summary>
    /// <param name="tile">打算冻结的原版格。</param>
    /// <param name="scope">手动施放可留空的世界许可。</param>
    internal static bool CanFreezeTile(WorldTile tile, ConstructionWorldScope scope) =>
        Allowed(tile, scope) && FreezeSurface(tile) != null;

    private static bool Allowed(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>用格心测近距离，与点到格内哪一角无关。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="point">选中格的格心。</param>
    private static bool InRange(Actor source, Vector2 point) =>
        (point - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>把地图格号换成格心。</summary>
    /// <param name="position">原版格坐标。</param>
    private static Vector2 CentreOf(Vector2Int position) => (Vector2)position + Actor.sprite_offset;

    /// <summary>记住原本的两层地，从嘴边开始吸气。</summary>
    /// <param name="input">公共入口交来的实际点选。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2Int cell = Vector2Int.FloorToInt(input.Target);
        selected = Map.GetTile(cell.x, cell.y);
        main = selected?.main_type;
        top = selected?.top_type;
        centre = CentreOf(cell);
        Aim();
        drawing = Own(new FrostSoilDrawing(Root, centre, appearance));
        Note("结霜吸气", mouth, 0f, EffectEventKind.Preparing);
    }

    /// <summary>先锁定出手姿势，再推进冰息到真实触点，最后收掉空中的薄雾或格内晶片。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= lastTime) return;
        lastTime = elapsed;

        if (stoppedAt < 0f)
        {
            if (releasedAt < 0f) Aim();
            float travel = releasedAt < 0f ? 0f : Mathf.Clamp01((elapsed - releasedAt) / TravelTime);
            Vector3 front = BreathPoint(travel);
            TopTileType surface = SameGround() && order.Object == null && Allowed(selected, order.WorldScope) &&
                                  (releasedAt >= 0f || InRange(Source, centre)) ? FreezeSurface(selected) : null;
            if (surface == null)
            {
                Empty(front, elapsed);
            }
            else if (releasedAt < 0f)
            {
                drawing.Gather(mouth, direction, Mathf.Clamp01(elapsed / GatherTime));
                if (elapsed >= GatherTime)
                {
                    releasedAt = elapsed;
                    Note("结霜吐息", mouth, elapsed, EffectEventKind.Released);
                }
                return;
            }
            else if (travel < 1f)
            {
                drawing.Breath(BreathPoint(Mathf.Max(0f, travel - .45f)), front, direction, travel);
                return;
            }
            else
            {
                Freeze(surface, front, elapsed);
            }
        }

        float age = elapsed - stoppedAt;
        bool hit = frozenSurface != null;
        if (age >= (hit ? SettleDuration : EmptyTime) ||
            hit && (!SameGround() || !selected.isTemporaryFrozen() || selected.Type != frozenSurface))
        {
            Note("结霜收尽", stop, elapsed, EffectEventKind.Completed, hit ? selected.tile_id : 0);
            Complete();
        }
        else if (hit)
        {
            drawing.Settle(contact, direction, age, SettleDuration);
        }
        else
        {
            drawing.Empty(stop, direction, age / EmptyTime);
        }
    }

    /// <summary>判断点选处是否仍是原来的地格，底地或表层换过就空收。</summary>
    private bool SameGround() =>
        selected != null && Map.GetTile(selected.pos.x, selected.pos.y) == selected &&
        selected.main_type == main && selected.top_type == top;

    /// <summary>吸气时跟随嘴边，出手后沿来向落在格心内侧。</summary>
    private void Aim()
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        Vector2 delta = centre - (Vector2)foot;
        direction = delta.sqrMagnitude > .0001f ? delta.normalized : Source.flip ? Vector2.right : Vector2.left;
        float distance = delta.magnitude;
        contact = centre - direction * Mathf.Min(.18f, distance * .20f);
        mouth = foot + (Vector3)(direction * Mathf.Min(.24f, distance * .30f)) +
                Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(Source) * .73f, .20f, 1.25f);
    }

    /// <summary>冰息先送出，再向实际地面压低。</summary>
    /// <param name="travel">出手到触地的进度。</param>
    private Vector3 BreathPoint(float travel)
    {
        Vector2 point = Vector2.Lerp(mouth, contact, travel * (.78f + .22f * travel));
        return new Vector3(point.x, point.y, mouth.z * (1f - travel * travel));
    }

    /// <summary>以原版冻结结算一次，回读同一格的底地、表层和真实冻层后才画结晶。</summary>
    /// <param name="surface">结算前核对过的原版冻层。</param>
    /// <param name="point">冰息触地的位置和高度。</param>
    /// <param name="elapsed">实际接触时经过的世界秒数。</param>
    private void Freeze(TopTileType surface, Vector3 point, float elapsed)
    {
        Note("结霜触地", point, elapsed, EffectEventKind.Contact, selected.tile_id);
        if (!selected.freeze() || !SameGround() || !selected.isTemporaryFrozen() || selected.Type != surface)
        {
            Empty(point, elapsed);
            return;
        }

        stoppedAt = elapsed;
        stop = point;
        frozenSurface = surface;
        Note("结霜地格冻结", point, elapsed, EffectEventKind.WorldResult, selected.tile_id, 1f);
        ReportResult(SpellResultKind.GroundContact, point, direction, selected.tile_id, 1f);
    }

    /// <summary>目标提前变化时，在冰息当前走到的位置空收。</summary>
    /// <param name="point">冰息实际停点。</param>
    /// <param name="elapsed">实际空收的时点。</param>
    private void Empty(Vector3 point, float elapsed)
    {
        stoppedAt = elapsed;
        stop = point;
        Note("结霜空收", point, elapsed, EffectEventKind.WorldResult, selected?.tile_id ?? 0);
    }

    /// <summary>记录时间、平面位置、离地高度及相关格号。</summary>
    /// <param name="phase">当前阶段的事件名。</param>
    /// <param name="point">事件在世界里的位置和高度。</param>
    /// <param name="elapsed">本次施放已经经过的世界秒数。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="tileId">相关原版地格的编号。</param>
    /// <param name="strength">确认冻结的格数。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, int tileId = 0,
        float strength = 0f) =>
        Report(phase, point, elapsed, direction, target: tileId, height: point.z, kind: kind, strength: strength);
}
