using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选中的地面扫过一盏薄照灯，每次施放只解除同一敌人一次隐匿。</summary>
/// <param name="order">正式点选及本次任务范围。</param>
/// <param name="power">阵位的聚光强度，超过普通亮度的部分可拖慢刚显形的人。</param>
/// <param name="scale">扫光实际半径的倍率。</param>
/// <param name="appearance">灯体的大小与生长节奏。</param>
/// <param name="targets">整组只显形一次时共用的目标记录。</param>
internal sealed class RevealGleamCast(ActiveAbilityTarget order, float power = 1f, float scale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RevealGleam", "element_root/pos",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#f2d78a")
        {
            Release = GatherFor,
            Power = true,
            Scale = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, targets) => CanPlaceAt(input.Source, input.Target, target)
                ? new RevealGleamCast(target, part.Slot.Power, part.Slot.Scale, look, targets)
                : null,
        },
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.reveal_gleam";

    /// <summary>灵力费用、点选距离、扫光半径和亮带宽度。距离以地块计。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.1f, BandWidth = .26f;

    /// <summary>聚晕、扫光和收灯经过的世界秒数。</summary>
    internal const float GatherFor = .13f, SweepFor = .23f, RecoverFor = .18f;

    /// <summary>本次已解除隐匿的人物，以及画面需要的实际脚点。</summary>
    private readonly HashSet<long> revealed = new();
    private readonly List<(Vector2 Foot, float At)> gleams = new();

    /// <summary>固定点选、扫动方向、交战归属及画层。</summary>
    private Vector2 centre, direction;
    private Kingdom attackKingdom;
    private CombatTargeting.CastEnemies enemies;
    private RevealGleamDrawing drawing;
    private RevealGleamGrandDrawing grandDrawing;

    /// <summary>施放时的修为，以及脚下减速的基础时长。</summary>
    private float sourcePower;
    private readonly float slowFor = Mathf.Max(0f, power - 1f) * 2f;

    /// <summary>广域灯需要更久才能扫完，扫面和视觉使用同一个实际前沿。</summary>
    private readonly float radius = Radius * scale, band = BandWidth * Mathf.Sqrt(scale);
    private readonly float sweepFor = Mathf.Lerp(SweepFor, .95f, Mathf.InverseLerp(1f, 1.8f, scale));
    private readonly float recoverFor = Mathf.Lerp(RecoverFor, .62f, Mathf.InverseLerp(1f, 1.8f, scale));

    /// <summary>实际阶段的时钟与扫光前沿。负的阶段时点表示尚未开始。</summary>
    private float time, sweptAt = -1f, closedAt = -1f, front = -Radius * scale;

    /// <summary>支付前验证正式地面点选。</summary>
    /// <param name="source">施术者。</param><param name="target">点选和任务许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>从正式入口创建施放，使用实际交给世界画面的点选位置。</summary>
    /// <param name="input">来源和准确地面位置。</param><param name="target">本次点选及任务许可。</param>
    internal static RevealGleamCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new RevealGleamCast(target) : null;

    /// <summary>落点必须在近处的实地，并且本次任务允许使用法术。</summary>
    /// <param name="source">施术者。</param><param name="point">未吸附到格心的点选。</param>
    /// <param name="target">点选和任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanShineAt(source, point, target);

    internal static bool CanShineAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && IsLand(TileAt(World.world, point), target);

    /// <summary>把聚晕落在真实点选处，扫光朝施术者指向落点的方向移动。</summary>
    /// <param name="input">正式受理的位置和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        attackKingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, attackKingdom);
        if (slowFor > 0f) sourcePower = Source.GetExtend().GetPowerLevel();
        if (appearance.Target > 1f)
            grandDrawing = Own(new RevealGleamGrandDrawing(Root, centre, direction, radius, band, IsExposed, appearance));
        else
            drawing = Own(new RevealGleamDrawing(Root, centre, direction, IsExposed,
                (column, row) => Passes(Map.GetTile(column, row), order), radius, band));
        Report("照影聚晕", centre, 0f, direction, kind: EffectEventKind.Preparing, strength: radius);
        Draw();
    }

    /// <summary>先聚晕，再逐帧扫过圆面，最后收起灯面和已确认的脚点余光。</summary>
    /// <param name="elapsed">本次施放实际过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (closedAt < 0f && (order.WorldScope?.IsValid() == false || !IsLand(TileAt(Map, centre), order)))
        {
            Cancel();
            return;
        }

        if (sweptAt < 0f && time >= GatherFor)
        {
            sweptAt = time;
            Report("照影开扫", centre, time, direction, kind: EffectEventKind.Released, strength: radius);
        }
        if (sweptAt >= 0f && closedAt < 0f)
        {
            float progress = Mathf.Clamp01((time - sweptAt) / sweepFor);
            float next = Mathf.Lerp(-radius, radius + band, progress);
            Sweep(front - band, next);
            if (front < radius && next >= radius)
                TouchFarEdge();
            front = next;
            if (progress >= 1f)
            {
                closedAt = time;
                if (revealed.Count == 0)
                    Report("照影空收", centre, time, direction, kind: EffectEventKind.WorldResult);
                Report("照影收灯", centre, time, direction, kind: EffectEventKind.Recovering);
            }
        }

        if (closedAt >= 0f && time - closedAt >= recoverFor)
        {
            Report("照影收尽", centre, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>在本帧经过的亮带内查找敌人。只移除仍然有效的已登记隐匿，并当场刷新人物属性。</summary>
    /// <param name="back">前一帧亮带的尾边。</param><param name="ahead">本帧亮带的前边。</param>
    private void Sweep(float back, float ahead)
    {
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies).ToArray())
        {
            long id = actor.id;
            if (revealed.Contains(id) || targets?.CanAffect(id) == false) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            float depth = Vector2.Dot((Vector2)foot - centre, direction);
            if (depth < back || depth > ahead || !IsExposed(foot)) continue;

            int removed = Reveal(actor);
            if (removed == 0) continue;
            revealed.Add(id);
            targets?.Mark(id);
            gleams.Add((foot, time));
            Report("照影显形", foot, time, direction, id, kind: EffectEventKind.WorldResult,
                strength: removed, height: foot.z);
            if (slowFor <= 0f) continue;

            // 聚光破隐时把脚下确实照到的实地锁作接续落点，普通圆沿触地的结果量仍为零。
            if (!actor.isInAir() && IsLand(TileAt(Map, foot), order))
                ReportResult(SpellResultKind.GroundContact, foot, direction, id, removed, height: foot.z);

            var slow = CombatStatusEffects.ApplyConfirmedStatus(actor, StatusEffects.Slow, slowFor, Source, sourcePower);
            if (!slow.IsNull)
                Report("照影迟步", foot, time, direction, id, kind: EffectEventKind.WorldResult,
                    strength: CombatStatusEffects.GetStatusRemaining(actor, StatusEffects.Slow), height: foot.z);
        }
    }

    /// <summary>亮带抵达圆面正前沿时，只有真正照到的实地才能接出后续。</summary>
    private void TouchFarEdge()
    {
        Vector2 point = centre + direction * radius;
        if (!IsLand(TileAt(Map, point), order) || !IsExposed(point)) return;

        Report("照影触地", point, time, direction, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, point, direction);
    }

    /// <summary>从灯的地面落点逐点查光路，墙格和任务禁区遮光，敌方屏障沿用正式拦截检查。</summary>
    /// <param name="point">画面中的地面像素或候选敌人脚点。</param>
    internal static int Reveal(Actor actor)
    {
        if (!CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Concealed, out _)) return 0;
        int removed = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Concealed);
        if (removed > 0) actor.updateStats();
        return removed;
    }

    private bool IsExposed(Vector2 point) => IsExposed(Map, centre, point, order, attackKingdom, Source.id);

    internal static bool IsExposed(MapBox map, Vector2 centre, Vector2 point, in ActiveAbilityTarget order,
        Kingdom kingdom, long source)
    {
        if (!Passes(TileAt(map, point), order)) return false;
        int left = Mathf.CeilToInt(Mathf.Min(centre.x, point.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(centre.x, point.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(centre.y, point.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(centre.y, point.y));
        var start = new AbilityCapsule(0, centre, centre, 0f, null);
        var end = new AbilityCapsule(0, point, point, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (Passes(map.GetTile(column, row), order)) continue;
            Vector3 cellCentre = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, cellCentre, cellCentre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(start, end, wall, wall, out _, out _, out _)) return false;
        }
        return !ConstructedAbilityService.TryClipSweepRay(centre, point, kingdom, source, out _);
    }

    /// <summary>原版墙、山和任务禁止的地块都会截断这条光路。</summary>
    /// <param name="tile">经过的地图格。</param><param name="target">本次任务许可。</param>
    internal static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.Type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>灯只能落在可通光的实地。</summary>
    /// <param name="tile">选中的地图格。</param><param name="target">本次任务许可。</param>
    internal static bool IsLand(WorldTile tile, in ActiveAbilityTarget target) =>
        Passes(tile, target) && tile.Type is { ground: true, liquid: false };

    /// <summary>把准确平面坐标换成原版地图格。</summary>
    /// <param name="map">本次世界。</param><param name="point">实际平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>画面使用结算的前沿和真实显形位置。</summary>
    private void Draw()
    {
        float gather = Mathf.Clamp01(time / GatherFor);
        float recovery = closedAt < 0f ? 0f : Mathf.Clamp01((time - closedAt) / recoverFor);
        if (grandDrawing != null) grandDrawing.Draw(gather, front, recovery, time, gleams);
        else drawing.Draw(gather, front, recovery, time, gleams);
    }

    /// <summary>同一世界内早退时记录中断，共用入口负责收回画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("照影中断", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
