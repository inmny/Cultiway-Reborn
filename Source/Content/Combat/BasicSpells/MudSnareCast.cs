using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低送一块黏泥，只对点选敌人的实际脚点结算一次减速。</summary>
internal sealed class MudSnareCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MudSnare", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#b5a38a")
        {
            Release = Windup,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, _, look, _) => CanTarget(input.Source, aim) ? new MudSnareCast(aim, look) : null,
        },
    };

    /// <summary>基础法术编号、灵力消耗与最远脚距。</summary>
    internal const string AbilityId = "basic.mud_snare";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>收泥、送出与原有减速的时长，按世界秒计算。</summary>
    internal const float Windup = .14f, Travel = .24f, SlowDuration = 1f;

    /// <summary>减速保留踏步能力；泥块的半径用于沿途查挡。</summary>
    private const float MovePenalty = -.35f;
    internal const float MudRadius = .39f;

    /// <summary>泥丝最多牵连的脚距和时间，从实际减速时点量起。</summary>
    internal const float ThreadReach = .72f, ThreadHold = .22f;

    /// <summary>保存正式请求和点选时的人物资料，避免对象池换人。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor target;
    private readonly ActorData targetData;
    private readonly long targetId;

    /// <summary>只影响泥块和泥脊的画法。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>本次出手使用的敌我关系、来源战力和专属画层。</summary>
    private Kingdom attackKingdom;
    private float sourcePower;
    private MudSnareDrawing drawing;
    private MudSnareGrandDrawing grandDrawing;

    /// <summary>泥块当前位置及高度、出手高度与最近一段来向。</summary>
    private Vector3 point;
    private float releaseHeight;
    private Vector2 forward;

    /// <summary>阶段时点以及已经送出的路程比例，负时点表示该阶段尚未发生。</summary>
    private float time, travelled, releasedAt = -1f, stoppedAt = -1f, brokenAt = -1f;

    /// <summary>实际落上的减速，以及泥丝在接触之后最后连到的位置。</summary>
    private bool landed;
    private Entity slow;
    private Vector2 threadEnd;

    /// <summary>是否已经记录泥脊完全翻起的画面。</summary>
    private bool crestReported;

    /// <summary>固定目标身份，后续只接触这一个人。</summary>
    /// <param name="order">正式入口提交的敌人和任务限制。</param>
    /// <param name="appearance">阵位交来的巨相外观与生长时间。</param>
    private MudSnareCast(ActiveAbilityTarget order, SpellAppearance appearance = default)
    {
        this.order = order;
        this.appearance = appearance;
        target = order.Object.a;
        targetData = target.data;
        targetId = target.id;
    }

    /// <summary>受理时要求敌人有实地脚点且在射程内，沿途障碍留到泥块实际抵达时检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">选中的敌人和任务限制。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        World.world is { } map && source?.data != null && order.Object is Actor target && IsGrounded(map, target) &&
        SkillTargetRelationResolver.IsHostile(source, target, order.AttackKingdom) &&
        InReach(map, source, target, order);

    /// <summary>供基础法术登记使用的正式创建函数。</summary>
    /// <param name="input">共用入口给出的施术者和攻击阵营。</param>
    /// <param name="order">本次选中的对象。</param>
    internal static MudSnareCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanTarget(input.Source, order) ? new MudSnareCast(order) : null;

    /// <summary>已经停住的颜料画层可以在来源离场后自行收尾。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>读取实际脚位，在身前低处收起泥块。</summary>
    /// <param name="input">正式受理的实际来源、方向和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        attackKingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        sourcePower = Source.GetExtend().GetPowerLevel();
        forward = input.Right ? Vector2.right : Vector2.left;
        point = SpatialActorPose.Foot(Source);
        int seed = unchecked((int)Id);
        if (appearance.Target > 1f)
            grandDrawing = Own(new MudSnareGrandDrawing(Root, seed, appearance));
        else
            drawing = Own(new MudSnareDrawing(Root, seed));
        Note("黏泥收泥", EffectEventKind.Preparing);
        Prepare();
        Draw();
    }

    /// <summary>推进收泥和短抛，随后只推进实际停点的画面。</summary>
    /// <param name="elapsed">本次受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (stoppedAt < 0f)
        {
            if (!TargetAlive || !SkillTargetRelationResolver.IsHostile(Source, target, attackKingdom) ||
                !InReach(Map, Source, target, order))
                Stop("黏泥落空", EffectEventKind.WorldResult);
            else if (!IsGrounded(Map, target))
                Stop("黏泥脚点离地", EffectEventKind.WorldResult);
            else if (releasedAt < 0f)
                Prepare();
            else
                Fly();
        }

        if (stoppedAt >= 0f)
        {
            float after = time - stoppedAt;
            float finishAfter = landed ? grandDrawing?.ImpactTime ?? MudSnareDrawing.ImpactTime : MudSnareDrawing.MissTime;
            if (after >= finishAfter)
            {
                Note("黏泥收尽", EffectEventKind.Completed);
                Complete();
                return;
            }
            if (landed && brokenAt < 0f) FollowFoot(after);
        }
        Draw();
    }

    /// <summary>同一份人物资料仍在使用，且人物存活。</summary>
    private bool TargetAlive => target.data == targetData && !target.isRekt() && target.id == targetId && target.isAlive();

    /// <summary>收泥时在施术者当前脚边聚拢，出手后的泥块独立前进。</summary>
    private void Prepare()
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        Vector3 next = WindupPoint(Mathf.Clamp01(time / Windup));
        foot.z = next.z;
        if (TryStopAtBlock(foot, next)) return;
        point = next;
        if (time < Windup) return;

        releasedAt = time;
        releaseHeight = point.z;
        Note("黏泥送出", EffectEventKind.Released);
    }

    /// <summary>根据当前来向和实际脚位取收泥位置，近身选敌时缩短探出的距离。</summary>
    /// <param name="load">收泥完成比例。</param>
    private Vector3 WindupPoint(float load)
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        Vector2 toward = target.current_position - (Vector2)foot;
        float distance = toward.magnitude;
        if (distance > .0001f) forward = toward / distance;
        return ReadClodStart(foot, forward, distance, load);
    }

    internal static Vector3 ReadClodStart(Vector3 foot, Vector2 forward, float distance, float load) =>
        foot + (Vector3)(forward * Mathf.Min(distance * .45f, Mathf.Lerp(.27f, .39f, load))) +
        Vector3.forward * Mathf.Lerp(.16f, .22f, load);

    /// <summary>从泥块已抵达的位置扫到下一位置，最后一拍使用目标此刻的脚点。</summary>
    private void Fly()
    {
        float progress = Mathf.Clamp01((time - releasedAt) / Travel);
        float distance = progress * (1.45f - .45f * progress);
        float portion = progress >= 1f ? 1f : (distance - travelled) / Mathf.Max(.00001f, 1f - travelled);
        Vector2 foot = target.current_position;
        Vector3 next = Vector2.Lerp(point, foot, portion);
        next.z = releaseHeight * (1f - progress) + .20f * 4f * progress * (1f - progress);
        Vector2 step = next - point;
        if (step.sqrMagnitude > .000001f) forward = step.normalized;

        if (TryStopAtBlock(point, next)) return;
        point = next;
        travelled = distance;
        if (progress >= 1f) Settle();
    }

    /// <summary>比较原版墙格和正式屏障，停在泥块首次被截住的位置。</summary>
    /// <param name="from">泥块实际开始扫过的位置。</param>
    /// <param name="to">本步原本会到达的位置。</param>
    private bool TryStopAtBlock(Vector3 from, Vector3 to)
    {
        float first = FirstBlock(Map, Source, order, attackKingdom, from, to, MudRadius, planar: true);
        if (first > 1f) return false;
        point = Vector3.Lerp(from, to, first);
        Stop("黏泥遇阻", EffectEventKind.Clash);
        return true;
    }

    internal static float FirstBlock(MapBox map, Actor source, in ActiveAbilityTarget order, Kingdom kingdom,
        Vector3 from, Vector3 to, float radius, bool planar)
    {
        float first = float.PositiveInfinity;
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + radius);
        Vector3 start = planar ? (Vector3)(Vector2)from : from, end = planar ? (Vector3)(Vector2)to : to;
        var before = new AbilityCapsule(0, start, start, radius, null);
        var after = new AbilityCapsule(0, end, end, radius, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool permitted = tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type?.wall != true && tile.building?.isAlive() != true && permitted) continue;

            float low = planar ? -.5f : Mathf.Min(from.z, to.z) - radius - 1f;
            float high = planar ? .5f : Mathf.Max(from.z, to.z) + radius + 1f;
            if (!planar && permitted)
            {
                Vector2? height = tile.top_type?.wall == true ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                float floor = ConstructedAbilityService.BodyTerrain?.Sample(column + .5f, row + .5f) ?? 0f;
                low = height?.x ?? floor;
                high = height?.y ?? low + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f,
                    tile.building?.isAlive() == true ? 1f : .15f);
            }
            Vector3 centre = new(column + .5f, row + .5f, (low + high) * .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (AbilityPairSweep.Find(before, after, cell, cell, out float at, out _, out _))
                first = Mathf.Min(first, at);
        }

        float open = Mathf.Min(1f, first);
        if (open > 0f && ConstructedAbilityService.TryClipSweepRay(from, Vector3.Lerp(from, to, open),
                kingdom, source.id, out float fraction))
            first = open * fraction;
        return first;
    }

    /// <summary>先检查各来源的有效减速，再独立加入一份现有减速，让已到期的旧状态照常回收。</summary>
    private void Settle()
    {
        Note("黏泥触脚", EffectEventKind.Contact);
        if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Slow, out _))
        {
            Stop("黏泥已有减速", EffectEventKind.WorldResult);
            return;
        }

        slow = ApplySlow(target, Source, sourcePower);
        if (slow.IsNull)
        {
            Stop("黏泥减速未落上", EffectEventKind.WorldResult);
            return;
        }

        landed = true;
        threadEnd = point;
        stoppedAt = time;
        float duration = slow.GetComponent<AliveTimeLimit>().value;
        Report("黏泥减速", point, time, forward, targetId, kind: EffectEventKind.WorldResult, strength: duration);
        ReportResult(SpellResultKind.Arrived, point, forward, targetId, duration, height: point.z);
    }

    internal static Entity ApplySlow(Actor target, Actor source, float power) =>
        CombatStatusEffects.ApplyContactStatus(target, StatusEffects.Slow, SlowDuration,
            source, power, ConstructionStatusApplication.Stack, new BaseStats { [S.multiplier_speed] = MovePenalty });

    /// <summary>用实际脚步拉细泥丝；离地、走脱或减速移除后只在原处回缩。</summary>
    /// <param name="after">减速已经确认的世界秒数。</param>
    private void FollowFoot(float after)
    {
        if (after >= ThreadHold || !TargetAlive || !IsGrounded(Map, target) ||
            !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Slow, out Entity current) || current != slow)
        {
            brokenAt = time;
            return;
        }

        Vector2 step = target.current_position - (Vector2)point;
        threadEnd = (Vector2)point + Vector2.ClampMagnitude(step, ThreadReach);
        if (step.sqrMagnitude > ThreadReach * ThreadReach) brokenAt = time;
    }

    /// <summary>检查射程时使用双方的实际脚位，同时核对任务许可。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="source">施术者。</param>
    /// <param name="target">本次点选的人物。</param>
    /// <param name="order">正式请求中的任务限制。</param>
    private static bool InReach(MapBox map, Actor source, Actor target, in ActiveAbilityTarget order) =>
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        TileAt(map, target.current_position) is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    /// <summary>确认这一拍脚点仍在实地，排除游泳、飞行、抛离地面与乘船的人物。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="actor">实际目标。</param>
    internal static bool IsGrounded(MapBox map, Actor actor) =>
        actor?.data != null && actor.asset?.is_boat == false && actor.isAlive() && !actor.isInAir() &&
        !actor.isFlying() && actor.position_height <= .001f && !actor.isInsideSomething() &&
        !actor.isAffectedByLiquid() && TileAt(map, actor.current_position)?.Type is { ground: true, liquid: false };

    /// <summary>从实际坐标找所在格。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">世界平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>冻结泥块当前位置，启动无命中收势。</summary>
    /// <param name="phase">真实停止的原因。</param>
    /// <param name="kind">供导出的事件类别。</param>
    private void Stop(string phase, EffectEventKind kind)
    {
        stoppedAt = time;
        Note(phase, kind);
    }

    /// <summary>只用已经发生的动作和结算时点提交画面。</summary>
    private void Draw()
    {
        if (grandDrawing != null)
        {
            if (landed)
            {
                float age = time - stoppedAt;
                var crest = grandDrawing.DrawImpact(point, forward, age, threadEnd,
                    brokenAt < 0f ? -1f : time - brokenAt);
                if (!crestReported && age >= grandDrawing.GrowthTime)
                {
                    crestReported = true;
                    Report("黏泥泥脊翻成", point, time, forward, targetId, kind: EffectEventKind.Active,
                        strength: crest.Span, height: crest.Height);
                }
            }
            else
            {
                float actionTime = stoppedAt < 0f ? time : stoppedAt;
                grandDrawing.DrawClump(point, forward, actionTime,
                    releasedAt < 0f ? 0f : Mathf.Clamp01((actionTime - releasedAt) / Travel),
                    stoppedAt < 0f ? 0f : (time - stoppedAt) / MudSnareDrawing.MissTime);
            }
            return;
        }
        if (landed)
            drawing.DrawImpact(point, forward, time - stoppedAt, threadEnd, brokenAt < 0f ? -1f : time - brokenAt);
        else
        {
            float actionTime = stoppedAt < 0f ? time : stoppedAt;
            drawing.DrawClump(point, forward, Mathf.Clamp01(actionTime / Windup),
                releasedAt < 0f ? -1f : Mathf.Clamp01((actionTime - releasedAt) / Travel),
                stoppedAt < 0f ? -1f : (time - stoppedAt) / MudSnareDrawing.MissTime);
        }
    }

    /// <summary>在当前世界内遭中断时记录泥块最后的位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && (drawing != null || grandDrawing != null) && Map == World.world)
            Note("黏泥中断", EffectEventKind.Interrupted);
    }

    /// <summary>记录泥块的实际地图位置、离地高度及这次动作。</summary>
    /// <param name="phase">已经发生的阶段。</param>
    /// <param name="kind">供导出的事件类别。</param>
    private void Note(string phase, EffectEventKind kind) =>
        Report(phase, point, time, forward, targetId, kind: kind, height: point.z);
}
