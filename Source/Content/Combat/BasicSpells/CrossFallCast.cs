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

/// <summary>在点选上方短暂展开折线水幕，下落至首个挡面或地面。</summary>
/// <param name="order">正式施放的点选、伤害倍率和地块许可。</param>
/// <param name="appearance">巨幕的外观大小和张开时间。</param>
/// <param name="targets">选择整阵只触敌一次时，共用的人物记录。</param>
/// <param name="curtainLane">悬空水冠向左、中、右错开的画面位置。</param>
internal sealed class CrossFallCast(ActiveAbilityTarget order, SpellAppearance appearance,
    SpellPatternTargets targets, int curtainLane) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrossFall", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#83e1ec")
        {
            Release = ReleaseAt, Power = true, GroundContact = true,
            Once = true, VisualScale = true, VisualGrowth = true,
            Create = (input, aim, part, look, shared) => Create(input, aim, look, shared, part.Slot.Index % 3 - 1),
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
        },
    };

    /// <summary>供统一基础法术入口登记的编号。</summary>
    internal const string AbilityId = "basic.cross_fall";

    /// <summary>灵力、点选距离和未受减伤的生命伤害。</summary>
    internal const float Cost = 5f, Range = 4.5f, BaseDamage = 14f;

    /// <summary>起势、下坠及触面后水沫的世界秒数。</summary>
    internal const float ReleaseAt = .17f, DropFor = .29f, RecoverFor = .25f;

    /// <summary>普通地面上方的起落差和高挡面上方留出的下落距离。</summary>
    internal const float DropHeight = 2.65f, WallClearance = .86f;

    /// <summary>巨幕起得更高，实际水脚仍落在原有折带。</summary>
    private float FallDistance => DropHeight + (Mathf.Clamp(appearance.Target, 1f, 6f) - 1f) * .72f;

    /// <summary>起势时固定的脚点、折带及被覆盖格子。</summary>
    private Vector2 start;
    private CrossFallFootprint footprint;
    private List<(WorldTile Tile, Vector2 Point)> cells;

    /// <summary>冻结的敌我关系、伤害和两张原版画层。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private CrossFallDrawing drawing;

    /// <summary>下沿的绝对高度和第一次触面的时点与位置。</summary>
    private float launchHeight, edgeHeight, time, impactAt = -1f;
    private float impactDrawHeight;
    private Vector2 contact;
    private bool blocked, pending, ended;

    /// <summary>水幕已经坠下时可自行完成，所属世界更换仍由共用入口退出。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>支付前检查是否为射程内的点选，且折带在允许的格子内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式点选和地块许可。</param>
    /// <returns>能建立本次施放。</returns>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        TryPlace(source, target.Position, target, out _, out _);

    /// <summary>从正式入口取得实际落点和整条折带。</summary>
    /// <param name="input">实际施术者和落点。</param>
    /// <param name="target">点选及地块许可。</param>
    /// <returns>有效时交给共用施放管理。</returns>
    internal static CrossFallCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, default, null, 0);

    /// <summary>使用本阵位的外观和受击记录创建原术。</summary>
    /// <param name="input">实际施术者和落点。</param>
    /// <param name="target">点选及地块许可。</param>
    /// <param name="look">本阵位的外观。</param>
    /// <param name="shared">整阵已触敌的人物记录。</param>
    /// <param name="lane">悬空水冠在画面上的错开位置。</param>
    private static CrossFallCast Create(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance look, SpellPatternTargets shared, int lane) =>
        TryPlace(input.Source, input.Target, target, out var band, out var covered)
            ? new CrossFallCast(target, look, shared, lane) { footprint = band, cells = covered } : null;

    /// <summary>使用统一的坐标检查起势与支付时的实际点位。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">实际点选。</param>
    /// <param name="target">本次正式请求。</param>
    /// <param name="band">按施法来向建立的折带。</param>
    /// <param name="covered">折带实际覆盖的原版地块。</param>
    /// <returns>点选有效且全部覆盖格可用。</returns>
    private static bool TryPlace(Actor source, Vector2 aim, in ActiveAbilityTarget target,
        out CrossFallFootprint band, out List<(WorldTile Tile, Vector2 Point)> covered)
    {
        band = default;
        covered = null;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            !((aim - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false || !CrossFallFootprint.CanReceive(WallSparkContact.TileAt(map, aim)))
            return false;

        band = new CrossFallFootprint(source.current_position, aim, source.flip);
        covered = band.Capture(map);
        return Allows(covered, target.WorldScope);
    }

    /// <summary>检查折带是否仍完整落在允许使用的地图格子内。</summary>
    /// <param name="covered">本次实际覆盖格子。</param>
    /// <param name="scope">可选的地块许可。</param>
    /// <returns>每格都可使用。</returns>
    private static bool Allows(List<(WorldTile Tile, Vector2 Point)> covered, ConstructionWorldScope scope)
    {
        foreach (var cell in covered)
            if (cell.Tile == null || scope?.Allows(AbilityId, cell.Tile) == false) return false;
        return true;
    }

    /// <summary>短起势固定施术来向和攻击归属，地影留在真实水脚。</summary>
    /// <param name="input">正式入口交付的施术者和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        start = Source.current_position;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        float ground = CrossFallFootprint.Floor(footprint.Centre);
        float surface = footprint.Surface(cells, ground, out var wall);
        launchHeight = edgeHeight = Mathf.Max(ground + FallDistance, surface + WallClearance);
        drawing = Own(new CrossFallDrawing(Root, footprint, unchecked((int)Id), appearance, curtainLane));
        Note("横瀑起势", footprint.Centre, 0f, EffectEventKind.Preparing, strength: 1.5f);
        drawing.Fall(0f, DrawHeight(surface, wall));
    }

    /// <summary>先比较本帧水脚行程与挡面，再提交第一次触地结果和短水沫。</summary>
    /// <param name="elapsed">已经经过的实际世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previousTime = time;
        time = elapsed;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !Allows(cells, order.WorldScope) ||
                !CrossFallFootprint.CanReceive(WallSparkContact.TileAt(Map, footprint.Centre)))
            {
                Cancel();
                return;
            }

            float ground = CrossFallFootprint.Floor(footprint.Centre);
            float surface = footprint.Surface(cells, ground, out var wall);
            if (previousTime < ReleaseAt && surface >= edgeHeight)
                launchHeight = edgeHeight = surface + WallClearance;
            if (previousTime < ReleaseAt && time >= ReleaseAt)
            {
                Note("横瀑下拍", footprint.Centre, ReleaseAt, EffectEventKind.Released, launchHeight - ground);
                if (appearance.Target > 1f)
                    Note("横瀑巨幕下拍", footprint.Centre, ReleaseAt, EffectEventKind.Released,
                        launchHeight - ground, appearance.Target);
            }
            if (time >= ReleaseAt && Descend(surface, wall?.Point))
            {
                impactDrawHeight = DrawHeight(surface, wall);
                drawing.Impact(0f, impactAt, contact, impactDrawHeight, blocked);
                return;
            }
            drawing.Fall(time, DrawHeight(surface, wall));
            return;
        }

        float age = time - impactAt;
        if (age < RecoverFor)
            drawing.Impact(age, impactAt, contact, impactDrawHeight, blocked);
        else if (!pending)
        {
            Note("横瀑散尽", contact, time, EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>画面以实际水脚到挡面的余距为准，墙顶取原版贴图的位置。</summary>
    /// <param name="surface">当前物理挡面或地面的绝对高度。</param>
    /// <param name="wall">实际挡格与触点，普通地面为空。</param>
    /// <returns>水幕下沿在原版俯视画面中的高度。</returns>
    private float DrawHeight(float surface, (WorldTile Tile, Vector2 Point)? wall) =>
        edgeHeight - surface + (wall.HasValue
            ? CrossFallDrawing.WallRoofHeight(Map, wall.Value.Tile, wall.Value.Point) : 0f);

    /// <summary>比较上一拍和本拍的绝对高度，最高实面接住整幕。</summary>
    /// <param name="surface">原版挡面或地面的绝对高度。</param>
    /// <param name="wall">首次接触的挡面点，普通地面为空。</param>
    /// <returns>本拍确认了第一次接触。</returns>
    private bool Descend(float surface, Vector2? wall)
    {
        float progress = (time - ReleaseAt) / DropFor;
        float next = Mathf.Min(edgeHeight, launchHeight - FallDistance * progress * progress);
        if (next > surface)
        {
            edgeHeight = next;
            return false;
        }

        bool alreadyTouching = surface >= edgeHeight;
        edgeHeight = surface;
        contact = wall ?? footprint.Centre;
        blocked = wall.HasValue;
        impactAt = alreadyTouching ? time : Mathf.Clamp(ReleaseAt + DropFor *
            Mathf.Sqrt(Mathf.Max(0f, (launchHeight - surface) / FallDistance)), ReleaseAt, time);
        Note(blocked ? "横瀑撞挡面" : "横瀑触地", contact, impactAt,
            blocked ? EffectEventKind.Clash : EffectEventKind.Active, surface - CrossFallFootprint.Floor(contact));
        if (!blocked) Land();
        return true;
    }

    /// <summary>在水脚接地的这一拍取最近的接地敌人，同距时取编号较小者。</summary>
    private void Land()
    {
        ReportResult(SpellResultKind.GroundContact, contact, footprint.Forward);
        Actor chosen = null;
        float nearest = float.PositiveInfinity;
        foreach (Actor actor in CombatTargeting.EnemiesAround(footprint.Centre, CrossFallFootprint.Reach, enemies))
        {
            Vector2 foot = actor.current_position;
            float distance = (foot - contact).sqrMagnitude;
            if (targets?.CanAffect(actor.id) == false ||
                distance > nearest || distance == nearest && actor.id >= chosen.id ||
                !footprint.Contains(foot) || !WallSparkContact.IsGrounded(Map, actor) ||
                actor.move_jump_offset.y > 0f || actor.isAffectedByLiquid() ||
                !CrossFallFootprint.GroundLineOpen(Map, start, foot)) continue;
            chosen = actor;
            nearest = distance;
        }

        if (chosen == null)
        {
            Note("横瀑空拍", contact, impactAt, EffectEventKind.WorldResult);
            return;
        }

        Vector3 hit = SpatialActorPose.Foot(chosen);
        long actorId = chosen.id;
        pending = CombatDamageEffects.QueueContact(damage, actorId, hit, 1f, result =>
        {
            pending = false;
            if (ended || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
            {
                ReportResult(SpellResultKind.Damage, hit, footprint.Forward, actorId, result.HealthLost, height: hit.z);
                Report("横瀑受伤", hit, impactAt, footprint.Forward, actorId, result.HealthLost,
                    result.ShieldAbsorbed, EffectEventKind.Damage, height: hit.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("横瀑护盾吸收", hit, impactAt, footprint.Forward, actorId, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: hit.z);
        });
        if (!pending) return;
        targets?.Mark(actorId);
        Report("横瀑触敌", hit, impactAt, footprint.Forward, actorId, kind: EffectEventKind.Contact, height: hit.z);
    }

    /// <summary>把实际出手、触面与收势的坐标和高度交给实录。</summary>
    /// <param name="phase">本招的事件名。</param>
    /// <param name="point">实际所在的平面位置。</param>
    /// <param name="at">施放内的实际时点。</param>
    /// <param name="kind">实录的事件类型。</param>
    /// <param name="height">高出触点地面的高度。</param>
    /// <param name="strength">需要额外记录的尺寸。</param>
    private void Note(string phase, Vector2 point, float at, EffectEventKind kind, float height = 0f,
        float? strength = null) => Report(phase, point, at, footprint.Forward, kind: kind, strength: strength, height: height);

    /// <summary>取消或换世界时停止回报，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        ended = true;
        if (!Finished && Map == World.world)
            Note("横瀑中断", footprint.Centre, time, EffectEventKind.Interrupted);
    }
}
