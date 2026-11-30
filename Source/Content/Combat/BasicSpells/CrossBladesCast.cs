using System;
using System.Collections.Generic;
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

/// <summary>沿指定方向合成一高一低两道短刃，只在交锋当拍计算一次普通金伤。</summary>
/// <param name="order">正式受理交来的方向、伤害倍率和世界许可。</param>
/// <param name="span">交点和刃背沿出手方向伸展的比例。</param>
/// <param name="appearance">刃脊的体量和生长时间。</param>
/// <param name="targets">要求全阵只处理一次的目标名单。</param>
internal sealed class CrossBladesCast(ActiveAbilityTarget order, float span = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrossBlades", "element_root/iron",
        Cost, Range, 0f, Create)
    {
        Pattern = new("#b7e0ed")
        {
            Release = ReleaseAt,
            Effect = MeetAt,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Sequential = true,
            Results = [SpellResultKind.Damage],
            Create = (input, order, part, appearance, targets) =>
                Create(input, order, part.Slot.Scale, appearance, targets),
        },
    };

    /// <summary>正式编号、单次灵力与从脚下量起的瞄准距离。</summary>
    internal const string AbilityId = "basic.cross_blades";
    internal const float Cost = 5f, Range = 2.15f, BaseDamage = 22f;

    /// <summary>两道刃在地面投影上的交叉位置，以及凝刃、亮棱和余屑的时间。</summary>
    internal const float Crossing = 1.23f, MeetAt = .215f, EdgeOut = .063f, BreakAfter = .082f, FadeAfter = .325f;
    internal const float ReleaseAt = .135f, RecoverAfter = .143f;
    private const float SeedSize = .045f;

    /// <summary>从窄尾沿棱背走到斜尖，再沿开锋的一面返回。画面和接触共用这些顶点。</summary>
    internal static readonly Vector2[] Outline =
        [new(-1f, -.10f), new(-.64f, -.81f), new(.41f, -1f), new(1f, .03f),
         new(.49f, .86f), new(-.53f, .67f)];

    /// <summary>两道刃各自的可见实体。未遇阻时接触点为空。</summary>
    /// <param name="shape">与画面相同的宽薄实体。</param>
    /// <param name="axis">从窄尾指向刃尖的地图方向。</param>
    /// <param name="stop">刃面首先触及的障碍表面。</param>
    /// <param name="block">真实遮挡的事件名称。</param>
    internal readonly struct Blade(AbilityCapsule shape, Vector2 axis, Vector3 stop, string block)
    {
        /// <summary>与绘制同形的薄实体及它的地图方向。</summary>
        internal readonly AbilityCapsule Shape = shape;
        internal readonly Vector2 Axis = axis;

        /// <summary>实际挡面位置与回报名称。</summary>
        internal readonly Vector3 Stop = stop;
        internal readonly string Block = block;
    }

    /// <summary>记录已确认的碰触及其所在的刃向。</summary>
    /// <param name="point">实际表面位置和高度。</param>
    /// <param name="axis">发生接触的斜刃方向。</param>
    internal readonly struct BladeContact(Vector3 point, Vector2 axis)
    {
        /// <summary>实际触点与刃向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Axis = axis;
    }

    /// <summary>施术者脚位锁在起手位置。两刃共享当次瞄准方向与敌我规则。</summary>
    private Vector3 foot;
    private Vector2 forward;
    private bool right;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private BodyControlLease stance;
    private GetHitEvent damage;
    private CrossBladesDrawing drawing;

    /// <summary>同一拍的两道刃共用一份命中名单。先排交锋，再等正式受击回执。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly HashSet<long> touched = new();
    private readonly List<BladeContact> impacts = new();
    private Blade low, high;
    private double started;
    private float met = -1f;
    private int pending;
    private bool released, recovered, stopped;
    /// <summary>巨刃至少打出一次实际伤口后，才留下跨拍的余像。</summary>
    private bool hitConfirmed;

    /// <summary>供基础法术登记。已被别的动作占住身体时，让受理入口退回灵力。</summary>
    /// <param name="input">正式入口提供的施术者与瞄准方向。</param>
    /// <param name="order">原选点请求及世界许可。</param>
    internal static CrossBladesCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, 1f, default, null);

    /// <summary>阵位沿用原术的站姿限制，并把该位的伸展比例交给实际刃面。</summary>
    /// <param name="input">正式入口提供的施术者与瞄准方向。</param>
    /// <param name="order">原选点请求及世界许可。</param>
    /// <param name="span">阵位的伸展比例。</param>
    /// <param name="appearance">刃脊的体量和生长时间。</param>
    /// <param name="targets">要求全阵只处理一次的目标名单。</param>
    private static CrossBladesCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, float span,
        SpellAppearance appearance, SpellPatternTargets targets) =>
        BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance) ? null :
            new CrossBladesCast(order, span, appearance, targets);

    /// <summary>巨刃把凝钢和断脊拉长，沿用原有交锋与控制归还的先后关系。</summary>
    private float WindupRatio => appearance.Target > 1f ? Mathf.Max(1f, appearance.Seconds / MeetAt) : 1f;
    private float TailRatio => appearance.Target > 1f ? 2.45f : 1f;

    /// <summary>停步固定脚下，锁定本次方向，准备共用金伤与画层。</summary>
    /// <param name="input">实际施术者、朝向和进攻阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = new CrossBladesDrawing(Root, foot, unchecked((int)Id), span, appearance);
        Note("交刃凝钢", 0f, foot, EffectEventKind.Preparing);
    }

    /// <summary>先逐拍展开双刃，交锋时对齐真实刃面与敌人身体，然后灭光、归还站姿并散尽。</summary>
    /// <param name="elapsed">受理以来的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (met < 0f)
        {
            if (stance?.IsHeld != true || order.WorldScope?.IsValid() == false ||
                (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .12f * .12f)
            {
                Cancel();
                return;
            }

            float opening = Mathf.InverseLerp(ReleaseAt * WindupRatio, MeetAt * WindupRatio, elapsed);
            low = OpenBlade(false, Mathf.Lerp(.29f, 1f, opening));
            high = OpenBlade(true, Mathf.Lerp(.23f, 1f, opening));
            if (!released && elapsed >= ReleaseAt * WindupRatio)
            {
                released = true;
                Note("交刃出手", elapsed, low.Shape.A, EffectEventKind.Released);
            }
            if (elapsed >= MeetAt * WindupRatio) Strike(elapsed);
        }

        float after = met < 0f ? -1f : elapsed - met;
        if (!recovered && after >= RecoverAfter * TailRatio)
        {
            recovered = true;
            stance.Dispose();
            Note("交刃回身", elapsed, foot, EffectEventKind.Recovering);
        }
        if (after >= FadeAfter * TailRatio && pending == 0)
        {
            Note("交刃散尽", elapsed, foot, EffectEventKind.Completed);
            if (appearance.Target > 1f && hitConfirmed)
            {
                CrossBladesAfterimage.Keep(Root, Map, drawing, low, high, after);
                drawing = null;
            }
            Complete();
            return;
        }
        drawing.Draw(low, high, elapsed / WindupRatio, after / TailRatio, impacts, hitConfirmed ? after : -1f);
    }

    /// <summary>把同一时点的两道实际刃面与敌人身体求交。即使碰到两刃，也只提交一笔。</summary>
    /// <param name="elapsed">交锋实际发生的世界秒数。</param>
    private void Strike(float elapsed)
    {
        met = elapsed;
        bool crosses = low.Block == null && high.Block == null;
        Vector3 centre = crosses ? (low.Shape.A + high.Shape.A) * .5f :
            low.Shape.Prism != null ? low.Shape.A : high.Shape.A;
        if (low.Shape.Prism != null || high.Shape.Prism != null)
            Note(crosses ? "交刃交锋" : "交刃截断", met, centre, EffectEventKind.Active);
        ReportBlock(low);
        ReportBlock(high);

        CombatTargeting.CaptureBodies(foot, Range * Mathf.Max(1f, span), enemies, touched, bodies);
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id) || targets?.CanAffect(body.Id) == false ||
                !Allows(TileAt(body.Boundary.A))) continue;
            if (Contact(low, body.Boundary, out BladeContact touch) || Contact(high, body.Boundary, out touch))
                Queue(body.Id, touch);
        }
        if (touched.Count == 0 && crosses)
            Note("交刃落空", met, centre, EffectEventKind.WorldResult);
    }

    /// <summary>遮挡事件取各自实际刃面、位置和来向。</summary>
    /// <param name="blade">撞到真实挡面的那道刃。</param>
    private void ReportBlock(Blade blade)
    {
        if (blade.Block != null)
            Report(blade.Block, blade.Stop, met, blade.Axis, kind: EffectEventKind.Clash, height: blade.Stop.z);
    }

    /// <summary>用共用空间查询取刃面实际碰到身体的位置。</summary>
    /// <param name="blade">截断后的真实刃面。</param>
    /// <param name="body">由原版体型和位置得到的身体。</param>
    /// <param name="touch">若碰到，返回表面接触点。</param>
    private bool Contact(Blade blade, in AbilityCapsule body, out BladeContact touch) =>
        Contact(blade, body, Map, Allows, out touch);

    internal static bool Contact(Blade blade, in AbilityCapsule body, MapBox map, Func<WorldTile, bool> allows,
        out BladeContact touch)
    {
        touch = default;
        var shape = blade.Shape;
        if (shape.Prism == null || !shape.Prism.Pose.Bounds().Intersects(AbilityContactIndex.Swept(body, body)) ||
            !AbilityPairSweep.Find(shape, shape, body, body, out _, out Vector3 point, out _) ||
            !allows(TileAt(map, point))) return false;
        touch = new BladeContact(point, blade.Axis);
        return true;
    }

    /// <summary>一次接触只占一个受击名额。扣血和吸收量均读取实际回执。</summary>
    /// <param name="target">被刃面碰到的人物编号。</param>
    /// <param name="touch">刃面真实碰到的位置与方向。</param>
    private void Queue(long target, BladeContact touch)
    {
        Vector3 point = touch.Point;
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world) return;
                float elapsed = (float)(Map.getCurWorldTime() - started);
                bool wounded = result.HealthLost > 0;
                bool shielded = result.ShieldAbsorbed > 0f;
                if (wounded || shielded) impacts.Add(touch);
                Report(wounded ? "交刃金伤" : shielded ? "交刃护盾吸收" : "交刃触而未伤", point,
                    elapsed, touch.Axis, target, result.HealthLost, result.ShieldAbsorbed,
                    wounded ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
                    strength: wounded ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
                if (wounded)
                {
                    hitConfirmed = true;
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
                }
            })) return;
        touched.Add(target);
        targets?.Mark(target);
        pending++;
        Report("交刃触身", point, met, touch.Axis, target, kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>从脚前小棱展开到目标长度。同一片实体先受墙格与敌方屏障裁截。</summary>
    /// <param name="upper">是否取相对较高的一刃。</param>
    /// <param name="size">该刃目前打开的比例。</param>
    private Blade OpenBlade(bool upper, float size) =>
        OpenBlade(upper, size, foot, forward, span, Map, kingdom, Source.id, Allows);

    internal static Blade OpenBlade(bool upper, float size, Vector3 foot, Vector2 forward, float span,
        MapBox map, Kingdom kingdom, long source, Func<WorldTile, bool> allows)
    {
        Vector2 across = new(-forward.y, forward.x);
        float slope = (upper ? -.69f : .73f) / (span * span);
        Vector2 axis = (forward + across * slope).normalized;
        var start = ShapeAt(upper, axis, SeedSize, foot, forward, across, span);
        var end = ShapeAt(upper, axis, size, foot, forward, across, span);
        Bounds sweep = AbilityContactIndex.Swept(start, end);
        float limit = 1f;
        Vector3 stop = default;
        string block = null;
        for (int row = Mathf.CeilToInt(sweep.min.y) - 1; row <= Mathf.FloorToInt(sweep.max.y); row++)
        for (int column = Mathf.CeilToInt(sweep.min.x) - 1; column <= Mathf.FloorToInt(sweep.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, sweep.center.z);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, sweep.extents.z + .01f));
            if (!AbilityPairSweep.Find(start, end, wall, wall, out float at, out Vector3 point, out _) ||
                at >= limit) continue;
            limit = at;
            stop = point;
            block = "交刃墙挡";
        }
        if (ConstructedAbilityService.TryClipCrossBlades(start, end, kingdom, source,
                out float shieldAt, out Vector3 shieldPoint) && shieldAt <= limit)
        {
            limit = shieldAt;
            stop = shieldPoint;
            block = "交刃屏障挡";
        }
        var shape = block == null ? end : limit <= .01f ? default : start.At(end, limit - .006f);
        return new Blade(shape, axis, stop, block);
    }

    /// <summary>用实际角度、长度和高低位置放置同一个刃面轮廓。</summary>
    /// <param name="upper">是否取相对较高的一刃。</param>
    /// <param name="axis">沿地图的刃长方向。</param>
    /// <param name="size">刃从脚前向外打开的比例。</param>
    private static AbilityCapsule ShapeAt(bool upper, Vector2 axis, float size, Vector3 foot, Vector2 forward,
        Vector2 across, float span)
    {
        Vector2 side = new(-axis.y, axis.x);
        Vector2 centre = (Vector2)foot + forward * (Crossing * size * span) +
            across * ((upper ? .28f : -.27f) * (1f - size));
        Vector3 position = new(centre.x, centre.y, foot.z + (upper ? .60f : .37f));
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)axis * ((upper ? .96f : 1.01f) * size * span));
        frame.SetColumn(1, Vector3.forward * (.085f * size));
        frame.SetColumn(2, ((Vector3)side * (upper ? .195f : .18f) + Vector3.forward * (upper ? -.055f : .045f)) * size);
        frame.SetColumn(3, new Vector4(position.x, position.y, position.z, 1f));
        return new AbilityCapsule(0, position, position, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    /// <summary>用人物当前整张贴图后收、送肩再回正，脚位保持在同一处。</summary>
    /// <param name="actor">原版当前在画的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        float age = (float)(Map.getCurWorldTime() - started);
        return PaintPose(renderer, forward, right, age / WindupRatio, met < 0f ? -1f : (age - met) / TailRatio);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool right, float warmup, float after)
    {
        if (renderer.sprite == null) return false;
        Vector2 across = new(-forward.y, forward.x);
        float load = Mathf.SmoothStep(0f, 1f, warmup / ReleaseAt) * (1f - Mathf.InverseLerp(ReleaseAt, MeetAt, warmup));
        float drive = Mathf.InverseLerp(ReleaseAt, MeetAt, warmup) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, after) / RecoverAfter));
        Vector2 lean = forward * (.21f * drive - .115f * load) + across * (.056f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.055f * load - .04f * drive),
            renderer.sprite.bounds.size.y * scale * .62f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>换世界或动作中断时收回身体与画面。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("交刃中断", (float)(Map.getCurWorldTime() - started), foot, EffectEventKind.Interrupted);
        drawing?.Dispose();
    }

    /// <summary>从实际位置取得脚下原版格子。</summary>
    /// <param name="point">世界平面位置。</param>
    private WorldTile TileAt(Vector2 point) => TileAt(Map, point);

    private static WorldTile TileAt(MapBox map, Vector2 point) => map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>格子必须存在且在本次世界任务许可内。</summary>
    /// <param name="tile">位于刃面或人物脚下的格子。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>用实际三维位置登记一次已经发生的招式转折。</summary>
    /// <param name="phase">阶段名。</param>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    /// <param name="point">阶段发生的位置和高度。</param>
    /// <param name="kind">导出的事件种类。</param>
    private void Note(string phase, float elapsed, Vector3 point, EffectEventKind kind) =>
        Report(phase, point, elapsed, forward, kind: kind, height: point.z);
}
