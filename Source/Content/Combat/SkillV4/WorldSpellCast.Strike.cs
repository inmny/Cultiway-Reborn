using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>一招只从第一次实伤放出一次余劲。后续触点仍归同一法体去重。</summary>
    private StrikeFront strike;

    /// <summary>按本人的修炼境界取得余劲强度。纸张、离身器物和反射不借用本人的近战能力。</summary>
    internal static int StrikeTier(ActorExtend owner) => owner.HasCultisys<Xian>()
        ? Clamp(owner.GetCultisys<Xian>().CurrLevel - XianLevels.Jindan + 1, 0, 3) : 0;

    private void SpreadStrike(SpellInstance part, in SpellEvent result)
    {
        if (strike != null || detached || prepaidItem || PowerLevel.HasValue || reflectionCount != 0 ||
            result.Subject != SpellSubject.Actor || result.Target == 0 || part.Recipe.Contact.RepeatContacts) return;
        int tier = Local != null ? Models.StrikeTier : StrikeTier(caster.GetExtend());
        if (tier == 0) return;
        strike = new StrikeFront(this, part, result, tier);
        var context = new SpellEffectContext(runner, part, result);
        for (int step = 1; step <= 4; step++) context.Delay(StrikeFront.Travel * step / 4, strike.Sweep);
    }

    /// <summary>共用画层保留散开的刃光与地痕，不再占用人物。</summary>
    internal bool StrikeVisible => strike != null && elapsed - strike.Start < StrikeFront.Life;

    internal void DrawStrike()
    {
        if (StrikeVisible) strike.Paint(brush, elapsed - strike.Start);
    }

    /// <summary>按真实触点、出手方向和动作构造一组射线，伤害与绘制共用被墙和屏障截断的长度。</summary>
    private sealed class StrikeFront
    {
        internal const float Travel = .24f, Life = .66f;
        internal readonly float Start;
        private readonly WorldSpellCast world;
        private readonly Vector3 origin;
        private readonly Vector2 axis;
        private readonly float halfAngle, reach;
        private readonly Vector3[] rays;
        private readonly float[] stops;
        private readonly ActorActionId motion;
        private readonly SpellSourceRuntime.Ink ink;
        private readonly long initial;
        private int step;

        internal StrikeFront(WorldSpellCast cast, SpellInstance part, in SpellEvent result, int tier)
        {
            world = cast;
            Start = cast.elapsed;
            initial = result.Target;
            motion = part.Recipe.ActorAction.Value;
            ink = SpellSourceRuntime.Palette(part.Recipe.Material);
            origin = new Vector3(result.Point.x, result.Point.y, Clamp(result.Point.z, .32f, 1.1f));
            axis = part.Recipe.StrikesBehind ? -part.Frame.Forward.normalized : part.Frame.Forward.normalized;
            if (axis.sqrMagnitude < .01f) axis = result.DirectionOr(Vector2.right).normalized;
            (halfAngle, reach) = motion switch
            {
                ActorActionId.Thrust => (.32f, 3.7f + 2.05f * tier),
                ActorActionId.Slash => (1.47f, 2.25f + 1.55f * tier),
                ActorActionId.Heavy => (PI, 1.65f + 1.28f * tier),
                _ => (.92f, 2.6f + 1.6f * tier)
            };
            int count = Clamp(CeilToInt(halfAngle * reach * 3f), 12, 56);
            rays = new Vector3[count + 1];
            stops = new float[count + 1];
            Vector2 side = Vector2.Perpendicular(axis);
            for (int i = 0; i <= count; i++)
            {
                float u = 2f * i / count - 1f;
                float angle = halfAngle * u;
                rays[i] = axis * Cos(angle) + side * Sin(angle);
                float length = motion switch
                {
                    ActorActionId.Heavy => reach * (.95f + .05f * Cos(angle * 9f)),
                    ActorActionId.Thrust => reach * (1f - .58f * Abs(u)),
                    _ => reach * (1f - .24f * u * u)
                };
                stops[i] = Limit(rays[i], length);
            }
        }

        /// <summary>沿横向冲击的实际高度检查地形和两种战斗屏障，不对同一屏障重复施加伤害。</summary>
        private float Limit(Vector3 ray, float distance)
        {
            Vector3 end = origin + ray * distance;
            float at = FindFlightWall(new SpellFlightSegment(origin, end), .12f, world);
            if (world.Local != null)
            {
                if (world.Opponent != null && world.Opponent.runner.FindBarrier(origin, end, .1f, out _, out float block))
                    at = Min(at, block);
            }
            else
            {
                var caster = world.Caster;
                var kingdom = world.AttackKingdom ?? caster.kingdom;
                if (FindBarrier(caster, caster.id, kingdom, origin, end, .1f, out var hit)) at = Min(at, hit.Fraction);
                var start = new AbilityCapsule(0, origin, origin, .1f, null);
                var finish = new AbilityCapsule(0, end, end, .1f, null);
                if (ConstructedAbilityService.TryClipCrossBlades(start, finish, kingdom, caster.id, out float block, out _))
                    at = Min(at, block);
            }
            return at <= 1f ? Max(0f, at * distance - .2f) : distance;
        }

        /// <summary>分段查询波前经过时的敌人，沿用原术的接触、减伤、护盾和后招。</summary>
        internal void Sweep(SpellEffectContext context)
        {
            float inner = reach * step / 4f;
            float outer = reach * ++step / 4f;
            if (world.Local != null)
            {
                foreach (var target in world.LocalTargets(origin, outer)) Touch(target.Id, target.Foot, 1f);
            }
            else
            {
                var caster = world.Caster;
                var enemies = new CombatTargeting.CastEnemies(caster.id, world.AttackKingdom ?? caster.kingdom);
                foreach (Actor target in CombatTargeting.EnemiesAround(origin, outer, enemies))
                    Touch(target.id, SpatialActorPose.Foot(target), SpatialActorPose.Height(target));
            }

            void Touch(long id, Vector3 foot, float height)
            {
                if (id == initial || context.Part.HasTouched(id) || foot.z > origin.z + .45f ||
                    foot.z + height < origin.z - .45f) return;
                Vector2 delta = foot - origin;
                float distance = delta.magnitude;
                if (distance < inner || distance > outer) return;
                float angle = Vector2.SignedAngle(axis, delta) * Deg2Rad;
                if (Abs(angle) > halfAngle) return;
                int slot = RoundToInt((angle / halfAngle + 1f) * .5f * (stops.Length - 1));
                Vector2 direction = distance < .001f ? axis : delta / distance;
                if (distance > stops[slot] || Limit(direction, distance) < distance) return;
                Vector3 point = new(foot.x, foot.y, origin.z);
                var touch = new SpellEvent(SpellEventKind.Actor, point, id, direction: direction, recipientFoot: foot);
                if (context.Part.AcceptContact(touch)) context.Emit(touch);
            }
        }

        /// <summary>亮锋随实际波面前进，刃背、分叉电光和碎屑依次退去。</summary>
        internal void Paint(WorldSpellBrush brush, float age)
        {
            float advance = Clamp01(age / Travel), tail = Clamp01((age - Travel) / (Life - Travel));
            float fade = 1f - tail, edge = fade * fade;
            var ground = brush.BehindActors;
            Vector3 previous = default, inner = default, trailing = default;
            for (int i = 0; i < rays.Length; i++)
            {
                float span = Min(stops[i], reach * advance);
                float u = (float)i / (rays.Length - 1);
                float noise = Sin(i * 67.7f + initial % 37);
                float lift = motion switch
                {
                    ActorActionId.Slash => .6f * Sin(u * PI) + .52f * (u - .5f),
                    ActorActionId.Heavy => -.22f + .14f * noise,
                    ActorActionId.Thrust => .18f * Sin(PI * u),
                    _ => .24f * noise
                };
                Vector3 ray = rays[i];
                Vector3 tip = origin + ray * span + Vector3.forward * (lift * advance + tail * .38f);
                if (span > .1f && i != 0 && (tip - previous).sqrMagnitude < 2.4f)
                {
                    float weight = motion == ActorActionId.Heavy ? 1f : .35f + .65f * Sin(PI * u);
                    float belly = Sin(PI * u) * Min(1f, span * .45f);
                    Vector3 back = tip - ray * (.68f * belly);
                    Vector3 curl = back - ray * (belly * (.32f + u * .75f)) + Vector3.forward * (.46f * belly);
                    if (motion == ActorActionId.Slash)
                    {
                        // 多层收尖的月牙，刃背略迟，扫出的方向沿弧面转亮。
                        float gleam = Clamp01(1f - Abs(u - advance * 1.18f + .1f) * 3f);
                        ground.Line(inner, back, .62f * weight, ink.Deep, .72f * edge);
                        ground.Line(Vector3.Lerp(previous, inner, .45f), Vector3.Lerp(tip, back, .45f),
                            .72f * weight, ink.Face, .87f * edge);
                        brush.Line(trailing, curl, .16f * weight, ink.Ridge, fade * (.68f + .3f * gleam));
                        brush.Line(inner, back, .1f * weight, ink.Wisp, edge * .8f);
                        brush.Line(previous, tip, (.43f + gleam * .19f) * weight, ink.Ridge, edge);
                    }
                    else if (motion != ActorActionId.Heavy)
                        ground.Line(previous, tip, .51f * weight, ink.Face, .85f * edge);
                    brush.Line(previous, tip, .21f * weight, ink.Wisp, edge);
                    brush.Line(previous, tip, .09f, ink.Flash, edge);
                    inner = back;
                    trailing = curl;
                }
                else
                {
                    inner = tip;
                    trailing = tip;
                }
                previous = tip;
                if (span <= .12f || i % 2 != 0) continue;
                if (motion == ActorActionId.Slash)
                {
                    var tangent = new Vector3(-ray.y, ray.x, .25f);
                    var chip = tip - ray * Min(span, (.8f + .7f * noise) * fade) + tangent * (tail * noise);
                    brush.Line(chip, chip + tangent * (.53f + .37f * noise) * fade, .095f, ink.Wisp, fade);
                    brush.Disc(chip, new Vector2(.09f, .055f) * fade, ink.Flash, fade);
                    if (noise < .42f) continue;
                }
                var trail = tip - ray * Min(span, (1.1f + .72f * noise) * fade);
                var groundTip = new Vector3(tip.x, tip.y, .03f);
                var split = groundTip - ray * Min(span, .64f + .3f * noise);
                ground.Line(split, groundTip, .24f, ink.Deep, .82f * fade);
                ground.Line(split, groundTip, .09f, ink.Ridge, fade);
                if (motion == ActorActionId.Slash) continue;
                if (motion == ActorActionId.Thrust)
                {
                    trail = Vector3.Lerp(origin, tip, tail * .88f);
                    if (i == (rays.Length - 1) / 2)
                    {
                        brush.Line(trail, tip, .36f * fade, ink.Wisp, edge);
                        brush.Line(trail, tip, .15f * fade, ink.Flash, edge);
                    }
                }
                if (motion == ActorActionId.Heavy)
                {
                    Vector3 joint = groundTip - ray * (span * .51f) + Vector3.forward * .04f;
                    Vector3 bend = joint + new Vector3(-ray.y, ray.x, 0f) * (.31f * noise);
                    Vector3 root = groundTip - ray * span;
                    ground.Line(root, bend, .22f, ink.Deep, fade);
                    ground.Line(bend, split, .16f, ink.Deep, fade);
                    ground.Line(joint, split, .08f, ink.Wisp, edge);
                    Vector3 stone = groundTip + Vector3.forward * ((1.3f + .6f * noise) * 4f * tail * fade);
                    ground.Disc(groundTip, new Vector2(.46f, .25f), ink.Belly, .61f * fade);
                    brush.Disc(stone, new Vector2(.16f, .21f) * fade, ink.Face, fade);
                    brush.Line(stone, stone + Vector3.forward * (.15f * fade), .08f, ink.Ridge, fade);
                }
                else
                {
                    if (motion == ActorActionId.PalmPush) trail = Vector3.Lerp(origin, tip, .16f + .72f * tail);
                    var mid = (tip + trail) * .5f + Vector3.forward * (.42f * noise * fade);
                    ground.Line(trail, mid, .24f, ink.Face, .75f * fade);
                    brush.Line(trail, mid, .07f, ink.Wisp, fade);
                    brush.Line(mid, tip, .11f, ink.Ridge, fade);
                    var spark = trail + Vector3.forward * (.36f + tail * (1.1f + noise));
                    brush.Disc(spark, new Vector2(.08f, .14f) * fade, ink.Flash, fade);
                }
            }
        }
    }
}
