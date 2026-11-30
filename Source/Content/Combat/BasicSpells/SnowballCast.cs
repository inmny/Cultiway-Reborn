using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版持物挂点抛出一个雪球，在第一处实际触点碎开。</summary>
/// <param name="order">正式施放交来的目标和地图许可。</param>
/// <param name="targets">分层点将时记录本次施放已减速的人物。</param>
/// <param name="appearance">可选的翻卷外层及增长曲线。</param>
internal sealed partial class SnowballCast(ActiveAbilityTarget order, SpellPatternTargets targets = null,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Snowball", "element_root/water",
        Cost, Range, 0f, target => new SnowballCast(target), ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Control,
        Pattern = new("#d5efff")
        {
            Release = ReleaseAt, GroundContact = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Intercepted],
            Once = true, AimAtEnemies = true, VisualScale = true, VisualGrowth = true,
            Create = (_, aim, _, look, targets) => new SnowballCast(aim, targets, look),
        },
    };

    /// <summary>正式登记用的编号。</summary>
    internal const string AbilityId = "basic.snowball";

    /// <summary>灵力消耗、点选上限及实际球半径。距离以地块为单位。</summary>
    internal const float Cost = 3f, Range = 4.2f, Radius = .38f;

    /// <summary>出手、分段扫掠、碎雪收尾及减速的世界秒数。</summary>
    internal const float ReleaseAt = .14f, ScatterTime = .36f, SlowTime = .85f;
    private const float SweepStep = .015f;

    /// <summary>固定的瞄准点、出手方向和真实轨迹两端。</summary>
    private Vector2 aim, direction;
    private Vector3 launch, landing;

    /// <summary>供选敌、挡面和现有减速共用的施术人资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId;
    private float sourcePower;

    /// <summary>轨迹时间、抬升量及实际接触资料。</summary>
    private float time, flightTime, lift, impactAt = -1f;
    private bool released;
    private Contact impact;
    private Vector3 impactCentre;

    /// <summary>本次施放独立的主体、投影与碎雪画层。</summary>
    private SnowballDrawing drawing;

    /// <summary>巨相翻卷的松雪外层与其消退时间。</summary>
    private SnowballGrandDrawing grand;
    private float ScatterDuration => grand == null ? ScatterTime : SnowballGrandDrawing.ScatterDuration;

    /// <summary>已经离手的雪团自行飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定瞄准点和敌我关系，并记下最初的人物边界。</summary>
    /// <param name="input">正式入口带来的来源和实际瞄准点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        sourceId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, order.Object?.getID() ?? 0L);
        sourcePower = Source.GetExtend().GetPowerLevel();
        terrain = ConstructedAbilityService.BodyTerrain;
        ReadThrow();
        CaptureBodies();
        drawing = Own(new SnowballDrawing(Root, unchecked((int)Id), GroundAt));
        if (appearance.Target > 1f)
            grand = Own(new SnowballGrandDrawing(Root, unchecked((int)Id), GroundAt));
        Note("雪球成团", launch, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先读取出手，再沿短弧逐段扫掠。撞到东西后只推进碎雪。</summary>
    /// <param name="elapsed">从正式受理起算的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            terrain = ConstructedAbilityService.BodyTerrain;
            if (!released)
            {
                ReadThrow();
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    Note("雪球离手", launch, ReleaseAt, EffectEventKind.Released);
                }
            }

            CaptureBodies();
            if (released)
            {
                float plannedLanding = ReleaseAt + flightTime;
                for (float start = Mathf.Max(time, ReleaseAt); start < elapsed && impactAt < 0f;)
                {
                    float end = Mathf.Min(start + SweepStep, elapsed);
                    if (start < plannedLanding) end = Mathf.Min(end, plannedLanding);
                    Sweep(start, end, elapsed);
                    start = end;
                }
            }
        }

        time = elapsed;
        if (impactAt >= 0f && time >= impactAt + ScatterDuration)
        {
            Note("雪球散尽", impact.Point, impactAt + ScatterDuration, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>直接使用原版抛物的显示挂点，把画面纵向偏移拆为地图位置和离地高度。</summary>
    private void ReadThrow()
    {
        Vector2 feet = Source.current_position;
        Vector2 offset = Vector2.ClampMagnitude(aim - feet, Range);
        Vector2 target = feet + offset;
        Vector3 mount = Source.getThrowStartPosition();
        launch = new Vector3(mount.x, feet.y, mount.y - feet.y + GroundAt(feet));
        landing = new Vector3(target.x, target.y, GroundAt(target) + Radius);
        direction = (target - (Vector2)launch).normalized;
        if (direction == Vector2.zero) direction = Source.flip ? Vector2.right : Vector2.left;
        float reach = offset.magnitude / Range;
        flightTime = Mathf.Lerp(.24f, .42f, reach);
        lift = Mathf.Lerp(.30f, .55f, reach);
    }

    /// <summary>用实际挂点与计划落点求球心。飞行中地表降低时仍会落到真实地面。</summary>
    /// <param name="at">施放内的取样时点。</param>
    private Vector3 CentreAt(float at)
    {
        float progress = (at - ReleaseAt) / flightTime;
        Vector3 centre = Vector3.Lerp(launch, landing, progress);
        centre.z = Mathf.LerpUnclamped(launch.z, landing.z, progress) + 4f * lift * progress * (1f - progress);
        return centre;
    }

    /// <summary>只在最早接触时结算。碰到敌人则通过已有状态入口施加一次短减速。</summary>
    /// <param name="hit">已选出的最早触点。</param>
    /// <param name="centre">同一拍的雪团中心。</param>
    /// <param name="at">同一拍的实际世界时点。</param>
    private void Break(Contact hit, Vector3 centre, float at)
    {
        impact = hit;
        impactCentre = centre;
        impactAt = at;
        if (hit.Kind == Ending.Ground)
        {
            ReportResult(SpellResultKind.GroundContact, hit.Point, direction);
            Note("雪球触地", hit.Point, at, EffectEventKind.Contact);
        }
        else if (hit.Kind is Ending.Blocked or Ending.Ward)
        {
            Note("雪球遇阻", hit.Point, at, EffectEventKind.Clash);
            if (hit.Kind == Ending.Ward)
            {
                ReportResult(SpellResultKind.Intercepted, hit.Point, direction, height: hit.Point.z - GroundAt(hit.Point));
                Note("雪球触屏", hit.Point, at, EffectEventKind.Clash);
            }
        }
        else
        {
            Note("雪球触敌", hit.Point, at, EffectEventKind.Contact, hit.Target);
            Actor target = Map.units.get(hit.Target);
            if (!enemies.Matches(target)) return;
            Actor source = SourceAlive ? Source : null;
            var slow = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Slow, SlowTime, source, sourcePower);
            if (!slow.IsNull)
            {
                targets?.Mark(hit.Target);
                float remaining = slow.GetComponent<AliveTimeLimit>().value;
                Note("雪球减速", hit.Point, at, EffectEventKind.WorldResult, hit.Target, remaining);
            }
        }
    }

    /// <summary>把当前球心、挂点或实际触点与同一次飞行的碎屑一起交给画布。</summary>
    private void Draw()
    {
        float flightAt = impactAt >= 0f ? impactAt : time;
        float progress = Mathf.InverseLerp(ReleaseAt, ReleaseAt + flightTime, flightAt);
        Vector3 centre = impactAt >= 0f ? impactCentre : released ? CentreAt(time) : launch;
        drawing.BeginFrame(impactAt >= 0f ? impact.Point : centre);
        if (released)
        {
            for (int index = 0; index < 8; index++)
            {
                float born = ReleaseAt + .032f + .048f * index;
                if (born >= flightAt) break;
                float age = time - born;
                if (age < .13f) drawing.Trail(CentreAt(born), direction, age, index);
            }
        }

        if (impactAt >= 0f)
            drawing.Breaking(centre, impact.Point, impact.Normal, direction, progress, time - impactAt,
                impact.Kind == Ending.Ground);
        else
            drawing.Airborne(centre, direction, progress, released ? 1f : Mathf.InverseLerp(.012f, ReleaseAt, time));
        drawing.Publish();
        if (grand != null)
        {
            float growth = appearance.At(flightAt, appearance.Seconds) - 1f;
            float age = impactAt < 0f ? -1f : time - impactAt;
            grand.Draw(centre, impact.Point, impact.Normal, direction, progress, growth, age,
                impact.Kind == Ending.Ground);
        }
    }

    /// <summary>记录实际地图位置、离地高度、接触对象和已经确认的状态时长。</summary>
    /// <param name="phase">发生的动作。</param>
    /// <param name="point">共同空间中的位置。</param>
    /// <param name="at">施放内的时点。</param>
    /// <param name="kind">实录中的事件种类。</param>
    /// <param name="target">人物编号，没有则为零。</param>
    /// <param name="strength">已经施加的状态秒数。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0, float? strength = null) =>
        Report(phase, point, at, direction, target, kind: kind, strength: strength, height: point.z - GroundAt(point));

    /// <summary>取消时交回画层，并记录同世界内最后所在的位置。</summary>
    protected override void OnCancel()
    {
        if (Finished || Map != World.world || drawing == null) return;
        Vector3 point = impactAt >= 0f ? impact.Point : released ? CentreAt(time) : launch;
        Note("雪球中止", point, time, EffectEventKind.Interrupted);
    }
}
