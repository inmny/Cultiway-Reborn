using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选中的地面聚光，停住片刻后沿固定的四条短射线同时结算一次阳伤。</summary>
/// <param name="order">正式受理的作用倍率和任务范围。</param>
/// <param name="spread">射线展宽程度，展宽时会缩短射线。</param>
/// <param name="appearance">随蓄势长高的棱镜外观。</param>
/// <param name="targets">可选的整阵人物去重记录。</param>
internal sealed partial class PrismBurstCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PrismBurst", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = static (_, target) => CanFormAt(World.world, target.Position, target),
        AlsoCheckDefaultAim = true,
        Pattern = new("#ffe8a6")
        {
            Effect = BurstAt,
            Power = true,
            Scale = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, target, part, appearance, targets) => Create(input, target, part.Slot.Scale, appearance, targets),
        },
    };

    /// <summary>公共入口使用的法术编号。</summary>
    internal const string AbilityId = "basic.prism_burst";

    /// <summary>一次施放的灵力费用和从施术者到亮结的最远距离。</summary>
    internal const float Cost = 5f, Range = 5f;

    /// <summary>无遮挡射线的长度和半宽，单位为地块。</summary>
    internal const float Length = 1.25f, HalfWidth = .20f;

    /// <summary>本次的无遮挡光长与半宽，收束会拉长细光，展宽会缩短粗光。</summary>
    private readonly float rayLength = Length / spread;
    private readonly float rayHalfWidth = HalfWidth * spread;

    /// <summary>亮结聚拢、爆开和爆开后光末退尽的世界秒数。</summary>
    internal const float GatherFor = .14f, BurstAt = .40f, FadeFor = .25f;

    /// <summary>短射线的查挡高度，以及交给通常减伤和护盾处理的阳伤。</summary>
    internal const float RayHeight = .18f, BaseDamage = 16f;

    /// <summary>四条射线和本次确实发生的挡点、触脚位置。</summary>
    private readonly Ray[] rays = new Ray[4];
    private readonly List<Glint> glints = new();

    /// <summary>锁定的亮结、出手朝向、攻击阵营和敌我判定。</summary>
    private Vector2 centre, forward;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>本次专用画层和世界时钟。负的爆开时点表示正在蓄光。</summary>
    private PrismBurstDrawing drawing;
    private double startedAt;
    private float time, burstAt = -1f;

    /// <summary>还未收到的受击回执及施放是否已经退出。</summary>
    private int pending;
    private bool stopped;

    /// <summary>一支射线的方向、实际长度和最先碰到的挡面。</summary>
    /// <param name="direction">从亮结往外的方向。</param>
    /// <param name="reach">截短之后的长度。</param>
    /// <param name="halfWidth">本支的实际半宽。</param>
    /// <param name="stop">原版地面坐标中的实际挡点。</param>
    /// <param name="block">挡点的实录名称，无挡面时为空。</param>
    internal readonly struct Ray(Vector2 direction, float reach, float halfWidth, Vector3 stop, string block)
    {
        /// <summary>固定朝向、实际长度和最早挡点。</summary>
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
        internal readonly float HalfWidth = halfWidth;
        internal readonly Vector3 Stop = stop;
        internal readonly string Block = block;

        /// <summary>垂直于射线的地图方向。</summary>
        internal Vector2 Side => new(-Direction.y, Direction.x);

        /// <summary>确定位置仍在这一条射线的实际长宽内。</summary>
        /// <param name="along">离亮结的前向距离。</param>
        /// <param name="across">离射线中线的横向距离。</param>
        internal bool Contains(float along, float across) =>
            Reach > 0f && along >= 0f && along <= Reach && Mathf.Abs(across) <= HalfWidth;
    }

    /// <summary>固定一处真实触点的画面反馈。</summary>
    /// <param name="rayIndex">造成接触的射线。</param>
    /// <param name="offset">该点相对亮结的地面坐标。</param>
    internal readonly struct Glint(int rayIndex, Vector2 offset)
    {
        /// <summary>触点所属的射线和相对亮结的位置。</summary>
        internal readonly int RayIndex = rayIndex;
        internal readonly Vector2 Offset = offset;
    }

    /// <summary>只接受可选中的近处实地，供公共基础法术入口创建。</summary>
    /// <param name="input">公共入口传入的施术者与实际点位。</param>
    /// <param name="order">正式请求与任务限制。</param>
    internal static PrismBurstCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, 1f, default, null);

    /// <summary>展宽的阵位沿用原术的射程与实地限制。</summary>
    /// <param name="input">公共入口传入的施术者与实际点位。</param>
    /// <param name="order">正式请求与任务限制。</param>
    /// <param name="spread">阵位的展宽程度。</param>
    /// <param name="appearance">阵位的外观计划。</param>
    /// <param name="targets">整阵去重时共用的受击名单。</param>
    private static PrismBurstCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, float spread,
        SpellAppearance appearance, SpellPatternTargets targets) =>
        (input.Target - input.Source.current_position).sqrMagnitude <= Range * Range &&
        CanFormAt(World.world, input.Target, order) ? new PrismBurstCast(order, spread, appearance, targets) : null;

    /// <summary>爆开前随施术者中止，已经散开的光末可以在原地退尽。</summary>
    protected override bool SurvivesSource => burstAt >= 0f;

    /// <summary>在受理时一次性固定亮结位置和施放方向。</summary>
    /// <param name="input">受理后的世界坐标和攻击归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        centre = input.Target;
        forward = (centre - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        drawing = Own(new PrismBurstDrawing(Root, centre, unchecked((int)Id), IsOpenAt, rayLength));
        if (appearance.Target > 1f)
            grand = Own(new PrismBurstGrandDrawing(Root, centre, appearance));
        ReadRays();
        drawing.Draw(0f, -1f, rays, glints);
        Report("迸光锁点", centre, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>预告和爆开读取当拍挡面，爆开后冻结触点，只推进画面和受击回执。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (burstAt < 0f)
        {
            if (!CanFormAt(Map, centre, order))
            {
                Cancel();
                return;
            }

            ReadRays();
            if (time >= BurstAt)
            {
                burstAt = time;
                Burst();
            }
        }

        float age = burstAt < 0f ? -1f : time - burstAt;
        if (age >= (grand != null ? PrismBurstGrandDrawing.FadeFor : FadeFor) && pending == 0)
        {
            Report("迸光收尽", centre, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(time, age, rays, glints);
        grand?.Draw(time, age, rays, glints);
    }

    /// <summary>让原版整身贴图轻收肩、送身，沿用实际脚位和比例。</summary>
    /// <param name="actor">原版当前正在画的人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || renderer.sprite == null) return false;
        float age = burstAt < 0f ? -1f : time - burstAt;
        return PaintCaster(actor, renderer, forward, time, age);
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float age)
    {
        if (renderer.sprite == null || age >= .16f) return false;

        float lean = age < 0f
            ? -.13f * Mathf.SmoothStep(0f, 1f, time / GatherFor)
            : .18f * (1f - Mathf.SmoothStep(0f, 1f, age / .16f));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * lean);
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, 0f), shoulder,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>沿出手方向、左侧、后方和右侧，各自查这一拍最早遇到的挡面。</summary>
    private void ReadRays()
    {
        Vector2 direction = forward;
        for (int index = 0; index < rays.Length; index++)
        {
            rays[index] = Trace(direction);
            direction = rays[index].Side;
        }
    }

    /// <summary>用射线的全宽查墙格、建筑、任务边界和共用敌方屏障。</summary>
    /// <param name="direction">要检查的实际射线方向。</param>
    private Ray Trace(Vector2 direction) =>
        Trace(Map, order, kingdom, Source.id, centre, direction, rayLength, rayHalfWidth);

    internal static Ray Trace(MapBox map, in ActiveAbilityTarget order, Kingdom kingdom, long source,
        Vector2 centre, Vector2 direction, float rayLength, float rayHalfWidth)
    {
        Vector3 start = new(centre.x, centre.y, RayHeight);
        Vector3 end = start + (Vector3)(direction * rayLength);
        Vector3 side = new Vector3(-direction.y, direction.x, 0f) * rayHalfWidth;
        var from = new AbilityCapsule(0, start - side, start + side, 0f, null);
        var to = new AbilityCapsule(0, end - side, end + side, 0f, null);
        Bounds area = AbilityContactIndex.Swept(from, to);
        Vector3 low = area.min, high = area.max;
        float first = float.PositiveInfinity;
        Vector3 stop = default;
        string block = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (IsOpen(map.GetTile(column, row), order)) continue;
            Vector3 position = new(column + .5f, row + .5f, RayHeight);
            var wall = new AbilityCapsule(0, position, position, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 point, out _) ||
                at >= first) continue;

            first = at;
            stop = point;
            block = "迸光墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < first)
        {
            first = barrierAt;
            stop = barrier;
            block = "迸光屏障挡";
        }

        return new Ray(direction, rayLength * Mathf.Clamp01(first), rayHalfWidth, stop, block);
    }

    /// <summary>用爆开当拍的四条有效射线检查实际脚位，每个敌人最多提交一次普通受击。</summary>
    private void Burst()
    {
        Report("迸光爆开", centre, burstAt, forward, kind: EffectEventKind.Active);
        for (int index = 0; index < rays.Length; index++)
        {
            Ray ray = rays[index];
            if (ray.Block == null)
                Report("迸光射线", centre + ray.Direction * ray.Reach, burstAt, ray.Direction,
                    strength: ray.Reach, height: RayHeight);
            else
            {
                glints.Add(new Glint(index, (Vector2)ray.Stop - centre));
                Report(ray.Block, ray.Stop, burstAt, ray.Direction, kind: EffectEventKind.Clash,
                    strength: ray.Reach, height: ray.Stop.z);
            }
        }

        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            new ElementComposition(pos: 1f), damageOrigin: order.RuntimeData.DamageOrigin);
        float candidateReach = Mathf.Sqrt(rayLength * rayLength + rayHalfWidth * rayHalfWidth);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, candidateReach, enemies).Distinct().ToArray())
        {
            Vector2 foot = actor.current_position;
            float height = actor.position_height;
            if (height > RayHeight || !IsOpenAt(foot) || targets?.CanAffect(actor.id) == false) continue;
            int index = FindRay(rays, foot - centre);
            if (index < 0) continue;

            Vector2 direction = rays[index].Direction;
            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(damage, target, new Vector3(foot.x, foot.y, height), 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                float settledAt = (float)(Map.getCurWorldTime() - startedAt);
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, direction, target, result.HealthLost, height: height);
                    Report("迸光受伤", foot, settledAt, direction, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("迸光护盾吸收", foot, settledAt, direction, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            targets?.Mark(target);
            pending++;
            glints.Add(new Glint(index, foot - centre));
            Report("迸光触脚", foot, burstAt, direction, target, kind: EffectEventKind.Contact, height: height);
        }

        if (pending == 0) Report("迸光落空", centre, burstAt, forward);
    }

    /// <summary>重叠处取离脚点最近的一条中线，每个脚点只返回一支射线。</summary>
    /// <param name="offset">实际脚点相对亮结的位置。</param>
    internal static int FindRay(Ray[] rays, Vector2 offset)
    {
        int winner = -1;
        float nearest = float.PositiveInfinity;
        for (int index = 0; index < rays.Length; index++)
        {
            Ray ray = rays[index];
            float along = Vector2.Dot(offset, ray.Direction), across = Mathf.Abs(Vector2.Dot(offset, ray.Side));
            if (across >= nearest || !ray.Contains(along, across) || ray.Block != null && along >= ray.Reach)
                continue;

            winner = index;
            nearest = across;
        }
        return winner;
    }

    /// <summary>确认亮结所在处仍是任务允许的开放实地。</summary>
    /// <param name="map">施放所在的地图。</param>
    /// <param name="point">点中的地面位置。</param>
    /// <param name="order">正式请求的任务范围。</param>
    internal static bool CanFormAt(MapBox map, Vector2 point, in ActiveAbilityTarget order)
    {
        WorldTile tile = TileAt(map, point);
        return order.WorldScope?.IsValid() != false && IsOpen(tile, order) &&
            tile.Type is { ground: true, liquid: false };
    }

    /// <summary>射线和画面都从实际地图格读取开放区域。</summary>
    /// <param name="point">要判断的位置。</param>
    private bool IsOpenAt(Vector2 point) => IsOpen(TileAt(Map, point), order);

    /// <summary>取得原版地图上的实际地块。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">地图位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>光经过的位置须无硬地格、活建筑或任务边界。</summary>
    /// <param name="tile">要检查的地块。</param>
    /// <param name="order">正式请求的任务限制。</param>
    internal static bool IsOpen(WorldTile tile, in ActiveAbilityTarget order) =>
        tile?.Type is { block: false, wall: false, mountains: false } && tile.top_type?.wall != true &&
        tile.building?.isAlive() != true && order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>中断后结束画层，并停止记录本次迟到的受击回执。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("迸光中止", centre, time, forward, kind: EffectEventKind.Interrupted);
    }
}
