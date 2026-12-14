using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FishLeapCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class FishLeapV4 : SpellShape, IWorldSpellPlacement, ISpellTravel, IWorldSpellBody, IWorldSpellMotion, ISpellPartArt, IWaterRoute, ICombatTravel
{
    /// <summary>使用本形态的身法画法。</summary>
    public StepKind Step => StepKind.Fish;

    /// <summary>水面资格由鱼跃本身确认。</summary>
    public CombatTravel Travel => default;

    public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
        scene.Channel(start, aim, true);

    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        cast.Visuals.UseArt(part.Step.Index, root => new Leap(root, cast, part, null, null, false, part.Duration,
            new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds)));
    }

    private const SpellEventKind End = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new FishLeapV4())
    {
        Origin = (in CastAim aim, Vector3 slot) => (Vector2)aim.Source,
        Windup = Windup,
        Duration = Flight,
        DurationByStep = static step => (step.Index & 1) == 0 ? Flight : ReturnTravel,
        AfterTravel = ReturnRecovery,
        Trajectory = NativePath,
        Contact = new ContactRule(SpellEventKind.Arrived | SpellEventKind.WaterReached | End, End),
    };

    private static Vector3 NativePath(in CastStep step, float age)
    {
        bool returning = (step.Index & 1) != 0;
        float progress = Mathf.Clamp01(age / (returning ? ReturnTravel : Flight));
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, progress * (1.32f - .32f * progress));
        point.z = returning ? 0f : (1f - progress) * (.09f + (4f * Peak - .18f) * progress);
        return point;
    }

    public bool CanSchedule(SpellRecipe recipe)
    {
        float travel = Mathf.Max(recipe.Duration, recipe.DurationByStep == null ? 0f : ReturnTravel);
        if (recipe.Count > 1 && recipe.Interval < recipe.Windup + travel + recipe.AfterTravel + .02f)
            return false;
        var aim = new CastAim(Vector3.zero, Vector3.right * 1.8f, Vector2.right);
        Vector3 foot = recipe.Origin(aim, aim.Target);
        var step = new CastStep(foot, aim.Target, aim.Forward, 0f, 0, shape: this);
        return foot == Vector3.zero && FitsRoute(recipe, step, recipe.Duration);
    }

    public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
        !step.IsFollowUp && step.Origin.z == 0f && (Vector2)step.Origin == cast.Caster.current_position;

    private static bool FitsRoute(SpellRecipe recipe, in CastStep step, float travel) =>
        ((Vector2)(recipe.Trajectory(step, 0f) - step.Origin)).sqrMagnitude < .0001f &&
        (recipe.Trajectory(step, travel) - step.Aim).sqrMagnitude < .0001f;

    public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor actor = cast.Caster;
        Vector2 foot = actor.current_position, goal = part.Step.Aim;
        bool returning = (part.Step.Index & 1) != 0;
        var allowed = cast.Order.WorldScope;
        var scope = allowed == null ? null : new ConstructionWorldScope(allowed.IsValid,
            (_, tile) => allowed.Allows(cast.WorldAbility, tile));
        var order = new ActiveAbilityTarget(null, goal, worldScope: scope);
        if (!CanTraverse(actor, foot, order, returning)) return null;
        Vector2 direction = (goal - foot).normalized;
        part.MoveOrigin(foot, direction, goal);
        float travel = part.Recipe.DurationByStep?.Invoke(part.Step) ?? part.Duration;
        if (!FitsRoute(part.Recipe, part.Step, travel)) return null;
        ActorActionControl stance = ActorActionControl.TryStart(actor.id, controlsHeight: true);
        if (stance == null) return null;
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
        actor._jump_time = 0f;
        if (actor.asset.can_flip && Mathf.Abs(direction.x) > .01f) actor.setFlip(direction.x > 0f);
        var look = new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
        return cast.Visuals.UseArt(part.Step.Index, root => new Leap(root, cast, part, stance, scope, returning, travel, look));
    }

    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
    {
        if ((part.Step.Index & 1) != 0) planned.z = 0f;
        return planned;
    }

    public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, .16f);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Leap>(frame.Seed) is { } leap)
            leap.Draw(frame.Progress * leap.Windup, -1f);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Leap>(frame.Seed) is { } leap)
            leap.Draw(leap.Windup + frame.Age, leap.Windup);
    }

    private sealed class Leap(Transform root, WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        ConstructionWorldScope scope, bool returning, float travel, SpellAppearance look) : IWorldSpellControl
    {
        private readonly Actor actor = cast.Caster;
        private readonly ActorData identity = cast.Caster?.data;
        private readonly MapBox map = World.world;
        private readonly FishLeapDrawing art = new(root, part.Step.Origin, part.Step.Aim, returning, travel,
            unchecked((int)cast.Id - part.Step.Index), look);
        private Vector3 foot = part.Step.Origin, previousFoot = part.Step.Origin;
        private float land = -1f;
        private bool cleared;
        internal float Windup => part.Recipe.Windup;
        private Vector2 Direction => part.Step.Forward;
        private bool OwnsPose => map == World.world && stance?.IsHeld == true && identity == actor.data &&
            actor.current_position.Equals((Vector2)foot) && actor.position_height == foot.z;

        private bool Stable => OwnsPose && CanMove(actor) && scope?.IsValid() != false;
        private WorldTile Tile(Vector2 point) => TileAt(map, point);
        private bool Open(Vector2 from, Vector2 to) => RouteIsOpen(actor, map, from, to, scope, towardsWater: returning);
        public bool CanRelease() => Stable && MatchesFooting(Tile(foot), !returning) && Open(foot, part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            WorldTile current = Tile(foot);
            bool supported = CanSupport(actor, current, foot);
            Vector3 point = next.Position;
            WorldTile nextTile = Tile(point);
            bool valid = land >= 0f ? MatchesFooting(current, returning) :
                MatchesFooting(Tile(part.Step.Aim), returning) && Open(foot, part.Step.Aim) &&
                Open(foot, point) && (!MatchesFooting(current, returning) || MatchesFooting(nextTile, returning)) &&
                point.z >= 0f && point.z <= 1.2f;
            if (!Stable || !supported || !valid)
            {
                WorldTile prior = Tile(previousFoot);
                if (Stable && !supported && prior != current && CanSupport(actor, prior, previousFoot) &&
                    RouteIsOpen(actor, map, foot, previousFoot, scope, current))
                    Place(previousFoot, 0f);
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, foot, actor.id)));
                return;
            }
            if (land >= 0f)
            {
                if (next.Age - land >= (returning ? ReturnRecovery : Recovery))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, foot)));
                return;
            }

            if (current != nextTile) previousFoot = foot;
            Place(point, point.z);
            if (next.Progress < 1f) return;
            land = next.Age;
            if (!returning && look.Target > 1f)
                FishLeapBankWash.StartWash(map, root, foot, Direction, Mathf.Min(12f, look.At(Windup + land, look.Seconds)));
            contacts.Add(new SpellContact(1f, new SpellEvent(returning ? SpellEventKind.WaterReached : SpellEventKind.Arrived,
                foot, actor.id, Vector2.Distance(part.Step.Origin, foot), Direction)));
        }

        private void Place(Vector2 point, float height)
        {
            actor.current_position = point;
            actor.position_height = height;
            foot = new Vector3(point.x, point.y, height);
            WorldTile tile = Tile(point);
            if (actor.current_tile != tile) actor.setCurrentTile(tile);
            actor.dirty_current_tile = true;
            actor.move_jump_offset = Vector2.zero;
            actor.checkIsInLiquid();
            actor.updatePos();
        }

        internal void Draw(float time, float launched) => art.Draw(cast.LocalCaster?.Foot ?? foot, cast.LocalCaster?.Foot.z ?? foot.z, time, launched, land < 0f ? -1f : Windup + land);

        public void Dispose()
        {
            if (cleared) return;
            cleared = true;
            if (OwnsPose && !actor.under_forces && !actor.isInAir() && !Cultiway.Content.Skills.ConstructedActorImpulse.Owns(actor))
                Place(foot, 0f);
            stance?.Dispose();
            art.Dispose();
        }
    }
}
