using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneWedgeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class StoneWedgeV4
{
    private const SpellEventKind Stops = SpellEventKind.Obstacle | SpellEventKind.ObjectContact | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, WedgeSite>> sites = new();

    internal static SpellRecipe Recipe { get; } = new(new WedgeShape())
    {
        Origin = AtFooting,
        Trajectory = Rise,
        Windup = RiseAt,
        Duration = HitAt - RiseAt,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.ObjectContact, TouchFooting, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
        ],
        Effects =
        [
            new(SpellEventKind.ObjectContact, DamageBuilding, SpellRepeat.OncePerPart, emits: SpellEventKind.Damage),
        ],
    };

    private static Vector3 AtFooting(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 Rise(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.Pow(Mathf.Clamp01(age / (HitAt - RiseAt)), 1.6f));

    private static WedgeSite Bound(WorldSpellCast world, int index) => sites.GetValue(world, static _ => new())[index];

    private static bool StillThere(WorldSpellCast cast, in Site site) => site.Cell.building == site.Building &&
        site.Building.id == site.Id && CanStrike(cast.Caster.kingdom, site.Building) && cast.Allows(site.Contact);

    private static void TouchFooting(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.AtGround(context);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        WedgeSite spot = Bound(cast, context.Part.Step.Index);
        if (spot.Grounded)
            context.Emit(new SpellEvent(SpellEventKind.Ground, spot.Site.Root, direction: spot.Site.Forward));
    }

    private static void DamageBuilding(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellOperations.ChangeObject(context, SpellEventKind.Damage, Mathf.Max(1, Mathf.RoundToInt(Damage * cast.EffectScale)), () =>
        {
            Site site = Bound(cast, context.Part.Step.Index).Site;
            if (!StillThere(cast, site) || site.Id != context.Result.Target || !WorldInfluence.CanDamage(site.Building, cast.Caster, true)) return 0;
            int before = site.Building.getHealth();
            site.Building.getHit(Mathf.Max(1f, Damage * cast.EffectScale), pAttackType: AttackType.Other, pAttacker: cast.Caster);
            return before - site.Building.getHealth();
        });
    }

    private sealed class WedgeSite(Site site)
    {
        internal readonly Site Site = site;
        internal bool Grounded;
    }

    private sealed class WedgeShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            sites.GetValue(cast, static _ => new())[part.Step.Index] = new WedgeSite(new Site(null, null,
                    (Vector2)part.Step.Aim - part.Step.Forward * Setback, part.Step.Aim, part.Step.Forward));

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var locks = sites.GetValue(cast, static _ => new());
            if (locks.TryGetValue(step.Index, out WedgeSite held)) return StillThere(cast, held.Site);
            if (!TryLock(cast.Caster, new ActiveAbilityTarget(null, step.Aim, worldScope: cast.Order.WorldScope),
                    out Site site)) return false;
            locks.Add(step.Index, new WedgeSite(site));
            return true;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            WedgeSite held = Bound(cast, part.Step.Index);
            Site site = held.Site;
            bool onFooting = part.Recipe.Origin == (OriginRule)AtFooting;
            held.Grounded = onFooting && part.Recipe.Trajectory == (TrajectoryRule)Rise;
            part.MoveOrigin(onFooting ? (Vector3)site.Root : part.Step.Origin, site.Forward,
                AtHeight(site.Contact, ContactHeight));
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            WedgeSite held = Bound(cast, part.Step.Index);
            Site site = held.Site;
            Vector3 from = part.Frame.Position, to = next.Position;
            if (!StillThere(cast, site))
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, from)));
            else if (held.Grounded)
            {
                if (TryObstruction(cast.Caster, site, cast.Order.WorldScope, cast.Caster.current_position,
                        out Vector2 stop, out _))
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, stop)));
                else if (next.Progress >= 1f)
                    contacts.Add(new SpellContact(1f, Touch(site)));
            }
            else
            {
                float width = HalfWidth * part.Frame.Size.x;
                if (FirstBlock(cast.Caster, site.Building, cast.Order.WorldScope, from, to, site.Cell, width,
                        out Vector3 wall, out float at))
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, wall)));
                Vector3 point = AtHeight(site.Contact, ContactHeight);
                var edge = new AbilityCapsule(0, point, point, .03f, null);
                var start = new AbilityCapsule(0, from, from, .02f, null);
                var end = new AbilityCapsule(0, to, to, .02f, null);
                if (AbilityPairSweep.Find(start, end, edge, edge, out float hit, out _, out _))
                    contacts.Add(new SpellContact(hit, Touch(site)));
            }
            return SpellEventKind.None;
        }

        private static SpellEvent Touch(in Site site) =>
            new(SpellEventKind.ObjectContact, AtHeight(site.Contact, ContactHeight), site.Id, direction: site.Forward);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(HalfWidth, .12f, .08f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            PaintLive(frame, brush, frame.Progress * RiseAt, 0f);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            PaintLive(frame, brush, Mathf.Lerp(RiseAt, HitAt, frame.Progress),
                Mathf.Lerp(.04f, 1f, Mathf.Pow(frame.Progress, 1.6f)));

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                (result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.Damage)) == 0) return;
            bool hit = result.Kind == SpellEventKind.Damage;
            WedgeSite held = Bound(world.Cast, frame.Seed);
            Vector2 root = result.Kind is SpellEventKind.Damage or SpellEventKind.ObjectContact
                ? held.Site.Root : DrawingRoot(held, frame);
            float duration = hit ? frame.Size.z > 1f ? GrandHitRecovery : HitRecovery : EmptyRecovery;
            StoneWedgeDrawing drawing = Art(world, frame.Seed).Use(frame.Size.z);
            world.KeepArt(frame.Seed, duration, age =>
                drawing.Draw(root, held.Site.Forward, held.Site.Contact, HitAt + age, 1f, age, hit));
        }

        private static void PaintLive(in SpellFrame frame, ISpellBrush brush, float time, float raised)
        {
            if (brush is not WorldSpellBrush world) return;
            WedgeSite held = Bound(world.Cast, frame.Seed);
            Art(world, frame.Seed).Use(frame.Size.z).Draw(DrawingRoot(held, frame),
                held.Site.Forward, held.Site.Contact, time, raised, -1f, false);
        }

        private static Vector2 DrawingRoot(WedgeSite site, in SpellFrame frame) => site.Grounded ? site.Site.Root :
            (Vector2)frame.Position - site.Site.Forward * Setback * frame.Progress +
            Vector2.up * Mathf.Max(0f, frame.Position.z - ContactHeight);

        private static WedgeArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new WedgeArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class WedgeArt(Transform root, int seed) : IDisposable
    {
        private float size;
        private StoneWedgeDrawing drawing;

        internal StoneWedgeDrawing Use(float height)
        {
            if (drawing == null || Mathf.Abs(size - height) > .025f)
            {
                drawing?.Dispose();
                size = height;
                drawing = new StoneWedgeDrawing(root, seed, new SpellAppearance(size, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
