using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindPruneCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>裁枝辨认原树枝冠和挡面，在四代确认接触后才执行剪枝效果。</summary>
internal static class WindPruneV4
{
    private const SpellEventKind Stops = SpellEventKind.ObjectContact | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, PruneTarget>> targets = new();

    /// <summary>基础版从掌前送到原枝冠，改轨迹后仍必须碰到真实枝冠。</summary>
    internal static SpellRecipe Recipe { get; } = new(new PruneShape())
    {
        Origin = AtHand,
        Trajectory = SeekBranch,
        Windup = ReleaseAt,
        Duration = FlightLimit,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.ObjectContact, SpellOperations.Bind(Prune, SpellOperations.Structure(SpellEventKind.Damage, Damage)), SpellRepeat.OncePerPart, emits: SpellEventKind.Damage)],
    };

    /// <summary>排阵时用预估掌高，蓄势时再回到真实手前。</summary>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .35f;

    /// <summary>按原刃速赶往树冠的位置。</summary>
    private static Vector3 SeekBranch(in CastStep step, float age)
    {
        if (step.World is WorldSpellCast { Local.Structure: { } treeTarget })
            return Vector3.MoveTowards(step.Origin, treeTarget.Foot + Vector3.forward, Speed * age);
        WorldTile tile = Tile(step.Aim);
        return tile?.building is { } tree && CanPrune(tree) &&
               WindPruneContact.TryTreeSection(tree, false, out var branch)
            ? Vector3.MoveTowards(step.Origin, branch.A, Speed * age)
            : step.Origin;
    }

    /// <summary>从世界坐标取原版点选格。</summary>
    private static WorldTile Tile(Vector2 point) => World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>确认原树实际掉血后回报，留一点生命并沿用原剪枝正常受击。</summary>
    private static void Prune(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        PruneTarget target = targets.GetValue(world, static _ => new())[effect.Part.Step.Index];
        if (!target.Exists(world) || target.Id != effect.Result.Target) return;
        int before = target.Tree.getHealth();
        int amount = Mathf.Min(Mathf.RoundToInt(Damage * world.EffectScale), before - 1);
        if (amount <= 0) return;
        target.Tree.getHit(amount, pFlash: false, pAttackType: AttackType.Other, pSkipIfShake: false, pCheckDamageReduction: false);
        int removed = before - target.Tree.getHealth();
        if (removed > 0)
            effect.Emit(new SpellEvent(SpellEventKind.Damage, effect.Result.Point, target.Id, removed, effect.Result.Direction));
    }

    /// <summary>一个阵位认同一棵树，保留根格和资料以识别中途换树。</summary>
    private sealed class PruneTarget(WorldTile site, Building tree)
    {
        internal Building Tree { get; } = tree;
        internal long Id { get; } = tree.data.id;
        internal HashSet<Building> Seen { get; } = new();
        internal float Travelled { get; set; }
        private WorldTile Root { get; } = tree.current_tile;
        private BuildingData Data { get; } = tree.data;

        /// <summary>原株、根格和世界许可必须仍然成立。</summary>
        internal bool Exists(WorldSpellCast world) =>
            site.building == Tree && Tree.data == Data && Tree.data.id == Id && Tree.current_tile == Root &&
            CanPrune(Tree) && world.Allows(new Vector2(site.x, site.y)) && world.Allows(new Vector2(Root.x, Root.y));
    }

    /// <summary>刃片外观使用原裁枝，接触使用原树冠和地格扫掠。</summary>
    private sealed class PruneShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        /// <summary>每份阵位单独锁定所点的实际树，不能打到中途替换的树。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var parts = targets.GetValue(cast, static _ => new());
            var aim = new ActiveAbilityTarget(null, step.Aim, attackKingdom: cast.AttackKingdom,
                worldScope: cast.Order.WorldScope);
            if (parts.TryGetValue(step.Index, out PruneTarget stored))
                return stored.Exists(cast) && CanTarget(cast.Caster, aim);
            WorldTile site = Select(cast.Caster, aim);
            if (site == null) return false;
            parts.Add(step.Index, new PruneTarget(site, site.building));
            return true;
        }

        /// <summary>只有原起点词条会跟手，自定义阵位、脚点和高空起点各自保留。</summary>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector3 hand = LaunchFrom(cast.Caster, false);
            Vector2 forward = part.Step.Aim - hand;
            part.MoveOrigin(hand, forward.sqrMagnitude > 1e-6f ? forward.normalized : part.Step.Forward);
        }

        /// <summary>每一步比较实际枝边和障碍的首个触点。</summary>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            PruneTarget target = targets.GetValue(cast, static _ => new())[part.Step.Index];
            Vector3 start = part.Frame.Position;
            if (!target.Exists(cast) || !WindPruneContact.TryTreeSection(target.Tree, false, out var branch))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, start, target.Id)));
                return SpellEventKind.None;
            }

            Vector3 end = next.Position;
            var contact = WindPruneContact.First(World.world, start, end, branch, target.Tree, cast.Order.WorldScope,
                cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, target.Seen, part.Volume.Half.x);
            target.Travelled += Vector2.Distance(start, end) * Mathf.Min(1f, contact.Fraction);
            if (contact.Fraction <= 1f)
            {
                var kind = contact.Tree ? SpellEventKind.ObjectContact :
                    contact.Restricted ? SpellEventKind.Interrupted : SpellEventKind.Obstacle;
                contacts.Add(new SpellContact(contact.Fraction,
                    new SpellEvent(kind, contact.Point, contact.Id, direction: contact.Outward)));
            }
            return SpellEventKind.None;
        }

        /// <summary>裁枝以原刃尖厚度为实际接触尺寸。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (WindPruneContact.TipRadius * WorldSpellEffects.GroundScale(frame.Size)),
                frame.Forward, true);

        /// <summary>原薄叶在实际起点聚起。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, frame.Forward, ReleaseAt * frame.Progress, false, 0f,
                    -1f, default, Vector2.zero, false, false, WorldSpellEffects.GroundScale(frame.Size));
        }

        /// <summary>按实际路程展开旧风腹和亮脊。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float travelled = world.Cast.Local != null ? frame.Age * Speed : targets.GetValue(world.Cast, static _ => new())[frame.Seed].Travelled;
            Art(world, frame.Seed).Draw(frame.Position, frame.Forward, ReleaseAt + frame.Age, true, travelled,
                -1f, default, Vector2.zero, false, false, WorldSpellEffects.GroundScale(frame.Size));
        }

        /// <summary>从挡点或枝边收束，真实削血时才播放原飞叶。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                (result.Kind & (Stops | SpellEventKind.Damage | SpellEventKind.Expired)) == 0) return;
            WindPruneDrawing art = Art(world, frame.Seed);
            targets.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out var target);
            Vector3 tip = frame.Position, contact = result.Point;
            Vector2 forward = frame.Forward, outward = result.DirectionOr(-forward);
            float clock = ReleaseAt + frame.Age, travelled = target?.Travelled ?? frame.Age * Speed;
            float size = WorldSpellEffects.GroundScale(frame.Size);
            bool pruned = result.Kind == SpellEventKind.Damage, blocked = result.Kind == SpellEventKind.Obstacle;
            world.KeepArt(frame.Seed, Recovery, age => art.Draw(tip, forward, clock + age, true, travelled, age,
                contact, outward, pruned, blocked, size));
        }

        /// <summary>每一片风复用原画层和飞叶种子。</summary>
        private static WindPruneDrawing Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new WindPruneDrawing(root, seed));
        }
    }
}
