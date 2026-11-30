using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选方向推出一道低矮的雷面，对碰到的地面敌人施加短硬直。普通雷面遇人即止，窄锋还可再碰一人。</summary>
/// <param name="order">本次点地请求的阵营与地块许可。</param>
/// <param name="spread">雷面展开程度，窄锋可透过一人，宽面在近处止步。</param>
/// <param name="appearance">只控制铜雷巨相的展开与生长。</param>
internal sealed partial class ThunderKnockCast(ActiveAbilityTarget order, float spread = 1f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderKnock", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#9dc9ff")
        {
            Release = ReleaseAt,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Intercepted],
            Create = (_, aim, part, look, _) => new ThunderKnockCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>基础法术的登记编号、灵力消耗和前缘最大行程。</summary>
    internal const string AbilityId = "basic.thunder_knock";
    internal const float Cost = 4f, Range = 3.2f;

    /// <summary>起势、匀速行进、前缘成形与状态的世界时间。</summary>
    internal const float ReleaseAt = .075f, Speed = 18f, FullAt = ReleaseAt + .40f / Speed;
    private const float StaggerTime = .40f;

    /// <summary>宽面牺牲行程换取横向拦截，窄锋保留原有行程。</summary>
    private float TravelRange => Mathf.Lerp(Range, 1.85f, spread - 1f);

    /// <summary>前缘的实际止点时间与横向半长。</summary>
    private float ReachAt => ReleaseAt + (TravelRange - EdgeRadius) / Speed;
    private float HalfSpan => EdgeSpan * spread;

    /// <summary>窄锋透过第一个身体之后还可前进，原术和宽面首次接触即停。</summary>
    private bool Piercing => spread < .8f;

    /// <summary>第一个窄锋触点单独收势，雷面继续前行。</summary>
    private ThunderKnockDrawing openingFlash;
    private Vector3 openingPoint;
    private float openingAt;
    private bool openingFaded;

    /// <summary>前缘横向半长、圆边半径、恒定离地轴高及贴地判定余量。</summary>
    internal const float EdgeSpan = .43f, EdgeRadius = .15f, EdgeHeight = .16f;
    private const float FootTolerance = .03f;

    /// <summary>附近敌人这一拍与上一拍的身体范围。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>离手时的脚点、固定来向、横向及真实止点。</summary>
    private Vector2 origin, forward;
    private Vector3 stop;

    /// <summary>出手人物的编号、敌我规则及受理时的战力。</summary>
    private long sourceId;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;

    /// <summary>画层、已推进的世界时间和实际停止那一帧的时间。</summary>
    private ThunderKnockDrawing drawing;
    private ThunderKnockGrandDrawing grand;
    private float stoppedHalfWidth;
    private bool contactFaded;
    private float DrawingLife => grand == null ? ThunderKnockDrawing.Life : ThunderKnockGrandDrawing.Fade;
    private float time, stoppedAt = -1f;
    private bool released;
    private ThunderKnockDrawing.Ending ending;

    /// <summary>选点只用于定向，允许瞄向墙格；施术者须站在可通过的地面上。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">正式入口提交的地图选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 point = target.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;
        return TileAt(map, point) is { } aimedTile && target.WorldScope?.Allows(AbilityId, aimedTile) != false &&
            IsOpen(TileAt(map, source.current_position), target.WorldScope);
    }

    /// <summary>基础法术的创建入口，建立失败时交由共用施放入口退回支付。</summary>
    /// <param name="input">正式施放资料。</param>
    /// <param name="target">地图选点和本次范围许可。</param>
    internal static ThunderKnockCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new ThunderKnockCast(target) : null;

    /// <summary>离手后，雷面与余形自行收束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>从受理时的选点锁定方向，并保存选敌和硬直结算所需资料。</summary>
    /// <param name="input">本次实际施术者、选点与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        sourceId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        sourcePower = Source.GetExtend().GetPowerLevel();
        drawing = Own(new ThunderKnockDrawing(Root, forward, OpenAt));
        if (appearance.NeedsScaleDrawing)
            grand = Own(new ThunderKnockGrandDrawing(Root, forward, OpenAt, appearance));
        CaptureBodies();
        RememberBodies();
        Report("叩雷起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>起势时跟随施术者脚点，出手后扫过真实行程，最后只推进触点上的余形。</summary>
    /// <param name="elapsed">从受理到这一帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !released && (!IsGrounded(Source) || !OpenAt(Source.current_position)))
            {
                Cancel();
                return;
            }

            if (!released)
            {
                origin = Source.current_position;
                if (elapsed >= ReleaseAt)
                {
                    released = true;
                    Report("叩雷推出", origin, ReleaseAt, forward, kind: EffectEventKind.Released, height: EdgeHeight);
                }
            }

            CaptureBodies();
            if (released)
            {
                float from = Mathf.Max(time, ReleaseAt), to = Mathf.Min(elapsed, ReachAt);
                if (from < FullAt && to > from) Sweep(from, Mathf.Min(to, FullAt), elapsed);
                if (stoppedAt < 0f && to > FullAt) Sweep(Mathf.Max(from, FullAt), to, elapsed);
                if (stoppedAt < 0f && to >= ReachAt)
                {
                    Vector3 face = (Vector3)(origin + forward * TravelRange) + Vector3.forward * EdgeHeight;
                    Stop(face, ReachAt, elapsed, ThunderKnockDrawing.Ending.Spent, "叩雷力尽", EffectEventKind.Recovering);
                }
            }

            if (stoppedAt < 0f) RememberBodies();
        }

        time = elapsed;
        if (openingFlash != null && !openingFaded)
        {
            float fade = (elapsed - openingAt) / ThunderKnockDrawing.Life;
            openingFlash.Finish(openingPoint, ThunderKnockDrawing.Ending.Contact, Mathf.Clamp01(fade), spread);
            openingFaded = fade >= 1f;
        }
        if (stoppedAt < 0f)
        {
            AbilityCapsule front = FrontAt(time);
            Vector3 face = (front.A + front.B) * .5f;
            float halfWidth = HalfSpan * FormAt(time);
            drawing.Travel(origin, face, halfWidth, front.Radius, time / ReleaseAt, time - ReleaseAt, spread);
            grand?.Draw(origin, face, Mathf.Max(.08f, halfWidth + front.Radius), elapsed, 0f);
        }
        else if (elapsed - stoppedAt < DrawingLife)
        {
            float age = elapsed - stoppedAt;
            if (!contactFaded)
            {
                drawing.Finish(stop, ending, Mathf.Clamp01(age / ThunderKnockDrawing.Life), spread);
                contactFaded = age >= ThunderKnockDrawing.Life;
            }
            grand?.Draw(origin, stop, stoppedHalfWidth, elapsed, age / DrawingLife);
        }
        else
        {
            Report("叩雷散尽", stop, elapsed, forward, kind: EffectEventKind.Completed, height: stop.z);
            Complete();
        }
    }

    /// <summary>确认地面敌人的身体触点后，当帧结算一次原有硬直，并立即刷新施法所读的属性。</summary>
    /// <param name="target">第一个实际碰到的原版敌人。</param>
    /// <param name="point">雷面碰到身体的位置与高度。</param>
    /// <param name="contactAt">从扫掠区间内插出的接触时点。</param>
    /// <param name="elapsed">这一帧实际写入状态的时间。</param>
    private void Strike(Actor target, Vector3 point, float contactAt, float elapsed)
    {
        bool continues = Piercing && excluded.Count == 0;
        excluded.Add(target.id);
        if (continues)
        {
            openingFlash = Own(new ThunderKnockDrawing(Root, forward, OpenAt));
            openingAt = elapsed;
            openingPoint = point;
            Report("叩雷穿锋", point, contactAt, forward, target.id, kind: EffectEventKind.Contact, height: point.z);
        }
        else
        {
            Stop(point, contactAt, elapsed, ThunderKnockDrawing.Ending.Contact, "叩雷接触", EffectEventKind.Contact, target.id);
        }
        float duration = ApplyStagger(target, SourceAlive ? Source : null, sourcePower, out bool interrupted);
        if (duration > 0f)
        {
            Report("叩雷硬直", point, elapsed, forward, target.id, kind: EffectEventKind.WorldResult,
                strength: duration, height: point.z);
            if (interrupted)
                ReportResult(SpellResultKind.Intercepted, point, forward, target.id, duration, height: point.z);
        }
        else
        {
            Report("叩雷抵抗", point, elapsed, forward, target.id, kind: EffectEventKind.WorldResult, height: point.z);
        }
    }

    internal static float ApplyStagger(Actor target, Actor source, float sourcePower, out bool interrupted)
    {
        interrupted = false;
        bool couldCast = target.canUseSpells();
        var stagger = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Stagger, StaggerTime, source, sourcePower);
        if (stagger.IsNull || stagger.Tags.Has<TagRecycle>()) return 0f;
        target.updateStats();
        interrupted = couldCast && !target.canUseSpells();
        return stagger.GetComponent<AliveTimeLimit>().value;
    }

    /// <summary>保存最先接触的位置，让结算与余形都从同一个点开始。</summary>
    /// <param name="point">真实接触或自然结束时的位置。</param>
    /// <param name="contactAt">接触在连续行程中的时点。</param>
    /// <param name="elapsed">真正观察到接触的更新时点。</param>
    /// <param name="result">余形的收尾方式。</param>
    /// <param name="phase">实录记录名。</param>
    /// <param name="kind">实录事件类别。</param>
    /// <param name="target">实际碰到的人物编号。</param>
    private void Stop(Vector3 point, float contactAt, float elapsed, ThunderKnockDrawing.Ending result,
        string phase, EffectEventKind kind, long target = 0)
    {
        stoppedHalfWidth = (HalfSpan + EdgeRadius) * FormAt(contactAt);
        stop = point;
        stoppedAt = elapsed;
        ending = result;
        Report(phase, point, contactAt, forward, target, kind: kind, height: point.z);
    }

    /// <summary>在同一个世界内中止时记录最后位置，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (Finished || drawing == null || Map != World.world) return;
        AbilityCapsule front = FrontAt(time);
        Vector3 point = stoppedAt >= 0f ? stop : (front.A + front.B) * .5f;
        Report("叩雷中止", point, time, forward, kind: EffectEventKind.Interrupted, height: point.z);
    }
}
