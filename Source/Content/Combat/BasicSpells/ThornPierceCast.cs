using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从出手的脚边沿地面推出一根木枝，只让向前伸出的枝尖触敌。</summary>
/// <param name="order">正式施放的方向、伤害倍率和地块许可。</param>
/// <param name="spread">阵位投入的展枝程度。</param>
/// <param name="appearance">本次枝相的增长设置。</param>
internal sealed class ThornPierceCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThornPierce", "element_root/wood",
        Cost, Range, 0f, target => new ThornPierceCast(target))
    {
        Pattern = new("#8ab45e")
        {
            Release = Windup,
            Power = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, _) => new ThornPierceCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.thorn_pierce";

    /// <summary>灵力费用、从脚点量起的距离和每人减伤前的木伤。</summary>
    internal const float Cost = 5f, Range = 3.4f, BaseDamage = 18f;

    /// <summary>枝根离脚的距离、枝身半宽和枝芯高于出手脚底的高度。</summary>
    internal const float RootAt = .12f, HalfWidth = .25f, Lift = .18f;

    /// <summary>短木楔最宽处的半宽。</summary>
    internal const float WedgeHalfWidth = .69f;

    /// <summary>裂皮起势、枝尖伸出、定住和断后散尽的世界秒数。</summary>
    internal const float Windup = .075f, Grow = .14f, Hold = .075f, Scatter = .24f;

    /// <summary>枝尖实芯半宽和最多可触及的人数。</summary>
    internal const float PointHalfWidth = .075f;
    internal const int MaxHits = 2;

    /// <summary>投入额外灵力时展开短木楔，较早收住前伸距离，换来更宽的推面。</summary>
    private float Fan => Mathf.Clamp01(spread - 1f);

    /// <summary>枝身从脚点量起的最远伸出距离。</summary>
    private float Reach => Mathf.Lerp(Mathf.Lerp(Range, 15.5f, LongStem), 2.15f, Fan);

    /// <summary>收窄尖端的阵位用长芯延伸，和扩宽的短楔各走一端。</summary>
    private float LongStem => Mathf.InverseLerp(1f, .7f, spread);

    /// <summary>长枝需要更多时间穿过场地、定住和折落。</summary>
    private float GrowTime => Mathf.Lerp(Grow, .52f, LongStem);
    private float HoldTime => Mathf.Lerp(Hold, .29f, LongStem);
    private float ScatterTime => Mathf.Lerp(Scatter, .48f, LongStem);

    /// <summary>用于检测地形和敌方屏障的半宽。</summary>
    private float BodyWidth => Mathf.Lerp(HalfWidth, WedgeHalfWidth, Fan);

    /// <summary>木芯前缘实际接触人物的半宽。</summary>
    private float PointWidth => Mathf.Lerp(PointHalfWidth, .64f, Fan);

    /// <summary>已经触及的人、前一帧的真实身体，以及本帧按先后排序的触点。</summary>
    private readonly HashSet<long> hit = new(MaxHits);
    private readonly Dictionary<long, AbilityCapsule> previous = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly List<(long Target, float Fraction, Vector3 Point)> contacts = new();

    /// <summary>出手脚点、锁定的长轴及横轴。</summary>
    private Vector3 foot;
    private Vector2 forward, across;

    /// <summary>真正出手时确定的敌我、伤害归属及专属画层。</summary>
    private Kingdom attackKingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private ThornPierceDrawing drawing;

    /// <summary>巨相在贴地木芯上方立起随枝尖推进的树脊。</summary>
    private ThornPierceGrandDrawing grand;

    /// <summary>当前枝尖位置和各段的实际时点，负值表示尚未进入该段。</summary>
    private float front = RootAt, time, sampledAt, releasedAt = -1f, stoppedAt = -1f, brokenAt = -1f;

    /// <summary>受击回执、碰墙和中止情况。</summary>
    private double started;
    private int pending;
    private bool blocked, cancelled;

    /// <summary>枝尖已经停下时，断枝碎屑可以在原处散完。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>锁住瞄准方向，裂皮先贴着施术者当前的脚边。</summary>
    /// <param name="input">正式入口传入的实际选点与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        Vector2 aim = input.Target - (Vector2)foot;
        forward = aim.sqrMagnitude > .00001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        across = new Vector2(-forward.y, forward.x);
        attackKingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, attackKingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new ThornPierceDrawing(Root, forward, across, unchecked((int)Id), Reach, BodyWidth, PointWidth));
        if (appearance.NeedsScaleDrawing)
            grand = Own(new ThornPierceGrandDrawing(Root, forward, across, Reach, BodyWidth, ScatterTime, appearance));
        Note("穿枝起势", At(RootAt), 0f, EffectEventKind.Preparing);
        drawing.Draw(foot, front, 0f, -1f, false);
        grand?.Draw(foot, front, 0f, releasedAt, brokenAt, blocked);
    }

    /// <summary>起势时跟脚，出手后固定枝根。枝尖停住后才折断和散尽。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (stoppedAt < 0f && order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (releasedAt < 0f)
        {
            foot = SpatialActorPose.Foot(Source);
            if (time >= Windup)
            {
                releasedAt = sampledAt = time;
                CaptureBodies();
                SaveBodies();
                Note("穿枝出枝", At(RootAt), time, EffectEventKind.Released);
            }
        }
        else if (stoppedAt < 0f)
            Extend();

        if (stoppedAt >= 0f && brokenAt < 0f && time >= stoppedAt + HoldTime)
        {
            brokenAt = time;
            Note("穿枝折断", At(Mathf.Lerp(RootAt, front, .60f)), time,
                EffectEventKind.Recovering);
        }

        float scatterAge = brokenAt < 0f ? -1f : time - brokenAt;
        if (scatterAge >= ScatterTime && pending == 0)
        {
            Note("穿枝散尽", At(front), time, EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(foot, front, time, scatterAge, blocked);
        grand?.Draw(foot, front, time, releasedAt, brokenAt, blocked);
    }

    /// <summary>用共用碰撞计算比较枝尖、前后帧人物和墙格，按接触先后登记本帧结果。</summary>
    private void Extend()
    {
        float duration = GrowTime;
        float growthAge = time - releasedAt;
        // 结束判断用已过时长；裁后的采样时点再与结束时间比较会受浮点舍入影响。
        bool reachedEnd = growthAge >= duration;
        float end = reachedEnd ? releasedAt + duration : time;
        float wanted = Mathf.Lerp(RootAt, Reach, growthAge / duration);
        bool hasBlock = FirstBlock(wanted, out float limit, out Vector3 obstacle);
        if (hit.Count < MaxHits && limit >= front)
            TouchBodies(wanted, limit, hasBlock, end);

        float stopFraction = Mathf.InverseLerp(front, wanted, limit);
        front = limit;
        if (!hasBlock && !reachedEnd)
        {
            sampledAt = end;
            if (hit.Count < MaxHits) SaveBodies();
            return;
        }

        stoppedAt = time;
        blocked = hasBlock;
        if (blocked)
        {
            Note("穿枝遇阻", obstacle, Mathf.Lerp(sampledAt, end, stopFraction), EffectEventKind.Clash);
            drawing.Touch(obstacle, time);
            grand?.Touch(obstacle, time);
        }
        else
            Note("穿枝伸尽", At(front), end, EffectEventKind.WorldResult);
        if (hit.Count == 0 && !blocked)
            Note("穿枝落空", At(front), end, EffectEventKind.WorldResult);
    }

    /// <summary>沿枝尖扫过的短段检查身体，墙与断地在同拍时优先挡住枝尖。</summary>
    /// <param name="wanted">未受阻时本帧枝尖应到的距离。</param>
    /// <param name="limit">本帧实际可达距离。</param>
    /// <param name="hasBlock">此段是否碰到障碍。</param>
    /// <param name="end">本段结束的施放时点。</param>
    private void TouchBodies(float wanted, float limit, bool hasBlock, float end)
    {
        CaptureBodies();
        contacts.Clear();
        var before = CrossSection(front, PointWidth);
        var after = CrossSection(wanted, PointWidth);
        float endSample = Mathf.InverseLerp(sampledAt, time, end);
        foreach (CombatTargeting.TargetBody target in bodies)
        {
            var oldBody = previous.TryGetValue(target.Id, out var sampled) ? sampled : target.Boundary;
            var newBody = oldBody.At(target.Boundary, endSample);
            if (!AbilityPairSweep.Find(before, after, oldBody, newBody, out float fraction, out Vector3 point, out _))
                continue;
            float depth = Mathf.Lerp(front, wanted, fraction);
            if (hasBlock && depth >= limit - .00001f) continue;
            Vector3 targetFoot = Vector3.Lerp(oldBody.A, newBody.A, fraction) -
                Vector3.forward * Mathf.Lerp(oldBody.Radius, newBody.Radius, fraction);
            float targetDepth = Vector2.Dot((Vector2)(targetFoot - foot), forward);
            if (targetDepth < RootAt || (hasBlock && targetDepth >= limit) || !OpenTile(TileAt(targetFoot))) continue;
            contacts.Add((target.Id, fraction, point));
        }

        contacts.Sort(static (left, right) => left.Fraction != right.Fraction
            ? left.Fraction.CompareTo(right.Fraction)
            : left.Target.CompareTo(right.Target));
        foreach (var contact in contacts)
        {
            if (!hit.Add(contact.Target)) continue;
            Strike(contact.Target, contact.Point, Mathf.Lerp(sampledAt, end, contact.Fraction));
            if (hit.Count == MaxHits) break;
        }
    }

    /// <summary>采集本轮附近还没触及的敌对身体。</summary>
    private void CaptureBodies() =>
        CombatTargeting.CaptureBodies(foot, Mathf.Max(Range, Reach), enemies, hit, bodies);

    /// <summary>保留下次接触检查用的前一帧身体。</summary>
    private void SaveBodies()
    {
        previous.Clear();
        foreach (CombatTargeting.TargetBody body in bodies)
            previous[body.Id] = body.Boundary;
    }

    /// <summary>把一次触点交给普通木伤队列，按真实回执记录扣血或护盾。</summary>
    /// <param name="target">实际接触的敌人编号。</param>
    /// <param name="point">枝尖与身体接触的表面。</param>
    /// <param name="at">首次接触的施放时点。</param>
    private void Strike(long target, Vector3 point, float at)
    {
        Note("穿枝触身", point, at, EffectEventKind.Contact, target);
        drawing.Touch(point, at);
        grand?.Touch(point, at);
        if (CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (cancelled || Map != World.world) return;
                float settledAt = (float)(Map.getCurWorldTime() - started);
                if (result.HealthLost > 0)
                {
                    Report("穿枝受伤", point, settledAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: point.z);
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("穿枝护盾吸收", point, settledAt, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
                else
                    Note(result.SettledCount == 0 ? "穿枝未结算" : "穿枝触而未伤", point, settledAt,
                        EffectEventKind.WorldResult, target);
            }))
            pending++;
        else
            Note("穿枝未结算", point, time, EffectEventKind.WorldResult, target);
    }

    /// <summary>用枝身整段宽度裁掉原版硬格、断地和敌方屏障后的路程。</summary>
    /// <param name="wanted">打算推进到的距离。</param>
    /// <param name="limit">最早挡住枝身的距离。</param>
    /// <param name="point">实际挡面上的撞点。</param>
    private bool FirstBlock(float wanted, out float limit, out Vector3 point)
    {
        var from = CrossSection(RootAt, BodyWidth);
        var to = CrossSection(wanted, BodyWidth);
        bool blocked = FirstBlock(Map, from, to, attackKingdom, Source.id, OpenTile, out float first, out point);
        limit = blocked ? Mathf.Lerp(RootAt, wanted, first) : wanted;
        return blocked;
    }

    internal static bool FirstBlock(MapBox map, in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
        long caster, Func<WorldTile, bool> open, out float first, out Vector3 point)
    {
        Vector3 low = Vector3.Min(Vector3.Min(from.A, from.B), Vector3.Min(to.A, to.B));
        Vector3 high = Vector3.Max(Vector3.Max(from.A, from.B), Vector3.Max(to.A, to.B));
        var groundFrom = from.At(from, 0f, Vector3.forward * from.A.z);
        var groundTo = to.At(to, 0f, Vector3.forward * to.A.z);
        first = float.PositiveInfinity;
        point = (to.A + to.B) * .5f;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int col = Mathf.CeilToInt(low.x) - 1; col <= Mathf.FloorToInt(high.x); col++)
        {
            if (open(map.GetTile(col, row))) continue;
            Vector3 centre = new(col + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(groundFrom, groundTo, cell, cell, out float fraction, out Vector3 meet, out _) ||
                fraction >= first) continue;
            first = fraction;
            point = new Vector3(Mathf.Clamp(meet.x, col, col + 1f), Mathf.Clamp(meet.y, row, row + 1f), from.A.z);
        }

        if (ConstructedAbilityService.TryClipSkySpear(from, to, kingdom, caster,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < first)
        {
            first = barrierAt;
            point = barrierPoint;
        }

        return first <= 1f;
    }

    /// <summary>枝芯从脚位抬起一点，宽度沿横轴展开。</summary>
    /// <param name="distance">截面离脚点的距离。</param>
    /// <param name="halfWidth">截面的半宽。</param>
    private AbilityCapsule CrossSection(float distance, float halfWidth)
    {
        Vector3 point = At(distance), width = across * halfWidth;
        return new AbilityCapsule(0, point - width, point + width, 0f, null);
    }

    /// <summary>从真实脚位量取枝芯上的一点。</summary>
    /// <param name="distance">沿锁定朝向的距离。</param>
    private Vector3 At(float distance) => foot + (Vector3)(forward * distance) + Vector3.forward * Lift;

    /// <summary>读取点正下方的原版格子。</summary>
    /// <param name="point">需要检查的地图位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只在有许可的连续陆地生长，墙格、硬格、活建筑和水面都挡枝。</summary>
    /// <param name="tile">枝身或受击脚点所在的原版格。</param>
    private bool OpenTile(WorldTile tile) => SupportsGrowth(tile) && order.WorldScope?.Allows(Definition, tile) != false;

    internal static bool SupportsGrowth(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;

    /// <summary>记录和画层使用同一枝芯坐标及真实高度。</summary>
    /// <param name="phase">实录阶段名。</param>
    /// <param name="point">实际世界位置。</param>
    /// <param name="at">本次施放的经过时间。</param>
    /// <param name="kind">阶段或接触的类别。</param>
    /// <param name="target">涉及的人物编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, forward, target, kind: kind, height: point.z);

    /// <summary>提前退出时报告当前枝尖，画层由共用施放入口回收。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && Map == World.world)
            Note("穿枝中止", At(front), time, EffectEventKind.Interrupted);
    }
}
