using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选的实地上放一撮伏烬，只在首个敌人踏入时翻焰一次。</summary>
/// <param name="order">正式施放给出的倍率、伤害归属和地块许可。</param>
/// <param name="appearance">炭床和翻焰的外观倍率与增长时间。</param>
/// <param name="radiusScale">捕捉贴地入圈者的实际半径倍率。</param>
/// <param name="targets">整组伏烬可共用的首次受击人物记录。</param>
internal sealed class EmberSnareCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.EmberSnare", "element_root/fire",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#f8995e")
        {
            Release = 0f,
            Scale = true,
            Power = true,
            Once = true,
            Jump = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, shared) =>
                CanPlaceAt(input.Source, input.Target, aim)
                    ? new EmberSnareCast(aim, look, part.Slot.Scale, shared)
                    : null,
        },
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.ember_snare";

    /// <summary>灵力费用、点选距离和脚点触发半径。距离以地块计。</summary>
    internal const float Cost = 5f, Range = 3.5f, Radius = .72f;

    /// <summary>这一处伏烬的实际触发半径。</summary>
    private float TriggerRadius => Radius * radiusScale;

    /// <summary>可触发的世界秒数及交给普通减伤的基础火伤。</summary>
    internal const float WaitFor = 1.20f, BaseDamage = 15f;

    /// <summary>放下时已经站在圈内的敌人。走出后才可以再次踩入触发。</summary>
    private readonly HashSet<long> occupants = new();

    /// <summary>固定的放置点、出手方向及共用敌我规则。</summary>
    private Vector2 centre, direction;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>落地时记下的伤害来源与倍率，稍后只交给踩入者。</summary>
    private GetHitEvent damage;

    /// <summary>本次画层，以及翻焰瞬间取到的实际脚点和离地高度。</summary>
    private EmberSnareDrawing drawing;
    /// <summary>巨相使用有厚度的炭床与分瓣翻焰。</summary>
    private EmberSnareGrandDrawing grand;
    private Vector3 contact;

    /// <summary>本次已经过的时间和实际翻焰时点。负值表示尚未翻焰。</summary>
    private float time, triggeredAt = -1f;

    /// <summary>已经报告超时、仍待受击回执及施放已退出的标记。</summary>
    private bool expired, waitingForDamage, stopped;

    /// <summary>伏烬一落地便按本次的世界时钟自行收尾。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>支付前核对近处实地与本次任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>共用能力入口的创建函数，也核对实际交给画层的放置点。</summary>
    /// <param name="input">正式出手的位置和阵营。</param>
    /// <param name="target">本次地面点选与任务许可。</param>
    internal static EmberSnareCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new EmberSnareCast(target) : null;

    /// <summary>保留准确点选位置并记住原先已站在圈内的敌人。</summary>
    /// <param name="input">实际放下伏烬的点选信息。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - (Vector2)SpatialActorPose.Foot(Source)).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), ElementComposition.Static.Fire,
            damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, TriggerRadius, enemies))
            if (IsGrounded(actor)) occupants.Add(actor.id);

        if (appearance.Target > 1f)
            grand = Own(new EmberSnareGrandDrawing(Root, centre, unchecked((int)Id), TriggerRadius, appearance));
        else
            drawing = Own(new EmberSnareDrawing(Root, centre, unchecked((int)Id)));
        DrawMound(0f);
        Report("伏烬落地", centre, 0f, direction, kind: EffectEventKind.Released, strength: TriggerRadius);
    }

    /// <summary>先检查窗口和地表，再查首次踏入。窗口结束后只推进余焰或回暗。</summary>
    /// <param name="elapsed">放下伏烬以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (triggeredAt >= 0f)
        {
            float age = time - triggeredAt;
            if (age >= (grand == null ? EmberSnareDrawing.StrikeFor : EmberSnareGrandDrawing.StrikeFor) &&
                !waitingForDamage) Finish(contact);
            else DrawStrike(age);
            return;
        }

        if (!expired)
        {
            if (order.WorldScope?.IsValid() == false || !AllowsGround(centre))
            {
                Cancel();
                return;
            }

            if (time < WaitFor)
            {
                Actor entrant = FirstEntrant();
                if (entrant != null) Trigger(entrant);
                else if (grand != null) DrawMound(0f);
                return;
            }

            expired = true;
            Report("伏烬超时", centre, time, direction, kind: EffectEventKind.Recovering);
        }

        float fade = (time - WaitFor) / EmberSnareDrawing.FadeFor;
        if (fade >= 1f) Finish(centre);
        else DrawMound(fade);
    }

    /// <summary>逐拍查圈内新的贴地敌人，同一拍有多人则按人物编号选一人。</summary>
    private Actor FirstEntrant()
    {
        occupants.RemoveWhere(HasLeftCircle);
        Actor first = null;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, TriggerRadius, enemies))
        {
            if (occupants.Contains(actor.id) || targets?.CanAffect(actor.id) == false || !IsGrounded(actor) ||
                first != null && actor.id >= first.id) continue;
            first = actor;
        }
        return first;
    }

    /// <summary>原来在圈内的人物离开或离地后，可以再次踏入。</summary>
    /// <param name="id">落地时已在圈内的人物编号。</param>
    private bool HasLeftCircle(long id)
    {
        Actor actor = Map.units.get(id);
        return actor?.data == null || !actor.isAlive() ||
            (actor.current_position - centre).sqrMagnitude > TriggerRadius * TriggerRadius || !IsGrounded(actor);
    }

    /// <summary>只认可贴在实地上的脚点，排除飞行、抛起、游泳和乘坐中的人物。</summary>
    /// <param name="actor">范围入口采集到的候选人物。</param>
    private bool IsGrounded(Actor actor) =>
        actor.asset?.is_boat == false && !actor.isInAir() && !actor.isFlying() && actor.position_height <= .001f &&
        !actor.isInsideSomething() && !actor.isAffectedByLiquid() && AllowsGround(actor.current_position);

    /// <summary>以当前脚点翻焰并立即耗掉本场，只给该人物排一次普通火伤。</summary>
    /// <param name="actor">首个符合条件的入圈人物。</param>
    private void Trigger(Actor actor)
    {
        triggeredAt = time;
        contact = SpatialActorPose.Foot(actor);
        Vector2 outward = ((Vector2)contact - centre).normalized;
        if (outward != Vector2.zero) direction = outward;
        long id = actor.id;
        Report("伏烬翻焰", contact, triggeredAt, direction, id, kind: EffectEventKind.Contact, height: contact.z);
        DrawStrike(0f);

        waitingForDamage = CombatDamageEffects.QueueContact(damage, id, contact, 1f, result =>
        {
            waitingForDamage = false;
            if (stopped || Map != World.world) return;
            if (result.HealthLost > 0)
            {
                Report("伏烬受伤", contact, triggeredAt, direction, id, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: contact.z);
                ReportResult(SpellResultKind.Damage, contact, direction, id, result.HealthLost, height: contact.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("伏烬护盾吸收", contact, triggeredAt, direction, id, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: contact.z);
            else
                Report("伏烬未造成伤害", contact, triggeredAt, direction, id, kind: EffectEventKind.WorldResult,
                    height: contact.z);
        });
        if (waitingForDamage) targets?.Mark(id);
        else
            Report("伏烬受击未入队", contact, triggeredAt, direction, id, kind: EffectEventKind.WorldResult, height: contact.z);
    }

    /// <summary>等候时画出炭床，巨相读实际触发半径与经过时间。</summary>
    /// <param name="fade">从开始回暗到消失的进度。</param>
    private void DrawMound(float fade)
    {
        if (grand != null) grand.DrawMound(time, fade);
        else drawing.DrawMound(fade);
    }

    /// <summary>实地触发后按实际脚点画翻焰。</summary>
    /// <param name="age">实际触发以来经过的世界秒数。</param>
    private void DrawStrike(float age)
    {
        if (grand != null) grand.DrawStrike(contact, direction, triggeredAt, age);
        else drawing.DrawStrike(contact, direction, age);
    }

    /// <summary>点选必须在实际范围内，当前地皮也要允许放下伏烬。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">未吸附到格心的点选位置。</param>
    /// <param name="target">正式地面点选及其任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !((point - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false) return false;
        WorldTile tile = TileAt(World.world, point);
        return HasGround(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>确认当前地块既是实地，也在这次行动的许可内。</summary>
    /// <param name="point">实际地面位置。</param>
    private bool AllowsGround(Vector2 point) => AllowsGround(Map, point, order);

    internal static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = TileAt(map, point);
        return HasGround(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>实地须可站立，排除液体、墙、山体和仍存在的建筑。</summary>
    /// <param name="tile">原版地图地块。</param>
    private static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
        tile.top_type?.wall != true && tile.building?.isAlive() != true;

    /// <summary>从实际地图坐标读取原版地块，地图外返回空。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="point">平面脚点或落点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>记录自然收尽并交还本次画层。</summary>
    /// <param name="point">本次最后出现画面的位置。</param>
    private void Finish(Vector2 point)
    {
        Report("伏烬收尽", point, time, direction, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>停止接收旧结果，在原世界内记录提前中止。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && (drawing != null || grand != null) && Map == World.world)
            Report("伏烬中止", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
