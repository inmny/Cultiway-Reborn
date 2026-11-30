using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>升棱从掌边沿选定地面路线向上划弧，第一次碰到空中敌人或挡面便结束飞行。</summary>
/// <param name="order">本次施放的地块许可、攻击阵营和伤害倍率。</param>
/// <param name="width">冰棱横向厚度倍率。</param>
/// <param name="appearance">巨相的成长时间和最大体型。</param>
internal sealed partial class RisingPrismCast(ActiveAbilityTarget order, float width = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RisingPrism", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#bae7f8")
        {
            Release = Windup,
            Sequential = true,
            Power = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, _) => CanAim(input.Source, aim)
                ? new RisingPrismCast(aim, part.Slot.Scale, look) : null,
        },
    };

    /// <summary>登记编号、灵力费用和点选距离。</summary>
    internal const string AbilityId = "basic.rising_prism";
    internal const float Cost = 5f, Range = 4.2f;

    /// <summary>基础冰伤，以及起手、回正、飞行扫掠和收尾的秒数。</summary>
    internal const float BaseDamage = 20f, Windup = .135f, Recovery = .12f, SweepStep = .018f, Fade = .32f;

    /// <summary>本招的巨相上限与碎面收势时长。</summary>
    internal const float GrandLimit = 7.2f, GrandFade = .68f;
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>局部侧视的三角轮廓，沿横向加厚。画面与接触共用这些角点。</summary>
    private static readonly Vector2[] Outline = { new(-.50f, -.14f), new(.52f, -.045f), new(-.19f, .29f) };

    /// <summary>受理时锁定点选，离手时锁定起终点、方向和体型。</summary>
    private Vector2 aim, facing;
    private Vector3 launch, travel;
    private float flightTime, bodyScale;

    /// <summary>当前地表、出手者和受击请求。</summary>
    private AbilityHeightField terrain;
    private Kingdom kingdom;
    private long sourceId;
    private GetHitEvent damage;

    /// <summary>本次姿势、画层和动画时钟。</summary>
    private BodyControlLease stance;
    private RisingPrismDrawing drawing;
    private float time, releasedAt = -1f, stoppedAt = -1f;
    private bool waitingForDamage, cancelled;

    /// <summary>停下时的实体、实际触点和余屑出射方向。</summary>
    private AbilityCapsule stoppedShape;
    private Vector3 contact, scatter;
    private bool shattered;

    /// <summary>检查点选确实给出了短程方向和受许可的地图位置。</summary>
    /// <param name="source">施术者。</param><param name="request">本次点选。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget request)
    {
        if (source?.data == null || request.WorldScope?.IsValid() == false ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance)) return false;
        Vector2 point = request.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        return distance >= .36f * .36f && distance <= Range * Range && Allows(World.world, request, point);
    }

    /// <summary>供点选法术登记调用，失败时由共用入口退回支付。</summary>
    /// <param name="input">共用入口交付的来源和阵营。</param><param name="request">本次点选。</param>
    internal static RisingPrismCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanAim(input.Source, request) ? new RisingPrismCast(request) : null;

    /// <summary>离手以后实体沿固定路线独自飞完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>确定点选路线，收肩并在掌边凝出冰棱。</summary>
    /// <param name="input">共用入口交付的来源和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = order.Position;
        facing = (aim - Source.current_position).normalized;
        sourceId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        stance = Own(BodyControlState.TryAcquire(sourceId, BodyOccupancy.Stance, facing));
        Source.stopMovement();
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new RisingPrismDrawing(Root, unchecked((int)Id), IsGrand));
        terrain = ConstructedAbilityService.BodyTerrain;
        bodyScale = Mathf.Clamp(SpatialActorPose.Height(Source), .55f, 1.15f);
        SampleBodies(Source.current_position);
        RememberBodies();
        Note("升棱凝形", Hand(0f), 0f, EffectEventKind.Preparing);
    }

    /// <summary>先推进掌边动作，再按小段扫掠上升弧，最后从真实触点收掉余屑。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || releasedAt < 0f && !stance.IsHeld)
        {
            Cancel();
            return;
        }

        terrain = ConstructedAbilityService.BodyTerrain;
        if (releasedAt < 0f)
        {
            if (elapsed < Windup)
            {
                time = elapsed;
                Vector3 hand = Hand(elapsed / Windup);
                var shape = Prism(hand, new Vector3(facing.x, facing.y, .2f), .26f + .74f * elapsed / Windup);
                drawing.Flight(shape, Floor(hand), facing, facing.y > .2f, Source.current_position, aim,
                    Mathf.Clamp01(elapsed / Windup * 1.7f));
                return;
            }
            Release(elapsed);
        }

        if (elapsed >= releasedAt + Recovery && stance.IsHeld) stance.Dispose();
        if (stoppedAt < 0f) FollowArc(elapsed);
        time = elapsed;
        if (stoppedAt < 0f)
        {
            AbilityCapsule shape = ShapeAt(time);
            drawing.Flight(shape, Floor(shape.A), facing, facing.y > .2f && time - releasedAt < .08f,
                launch, shape.A, 1f);
            return;
        }

        float fade = IsGrand ? GrandFade : Fade;
        if (time < stoppedAt + fade || waitingForDamage)
        {
            drawing.End(stoppedShape, contact, Floor(contact), Floor(stoppedShape.A), facing, scatter, launch,
                (time - stoppedAt) / fade, shattered);
            return;
        }
        Note("升棱散尽", contact, time, EffectEventKind.Completed);
        Complete();
    }

    /// <summary>从真实掌边出手，冻结离手点、点选终点和上升曲线。</summary>
    /// <param name="at">实际离手时点。</param>
    private void Release(float at)
    {
        launch = Hand(1f);
        float bodyHeight = SpatialActorPose.Height(Source);
        float top = Mathf.Max(launch.z + .65f * bodyHeight, Floor(aim) + 1.65f * bodyHeight);
        if (IsGrand) top += (Mathf.Min(appearance.Target, GrandLimit) - 1f) * .82f;
        travel = new Vector3(aim.x, aim.y, top) - launch;
        flightTime = Mathf.Lerp(.26f, .58f, ((Vector2)travel).magnitude / Range);
        if (IsGrand) flightTime += .32f;
        releasedAt = time = at;
        SampleBodies(launch);
        RememberBodies();
        Note("升棱离手", launch, at, EffectEventKind.Released);
    }

    /// <summary>用同一段单向抬升的曲线取冰棱中心和实时倾角。</summary>
    /// <param name="at">本次施放中的时点。</param>
    private AbilityCapsule ShapeAt(float at)
    {
        float step = Mathf.Clamp01((at - releasedAt) / flightTime);
        Vector3 centre = launch + travel * step;
        centre.z = launch.z + travel.z * step * (.28f + .72f * step);
        float size = 1f;
        if (IsGrand)
        {
            float growth = Mathf.Min(appearance.Seconds > 0f ? appearance.Seconds : flightTime, flightTime);
            size = Mathf.Min(appearance.At(at - releasedAt, growth), GrandLimit);
        }
        return Prism(centre, new Vector3(travel.x, travel.y, travel.z * (.28f + 1.44f * step)), size);
    }

    /// <summary>让冰棱的长轴贴住实际切线，略侧翻以露出有厚度的斜面。</summary>
    /// <param name="centre">真实冰棱中心。</param><param name="axis">实际来向。</param><param name="size">凝形比例。</param>
    private AbilityCapsule Prism(Vector3 centre, Vector3 axis, float size) =>
        Prism(centre, axis, size * bodyScale, width * (IsGrand ? 1.6f : 1f));

    internal static AbilityCapsule Prism(Vector3 centre, Vector3 axis, float scale, float width)
    {
        Vector3 along = axis.normalized;
        Vector3 side = Vector3.Cross(Vector3.forward, along).normalized;
        Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, side), side) * Quaternion.Euler(19f, 0f, 0f);
        float thickness = .235f * scale * width;
        Matrix4x4 frame = Matrix4x4.TRS(centre, rotation, new Vector3(scale, thickness, scale));
        frame.SetColumn(1, frame.GetColumn(1) + frame.GetColumn(0) * .14f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame),
            sweepPose: new AbilitySweepPose(centre, rotation));
    }

    /// <summary>掌边随施术者脚高移动，按点选远近收住前伸量。</summary>
    /// <param name="lift">收肩至送出的进度。</param>
    private Vector3 Hand(float lift) => Hand(Source, facing, aim, bodyScale, lift) +
        Vector3.forward * Floor(Source.current_position);

    internal static Vector3 Hand(Actor actor, Vector2 facing, Vector2 aim, float bodyScale, float lift)
    {
        float reach = Mathf.Min(.38f, Vector2.Distance(actor.current_position, aim) * .55f);
        Vector3 point = SpatialActorPose.Hand(actor, facing, Mathf.Lerp(-.06f, reach, lift));
        point.z += bodyScale * Mathf.Lerp(-.14f, .06f, lift);
        return point;
    }

    /// <summary>短暂用原版整身贴图表现抬手，回正后交回原版绘制。</summary>
    /// <param name="actor">本次正在绘制的人物。</param><param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || !stance.IsHeld || renderer.sprite == null) return false;
        float reach = releasedAt < 0f ? time / Windup : 1f - Mathf.Clamp01((time - releasedAt) / Recovery);
        return PaintPose(actor, renderer, facing, reach);
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 facing, float reach)
    {
        if (renderer.sprite == null) return false;
        Vector3 shift = (Vector3)facing * (.13f * reach - .09f * Mathf.Sin(reach * Mathf.PI)) +
            Vector3.forward * (.07f * reach);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }

    /// <summary>读取某处共同地表的世界高度。</summary>
    /// <param name="point">地图平面位置。</param>
    private float Floor(Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>核对选点或实际受击位置上的地块许可。</summary>
    /// <param name="map">本次世界。</param><param name="request">带许可的点选。</param><param name="point">地图落点。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>现场事件统一记录地图坐标和离该处地面的实际高度。</summary>
    /// <param name="phase">已发生的阶段。</param><param name="point">实际世界坐标。</param>
    /// <param name="at">阶段时点。</param><param name="kind">导出事件类型。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind) =>
        Report(phase, point, at, facing, kind: kind, height: point.z - Floor(point));

    /// <summary>退出时由共用入口回收画层与姿势，已经取消的施放停止报告伤害结果。</summary>
    protected override void OnCancel() => cancelled = true;
}
