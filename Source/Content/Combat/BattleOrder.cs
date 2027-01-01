using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat;

/// <summary>提供者能够使用目标所带的在场坐标，不会按原版入口处的停放位置攻击。</summary>
internal interface ISpatialAbility : IActiveAbilityProvider
{
    /// <summary>按当前装备或封存内容判断该条能力是否有可在独立地图运行的定义。</summary>
    bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle);
}

/// <summary>从规划到提交只使用同一次在场的双方。法术、铭刻物和兵器各自保留正式资格与付款规则。</summary>
internal sealed class BattleOrder(SubWorldCombat scene, Fighter source, Fighter target, Transform root)
{
    /// <summary>实际参与本次动作的场地。</summary>
    internal readonly SubWorldCombat Scene = scene;
    /// <summary>实际释放位置。</summary>
    internal readonly Fighter Source = source;
    /// <summary>本次选中的当地目标。</summary>
    internal readonly Fighter Target = target;
    /// <summary>本地空间的绘制原点。</summary>
    internal readonly Transform Root = root;
    /// <summary>随原动作结束输入，已经接出的法体继续飞行。</summary>
    internal WorldSpellCast Follow;
    /// <summary>当前实际占用身体的术，供走位复核是否已经离手。</summary>
    internal WorldSpellCast Cast;
    /// <summary>当前动作结束前不能再次选招，冷却交给原能力。</summary>
    internal double ReadyAt;
    /// <summary>身法用已选的落点，救援术用本场实际伤员。</summary>
    internal CombatStep? Step;
    internal Fighter Help;
    /// <summary>空间代次、在场引用、控制和敌友关系在提交时再确认。</summary>
    internal bool Valid(Actor actor) => Source.Person == actor && Scene.Owns(Source) && Scene.Owns(Target) &&
        Source.Alive && Target.Alive && !Source.Allied(Target) && !Source.Afflicted(Scene.Time) &&
        Source.Weapon == null && !Scene.FrozenAt(Source) && !CombatControl.BlocksCast(actor);

    /// <summary>按当前格网确认实际瞄准。移动使用本场的通路，辅助术可对本人施放。</summary>
    internal bool Aim(Actor actor, BasicSpellDefinition spell, out CastAim aim, string resource = null, float? power = null)
    {
        aim = default;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        if (recipe == null || !Valid(actor) || recipe.Source?.Kind == SpellSourceKind.Artifact &&
            !SpellSourceRuntime.CanBorrow(actor)) return false;
        float capacity = power.HasValue ? BattleSpellScale.SealedCapacity(power.Value) :
            resource == null ? Source.ScaleCapacity : BattleSpellScale.Capacity(actor.GetExtend(), resource);
        bool self = spell.TargetMode == ActiveAbilityTargetMode.Self || recipe.SelfTarget;
        bool friendly = WorldSpellCast.FriendlyTarget(recipe);
        var recipient = !self && friendly && Help != null ? Help : Source;
        if (!Scene.Owns(recipient) || !recipient.Alive || !Source.Allied(recipient) ||
            Vector2.Distance(Source.Foot, recipient.Foot) > spell.Range) return false;
        self |= friendly;
        if (self && spell.Role == BasicSpellRole.Support && recipe.Relation != Core.Skills.Usage.SkillUseTargetRelation.WorldTile &&
            recipient.Health >= recipient.Maximum) return false;
        Vector2 offset = Target.Foot - Source.Foot;
        Vector2 facing = offset.normalized;
        var destination = self ? recipient : Target;
        Vector3 point = destination.Foot;
        if (!spell.Reaches(point.z)) return false;
        if (recipe.Shape is ICombatTravel travel)
        {
            if (Step is not { } step || Source.Forced || CombatControl.BlocksMovement(actor) ||
                !CombatTravel.Open(Scene, Source.Foot, step.Landing, travel.Step)) return false;
            point = travel.Travel.BackwardOrFixed ? step.Landing : step.Aim;
            facing = ((Vector2)point - (Vector2)Source.Foot).normalized;
            destination = Source;
        }
        else if (!self && (!SpellActorActions.AimAtFoot(recipe, Source.Foot, capacity, ref point) ||
                 Vector2.Distance(Source.Foot, point) > spell.Range)) return false;
        if (recipe.CloseStrike && !self)
        {
            var band = SpellActorActions.StraightReach(recipe, capacity);
            if (band.Max > 0 && (offset.magnitude < band.Min || offset.magnitude > band.Max)) return false;
            if (recipe.StrikesBehind) point = Source.Foot + (Vector3)recipe.StrikeDirection(offset);
        }
        if (recipe.Source?.Kind == SpellSourceKind.Borrow &&
            !SpellSourceRuntime.CanDrawFrom(recipe, point, Scene.Casts.Fields, new SpellFieldIndex.Search(Scene, Source)))
            return false;
        aim = new CastAim(Source.Foot, point, facing, destination.Id);
        return true;
    }

    /// <summary>已学与封存使用同一份实际姿态、器物和场地。支付由调用者确认。</summary>
    internal WorldSpellCast Launch(Actor actor, BasicSpellDefinition spell, in ActiveAbilityTarget order, float? power)
    {
        if (!Aim(actor, spell, out var aim, order.RuntimeData.FundingResource, power)) return null;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        recipe = Preparation.Adjust(recipe, order.RuntimeData.PreparationDelta);
        var models = new LocalSpellModels { Actor = Source.Frame ?? Visuals.PixelFx.ActorProjection.Read(actor).Body,
            StrikeTier = WorldSpellCast.StrikeTier(actor.GetExtend()) };
        if (recipe.Source?.Kind == SpellSourceKind.Artifact) models.Snapshot(actor);
        var cast = WorldSpellCast.StartLocal(Scene, Source, Root, recipe, aim, spell.Id, Scene.Casts.Fields,
            power.HasValue, models, power, order.RuntimeData.FundingResource, order.RuntimeData.Extra);
        if (cast == null) return null;
        Cast = cast;
        cast.LocalEffectScale = order.RuntimeData.ResolveEffectScale();
        Source.Animate(SpellActorActions.Resolve(spell.Id, recipe), Scene.Time, recipe.Windup);
        ReadyAt = Scene.Time + (Step is { } step ? step.Travel + step.Recovery : Mathf.Max(.35f, recipe.Windup + .25f));
        return cast;
    }
}
