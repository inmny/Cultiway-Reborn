using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

internal sealed partial class LightningDrawing
{
    /// <summary>在真实脚点把来势甩成两道短溅，亮根先收，尖梢向外掠过。</summary>
    /// <param name="at">实际接地点在画布上的位置。</param>
    /// <param name="span">实际作用半径，单位为画布像素。</param>
    /// <param name="age">接地后经过的世界秒数。</param>
    /// <param name="strength">抵达地面的剩余雷力决定的亮度。</param>
    private void ContactSplash(Vector2 at, float span, float age, float strength)
    {
        float flash = strength * (1f - Smooth(.032f, .087f, age));
        if (flash < .025f) return;
        SurfaceKind material = MaterialAt(at.x, at.y);
        if (material == SurfaceKind.Hidden) return;

        float lean = Clamp((at.x - joints[1].x) * .12f, -.32f, .32f);
        float open = Smooth(0f, .065f, age);
        float reach = Min(span * .53f, Lerp(8f, 13f, open));
        float half = Lerp(1.05f, 4.2f, flash);
        for (int side = -1; side <= 1; side += 2)
        {
            float run = reach * (1f + side * lean) * (side > 0 ? 1f : .74f);
            Vector2 bend = at + new Vector2(side * run * .47f, Lerp(.7f, -.8f, open));
            Vector2 tip = at + new Vector2(side * run, Lerp(-.8f, -3.15f, open) * (side > 0 ? 1f : .59f));
            DrawArc(air, at, bend, half, 1.30f, flash, flash, material: material, coreLimit: 3.2f);
            DrawArc(air, bend, tip, 1.30f, .36f, flash * .86f, flash * .40f, material: material);
        }
    }

    /// <summary>只在真正确认加深了焦痕的格子甩出贴地的焦粒与碎屑。</summary>
    /// <param name="mark">原版地块的确认结果。</param>
    /// <param name="age">收到确认后的世界时间。</param>
    /// <param name="seed">本次落点固定的种子。</param>
    private void ScorchGrit(SurfaceScorch mark, float age, int seed)
    {
        if (age >= .31f) return;
        Vector2 at = Pixel(mark.Cell);
        Vector2 outwards = (at - Pixel(centre)).normalized;
        float heat = mark.Stage / 8f;
        int cellSeed = unchecked(seed + FloorToInt(mark.Cell.x) * 359 + FloorToInt(mark.Cell.y) * 787);
        int count = heat > .65f ? 7 : 4;
        for (int i = 0; i < count; i++)
        {
            float energy = Lerp(.51f, 1f, Noise(cellSeed, i + 33)) * Lerp(.71f, 1.27f, heat);
            float duration = Lerp(.14f, .30f, Noise(cellSeed, i + 74));
            if (age >= duration) continue;
            float life = age / duration;
            float launch = 1f - (1f - life) * (1f - life);
            float angle = i * 2.39996f + Noise(cellSeed, i + 18) * .93f;
            Vector2 direction = (new Vector2(Cos(angle), Sin(angle)) * .86f + outwards * .64f).normalized;
            float height = life * (1f - life) * (mark.Road ? 18f : 13f) * energy;
            Vector2 origin = at + direction * (Noise(cellSeed, i + 100) - .3f) * 4.5f;
            Vector2 landed = origin + direction * launch * energy * 6.6f;
            Vector2 pixel = landed - Vector2.up * height;
            float light = 1f - Smooth(.045f, .135f, age);
            float alpha = (1f - Smooth(.68f, 1f, life)) * Lerp(.59f, .91f, energy);
            string soot = mark.Road ? (i % 2 == 0 ? "#544e46" : "#878074") : (i % 2 == 0 ? "#42372b" : "#725441");
            if (light > .04f && i % 2 == 0)
                Trace(air, pixel, pixel - direction * (.8f + energy * 2.3f), .64f, light * energy * .84f, light);
            air.Box(pixel.x, pixel.y, 1.1f + energy, energy > .82f ? 2f : 1f, soot, alpha);
        }
    }

    /// <summary>在实际受击的建筑一侧扬起瓦片，粒子多少随真实伤势改变。</summary>
    /// <param name="hit">原版建筑受击的确认结果。</param>
    /// <param name="age">收到确认后的世界时间。</param>
    /// <param name="seed">本次落点固定的种子。</param>
    private void BuildingImpact(BuildingStrikeResult hit, float age, int seed)
    {
        if (age >= .42f) return;
        Vector2 at = Pixel(Vector2.MoveTowards(hit.Contact, hit.Centre, .72f));
        Vector2 fromStrike = (at - Pixel(centre)).normalized;
        int roofSeed = unchecked(seed + (int)hit.Id * 149);
        float force = Sqrt(Clamp01(hit.Fraction));
        int count = 5 + RoundToInt(force * 7f);
        for (int i = 0; i < count; i++)
        {
            float duration = Lerp(.19f, .42f, Noise(roofSeed, i + 223));
            if (age >= duration) continue;
            float life = age / duration;
            float speed = Noise(roofSeed, i + 53);
            float side = Noise(roofSeed, i + 104) * 2f - 1f;
            Vector2 planar = new(side, Noise(roofSeed, i + 109) * .84f - .42f);
            Vector2 direction = (planar + fromStrike * .50f).normalized;
            float slide = life * (39f - 15f * life) * Lerp(.34f, .92f, speed) * Lerp(.71f, 1.24f, force);
            float height = Lerp(4f, 0f, life) + life * (1f - life) * Lerp(15f, 43f, speed);
            Vector2 p = at + direction * slide - Vector2.up * height;
            float turn = Noise(roofSeed, i + 67) * PI + life * (3f + speed * 4f);
            Vector2 edge = new(Cos(turn), Sin(turn));
            float length = Lerp(1.5f, 3.8f, speed) * Lerp(.78f, 1.12f, force);
            float alpha = .96f * (1f - Smooth(.65f, 1f, life));
            air.Poly(i % 3 == 0 ? "#77756e" : "#51473b", alpha,
                p - edge * length * .46f, p + edge * length * .58f, p + new Vector2(-edge.y, edge.x) * 1.55f);
            air.Bar(p - edge * length * .30f, p + edge * length * .35f, .49f, "#b1a58d", alpha * .84f);
        }
    }
}
