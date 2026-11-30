using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原版人物沿可走地面短跃，只在实际落脚时放出一次雷伤。</summary>
/// <param name="order">受理时交来的点位、倍率和世界许可。</param>
/// <param name="radiusScale">落脚时可震及的地面范围倍率。</param>
/// <param name="appearance">电枝张开和抬高时使用的外观曲线。</param>
/// <param name="targets">多脚之间共用的已受作用人物。</param>
internal sealed class ThunderStompCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderStomp", "artifact_atoms/thunder_pattern",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new("#93b9ff")
        {
            Release = Windup, Effect = Windup + FlightTime, Power = true,
            Scale = true, Once = true, VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            CanTraversePart = (actor, from, aim, _) => CanTraverse(actor, from, aim),
            Create = (_, aim, part, look, affected) => new ThunderStompCast(aim, part.Slot.Scale, look, affected),
            Results = [SpellResultKind.Arrived, SpellResultKind.Damage],
        },
    };

    /// <summary>点地登记、世界许可与实录共用的编号。</summary>
    internal const string AbilityId = "basic.thunder_stomp";

    /// <summary>一次灵力费用、点选距离和以真脚点量取的伤害半径。</summary>
    internal const float Cost = 5f, MinRange = 1.6f, Range = 2f, Radius = 1f;

    /// <summary>相对地面的跃起最高点和允许触及的敌人脚高，单位为地块。</summary>
    internal const float Peak = .55f;
    internal const float GroundReach = .25f;

    /// <summary>蓄力、低跃、回正和落地余形的世界秒数。</summary>
    internal const float Windup = .10f, FlightTime = .32f, Recovery = .15f, Fade = .22f;

    /// <summary>巨相的电枝完全退回地面所需的时间，人物仍按原时点归还控制。</summary>
    internal const float GrandFade = .49f;

    /// <summary>这一踏的实际作用范围。</summary>
    private float ImpactRadius => Radius * radiusScale;

    /// <summary>进入共同减伤流程前的基础雷伤。</summary>
    internal const float BaseDamage = 18f;

    /// <summary>实际起点、点选终点、来向和最后写入的脚点。</summary>
    private Vector2 origin, destination, forward, foot;

    /// <summary>原版实际高度、当前经过时间，以及真实起跳和落脚时间。</summary>
    private float height, time, launchedAt = -1f, landedAt = -1f;

    /// <summary>正在等待的伤害回执数和本次退出状态。</summary>
    private int pending;
    private bool stopped, recoveryInterrupted;

    /// <summary>原人物的站姿许可、独立画层、敌我和正式的伤害来源。</summary>
    private BodyControlLease stance;
    private ThunderStompDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>站姿仍归本招，脚点和高度也未被别的动作改写。</summary>
    private bool TracksFoot => stance?.IsHeld == true && SourceAlive &&
        Source.current_position.Equals(foot) && Source.position_height == height;

    /// <summary>真实落脚后的余形与已提交的伤害回执可以自行收完。</summary>
    protected override bool SurvivesSource => landedAt >= 0f;

    /// <summary>支付前核对可起跳的站姿、点选距离和整条地面路线。</summary>
    /// <param name="source">实际要起跳的人物。</param>
    /// <param name="target">地图点和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target);

    /// <summary>依照相同的短跃规则检查脚下或上一阵位出发的一段路线。</summary>
    /// <param name="source">实际要起跳的人物。</param>
    /// <param name="start">该段起跳的地图坐标。</param>
    /// <param name="target">该段落点和任务许可。</param>
    private static bool CanTraverse(Actor source, Vector2 start, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanHop(source) || source.position_height != 0f ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - start).sqrMagnitude;
        const float precision = .0001f;
        return distance >= MinRange * MinRange - precision && distance <= Range * Range + precision &&
            RouteIsOpen(source, map, start, end, target.WorldScope);
    }

    /// <summary>开始前再次核对可达性，选点已失效时由正式入口撤销灵力支付。</summary>
    /// <param name="input">共用入口交付的原人物和施放阵营。</param>
    /// <param name="target">地图点和任务许可。</param>
    internal static ThunderStompCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanReach(input.Source, target) ? new ThunderStompCast(target) : null;

    /// <summary>起跳和腾空时都需保有自行移动的能力。高度由本招单独核对。</summary>
    /// <param name="actor">实际正在起跳的人物。</param>
    private static bool CanHop(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.under_forces &&
        !actor.isInAir() && !actor.isInsideSomething() && !actor.is_unconscious && !actor.isImmovable() &&
        !actor.mustAvoidGround() && !actor.asset.is_boat && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !ConstructedActorImpulse.Owns(actor);

    /// <summary>沿用步法对地块、模型和权限的检查，腾空时也以地表高度查拦人屏障。</summary>
    /// <param name="actor">实际人物，用于体高和敌我检查。</param>
    /// <param name="map">本次施放所属地图。</param>
    /// <param name="from">已经通过检查的脚点。</param>
    /// <param name="to">本小段或整条路线的终点。</param>
    /// <param name="scope">可选的世界任务许可。</param>
    internal static bool RouteIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope)
    {
        if (!WindStepCast.GroundStepPathIsOpen(actor, map, from, to, scope, AbilityId)) return false;

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float bodyHeight = SpatialActorPose.Height(actor);
        if (BodyLocomotion.DestinationAllowed?.Invoke(end, bodyHeight) == false) return false;
        if (actor.position_height == 0f) return true;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        return ConstructedAbilityService.GroundMovementAllowed(actor, start, end, bodyHeight);
    }

    /// <summary>停掉旧寻路，取得脚点和高度的控制，按实际来向收身。</summary>
    /// <param name="input">共用入口交付的原人物和施放阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = Source.current_position;
        destination = order.Position;
        forward = (destination - origin).normalized;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward, controlsHeight: true);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        Source._jump_time = 0f;
        PlaceFoot(origin, 0f);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new ThunderStompDrawing(Root, origin, destination, forward, unchecked((int)Id),
            ImpactRadius, appearance));
        DrawApproach();
        Report("踏雷收身", origin, time, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先核对脚点和外来受力，再推进真正腾空、落地与收势。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (landedAt >= 0f)
        {
            Recover();
            return;
        }

        if (!TracksFoot || !CanHop(Source) || order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (launchedAt < 0f)
        {
            if (time >= Windup)
            {
                if (!CheckRoute(destination)) return;
                launchedAt = time;
                Report("踏雷起脚", foot, time, forward, kind: EffectEventKind.Released);
            }
            DrawApproach();
            return;
        }

        float progress = Mathf.Clamp01((time - launchedAt) / FlightTime);
        if (progress >= 1f && height == 0f) progress = .5f;
        Vector2 next = Vector2.Lerp(origin, destination, progress);
        if (!CheckRoute(next)) return;

        PlaceFoot(next, 4f * Peak * progress * (1f - progress));
        if (progress >= 1f) Land();
        else DrawApproach();
    }

    /// <summary>路线失效立即退出，在最后确认的脚点交回控制。</summary>
    /// <param name="next">下一步要到的地图坐标。</param>
    private bool CheckRoute(Vector2 next)
    {
        if (RouteIsOpen(Source, Map, foot, next, order.WorldScope)) return true;
        Report("踏雷路线受阻", foot, time, forward, kind: EffectEventKind.Interrupted, height: height);
        Cancel();
        return false;
    }

    /// <summary>同步原版脚点、离地高度和地块，整张人物图仍由原版绘制。</summary>
    /// <param name="point">已经核对过的真实脚点。</param>
    /// <param name="rise">这一步的相对地面高度。</param>
    private void PlaceFoot(Vector2 point, float rise)
    {
        Source.current_position = foot = point;
        Source.position_height = height = rise;
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>只在真实高度写回零的当拍取一次敌人，伤害回执用于实录。</summary>
    private void Land()
    {
        landedAt = time;
        ReportResult(SpellResultKind.Arrived, foot, forward, Source.id, Vector2.Distance(origin, foot));
        Report("踏雷落地", foot, landedAt, forward, kind: EffectEventKind.Contact, strength: ImpactRadius);
        drawing.Impact(foot, 0f);

        foreach (Actor actor in CombatTargeting.EnemiesAround(foot, ImpactRadius, enemies).ToArray())
        {
            Vector3 point = SpatialActorPose.Foot(actor);
            if (point.z > GroundReach || actor.isInAir() || targets?.CanAffect(actor.id) == false ||
                !RouteIsOpen(Source, Map, foot, point, order.WorldScope)) continue;

            long target = actor.id;
            Vector2 outward = ((Vector2)point - foot).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost, height: point.z);
                    Report("踏雷受伤", point, landedAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: point.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("踏雷护盾吸收", point, landedAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
            })) continue;

            targets?.Mark(target);
            pending++;
            Report("踏雷触敌", point, landedAt, outward, target, kind: EffectEventKind.Contact, height: point.z);
        }

        if (pending == 0) Report("踏雷落空", foot, landedAt, forward);
    }

    /// <summary>真脚点留住余形，落脚回正或外来接管时归还站姿。</summary>
    private void Recover()
    {
        float age = time - landedAt;
        if (stance != null)
        {
            recoveryInterrupted = !TracksFoot || !CanHop(Source);
            if (recoveryInterrupted || age >= Recovery)
            {
                stance.Dispose();
                stance = null;
                Report("踏雷归还控制", foot, time, forward, kind: EffectEventKind.Recovering);
                if (recoveryInterrupted)
                    Report("踏雷收势中断", foot, time, forward, kind: EffectEventKind.Interrupted);
            }
        }

        if (age >= (appearance.Target > 1f ? GrandFade : Fade) && pending == 0)
        {
            Report("踏雷散尽", foot, time, forward, kind: EffectEventKind.Completed);
            if (recoveryInterrupted) Cancel();
            else Complete();
            return;
        }
        drawing.Impact(foot, age);
    }

    /// <summary>使用当前真实手位和脚下高度画极短的离手亮痕与地面影。</summary>
    private void DrawApproach()
    {
        Vector3 hand = SpatialActorPose.Hand(Source, forward, .17f);
        drawing.Approach(foot, height, hand, Mathf.Clamp01(time / Windup),
            launchedAt < 0f ? -1f : time - launchedAt);
    }

    /// <summary>原版整身先压低、带来向腾空，落脚一拍压低回正。</summary>
    /// <param name="actor">正在绘制的原人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !TracksFoot || renderer.sprite == null) return false;
        return PaintPose(renderer, forward, time, launchedAt >= 0f, landedAt, height);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float time, bool launched, float landedAt,
        float height)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float lean = -.13f * load, squash = .22f * load;
        if (launched)
        {
            float lift = Mathf.Clamp01(height / Peak);
            lean = .10f + .22f * lift;
            squash = -.10f * lift;
        }
        if (landedAt >= 0f)
        {
            float recoil = 1f - Mathf.SmoothStep(0f, 1f, (time - landedAt) / Recovery);
            lean = .18f * recoil;
            squash = .32f * recoil;
        }

        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * lean);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -shoulder * squash),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>只落下本招仍持有的高度。换世界或被外力接管时保留原控制者的状态。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (Map != World.world || !SourceAlive || drawing == null || Finished) return;
        if (landedAt < 0f)
            Report("踏雷中断", Source.current_position, time, forward, kind: EffectEventKind.Interrupted,
                height: Source.position_height);
        if (height <= 0f || !TracksFoot || Source.under_forces || Source.isInAir() ||
            ConstructedActorImpulse.Owns(Source)) return;
        Source.position_height = 0f;
        Source.checkIsInLiquid();
        Source.updatePos();
    }
}
