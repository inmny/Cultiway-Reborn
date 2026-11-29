using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

internal sealed partial class FireballDrawing
{
    /// <summary>沿真实云口铺出连成一体的火道，第一颗离手后热裂沿带推进，随后逐口撕开。</summary>
    /// <param name="meteors">按离手顺序排列的陨石和实际云口。</param>
    /// <param name="forward">只剩一个有效云口时使用的施放方向。</param>
    /// <param name="time">以世界秒表示的施放进度。</param>
    /// <param name="hold">被打断后火道剩余的浓度。</param>
    /// <param name="seed">控制裂带纹理的本次施放编号。</param>
    internal void RainCloud(FireballCast.CityMeteor[] meteors, Vector2 forward, float time, float hold, int seed,
        bool arranged = false)
    {
        if (hold <= 0f || time < .16f) return;
        FireballCast.CityMeteor first = null, last = null;
        foreach (var meteor in meteors)
        {
            if (!meteor.Planned) continue;
            first ??= meteor;
            last = meteor;
        }
        if (first == null) return;
        float clear = 1f - Smooth(last.At + .02f, last.At + .35f, time);
        float strength = hold * clear;
        if (strength <= .02f) return;

        // 首尾云口给出带的走向。带身从近端铺出，厚处翻卷，窄处仍留一条暗红连线。
        Vector2 worldStart = ProjectAir(first.Start), worldEnd = ProjectAir(last.Start);
        if (arranged)
        {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (FireballCast.CityMeteor meteor in meteors)
            {
                if (!meteor.Planned) continue;
                float projection = Vector2.Dot((Vector2)meteor.Start, forward);
                if (projection < low) { low = projection; worldStart = ProjectAir(meteor.Start); }
                if (projection > high) { high = projection; worldEnd = ProjectAir(meteor.Start); }
            }
        }
        float length = Vector2.Distance(worldStart, worldEnd);
        Vector2 worldAxis = ScreenAxis(length > .1f ? worldEnd - worldStart : forward);
        float releaseAge = first.ReleasedAt >= 0f ? time - first.ReleasedAt : -1f;
        float pressure = Smooth(first.At - .46f, first.At - .17f, time);
        float pause = Smooth(first.At - .15f, first.At - .035f, time);
        float phase = (seed & 63) * .41f;
        sharedRain.QueueCloud(worldStart, worldEnd, worldAxis,
            new Vector4(length, time, releaseAge, strength), new Vector3(pressure, pause, phase), meteors);

        foreach (var meteor in meteors)
        {
            if (meteor.ReleasedAt < 0f) continue;
            float age = time - meteor.ReleasedAt;
            if (age >= 0f && age < .29f) OpenRainMouth(meteor, age, strength);
        }
    }

    /// <summary>在真实离手点沿陨石的落线掀开裂口，亮边比裂口更早退暗。</summary>
    /// <param name="meteor">已经离手的陨石。</param>
    /// <param name="age">这颗陨石离手后经过的秒数。</param>
    /// <param name="strength">火道当前的浓度。</param>
    private void OpenRainMouth(FireballCast.CityMeteor meteor, float age, float strength)
    {
        Vector2 anchor = Air(meteor.Start);
        Vector2 axis = ScreenAxis(Pixel(meteor.Point) - anchor);
        sharedRain.FrontFx?.Mouth(anchor, axis, meteor.Size, age, meteor.Start.z, strength);
    }

    /// <summary>用几段贴地暗红弧标出固定落区，临落才在中心聚一点亮。</summary>
    /// <param name="point">这颗陨石计划接触的地图坐标。</param>
    /// <param name="radius">实际引爆半径。</param>
    /// <param name="pressure">随出手和当前高度变化的可见程度。</param>
    internal void WarnCity(Vector2 point, float radius, float pressure)
    {
        Vector2 at = Pixel(point);
        float r = radius * density;
        float near = Smooth(.48f, 1f, pressure);
        float phase = point.x * .49f + point.y * .27f;
        IPixelWorldMarks groundMarks = GroundMarks;
        groundMarks.Disc(at, r * .88f, r * .88f, "#512529", pressure * .22f);
        for (int i = 0; i < 4; i++)
        {
            float a = phase + i * 1.5708f;
            float span = .18f + .12f * (i % 3);
            Vector2 edge = at + r * new Vector2(Cos(a), Sin(a));
            groundMarks.Bar(at + r * new Vector2(Cos(a - span), Sin(a - span)), edge,
                Max(1f, r * .065f), "#be5538", pressure * (.49f + .17f * near));
            groundMarks.Bar(edge, at + r * new Vector2(Cos(a + span), Sin(a + span)),
                Max(1f, r * .050f), "#873b30", pressure * .59f);
        }
        groundMarks.Disc(at, r * .23f, r * .18f, "#e48148", near * .42f);
    }

    /// <summary>用真正的当前高度分开地影与火核，尾焰顺着当前落线甩开。</summary>
    /// <param name="at">火核的地图坐标与实际高度。</param>
    /// <param name="velocity">本步真实速度。</param>
    /// <param name="forward">尚未移动时采用的出手方向。</param>
    /// <param name="size">用于接触判断的火核半径。</param>
    /// <param name="age">实际离手后经过的世界秒数。</param>
    /// <param name="seed">控制本颗陨石火舌摆动的编号。</param>
    internal void CityMeteorFlight(Vector3 at, Vector3 velocity, Vector2 forward, float size, float age, int seed)
    {
        Vector2 axis = new Vector2(velocity.x, -velocity.y - velocity.z * .83f);
        axis = ScreenAxis(axis.sqrMagnitude > .01f ? axis : new Vector2(forward.x, -forward.y + 1.2f));
        Vector2 side = new(-axis.y, axis.x);
        bool heavy = size > 1f;
        float radius = size * density * (heavy ? Lerp(2.17f, 2.38f, Noise(4, seed)) : Lerp(1.21f, 1.48f, Noise(4, seed)));
        float fall = 1f - Smooth(.3f, 12f, at.z);
        Vector2 shadow = Pixel(at);
        GroundMarks.Disc(shadow, radius * Lerp(.88f, .70f, fall), radius * .39f,
            "#372b2c", Lerp(.15f, .47f, fall));

        Vector2 p = Air(at);
        float length = Smooth(.03f, .26f, age) * (heavy ? 1.08f : .86f);
        float roll = Sin(age * 18f + (seed & 63) * .37f);
        Vector2 P(float x, float y) => p + radius * (axis * x + side * y);
        IPixelWorldMarks frontMarks = FrontMarks;
        frontMarks.Poly("#67292a", .76f,
            P(-.69f - 3.64f * length, .13f), P(-.82f - 2.23f * length, -.56f - roll * .23f),
            P(-.81f - 2.76f * length, -.84f), P(-.68f, -.65f), P(.30f, -.54f),
            P(.28f, .56f), P(-.63f, .62f), P(-.65f - 2.32f * length, .86f + roll * .16f),
            P(-.75f - 1.97f * length, .33f));
        if (heavy)
            frontMarks.Poly("#b5452d", .78f * length,
                P(-.69f - 3.20f * length, .15f), P(-.83f - 1.82f * length, -.19f - roll * .24f),
                P(-.49f, -.28f), P(-.56f, .35f), P(-.73f - 1.73f * length, .27f + roll * .15f));
        PaintFlyingFire(frontMarks, p, axis, radius, age, seed);

        // 背面留成暗石，前沿保留实色炽面，升温只沿两道石缝往里透。
        frontMarks.Poly("#452828", 1f,
            P(-.79f, -.16f), P(-.46f, -.63f), P(-.02f, -.60f), P(.36f, -.50f), P(.67f, -.25f),
            P(.61f, .13f), P(.31f, .51f), P(-.15f, .63f), P(-.59f, .37f));
        frontMarks.Poly("#8d4032", 1f,
            P(-.70f, -.17f), P(-.41f, -.55f), P(-.08f, -.52f), P(.29f, -.42f),
            P(.20f, -.15f), P(-.08f, -.08f), P(-.36f, .35f), P(-.53f, .26f));
        frontMarks.Poly("#f68e46", 1f,
            P(-.30f, .28f), P(.02f, .04f), P(.16f, -.22f), P(.39f, -.40f), P(.59f, -.22f),
            P(.55f, .14f), P(.26f, .45f), P(-.12f, .55f), P(.03f, .34f));
        frontMarks.Poly("#ffe0a0", 1f,
            P(.31f, -.20f), P(.49f, -.23f), P(.51f, .02f), P(.32f, .27f), P(.13f, .38f), P(.19f, .18f));
        frontMarks.Bar(P(-.41f, -.34f), P(-.15f, -.22f), Max(.55f, radius * .033f), "#ff9a51", .72f + .14f * roll);
        frontMarks.Bar(P(-.15f, -.22f), P(.02f, -.36f), Max(.55f, radius * .025f), "#e37945", .64f);
    }
}
