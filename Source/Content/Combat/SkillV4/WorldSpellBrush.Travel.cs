using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush
{
    /// <summary>同一次施放的连续步法可以同时看到上一段收势与下一段起势。</summary>
    private List<TravelTrace> traces;

    /// <summary>部件通过起手检查后才建立脚迹，连续蓄势时复用。</summary>
    internal void PrepareTravel(SpellInstance part, StepKind step)
    {
        traces ??= new List<TravelTrace>(2);
        foreach (var trace in traces)
            if (trace.Part == part) return;
        traces.Add(new TravelTrace(this, part, step));
    }

    /// <summary>只认本段的出发、搭索、落脚和中断。</summary>
    internal void ObserveTravel(SpellInstance part, in SpellEvent result)
    {
        if (traces == null) return;
        foreach (var trace in traces)
            if (trace.Part == part) trace.Observe(result);
    }

    /// <summary>在人物后方画主色块，前景留给少量飞沫与刃光。</summary>
    private void DrawTravel()
    {
        if (traces == null) return;
        for (int i = traces.Count - 1; i >= 0; i--)
            if (!traces[i].Draw()) traces.RemoveAt(i);
    }

    /// <summary>身法经过的真实世界坐标。收势以后只重画本段末尾，不再追随人物。</summary>
    private sealed class TravelTrace(WorldSpellBrush brush, SpellInstance part, StepKind kind)
    {
        /// <summary>每个阵位单独保存，避免后续位移把上一段拉长。</summary>
        internal SpellInstance Part { get; } = part;
        /// <summary>取自成品的材质明暗和可见宽度。</summary>
        private readonly SpellSourceRuntime.Ink ink = part.Recipe.Material == SpellV4Decorations.Wind
            ? new("#12304c", "#146589", "#1bc7c0", "#70ffdf", "#afffed", "#ffffff")
            : SpellSourceRuntime.Palette(part.Recipe.Material);
        private readonly float scale = Clamp(1.24f * Sqrt(part.Recipe.ArtScale), 1.24f, 1.85f);
        /// <summary>画布提交时复制顶点，重复使用同一块轮廓缓冲。</summary>
        private readonly Vector2[] outline = new Vector2[8];
        /// <summary>采样只保留近一段路，包含沿途的真实离地高度。</summary>
        private readonly List<Vector3> path = new(16);
        private Vector3 anchor;
        private float release = -1f, end = -1f;
        private bool pinned, landed;
        private Vector3 Axis => (Vector3)Part.Step.Forward;
        private Vector3 Side => (Vector3)Vector2.Perpendicular(Part.Step.Forward);
        private Vector3 Start => Part.Step.Origin;

        /// <summary>虚步可能同拍离开和抵达。踏浪触水仍在途中，鱼跃入水已结束。</summary>
        internal void Observe(in SpellEvent hit)
        {
            if (end >= 0f) return;
            switch (hit.Kind)
            {
                case SpellEventKind.Released:
                    release = brush.Clock;
                    path.Add(Start);
                    return;
                case SpellEventKind.Ground when kind == StepKind.Grapple:
                    anchor = hit.Point;
                    pinned = true;
                    return;
                // 跳跃先报告触地，抵达可能在同一拍，也可能因途中受阻而缺席。
                case SpellEventKind.Ground when kind is StepKind.Thunder or StepKind.Stone:
                case SpellEventKind.WaterReached when kind == StepKind.Fish:
                case SpellEventKind.Arrived:
                    landed = true;
                    break;
                case SpellEventKind.Obstacle when kind == StepKind.Stone:
                    // 跃岩撞上障碍后还会从实际高度下落。
                    return;
                case SpellEventKind.Obstacle:
                case SpellEventKind.Interrupted:
                case SpellEventKind.Expired:
                    break;
                default:
                    return;
            }
            end = brush.Clock;
            if (release >= 0f && (landed || hit.Kind == SpellEventKind.Obstacle))
                Sample(hit.Point);
        }

        /// <summary>保留最后五格左右，静止的蓄力和挂索等待不增加采样。</summary>
        private void Sample(Vector3 foot)
        {
            if ((path[^1] - foot).sqrMagnitude < .0001f) return;
            path.Add(foot);
            while (path.Count > 2 && (path.Count > 24 || (foot - path[1]).sqrMagnitude > 25f)) path.RemoveAt(0);
        }

        /// <summary>先读脚点和生效时刻，再画逐渐追上人物的残迹，最后按抵达结果收势。</summary>
        internal bool Draw()
        {
            float now = brush.Clock;
            if (end < 0f && Part.Ended) end = now;
            if (release < 0f)
            {
                if (end >= 0f) return false;
                float load = InverseLerp(Part.PreparationAt, Part.Step.Start, now - Part.PausedSeconds);
                if (kind == StepKind.Void) Rift(Start, .32f + load * .68f, false);
                else Lift(Start, .52f + .48f * load, 0f);
                return true;
            }
            float age = now - release;
            float tail = end < 0f ? 0f : Clamp01((now - end) / .38f);
            if (tail >= 1f) return false;
            if (end < 0f) Sample(brush.Cast.Foot);
            Vector3 foot = path[^1];
            if (kind == StepKind.Void)
            {
                Rift(Start, 1f - Clamp01(age / .28f), false);
                if (landed) Rift(foot, (1f - tail * tail) * (.8f + .2f * Sin(PI * tail)), true);
                return true;
            }
            float fade = 1f - tail * tail;
            float launch = Clamp01(age / .39f);
            if (launch < 1f) Lift(Start, 1f - launch, launch);
            if (kind == StepKind.Grapple && end < 0f) Tether(foot, age);
            if (path.Count > 1 && tail < .82f) Wake(foot, tail / .82f);
            if (landed) Land(foot, tail, fade);
            return true;
        }

        /// <summary>一片弯曲的羽锋。两条弧线共用尖端，明面贴向外缘，内侧露出暗色厚度。</summary>
        private void Plume(Vector3 root, Vector3 bend, Vector3 tip, float width, float opacity, bool front = false)
        {
            if (opacity < .025f) return;
            Vector2 a = brush.Pixel(root), b = brush.Pixel(bend), c = brush.Pixel(tip);
            var normal = Vector2.Perpendicular((c - a).normalized) * (width * Density * scale);
            var layer = front ? brush.canvas : brush.RearSurface;
            Vector2 left = (a + b) * .5f, right = (b + c) * .5f;
            Vector2 centre = (left + right) * .5f;
            var near = (a + 2f * left + centre) * .25f;
            var far = (centre + 2f * right + c) * .25f;
            void Fill(float low, float high, string color, float strength)
            {
                outline[0] = a;
                outline[1] = near + normal * (low * .52f);
                outline[2] = centre + normal * low;
                outline[3] = far + normal * (low * .74f);
                outline[4] = c;
                outline[5] = far + normal * (high * .74f);
                outline[6] = centre + normal * high;
                outline[7] = near + normal * (high * .52f);
                layer.Poly(color, opacity * strength, outline);
            }
            Fill(-1f, 1f, ink.Deep, .91f);
            Fill(-.67f, .77f, ink.Face, .98f);
            Fill(-.07f, .65f, ink.Wisp, 1f);
            layer.Bar(centre + normal * .29f, far + normal * .21f, .65f * scale, ink.Flash, opacity);
        }

        /// <summary>双侧蓄势向外翻开，起步时留在蹬地的位置。</summary>
        private void Lift(Vector3 point, float power, float spread)
        {
            if (kind == StepKind.Stone)
            {
                Scatter(point, spread, power);
                return;
            }
            if (kind == StepKind.Thunder)
            {
                Fork(point - Side * (.95f + spread * .44f), point + Vector3.forward * .77f, power);
                Fork(point + Vector3.forward * .77f, point + Side * (.95f + spread * .44f), power);
                return;
            }
            bool wings = kind == StepKind.Retreat;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 outwards = Side * (sign * scale);
                Vector3 heel = point + outwards * (.12f + spread * .5f);
                Vector3 tip = heel + outwards * ((wings ? 1.65f : .95f) * power + spread) -
                    Axis * (.4f + spread) + Vector3.forward * (wings ? 1.15f : .56f);
                Plume(heel, heel - Axis * .82f + outwards * .38f, tip, sign * .225f, power);
                if (wings) Plume(heel, heel - Axis * .55f, tip - outwards * .48f + Vector3.forward * .62f,
                    sign * .14f, power);
            }
        }

        /// <summary>取实际飞行弧线的中段和前缘，短步把厚度留在两侧，长步向后拖成羽带。</summary>
        private void Wake(Vector3 foot, float fade)
        {
            int last = path.Count - 1;
            float cut = fade * last;
            int index = Min(last - 1, FloorToInt(cut));
            Vector3 tail = Vector3.Lerp(path[index], path[index + 1], cut - index);
            Vector3 middle = path[(index + last) / 2];
            float length = Vector3.Distance(foot, tail);
            if (length < .05f) return;
            float light = (1f - fade * fade) * Min(1f, length * 3f);
            // 两次采样之间以真实离地高度约束弧顶。地面轨迹的两侧只画散开的风与飞沫。
            Vector3 control = (tail + foot) * .5f;
            if (last - index > 1) control.z = 2f * middle.z - control.z;
            var rise = Vector3.forward * .47f;
            switch (kind)
            {
                case StepKind.Stone:
                    for (int i = 0; i < 4; i++)
                    {
                        float t = i * .23f;
                        Vector3 at = Vector3.Lerp(tail, foot, t) + Vector3.forward * (t * (1 - t) * control.z);
                        Chip(at - Axis * .26f + Side * (.25f * Sin(i * 4f)), .16f - .022f * i, light);
                    }
                    return;
                case StepKind.Thunder:
                    Vector3 peak = middle + Vector3.forward * .91f - Axis * .18f;
                    Vector3 fork = peak + Axis * .26f - Vector3.forward * .38f;
                    Fork(tail, peak, light);
                    Fork(peak, foot + rise, light);
                    Fork(fork, tail + Side * .72f + rise, light * .77f);
                    Star(peak, .24f, light);
                    return;
                case StepKind.Grapple:
                    Plume(tail + rise, control + rise, foot + rise, .14f, light);
                    for (int i = -1; i <= 1; i += 2)
                        Plume(tail + Side * (.38f * i), control + Side * (.53f * i), foot, .09f, light);
                    return;
                case StepKind.Shade:
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 shift = Side * (i * .45f * scale);
                        var root = tail + shift - Axis * (.52f + .26f * Cos(i * 3.5f));
                        var tip = foot + shift * .52f + Axis * (.74f - .19f * Abs(i));
                        Plume(root, control + shift * 1.28f - Side * .45f, tip, .265f, light);
                        Star(root, .13f, light);
                    }
                    return;
                case StepKind.Fish:
                    Plume(tail, control + Vector3.forward * 1.45f, foot, .43f, light);
                    Plume(tail - Axis * .53f, control + Vector3.forward * 2.43f, foot + rise * .4f, .16f, light);
                    Plume(tail, control + Vector3.forward * .36f, foot, .11f, light);
                    return;
            }
            bool wave = kind == StepKind.Wave;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 across = Side * (sign * scale);
                Vector3 tip = foot + across * .18f + Axis * .31f + (wave ? Vector3.zero : rise);
                Vector3 crest = control + across * (1.17f + fade * .58f) + rise;
                if (wave)
                {
                    var curl = tail + across * 1.43f + Vector3.forward * .24f;
                    Plume(tip, crest - Axis * .95f, curl, sign * .32f, light);
                    Plume(tip, crest + across * .65f, curl + rise, sign * .16f, light);
                    Star(curl, .14f, light);
                }
                else
                {
                    var back = tail - Axis * (.96f + .31f * sign) + across * .63f + rise;
                    Plume(back, crest, tip, sign * .29f, light);
                    Plume(back + across * .66f, crest + across * .16f,
                        tip - Axis * .53f + across * .44f, sign * .115f, light);
                }
            }
            Plume(tail + rise, control + rise, foot + rise, .15f, light * .85f);
        }

        /// <summary>用不等大的尘团和向上翻转的砂砾标出蹬地、起跳和落地。</summary>
        private void Scatter(Vector3 foot, float time, float fade)
        {
            var rear = brush.BehindActors;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 2.4f;
                float strength = .73f + .27f * Sin(i * 9.1f);
                Vector3 outwards = Axis * Cos(angle) + Side * Sin(angle);
                Vector3 at = foot + outwards * (.39f + time * (1.27f + .59f * strength));
                var size = new Vector2(.5f, .32f) * ((.75f + .46f * time) * strength);
                rear.Disc(at, size, ink.Deep, fade * .74f);
                rear.Disc(at + Vector3.forward * .13f, size * .97f, ink.Face, fade * .96f);
                rear.Disc(at + Vector3.forward * .26f, size * .67f, ink.Wisp, fade * .86f);
                Chip(at + Vector3.forward * (.17f + 5f * strength * time * (1f - time)), .21f * strength, fade);
            }
        }

        /// <summary>石片上沿受光，下沿保留暗块。</summary>
        private void Chip(Vector3 at, float size, float fade)
        {
            brush.Shade.Shadow(at, size, size * .58f, fade * .74f);
            var edge = Vector3.right * size + Vector3.forward * (size * .61f);
            brush.Line(at - edge, at + edge, size * 1.65f, ink.Deep, fade);
            at += Vector3.forward * (.53f * size);
            brush.Line(at - edge * .77f, at + edge * .77f, size, ink.Ridge, fade);
        }

        /// <summary>虚步只开两处竖向裂隙，途中越过的地块不画移动轨迹。</summary>
        private void Rift(Vector3 foot, float power, bool opening)
        {
            if (power < .04f) return;
            Vector3 up = Vector3.forward * (scale * (1.32f + power));
            Vector3 tilt = Vector3.right * (opening ? .22f : -.22f);
            Vector3 top = foot + up + tilt;
            Vector3 centre = (top + foot) * .5f;
            brush.Shade.Shadow(foot, .71f * power * scale, .18f * scale, power);
            brush.BehindActors.Disc(centre, new Vector2(.41f * power * scale, up.z * .37f), ink.Deep, .92f * power);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 across = Vector3.right * (power * sign * scale);
                Plume(foot, centre + across * 1.1f, top, sign * .225f, power);
                Plume(foot + across * .14f, centre + across * 1.65f, top - up * .21f + across * .18f,
                    sign * .105f, power * .87f);
                Vector3 spark = centre + across * (opening ? 1.5f - power * .64f : .81f * power);
                Star(spark + up * (.24f * sign), .17f, power);
            }
            Star(top, .24f * power, power);
        }

        /// <summary>索尖先送出，挂上锚点后收紧，再让亮节沿绳滑向锚点。</summary>
        private void Tether(Vector3 foot, float age)
        {
            float flight = Clamp01(age / GrappleStepCast.CastTime);
            var hand = foot + Vector3.forward * .56f;
            var tip = pinned ? anchor : Vector3.Lerp(hand, Part.Step.Aim, flight);
            Vector3 bow = (hand + tip) * .5f + Vector3.forward * (.78f * (1f - flight));
            Plume(hand, bow, tip, .12f, .94f, true);
            Star(tip + Vector3.forward * .1f, pinned ? .34f : .19f, 1f);
            if (!pinned) return;
            Star(Vector3.Lerp(hand, tip, Repeat((age - GrappleStepCast.CastTime) * 6f, 1f)), .16f, 1f);
            float tension = Clamp01((age - GrappleStepCast.CastTime) / GrappleStepCast.TightenTime);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var spike = Side * (sign * (.72f - tension * .31f));
                Plume(tip - Axis * .45f + spike, tip + spike, tip + Axis * .27f, sign * .12f, 1f, true);
            }
        }

        /// <summary>实际抵达才向前掀开，电弧留在踏雷的接触圈内。碎石和水珠随时间回落。</summary>
        private void Land(Vector3 foot, float tail, float fade)
        {
            if (kind == StepKind.Stone)
            {
                Scatter(foot, tail, fade);
                return;
            }
            bool water = kind is StepKind.Wave or StepKind.Fish;
            float spread = 1f - (1f - tail) * (1f - tail);
            if (kind == StepKind.Thunder)
            {
                float radius = ThunderStompCast.Radius * WorldSpellEffects.GroundScale(Part.Frame.Size);
                float flash = 1f - Clamp01(tail * 2.5f);
                if (flash > 0f)
                {
                    Vector3 spark = foot + Vector3.forward * (flash * 2.1f) - Axis * .26f;
                    Fork(foot, spark, flash);
                    Star(spark, .31f * flash, flash);
                }
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * PI / 3f + .19f * Sin(i * 3.9f);
                    Vector3 ray = new Vector3(Cos(angle), Sin(angle)) * radius;
                    var tip = foot + ray * (.74f + .26f * spread);
                    Fork(foot + ray * (.46f * spread), tip, fade);
                    if ((i & 1) == 0) Star(tip, .14f, fade);
                }
                return;
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 across = Side * (sign * scale);
                Vector3 root = foot + across * (.12f + .75f * spread);
                Vector3 crest = root + across * (.76f + .26f * spread) + Axis * .33f;
                Vector3 tip = crest + Vector3.forward * ((water ? 1.36f : .76f) * fade) - Axis * (.34f + .58f * spread);
                Plume(root - Axis * .26f, crest + Axis * .29f, tip, sign * .21f * fade, fade);
                if (water)
                {
                    var foam = root + across * .87f - Axis * .86f + Vector3.forward * (.82f * fade);
                    Plume(root, crest + Vector3.forward * 1.65f, foam, sign * .2f * fade, fade);
                }
                for (int i = 0; i < 4; i++)
                {
                    float drift = .5f + .27f * i;
                    float t = Clamp01(tail * (1f + i * .1f));
                    Vector3 chip = foot + across * (.36f + drift * spread) + Axis * (.43f - .27f * i) +
                        Vector3.forward * (.14f + (water ? 5.2f : 3.5f) * t * (1f - t) * (1f - .15f * i));
                    float r = (water ? .138f : .09f) * (1f - t) * scale;
                    if (r < .025f) continue;
                    brush.Disc(chip, new Vector2(r, r * 1.24f), ink.Deep, fade);
                    brush.Disc(chip + Vector3.forward * (r * .48f), new Vector2(r * .76f, r * .69f),
                        ink.Wisp, fade);
                }
            }
        }

        /// <summary>不规则折线与明芯共用拐点。</summary>
        private void Fork(Vector3 from, Vector3 to, float fade)
        {
            Vector2 axis = to - from;
            Vector3 turn = axis.sqrMagnitude < .01f ? Vector2.right * .2f : Vector2.Perpendicular(axis.normalized) * .17f;
            Vector3 a = Vector3.Lerp(from, to, .42f) + turn;
            Vector3 b = Vector3.Lerp(from, to, .56f) - turn;
            for (int i = 0; i < 2; i++)
            {
                var color = i == 0 ? ink.Belly : ink.Flash;
                float width = i == 0 ? .26f : .107f;
                brush.Line(from, a, width, color, fade);
                brush.Line(a, b, width, color, fade);
                brush.Line(b, to, width, color, fade);
            }
        }

        /// <summary>短促的十字亮芯。</summary>
        private void Star(Vector3 point, float radius, float fade)
        {
            var side = Vector3.right * radius;
            var up = Vector3.forward * (1.38f * radius);
            brush.Disc(point, Vector2.one * (.58f * radius), ink.Face, fade);
            brush.Line(point - side, point + side, .08f, ink.Wisp, fade);
            brush.Line(point - up, point + up, .08f, ink.Flash, fade);
        }
    }
}
