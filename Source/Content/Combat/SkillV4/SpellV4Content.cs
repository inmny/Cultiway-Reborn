using System.Collections.Generic;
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
    internal const string FireballId = "v4.fireball", PoisonFireballId = "v4.fireball.poison",
        WaterVeilId = "v4.water_veil", PoisonWaterVeilId = "v4.water_veil.poison", PoisonPoolId = "v4.poison_pool";

    private const string Poison = "poison";
    internal const string FireDecoration = "fire";
    private const SpellEventKind Impact = SpellEventKind.Actor | SpellEventKind.Ground;
    private const float BlastRadius = 2.35f;

    internal static IReadOnlyDictionary<string, SpellDecoration> Decorations { get; } =
        new Dictionary<string, SpellDecoration> { [Poison] = DrawPoison, [FireDecoration] = DrawFire };

    internal static readonly SpellRecipe PoisonPool = new(new PoisonCloudShape())
    {
        Duration = 2.4f,
        PulseInterval = .3f,
        PublicDecorations = [Poison],
        Effects = [new(SpellEventKind.Released | SpellEventKind.Pulse, PoisonArea, emits: SpellEventKind.StatusApplied)],
    };

    internal static readonly SpellRecipe Fireball = new(new FireballShape())
    {
        Origin = SpellOrigins.AboveSource(1.05f),
        Trajectory = SpellTrajectories.ArcToAim(.8f, 1.65f),
        Windup = .12f,
        Duration = .9f,
        Contact = new ContactRule(Impact | SpellEventKind.Obstacle | SpellEventKind.Blocked,
            Impact | SpellEventKind.Obstacle | SpellEventKind.Blocked, force: 4f),
        Effects = [new(Impact, FireBlast, SpellRepeat.OncePerPart, emits: SpellEventKind.Damage)],
        ContactEvents = [new(SpellEventKind.Released, RecordFireballUse, SpellRepeat.OncePerPart)],
    };

    /// <summary>已指定法宝或符箓的出手点时，直接使用该点。</summary>
    private static readonly SpellRecipe ProjectedFireball = RecipeComposer.Compose(Fireball,
        new SpellAffix { Origin = SpellOrigins.AtSource });

    internal static readonly SpellRecipe WaterVeil = new(new WaterVeilShape())
    {
        Windup = .12f,
        Duration = 2.15f,
        Contact = new ContactRule(SpellEventKind.Obstacle, SpellEventKind.Obstacle, barrier: 4f),
    };

    private static readonly SpellAffix Row = new() { Count = 3, Layout = SpellLayout.Line, Spacing = 4.3f, Interval = .22f };
    private static readonly SpellAffix Sky = new() { Origin = SpellOrigins.AboveSlot(5.5f) };
    private static readonly SpellAffix Falling = new() { Trajectory = SpellTrajectories.ToAim(1.05f), Duration = 1.15f };
    private static readonly SpellAffix Pushing = new() { Trajectory = SpellTrajectories.Advance(.65f) };
    private static readonly SpellRecipe PoisonFireball = RecipeComposer.Compose(Fireball, Row, Sky, Falling,
        SpellV4Follow.AtGround(PoisonPoolId, Impact).Build(PoisonPool, PlainPoison));
    private static readonly SpellRecipe PoisonWaterVeil = RecipeComposer.Compose(WaterVeil, Row, Pushing,
        SpellV4Follow.AtGround(PoisonPoolId, SpellEventKind.Intercepted).Build(PoisonPool, PlainPoison));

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
        if (effect.World is WorldSpellCast world && !effect.Part.IsFollowUp && effect.Part.Step.FormationIndex == 0)
            FireballSkills.RecordRelease(world.Caster.GetExtend());
    }
    internal static BasicSpellDefinition PoisonFire => Register(PoisonFireballId, "PoisonFireball", "fire", PoisonFireball, 12f, BlastRadius, hostileGround: true);
    internal static BasicSpellDefinition PlainWater => Register(WaterVeilId, "WaterVeil", "water", WaterVeil, 6f);
    internal static BasicSpellDefinition PoisonWater => Register(PoisonWaterVeilId, "PoisonWaterVeil", "water", PoisonWaterVeil, 12f);
    internal static BasicSpellDefinition PlainPoison => Register(PoisonPoolId, "PoisonPool", "wood", PoisonPool, 8f, 2.2f);
    internal static SpellRecipe PoisonFireRecipe => PoisonFireball;
    internal static SpellRecipe PoisonWaterRecipe => PoisonWaterVeil;

    internal static BasicSpellDefinition Register(string id, string name, string icon, SpellRecipe recipe, float cost,
        float radius = 0f, bool hostileGround = false) => new(id, "Cultiway.SkillV4." + name, "element_root/" + icon, cost, 20f, radius,
        (input, aim) => WorldSpellCast.Create(id, recipe, input.Source, aim), ActiveAbilityTargetMode.Point)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Channel = hostileGround ? ActiveAbilityChannel.World | ActiveAbilityChannel.Combat : ActiveAbilityChannel.World,
        AdvancedCombat = hostileGround,
        AiWeight = hostileGround ? static (_, _) => 12 : static (_, _) => 0,
    };

    private static void FireBlast(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 point = effect.Result.Point;
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
        var payload = CombatDamageEffects.PrepareDamage(world.Caster, 24f * world.EffectScale,
            ElementComposition.Static.Fire, attackerPowerLevel: world.PowerLevel, damageOrigin: world.OriginFor(effect.Part));
        foreach (Actor target in CombatTargeting.EnemiesAround(point, BlastRadius, enemies))
        {
            if (!world.Allows(target.current_position)) continue;
            long id = target.id;
            Vector3 contact = new(target.current_position.x, target.current_position.y, target.position_height);
            effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(payload, id, contact, 1f, result =>
                confirmed(result.HealthLost > 0
                    ? new SpellEvent(SpellEventKind.Damage, contact, id, result.HealthLost)
                    : default)));
        }
    }

    private static void PoisonArea(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
        float power = world.Caster.GetExtend().GetPowerLevel();
        SpellVolume volume = effect.Part.Volume;
        foreach (Actor target in CombatTargeting.EnemiesAround(volume.Centre, volume.Reach, enemies))
        {
            Vector3 foot = target.current_position;
            if (!volume.SweepPoint(foot, foot, 0f, out _) || !world.Allows(foot) || target.hasTrait(S_Trait.poison_immune) ||
                CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _)) continue;
            CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Poison, 3f, world.Caster, power);
            if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _))
                effect.Emit(new SpellEvent(SpellEventKind.StatusApplied, foot, target.id, 3f));
        }
    }

    /// <summary>毒饰从任意形态的外缘取点，少量碎绿沿轮廓移动。</summary>
    private static void DrawPoison(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        int count = Mathf.Clamp(Mathf.CeilToInt(volume.Reach * 3f), 5, 14);
        for (int index = 0; index < count; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.1f + index % 4 * .17f) + index * .23f + frame.Seed * .37f, 1f);
            float angle = index * 2.39996f + frame.Age * 1.65f;
            Vector3 point = volume.Rim(angle, phase * 1.65f - .62f, 1.05f + phase * .18f);
            float intensity = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 1.6f);
            float radius = .055f + intensity * .035f;
            var mote = new Vector2(radius, radius * .77f);
            brush.Disc(point, mote * 1.65f, "#26462a", intensity * .47f);
            brush.Disc(point + Vector3.forward * .035f, mote, "#9eea52", intensity * .86f);
            if (index % 3 == 0)
                brush.Disc(point + new Vector3(-.025f, 0f, .06f), mote * .48f, "#e3ffad", intensity);
        }
    }

    /// <summary>附焰沿原形体的外沿移动，在高处留下几颗小火星。</summary>
    private static void DrawFire(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 6; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (3.4f + index * .17f) + index * .37f + frame.Seed * .13f, 1f);
            float intensity = Mathf.Sin(phase * Mathf.PI);
            Vector3 point = volume.Rim(index * 2.4f - frame.Age * 4f, phase * 1.7f - .8f);
            point.z += phase * .15f;
            brush.Disc(point, new Vector2(.075f, .105f) * intensity, "#b44224", intensity * .68f);
            brush.Disc(point + Vector3.forward * .028f, new Vector2(.041f, .070f) * intensity,
                phase < .55f ? "#ffe096" : "#ff8b36", intensity);
        }
    }

    private sealed class FireballShape : SpellShape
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
            if (brush is WorldSpellBrush world) world.NoteFireImpact(frame, result, BlastRadius, Measure(frame).Half.x);
        }
    }

    private sealed class WaterVeilShape : SpellShape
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

    private sealed class PoisonCloudShape : SpellShape
    {
        private const float Radius = 2.2f;
        private const float HalfHeight = .06f;

        public override SpellVolume Measure(in SpellFrame frame) =>
            Area(frame.Position, frame.Forward, frame.Size);

        /// <summary>可见雾面取施毒判定与地面相交的那一圈。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float height = Mathf.Abs(frame.Position.z) / HalfHeight;
            if (height >= 1f) return;
            SpellVolume area = Area((Vector2)frame.Position, frame.Forward,
                frame.ContactSize * Mathf.Sqrt(1f - height * height));
            float fade = Mathf.InverseLerp(.72f, 1f, frame.Progress);
            float reach = Mathf.Max(area.Half.x, area.Half.y);
            Vector2 centre = area.Centre;
            bool needsClip = world.Cast.Order.WorldScope != null || centre.x - reach < 0f || centre.y - reach < 0f ||
                centre.x + reach >= MapBox.width || centre.y + reach >= MapBox.height;
            Art(world, frame).DrawPool(area, frame.Age, fade, needsClip ? world.Cast.Allows : null);
        }

        /// <summary>只有确认中毒才让雾在该人物脚边短促翻亮。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.StatusApplied || brush is not WorldSpellBrush world) return;
            Vector2 outward = ((Vector2)(result.Point - frame.Position)).normalized;
            Art(world, frame).Touch(result.Point, outward, frame.Age);
        }

        /// <summary>绘制和施毒使用同一套半径和方向。</summary>
        private static SpellVolume Area(Vector3 centre, Vector2 forward, Vector3 size) =>
            new(centre, new Vector3(Radius * size.x, Radius * size.y, HalfHeight), forward, true);

        /// <summary>同一阵位的雾和触点只保留一套画稿。</summary>
        private static VenomMistDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            float radius = Radius * Mathf.Max(frame.ContactSize.x, frame.ContactSize.y);
            Vector2 centre = frame.Position;
            return world.UseArt(frame.Seed, root => new VenomMistDrawing(root, centre, seed, radius, default, 0f));
        }
    }
}
