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
}
