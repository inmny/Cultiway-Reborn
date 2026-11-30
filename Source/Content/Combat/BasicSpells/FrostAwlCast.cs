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

/// <summary>向点选处斜送一枚短冰锥，第一次擦到身体、固体墙或地表便碎开。</summary>
/// <param name="order">本次施法的倍率、攻击归属和允许作用的区域。</param>
/// <param name="shape">冰锥的实体大小。</param>
/// <param name="appearance">冰晶从锥尖凝成多重晶棱的外观设置。</param>
/// <param name="targets">整阵共用的已受击人物记录。</param>
internal sealed partial class FrostAwlCast(ActiveAbilityTarget order, float shape = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostAwl", "skill_modifiers/freeze",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#b2e4f2")
        {
            Release = ReleaseAt, Power = true, Scale = true, VisualScale = true, VisualGrowth = true, Once = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
            Create = (_, aim, part, look, shared) => new FrostAwlCast(aim, part.Slot.Scale, look, shared),
        },
    };

    /// <summary>基础法术登记编号、实际耗费与点选距离。</summary>
    internal const string AbilityId = "basic.frost_awl";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>成锥、飞行和碎散的速度，以游戏世界时间为准。</summary>
    internal const float ReleaseAt = .19f, Speed = 9.6f, ShatterTime = .46f, BaseDamage = 15f;

    /// <summary>是否为有分脊和大碎片的冰锥。</summary>
    private bool GrandCrystal => appearance.Target > 1f;

    /// <summary>锥侧轮廓沿前向与高度排列，尖端是最先贴地的棱。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1.24f, .04f), new(-.95f, -.22f), new(-.56f, -.13f),
        new(0f, 0f), new(-.87f, .32f), new(-1.15f, .23f)
    ];

    /// <summary>固定的出手脚位、地图来向和锥体厚度方向。</summary>
    private Vector2 foot, forward;
    private FrostAwlDrawing drawing;

    /// <summary>离手、落地和实际碎裂处的尖端或表面坐标，第三轴是离地高度。</summary>
    private Vector3 launch, landing, impact, impactTip;

    /// <summary>锥体俯角、计划落地时点、上一帧时点与实际碎裂时点。</summary>
    private float pitch, landAt, time, impactAt = -1f;

    /// <summary>实际挡面与余屑的退向，以及本次伤害的归属和队列状态。</summary>
    private bool wallHit, pending, cancelled;
    private long casterId;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>发现碎裂时的实际世界时钟，用来定位稍后到达的受击回执。</summary>
    private double impactWorldTime;

    /// <summary>冰锥离手后由世界更新接管。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>创建一次受理后的施放。</summary>
    /// <param name="order">正式施法请求。</param>
    internal static PixelWorldCast Create(ActiveAbilityTarget order) => new FrostAwlCast(order);

    /// <summary>点选位置必须在原版地图及本次允许施法的区域内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">本次点选位置及允许区域。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget order)
    {
        Vector2 aim = order.Position;
        WorldTile tile = WallSparkContact.TileAt(World.world, aim);
        return tile != null && (aim - source.current_position).sqrMagnitude <= Range * Range &&
            order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>固定实际出手位置和落点；远处低飞斜入，近处缩短前送距离。</summary>
    /// <param name="input">正式入口提供的施术者、地图点位与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = Source.current_position;
        Vector2 offset = input.Target - foot;
        float distance = offset.magnitude;
        forward = distance > .0001f ? offset / distance : Source.flip ? Vector2.right : Vector2.left;
        launch = LaunchAt(new Vector3(foot.x, foot.y, Source.position_height), input.Target, forward);
        landing = input.Target;
        pitch = Pitch(launch, landing);
        landAt = ReleaseAt + Mathf.Max(.08f, Vector3.Distance(launch, landing) / Speed);
        if (Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        casterId = Source.id;
        enemies = new CombatTargeting.CastEnemies(casterId, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        drawing = Own(new FrostAwlDrawing(Root, (int)Id, foot, landing, appearance));
        Note("霜锥凝成", launch, 0f, EffectEventKind.Preparing);
        Draw(0f);
    }

    /// <summary>推进实际下斜路径，在同一帧内比较人体、墙与地面，再按首次触点碎散。</summary>
    /// <param name="elapsed">本次受理后经过的实际世界秒数。</param>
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
            CaptureBodies();
            if (time < ReleaseAt && elapsed >= ReleaseAt)
                Note("霜锥离手", launch, ReleaseAt, EffectEventKind.Released);
            if (elapsed >= ReleaseAt)
                Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, landAt), elapsed);
        }
        time = elapsed;
        if (impactAt >= 0f && elapsed >= impactAt + (GrandCrystal ? 1.06f : ShatterTime) && !pending)
        {
            Note("霜锥散尽", impact, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    /// <summary>从出手到落地始终单向下斜，场景边界只会将它提前截停。</summary>
    /// <param name="at">实际世界时点。</param>
    private Vector3 TipAt(float at) => Vector3.Lerp(launch, landing, Mathf.InverseLerp(ReleaseAt, landAt, at));

    internal static Vector3 LaunchAt(Vector3 source, Vector2 aim, Vector2 forward)
    {
        float distance = Vector2.Distance(source, aim);
        float lead = Mathf.Min(.88f, distance * .52f);
        return (Vector3)((Vector2)source + forward * lead) +
            Vector3.forward * ((distance - lead) * .45f + .16f + Mathf.Max(0f, source.z));
    }

    internal static float Pitch(Vector3 origin, Vector3 end) =>
        Mathf.Clamp((origin.z - end.z) / Mathf.Max(.1f, Vector2.Distance(origin, end)), .45f, 1.15f);

    private void Draw(float age)
    {
        if (impactAt >= 0f)
            drawing.Break(impactTip, impact, forward, pitch, wallHit, age - impactAt);
        else
            drawing.Show(TipAt(age), forward, pitch, shape, age, age / ReleaseAt, Mathf.Clamp01((age - ReleaseAt) * 14f));
    }

    /// <summary>同一个有厚度的轮廓用于作画及飞行接触。</summary>
    /// <param name="tip">锥尖的地面坐标和离地高度。</param>
    /// <param name="size">起手时的成形比例；完整冰锥取一。</param>
    internal static AbilityPrism Crystal(Vector3 tip, Vector2 forward, float pitch, float shape, float size = 1f)
    {
        float growth = Mathf.Max(0f, shape - 1f);
        Vector2 side = new(-forward.y, forward.x);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, ((Vector3)forward - Vector3.forward * pitch) * (size * (shape + growth * .60f)));
        frame.SetColumn(1, (Vector3)side * (.15f * size * (shape + growth * 1.80f)));
        frame.SetColumn(2, Vector3.forward * (size * (shape + growth * .55f)));
        frame.SetColumn(3, new Vector4(tip.x, tip.y, tip.z, 1f));
        return new AbilityPrism(Outline, frame);
    }

    /// <summary>提交一次首敌伤害，使用标准受击与护盾规则。</summary>
    /// <param name="target">实际触及的第一名敌人。</param>
    private void Strike(long target)
    {
        if (targets?.CanAffect(target) == false) return;
        pending = CombatDamageEffects.QueueContact(damage, target, impact, 1f, result =>
        {
            pending = false;
            if (cancelled || Map != World.world || result.SettledCount == 0) return;
            float settled = impactAt + (float)(Map.getCurWorldTime() - impactWorldTime);
            string phase = result.HealthLost > 0 ? "霜锥受伤" : "霜锥受击结算";
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, impact, forward, target, result.HealthLost, height: impact.z);
            Report(phase, impact, settled, forward, target, result.HealthLost, result.ShieldAbsorbed,
                result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.WorldResult,
                strength: Mathf.Max(result.HealthLost, result.ShieldAbsorbed), height: impact.z);
        });
        if (pending) targets?.Mark(target);
    }

    /// <summary>保留真实表面与当时的锥尖；碎片从这两个位置接上飞行剪影。</summary>
    /// <param name="tip">停止时的锥尖。</param>
    /// <param name="point">实际表面触点。</param>
    /// <param name="at">从前后原版帧之间估得的首次接触时点。</param>
    /// <param name="phase">提供给实录的事件名。</param>
    /// <param name="kind">共用事件种类。</param>
    /// <param name="target">触及的人物或格子编号。</param>
    private void Shatter(Vector3 tip, Vector3 point, float at, string phase, EffectEventKind kind, long target)
    {
        impactTip = tip;
        impact = point;
        impactAt = at;
        impactWorldTime = Map.getCurWorldTime();
        Note(phase, point, at, kind, target);
    }

    /// <summary>记录接触的实际高度，供原版实录按世界时点取帧。</summary>
    /// <param name="phase">本招阶段名。</param>
    /// <param name="point">本阶段的坐标及离地高度。</param>
    /// <param name="at">受理后已经过的世界秒。</param>
    /// <param name="kind">共用事件种类。</param>
    /// <param name="target">接触的人物或格子编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, forward, target, kind: kind, height: point.z);

    /// <summary>中断后停止接收伤害回执，并由共用入口回收画层。</summary>
    protected override void OnCancel() => cancelled = true;
}
