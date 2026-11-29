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

/// <summary>把掌前的一块冰面压碎，一次扫过身前低处的敌人。</summary>
/// <param name="order">正式受理给出的倍率、瞄准对象和世界许可。</param>
/// <param name="spread">横向铺开的倍率，宽锋牺牲纵向行程。</param>
/// <param name="appearance">巨相放大和展开节奏。</param>
internal sealed class ShatterFrostCast(ActiveAbilityTarget order, float spread = 1f, SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShatterFrost", "skill_modifiers/freeze",
        Cost, Range, 0f, Create)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Pattern = new("#bcecff")
        {
            Release = BreakAt,
            Power = true,
            Sequential = true,
            Scale = true,
            Results = [SpellResultKind.Damage],
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, target, part, form, _) => Create(input, target, part.Slot.Scale, form),
        },
    };

    /// <summary>基础法术登记编号、灵力费用及瞄准距离。</summary>
    internal const string AbilityId = "basic.shatter_frost";
    internal const float Cost = 5f, Range = 2.30f;

    /// <summary>冰面成形、开裂、压碎和碎面走完的世界秒数，行进从实际压碎时点起算。</summary>
    internal const float FormAt = .12f, CrackAt = .19f, BreakAt = .25f, FrontFor = .14f;

    /// <summary>压碎后归还站姿及结束绘制的世界秒数。</summary>
    private const float RecoverAfter = .19f, FinishAfter = .42f;

    /// <summary>冰伤基础值及起手时允许的最高脚点。</summary>
    private const float BaseDamage = 18f, StandHeight = .10f;

    /// <summary>碎面前后深度、后掠和两侧张开幅度，位置以起脚点为准。</summary>
    private const float FirstDepth = .84f, LastDepth = 2.28f, Thickness = .38f,
        Rake = .23f, SideBase = .22f, SideSlope = .40f;

    /// <summary>横铺越宽，向前展开的距离越短。</summary>
    private readonly float reach = 1f / Mathf.Sqrt(spread);

    /// <summary>普通碎面按原时点结束，巨相还要等最后的冰脊倒尽。</summary>
    private readonly float finishAfter = appearance.Target > 1f ? ShatterFrostGrandDrawing.FinishAfter : FinishAfter;

    /// <summary>本次固定的脚下位置、朝向、横向以及实际掌位。</summary>
    private Vector2 origin, forward, side;
    private Vector3 hand;
    private bool facingRight;

    /// <summary>原版站姿、像素画层、共同选敌与伤害入口。</summary>
    private BodyControlLease stance;
    private ShatterFrostDrawing drawing;
    /// <summary>从比原锋更远处翻立的巨相余冰。</summary>
    private ShatterFrostGrandDrawing grandDrawing;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>相邻世界帧的人物脚点、已经入队的人物及本帧经过的接触。</summary>
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();
    private readonly HashSet<long> touched = new();
    private readonly List<(long Target, float At, Vector3 Point)> contacts = new();

    /// <summary>实际时钟、尚在等待的伤害回执及回收状态。</summary>
    private float time, brokenAt = -1f;
    private int pending;
    private bool stopped;

    /// <summary>已经压出的冰屑从原来的脚点继续完成一次扫过。</summary>
    protected override bool SurvivesSource => brokenAt >= 0f;

    /// <summary>共用受理可在正式支付之前拒绝离地或不获许可的起手。</summary>
    /// <param name="input">实际来源、选点及阵营。</param>
    /// <param name="target">本次施放的倍率与地图许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default);

    /// <summary>用相同的起手许可创建原术或宽锋。</summary>
    /// <param name="input">实际来源、选点及阵营。</param>
    /// <param name="target">本次施放的倍率与地图许可。</param>
    /// <param name="spread">横向铺开的倍率。</param>
    /// <param name="appearance">巨相放大和展开节奏。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float spread,
        SpellAppearance appearance)
    {
        Actor actor = input.Source;
        return CanStart(actor) && target.WorldScope?.IsValid() != false &&
            target.WorldScope?.Allows(AbilityId, TileAt(World.world, actor.current_position)) != false
            ? new ShatterFrostCast(target, spread, appearance) : null;
    }

    /// <summary>起手需要站在原版实地上，沿用实际离地、受力和涉水状态。</summary>
    /// <param name="actor">准备起手的人物。</param>
    internal static bool CanStart(Actor actor) =>
        actor != null && actor.position_height <= StandHeight && !actor.isInAir() && !actor.under_forces &&
        !actor.isAffectedByLiquid() && IsLand(TileAt(World.world, actor.current_position));

    /// <summary>锁住起脚位置与方向，用原版身体挂点取得掌高。</summary>
    /// <param name="input">实际受理的方向和敌对阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        if (Source.asset.can_flip) Source.setFlip(facingRight);
        hand = SpatialActorPose.Hand(Source, forward, .60f);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new ShatterFrostDrawing(Root, origin, forward, side, hand, unchecked((int)Id), AllowsGround,
            reach, spread));
        if (appearance.Target > 1f)
            grandDrawing = Own(new ShatterFrostGrandDrawing(Root, origin, forward, reach, spread, AllowsGround, appearance));
        drawing.Draw(0f, -1f);
        Report("碎霜聚冰", hand, 0f, forward, kind: EffectEventKind.Preparing, height: hand.z);
    }

    /// <summary>先聚冰和开裂，再推进唯一有伤害的碎面，最后归还身体并收掉余屑。</summary>
    /// <param name="elapsed">受理以来实际经过的世界时间。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || brokenAt < 0f &&
            (stance?.IsHeld != true || !CanStart(Source) || !AllowsGround(origin) ||
             (Source.current_position - origin).sqrMagnitude > .20f * .20f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (brokenAt < 0f)
        {
            if (time < FormAt && elapsed >= FormAt)
                Report("碎霜冰面成形", hand, elapsed, forward, height: hand.z);
            if (time < CrackAt && elapsed >= CrackAt)
                Report("碎霜冰面开裂", hand, elapsed, forward, height: hand.z);
            if (elapsed >= BreakAt)
            {
                brokenAt = elapsed;
                Report("碎霜压碎", hand, brokenAt, forward, kind: EffectEventKind.Released, height: hand.z);
            }
        }

        float age = brokenAt < 0f ? -1f : elapsed - brokenAt;
        if (brokenAt >= 0f && time < brokenAt + FrontFor)
        {
            Sweep(Mathf.Max(time, brokenAt), elapsed);
            if (elapsed >= brokenAt + FrontFor)
            {
                Vector2 tip = origin + forward * (LastDepth * reach);
                Report("碎霜碎面收断", tip, brokenAt + FrontFor, forward, kind: EffectEventKind.Recovering);
                if (touched.Count == 0) Report("碎霜落空", tip, brokenAt + FrontFor, forward);
            }
        }
        if (brokenAt >= 0f && time < brokenAt + RecoverAfter && elapsed >= brokenAt + RecoverAfter)
        {
            stance.Dispose();
            Report("碎霜回正", origin, elapsed, forward, kind: EffectEventKind.Recovering);
        }
        if (age < FinishAfter || time < brokenAt + FinishAfter) drawing.Draw(elapsed, age);
        grandDrawing?.Draw(elapsed, age);
        time = elapsed;
        if (age < finishAfter || pending != 0) return;

        Report("碎霜散尽", origin + forward * (LastDepth * reach), elapsed, forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>同一片碎面的前沿深度，画面与碰撞共用。</summary>
    /// <param name="progress">实际压碎到锋面收断之间的比例。</param>
    private static float Depth(float progress) => Mathf.Lerp(FirstDepth, LastDepth, progress);

    /// <summary>碎面上边沿的离地高度，碎冰向前下压时逐渐降低。</summary>
    /// <param name="progress">碎面的行进比例。</param>
    internal static float Top(float progress) => Mathf.Lerp(.23f, .09f, progress);

    /// <summary>定位碎面里的一点。横向两翼后掠，前后边带有实际厚度。</summary>
    /// <param name="progress">碎面的行进比例。</param>
    /// <param name="lane">从左侧负一到右侧正一。</param>
    /// <param name="row">从后沿零到前沿一。</param>
    internal static Vector2 FacePoint(float progress, float lane, float row)
    {
        float tip = Depth(progress), back = tip - Thickness;
        float frontSide = lane * (SideBase + SideSlope * tip) / (1f + SideSlope * Rake);
        return new Vector2(Mathf.Lerp(back, tip - Rake * Mathf.Abs(frontSide), row),
            Mathf.Lerp(lane * (SideBase + SideSlope * back), frontSide, row));
    }

    /// <summary>先采集真实脚点，再求本帧与移动碎面最早的接触。</summary>
    /// <param name="start">本帧仍有碎面的起始时点。</param>
    /// <param name="elapsed">本帧的实际时点，可能晚于碎面结束。</param>
    private void Sweep(float start, float elapsed)
    {
        float end = Mathf.Min(elapsed, brokenAt + FrontFor);
        float from = Mathf.InverseLerp(brokenAt, brokenAt + FrontFor, start);
        float until = Mathf.InverseLerp(brokenAt, brokenAt + FrontFor, end);
        currentFeet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range + 2f, enemies))
        {
            if (!touched.Contains(actor.id) && !actor.isInAir() && !actor.isAffectedByLiquid())
                currentFeet[actor.id] = SpatialActorPose.Foot(actor);
        }

        contacts.Clear();
        foreach (var foot in currentFeet)
        {
            Vector3 first, last;
            bool observedBefore = previousFeet.TryGetValue(foot.Key, out Vector3 previous);
            if (observedBefore)
            {
                first = Vector3.Lerp(previous, foot.Value, Mathf.InverseLerp(time, elapsed, start));
                last = Vector3.Lerp(previous, foot.Value, Mathf.InverseLerp(time, elapsed, end));
            }
            else
            {
                if (elapsed > end) continue;
                first = last = foot.Value;
            }

            if (!Overlap(Local(first), Local(last), observedBefore ? from : until, until,
                    out float enter, out float leave)) continue;
            if (!FindGround(first, last, ref enter, leave, out Vector3 point)) continue;
            contacts.Add((foot.Key, observedBefore ? Mathf.Lerp(start, end, enter) : end, point));
        }
        (previousFeet, currentFeet) = (currentFeet, previousFeet);

        contacts.Sort(static (left, right) => left.At == right.At
            ? left.Target.CompareTo(right.Target) : left.At.CompareTo(right.At));
        foreach (var contact in contacts) Strike(contact, elapsed);
    }

    /// <summary>地图脚点换成沿朝向、横向和离地高度的坐标。</summary>
    /// <param name="foot">原版人物脚点。</param>
    private Vector3 Local(Vector3 foot)
    {
        Vector2 offset = (Vector2)foot - origin;
        return new Vector3(Vector2.Dot(offset, forward) / reach, Vector2.Dot(offset, side) / spread, foot.z);
    }

    /// <summary>夹出脚点同时位于碎面前后、左右和高度之内的时间段。</summary>
    /// <param name="first">帧间起点的局部脚点。</param><param name="last">帧间终点的局部脚点。</param>
    /// <param name="from">起点时碎面的推进比例。</param><param name="until">终点时碎面的推进比例。</param>
    /// <param name="enter">首次进入的帧间比例。</param><param name="leave">最后离开的帧间比例。</param>
    private static bool Overlap(Vector3 first, Vector3 last, float from, float until, out float enter, out float leave)
    {
        enter = 0f;
        leave = 1f;
        float near = Depth(from), far = Depth(until);
        if (!Clip(first.x - near + Thickness, last.x - far + Thickness, ref enter, ref leave) ||
            !Clip(Top(from) - first.z, Top(until) - last.z, ref enter, ref leave)) return false;

        for (int wing = -1; wing <= 1; wing += 2)
        {
            float firstSide = wing * first.y, lastSide = wing * last.y;
            if (!Clip(SideBase + SideSlope * first.x - firstSide, SideBase + SideSlope * last.x - lastSide,
                    ref enter, ref leave) ||
                !Clip(near - first.x - Rake * firstSide, far - last.x - Rake * lastSide,
                    ref enter, ref leave)) return false;
        }
        return true;
    }

    /// <summary>只保留移动线段在边界内侧的时间。</summary>
    /// <param name="first">段首在该边界内的距离。</param><param name="last">段末在该边界内的距离。</param>
    /// <param name="enter">已保留的起始比例。</param><param name="leave">已保留的末尾比例。</param>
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

    /// <summary>检查接触实际经过的地块。越过格线时取锋内第一个许可脚点。</summary>
    /// <param name="first">帧间脚下起点。</param><param name="last">帧间脚下终点。</param>
    /// <param name="enter">最早接触比例，会更新到许可脚点。</param>
    /// <param name="leave">最后仍在碎面内的比例。</param><param name="point">许可的世界脚点。</param>
    private bool FindGround(Vector3 first, Vector3 last, ref float enter, float leave, out Vector3 point)
    {
        point = Vector3.Lerp(first, last, enter);
        if (AllowsGround(point)) return true;
        Vector3 end = Vector3.Lerp(first, last, leave);
        float earliest = float.PositiveInfinity;
        for (int row = Mathf.FloorToInt(Mathf.Min(point.y, end.y)); row <= Mathf.FloorToInt(Mathf.Max(point.y, end.y)); row++)
        for (int column = Mathf.FloorToInt(Mathf.Min(point.x, end.x)); column <= Mathf.FloorToInt(Mathf.Max(point.x, end.x)); column++)
        {
            float inside = enter, outside = leave;
            if (!Clip(first.x - column, last.x - column, ref inside, ref outside) ||
                !Clip(column + 1f - first.x, column + 1f - last.x, ref inside, ref outside) ||
                !Clip(first.y - row, last.y - row, ref inside, ref outside) ||
                !Clip(row + 1f - first.y, row + 1f - last.y, ref inside, ref outside)) continue;
            float sample = Mathf.Min(inside + .0001f, outside);
            if (sample < earliest && AllowsGround(Vector3.Lerp(first, last, sample))) earliest = sample;
        }
        if (float.IsPositiveInfinity(earliest)) return false;
        enter = earliest;
        point = Vector3.Lerp(first, last, enter);
        return true;
    }

    /// <summary>确认一次碎面接触，将普通冰伤送往正式受击队列。</summary>
    /// <param name="contact">实际碰到的人物、脚点和时点。</param>
    /// <param name="observedAt">取得此接触的实际帧时点。</param>
    private void Strike((long Target, float At, Vector3 Point) contact, float observedAt)
    {
        Vector3 point = contact.Point;
        if (!CombatDamageEffects.QueueContact(damage, contact.Target, point, 1f, result =>
        {
            pending--;
            if (stopped || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
            {
                Report("碎霜受伤", point, contact.At, forward, contact.Target, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: point.z);
                ReportResult(SpellResultKind.Damage, point, forward, contact.Target, result.HealthLost, height: point.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("碎霜护盾吸收", point, contact.At, forward, contact.Target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
        })) return;

        pending++;
        touched.Add(contact.Target);
        drawing.MarkContact(point, observedAt);
        Report("碎霜碎面触敌", point, contact.At, forward, contact.Target, kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>画出的地面接触与伤害共用实际地块和任务边界。</summary>
    /// <param name="point">地图上的接触位置。</param>
    private bool AllowsGround(Vector2 point)
    {
        WorldTile tile = TileAt(Map, point);
        return IsLand(tile) && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>从原版地图读取实际坐标下的地块。</summary>
    /// <param name="map">本次所在世界。</param><param name="point">地图平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>要求脚下为可接触的实地。</summary>
    /// <param name="tile">实际脚下的地块。</param>
    private static bool IsLand(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, block: false, wall: false } && tile.top_type?.wall != true;

    /// <summary>用原版整身贴图表现收身、向前下压和回正。</summary>
    /// <param name="actor">正在绘制的原版人物。</param><param name="renderer">人物的完整贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        float windup = Mathf.InverseLerp(0f, BreakAt, time);
        float load = brokenAt < 0f ? Mathf.Sin(windup * Mathf.PI * .7f) : 0f;
        float press = brokenAt < 0f ? Mathf.InverseLerp(.83f, 1f, windup) * .70f :
            1f - Mathf.SmoothStep(0f, 1f, (time - brokenAt) / RecoverAfter);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.19f * press - .11f * load)) -
            Vector3.forward * (.05f * load + .13f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }

    /// <summary>离场后停止记录回执，由共用流程归还站姿和画层。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("碎霜中断", brokenAt < 0f ? origin : origin + forward * (Depth((time - brokenAt) / FrontFor) * reach),
                time, forward, kind: EffectEventKind.Interrupted);
    }
}
