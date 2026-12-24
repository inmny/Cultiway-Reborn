using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代的首批形态、配方和可共用的效果。</summary>
internal static class SpellV4Content
{
    internal const string FireballId = "v4.fireball", WaterVeilId = "v4.water_veil", PoisonPoolId = "v4.poison_pool";

    private const SpellEventKind Impact = SpellEventKind.Actor | SpellEventKind.Ground;
    private const float BlastRadius = 2.35f;

    internal static SpellRecipe PoisonPool => GroundAreaV4.PoisonPool;

    internal static readonly SpellRecipe Fireball = new(new FireballShape())
    {
        Gesture = SpellGesture.Orb,
        BlastRadius = static frame => frame.ImpactRadius(SpellV4Content.BlastRadius),
        Origin = SpellOrigins.AboveSource(1.05f),
        Trajectory = SpellTrajectories.ArcToAim(.8f, 1.65f),
        Windup = .12f,
        Duration = .9f,
        Contact = new ContactRule(Impact | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.WaterReached,
            Impact | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.WaterReached, force: 4f),
        Effects =
        [
            new(Impact, FireBlast, emits: SpellEventKind.Damage | SpellEventKind.Blocked) { ConfirmsDirectHit = true },
            SpellMaterialEffects.Extinguish,
        ],
        ContactEvents = [new(SpellEventKind.Released, RecordFireballUse, SpellRepeat.OncePerPart)],
    };

    /// <summary>已指定法宝或符箓的出手点时，直接使用该点。</summary>
    internal static SpellRecipe ProjectedFireball => RecipeComposer.Compose(Fireball,
        new SpellAffix { Origin = SpellOrigins.AtSource });

    internal static readonly SpellRecipe WaterVeil = new(new WaterVeilShape())
    {
        Windup = .12f,
        Duration = 2.15f,
        Contact = new ContactRule(SpellEventKind.Obstacle, SpellEventKind.Obstacle, barrier: 4f),
    };

    internal static BasicSpellDefinition PlainFire => new(FireballId, "Cultiway.SkillV4.Fireball", "element_root/fire",
        6f, 20f, BlastRadius, (input, aim) => WorldSpellCast.Create(FireballId, Fireball, input.Source, aim, input.Target))
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Relation = SkillUseTargetRelation.Hostile,
        AiWeight = static (_, _) => 20,
    };

    /// <summary>法宝和符箓已经确认资源，直接从对应载体投出四代火球。</summary>
    internal static WorldSpellCast ProjectFireball(Actor caster, Vector3 source, in ActiveAbilityTarget target,
        float? powerLevel = null)
    {
        var order = target;
        var input = new PixelWorldCastInput(caster, target.Position, opponents: target.AttackKingdom, options: target);
        return PixelWorldCast.Start(FireballId, input,
            _ => WorldSpellCast.Create(FireballId, ProjectedFireball, caster, order, sourcePoint: source, powerLevel: powerLevel)) as WorldSpellCast;
    }

    /// <summary>每次主招实际出手只记一次。</summary>
    private static void RecordFireballUse(SpellEffectContext effect)
    {
        if (effect.World is WorldSpellCast { Local: null } world && !effect.Part.IsFollowUp && effect.Part.Step.FormationIndex == 0)
            FireballSkills.RecordRelease(world.Caster.GetExtend());
    }
    internal static BasicSpellDefinition PlainWater => Register(WaterVeilId, "WaterVeil", "water", WaterVeil, 6f);
    internal static BasicSpellDefinition PlainPoison => Register(PoisonPoolId, "PoisonPool", "wood", PoisonPool, 8f, 2.2f);

    internal static BasicSpellDefinition Register(string id, string name, string icon, SpellRecipe recipe, float cost,
        float radius = 0f, bool hostileGround = false)
    {
        hostileGround |= recipe.Shape is GroundAreaV4.AreaShape { Friendly: false };
        return new BasicSpellDefinition(id, "Cultiway.SkillV4." + name, "element_root/" + icon, cost, 20f, radius,
            (input, aim) => WorldSpellCast.Create(id, recipe, input.Source, aim), ActiveAbilityTargetMode.Point)
        {
            Mobility = ActiveAbilityCastMobility.Mobile,
            Channel = hostileGround ? ActiveAbilityChannel.World | ActiveAbilityChannel.Combat : ActiveAbilityChannel.World,
            AdvancedCombat = hostileGround,
            AiWeight = hostileGround ? static (_, _) => 12 : static (_, _) => 0,
        };
    }

    private static void FireBlast(SpellEffectContext effect)
    {
        if (effect.Part.AwaitingPenetration)
        {
            WorldSpellEffects.ApplyDamage(effect, 24f, ElementComposition.Static.Fire);
            return;
        }
        var world = (WorldSpellCast)effect.World;
        Vector3 point = effect.Result.Point;
        var ground = effect.Result.Ground;
        float radius = ground?.Volume.Half.x ?? effect.Part.Recipe.BlastRadius(effect.Part.Frame);
        if (world.Local != null)
        {
            foreach (var actor in world.LocalTargets(point, radius))
            {
                if (ground is { } area && !WorldSpellEffects.IncludesGround(area, actor.Foot)) continue;
                if (effect.Part.HasTouched(actor.Id) && actor.Id != effect.Result.Target) continue;
                var touch = new SpellEvent(SpellEventKind.Actor, actor.Foot, actor.Id, ground: ground);
                WorldSpellEffects.ApplyDamage(effect.WithResult(touch), 24f, ElementComposition.Static.Fire);
            }
            return;
        }
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
        var payload = CombatDamageEffects.PrepareDamage(world.Caster, 24f * world.EffectScale * effect.Part.Recipe.Potency * effect.Part.RemainingForce,
            ElementComposition.Static.Fire, attackerPowerLevel: world.PowerLevel, damageOrigin: world.OriginFor(effect.Part));
        foreach (Actor target in CombatTargeting.EnemiesAround(point, radius, enemies))
        {
            if (ground is { } area && !WorldSpellEffects.IncludesGround(area, target.current_position)) continue;
            if (!world.Allows(target.current_position) || effect.Part.HasTouched(target.id) && target.id != effect.Result.Target) continue;
            long id = target.id;
            Vector3 contact = new(target.current_position.x, target.current_position.y, target.position_height);
            effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(payload, id, contact, 1f, result =>
                confirmed(WorldSpellEffects.DamageResult(new SpellEvent(SpellEventKind.Actor, contact, id, ground: ground),
                    effect.Part.Frame.Forward, result, contact))));
        }
    }

    private sealed class FireballShape : SpellShape, ISpellShadowArt
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.47f, .47f, .48f), frame.Size), frame.Forward, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) world.PaintFlyingFire(frame, Measure(frame).Half.x);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) world.PaintGather(frame, Measure(frame).Half.x);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && !world.PenetrationContact)
                world.NoteFireImpact(frame, result, frame.ImpactRadius(BlastRadius), Measure(frame).Half.x);
        }
    }

    private sealed class WaterVeilShape : SpellShape, ISpellShadowArt
    {
        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = Vector3.Scale(new Vector3(1.72f, .25f, .93f), frame.Size);
            half.z *= Mathf.Lerp(.12f, 1f, Mathf.Clamp01(frame.Age / .17f));
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, frame.Forward, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) world.PaintWater(frame, Measure(frame));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) world.NoteWaterContact(frame.Seed, result);
        }
    }

}
