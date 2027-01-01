using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaterLashCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>水鞭沿实际阵位移动原水带，只交付鞭梢第一次触身的位置。</summary>
internal static class WaterLashV4
{
    private const float SampleStep = 1f / 90f;
    private const SpellEventKind Stop = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, LashState>> casts = new();

    /// <summary>手边甩鞭保留原轨迹，其他路线词条可以移动鞭根。</summary>
    internal static SpellRecipe Recipe { get; } = new(new LashShape())
    {
        Gesture = SpellGesture.Lash,
        Origin = AtFeet,
        Windup = Windup,
        Duration = Swing,
        Contact = new ContactRule(Stop, Stop),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water)],
    };

    /// <summary>由蓄势中的原版人物提供脚点，调动全鞭的词条仍用各自起点。</summary>
    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => aim.Source;

    /// <summary>本阵位的原版人物身份和水带连续扫掠状态。</summary>
    private sealed class LashState(Actor recipient, float lift)
    {
        internal Actor Target { get; } = recipient;
        internal long Id { get; } = recipient?.id ?? 0;
        internal ActorData Identity { get; } = recipient?.data;
        internal float Lift { get; } = lift;
        internal float Reach { get; set; }
        internal AbilityCapsule Body { get; set; }
        internal WaterLashPath Path = new();
        internal WaterLashPath NextPath = new();
        internal WaterLashPath Picture { get; } = new();

        internal bool CanReach(WorldSpellCast cast) =>
            Target.data == Identity && Target.data.id == Id && World.world.units.get(Id) == Target &&
            CanTarget(cast.Caster, new ActiveAbilityTarget(Target, Target.current_position,
                attackKingdom: cast.AttackKingdom, worldScope: cast.Order.WorldScope));

        internal void Aim(Vector3 origin)
        {
            Reach = Mathf.Max(.09f, Vector2.Distance(Target.current_position, origin));
            Body = BodyOf(Target);
        }
    }

    /// <summary>绘制和扫掠都从原水鞭的同一弯曲水带读取数据。</summary>
    private sealed class LashShape : SpellShape, IInkRim, IWorldSpellLaunch, IWorldSpellPlacement, IWorldSpellContacts, ISpellPartArt
    {
        public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
        {
            var state=State(cast,frame.Seed);
            Sample(state.Picture,state,frame.Position,frame.Forward,frame.Progress,frame.Size,preparing);
            for(int i=0;i<=state.Picture.Last;i++)path.Push(state.Picture.Points[i]);
        }

        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            casts.GetValue(cast, static _ => new())[part.Step.Index] = new LashState(null, cast.BodyHeight * .52f)
                { Reach = Vector2.Distance(part.Step.Origin, part.Step.Aim) };

        /// <summary>保留原指定目标；重复施放也只认同一个原版人物。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var parts = casts.GetValue(cast, static _ => new());
            if (parts.TryGetValue(step.Index, out LashState existing)) return existing.CanReach(cast);
            Actor target = World.world.units.get(step.TargetId);
            if (target?.data == null) return false;
            var state = new LashState(target, cast.BodyHeight * .52f);
            if (!state.CanReach(cast)) return false;
            state.Aim(step.Origin);
            parts.Add(step.Index, state);
            return true;
        }

        /// <summary>蓄势时留住原选敌的实际身位，原鞭根跟随施术者脚点。</summary>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            LashState state = State(cast, part.Step.Index);
            if (!state.CanReach(cast)) return;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFeet)
            {
                Vector3 foot = cast.Foot;
                Vector2 axis = state.Target.current_position - (Vector2)foot;
                part.MoveOrigin(foot, axis.sqrMagnitude > 1e-6f ? axis.normalized : part.Step.Forward);
            }
            state.Aim(part.Step.Origin);
        }

        /// <summary>以原来小步长比对墙和最后两段的实际触身，墙先到就裁掉水带。</summary>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            LashState state = State(cast, part.Step.Index);
            SpellFrame before = part.Frame;
            if (!state.CanReach(cast))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, before.Position, state.Id)));
                return SpellEventKind.None;
            }

            AbilityCapsule body = BodyOf(state.Target), previousBody = state.Body;
            int count = Mathf.Max(1, Mathf.CeilToInt((next.Age - before.Age) / SampleStep));
            Sample(state.Path, state, before.Position, before.Forward, before.Progress, before.Size, false);
            for (int index = 1; index <= count; index++)
            {
                float from = (index - 1f) / count, until = (float)index / count;
                Vector3 point = Vector3.Lerp(before.Position, next.Position, until);
                Vector2 direction = Vector2.Lerp(before.Forward, next.Forward, until).normalized;
                Sample(state.NextPath, state, point, direction, Mathf.Lerp(before.Progress, next.Progress, until),
                    Vector3.Lerp(before.Size, next.Size, until), false);

                AbilityCapsule nextBody = state.Body.At(body, until);
                bool hit = state.Path.TryHit(state.NextPath, previousBody, nextBody, out var touch);
                bool block = state.Path.TryBlock(state.NextPath, World.world, cast.Order.WorldScope,
                    hit ? touch.Fraction : 1f, out var wall);
                if (hit || block)
                {
                    var first = block ? wall : touch;
                    state.Path.StopAt(state.NextPath, first);
                    Vector2 tangent = state.Path.Tip - state.Path.Points[state.Path.Last - 1];
                    var kind = block ? SpellEventKind.Obstacle : SpellEventKind.Actor;
                    contacts.Add(new SpellContact(Mathf.Lerp(from, until, first.Fraction),
                        new SpellEvent(kind, first.Point, block ? 0 : state.Id, direction: tangent.normalized)));
                    return SpellEventKind.None;
                }
                (state.Path, state.NextPath) = (state.NextPath, state.Path);
                previousBody = nextBody;
            }
            state.Body = body;
            return SpellEventKind.None;
        }

        /// <summary>外层装饰围着水带的预计跨度，实际接触仍取原鞭梢。</summary>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float length = Mathf.Max(.20f, Vector2.Distance(frame.Position, frame.Aim) * .5f);
            return new SpellVolume(frame.Position + (Vector3)(frame.Forward * length),
                new Vector3(.65f * frame.Size.x, length, .24f * frame.Size.z), frame.Forward, false);
        }

        /// <summary>在实际鞭根处画原收带动作。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            LashState state = State(world.Cast, frame.Seed);
            Sample(state.Picture, state, frame.Position, frame.Forward, frame.Progress, frame.Size, true);
            Art(world, frame).Draw(state.Picture, Windup * frame.Progress, -1f, false, default, frame.Forward);
        }

        /// <summary>同一根水带的鞭身、梢尖和足下水影随轨迹转动。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            LashState state = State(world.Cast, frame.Seed);
            Sample(state.Picture, state, frame.Position, frame.Forward, frame.Progress, frame.Size, false);
            Art(world, frame).Draw(state.Picture, Windup + Swing * frame.Progress, -1f, false, default, frame.Forward);
        }

        /// <summary>命中、遇墙或空挥都沿原来的水鞭和真实停点收梢。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stop | SpellEventKind.Expired)) == 0) return;
            LashState state = State(world.Cast, frame.Seed);
            bool hit = result.Kind == SpellEventKind.Actor, clipped = hit || result.Kind == SpellEventKind.Obstacle;
            if (!clipped || world.Cast.Local != null) Sample(state.Path, state, frame.Position, frame.Forward, frame.Progress, frame.Size, false);
            WaterLashDrawing art = Art(world, frame);
            float clock = Windup + Swing * frame.Progress;
            Vector3 point = result.Point;
            Vector2 direction = result.DirectionOr(frame.Forward);
            world.KeepArt(frame.Seed, hit ? Fade : Recoil, age =>
                art.Draw(state.Path, clock + age, clock, hit, point, direction));
        }

        private static LashState State(WorldSpellCast world, int part) => casts.GetValue(world, static _ => new())[part];

        private static void Sample(WaterLashPath path, LashState state, Vector3 foot, Vector2 forward,
            float progress, Vector3 size, bool gathering)
        {
            path.WidthScale = WorldSpellEffects.GroundScale(size);
            path.Sample(foot, state.Lift * size.z, forward, state.Reach,
                gathering ? Windup * progress : Windup + Swing * progress);
        }

        private static WaterLashDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 direction = frame.Forward;
            return world.UseArt(frame.Seed, root => new WaterLashDrawing(root, seed, direction, default));
        }
    }
}
