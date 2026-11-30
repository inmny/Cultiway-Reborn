using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在实际脚前翻开一片硬霜，贴地滑至首次触脚、挡面或点选终点。</summary>
/// <param name="order">本次基础法术请求及其地图许可。</param>
/// <param name="widthScale">左右折面的宽度倍率。</param>
/// <param name="appearance">巨相棱翼的生长倍率和时间。</param>
internal sealed class FrostFoldCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostFold", "skill_modifiers/freeze",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#a6d9f4")
        {
            Sequential = true,
            AimAtEnemies = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = ReleaseAt,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Intercepted],
            Create = (input, aim, part, look, _) =>
                CanTarget(input.Source, aim) ? new FrostFoldCast(aim, part.Slot.Scale, look) : null,
        },
    };

    /// <summary>共用登记编号、灵力消耗与最大点选距离。</summary>
    internal const string AbilityId = "basic.frost_fold";
    internal const float Cost = 3f, Range = 3.4f;

    /// <summary>从受理量起的翻折、行进和整身回正时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .20f, SlideUntil = .57f, PoseUntil = .34f;

    /// <summary>展开的霜面尺寸、从脚边伸出的初始距离和单次减速时长。</summary>
    internal const float Length = .74f, HalfWidth = .26f;
    internal const float FirstDepth = .08f, SlowTime = .85f;
    private const float FootHeight = .06f;

    /// <summary>以霜面前沿为原点。两侧折面共用这些边角，碰撞读同一轮廓。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1f, -.78f), new(-.81f, -1f), new(-.13f, -.94f), new(0f, -.71f),
        new(0f, .74f), new(-.17f, 1f), new(-.88f, .93f), new(-1f, .69f)
    ];

    /// <summary>既有减速本次采用的倍率修正，保留正常走动能力。</summary>
    internal static readonly BaseStats SlowStats = new() { [S.multiplier_speed] = -.35f };

    /// <summary>前后两帧都接地时，才插算人物在这一帧之间的脚步。</summary>
    private Dictionary<long, Vector2> previousFeet = new(), feet = new();

    /// <summary>固定的起脚点、短路朝向、横向和实际前沿。</summary>
    private Vector2 origin, forward, side, front, touch;
    private float reach, depth;
    private bool facingRight;

    /// <summary>敌我关系、来源境界、整身动作和画层。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;
    private BodyControlLease stance;
    private FrostFoldDrawing drawing;

    /// <summary>世界时间、实际停点及决定收折样式的结果。</summary>
    private float time, stoppedAt = -1f;
    private bool released;
    private FrostFoldEnding ending;

    /// <summary>登记入口可在支付前确认施术人能原地翻霜、目标点在短路内。</summary>
    /// <param name="source">实际施术人。</param>
    /// <param name="target">点选位置及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) ||
            target.WorldScope?.IsValid() == false) return false;

        WorldTile foot = TileAt(map, source.current_position);
        float squared = ((Vector2)target.Position - source.current_position).sqrMagnitude;
        return squared > .0001f && squared <= Range * Range && IsOpen(foot) &&
            target.WorldScope?.Allows(AbilityId, foot) != false;
    }

    /// <summary>正式入口确认施术人和脚下通路起点后再创建本次动作。</summary>
    /// <param name="input">共用入口的施术人和方向。</param>
    /// <param name="target">本次点选和地图许可。</param>
    internal static FrostFoldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new FrostFoldCast(target) : null;

    /// <summary>出手后霜面沿既定短路行进，施术人离场也能在原地收尽。</summary>
    protected override bool SurvivesSource => released || stoppedAt >= 0f;

    /// <summary>固定真实脚点和来向，准备原版整身的短促翻折动作。</summary>
    /// <param name="input">正式受理的方向、坐标和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = SpatialActorPose.Foot(Source);
        Vector2 aim = input.Target - origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : input.Right ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : input.Right;
        reach = Mathf.Clamp(aim.magnitude, Length, Range);
        front = origin;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        sourcePower = Source.GetExtend().GetPowerLevel();
        drawing = Own(new FrostFoldDrawing(Root, forward, side, HalfWidth * widthScale, appearance));
        CaptureFeet(previousFeet);
        Report("霜折起势", origin, 0f, forward, kind: EffectEventKind.Preparing, strength: reach);
    }

    /// <summary>先沿脚下铺开薄面，再沿同一路扫到首次触点，最后只推进收折画面。</summary>
    /// <param name="elapsed">受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null || order.WorldScope?.IsValid() == false || !released && stoppedAt < 0f &&
            (stance?.IsHeld != true || !IsGrounded(Source) || !Allows(origin) ||
             (Source.current_position - origin).sqrMagnitude > .16f * .16f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (stoppedAt < 0f)
        {
            CaptureFeet(feet);
            if (!released)
            {
                float until = Mathf.Min(elapsed, ReleaseAt);
                Sweep(time, until, elapsed, Mathf.Lerp(FirstDepth, Length, until / ReleaseAt), false);
                if (stoppedAt < 0f && elapsed >= ReleaseAt)
                {
                    released = true;
                    Report("霜折出手", front, ReleaseAt, forward, kind: EffectEventKind.Released);
                }
            }
            if (stoppedAt < 0f && released)
            {
                float until = Mathf.Min(elapsed, SlideUntil);
                Sweep(Mathf.Max(time, ReleaseAt), until, elapsed,
                    Mathf.Lerp(Length, reach, Mathf.InverseLerp(ReleaseAt, SlideUntil, until)), true);
                if (stoppedAt < 0f && elapsed >= SlideUntil)
                {
                    Stop(front, SlideUntil, FrostFoldEnding.Empty, "霜折空线", EffectEventKind.Recovering);
                    // 探路接续只认薄霜完整扫到的干地终点。
                    if (Allows(front))
                        ReportResult(SpellResultKind.GroundContact, front, forward);
                }
            }
            (previousFeet, feet) = (feet, previousFeet);
        }

        if (time < PoseUntil && elapsed >= PoseUntil) stance.Dispose();
        time = elapsed;
        if (stoppedAt >= 0f && time - stoppedAt >= FrostFoldDrawing.TailTime)
        {
            Report("霜折收尽", front, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(front, depth, time, stoppedAt, touch, ending);
    }

    /// <summary>沿霜面的真实边界比较挡面和人物脚步，同一时点由挡面优先截住。</summary>
    /// <param name="start">本段生效起点，单位为施放后世界秒。</param>
    /// <param name="end">本段生效终点。</param>
    /// <param name="elapsed">当前帧的完整世界秒数，用于插算人物脚步。</param>
    /// <param name="nextDepth">本段计划抵达的前沿距离。</param>
    /// <param name="canTouch">按平以后才开始接触人物。</param>
    private void Sweep(float start, float end, float elapsed, float nextDepth, bool canTouch)
    {
        Vector2 next = origin + forward * nextDepth;
        AbilityCapsule before = Sheet(front, depth), after = Sheet(next, nextDepth);
        float blocked = FirstBlock(before, after, out Vector2 wall);
        float first = blocked;
        long winner = 0;
        Vector2 foot = default;
        if (canTouch)
        {
            float from = Mathf.InverseLerp(time, elapsed, start), to = Mathf.InverseLerp(time, elapsed, end);
            foreach (var candidate in feet)
            {
                bool tracked = previousFeet.TryGetValue(candidate.Key, out Vector2 previous);
                if (!tracked && end < elapsed) continue;

                Vector2 last = tracked ? Vector2.Lerp(previous, candidate.Value, to) : candidate.Value;
                Vector2 initial = tracked ? Vector2.Lerp(previous, candidate.Value, from) : last;
                if (!AbilityPairSweep.Find(tracked ? before : after, after, Mark(initial), Mark(last),
                        out float at, out _, out _))
                {
                    // 寻敌会把前沿恰好送到脚点，逐步推进可能因舍入越过最后一刻。
                    // 直接复核末态的霜面；后面的判断仍让同一时刻的挡面优先。
                    if (after.Prism.Pose.Line(last, last, out _, out _) > .00001f) continue;
                    at = 1f;
                }
                if (!tracked) at = 1f;
                if (at >= blocked || at > first || at == first && candidate.Key >= winner) continue;

                Vector2 contact = Vector2.Lerp(initial, last, at);
                if (!Allows(contact)) continue;
                winner = candidate.Key;
                first = at;
                foot = contact;
            }
        }

        depth = Mathf.Lerp(depth, nextDepth, Mathf.Min(1f, first));
        front = origin + forward * depth;
        if (winner != 0)
        {
            Settle(winner, foot, Mathf.Lerp(start, end, first));
        }
        else if (blocked <= 1f)
        {
            Stop(wall, Mathf.Lerp(start, end, blocked), FrostFoldEnding.Wall, "霜折撞墙", EffectEventKind.Clash);
        }
    }

    /// <summary>只提交一次既有的减速。减速接收成功时记录实际时长。</summary>
    /// <param name="targetId">最先碰到的接地敌人。</param>
    /// <param name="foot">本次接触的实际脚点。</param>
    /// <param name="at">接触所在的世界时点。</param>
    private void Settle(long targetId, Vector2 foot, float at)
    {
        Stop(foot, at, FrostFoldEnding.Contact, "霜折触脚", EffectEventKind.Contact, targetId);
        Actor target = Map.units.get(targetId);
        if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Slow, out _)) return;
        var slow = CombatStatusEffects.ApplyContactStatus(target, StatusEffects.Slow, SlowTime,
            SourceAlive ? Source : null, sourcePower, ConstructionStatusApplication.Stack, SlowStats);
        if (!slow.IsNull && !slow.Tags.Has<TagRecycle>())
        {
            float duration = slow.GetComponent<AliveTimeLimit>().value;
            Report("霜折减速", foot, at, forward, targetId, kind: EffectEventKind.WorldResult,
                strength: duration);
            ReportResult(SpellResultKind.Intercepted, foot, forward, targetId, duration);
        }
    }

    /// <summary>保留当前实际接地的敌人，离地人物不会阻挡霜面。</summary>
    /// <param name="result">本帧的脚点记录。</param>
    private void CaptureFeet(Dictionary<long, Vector2> result)
    {
        result.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range + 1f, enemies))
            if (IsGrounded(actor) && Allows(actor.current_position))
                result[actor.id] = SpatialActorPose.Foot(actor);
    }

    /// <summary>找薄面的第一处挡面，涵盖原版墙格和共用敌方硬屏障。</summary>
    /// <param name="before">这一小段开始时的霜面。</param>
    /// <param name="after">未遇阻时的小段末态。</param>
    /// <param name="point">真正接触挡面的地图位置。</param>
    private float FirstBlock(in AbilityCapsule before, in AbilityCapsule after, out Vector2 point)
    {
        float at = ClipSheet(Map, Allows, before, after, kingdom, Source.id, out Vector3 hit);
        point = hit;
        return at;
    }

    internal static float ClipSheet(MapBox map, Func<Vector2, bool> allows, in AbilityCapsule before,
        in AbilityCapsule after, Kingdom kingdom, long sourceId, out Vector3 point)
    {
        float first = float.PositiveInfinity;
        point = default;
        Bounds bounds = before.Prism.Pose.Bounds();
        bounds.Encapsulate(after.Prism.Pose.Bounds());
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int col = Mathf.CeilToInt(bounds.min.x) - 1; col <= Mathf.FloorToInt(bounds.max.x); col++)
        {
            WorldTile tile = map.GetTile(col, row);
            if (IsOpen(tile) && allows(tile.posV3)) continue;

            Vector3 centre = new(col + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 hit, out _) ||
                at >= first) continue;
            first = at;
            point = hit;
        }

        if (ConstructedAbilityService.TryClipSnowball(before, after, kingdom, sourceId, out float barrier,
                out Vector3 surface, out _) && barrier < first)
        {
            first = barrier;
            point = surface;
        }
        return first;
    }

    /// <summary>将画面共用的轮廓摆到实际前沿，翻出阶段沿前后轴展开。</summary>
    /// <param name="edge">这一拍的前沿中心。</param>
    /// <param name="distance">从施术脚点量到前沿的距离。</param>
    private AbilityCapsule Sheet(Vector2 edge, float distance)
        => MakeSheet(edge, Mathf.Clamp(distance, .002f, Length), forward, HalfWidth * widthScale, 1f);

    internal static AbilityCapsule MakeSheet(Vector3 edge, float length, Vector2 forward, float halfWidth, float height)
    {
        Vector2 side = new(-forward.y, forward.x);
        Matrix4x4 pose = Matrix4x4.identity;
        pose.SetColumn(0, (Vector3)(forward * length));
        pose.SetColumn(1, new Vector4(0f, 0f, .035f * height, 0f));
        pose.SetColumn(2, (Vector3)(side * halfWidth));
        pose.SetColumn(3, new Vector4(edge.x, edge.y, edge.z + .033f * height, 1f));
        return new AbilityCapsule(0, edge, edge, 0f, null, prism: new AbilityPrism(Outline, pose));
    }

    /// <summary>脚下接触按脚点求交，人物身体与悬空贴图不参加。</summary>
    /// <param name="foot">已确认接地的实际地图位置。</param>
    private static AbilityCapsule Mark(Vector2 foot) => new(0, foot, foot, 0f, null);

    /// <summary>判断霜面能滑过的实地及本次的地图许可。</summary>
    /// <param name="point">当前地图上的脚点。</param>
    private bool Allows(Vector2 point) => TileAt(Map, point) is { } tile && IsOpen(tile) &&
        order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>从地图位置找到原版地格。</summary>
    /// <param name="map">所属原版世界。</param>
    /// <param name="point">实际世界平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>硬墙、山体和断开的实地截住薄面。</summary>
    /// <param name="tile">实际扫到的原版地块。</param>
    private static bool IsOpen(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false } &&
        tile.top_type?.wall != true;

    /// <summary>只有贴着地面的原版人物才参与翻霜或触脚。</summary>
    /// <param name="actor">施术人或本帧候选敌人。</param>
    internal static bool IsGrounded(Actor actor) => actor.asset?.is_boat == false &&
        actor.position_height <= FootHeight && !actor.isInAir() && !actor.isFlying() &&
        !actor.isInsideSomething() && !actor.under_forces && !actor.isAffectedByLiquid();

    /// <summary>固定薄面的停点并记录实际收势原因。</summary>
    /// <param name="point">实际脚点、挡面接点或空线终点。</param>
    /// <param name="at">实际停下时的施放后秒数。</param>
    /// <param name="result">画面需要遵循的实际结果。</param>
    /// <param name="phase">实录读取的事件名称。</param>
    /// <param name="kind">事件的共用类别。</param>
    /// <param name="target">被触到的人物编号。</param>
    private void Stop(Vector2 point, float at, FrostFoldEnding result, string phase, EffectEventKind kind, long target = 0)
    {
        touch = point;
        stoppedAt = at;
        ending = result;
        Report(phase, point, at, forward, target, kind: kind);
    }

    /// <summary>原版整身先向侧轴收力，压出霜面后回正，脚点留在原处。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">本人的原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && stance?.IsHeld == true &&
               PaintFold(actor, renderer, forward, time, facingRight);
    }

    internal static bool PaintFold(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool? right = null)
    {
        if (time < 0f || renderer.sprite == null || time >= PoseUntil) return false;
        Vector2 side = new(-forward.y, forward.x);
        float load = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float press = Mathf.InverseLerp(.12f, ReleaseAt, time) * (1f - Mathf.InverseLerp(ReleaseAt, PoseUntil, time));
        float scale = Mathf.Abs(renderer.transform.lossyScale.y);
        Vector3 lean = (Vector3)(side * (.10f * load) + forward * (.15f * press - .10f * load)) -
            Vector3.forward * (.08f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: right ?? (Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip));
        return true;
    }

    /// <summary>退出时由共用施放收回整身动作和透明画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Report("霜折中断", front, time, forward, kind: EffectEventKind.Interrupted);
    }
}
