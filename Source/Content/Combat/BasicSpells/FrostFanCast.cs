using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原地向前送出一片贴地霜锋，每个触锋的敌人只受一次冰伤。</summary>
/// <param name="order">本次受理的目标、实际倍率和任务许可。</param>
/// <param name="scale">地面扫锋的实际范围倍率。</param>
/// <param name="appearance">晶棱外形的增长倍率与时长。</param>
/// <param name="targets">阵内选用只作用一次时，共同记录已触锋的对象。</param>
internal sealed class FrostFanCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.frost_fan", "Cultiway.BasicSpell.FrostFan", "skill_modifiers/freeze",
        5f, Range, 0f, target => new FrostFanCast(target))
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Pattern = new("#BCE9F7")
        {
            Release = ReleaseAt,
            Power = true,
            Sequential = true,
            AimAtEnemies = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, part, form, selected) => new FrostFanCast(aim, part.Slot.Scale, form, selected),
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>正式瞄准距离，也是霜锋中央推进的最远距离，单位为地块。</summary>
    internal const float Range = 4.6f;

    /// <summary>霜锋起始距离、厚度、展开斜率和外翼的后掠斜率。</summary>
    internal const float StartDepth = .48f, FrontWidth = .29f, Spread = .64f, Rake = .32f;

    /// <summary>实际出手、扫锋结束、人物回正和余屑散尽的世界秒数。</summary>
    internal const float ReleaseAt = .18f, FrontUntil = .53f, PoseUntil = .32f, FinishAt = .97f;

    /// <summary>交给正常防御处理的基础冰伤和足下高度上限。</summary>
    internal const float BaseDamage = 20f;
    private const float GroundHeight = .10f;

    /// <summary>上帧低处敌人的脚下位置及已入队的人物。</summary>
    private Dictionary<long, Vector2> previousFeet = new(), currentFeet = new();
    private readonly HashSet<long> touched = new();

    /// <summary>本次扫锋确认的接触，按实际时间和人物编号交付。</summary>
    private readonly List<(long Target, float At, Vector2 Point)> contacts = new();

    /// <summary>受理时固定的地面起点、出手方向和左右横向。</summary>
    private Vector2 origin, forward, side;
    private bool facingRight;

    /// <summary>人物站姿、画层、敌我关系和原有受击资料。</summary>
    private BodyControlLease stance;
    private FrostFanDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>已经推进的世界时间、出手状态和还未回报的受击数。</summary>
    private float time;
    private bool released;
    private int pending;

    /// <summary>已经送出的霜锋固定在原地表推进，来源离场后仍能收完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>按人物当前的世界脚点检查能否在实地起脚。</summary>
    /// <param name="source">准备施放霜棘的人物。</param>
    internal static bool CanStart(Actor source) =>
        source != null && IsLow(source) && IsLand(TileAt(World.world, source.current_position));

    /// <summary>固定起脚和朝向，短暂稳住整身，并记下敌人的第一帧脚下位置。</summary>
    /// <param name="input">正式受理时的瞄准点和交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        if (!CanStart(Source)) return;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new FrostFanDrawing(Root, origin, forward, side, unchecked((int)Id), AllowsGround, scale,
            appearance, targets));
        CaptureFeet(previousFeet);
        drawing.Draw(0f);
        Report("霜棘收身", origin, 0f, forward, kind: EffectEventKind.Preparing, strength: Range * scale);
    }

    /// <summary>先核对起脚，再按帧间扫锋接触，最后等待余屑和已入队的结算。</summary>
    /// <param name="elapsed">受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || !released &&
            (stance?.IsHeld != true || !CanStart(Source) || !IsLand(TileAt(Map, origin)) ||
             (Source.current_position - origin).sqrMagnitude > .20f * .20f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (time < FrontUntil)
        {
            if (!released && elapsed >= ReleaseAt)
            {
                released = true;
                Report("霜棘出手", origin + forward * (StartDepth * scale), ReleaseAt, forward,
                    kind: EffectEventKind.Released, strength: Range * scale);
            }

            CaptureFeet(currentFeet);
            if (released) Sweep(elapsed);
            (previousFeet, currentFeet) = (currentFeet, previousFeet);
            if (elapsed >= FrontUntil)
                Report("霜锋收断", origin + forward * (Range * scale), FrontUntil, forward, kind: EffectEventKind.Recovering);
        }

        if (time < PoseUntil && elapsed >= PoseUntil) stance.Dispose();
        float finish = drawing.Finish;
        if (time < finish) drawing.Draw(elapsed);
        time = elapsed;
        if (elapsed < finish || pending != 0) return;

        Report("霜屑散尽", origin + forward * (Range * scale), finish, forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>取出这一个时点的实际锋深，供命中和绘制共用。</summary>
    /// <param name="at">施放后的世界秒数。</param>
    internal static float FrontAt(float at) =>
        Mathf.Lerp(StartDepth, Range, Mathf.InverseLerp(ReleaseAt, FrontUntil, at));

    /// <summary>用同一条外缘把指定锋深和左右比例转成地图上的前、横坐标。</summary>
    /// <param name="depth">中央到起脚点的距离。</param>
    /// <param name="lane">从左缘负一到右缘正一的比例。</param>
    internal static Vector2 EdgeAt(float depth, float lane)
    {
        float transverse = depth * (Spread / (1f + Rake * Spread)) * lane;
        return new Vector2(depth - Rake * Mathf.Abs(transverse), transverse);
    }

    /// <summary>保留可能走入霜锋的低处敌人，按实际接触点另外核对地块。</summary>
    /// <param name="feet">这一个世界时刻的人物脚下位置。</param>
    private void CaptureFeet(Dictionary<long, Vector2> feet)
    {
        feet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range * scale + 2f, enemies))
            if (!touched.Contains(actor.id) && targets?.CanAffect(actor.id) != false && IsLow(actor)) feet[actor.id] = actor.current_position;
    }

    /// <summary>截出这帧仍有锋的时间，同时插算人物脚下位置，再按接触顺序结算。</summary>
    /// <param name="elapsed">本帧相对于受理的实际时间。</param>
    private void Sweep(float elapsed)
    {
        float start = Mathf.Max(time, ReleaseAt), end = Mathf.Min(elapsed, FrontUntil);
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        float near = FrontAt(start), far = FrontAt(end);
        contacts.Clear();
        foreach (var foot in currentFeet)
        {
            if (!previousFeet.TryGetValue(foot.Key, out Vector2 previous))
            {
                if (end < elapsed) continue;
                Vector2 local = Local(foot.Value);
                if ((Overlap(local, local, far, far, -1, out _, out _) ||
                     Overlap(local, local, far, far, 1, out _, out _)) && AllowsGround(foot.Value))
                    contacts.Add((foot.Key, end, foot.Value));
                continue;
            }

            float earliest = float.PositiveInfinity;
            Vector2 first = Vector2.Lerp(previous, foot.Value, from), last = Vector2.Lerp(previous, foot.Value, until);
            Vector2 localFirst = Local(first), localLast = Local(last);
            for (int wing = -1; wing <= 1; wing += 2)
                if (Overlap(localFirst, localLast, near, far, wing, out float enter, out float leave))
                    earliest = Mathf.Min(earliest, FirstAllowed(first, last, enter, leave));
            if (!float.IsPositiveInfinity(earliest))
                contacts.Add((foot.Key, Mathf.Lerp(start, end, earliest), Vector2.Lerp(first, last, earliest)));
        }

        contacts.Sort(static (left, right) => left.At == right.At
            ? left.Target.CompareTo(right.Target) : left.At.CompareTo(right.At));
        foreach (var contact in contacts) Strike(contact);
    }

    /// <summary>把世界点投到固定的朝向和横向。</summary>
    /// <param name="point">人物脚下的世界位置。</param>
    private Vector2 Local(Vector2 point) =>
        new Vector2(Vector2.Dot(point - origin, forward), Vector2.Dot(point - origin, side)) / scale;

    /// <summary>将同一帧的人物路径夹进半片霜锋：先夹左右边，再夹同时移动的锋尖和锋尾。</summary>
    /// <param name="first">这段起点的前、横坐标。</param>
    /// <param name="last">这段终点的前、横坐标。</param>
    /// <param name="near">起点时刻的霜锋深度。</param>
    /// <param name="far">终点时刻的霜锋深度。</param>
    /// <param name="wing">当前半翼的横向符号。</param>
    /// <param name="enter">最早进入该半翼的时间比例。</param>
    /// <param name="leave">最晚离开该半翼的时间比例。</param>
    internal static bool Overlap(Vector2 first, Vector2 last, float near, float far, int wing,
        out float enter, out float leave)
    {
        enter = 0f;
        leave = 1f;
        float firstSide = first.y * wing, lastSide = last.y * wing;
        float firstDepth = first.x + Rake * firstSide, lastDepth = last.x + Rake * lastSide;
        return Clip(firstSide, lastSide, ref enter, ref leave) &&
            Clip(Spread * first.x - firstSide, Spread * last.x - lastSide, ref enter, ref leave) &&
            Clip(near - firstDepth, far - lastDepth, ref enter, ref leave) &&
            Clip(firstDepth - near + FrontWidth, lastDepth - far + FrontWidth, ref enter, ref leave);
    }

    /// <summary>仅保留线性边界的内侧，边上的零值也属于边界。</summary>
    /// <param name="first">段首距边界的有符号值。</param>
    /// <param name="last">段尾距边界的有符号值。</param>
    /// <param name="enter">已经求得的最早进入比例。</param>
    /// <param name="leave">已经求得的最晚离开比例。</param>
    private static bool Clip(float first, float last, ref float enter, ref float leave)
    {
        if (first < 0f)
        {
            if (last < 0f) return false;
            enter = Mathf.Max(enter, first / (first - last));
        }
        else if (last < 0f) leave = Mathf.Min(leave, first / (first - last));
        return enter <= leave;
    }

    /// <summary>接触段跨过禁用地块时，只取仍在锋内且脚下许可的最早位置。</summary>
    /// <param name="first">本段人物脚下的起点。</param>
    /// <param name="last">本段人物脚下的终点。</param>
    /// <param name="enter">进入锋内的比例。</param>
    /// <param name="leave">离开锋内的比例。</param>
    private float FirstAllowed(Vector2 first, Vector2 last, float enter, float leave)
        => FirstAllowed(first, last, enter, leave, AllowsGround);

    internal static float FirstAllowed(Vector2 first, Vector2 last, float enter, float leave, Func<Vector2, bool> allowed)
    {
        Vector2 start = Vector2.Lerp(first, last, enter);
        if (allowed(start)) return enter;

        Vector2 end = Vector2.Lerp(first, last, leave);
        float earliest = float.PositiveInfinity;
        for (int row = Mathf.FloorToInt(Mathf.Min(start.y, end.y)); row <= Mathf.FloorToInt(Mathf.Max(start.y, end.y)); row++)
        for (int col = Mathf.FloorToInt(Mathf.Min(start.x, end.x)); col <= Mathf.FloorToInt(Mathf.Max(start.x, end.x)); col++)
        {
            float inside = enter, outside = leave;
            if (!Clip(first.x - col, last.x - col, ref inside, ref outside) ||
                !Clip(col + 1f - first.x, col + 1f - last.x, ref inside, ref outside) ||
                !Clip(first.y - row, last.y - row, ref inside, ref outside) ||
                !Clip(row + 1f - first.y, row + 1f - last.y, ref inside, ref outside)) continue;

            float sample = Mathf.Min(inside + .0001f, outside);
            if (sample < earliest && allowed(Vector2.Lerp(first, last, sample))) earliest = sample;
        }
        return earliest;
    }

    /// <summary>确认接触后只入队一次，受击事件分别如实记录扣血和护盾。</summary>
    /// <param name="contact">本次实际触锋的人物、时点和脚下位置。</param>
    private void Strike((long Target, float At, Vector2 Point) contact)
    {
        Vector3 point = contact.Point;
        if (!CombatDamageEffects.QueueContact(damage, contact.Target, point, 1f, result =>
            {
                pending--;
                if (Map != World.world || result.SettledCount == 0) return;
                bool shielded = result.HealthLost == 0 && result.ShieldAbsorbed > 0f;
                Report("霜棘结算", contact.Point, contact.At, forward, contact.Target, result.HealthLost,
                    result.ShieldAbsorbed, shielded ? EffectEventKind.Clash : EffectEventKind.Damage,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, contact.Point, forward, contact.Target, result.HealthLost);
            })) return;

        pending++;
        touched.Add(contact.Target);
        targets?.Mark(contact.Target);
        drawing.MarkContact(point, contact.At);
        Report("霜锋触敌", contact.Point, contact.At, forward, contact.Target, kind: EffectEventKind.Contact);
    }

    /// <summary>地面薄锋和接触只覆盖获准的实地。</summary>
    /// <param name="point">要检查的世界平面坐标。</param>
    private bool AllowsGround(Vector2 point)
    {
        WorldTile tile = TileAt(Map, point);
        return IsLand(tile) && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>按原版地块坐标读取实际脚下。</summary>
    /// <param name="map">需要查找的世界。</param>
    /// <param name="point">世界平面坐标。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>排除水面、岩壁及阻挡地块。</summary>
    /// <param name="tile">要判断的地块。</param>
    internal static bool IsLand(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false };

    /// <summary>只有贴着地面的人物才会起脚或被霜锋碰到。</summary>
    /// <param name="actor">施术者或可能被扫到的敌人。</param>
    internal static bool IsLow(Actor actor) => actor.position_height <= GroundHeight &&
        !actor.isInAir() && !actor.under_forces && !actor.isAffectedByLiquid();

    /// <summary>用原版整身表现短收、压脚出力和回正。</summary>
    /// <param name="actor">此刻正在作画的人物。</param>
    /// <param name="renderer">这个人物的原版贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null || time >= PoseUntil)
            return false;
        return PaintCaster(renderer, forward, time, facingRight);
    }

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float time, bool facingRight)
    {
        if (renderer.sprite == null || time >= PoseUntil) return false;
        float load = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float press = Mathf.InverseLerp(ReleaseAt - .055f, ReleaseAt, time) *
            (1f - Mathf.InverseLerp(ReleaseAt + .035f, PoseUntil, time));
        float bodyScale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.17f * press - .10f * load)) - Vector3.forward * (.08f * load + .10f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * bodyScale * .65f,
            renderer.transform.position, bodyScale, null, Vector2.zero, flipX: facingRight);
        return true;
    }

    /// <summary>同世界提前退出时记录最后确认的锋位，共用生命周期回收画层和站姿。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("霜棘中断", released ? origin + forward * (FrontAt(time) * scale) : origin, time, forward,
                kind: EffectEventKind.Interrupted);
    }
}
