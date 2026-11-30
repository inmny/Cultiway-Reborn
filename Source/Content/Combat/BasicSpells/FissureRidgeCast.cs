using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿脚下的一条窄缝逐段翻土，在土脊抬起的当拍结算一次伤害。</summary>
/// <param name="order">施放的目标、威力和地块许可。</param>
/// <param name="scale">真实行程和土带宽度的倍率。</param>
/// <param name="look">巨相的高度与成形时间。</param>
/// <param name="targets">要求整阵对同一人物只结算一次时的名单。</param>
internal sealed class FissureRidgeCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance look = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FissureRidge", "element_root/earth",
        Cost, Range, 0f, target => new FissureRidgeCast(target))
    {
        Pattern = new("#b38961")
        {
            Release = SendAt,
            Power = true,
            Scale = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            CanPlace = (_, aim, _) => aim.Object is not Actor actor ||
                Grounded(actor) && OpenTile(actor.current_tile, aim.WorldScope),
            Create = (_, aim, part, look, targets) => new FissureRidgeCast(aim, part.Slot.Scale, look, targets),
        },
    };

    /// <summary>正式能力编号。</summary>
    internal const string AbilityId = "basic.fissure_ridge";
    /// <summary>灵力消耗、从脚点量起的行程，以及土脊半宽。</summary>
    internal const float Cost = 6f, Range = 4f, HalfWidth = .43f;
    /// <summary>每段从自己的抬起时点算起的回落和消失时间，以及挡点土尘的寿命。</summary>
    internal const float FallAfter = .12f, RidgeLife = .28f, DustLife = .17f;

    /// <summary>完整路程的分段数。</summary>
    internal const int SectionCount = 3;
    /// <summary>出脚、第一段抬起以及后续两段的间隔，单位为世界秒。</summary>
    internal const float SendAt = .06f, FirstLead = .16f, Beat = .17f;
    /// <summary>留开施术者的脚点，且只把足够长的地缝抬成实土。</summary>
    internal const float FootGap = .16f, MinimumRidge = .32f;
    /// <summary>走普通减伤和护盾的单次土伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>巨相分段更宽，留出足够时间让翻起的崖层立稳并回落。</summary>
    private bool Grand => look.NeedsScaleDrawing;
    private float Width => HalfWidth * scale;
    private float FallTime => Grand ? .42f : FallAfter;
    private float Life => Grand ? .78f : RidgeLife;

    /// <summary>本帧真正抬起的一段，长度从施术者最初站位量起。</summary>
    /// <param name="from">段起点距离。</param>
    /// <param name="to">段终点距离。</param>
    /// <param name="raisedAt">该段实际抬起的施放时间。</param>
    internal readonly struct Ridge(float from, float to, float raisedAt)
    {
        /// <summary>段的真实起止距离。</summary>
        internal readonly float From = from, To = to;
        /// <summary>该段实际抬起的施放时间。</summary>
        internal readonly float RaisedAt = raisedAt;
    }

    /// <summary>画面与事件读同一份已抬起的分段。</summary>
    private readonly List<Ridge> ridges = new(SectionCount);
    /// <summary>本次已经送入受击队列的人物。</summary>
    private readonly HashSet<long> hit = new();
    /// <summary>固定的出手脚点、朝向、横向和真实挡点。</summary>
    private Vector2 origin, forward, across, obstruction;
    /// <summary>共用目标规则和已确定归属的伤害资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    /// <summary>本次世界内的临时土脊画层。</summary>
    private FissureRidgeDrawing drawing;
    /// <summary>实际施放时间、当前段时窗、导向的起点与已确认前缘，以及撞停时间。</summary>
    private float time, beatStart, beatEnd, guideFrom, front, blockedAt = -1f;
    /// <summary>已报告回落的段数和仍在等结果的受击数。</summary>
    private int fallen, pending;
    /// <summary>记录导向是否已出脚、是否已到终点、是否退出。</summary>
    private bool sent, ended, cancelled;

    /// <summary>地缝离脚以后可自行落完。</summary>
    protected override bool SurvivesSource => sent;

    /// <summary>从受理时的站位锁定朝向，保留原版人物整身绘制。</summary>
    /// <param name="input">正式施放入口提供的方向和敌我归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        Vector2 aim = input.Target;
        Actor selected = order.Object as Actor;
        if (selected != null)
            Report("裂脊择敌", aim, 0f, (aim - origin).normalized, selected.id, kind: EffectEventKind.Preparing);
        else if (Grand)
        {
            Actor nearest = CombatTargeting.EnemiesAround(aim, .65f, enemies)
                .Where(actor => Grounded(actor) && OpenAt(actor.current_position) &&
                    ((Vector2)actor.current_position - origin).sqrMagnitude <= Range * Range)
                .OrderBy(actor => ((Vector2)actor.current_position - (Vector2)input.Target).sqrMagnitude)
                .ThenBy(actor => actor.id).FirstOrDefault();
            if (nearest != null)
            {
                aim = nearest.current_position;
                Report("裂脊择敌", aim, 0f, (aim - origin).normalized, nearest.id, kind: EffectEventKind.Preparing);
            }
        }
        aim -= origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        across = new Vector2(-forward.y, forward.x);
        damage = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), ElementComposition.Static.Earth);
        Report("裂脊起势", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先推进当前段的导向和抬升，再让已经抬过的土脊在原地落下。</summary>
    /// <param name="elapsed">本次施放已经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (time >= SendAt && !sent)
        {
            sent = true;
            origin = Source.current_position;
            beatStart = time;
            beatEnd = time + (Grand ? .25f : FirstLead);
            drawing = Own(new FissureRidgeDrawing(Root, origin, forward, across, OpenAt, unchecked((int)Id),
                Range * scale, Width, look));
            Report("裂脊出脚", origin, time, forward, kind: EffectEventKind.Released);
        }
        if (sent && !ended) AdvanceFront();

        while (fallen < ridges.Count && time - ridges[fallen].RaisedAt >= FallTime)
        {
            Ridge ridge = ridges[fallen++];
            Report("裂脊回落", At((ridge.From + ridge.To) * .5f), time, forward,
                kind: EffectEventKind.Recovering);
        }

        float ridgeEnd = ridges.Count == 0 ? 0f : ridges[ridges.Count - 1].RaisedAt + Life;
        float dustEnd = blockedAt < 0f ? 0f : blockedAt + DustLife;
        if (ended && pending == 0 && time >= Mathf.Max(ridgeEnd, dustEnd))
        {
            Report("裂脊回收", blockedAt < 0f ? At(front) : obstruction, time, forward,
                kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (sent) drawing.Draw(time, ridges, guideFrom, front, blockedAt, obstruction, FallTime, Life);
    }

    /// <summary>用当前实地裁掉前缘，抵达段尾时只抬起本帧确认的这一段。</summary>
    private void AdvanceFront()
    {
        float plannedEnd = Range * scale * (ridges.Count + 1) / SectionCount;
        float wanted = Mathf.Lerp(guideFrom, plannedEnd, Mathf.InverseLerp(beatStart, beatEnd, time));
        bool blocked = FirstBlock(wanted, out front, out Vector2 contact);
        if (!blocked && time < beatEnd) return;

        float from = Mathf.Max(guideFrom, FootGap);
        if (front - from >= MinimumRidge)
        {
            var ridge = new Ridge(from, front, time);
            ridges.Add(ridge);
            Raise(ridge);
            guideFrom = front;
            // 只有通畅走完的末脊才交出接续落点。撞墙时抬起的短脊照常结算。
            if (!blocked && ridges.Count == SectionCount)
                ReportResult(SpellResultKind.GroundContact, At((ridge.From + ridge.To) * .5f), forward);
        }

        if (blocked)
        {
            obstruction = contact;
            blockedAt = time;
            Report("裂脊遇阻", obstruction, time, forward, kind: EffectEventKind.Clash);
        }
        ended = blocked || ridges.Count == SectionCount;
        beatStart = time;
        beatEnd = time + (Grand ? .29f : Beat);
    }

    /// <summary>只对抬升段正上方的敌对脚点登记土伤。</summary>
    /// <param name="ridge">这帧真正抬起的地面范围。</param>
    private void Raise(in Ridge ridge)
    {
        Vector2 centre = At((ridge.From + ridge.To) * .5f);
        float halfLength = (ridge.To - ridge.From) * .5f;
        float radius = Mathf.Sqrt(halfLength * halfLength + Width * Width);
        Report("裂脊抬升", centre, time, forward, kind: EffectEventKind.Active, strength: ridge.To - ridge.From);
        if (Grand) Report("裂脊巨崖", centre, time, forward, kind: EffectEventKind.Active, strength: Width * 2f);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
        {
            if (hit.Contains(actor.id) || targets?.CanAffect(actor.id) == false || !Grounded(actor))
                continue;
            Vector2 foot = actor.current_position;
            Vector2 offset = foot - origin;
            float distance = Vector2.Dot(offset, forward);
            if (distance < ridge.From || distance > ridge.To ||
                Mathf.Abs(Vector2.Dot(offset, across)) > Width || !OpenAt(foot)) continue;
            Strike(actor.id, foot, ridge.RaisedAt);
        }
    }

    /// <summary>只接触脚点仍贴着地面的敌人。</summary>
    /// <param name="actor">准备选中或结算的人物。</param>
    internal static bool Grounded(Actor actor) =>
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .0001f;

    /// <summary>登记一次接触，扣血和护盾事件由正常结算结果确认。</summary>
    /// <param name="target">脚点在本段内的敌人。</param>
    /// <param name="foot">抬升当拍采到的脚点。</param>
    /// <param name="at">本段实际抬起的时点。</param>
    private void Strike(long target, Vector2 foot, float at)
    {
        if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
            {
                pending--;
                if (cancelled || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("裂脊受伤", foot, at, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    if (order.Object is Actor selected && selected.id == target)
                        Report("裂脊选中目标受伤", foot, at, forward, target, kind: EffectEventKind.Active);
                    ReportResult(SpellResultKind.Damage, foot, forward, target, result.HealthLost);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("裂脊护盾吸收", foot, at, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) return;

        hit.Add(target);
        targets?.Mark(target);
        pending++;
        Report("裂脊接触", foot, at, forward, target, kind: EffectEventKind.Contact);
    }

    /// <summary>沿窄带推进整个截面，取原版挡格面或格角上首次碰到的一点。</summary>
    /// <param name="distance">这一帧最多前进到的距离。</param>
    /// <param name="limit">从出发点量的真实前缘。</param>
    /// <param name="contact">带宽内碰到的实际原版格面。</param>
    private bool FirstBlock(float distance, out float limit, out Vector2 contact)
        => FirstBlock(Map, order.WorldScope, origin, forward, Width, distance, out limit, out contact);

    internal static bool FirstBlock(MapBox map, ConstructionWorldScope scope, Vector2 origin, Vector2 forward,
        float halfWidth, float distance, out float limit, out Vector2 contact)
    {
        Vector2 end = origin + forward * distance;
        Vector2 across = new(-forward.y, forward.x);
        Vector2 width = across * halfWidth;
        var first = new AbilityCapsule(0, origin - width, origin + width, 0f, null);
        var last = new AbilityCapsule(0, end - width, end + width, 0f, null);
        float padX = Mathf.Abs(width.x), padY = Mathf.Abs(width.y);
        int left = Mathf.CeilToInt(Mathf.Min(origin.x, end.x) - padX) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(origin.x, end.x) + padX);
        int bottom = Mathf.CeilToInt(Mathf.Min(origin.y, end.y) - padY) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(origin.y, end.y) + padY);
        float halfProjection = (Mathf.Abs(forward.x) + Mathf.Abs(forward.y)) * .5f;
        float closest = float.PositiveInfinity;
        contact = end;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (OpenTile(map.GetTile(column, row), scope)) continue;
            Vector2 centre = new(column + .5f, row + .5f);
            if (Vector2.Dot(centre - origin, forward) + halfProjection <= 0f) continue;
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out Vector3 point, out _) ||
                fraction >= closest) continue;

            closest = fraction;
            Vector2 head = origin + forward * (distance * fraction);
            Vector2 face = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f));
            Vector2 offset = face - head;
            contact = Mathf.Abs(Vector2.Dot(offset, forward)) <= .0001f &&
                Mathf.Abs(Vector2.Dot(offset, across)) <= halfWidth
                ? face : new Vector2(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));
        }
        limit = closest <= 1f ? Mathf.Clamp(Vector2.Dot(contact - origin, forward), 0f, distance) : distance;
        return closest <= 1f;
    }

    /// <summary>取中心线上指定距离的地图点。</summary>
    /// <param name="distance">从原始脚点量起的距离。</param>
    private Vector2 At(float distance) => origin + forward * distance;

    /// <summary>按原版整格坐标检查脚下或当前像素投影的位置。</summary>
    /// <param name="point">地图平面位置。</param>
    private bool OpenAt(Vector2 point) => OpenTile(Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

    /// <summary>地缝只进有许可的地面，山体、墙、液体和地图边界会断开。</summary>
    /// <param name="tile">正在检查的原版格。</param>
    private bool OpenTile(WorldTile tile) => OpenTile(tile, order.WorldScope);

    /// <summary>选人和推进共用同样的地面与许可规则。</summary>
    /// <param name="tile">实际脚下或即将通过的地块。</param>
    /// <param name="scope">本次施放的地块许可。</param>
    internal static bool OpenTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && scope?.Allows(AbilityId, tile) != false;

    /// <summary>同世界中止时记录已经实际推进到的位置。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && Map == World.world)
            Report("裂脊中止", At(front), time, forward, kind: EffectEventKind.Interrupted);
    }
}
