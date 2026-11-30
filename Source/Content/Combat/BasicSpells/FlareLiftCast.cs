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

/// <summary>从点选的干地挑起一舌火，只在短促的上挑中碰触离地敌人。</summary>
/// <param name="order">本次点选、任务边界和伤害倍率。</param>
/// <param name="shape">火舌抬高及收窄的比率。</param>
/// <param name="appearance">巨相形体与长成时间。</param>
/// <param name="targets">整阵共享的已受作用人物记录。</param>
internal sealed partial class FlareLiftCast(ActiveAbilityTarget order, float shape = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlareLift", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#ff8e59")
        {
            Release = Windup,
            AimAtEnemies = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Power = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, shared) => CanPlaceAt(input.Source, input.Target, aim)
                ? new FlareLiftCast(aim, part.Slot.Scale, look, shared) : null,
        },
    };

    /// <summary>正式登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.flare_lift";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>脚高门槛、基础火伤、起势、上挑和收势的世界秒数。</summary>
    internal const float MinimumAir = .65f, BaseDamage = 14f, Windup = .17f, Rise = .24f, Fade = .31f;

    /// <summary>已锁定的火根、朝向和面宽方向。</summary>
    private Vector2 root, facing, side;

    /// <summary>当前真实地表、攻击归属和火舌画层。</summary>
    private AbilityHeightField terrain;
    private Kingdom kingdom;
    private FlareLiftDrawing drawing;

    /// <summary>跟随实际上挑的远景焰冠和长成记录。</summary>
    private FlareLiftGrandDrawing grand;
    private bool grandCrestReported;
    private GetHitEvent damage;

    /// <summary>当前时点、出焰时点、截断时点及最后实际到达的弧段进度。</summary>
    private float time, releaseAt = -1f, stopAt = -1f, reach;

    /// <summary>收势端点，区分命中、挡住和掠空。</summary>
    private Vector3 endPoint;
    private EndKind endKind;
    private bool pending, interrupted;

    /// <summary>火尖停止上挑的原因。</summary>
    internal enum EndKind { Flying, Miss, Block, Hit }

    /// <summary>支付前检查近处干地，允许在无人处施放。</summary>
    /// <param name="source">实际施术者。</param><param name="target">正式入口交付的点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>用正式入口确认过的坐标创建施放。</summary>
    /// <param name="input">共用入口交付的来源和位置。</param><param name="target">实际目标资料。</param>
    internal static FlareLiftCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new FlareLiftCast(target) : null;

    /// <summary>核对来源、地面位置与实际距离。</summary>
    /// <param name="source">施术者。</param><param name="point">实际点选。</param><param name="target">点选许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanRaiseAt(source, point, target);

    internal static bool CanRaiseAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && DryGround(World.world, point, target);

    /// <summary>在原版地图上核对火根所在的自然干地。</summary>
    /// <param name="map">本次世界。</param><param name="point">真实火根。</param><param name="target">本次地块许可。</param>
    internal static bool DryGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false, lava: false } &&
            tile.main_type is { liquid: false, lava: false } &&
            tile.building?.isAlive() != true && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>上挑已经结束后，独立收回余焰并等候已入队的伤害。</summary>
    protected override bool SurvivesSource => stopAt >= 0f;

    /// <summary>原地压出斜俯视暗根，从施术者到点选决定弯尖的朝向。</summary>
    /// <param name="input">共用入口交付的真实位置和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        root = input.Target;
        facing = (root - Source.current_position).normalized;
        if (facing == Vector2.zero) facing = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-facing.y, facing.x);
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        drawing = Own(new FlareLiftDrawing(Root, root, facing, side, shape, unchecked((int)Id)));
        drawing.Gather(0f);
        if (appearance.Target > 1f)
            grand = Own(new FlareLiftGrandDrawing(Root, root, facing, side, shape, appearance));
        Report("挑焰暗根", root, 0f, facing, kind: EffectEventKind.Preparing);
    }

    /// <summary>先检查干地，再按实际时间扫过火尖。任何停止结果都截住当拍的画面。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stopAt < 0f && (order.WorldScope?.IsValid() == false || !DryGround(Map, root, order)))
        {
            time = elapsed;
            Cancel();
            return;
        }

        terrain = ConstructedAbilityService.BodyTerrain;
        if (releaseAt < 0f)
        {
            if (elapsed < Windup)
            {
                time = elapsed;
                drawing.Gather(time / Windup);
                grand?.Gather(time / Windup);
                return;
            }
            releaseAt = time = elapsed;
            damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
                ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
            SampleBodies();
            RememberBodies();
            Report("挑焰离地", root, time, facing, kind: EffectEventKind.Released);
        }

        if (stopAt < 0f && elapsed > time) Sweep(elapsed);
        time = elapsed;
        float after = stopAt < 0f ? 0f : time - stopAt;
        if (stopAt >= 0f && after >= (grand == null ? Fade : FlareLiftGrandDrawing.RetreatTime) && !pending)
        {
            Note("挑焰散尽", endPoint, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Vector3 visibleEnd = endPoint;
        if (stopAt >= 0f) visibleEnd.z -= Floor(visibleEnd);
        drawing.Draw(reach, elapsed - releaseAt, endKind, visibleEnd, after);
        if (grand != null)
        {
            Vector2 crest = grand.Draw(reach, elapsed - releaseAt, after);
            if (!grandCrestReported && stopAt >= 0f && crest.y > 0f)
            {
                grandCrestReported = true;
                Report("挑焰巨相翻冠", root, time, facing, kind: EffectEventKind.Active, strength: crest.x,
                    height: crest.y);
            }
        }
    }

    /// <summary>火尖从暗根抬升，横向偏移主要留在后半截形成向前的弯尖。</summary>
    /// <param name="root">固定的地面火根。</param><param name="facing">本次延伸方向。</param>
    /// <param name="side">横向的另一侧。</param><param name="step">已达到的弧段比例。</param>
    /// <param name="shape">火舌抬高及收窄的比率。</param>
    internal static Vector3 Path(Vector2 root, Vector2 facing, Vector2 side, float step, float shape)
    {
        Vector2 bend = facing * (.05f * step + .88f * step * step) +
            side * (.12f * step * step * step - .07f * Mathf.Sin(Mathf.PI * step));
        Vector2 point = root + bend / shape;
        return new Vector3(point.x, point.y, step * (1.86f - .34f * step) * shape);
    }

    /// <summary>为碰撞把相对脚高换成共同世界高度。</summary>
    /// <param name="point">实际地图位置。</param>
    private float Floor(Vector2 point) => Floor(terrain, point);

    internal static float Floor(AbilityHeightField terrain, Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>正式事件记录相对于实际地表的高度。</summary>
    /// <param name="phase">实际发生的阶段。</param><param name="point">含世界高度的触点。</param>
    /// <param name="at">精确到小段内的时点。</param><param name="kind">事件类别。</param>
    /// <param name="target">人物或挡面的编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, facing, target, kind: kind, height: point.z - Floor(point));

    /// <summary>换世界或火根失效时，立即交回共用施放的画层和占用。</summary>
    protected override void OnCancel()
    {
        interrupted = true;
        if (!Finished && Map == World.world)
            Report("挑焰中止", root, time, facing, kind: EffectEventKind.Interrupted);
    }
}
