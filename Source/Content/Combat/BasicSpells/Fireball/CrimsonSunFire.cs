using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>用圆形地表热浪和向上翻动的火焰体积绘制赤日的撞击。</summary>
internal static class CrimsonSunFire
{

    /// <summary>地面以确认的爆区半径取样，火焰根据实际根部位置向上投影。</summary>
    internal static void Draw(PixelWorldCanvas ground, PixelWorldCanvas air,
        Vector2 centre, float radius, float front, float age, float heatTime, int seed)
    {
        float drift = (seed & 63) + 5f;
        float afterglow = heatTime > 0f ? 1f - Clamp01(age / heatTime) : 0f;
        float shock = 1f - Smooth(.068f, .28f, age);
        Vector4 anchor = new(centre.x, centre.y, front, drift);
        if (front >= 1f && (shock > .001f || afterglow > .001f))
            ground.Sun(anchor, new Vector4(shock, afterglow, age), false);

        if (front < 1f) return;
        float flame = 1f - Smooth(.15f, .43f, age);

        // 每一层都是同一处圆形火场的水平截面。火根所在的位置始终受实际前沿约束。
        float lift = radius * Lerp(.10f, .67f, Smooth(0f, .23f, age));
        if (flame > .01f)
            air.Sun(anchor, new Vector4(lift, flame, age), true);
        ThrowEmbers(air, centre, radius, front, age, seed);
    }

    /// <summary>短促的炽热颗粒从四周飞散，末端只有零星暗红。</summary>
    private static void ThrowEmbers(PixelWorldCanvas canvas, Vector2 centre, float radius, float front, float age, int seed)
    {
        if (age < .05f || age >= .58f) return;
        for (int i = 0; i < 49; i++)
        {
            float life = .26f + PixelMotion.Noise(seed + 17, i) * .27f;
            float travel = (age - .05f) / life;
            if (travel >= 1f) continue;
            float angle = i * 2.399963f + seed;
            Vector2 ray = new(Cos(angle), Sin(angle));
            float stride = front * (.26f + PixelMotion.Noise(seed + 31, i) * .72f);
            Vector2 p = centre + ray * (stride * Lerp(.43f, 1f, Sqrt(travel)));
            p.y -= radius * (.09f + PixelMotion.Noise(seed + 93, i) * .23f) * Sin(travel * PI);
            float opacity = (1f - travel) * .77f;
            canvas.Box(p.x, p.y, i % 7 == 0 ? 2f : 1f, 1f, travel < .36f ? "#ffcf8e" : "#d96229", opacity);
        }
    }

    /// <summary>从零到一连续过渡。</summary>
    private static float Smooth(float from, float to, float value)
    {
        float t = Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    /// <summary>保留直通透明度，交给游戏把火光与原版地块合成。</summary>
}
