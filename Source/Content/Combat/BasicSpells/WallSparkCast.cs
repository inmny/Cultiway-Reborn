using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选的原版铁墙送一次雷头，从实际接触面朝来路短闪一次。</summary>
/// <param name="order">正式点选、攻击归属及世界范围。</param>
/// <param name="tile">受理时核对过的原版墙格。</param>
/// <param name="start">受理时的身前发射点。</param>
/// <param name="aim">通向墙格中心的路线终点。</param>
/// <param name="appearance">雷头与墙闪的巨相外观。</param>
internal sealed class WallSparkCast(ActiveAbilityTarget order, WorldTile tile, Vector3 start, Vector3 aim,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WallSpark", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#92caff")
        {
            Release = ReleaseAt, DistinctTiles = true, Power = true,
            VisualScale = true, VisualGrowth = true,
            Create = (input, target, _, look, _) => CreateWithAppearance(input, target, look),
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
        },
    };

    /// <summary>基础法术编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.wall_spark";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>雷头的尺寸和速度、出手时点，以及墙面余光的寿命。</summary>
    private const float HeadRadius = .08f, Speed = 15f, ReleaseAt = .09f, Fade = .32f;

    /// <summary>墙外短闪的距离、半张角和正式减伤前的雷伤。</summary>
    private const float Reach = 1.35f, HalfAngle = 46f, BaseDamage = 8f;

    /// <summary>墙外探测从表面向外错开一点，起点不算撞在墙内。</summary>
    private const float Outside = .008f;

    /// <summary>原先点选的墙、发射点及前往格心的路线。</summary>
    private readonly WorldTile selected = tile;
    private Vector3 launch = start, end = aim, head;
    private Vector2 forward;

    /// <summary>本次的敌我归属与一次普通雷伤资料。</summary>
    private Kingdom kingdom;
    private long sourceId;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>当前世界时点、停下的时点和实际出手状态。</summary>
    private float time, stoppedAt = -1f;
    private bool released, waitingForDamage;

    /// <summary>停点及墙外短闪的三支实际可达端点。</summary>
    private WallSparkContact.Stop stop;
    private Vector3 middle, left, right;
    private bool discharged;

    /// <summary>本次用来画雷头和余光的像素画层。</summary>
    private WallSparkDrawing drawing;

    /// <summary>离手后沿已锁定的路线自行收束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>给正式受理使用，提前拒绝空地、错误材质及挡路的点选。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">地图点选和本次世界范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, target, target.AttackKingdom ?? source?.kingdom, out _, out _, out _);

    /// <summary>支付落定前再次检查本次实际归属和点选。</summary>
    /// <param name="input">共用施放入口提供的资料。</param>
    /// <param name="target">实际点选和本次世界范围。</param>
    internal static WallSparkCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CreateWithAppearance(input, target, default);

    /// <summary>普通击铜与巨相使用同一次有效墙面和发射路线检查。</summary>
    /// <param name="input">共用施放入口提供的资料。</param>
    /// <param name="target">实际点选和本次世界范围。</param>
    /// <param name="look">选中的外观大小与增长时间。</param>
    private static WallSparkCast CreateWithAppearance(PixelWorldCastInput input, ActiveAbilityTarget target,
        SpellAppearance look) =>
        TryAim(input.Source, target, input.Opponents ?? target.AttackKingdom ?? input.Source?.kingdom,
            out WorldTile tile, out Vector3 start, out Vector3 aim) ? new WallSparkCast(target, tile, start, aim, look) : null;

    /// <summary>把点选落到实际铁墙格，确认它是从脚点出发的首个挡面。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">本次地图点选。</param>
    /// <param name="kingdom">实际攻击阵营。</param>
    /// <param name="tile">点选到的原版格。</param>
    /// <param name="start">人物身前有余地的发射点。</param>
    /// <param name="aim">通向墙格中心的路线终点。</param>
    private static bool TryAim(Actor source, in ActiveAbilityTarget target, Kingdom kingdom,
        out WorldTile tile, out Vector3 start, out Vector3 aim)
    {
        tile = null;
        start = aim = default;
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || !WallSparkContact.IsGrounded(map, source)) return false;

        Vector2 foot = source.current_position;
        if (!(((Vector2)target.Position - foot).sqrMagnitude <= Range * Range)) return false;
        tile = WallSparkContact.TileAt(map, target.Position);
        if (!WallSparkContact.IsIron(tile) || target.WorldScope?.Allows(AbilityId, tile) == false) return false;

        Vector2 centre = new(tile.pos.x + .5f, tile.pos.y + .5f);
        float distance = Vector2.Distance(foot, centre);
        if (distance > Range) return false;
        float lift = Mathf.Clamp(SpatialActorPose.Height(source) * .42f, .28f, .57f);
        Vector3 origin = new(foot.x, foot.y, lift);
        aim = new Vector3(centre.x, centre.y, lift);
        var first = WallSparkContact.First(map, origin, aim, HeadRadius, tile, target.WorldScope, kingdom, source.id);
        if (first.Tile != tile || first.Fraction <= 0f) return false;
        start = Vector3.MoveTowards(origin, aim, Mathf.Min(.32f, distance * first.Fraction * .45f));
        return true;
    }

    /// <summary>锁定点选格，先在人物身前收出一拍亮芯。</summary>
    /// <param name="input">本次正式施放的归属和位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        sourceId = Source.id;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new WallSparkDrawing(Root, unchecked((int)Id), appearance));
        head = launch;
        forward = ((Vector2)(end - launch)).normalized;
        Note("击铜起势", launch, 0f, forward, EffectEventKind.Preparing, selected.tile_id);
        drawing.Gather(launch, forward, 0f);
    }

    /// <summary>先推进雷头并确认首个挡面，结算后只推进像素余光。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f) AdvanceHead(elapsed);
        time = elapsed;
        if (stoppedAt < 0f) return;

        float age = elapsed - stoppedAt;
        float fade = discharged && appearance.Target > 1f ? 1.05f : Fade;
        if (age < fade)
            drawing.Finish(launch, head, stop.Point, forward, stop.Away, discharged, middle, left, right, age / fade, elapsed);
        else if (!waitingForDamage)
        {
            Note("击铜散尽", stop.Point, elapsed, forward, EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>确认原墙仍在，从本帧前态扫至实际下一位置，先撞到别处时立刻收住。</summary>
    /// <param name="elapsed">当前帧的世界时点。</param>
    private void AdvanceHead(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || !WallSparkContact.IsIron(selected))
        {
            StopEmpty(head, elapsed, "击铜空收", selected.tile_id);
            return;
        }

        if (!released)
        {
            if (elapsed < ReleaseAt)
            {
                drawing.Gather(launch, forward, elapsed / ReleaseAt);
                return;
            }
            if (!TryAim(Source, order, kingdom, out _, out launch, out end))
            {
                StopEmpty(head, elapsed, "击铜出手受阻", selected.tile_id);
                return;
            }
            released = true;
            head = launch;
            forward = ((Vector2)(end - launch)).normalized;
            Note("击铜出手", launch, ReleaseAt, forward, EffectEventKind.Released, selected.tile_id);
        }

        float until = Mathf.Min(elapsed, ReleaseAt + Vector3.Distance(launch, end) / Speed);
        Vector3 next = Vector3.MoveTowards(launch, end, Speed * (until - ReleaseAt));
        var obstacle = First(head, next, HeadRadius);
        if (obstacle.Fraction <= 1f)
        {
            float at = Mathf.Lerp(Mathf.Max(ReleaseAt, time), until, obstacle.Fraction);
            head = Vector3.Lerp(head, next, obstacle.Fraction);
            stoppedAt = elapsed;
            stop = obstacle;
            if (obstacle.Tile == selected && order.WorldScope?.Allows(AbilityId, selected) != false)
                Discharge(at);
            else
                Note("击铜挡住空收", stop.Point, at, forward, EffectEventKind.Clash, obstacle.Tile?.tile_id ?? 0);
        }
        else if (next == end)
            StopEmpty(next, elapsed, "击铜空收", selected.tile_id);
        else
        {
            head = next;
            drawing.Travel(launch, head + (Vector3)(forward * HeadRadius), forward, elapsed - ReleaseAt);
        }
    }

    /// <summary>沿实际墙面外侧挑最近的一名接地敌人，并把同一扇区交给画层。</summary>
    /// <param name="at">雷头接触到实际墙面的施放时点。</param>
    private void Discharge(float at)
    {
        discharged = true;
        Note("击铜触铁墙", stop.Point, at, forward, EffectEventKind.Contact, selected.tile_id);
        Note("击铜墙面出力", stop.Point, at, stop.Away, EffectEventKind.WorldResult, selected.tile_id);

        Vector2 face = stop.Point, away = stop.Away, side = new(-away.y, away.x);
        Vector2 outside = face + away * Outside;
        // 接续从墙外一侧起手，城区术会检查这处地面能否施放。
        ReportResult(SpellResultKind.GroundContact, outside, away, selected.tile_id, height: stop.Point.z);
        float minDot = Mathf.Cos(HalfAngle * Mathf.Deg2Rad);
        float nearest = float.PositiveInfinity;
        Actor victim = null;
        foreach (Actor actor in CombatTargeting.EnemiesAround(face, Reach, enemies))
        {
            Vector2 offset = actor.current_position - face;
            float distance = offset.sqrMagnitude;
            if (Vector2.Dot(offset, away) <= Outside || Vector2.Dot(offset.normalized, away) < minDot ||
                distance > nearest || distance == nearest && actor.id >= victim.id ||
                !WallSparkContact.IsGrounded(Map, actor) ||
                order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(Map, actor.current_position)) == false ||
                First(outside, actor.current_position, 0f).Fraction <= 1f) continue;

            nearest = distance;
            victim = actor;
        }

        middle = victim == null ? Branch(outside, away, Reach * .88f) : (Vector3)victim.current_position;
        left = Branch(outside, away + side * .83f, Reach * .77f);
        right = Branch(outside, away - side * .72f, Reach * .58f);
        if (victim != null) Strike(victim, middle, at);
    }

    /// <summary>把墙外的一支短闪收在本侧第一处障碍。</summary>
    /// <param name="from">刚离开墙面的起点。</param>
    /// <param name="axis">分支方向。</param>
    /// <param name="reach">该支最多延伸的距离。</param>
    private Vector3 Branch(Vector2 from, Vector2 axis, float reach)
    {
        Vector2 endPoint = (Vector2)stop.Point + axis.normalized * reach;
        var block = First(from, endPoint, 0f);
        return block.Fraction <= 1f ? block.Point : (Vector3)endPoint;
    }

    /// <summary>提交唯一一次接触伤害，实录只使用标准受击回执。</summary>
    /// <param name="victim">墙外实际选中的接地敌人。</param>
    /// <param name="point">短雷触到的敌人脚点。</param>
    /// <param name="at">本次墙面出力的时点。</param>
    private void Strike(Actor victim, Vector3 point, float at)
    {
        long target = victim.id;
        Note("击铜触敌", point, at, stop.Away, EffectEventKind.Contact, target);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            if (!waitingForDamage || Map != World.world) return;
            waitingForDamage = false;
            bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
            if (hurt) ReportResult(SpellResultKind.Damage, point, stop.Away, target, result.HealthLost, height: point.z);
            Report(hurt ? "击铜雷伤" : shielded ? "击铜护盾吸收" : "击铜触而未伤", point, at, stop.Away,
                target, result.HealthLost, result.ShieldAbsorbed,
                hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult);
        });
    }

    /// <summary>选点失效时停在已经到过的位置，只淡出当前雷头。</summary>
    /// <param name="point">真实停止位置。</param>
    /// <param name="at">本次施放的世界时点。</param>
    /// <param name="phase">记录中的结束原因。</param>
    /// <param name="tile">原先选中的格子编号。</param>
    private void StopEmpty(Vector3 point, float at, string phase, long tile)
    {
        stoppedAt = at;
        stop = new WallSparkContact.Stop(0f, point, -forward, null);
        Note(phase, point, at, forward, EffectEventKind.Interrupted, tile);
    }

    /// <summary>共用雷头前送及墙外短闪的挡面查询。</summary>
    /// <param name="from">本段起点。</param>
    /// <param name="to">本段终点。</param>
    /// <param name="radius">查询的半径。</param>
    private WallSparkContact.Stop First(Vector3 from, Vector3 to, float radius) =>
        WallSparkContact.First(Map, from, to, radius, selected, order.WorldScope, kingdom, sourceId);

    /// <summary>用原版整身贴图轻收、前倾和回正，脚位仍由原版决定。</summary>
    /// <param name="actor">当前原版人物。</param>
    /// <param name="renderer">当前人物的原版整身。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || time >= .27f || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, ReleaseAt, time) * (1f - Mathf.InverseLerp(ReleaseAt, .14f, time));
        float drive = Mathf.InverseLerp(.065f, .13f, time) * (1f - Mathf.InverseLerp(.13f, .27f, time));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.18f * drive - .1f * pull),
            renderer.sprite.bounds.size.y * scale * .58f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : Source.flip);
        return true;
    }

    /// <summary>退出时放下回执，画层由共同入口回收。</summary>
    protected override void OnCancel() => waitingForDamage = false;

    /// <summary>保留接触点的平面坐标和实际离地高度。</summary>
    /// <param name="phase">游戏内事件名称。</param>
    /// <param name="point">实际位置。</param>
    /// <param name="at">本次施放经过的世界秒数。</param>
    /// <param name="direction">真实出手或墙外方向。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="target">实际点选格或接触人物编号。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z);
}
