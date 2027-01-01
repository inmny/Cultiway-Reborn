using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>落点周围的一次真实操作。配方和常驻设施共用选取、可用条件、结算与回执。</summary>
internal sealed class FieldOperation : SpellShape, IFieldProjection, IWorldOnlySpell
{
    internal enum Recipient { Ground, Plant, Friend, Enemy }
    internal readonly string Id, Material;
    internal readonly SpellEventKind Results;
    internal readonly Recipient Target;
    private readonly string label;
    private readonly Func<Actor, Vector2, bool> accepts;
    private readonly Func<Actor, Actor, Vector2, float, SpellEvent> apply;
    private readonly float amount;
    /// <summary>图案仅在实际交付后提交，和配方共用同一份配置。</summary>
    private readonly InkPattern feedback;

    internal FieldOperation(string id, string name, string material, Recipient target, InkPattern feedback, SpellEventKind results,
        Func<Actor, Vector2, bool> test, Func<Actor, Actor, Vector2, float, SpellEvent> change, float quantity = 1)
    {
        Id = id;
        label = name;
        Material = material;
        Target = target;
        this.feedback = feedback;
        Results = results;
        accepts = test;
        apply = change;
        amount = quantity;
    }

    public SpellDelivery Delivery => SpellDelivery.Site;
    internal BasicSpellDefinition Definition => new(Id, label, "element_root/" + (Material == SpellV4Decorations.Metal ? "iron" : Material),
        4, 12, 4, ActiveAbilityTargetMode.Point)
    {
        Role = Target == Recipient.Enemy ? BasicSpellRole.Control : BasicSpellRole.Support,
        Relation = SkillUseTargetRelation.WorldTile,
        Channel = ActiveAbilityChannel.World,
        AiWeight = static (_, _) => 0
    };
    internal SpellRecipe Recipe => new(this)
    {
        Gesture = SpellGesture.Field, Windup = .32f, Duration = .78f,
        Effects = [new(SpellEventKind.Released, Release, SpellRepeat.OncePerPart, emits: Results)]
    };

    /// <summary>先筛地形和敌我，再读业务条件。只取一个实际可作用的对象，空地仅能接受地块操作。</summary>
    internal bool Locate(Actor author, Kingdom side, Vector2 centre, float radius, out Actor subject,
        Predicate<Actor> allowed = null, WorldSpellCast cast = null)
    {
        subject = null;
        if (GroundCoverageV4.At(centre) == null) return false;
        if (Target == Recipient.Ground) return accepts(null, centre);
        var enemies = new CombatTargeting.CastEnemies(author?.id ?? 0, side);
        float best = radius * radius;
        foreach (var unit in CombatTargeting.CandidateChunks(centre, radius))
        {
            if (unit == null || unit.isRekt() || !unit.isAlive() || ModClass.I.SubWorldManager.IsAway(unit)) continue;
            var p = unit.current_position;
            float distance = (p - centre).sqrMagnitude;
            if (distance > best || allowed?.Invoke(unit) == false ||
                Target == Recipient.Enemy && !enemies.Matches(unit) ||
                Target == Recipient.Friend && !(author != null ? unit == author || SkillTargetRelationResolver.IsFriendly(author, unit)
                    : side != null && unit.kingdom == side) ||
                !accepts(unit, p) || !GroundCoverageV4.Clear(cast, centre, p)) continue;
            best = distance;
            subject = unit;
        }
        return subject != null;
    }

    internal SpellEvent Commit(Actor author, Actor subject, Vector2 centre, float limit = float.MaxValue)
    {
        var point = subject?.current_position ?? centre;
        return accepts(subject, point) ? apply(author, subject, point, Mathf.Min(amount, limit)) : default;
    }

    internal void Release(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var centre = (Vector2)effect.Result.Point;
        if (cast.Local != null || !cast.Allows(centre, part.Step.FollowPermission) ||
            !Locate(cast.PresentAuthor, cast.Side, centre, part.Volume.Half.x, out var subject,
                a => cast.Allows(a.current_position, part.Step.FollowPermission), cast)) return;
        SpellEvent result = default;
        if (!cast.ConfirmEffect(part, () => (result = Commit(cast.PresentAuthor, subject, centre)).Amount > 0)) return;
        var pulse = cast.PulseFor(part);
        pulse.Contact = result.Point;
        pulse.Delivered = result.Amount;
        effect.Emit(result);
    }

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(4, 4, .4f) * frame.DetailScale, frame.Forward, true);

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.Cast?.ReadPulse(frame.Seed) is { Delivered: > 0 } pulse)
            SpellSourceRuntime.DrawOperation(world, frame, pulse, Material, feedback);
    }
}
