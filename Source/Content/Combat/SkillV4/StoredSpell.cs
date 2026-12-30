using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>由随身载体在真实人物处释放的一份预付术。主图和访客共用授权，场内各自选点。</summary>
internal static class StoredSpell
{
    /// <summary>只允许一笔预付覆盖的整术。护身术允许零射程，移动、场站和持续扣款不能借此绕过。</summary>
    internal static bool Accepts(SpellPort port) => port.Recipe != null && port.Spell.Cost > 0 &&
        port.Prepay && !port.Spell.PayOnEffect && (port.Needs & ~SpellNeed.Personal) == 0 &&
        (port.Recipe.WornProtection || port.Spell.TargetMode == ActiveAbilityTargetMode.Self ||
         port.Fits(SpellNeed.None) && port.Spell.Role is BasicSpellRole.Attack or BasicSpellRole.Control);

    /// <summary>炼制者只能封入自己掌握且具有真实力量来源的配方。</summary>
    internal static IEnumerable<SpellPort> Known(ActorExtend owner)
    {
        foreach (var skill in owner.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !LearnedSpellV4Abilities.HasSource(owner, skill)) continue;
            var port = SpellPort.For(LearnedSpellV4Abilities.PrepaidRecipe(skill, LearnedSpellV4Abilities.IsMagicRecipe(skill)));
            if (Accepts(port)) yield return port;
        }
    }

    /// <summary>使用原术和真实格网，不把小世界人物停放的主图位置当作施法点。</summary>
    internal static bool Release(Actor actor, Actor attacker, string id, float credit, OutletMotion outlet, bool reaction = false)
        => ReleaseAt(actor,attacker,id,credit,outlet,reaction,null);

    /// <summary>有独立载体的反击按该载体已确认的力量出手。</summary>
    internal static bool ReleaseAt(Actor actor,Actor attacker,string id,float credit,OutletMotion outlet,bool reaction,float? power)
    {
        if (!SpellV4Catalog.TryGet(id, out var spell) || credit < spell.Cost || spell.Ready?.Invoke(actor) == false) return false;
        var port = SpellPort.For(spell);
        if (!Accepts(port)) return false;
        bool self = port.Recipe.WornProtection || spell.TargetMode == ActiveAbilityTargetMode.Self;
        var worlds = ModClass.I.SubWorldManager;
        WorldSpellCast cast;
        if (worlds.Locate(actor, out var space, out _))
        {
            var scene = space.Combat?.Scene;
            if (scene == null || scene.Closed || scene.FindPerson(actor.id) is not { Alive: true } source) return false;
            var target = self ? source : attacker == null ? null : scene.FindPerson(attacker.id);
            if (target is not { Alive: true } || !self && source.Allied(target) ||
                Vector2.Distance(source.Foot, target.Foot) > spell.Range || !SpellPort.InScene(port.Recipe)) return false;
            var direction = self ? Vector2.right : ((Vector2)(target.Foot - source.Foot)).normalized;
            var aim = new CastAim(source.Foot, target.Foot, direction, target.Id);
            cast = WorldSpellCast.StartLocal(scene, source, worlds.EffectOrigin(space.InstanceId), port.Recipe,
                aim, id, scene.Casts.Fields, prepaid: true,power:power);
        }
        else
        {
            if (worlds.IsAway(actor)) return false;
            var target = self ? actor : attacker;
            if (target?.data == null || !target.isAlive() || worlds.IsAway(target) ||
                !self && (!Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(actor, target) || Vector2.Distance(actor.current_position, target.current_position) > spell.Range))
                return false;
            var order = new ActiveAbilityTarget(spell.TargetMode == ActiveAbilityTargetMode.Point ? null : target,
                SpatialActorPose.Foot(target),runtimeData:new Core.Skills.Components.SkillCastRuntimeData { StoredPower=power });
            if (!spell.CanPrepareTarget(actor, order.Object, null) || !spell.CanAim(actor, order)) return false;
            var identity = actor.data;
            cast = WorldSpellCast.Project(id, port.Recipe, actor, SpatialActorPose.Foot(actor), order, id,
                () => actor.data == identity && actor.isAlive() && !worlds.IsAway(actor), range: spell.Range, allowDistant: true);
        }
        if (cast == null) return false;
        cast.Outlet = outlet;
        cast.IsReaction = reaction;
        cast.BindPrepaid(credit, port.Recipe);
        return true;
    }
}
