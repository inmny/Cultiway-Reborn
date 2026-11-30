using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从近身送出一枚铜铎，只在实地接住它时尝试让一名敌人昏眩。</summary>
/// <param name="order">正式选点时的攻击归属和地块许可。</param>
/// <param name="appearance">铜铎的外观大小与生长时间。</param>
/// <param name="targets">要求错开目标时，记录本阵已实际震晕的人物。</param>
internal sealed partial class DroppedBellCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DroppedBell", "element_root/iron",
        Cost, Range, EchoRadius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#e0ba7d")
        {
            Release = ReleaseAt, Sequential = true, GroundContact = true, VisualScale = true, VisualGrowth = true,
            Once = true,
            Create = (_, aim, _, look, affected) => new DroppedBellCast(aim, look, affected),
            Results = [SpellResultKind.GroundContact, SpellResultKind.Arrived],
        },
    };

    /// <summary>基础法术登记编号、灵力消耗和选点距离。</summary>
    internal const string AbilityId = "basic.dropped_bell";
    internal const float Cost = 4f, Range = 2.5f;

    /// <summary>铃心的碰撞半径、回响的最大脚位距离和原版昏眩时间。</summary>
    internal const float BodyRadius = .25f, EchoRadius = .82f, StunTime = .35f;

    /// <summary>出手、落地、回正与短回响的时间，按世界秒计。</summary>
    internal const float ReleaseAt = .12f, LandAt = .40f, EchoTime = .17f;
    private const float RecoverAt = .46f;

    /// <summary>选点、出手方向，以及铃心和真实触点的世界位置。</summary>
    private Vector2 aim, direction;
    private Vector3 hand, bell, contact;

    /// <summary>正式攻击归属、地表、整身姿态和本次持有的图层。</summary>
    private long sourceId;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private AbilityHeightField terrain;
    private BodyControlLease stance;
    private DroppedBellDrawing drawing;

    /// <summary>已经推进的时点、接触时点，以及接触是否真的发生在实地。</summary>
    private float time, impactAt = -1f;
    private bool landed;

    /// <summary>离手后沿实际行程结束，换世界仍由共同入口回收。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>付费前检查近处干地、人物站姿和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选世界位置及许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        source?.data != null && target.Object == null && World.world != null &&
        !source.is_unconscious && !source.under_forces && IsGrounded(World.world, source) &&
        !BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) &&
        ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && HangingBladeContact.IsOpenGround(World.world, target.Position) &&
        target.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(World.world, target.Position)) != false;

    /// <summary>供基础法术登记的入口，接受固定地面点。</summary>
    /// <param name="input">正式入口传来的施术者及地面点。</param>
    /// <param name="target">本次正式点选。</param>
    internal static DroppedBellCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new DroppedBellCast(target) : null;

    /// <summary>确定从原版整身的哪一侧送出，并收住施术者的步子。</summary>
    /// <param name="input">正式受理的来源、选点及敌我归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        Vector2 offset = aim - Source.current_position;
        direction = offset.sqrMagnitude > .0001f ? offset.normalized : Source.flip ? Vector2.right : Vector2.left;
        sourceId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        terrain = ConstructedAbilityService.BodyTerrain;
        stance = Own(BodyControlState.TryAcquire(sourceId, BodyOccupancy.Stance, direction));
        Source.stopMovement();
        drawing = Own(new DroppedBellDrawing(Root, appearance.Target));
        bell = AtHand(0f);
        ReadBodies(previousBodies);
        Note("落铎起手", bell, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>从离手前的手位沿短弧推进，遇到第一个接触面就结束飞行。</summary>
    /// <param name="elapsed">自正式受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (impactAt < 0f && (order.WorldScope?.IsValid() == false ||
            time < ReleaseAt && (stance.IsHeld != true || !IsGrounded(Map, Source))))
        {
            Cancel();
            return;
        }

        terrain = ConstructedAbilityService.BodyTerrain;
        if (impactAt < 0f)
        {
            if (time < ReleaseAt)
            {
                bell = AtHand(Mathf.Min(elapsed, ReleaseAt));
                if (elapsed >= ReleaseAt)
                {
                    hand = bell;
                    Note("落铎出手", hand, ReleaseAt, EffectEventKind.Released);
                }
            }
            if (elapsed >= ReleaseAt) Travel(elapsed);
            else ReadBodies(previousBodies);
        }

        if (time < RecoverAt && elapsed >= RecoverAt)
        {
            stance.Dispose();
            if (SourceAlive)
                Note("落铎回身", SpatialActorPose.Foot(Source) + Vector3.forward * Floor(Source.current_position),
                    RecoverAt, EffectEventKind.Recovering);
        }
        time = elapsed;
        float echo = appearance.Target > 1f ? DroppedBellDrawing.GrandEchoTime : EchoTime;
        if (impactAt >= 0f && elapsed >= Mathf.Max(RecoverAt, impactAt + (landed ? echo : .085f)))
        {
            Note("落铎收尽", contact, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>手位从身侧收进，再贴近身前送出。近脚选点时减小前伸。</summary>
    /// <param name="at">本次施放经过的世界秒数。</param>
    private Vector3 AtHand(float at) =>
        HandAt(Source, direction, Vector2.Distance(Source.current_position, aim), at, Floor(Source.current_position));

    internal static Vector3 HandAt(Actor caster, Vector2 direction, float distance, float at, float floor)
    {
        float extend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, ReleaseAt, at));
        Vector3 point = SpatialActorPose.Hand(caster, direction,
            Mathf.Lerp(-.08f, Mathf.Min(.36f, distance * .48f), extend));
        point.z = Mathf.Max(BodyRadius + .22f, point.z + .10f * extend) + floor;
        return point;
    }

    /// <summary>铃心短暂抬起，向下加速，到末段已对准落点。</summary>
    /// <param name="at">轨迹取样时点。</param>
    private Vector3 CentreAt(float at)
    {
        float progress = FlightProgress(at);
        Vector2 point = Vector2.Lerp(hand, aim, Mathf.Clamp01(progress / .93f));
        float height = Mathf.Lerp(hand.z, Floor(aim) + BodyRadius, progress * progress) +
            .56f * progress * (1f - progress);
        return new Vector3(point.x, point.y, height);
    }

    /// <summary>飞行的时间进度，也是铜铎翻转的依据。</summary>
    /// <param name="at">本次施放的世界时点。</param>
    private static float FlightProgress(float at) => Mathf.InverseLerp(ReleaseAt, LandAt, at);

    /// <summary>从同一处读取碰撞和作画用的绝对地表高度。</summary>
    /// <param name="point">地图上的实际平面位置。</param>
    private float Floor(Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>脚下确有可站立的干地，且人物在原版中没有离地。</summary>
    /// <param name="map">当前游戏地图。</param>
    /// <param name="actor">需要检查脚位的人物。</param>
    internal static bool IsGrounded(MapBox map, Actor actor) =>
        actor.move_jump_offset.y <= .03f && !actor.isAffectedByLiquid() && WallSparkContact.IsGrounded(map, actor);

    /// <summary>只看触地当拍最靠近触点的接地敌人；距离相同则选人物编号较小的一名。</summary>
    private void Sound()
    {
        Actor first = null, skipped = null;
        float skippedDistance = EchoRadius * EchoRadius;
        float closest = EchoRadius * EchoRadius;
        foreach (Actor actor in CombatTargeting.EnemiesAround(contact, EchoRadius, enemies))
        {
            if (!IsGrounded(Map, actor) ||
                order.WorldScope?.Allows(AbilityId, actor.current_tile) == false) continue;
            float distance = (actor.current_position - (Vector2)contact).sqrMagnitude;
            if (targets?.CanAffect(actor.id) == false)
            {
                if (distance < skippedDistance || distance == skippedDistance && (skipped == null || actor.id < skipped.id))
                {
                    skippedDistance = distance;
                    skipped = actor;
                }
                continue;
            }
            if (distance > closest || distance == closest && first != null && actor.id >= first.id) continue;
            closest = distance;
            first = actor;
        }

        if (skipped != null && (first == null || skippedDistance < closest ||
            skippedDistance == closest && skipped.id < first.id))
            Note("落铎错开已晕", SpatialActorPose.Foot(skipped), impactAt, EffectEventKind.Marker, skipped.id);
        if (first == null) return;
        Vector3 foot = SpatialActorPose.Foot(first);
        bool stunned = TryStun(first);
        Report(stunned ? "落铎昏眩" : "落铎未昏眩", foot, impactAt, direction, first.id,
            kind: stunned ? EffectEventKind.Active : EffectEventKind.Marker,
            strength: stunned ? StunTime : 0f, height: foot.z);
        if (stunned)
        {
            targets?.Mark(first.id);
            ReportResult(SpellResultKind.Arrived, foot, direction, first.id, StunTime, height: foot.z);
        }
    }

    internal static bool TryStun(Actor actor) => !actor.hasStatusStunned() &&
        actor.addStatusEffect(WorldboxGame.StatusEffects.Stunned, StunTime, pColorEffect: false) &&
        actor.hasStatusStunned();

    /// <summary>让原版整身在真实脚位上收肩、送铎、回正。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && stance?.IsHeld == true && PaintThrow(actor, renderer, direction, time);
    }

    internal static bool PaintThrow(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        if (renderer.sprite == null || time < 0f || time >= RecoverAt) return false;
        float pull = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.055f, .17f, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, RecoverAt, time)));
        Vector3 shift = (Vector3)direction * (.19f * push - .12f * pull) - Vector3.forward * (.08f * push);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(direction.x) > .02f ? direction.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .57f,
            renderer.transform.position, scale, null, new Vector2(.08f * push, -.10f * pull), flipX: right);
        return true;
    }

    /// <summary>送出后用真实高度画铃与地影；只有落地结果才能画回响。</summary>
    private void Draw() => drawing.Draw(bell, Floor(bell), contact, direction, FlightProgress(impactAt < 0f ? time : impactAt),
        Mathf.InverseLerp(.012f, .078f, time), impactAt < 0f ? -1f : time - impactAt,
        landed, direction.y > .22f && time < ReleaseAt + .07f,
        appearance.Target > 1f ? appearance.At(impactAt < 0f ? time : impactAt, appearance.Seconds) : 1f);

    /// <summary>记录当前世界位置和离地高度，供实机录制按接触取帧。</summary>
    /// <param name="phase">实际发生的阶段名。</param>
    /// <param name="point">当前世界位置。</param>
    /// <param name="at">本次施放的真实时点。</param>
    /// <param name="kind">该阶段的记录类型。</param>
    /// <param name="target">真正参与接触的人物。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z - Floor(point));

    /// <summary>退出时释放共用整身控制，中途中止时留一条真实记录。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world) Note("落铎中止", bell, time, EffectEventKind.Interrupted);
    }
}
