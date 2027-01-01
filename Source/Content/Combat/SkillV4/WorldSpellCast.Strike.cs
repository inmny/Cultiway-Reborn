using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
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

    /// <summary>给实际波前和演武取景共用的最大展开角与距离。</summary>
    internal static (float HalfAngle, float Reach) StrikeExtent(ActorActionId motion, int tier, float scale = 1f)
    {
        var (angle, reach) = BaseStrikeExtent(motion, tier);
        // 原余劲已经包括境界增益，仅把额外聚势的部分折入有效距离。
        return (angle, reach * Sqrt(scale));
    }

    private static (float HalfAngle, float Reach) BaseStrikeExtent(ActorActionId motion, int tier) =>
        motion switch
        {
            ActorActionId.Thrust => (.32f, 3.7f + 2.05f * tier),
            ActorActionId.Slash => (1.47f, 2.25f + 1.55f * tier),
            ActorActionId.Heavy => (PI, 1.65f + 1.28f * tier),
            _ => (.92f, 2.6f + 1.6f * tier)
        };

    private void SpreadStrike(SpellInstance part, in SpellEvent result)
    {
        if (strike != null || detached || prepaidItem || PowerLevel.HasValue || reflectionCount != 0 ||
            result.Subject != SpellSubject.Actor || result.Target == 0 || part.Recipe.Contact.RepeatContacts) return;
        int tier = Local != null ? Models.StrikeTier : StrikeTier(caster.GetExtend());
        if (tier == 0) return;
        strike = new StrikeFront(this, part, result, tier);
        strike.Advance(0f);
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
        // 一段的两端分处墙边和开阔地时，沿两侧各自推进，禁止跨过遮挡连成长刃。
        private readonly bool[] breaks;
        private readonly ActorActionId motion;
        private readonly SpellSourceRuntime.Ink ink;
        private readonly float sweep;
        private readonly long initial;
        /// <summary>余劲和原招共用触碰记录，受击画面只在原招处回放一次。</summary>
        private readonly SpellInstance source;
        private readonly HashSet<long> secondary = new();
        /// <summary>上一拍脚点用于相对运动扫掠。只缓存这次余劲附近的候选。</summary>
        private readonly Dictionary<long, Vector3> previousFeet = new();
        /// <summary>与画面亮锋共用的相邻两帧，最后一次到达的短边不继续伤人。</summary>
        private Vector3[] previous, front;
        private float advanced = -1f;

        internal bool IsSecondary(SpellInstance part, in SpellEvent result) => part == source &&
            result.Subject == SpellSubject.Actor && secondary.Contains(result.Target);

        internal StrikeFront(WorldSpellCast cast, SpellInstance part, in SpellEvent result, int tier)
        {
            world = cast;
            source = part;
            Start = cast.elapsed;
            initial = result.Target;
            motion = part.Recipe.ActorAction.Value;
            var light=SpellSourceRuntime.Palette(part.Recipe.Material);
            if(part.Recipe.Shape is BeatShape beat)
                sweep=beat.ContactSweep(part.Frame,light,out ink);
            else ink=light;
            origin = new Vector3(result.Point.x, result.Point.y, Clamp(result.Point.z, .32f, 1.1f));
            // 横斩的接触冲量沿刃面切线，交刃还会同时报告两条不同轴线。
            // 保留整招的正面。折转、背击等单向出力则沿命中这一段继续传播。
            Vector2 facing = part.Recipe.StrikeDirection(part.Step.Forward);
            axis = motion == ActorActionId.Slash ? facing : result.DirectionOr(facing);
            (halfAngle, reach) = StrikeExtent(motion, tier, part.Recipe.Concentration.x);
            // 偶数段保证窄锋在正中有采样点，避免奇数分段削掉尖端。
            int count = 2 * Clamp(CeilToInt(halfAngle * reach * 1.5f), 6, 28);
            front = new Vector3[count + 1];
            previous = new Vector3[count + 1];
            rays = new Vector3[count + 1];
            stops = new float[count + 1];
            breaks = new bool[count + 1];
            float previousLoss = 0f;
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
                float loss = length - stops[i];
                breaks[i] = i > 0 && Abs(loss - previousLoss) > .65f;
                previousLoss = loss;
                front[i] = origin;
            }
        }

        /// <summary>沿横向冲击的实际高度检查地形和两种战斗屏障，不对同一屏障重复施加伤害。</summary>
        private float Limit(Vector3 ray, float distance)
        {
            Vector3 end = origin + ray * distance;
            float at = FindFlightWall(new SpellFlightSegment(origin, end), .12f, world);
            if (world.FindScreen(origin, end, .1f, out var hit)) at = Min(at, hit.Fraction);
            if (world.Local == null)
            {
                var caster = world.Caster;
                var kingdom = world.AttackKingdom ?? caster.kingdom;
                var start = new AbilityCapsule(0, origin, origin, .1f, null);
                var finish = new AbilityCapsule(0, end, end, .1f, null);
                if (ActionSimulation.TryClipCrossBlades(start, finish, kingdom, caster.id, out float block, out _))
                    at = Min(at, block);
            }
            return at <= 1f ? Max(0f, at * distance - .2f) : distance;
        }

        /// <summary>用同一组世界坐标逐拍推进画面和碰撞。启动拍只记录脚点。</summary>
        internal void Advance(float age)
        {
            float distance = reach * Clamp01(age / Travel);
            if (distance <= advanced) return;
            float inner = Max(0f, advanced);
            advanced = distance;
            (previous, front) = (front, previous);
            for (int i = 0; i < rays.Length; i++)
                front[i] = origin + rays[i] * Min(stops[i], distance);

            if (world.Local != null)
            {
                foreach (var target in world.LocalTargets(origin, reach + 2f))
                    Touch(target.Id, target.Foot, 1f, inner);
                return;
            }
            var caster = world.Caster;
            var enemies = new CombatTargeting.CastEnemies(caster.id, world.AttackKingdom ?? caster.kingdom);
            foreach (var target in CombatTargeting.CandidateChunks(origin, reach + 2f))
            {
                if (target == null || target.isRekt() || source.HasTouched(target.id)) continue;
                float range = reach + 2f;
                if ((target.current_position - (Vector2)origin).sqrMagnitude > range * range || !enemies.Matches(target)) continue;
                Touch(target.id, SpatialActorPose.Foot(target), SpatialActorPose.Height(target), inner);
            }
        }

        /// <summary>人物胶囊与有厚度的亮锋一起扫掠。只对相交的短段细查，复核实际挡点。</summary>
        private void Touch(long id, Vector3 foot, float height, float inner)
        {
            if (id == initial || source.HasTouched(id)) return;
            if (!previousFeet.TryGetValue(id, out Vector3 before)) before = foot;
            previousFeet[id] = foot;
            if (advanced == 0f) return;
            var body = ActorHitBoundary.Create(foot, height, default);
            var start = ActorHitBoundary.Create(before, height, default);
            const float half = .15f;
            float margin = body.Radius + half + Vector2.Distance(before, foot);
            float distance = Vector2.Distance(origin, foot);
            if (distance > advanced + margin || distance + margin < inner) return;
            Bounds area = AbilityContactIndex.Swept(start, body);
            float earliest = float.PositiveInfinity;
            Vector3 impact = default;
            for (int i = 1; i < front.Length; i++)
            {
                if (Separated(i))
                {
                    Sweep(i - 1, i - 1);
                    Sweep(i, i);
                }
                else Sweep(i - 1, i);
            }

            void Sweep(int left, int right)
            {
                if (inner >= Max(stops[left], stops[right])) return;
                var from = new AbilityCapsule(0, previous[left], previous[right], half, null);
                var to = new AbilityCapsule(0, front[left], front[right], half, null);
                if (!area.Intersects(AbilityContactIndex.Swept(from, to)) ||
                    !AbilityPairSweep.Find(from, to, start, body, out float at, out Vector3 point, out _) || at >= earliest) return;
                earliest = at;
                impact = point;
            }
            if (earliest > 1f) return;
            Vector3 atContact = Vector3.Lerp(before, foot, earliest);
            Vector2 delta = atContact - origin;
            float length = delta.magnitude;
            Vector2 direction = length > .001f ? delta / length : axis;
            if (length > .001f && Limit(direction, length) < length) return;
            var touch = new SpellEvent(SpellEventKind.Actor, impact, id, direction: direction, recipientFoot: atContact);
            if (!source.AcceptContact(touch)) return;
            secondary.Add(id);
            world.runner.Emit(source, touch);
        }

        private bool Separated(int i) => breaks[i] && advanced > Min(stops[i - 1], stops[i]) + .3f;

        /// <summary>亮锋随实际波面前进，刃背、分叉电光和碎屑依次退去。</summary>
        internal void Paint(WorldSpellBrush brush, float age)
        {
            float advance = Clamp01(age / Travel), tail = Clamp01((age - Travel) / (Life - Travel));
            float fade = 1f - tail, edge = fade * fade;
            var ground = brush.BehindActors;
            var colors = source.Recipe.Shape is BeatShape ? ink.Pigment : SpellSkin.For(source.Recipe.Material).Color;
            Vector3 priorTip = default, inner = default, trailing = default;
            for (int i = 0; i < rays.Length; i++)
            {
                float span = Min(stops[i], advanced);
                float u = (float)i / (rays.Length - 1);
                float noise = Sin(i * 67.7f + initial % 37);
                Vector3 ray = rays[i];
                // 亮锋沿真实接触高度，翘起的刃背和碎屑只在内侧展开。
                Vector3 tip = front[i];
                if (span > .1f && i != 0 && !Separated(i) && stops[i - 1] > .1f)
                {
                    float weight = motion == ActorActionId.Heavy ? 1f : .35f + .65f * Sin(PI * u);
                    float belly = Sin(PI * u) * Min(1f, span * .45f);
                    Vector3 back = tip - ray * (.68f * belly) + Vector3.forward * (.16f * belly);
                    float flow = sweep<0?1-u:u;
                    Vector3 curl = back - ray * (belly * (.32f + flow * .75f))
                        + Vector3.forward * ((.46f+.23f*sweep*(2*u-1))*belly);
                    Vector3 floor = new(tip.x, tip.y, .025f);
                    Vector3 priorFloor = new(priorTip.x, priorTip.y, .025f);
                    ground.Line(priorFloor, floor, .22f, ink.Deep, .68f * edge);
                    ground.Line(priorFloor, floor, .08f, ink.Face, .83f * edge);
                    if (motion == ActorActionId.Slash)
                    {
                        // 多层收尖的月牙，刃背略迟，扫出的方向沿弧面转亮。
                        float gleam = Clamp01(1f - Abs(flow - advance * 1.18f + .1f) * 3f);
                        ground.Line(inner, back, .62f * weight, ink.Deep, .72f * edge);
                        ground.Line(Vector3.Lerp(priorTip, inner, .45f), Vector3.Lerp(tip, back, .45f),
                            .72f * weight, ink.Face, .87f * edge);
                        brush.Line(trailing, curl, .16f * weight, ink.Ridge, fade * (.68f + .3f * gleam));
                        brush.Line(inner, back, .1f * weight, ink.Wisp, edge * .8f);
                        brush.Line(priorTip, tip, (.43f + gleam * .19f) * weight, ink.Ridge, edge);
                    }
                    else if (motion == ActorActionId.Heavy)
                    {
                        var start = InkPose.Project(priorTip);
                        var inward = -(Vector2)ray * Min(span, .86f);
                        brush.Paint(InkPatterns.Breaker, new(start, InkPose.Project(tip) - start, inward,
                            age, tail, reach, brush.Seed + i), colors, 1.1f);
                    }
                    else ground.Line(priorTip, tip, .51f * weight, ink.Face, .85f * edge);
                    brush.Line(priorTip, tip, .21f * weight, ink.Wisp, edge);
                    brush.Line(priorTip, tip, .09f, ink.Flash, edge);
                    inner = back;
                    trailing = curl;
                }
                else
                {
                    if (span > .1f && Separated(i)) brush.Disc(tip, new Vector2(.12f, .08f), ink.Wisp, edge);
                    inner = tip;
                    trailing = tip;
                }
                priorTip = tip;
                if (span <= .12f || i % 2 != 0) continue;
                if (motion == ActorActionId.Slash)
                {
                    var tangent = new Vector3(-ray.y, ray.x, .25f);
                    var chip = tip - ray * Min(span, (.8f + .7f * noise) * fade) + tangent * (tail * noise);
                    brush.Line(chip, chip + tangent * (.53f + .37f * noise) * fade, .095f, ink.Wisp, fade);
                    brush.Disc(chip, new Vector2(.09f, .055f) * fade, ink.Flash, fade);
                    if (noise < .42f) continue;
                }
                if (motion == ActorActionId.Heavy) continue;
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
                if (motion == ActorActionId.PalmPush)
                {
                    // 每缕余劲只照亮锋后的一小段。沿同一条实测射线向内折，不越过墙或挡面。
                    float length = Min(span, (1.23f + .81f * noise) * fade);
                    var bend = tip - ray * (.47f * length) + Vector3.forward * (.29f * length);
                    var root = tip - ray * length;
                    brush.Line(root, bend, .14f, ink.Ridge, edge * .79f);
                    brush.Line(bend, tip, .093f, ink.Flash, edge);
                    if (noise > .23f)
                        brush.Line(bend, root + Vector3.forward * (.51f * length), .076f, ink.Wisp, fade);
                    continue;
                }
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
