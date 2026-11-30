using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>站稳短蓄后，对指定的近敌送出一掌。只在出手当拍提交一次雷伤。</summary>
internal sealed class ThunderPalmCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderPalm", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#729af4")
        {
            Release = Windup,
            Power = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, order, _, appearance, _) => CanTarget(input.Source, order)
                ? new ThunderPalmCast(order, appearance) : null,
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>正式登记编号、一次受理的灵力和从双方脚位量取的最远距离。</summary>
    internal const string AbilityId = "basic.thunder_palm";
    internal const float Cost = 4f, Range = 1.45f;

    /// <summary>蓄势、出手后回正和余光散尽的世界秒数。</summary>
    internal const float Windup = .13f, Recovery = .14f, Fade = .23f;

    /// <summary>进入共用减伤和护盾流程前的雷伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>受理时保留的任务许可、伤害倍率和唯一目标编号。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly long targetId;
    /// <summary>配方为真实掌伤选定的扩大画法。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>本次取得的站姿、实时敌我判断、攻击阵营和正式伤害资料。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;

    /// <summary>起脚点、当前掌根、实际触点和瞄准方向。</summary>
    private Vector3 startedFoot, palmRoot, hand, contact;
    private Vector2 forward;
    private bool right, tracking;

    /// <summary>原版人物和像素画面共用的时钟。负值表示还没到该阶段。</summary>
    private double started;
    private float releasedAt = -1f, resolvedAt = -1f;
    private bool recovered, stopped;

    /// <summary>按实际结算选择本次唯一的接触反馈。</summary>
    private ThunderPalmDrawing.Result result;
    private ThunderPalmDrawing drawing;
    /// <summary>掌伤确认后由本次施放托管的远景余形。</summary>
    private ThunderPalmGrandDrawing grand;

    /// <summary>只保存正式受理时选中的人物编号。</summary>
    /// <param name="order">附带目标及世界作用许可的请求。</param>
    /// <param name="appearance">掌伤余形的尺寸和生长速度。</param>
    private ThunderPalmCast(in ActiveAbilityTarget order, SpellAppearance appearance = default)
    {
        this.order = order;
        this.appearance = appearance;
        targetId = order.Object.getID();
    }

    /// <summary>正式受理入口用当前敌我、脚位和地块许可检查指定对象。</summary>
    /// <param name="source">准备出掌的人物。</param>
    /// <param name="order">附带指定对象的请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        source?.isAlive() == true && IsSteady(source) && !BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) &&
        order.Object?.isActor() == true && SkillTargetRelationResolver.IsHostile(source, order.Object, order.AttackKingdom) &&
        InReach(source.current_position, order.Object.a, order.WorldScope);

    /// <summary>供基础法术登记，在开始失败时让正式入口退回本次支付。</summary>
    /// <param name="input">正式入口交付的施术者和朝向资料。</param>
    /// <param name="order">原选敌请求及任务许可。</param>
    internal static ThunderPalmCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanTarget(input.Source, order) ? new ThunderPalmCast(order) : null;

    /// <summary>出掌后的余光可以从实际触点散完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>停步收身，并冻结正式伤害的来源和倍率。</summary>
    /// <param name="input">正式入口交付的瞄准点与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        startedFoot = SpatialActorPose.Foot(Source);
        right = Source.flip;
        Face(input.Target - (Vector2)startedFoot);
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, targetId);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        UpdatePalmRoot();
        tracking = TryContact();
        hand = ChargeHand(0f);
        if (appearance.NeedsScaleDrawing)
            grand = Own(new ThunderPalmGrandDrawing(Root, startedFoot, forward, appearance));
        drawing = Own(new ThunderPalmDrawing(Root, unchecked((int)Id)));
        drawing.Charge(hand, forward, 0f);
        Report("雷掌蓄势", hand, 0f, forward, targetId, kind: EffectEventKind.Preparing, strength: Range, height: hand.z);
    }

    /// <summary>蓄势时更新接触位置，出掌后等待结算，最后回正并收尽余光。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (releasedAt < 0f)
        {
            if (stance?.IsHeld != true || !IsSteady(Source) || order.WorldScope?.IsValid() == false ||
                (SpatialActorPose.Foot(Source) - startedFoot).sqrMagnitude > .08f * .08f)
            {
                Cancel();
                return;
            }

            UpdatePalmRoot();
            if (tracking) tracking = TryContact();
            if (elapsed < Windup)
            {
                hand = ChargeHand(elapsed);
                drawing.Charge(hand, forward, elapsed / Windup);
                grand?.Charge(startedFoot, forward, elapsed / Windup);
                return;
            }

            Release(elapsed);
        }

        if (!recovered && elapsed - releasedAt >= Recovery)
        {
            recovered = true;
            stance.Dispose();
            Report("雷掌回身", hand, elapsed, forward, kind: EffectEventKind.Recovering, height: hand.z);
        }

        float age = elapsed - (resolvedAt < 0f ? releasedAt : resolvedAt);
        bool grandActive = result == ThunderPalmDrawing.Result.Hit && grand?.Draw(age) == true;
        if (recovered && resolvedAt >= 0f && age >= Fade && !grandActive)
        {
            Vector3 end = result == ThunderPalmDrawing.Result.Miss ? hand : contact;
            Report("雷掌散尽", end, elapsed, forward, kind: EffectEventKind.Completed, height: end.z);
            Complete();
            return;
        }

        drawing.Released(hand, contact, forward, Mathf.Max(0f, age), result);
    }

    /// <summary>沿真实掌路取指定敌人的近面，同时检查格子和共用三维屏障。</summary>
    private bool TryContact()
    {
        Actor target = Map.units.get(targetId);
        if (!enemies.Matches(target) || !InReach(palmRoot, target, order.WorldScope)) return false;
        Vector3 targetFoot = SpatialActorPose.Foot(target);
        Face((Vector2)(targetFoot - palmRoot));
        return TryPalmContact(Map, palmRoot, target, kingdom, Source.id, order.WorldScope, out contact);
    }

    internal static bool TryPalmContact(MapBox map, Vector3 palmRoot, Actor target, Kingdom kingdom, long source,
        ConstructionWorldScope scope, out Vector3 contact)
    {
        contact = default;
        if (!InReach(palmRoot, target, scope)) return false;
        Vector3 targetFoot = SpatialActorPose.Foot(target);
        Vector3 end = new(targetFoot.x, targetFoot.y, palmRoot.z);
        var ray = new AbilityCapsule(0, palmRoot, end, 0f, null);
        var body = ActorHitBoundary.Create(targetFoot, SpatialActorPose.Height(target), Vector3.zero);
        return AbilityPairSweep.RayEntry(ray, body, out _, out contact, out _) &&
            PathIsOpen(map, scope, palmRoot, end) &&
            !ConstructedAbilityService.ThunderPalmObstructed(palmRoot, contact, kingdom, source);
    }

    /// <summary>用共用的线段和方格求交，连擦到的墙角也会挡住掌路。</summary>
    /// <param name="from">掌路起点。</param>
    /// <param name="to">目标的实际脚位投影。</param>
    private static bool PathIsOpen(MapBox map, ConstructionWorldScope scope, Vector2 from, Vector2 to)
    {
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        for (int row = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1; row <= Mathf.FloorToInt(Mathf.Max(from.y, to.y)); row++)
        for (int column = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1; column <= Mathf.FloorToInt(Mathf.Max(from.x, to.x)); column++)
        {
            if (from.x <= column && to.x < from.x || from.x >= column + 1f && to.x > from.x ||
                from.y <= row && to.y < from.y || from.y >= row + 1f && to.y > from.y) continue;
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true && scope?.Allows(AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.RayEntry(ray, cell, out _, out _, out _)) return false;
        }
        return true;
    }

    /// <summary>先报告出掌，掌路畅通时把唯一的真实触点送入受击队列。</summary>
    /// <param name="elapsed">实际出手的世界秒数。</param>
    private void Release(float elapsed)
    {
        releasedAt = elapsed;
        float depth = tracking ? Mathf.Clamp(Vector2.Dot(contact - palmRoot, forward) - .34f, 0f, .60f) : .43f;
        hand = palmRoot + (Vector3)forward * depth;
        grand?.ClearCharge();
        Report("雷掌出手", hand, elapsed, forward, targetId, kind: EffectEventKind.Released, height: hand.z);
        if (tracking && CombatDamageEffects.QueueContact(damage, targetId, contact, 1f, Resolve))
            Report("雷掌接触", contact, elapsed, forward, targetId, kind: EffectEventKind.Contact, height: contact.z);
        else
            Resolve(default);
    }

    /// <summary>只用回执认定扣血或吸盾。无有效结算时在自己掌前收掉余光。</summary>
    /// <param name="settlement">共用受击流程交回的实际生命和护盾变化。</param>
    private void Resolve(DamageSettlement settlement)
    {
        if (stopped || Map != World.world) return;
        resolvedAt = (float)(Map.getCurWorldTime() - started);
        if (settlement.HealthLost > 0)
        {
            result = ThunderPalmDrawing.Result.Hit;
            Report("雷掌受伤", contact, resolvedAt, forward, targetId, settlement.HealthLost, settlement.ShieldAbsorbed,
                EffectEventKind.Damage, height: contact.z);
            if (grand != null)
            {
                grand.Anchor(contact, forward);
                Report("雷掌巨相翻起", contact, resolvedAt, forward, targetId,
                    kind: EffectEventKind.Active, strength: appearance.Target, height: contact.z);
            }
            ReportResult(SpellResultKind.Damage, contact, forward, targetId, settlement.HealthLost, height: contact.z);
        }
        else if (settlement.ShieldAbsorbed > 0f)
        {
            result = ThunderPalmDrawing.Result.Shield;
            Report("雷掌护盾吸收", contact, resolvedAt, forward, targetId, shield: settlement.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: settlement.ShieldAbsorbed, height: contact.z);
        }
        else
        {
            result = ThunderPalmDrawing.Result.Miss;
            bool reached = settlement.SettledCount > 0;
            Vector3 point = reached ? contact : hand;
            Report(reached ? "雷掌触而未伤" : "雷掌落空", point, resolvedAt, forward, targetId,
                kind: EffectEventKind.WorldResult, height: point.z);
        }
    }

    /// <summary>整张原版图片收身、送力再回正，脚下坐标留在原地。</summary>
    /// <param name="actor">原版当前正在绘制的人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        float now = (float)(Map.getCurWorldTime() - started);
        return PaintCaster(renderer, forward, now, releasedAt < 0f ? Windup : releasedAt, tracking, right);
    }

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float now, float release, bool tracking,
        bool right)
    {
        if (renderer.sprite == null) return false;
        float age = now - release;
        float load = age < 0f ? Mathf.SmoothStep(0f, 1f, now / Windup) : 0f;
        float drive = age < 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, age / Recovery);
        Vector2 lean = forward * ((tracking ? .29f : .17f) * drive - .12f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.04f * load),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>中断时由共用施放收回画布和站姿，迟到的受击回执也随之退出。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("雷掌中断", hand, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted, height: hand.z);
    }

    /// <summary>从当前脚位按原版体高取近身掌路的起点。</summary>
    private void UpdatePalmRoot() =>
        palmRoot = SpatialActorPose.Foot(Source) + Vector3.forward * (SpatialActorPose.Height(Source) * .55f);

    /// <summary>收身时掌前小块跟着略向内收。</summary>
    /// <param name="elapsed">已经蓄势的时间。</param>
    private Vector3 ChargeHand(float elapsed) =>
        palmRoot + (Vector3)forward * Mathf.SmoothStep(.31f, .20f, elapsed / Windup);

    /// <summary>跟随近敌转身。同脚位重叠时保留上一拍的方向。</summary>
    /// <param name="offset">从施术者到目标的地图方向。</param>
    private void Face(Vector2 offset)
    {
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        else if (forward == Vector2.zero) forward = right ? Vector2.right : Vector2.left;
        if (Mathf.Abs(forward.x) > .01f) right = forward.x > 0f;
    }

    /// <summary>施术者仍站稳现场，没有在原版受力或离地过程中。</summary>
    /// <param name="source">实际出掌的人物。</param>
    internal static bool IsSteady(Actor source) => !source.isInAir() && source.position_height <= .03f &&
        !source.under_forces && !source.isInsideSomething();

    /// <summary>核对双方实际脚位距离与目标所处地块的许可。</summary>
    /// <param name="origin">当前施术者脚位。</param>
    /// <param name="target">已确认敌意的唯一对象。</param>
    /// <param name="scope">可选的世界任务边界。</param>
    private static bool InReach(Vector2 origin, Actor target, ConstructionWorldScope scope) =>
        ((target.current_position - origin).sqrMagnitude <= Range * Range) && target.current_tile != null &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, target.current_tile));
}
