using Friflo.Engine.ECS;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Components;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>高阶防御领域。受击时只排队，避开伤害回调中的法体集合修改。排队不付费。</summary>
internal sealed class Domains : BaseSystem
{
    private readonly Queue<(long Person, long Opponent, long Space, double Time)> pending = new();
    private readonly HashSet<long> queued = new();
    private const string Next = "cw.domain.after";

    internal void Clear() { pending.Clear(); queued.Clear(); Concord.Clear(); }

    private static long Space(Actor actor) =>
        ModClass.I.SubWorldManager.TryGetVisitor(actor.id, out long key, out _) ? key : 0;

    /// <summary>准备和领域冷却跟随所在世界。跨界时按人物时钟换算剩余时间。</summary>
    private static double Now(Actor actor) => ModClass.I.SubWorldManager.Locate(actor, out var space, out _)
        ? space.Clock.LocalTime : World.world.getCurWorldTime();

    internal static void Shift(ActorExtend actor, double offset)
    {
        actor.Base.data.get(Next, out float after, 0);
        if (after > 0) actor.Base.data.set(Next, (float)Math.Max(0, after + offset));
    }

    /// <summary>护持者只记实际承压与供给中断。</summary>
    internal static void Lesson(Actor actor, bool held)
    {
        string key=held?"cw.domain.held":"cw.domain.loss";
        actor.data.get(key,out int count,0);
        if (count<64) actor.data.set(key,count+1);
    }

    /// <summary>反复断供后收窄供给范围，稳定承压后逐步扩展。旧版按零经历处理。</summary>
    private static float Refine(Actor actor)
    {
        actor.data.get("cw.domain.held",out int wins,0);
        actor.data.get("cw.domain.loss",out int losses,0);
        return Mathf.Clamp(1+(wins/3-losses/2)*.04f,.76f,1.2f);
    }

    /// <summary>两种供能都可用时优先使用已形成的魔法核心。</summary>
    private static string Channel(ActorExtend actor, out float strength, bool alternate = false)
    {
        strength = 1;
        if (!alternate && actor.TryGetComponent(out Magic mage) && mage.level >= 7 && !string.IsNullOrEmpty(mage.core) &&
            actor.Base.getMana() > 0)
        {
            strength = 1 + (mage.level - 6) * .35f;
            return SkillCastResources.Mana.id;
        }
        if (actor.TryGetComponent(out Knight k) && k.level >= 5 && k.confidence >= 2 && k.oath.Faithful)
        {
            strength = k.level < 8 ? .7f + k.breath.Guard * .22f :
                k.oath.Strength + .4f * (k.level - 7);
            strength *= Refine(actor.Base);
            return SkillCastResources.Vigor.id;
        }
        return null;
    }

    internal void Request(ActorExtend person, BaseSimObject source, float damage)
    {
        if (damage <= 0 || source is not Actor other || person.Base == other || pending.Count >= 128 ||
            Channel(person, out _) == null || queued.Contains(person.Base.id)) return;
        var actor = person.Base;
        actor.data.get(Next, out float after, 0);
        double now = Now(actor);
        if (now < after || Space(actor) != Space(other)) return;
        queued.Add(actor.id);
        pending.Enqueue((actor.id, other.id, Space(actor), now));
    }

    protected override void OnUpdateGroup()
    {
        Concord.Update();
        for (int i = 0; i < 16 && pending.Count > 0; i++)
        {
            var task = pending.Dequeue();
            queued.Remove(task.Person);
            var actor = World.world.units.get(task.Person);
            var enemy = World.world.units.get(task.Opponent);
            if (actor?.data == null || !actor.isAlive() || enemy?.data == null || !enemy.isAlive() ||
                !actor.TryGetExtend(out var owner) || Space(actor) != task.Space || Space(enemy) != task.Space ||
                CombatControl.BlocksCast(actor)) continue;
            double now = Now(actor);
            if (now < task.Time || now - task.Time > 1) continue;
            actor.data.get(Next, out float after, 0);
            if (now >= after && !Concord.Occupied(actor) && Open(owner, enemy)) actor.data.set(Next, (float)(now + 12));
        }
    }

    /// <summary>优先复用本人已验证的持续地面作用。未掌握合适模型时才使用公共护面。</summary>
    private static IEnumerable<(BasicSpellDefinition, SpellRecipe)> Options(ActorExtend owner, string channel, float strength)
    {
        if (channel == SkillCastResources.Mana.id)
        {
            var mage = owner.GetCultisys<Magic>();
            long best = 0;
            BasicSpellDefinition choice = null;
            SpellRecipe model = null;
            foreach (var entry in owner.E.GetRelations<MagicSpellKnowledgeRelation>())
            {
                var skill = entry.SkillContainer;
                if (skill.IsNull || entry.TrialOf != null || entry.Effective == 0 ||
                    !owner.OwnsLearnedSkill(skill) || !skill.TryGetComponent(out SkillContainer container) ||
                    !SpellV4Catalog.TryGet(container.SkillEntityAssetID, out var spell)) continue;
                var recipe = SpellV4Catalog.RecipeFor(spell.Id);
                if (recipe?.Shape is not GroundAreaV4.AreaShape site || recipe.Count != 1 ||
                    recipe.Arrangement != null || recipe.Source != null || recipe.Companions != null ||
                    recipe.HasEffectPayment || !SpellPort.For(spell).Fits(SpellNeed.None) ||
                    !MagicAutonomyRules.IsAutonomousStudyCandidate(skill)) continue;
                long weight = Math.Min(100, entry.Effective) + (entry.Pinned ? 100 : 0) +
                    (PersonalCore.Applies(mage, MagicSpellProfile.ResolveReadOnly(skill)) ? 250 : 0);
                if (site.Friendly && owner.Base.getHealthRatio() < .55f) weight += 500;
                if (weight <= best || !ConstructionResources.CanPay(owner, channel, spell.Cost * strength)) continue;
                best = weight;
                choice = spell;
                model = recipe;
            }
            if (choice != null) yield return (choice, model);
        }
        foreach (var (spell, basis) in SpellV4Catalog.Recipes)
            if (basis.Shape is IFieldProjection { Delivery: SpellDelivery.Site } && basis.Contact.Barrier > 0)
                yield return (spell, basis);
    }

    /// <summary>选择能独立落地、有承力上限的护面。各空间只提供自己的脚点和投送方式。</summary>
    internal static bool Open(ActorExtend owner, Actor enemy)
    {
        var actor = owner.Base;
        string channel = Channel(owner, out float strength);
        if (channel == null || enemy == null || !actor.isAlive() || !enemy.isAlive() ||
            CombatControl.BlocksCast(actor) || actor == enemy) return false;
        var worlds = ModClass.I.SubWorldManager;
        bool local = worlds.Locate(actor, out var space, out var from);
        var scene = local ? space.Combat?.Scene : null;
        var body = scene?.FindPerson(actor.id);
        var target = scene?.FindPerson(enemy.id);
        if (local && (body is not { Alive: true } || target is not { Alive: true } || body.Allied(target)) ||
            !local && (worlds.IsAway(actor) || worlds.IsAway(enemy))) return false;
        if (!local) from = SpatialActorPose.Foot(actor);
        else from = body.Foot;
        Vector2 heading = (Vector2)((local ? target.Foot : SpatialActorPose.Foot(enemy)) - from);
        if (heading.sqrMagnitude < .0001f) return false;
        heading.Normalize();
        Vector3 point = from + (Vector3)heading * .85f;
        if (local && (!scene.Contains(point) || !scene.ClearPath(from, point))) return false;

        if (Project(channel, strength)) return true;
        if (channel != SkillCastResources.Mana.id) return false;
        string reserve = Channel(owner, out float vigor, true);
        return reserve != null && Project(reserve, vigor);

        bool Project(string resource, float scale)
        {
            foreach (var (spell, basis) in Options(owner, resource, scale))
            {
                if (spell.Cost <= 0 || spell.PayOnEffect || !SpellPort.InScene(basis) || spell.Ready?.Invoke(actor) == false) continue;
                bool ground = basis.Shape is GroundAreaV4.AreaShape;
                point = from + (Vector3)heading * (ground ? .2f : .85f);
                var order = new ActiveAbilityTarget(null, point);
                if (!local && !spell.CanAim(actor, order)) continue;
                using var bill = ConstructionResources.TryBegin(owner, resource, spell.Cost * scale);
                if (bill == null) continue;
                var field = basis.Copy();
                if (ground)
                {
                    field.Size *= Mathf.Min(2.4f, scale);
                    field.Duration *= Mathf.Sqrt(scale);
                }
                else
                {
                    bool surround = resource == SkillCastResources.Mana.id;
                    field.Count = surround ? 4 : owner.GetCultisys<Knight>().level < 8 ? 1 : 2;
                    field.Layout = surround ? SpellLayout.Ring : SpellLayout.Line;
                    field.Spacing = surround ? 1.8f : 3.2f;
                    field.Size *= scale / Mathf.Sqrt(field.Count);
                    field.ConstructedBarrier = basis.Contact.Barrier * scale / field.Count;
                    field.Duration *= scale;
                }
                var identity = actor.data;
                bool Present() => actor.data == identity && actor.isAlive() && !CombatControl.BlocksCast(actor) &&
                    (local ? scene != null && !scene.Closed && body.Alive && scene.FindPerson(actor.id) == body &&
                        worlds.TryGetVisitor(actor.id, out var id, out _) && id == space.InstanceId &&
                        (body.Foot - from).sqrMagnitude <= 64 : !worlds.IsAway(actor) &&
                        (SpatialActorPose.Foot(actor) - from).sqrMagnitude <= 64);
                var cast = local ? WorldSpellCast.StartLocal(scene, body, worlds.EffectOrigin(space.InstanceId),
                    field, new CastAim(from, point, heading), spell.Id, scene.Casts.Fields, true) :
                    WorldSpellCast.Project(spell.Id, field, actor, from, order, spell.Id, Present);
                if (cast == null) return false;
                bill.Commit();
                if (resource == SkillCastResources.Vigor.id) VigorArt.Show(actor, Vigor.Use.Screen, .76f, Mathf.Sign(heading.x));
                int paid = 0;
                cast.Sustain = age =>
                {
                    if (!Present()) return false;
                    int due = Mathf.FloorToInt(age) - paid;
                    if (due <= 0) return true;
                    using var upkeep = ConstructionResources.TryBegin(owner, resource, due * scale);
                    if (upkeep == null) return false;
                    upkeep.Commit();
                    paid += due;
                    return true;
                };
                if (resource==SkillCastResources.Vigor.id) cast.Fields.Guard(cast,actor,scale);
                return true;
            }
            return false;
        }
    }
}
