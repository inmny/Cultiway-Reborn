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

/// <summary>在掌前聚火，向脚下推出一道短扇，完全展开时结算一次火伤。</summary>
/// <param name="order">受理时的倍率、目标和地图许可。</param>
/// <param name="reachScale">扇面实际能铺开的距离倍率。</param>
/// <param name="appearance">离地火褶的高度和生长时长。</param>
/// <param name="targets">各扇需要避开已结算敌人时使用的共用记录。</param>
/// <param name="selected">寻敌配方交给本扇的瞄准对象编号。</param>
internal sealed class FanEmberCast(ActiveAbilityTarget order, float reachScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null, long selected = 0L) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FanEmber", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#ffaa60")
        {
            Release = Windup, Effect = Windup + Unfold, Sequential = true, Power = true, GroundContact = true,
            Scale = true, Once = true, VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (input, aim, part, look, shared) =>
                Create(input, aim, part.Slot.Scale, look, shared, part.Selected),
        },
    };

    /// <summary>供基础法术登记的编号、灵力消耗和最大瞄准距离。</summary>
    internal const string AbilityId = "basic.fan_ember";
    internal const float Cost = 4f, Range = 3.65f;

    /// <summary>聚火、展开和收屑的世界秒数，以及基础火伤。</summary>
    internal const float Windup = .16f, Unfold = .22f, Cool = .29f, BaseDamage = 14f;

    /// <summary>巨相延长翻折和回落，结算仍等到扇面真正摊开。</summary>
    private bool IsGrand => appearance.Target > 1f;
    private float OpenTime => IsGrand ? Mathf.Max(.8f, appearance.Seconds) : Unfold;
    private float CoolTime => IsGrand ? .95f : Cool;

    /// <summary>起手固定的脚点、方向及短暂的人物站姿。</summary>
    private Vector2 foot, forward;
    private BodyControlLease stance;

    /// <summary>受理时的敌我关系和本次火扇的画布与地面范围。</summary>
    private CombatTargeting.CastEnemies enemies;
    private FanEmberFootprint footprint;
    private FanEmberDrawing drawing;
    private FanEmberGrandDrawing grandDrawing;

    /// <summary>施放进度、尚待回报的伤害和退出标记。</summary>
    private float time, releasedAt = -1f, struckAt = -1f;
    private int pending;
    private bool closed, grandHit;

    /// <summary>火扇完成结算后，火屑可在来源离场时收完。</summary>
    protected override bool SurvivesSource => struckAt >= 0f;

    /// <summary>起手需要人物站在许可的实地上。</summary>
    /// <param name="input">施术来源、朝向和交战阵营。</param>
    /// <param name="order">本次地图许可和实际倍率。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, 1f, default, null, 0L);

    /// <summary>用同一个脚下地面检查受理原术和各阵位。</summary>
    /// <param name="input">施术来源与朝向。</param>
    /// <param name="order">地图许可和实际倍率。</param>
    /// <param name="reachScale">扇面实际距离倍率。</param>
    /// <param name="appearance">巨相的高度和生长时长。</param>
    /// <param name="targets">整阵已经结算的敌人。</param>
    /// <param name="selected">本阵位实际选中的瞄准对象编号。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, float reachScale,
        SpellAppearance appearance, SpellPatternTargets targets, long selected) =>
        WallSparkContact.IsGrounded(World.world, input.Source) &&
        FanEmberFootprint.Open(WallSparkContact.TileAt(World.world, input.Source.current_position), order.WorldScope)
            ? new FanEmberCast(order, reachScale, appearance, targets, selected) : null;

    /// <summary>稳住原版人物，记下实际脚点，并在同一条朝向上聚火。</summary>
    /// <param name="input">本次施放的瞄准和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = Source.current_position;
        forward = (input.Target - foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        float reach = Range * reachScale;
        // 巨相的外褶把加宽词条预留的火路继续带向前，伤害和绘制共用这段距离。
        if (IsGrand) reach += Range * 1.35f * Mathf.Max(0f, reachScale - 1f);
        footprint = new FanEmberFootprint(foot, forward, reach, IsGrand);
        if (IsGrand) grandDrawing = Own(new FanEmberGrandDrawing(Root, footprint, unchecked((int)Id)));
        else drawing = Own(new FanEmberDrawing(Root, footprint, unchecked((int)Id)));
        Report("扇焰聚掌", foot + forward * .52f, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>起手失稳就中断。火扇展开时读取地面，到头后结算并收完余屑。</summary>
    /// <param name="elapsed">从受理算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || struckAt < 0f &&
            (stance?.IsHeld != true || !WallSparkContact.IsGrounded(Map, Source) ||
             (Source.current_position - foot).sqrMagnitude > .04f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;

        if (struckAt < 0f) footprint.ReadGround(Map, order.WorldScope);
        if (releasedAt < 0f && time >= Windup)
        {
            releasedAt = time;
            Report("扇焰开折", foot + forward * FanEmberFootprint.Inner, time, forward, kind: EffectEventKind.Released);
        }

        if (struckAt < 0f && releasedAt >= 0f && time >= releasedAt + OpenTime)
        {
            struckAt = time;
            Strike();
            stance.Dispose();
        }

        float openedFor = releasedAt < 0f ? 0f : time - releasedAt;
        float after = struckAt < 0f ? 0f : (time - struckAt) / CoolTime;
        float load = Mathf.Clamp01(time / Windup);
        float travel = Mathf.Clamp01(openedFor / OpenTime);
        if (IsGrand) grandDrawing.Draw(load, travel, after, appearance.At(openedFor, appearance.Seconds));
        else drawing.Draw(load, travel, after);
        if (after < 1f || pending != 0) return;
        Report("扇焰散尽", foot, time, forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>按敌人当拍的脚点查扇面和沿路的首个挡面。每个脚点只查一次。</summary>
    private void Strike()
    {
        Vector2 centreEdge = forward * footprint.Edge(0f);
        float centreStop = footprint.FirstStop(centreEdge);
        Vector2 edgePoint = foot + centreEdge;
        Report("扇焰贴地", foot + centreEdge * Mathf.Min(1f, centreStop), struckAt, forward,
            kind: EffectEventKind.Active);
        if (IsGrand)
            Report("扇焰巨相展幅", foot + centreEdge * Mathf.Min(1f, centreStop), struckAt, forward,
                kind: EffectEventKind.Active, strength: centreEdge.magnitude * Mathf.Min(1f, centreStop));
        // 中折完整铺开才留下接续所需的地面触点，撞墙的截断位置不能成为火种。
        if (centreStop > 1f) ReportResult(SpellResultKind.GroundContact, edgePoint, forward);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(foot, footprint.Reach, enemies))
        {
            if (targets?.CanAffect(actor.id) == false || !WallSparkContact.IsGrounded(Map, actor)) continue;
            Vector2 point = actor.current_position;
            Vector2 delta = point - foot;
            float radius = delta.magnitude;
            float lane = footprint.Lane(delta);
            if (radius < FanEmberFootprint.Inner || Mathf.Abs(lane) > 1f || radius > footprint.Edge(lane)) continue;

            float stop = footprint.FirstStop(delta);
            Vector2 axis = delta / radius;
            if (stop <= 1f)
            {
                Report("扇焰遇阻", foot + delta * stop, struckAt, axis, actor.id, kind: EffectEventKind.Clash);
                continue;
            }
            Queue(damage, actor.id, point, axis);
        }
    }

    /// <summary>交给共用受击流程，根据回报记录实际扣血或护盾吸收。</summary>
    /// <param name="damage">普通火伤的来源与强度。</param>
    /// <param name="target">实际触火的敌人编号。</param>
    /// <param name="point">接触当刻的真实脚点。</param>
    /// <param name="axis">火到脚点的方向。</param>
    private void Queue(GetHitEvent damage, long target, Vector2 point, Vector2 axis)
    {
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            pending--;
            if (closed || Map != World.world || result.SettledCount == 0) return;
            bool hurt = result.HealthLost > 0;
            if (hurt)
            {
                ReportResult(SpellResultKind.Damage, point, axis, target, result.HealthLost);
                if (target == selected)
                    Report("扇焰锁敌实伤", point, struckAt, axis, target, result.HealthLost, kind: EffectEventKind.Damage);
                grandDrawing?.MarkImpact(point);
                if (IsGrand && !grandHit)
                {
                    grandHit = true;
                    Report("扇焰巨相实伤", point, struckAt, axis, target, result.HealthLost, kind: EffectEventKind.Damage);
                }
            }
            Report("扇焰结算", point, struckAt, axis, target, result.HealthLost, result.ShieldAbsorbed,
                hurt ? EffectEventKind.Damage : result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.WorldResult);
        })) return;
        pending++;
        targets?.Mark(target);
        Report("扇焰触敌", point, struckAt, axis, target, kind: EffectEventKind.Contact);
    }

    /// <summary>收肩、松开与送掌都使用原版整身动作。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">这个人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && stance?.IsHeld == true && PaintPose(actor, renderer, forward, time,
            releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / OpenTime));
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed, float opened)
    {
        if (renderer.sprite == null) return false;
        float gather = Mathf.SmoothStep(0f, 1f, elapsed / Windup);
        float send = Mathf.Sin(Mathf.PI * opened);
        Vector2 lean = forward * (.22f * send - .10f * gather * (1f - send));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.065f * (gather + send)),
            renderer.sprite.bounds.size.y * scale * .65f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>记录同世界内的中断，画布和站姿由共用施放回收。</summary>
    protected override void OnCancel()
    {
        closed = true;
        if (!Finished && Map == World.world)
            Report("扇焰中断", foot, time, forward, kind: EffectEventKind.Interrupted);
    }
}
