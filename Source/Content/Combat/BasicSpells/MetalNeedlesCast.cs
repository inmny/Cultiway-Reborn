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

/// <summary>掌前聚齐三支金针，同时向短扇面飞出，每支碰到第一个敌人便停下。</summary>
/// <param name="order">正式入口交来的瞄准、倍率和任务边界。</param>
/// <param name="appearance">巨相的外观倍率和长成时间。</param>
internal sealed partial class MetalNeedlesCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.metal_needles", "Cultiway.BasicSpell.MetalNeedles", "element_root/iron",
        5f, Range, 0f, target => new MetalNeedlesCast(target))
    {
        Pattern = new("#F8DB8D")
        {
            Release = ReleaseAt,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, look, _) => new MetalNeedlesCast(aim, look),
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived],
        },
    };

    /// <summary>以施术者出手时的脚下为准，金针最远飞到七格半。</summary>
    internal const float Range = 7.5f;

    /// <summary>两侧金针相对瞄准方向的夹角，以及每世界秒飞过的地块数。</summary>
    internal const float Spread = 20f, Speed = 22f;

    /// <summary>金针长、半宽和离手时针尖到施术者的距离，单位为地块。</summary>
    internal const float Length = 1.08f, HalfWidth = .115f, LaunchLead = 1.12f;

    /// <summary>齐发、飞尽、人物回正和余光退净的时点或时长，单位为世界秒。</summary>
    internal const float ReleaseAt = .25f, ReachAt = ReleaseAt + (Range - LaunchLead) / Speed,
        RecoverAt = .59f, FadeTime = .16f;

    /// <summary>一个敌人首次受击的基础金伤害，交给标准减伤和护盾结算。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>三条轨迹各自停下，记录本帧结束的轨迹以便按实际先后处理。</summary>
    private readonly Needle[] needles = { new(-1), new(0), new(1) };
    private readonly List<Needle> ended = new(3);

    /// <summary>同一敌人只提交一次伤害，身体仍可挡住随后飞来的金针。</summary>
    private readonly HashSet<long> struck = new();
    internal static readonly HashSet<long> NoExcludedBodies = new();

    /// <summary>选敌和碰撞读取前后两帧的真实身体边界。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>选定的瞄准点、朝向和掌前高度，齐发后固定朝向与起点。</summary>
    private Vector2 aim, forward;
    private Vector3 origin;

    /// <summary>上一帧时点、飞行结束情况及待收的受击回执。</summary>
    private float time;
    private Needle lastEnded;
    private int remaining, pendingDamage;
    private bool released, stopped;
    private MetalNeedlesDrawing drawing;

    /// <summary>已经离手的金针可在施术者离场后飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>采集瞄准和人物边界，在掌前开始聚拢。</summary>
    /// <param name="input">正式入口提供的来源、选点与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = Source.flip ? Vector2.right : Vector2.left;
        AimFromSource();
        remaining = needles.Length;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new MetalNeedlesDrawing(Root, appearance, Allows));
        Vector3 gathering = MetalNeedlesDrawing.ChargeTip(origin, forward, needles[1], 0f);
        Report("金针聚锋", gathering, 0f, forward, kind: EffectEventKind.Preparing, height: gathering.z);
        drawing.Draw(origin, forward, 0f, false, needles, true);
    }

    /// <summary>先更新聚势与离手，再扫过本帧飞行路段，最后等余光和受击回执结束。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (remaining > 0)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                AimFromSource();
                if (elapsed >= ReleaseAt) Release();
            }

            CaptureBodies();
            if (released) Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, ReachAt), elapsed);
            if (remaining > 0) RememberBodies();
        }

        time = elapsed;
        if (remaining == 0 && pendingDamage == 0 && elapsed >= Mathf.Max(RecoverAt, lastEnded.EndAt + SettleTime))
        {
            if (appearance.NeedsScaleDrawing)
                Report("金针巨锋合匣", lastEnded.EndPoint, elapsed, forward, kind: EffectEventKind.Completed);
            Report("金针收势", lastEnded.EndPoint, elapsed, forward, kind: EffectEventKind.Completed,
                height: lastEnded.EndPoint.z);
            Complete();
            return;
        }
        drawing.Draw(origin, forward, elapsed, released, needles, true);
    }

    /// <summary>在离手前从人物实际脚下更新三条地面射向和出手高度。</summary>
    private void AimFromSource()
    {
        origin = SpatialActorPose.Foot(Source) + Vector3.forward * (SpatialActorPose.Height(Source) * .53f);
        Vector2 offset = aim - (Vector2)origin;
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        Vector2 side = new(-forward.y, forward.x);
        foreach (Needle needle in needles)
        {
            float angle = needle.Lane * Spread * Mathf.Deg2Rad;
            needle.Direction = forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
        }
    }

    /// <summary>在同一个世界时点记录三支针各自的尖端、地面方向和离地高度。</summary>
    private void Release()
    {
        released = true;
        if (appearance.NeedsScaleDrawing)
            Report("金针巨锋开匣", origin, ReleaseAt, forward, kind: EffectEventKind.Active, height: origin.z);
        foreach (Needle needle in needles)
        {
            Vector3 tip = TipAt(needle, ReleaseAt);
            Report("金针离手", tip, ReleaseAt, needle.Direction, kind: EffectEventKind.Released, height: tip.z);
        }
    }

    /// <summary>飞行和绘制共用的针尖位置，高度保持在实际出手处。</summary>
    /// <param name="needle">沿自己的射向运动的金针。</param>
    /// <param name="at">出手至飞尽之间的世界时点。</param>
    private Vector3 TipAt(Needle needle, float at) =>
        origin + (Vector3)(needle.Direction * (LaunchLead + (at - ReleaseAt) * Speed));

    /// <summary>按已有的选敌方法采集本次短路径附近的人物。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, NoExcludedBodies, bodies);

    /// <summary>保存这一帧的身体边界，供下一次扫掠插值。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>以针身长度和宽度构造窄边界，前端与可见针尖齐平。</summary>
    /// <param name="needle">决定这一支针的真实轴向。</param>
    /// <param name="tip">本时点的针尖。</param>
    internal static AbilityCapsule Boundary(Vector2 direction, Vector3 tip)
    {
        Vector3 axis = direction;
        return new AbilityCapsule(0, tip - axis * (Length - HalfWidth), tip - axis * HalfWidth, HalfWidth, null);
    }

    /// <summary>求各针最先碰身的时点，再按先后记录结果和提交伤害。</summary>
    /// <param name="start">本帧有效飞行的开始时点。</param>
    /// <param name="end">本帧有效飞行的结束时点。</param>
    /// <param name="elapsed">本帧时点，用于截取身体同时移动的路段。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        float from = Mathf.InverseLerp(time, elapsed, start), to = Mathf.InverseLerp(time, elapsed, end);
        ended.Clear();
        foreach (Needle needle in needles)
        {
            if (needle.EndAt >= 0f) continue;
            Vector3 lastTip = TipAt(needle, end);
            var first = Boundary(needle.Direction, TipAt(needle, start));
            var last = Boundary(needle.Direction, lastTip);
            float earliest = float.PositiveInfinity;
            foreach (var body in bodies)
            {
                AbilityCapsule current = body.Boundary;
                if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
                var before = previous.At(current, from);
                var after = previous.At(current, to);
                if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 point, out _) ||
                    fraction > earliest || fraction == earliest && body.Id >= needle.Target ||
                    !Allows(Vector3.Lerp(before.A, after.A, fraction)) || !Allows(point)) continue;
                earliest = fraction;
                needle.Target = body.Id;
                needle.EndPoint = point;
            }

            if (needle.Target != 0)
                needle.EndAt = Mathf.Lerp(start, end, earliest);
            else if (end >= ReachAt)
            {
                needle.EndAt = ReachAt;
                needle.EndPoint = lastTip;
            }
            else continue;
            ended.Add(needle);
        }

        ended.Sort(static (left, right) =>
            left.EndAt != right.EndAt ? left.EndAt.CompareTo(right.EndAt) : left.Lane.CompareTo(right.Lane));
        foreach (Needle needle in ended) FinishNeedle(needle);
    }

    /// <summary>地图格子及正式任务边界必须允许命中。</summary>
    /// <param name="point">被击中者脚下或金针接触的实际地面坐标。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>每针记录自己的结果，同一目标只有第一次碰身提交标准伤害。</summary>
    /// <param name="needle">已停止飞行的金针。</param>
    private void FinishNeedle(Needle needle)
    {
        remaining--;
        lastEnded = needle;
        Vector3 point = needle.EndPoint;
        float at = needle.EndAt;
        long target = needle.Target;
        if (target == 0)
        {
            Report("金针掠空", point, at, needle.Direction, kind: EffectEventKind.Recovering, height: point.z);
            if (needle.Lane == 0 && Allows(point))
                ReportResult(SpellResultKind.Arrived, point, needle.Direction, height: point.z);
            return;
        }

        Report("金针触身", point, at, needle.Direction, target, kind: EffectEventKind.Contact, height: point.z);
        if (!struck.Add(target)) return;
        if (CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pendingDamage--;
                if (stopped || Map != World.world || result.SettledCount == 0 ||
                    result.HealthLost <= 0 && result.ShieldAbsorbed <= 0f) return;
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, point, needle.Direction, target, result.HealthLost,
                        height: point.z);
                Report("金针受击结算", point, at, needle.Direction, target, result.HealthLost, result.ShieldAbsorbed,
                    result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.Clash,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            }))
            pendingDamage++;
    }

    /// <summary>巨相余势独立收合，原版人物仍在原时点回正。</summary>
    private float SettleTime => appearance.NeedsScaleDrawing ? MetalNeedlesDrawing.GrandHold + MetalNeedlesDrawing.GrandFade : FadeTime;

    /// <summary>回收时停止记录迟到的受击回执，只有同世界内的中断写入事件。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (Finished || Map != World.world) return;
        Vector3 point = lastEnded?.EndPoint ?? (released ? TipAt(needles[1], time) :
            MetalNeedlesDrawing.ChargeTip(origin, forward, needles[1], time));
        Report("金针中止", point, time, forward, kind: EffectEventKind.Interrupted, height: point.z);
    }

    /// <summary>一支针的方向、停止时点和真实接触或掠空位置。</summary>
    /// <param name="lane">从一侧到另一侧的相对位置，中针为零。</param>
    internal sealed class Needle(int lane)
    {
        /// <summary>这一支针在扇面中的位置和实际飞行方向。</summary>
        public int Lane = lane;
        public Vector2 Direction;
        internal Func<float, Vector3> Route;

        /// <summary>飞行停止的时点、表面位置及首次碰到的敌人编号。</summary>
        public float EndAt = -1f;
        public Vector3 EndPoint;
        public long Target;
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && MetalNeedlesDrawing.PaintPose(actor, renderer, forward, time);
}
