using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>放出一片贴地快影，在最早的脚边接触或地面阻挡处收住。</summary>
/// <param name="order">施放倍率、伤害归属和地块许可。</param>
/// <param name="widthScale">贴地前缘的横向倍率。</param>
/// <param name="appearance">巨相的外观和生长速度。</param>
/// <param name="targets">同一阵已经作用到的人物。</param>
internal sealed class GroundShadeCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GroundShade", "element_root/neg",
        Cost, Range, 0f, target => new GroundShadeCast(target))
    {
        Pattern = new("#a897c9")
        {
            Release = ReleaseAt,
            Scale = true,
            Power = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, look, seen) => new GroundShadeCast(target, part.Slot.Scale, look, seen),
        },
    };

    /// <summary>基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.ground_shade";

    /// <summary>灵力消耗和从出手处量到前缘的最大距离。</summary>
    internal const float Cost = 5f, Range = 4.35f;

    /// <summary>前缘碰撞半径与两侧轴段的半长。普通总宽 .88 格，各分支最高都是 .32 格。</summary>
    internal const float EdgeRadius = .16f, EdgeSpan = .28f;

    /// <summary>横展只拉长两侧轴段，保持原有前缘厚度和贴地高度。</summary>
    private readonly float edgeSpan = EdgeSpan + (EdgeSpan + EdgeRadius) * (widthScale - 1f);

    /// <summary>从受理到推出暗面的世界秒数。</summary>
    internal const float ReleaseAt = .08f;

    /// <summary>滑行速度、成形时点与前缘行程终点。</summary>
    internal const float Speed = 15f;
    private const float FullAt = ReleaseAt + .64f / Speed,
        ReachAt = ReleaseAt + (Range - EdgeRadius) / Speed;

    /// <summary>进入普通减伤及护盾结算的单次基础阴伤。</summary>
    internal const float BaseDamage = 18f;

    /// <summary>同一批敌人的现态和上一帧边界，用于同时扫过移动的人物。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>锁定方向、出手脚点和实际止步触点。</summary>
    private Vector2 origin, forward, side;
    private Vector3 impact;

    /// <summary>正式的选敌规则及交给普通受击队列的本次伤害。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>单次画面、止步原因以及实际停止的世界时点。</summary>
    private GroundShadeDrawing drawing;
    /// <summary>远景中从真实滑行路径翻起的多层暗面。</summary>
    private GroundShadeGrandDrawing grand;
    private GroundShadeDrawing.Ending ending;
    private float time, endAt;

    /// <summary>记录能否离开施术者继续，以及是否仍需等候受击回执。</summary>
    private bool released, waitingForDamage, stopped;

    /// <summary>离手后，伏影自行滑行与散尽。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定点选方向，沿用原版身体及敌我规则。</summary>
    /// <param name="input">实际瞄准位置和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        Vector2 aim = input.Target - origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Neg, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new GroundShadeDrawing(Root, forward, OpenAt));
        if (appearance.Target > 1f)
            grand = Own(new GroundShadeGrandDrawing(Root, forward, OpenAt, appearance));
        CaptureBodies();
        RememberBodies();
        Report("伏影起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>从脚下出手，按成形及匀速滑行两段查询实际接触，再依结果收尾。</summary>
    /// <param name="elapsed">本次施放已经经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (!released)
        {
            origin = Source.current_position;
            if (elapsed >= ReleaseAt)
            {
                WorldTile tile = TileAt(origin);
                if (!OpenTile(tile))
                {
                    Stop(ReleaseAt, origin, GroundShadeDrawing.Ending.Blocked, BlockPhase(tile), EffectEventKind.Clash);
                    Finish(elapsed);
                    return;
                }

                released = true;
                Report("伏影推出", origin, ReleaseAt, forward, kind: EffectEventKind.Released);
            }
        }

        if (ending == GroundShadeDrawing.Ending.Gliding)
        {
            CaptureBodies();
            if (released)
            {
                float from = Mathf.Max(time, ReleaseAt), to = Mathf.Min(elapsed, ReachAt);
                if (from < FullAt && to > from) Sweep(from, Mathf.Min(to, FullAt), elapsed);
                if (ending == GroundShadeDrawing.Ending.Gliding && to > FullAt)
                    Sweep(Mathf.Max(from, FullAt), to, elapsed);
                if (ending == GroundShadeDrawing.Ending.Gliding && to >= ReachAt)
                    Stop(ReachAt, HeadAt(ReachAt) + forward * EdgeRadius, GroundShadeDrawing.Ending.Spent,
                        "伏影力尽", EffectEventKind.Recovering);
            }
            if (ending == GroundShadeDrawing.Ending.Gliding) RememberBodies();
        }

        time = elapsed;
        float fade = grand == null ? GroundShadeDrawing.Life(ending) : GroundShadeGrandDrawing.Fade;
        if (ending != GroundShadeDrawing.Ending.Gliding && elapsed >= endAt + fade &&
            !waitingForDamage)
        {
            Finish(elapsed);
            return;
        }

        float headTime = ending == GroundShadeDrawing.Ending.Gliding ? time : endAt;
        float form = FormAt(headTime);
        Vector2 face = HeadAt(headTime) + forward * (EdgeRadius * form);
        drawing.Draw(ending, origin, face, (edgeSpan + EdgeRadius) * form, time - ReleaseAt, impact, time - endAt);
        grand?.Draw(ending, origin, face, (edgeSpan + EdgeRadius) * form, headTime - ReleaseAt, time - endAt);
    }

    /// <summary>采集人物实际脚点和原有身体边界。</summary>
    private void CaptureBodies()
    {
        if (TileAt(origin) != null) CombatTargeting.CaptureBodies(origin, Range, enemies, excluded, bodies);
        else bodies.Clear();
    }

    /// <summary>保留下一步连续扫掠需要的人物前态。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>从原始脚点取同一时点的前缘轴心。</summary>
    /// <param name="at">本次施放内的时点。</param>
    private Vector2 HeadAt(float at) => origin + forward * ((Mathf.Clamp(at, ReleaseAt, ReachAt) - ReleaseAt) * Speed);

    /// <summary>前缘只在出手后的短段内从零长到全宽。</summary>
    /// <param name="at">本次施放内的时点。</param>
    private static float FormAt(float at) => ReleaseForm(at - ReleaseAt);

    internal static float ReleaseForm(float age) => Mathf.InverseLerp(0f, FullAt - ReleaseAt, age);

    /// <summary>向两侧延展接触边，同时把实际高度限制在脚边。</summary>
    /// <param name="at">本次施放内的时点。</param>
    private AbilityCapsule FrontAt(float at)
    {
        float form = FormAt(at);
        Vector3 centre = HeadAt(at);
        centre.z = EdgeRadius * form;
        Vector3 span = side * (edgeSpan * form);
        return new AbilityCapsule(0, centre - span, centre + span, centre.z, null);
    }

    /// <summary>同一时间段先查实心地块，再查人物。阻挡与人物同刻时先停在阻挡面。</summary>
    /// <param name="from">当前段开始时点。</param>
    /// <param name="to">当前段预计到达的时点。</param>
    /// <param name="elapsed">当前帧的世界时点，用于插值敌人的前后状态。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        AbilityCapsule first = FrontAt(from), last = FrontAt(to);
        float block = FirstBlock(first, last, out Vector3 wall, out WorldTile blockedTile);
        float frameStart = Mathf.InverseLerp(time, elapsed, from), frameEnd = Mathf.InverseLerp(time, elapsed, to);
        float earliest = float.PositiveInfinity;
        Vector3 contact = default;
        long target = 0;

        foreach (var body in bodies)
        {
            if (targets?.CanAffect(body.Id) == false) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            AbilityCapsule before = previous.At(current, frameStart), after = previous.At(current, frameEnd);
            if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, block,
                    out float fraction, out Vector3 point, out _) ||
                fraction > earliest || fraction == earliest && body.Id >= target) continue;

            Vector2 foot = Vector3.Lerp(before.A, after.A, fraction);
            if (!OpenAt(point) || !OpenAt(foot) ||
                FirstBlock(GroundPoint(point), GroundPoint(foot), out _, out _) <= 1f) continue;

            earliest = fraction;
            contact = point;
            target = body.Id;
        }

        if (target != 0) Strike(target, contact, Mathf.Lerp(from, to, earliest));
        else if (block <= 1f)
            Stop(Mathf.Lerp(from, to, block), wall, GroundShadeDrawing.Ending.Blocked,
                BlockPhase(blockedTile), EffectEventKind.Clash);
    }

    /// <summary>贴地视线检查使用同一个方格查询，去掉高度只检查脚下的地皮。</summary>
    /// <param name="point">接触或脚点的地图投影。</param>
    private static AbilityCapsule GroundPoint(Vector2 point) => new(0, point, point, 0f, null);

    /// <summary>用现有扫掠判断实际挡路方格，从最早一点取真实格面坐标。</summary>
    /// <param name="first">当前行进段的开始形状。</param>
    /// <param name="last">当前行进段的结束形状。</param>
    /// <param name="point">实际挡格上的触点。</param>
    /// <param name="blockedTile">阻挡类型所属地块，地图外为空。</param>
    private float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out WorldTile blockedTile)
        => FirstBlock(Map, OpenTile, first, last, out point, out blockedTile);

    internal static float FirstBlock(MapBox map, Func<WorldTile, bool> open, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point, out WorldTile blockedTile)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        blockedTile = null;
        int bottom = Mathf.CeilToInt(min.y) - 1, top = Mathf.FloorToInt(max.y);
        int left = Mathf.CeilToInt(min.x) - 1, right = Mathf.FloorToInt(max.x);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (open(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out Vector3 touch, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f && first.A == first.B)
            {
                var interior = new AbilityCapsule(0, centre, centre, 0f, null,
                    halfExtents: new Vector3(.4999f, .4999f, 1f));
                if (!AbilityPairSweep.Find(first, last, interior, interior, out _, out _, out _)) continue;
            }

            AbilityCapsule front = first.At(last, fraction);
            Vector3 face = CellSurface((front.A + front.B) * .5f, column, row);
            face.z = front.A.z;
            nearest = fraction;
            point = Vector3.Distance(face, front.ClosestAxisPoint(face)) <= front.Radius + .00002f
                ? (Vector2)face : CellSurface(touch, column, row);
            blockedTile = tile;
        }
        return nearest;
    }

    /// <summary>取方格上距指定位置最近的地面投影。</summary>
    /// <param name="point">要投到格面的位置。</param>
    /// <param name="column">格子列。</param>
    /// <param name="row">格子行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>根据原版地块及其覆盖层的实心属性识别墙和山体。</summary>
    /// <param name="tile">当前地块。</param>
    private static bool IsWall(WorldTile tile) =>
        tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile?.top_type is { wall: true } or { block: true };

    /// <summary>液体、空地与实心地块都不能承载伏影。</summary>
    /// <param name="tile">当前地块。</param>
    internal static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsWall(tile);

    /// <summary>碰撞与画面使用相同的实际可通过地面。</summary>
    /// <param name="tile">当前地块。</param>
    private bool OpenTile(WorldTile tile) => HasGround(tile) && order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>从地图投影读取原版地块，地图外返回空。</summary>
    /// <param name="point">实际地图投影。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>确认投影位置既有地皮也在本次许可之内。</summary>
    /// <param name="point">实际地图投影。</param>
    private bool OpenAt(Vector2 point) => OpenTile(TileAt(point));

    /// <summary>让实录区分原版墙面、无地皮和任务边界。</summary>
    /// <param name="tile">实际挡住前缘的地块。</param>
    private static string BlockPhase(WorldTile tile) =>
        IsWall(tile) ? "伏影挡墙" : HasGround(tile) ? "伏影越界" : "伏影断地";

    /// <summary>在唯一的真实触面结束滑行，再把阴伤送入普通队列。</summary>
    /// <param name="target">首个实际碰到的敌人编号。</param>
    /// <param name="point">前缘接触敌人身体的位置及高度。</param>
    /// <param name="at">实际接触时点。</param>
    private void Strike(long target, Vector3 point, float at)
    {
        Stop(at, point, GroundShadeDrawing.Ending.Contact, "伏影接触", EffectEventKind.Contact, target);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            waitingForDamage = false;
            if (stopped || Map != World.world || result.SettledCount == 0) return;
            bool hurt = result.HealthLost > 0;
            if (!hurt && result.ShieldAbsorbed <= 0f) return;
            Report(hurt ? "伏影受伤" : "伏影护盾吸收", point, at, forward, target, result.HealthLost,
                result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.Clash,
                strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            if (hurt)
                ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
        });
        if (waitingForDamage) targets?.Mark(target);
    }

    /// <summary>锁定真实结束位置和原因，之后只剩本地的收尾画面。</summary>
    /// <param name="at">停止滑行的实际时点。</param>
    /// <param name="point">接触面或力尽前缘。</param>
    /// <param name="result">收尾方式。</param>
    /// <param name="phase">实录记录的名字。</param>
    /// <param name="kind">实录事件种类。</param>
    /// <param name="target">实际碰到的人物编号。</param>
    private void Stop(float at, Vector3 point, GroundShadeDrawing.Ending result, string phase,
        EffectEventKind kind, long target = 0)
    {
        endAt = at;
        impact = point;
        ending = result;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>记录余形散完并回收当前画布。</summary>
    /// <param name="elapsed">画布自然回收时的世界秒数。</param>
    private void Finish(float elapsed)
    {
        Report("伏影散尽", impact, elapsed, forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>取消以后停止记录旧施放的受击回执。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("伏影中止", ending == GroundShadeDrawing.Ending.Gliding ? HeadAt(time) : (Vector2)impact,
                time, forward, kind: EffectEventKind.Interrupted);
    }
}
