using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>小火的暖白内芯、透光火舌与接触余势。</summary>
internal sealed partial class FireballDrawing
{

    /// <summary>先画尾端脱落的炽屑，再画从离手受压到向前拉长的火体，高光只盖住前唇。</summary>
    /// <param name="canvas">火体所在的画层。</param>
    /// <param name="point">按实际高度换算的画面位置。</param>
    /// <param name="axis">当前速度在画面中的方向。</param>
    /// <param name="radius">离手火核半径，单位为画布像素。</param>
    /// <param name="age">离手后经过的世界秒数。</param>
    /// <param name="seed">让本次施放的火舌和火星稳定变化的编号。</param>
    private static void PaintFlyingFire(IPixelWorldMarks canvas, Vector2 point, Vector2 axis, float radius,
        float age, int seed, float visualScale = 1f)
    {
        axis = ScreenAxis(axis);
        Vector2 side = new(-axis.y, axis.x);
        float release = Smooth(0f, .075f, age);
        float settle = Smooth(.075f, .18f, age);
        float excess = visualScale - 1f;
        radius *= 1f + .60f * excess;
        float length = (.74f + .60f * release - .23f * settle) * (1f + .13f * excess * settle);
        float width = 1.09f - .35f * release + .09f * settle;
        float wake = Lerp(.20f, 1f, Smooth(.01f, .135f, age));
        float phase = (seed & 63) * .37f;
        float upperTongue = Sin(age * 22f + phase);
        float lowerTongue = Sin(age * 26f + phase + 1.7f);
        Vector2 At(float along, float across) =>
            point + axis * (along * radius * length) + side * (across * radius * width);
        Vector2 Tail(float along, float across) =>
            At(-.74f + (along + .74f) * wake * (1f + .18f * excess), across);

        for (int index = 0; index < 7; index++)
        {
            float travel = (age * (3.1f + Noise(index, seed + 19) * 2.2f) + Noise(index, seed)) % 1f;
            float distance = (2.20f + 1.62f * travel) * wake;
            float wave = Sin(age * 17f + phase - distance * 1.8f) * .19f;
            float scatter = (Noise(index, seed + 38) - .5f) * (.52f + travel * .81f);
            Vector2 chip = At(-distance, wave + scatter);
            float size = Max(1f, radius * Lerp(.25f, .12f, travel) * (.72f + .48f * Noise(index, seed + 57)));
            float alpha = release * Smooth(0f, .14f, travel) * (1f - Smooth(.57f, 1f, travel));
            canvas.Box(chip.x - size * .5f, chip.y - size * .5f, size, size * .78f,
                travel < .30f ? "#c04423" : travel < .65f ? "#8e3024" : "#572727", alpha);
        }

        canvas.Poly("#75251f", 1f,
            Tail(-2.97f, -.24f + .17f * upperTongue), Tail(-1.86f, -.37f),
            Tail(-2.20f, -.76f + .17f * upperTongue), At(-.77f, -.62f), At(-.33f, -.91f),
            At(.36f, -.82f), At(.71f, -.64f), At(1.03f, -.22f), At(1.05f, .20f), At(.73f, .65f),
            At(.25f, .82f), At(-.48f, .74f), Tail(-1.84f, .87f + .18f * lowerTongue),
            Tail(-1.58f, .40f), Tail(-2.59f, .37f + .17f * lowerTongue), Tail(-1.93f, .06f));
        canvas.Poly("#d94923", 1f,
            Tail(-2.57f, -.24f + .13f * upperTongue), Tail(-1.61f, -.23f),
            Tail(-1.90f, -.63f + .12f * upperTongue), At(-.51f, -.48f), At(-.15f, -.76f),
            At(.42f, -.66f), At(.96f, -.24f), At(.95f, .15f), At(.66f, .57f), At(.05f, .69f),
            At(-.63f, .56f), Tail(-1.66f, .71f + .14f * lowerTongue),
            Tail(-1.27f, .27f), Tail(-2.15f, .24f + .10f * lowerTongue), Tail(-1.55f, .02f));
        canvas.Poly("#f57927", 1f,
            Tail(-1.74f, -.18f + .16f * upperTongue), At(-.89f, -.20f), At(-.46f, -.50f),
            At(.10f, -.58f), At(.62f, -.46f), At(.94f, -.18f), At(.83f, .23f), At(.46f, .49f),
            At(-.17f, .40f), Tail(-1.26f, .46f + .13f * lowerTongue), At(-.71f, .10f));
        canvas.Poly("#ffaf40", 1f,
            At(-.62f, -.17f + .10f * upperTongue), At(.03f, -.43f), At(.55f, -.36f), At(.88f, -.16f),
            At(.77f, .19f), At(.47f, .35f), At(.13f, .22f), At(-.36f, .28f), At(-.11f, .02f));
        canvas.Poly("#ffe8af", 1f,
            At(.16f, -.17f), At(.45f, -.29f), At(.71f, -.21f), At(.81f, -.06f),
            At(.66f, .13f), At(.38f, .16f), At(.24f, .04f));
    }

    /// <summary>凝火、环火和陨火的内芯沿用原有透光画法。</summary>
    private void PaintFireCore(PixelWorldCanvas canvas, Vector2 point, Vector2 axis, float radius,
        float age, int seed, float stretch, float trail, float opacity)
    {
        axis = ScreenAxis(axis);
        canvas.FireCore(point, axis, radius, age, seed, stretch, trail, opacity);
    }

    /// <summary>接触时先压出短亮楔，接着画后翻的暗焰与顺势铺开的前沿，最后甩出余烬。</summary>
    /// <param name="point">按实际接触高度换算的画面位置。</param>
    /// <param name="axis">撞击在画面中的来向。</param>
    /// <param name="shape">实际爆区的方向和宽窄。</param>
    /// <param name="radius">最终爆区半径，单位为画布像素。</param>
    /// <param name="area">当前扩张半径，单位为画布像素。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    /// <param name="seed">火焰与余烬使用的施放编号。</param>
    private void PaintContactFire(Vector2 point, Vector2 axis, CombatFootprint shape, float radius,
        float area, float age, int seed)
    {
        if (style == FireballPath.Straight)
        {
            PaintBasicContactFire(point, axis, shape, radius, area, age, seed);
            return;
        }

        float strength = 1f - Smooth(.15f, .335f, age);
        if (visualScale > 1f && age < .27f)
            PaintImpactShell(point, axis, shape, radius, area, age);
        if (strength > .015f)
        {
            Vector2 side = new(-axis.y, axis.x);
            float sweep = Smooth(.015f, .115f, age);
            float fold = Smooth(.032f, .164f, age);
            float split = Smooth(.115f, .29f, age);
            float extent = Max(area, radius * .30f);
            float lift = radius * (.035f + .49f * fold);
            float lip = Lerp(.40f, 1f, sweep);
            float curl = (Noise(0, seed + 31) - .5f) * .20f;
            Vector2 At(float along, float across, float elevation = 0f) =>
                point + shape.Project((axis * along + side * across) * extent) - Vector2.up * (lift * elevation);

            behind.Poly("#632821", strength * (.65f + .31f * fold),
                At(-.82f + fold * .34f, .04f, .04f), At(-.70f, -.23f, .28f),
                At(-.44f + fold * .29f, -.49f, .67f), At(-.04f + fold * .43f, -.52f + curl, 1f),
                At(.41f + fold * .21f, -.29f + curl, .89f), At(.63f, -.09f, .57f),
                At(.22f + split * .22f, -.25f, .59f), At(-.13f + split * .44f, -.12f, .30f),
                At(.19f, .16f, .06f), At(-.46f, .22f, .04f));
            behind.Poly("#e35523", strength * Smooth(.015f, .052f, age) * (1f - .41f * split),
                At(-.54f + fold * .23f, -.05f, .17f), At(-.32f + fold * .26f, -.23f, .53f),
                At(.02f + fold * .37f, -.37f + curl, .83f), At(.43f + fold * .14f, -.21f + curl, .77f),
                At(.18f + split * .23f, -.14f, .66f), At(-.04f + split * .44f, -.09f, .36f),
                At(-.25f, .09f, .19f));

            front.Poly("#a73623", strength,
                At(-.85f + .54f * split, -.07f), At(-.46f, -.31f * lip), At(.10f, -.24f * lip),
                At(.69f + .25f * sweep, -.18f * lip, .18f), At(.82f + .13f * sweep, .04f * lip, .12f),
                At(.48f, .31f * lip), At(.80f, .48f * lip), At(.20f + .25f * split, .54f * lip),
                At(-.28f + .42f * split, .44f * lip), At(-.65f, .21f * lip));
            front.Poly("#ee6529", strength * (1f - .50f * split),
                At(-.58f + .61f * split, -.025f), At(-.28f, -.20f * lip), At(.21f, -.12f * lip),
                At(.76f + .17f * sweep, -.13f * lip, .17f), At(.61f, .10f * lip, .08f),
                At(.33f + .20f * split, .22f * lip), At(.56f, .37f * lip),
                At(.09f + .24f * split, .36f * lip), At(-.25f + .39f * split, .27f * lip));

            float flash = 1f - Smooth(.027f, .085f, age);
            if (flash > .015f)
                front.Poly("#ffe0a0", flash,
                    At(-.43f, -.02f), At(-.10f, -.18f), At(.28f, -.13f), At(.61f, -.02f, .12f),
                    At(.28f, .11f), At(-.18f, .15f));
        }
        PaintContactEmbers(point, axis, shape, radius, age, seed);
    }

    /// <summary>从实际撞点向来向压下火壳，再抬出两瓣冲击焰。</summary>
    private void PaintImpactShell(Vector2 point, Vector2 axis, in CombatFootprint shape, float radius, float area,
        float age)
    {
        float opening = Smooth(0f, .11f, age);
        float fade = 1f - Smooth(.07f, .27f, age);
        float lift = radius * (visualScale - 1f) * Lerp(.42f, .95f, opening);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 back = shape.Project(-axis * (area * .61f));
        Vector2 forward = shape.Project(axis * (area * .62f));
        Vector2 wing = shape.Project(side * (area * .58f));
        Vector2 peak = point + Vector2.Lerp(back, forward, opening * .83f) - Vector2.up * lift;
        behind.Poly("#8a3327", fade * .94f, point + back, peak - wing * .75f, peak,
            peak + wing * .88f, point + forward + wing * .43f, point + forward - wing * .40f);
        front.Poly("#ef7030", fade * .90f, point + back * .58f, peak - wing * .41f,
            peak + wing * .14f, peak + wing * .63f, point + forward * .87f);
        front.Poly("#ffcc69", fade, point + back * .28f, Vector2.Lerp(point, peak, .69f) - wing * .15f,
            peak + wing * .14f, point + forward * .67f);
    }

    /// <summary>撞点先压亮，火焰沿来向铺开，再翻到远侧和近侧，最后只剩飞散的余烬。</summary>
    /// <param name="point">按实际接触高度换算的画面位置。</param>
    /// <param name="axis">火球推进的画面方向。</param>
    /// <param name="shape">把爆焰向两侧的伸展贴合实际爆区。</param>
    /// <param name="radius">最终爆区半径，单位为画布像素。</param>
    /// <param name="area">当前扩张半径，单位为画布像素。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    /// <param name="seed">本次施放的编号。</param>
    private void PaintBasicContactFire(Vector2 point, Vector2 axis, in CombatFootprint shape, float radius,
        float area, float age, int seed)
    {
        Vector2 side = new(-axis.y, axis.x);
        if (side.y < 0f) side = -side;
        float extent = Max(area, radius * .24f);
        float variation = Lerp(.87f, 1.13f, Noise(0, seed + 31));
        PaintFlameCurl(behind, point, shape.Project(axis * .34f - side * .51f) * extent,
            radius * .52f, radius * .36f, age - .012f, .237f, -variation);
        PaintFlameCurl(behind, point, shape.Project(-axis * .44f - side * .21f) * extent,
            radius * .33f, radius * .25f, age - .074f, .176f, .52f * variation);
        PaintFlameCurl(front, point, shape.Project(axis * .79f - side * .12f) * extent,
            radius * .19f, radius * .45f, age, .192f, variation);
        PaintFlameCurl(front, point, shape.Project(axis * .39f + side * .56f) * extent,
            radius * .065f, radius * .34f, age - .048f, .214f, -.72f * variation);

        PaintBasicEmbers(point, axis, shape, radius, age, seed);
        float flash = 1f - Smooth(.045f, .096f, age);
        if (flash <= 0f) return;

        float crush = Smooth(0f, .032f, age);
        float collapse = Smooth(.031f, .086f, age);
        float length = radius * (.48f - .13f * crush - .14f * collapse);
        float width = radius * (.26f + .10f * crush - .20f * collapse);
        Vector2 At(float along, float across) => point + axis * (along * length) + side * (across * width);
        front.Poly("#ff9a36", flash,
            At(-1.12f, -.04f), At(-.76f, -.56f), At(-.49f, -.47f), At(-.20f, -.96f),
            At(.36f, -.80f), At(.57f, -.49f), At(.96f, -.54f), At(1.15f, .08f),
            At(.72f, .47f), At(.32f, .44f), At(.15f, .90f), At(-.48f, .75f), At(-.40f, .40f));
        front.Poly("#ffd675", flash,
            At(-.81f, .01f), At(-.43f, -.28f), At(-.17f, -.68f), At(.27f, -.59f),
            At(.44f, -.29f), At(.90f, -.32f), At(.89f, .10f), At(.38f, .33f),
            At(.12f, .65f), At(-.32f, .47f), At(-.23f, .18f));
        float white = 1f - Smooth(.024f, .064f, age);
        front.Poly("#fff3d0", white,
            At(-.54f, .04f), At(-.18f, -.41f), At(.20f, -.47f), At(.41f, -.15f),
            At(.66f, -.13f), At(.48f, .13f), At(.15f, .21f), At(.02f, .42f), At(-.27f, .26f));
    }

    /// <summary>火舌先张开，亮面沿卷边转进去，收尾时从根部缩短并与撞点分开。</summary>
    /// <param name="canvas">按火舌位置选择人物前方或后方画层。</param>
    /// <param name="point">实际撞点在画层中的位置。</param>
    /// <param name="spread">火舌在地面方向上的伸展量。</param>
    /// <param name="lift">火舌升起的画面高度。</param>
    /// <param name="size">火舌张开时的大小。</param>
    /// <param name="age">这股火舌起动后经过的世界秒数。</param>
    /// <param name="life">这股火舌的寿命。</param>
    /// <param name="turn">卷边的方向和弯曲程度。</param>
    private static void PaintFlameCurl(PixelWorldCanvas canvas, Vector2 point, Vector2 spread, float lift,
        float size, float age, float life, float turn)
    {
        if (age < 0f || age >= life) return;
        float progress = age / life;
        float open = Smooth(0f, .38f, progress);
        float peel = Smooth(.38f, .98f, progress);
        float drift = Smooth(0f, .84f, progress);
        Vector2 travel = spread - Vector2.up * lift;
        Vector2 crest = point + travel * Lerp(.08f, .82f, drift);
        Vector2 along = ScreenAxis(travel);
        Vector2 across = new Vector2(-along.y, along.x) * Sign(turn);
        float length = size * (.56f + .72f * open - .85f * peel);
        float width = size * (.60f + .42f * open - .75f * peel);
        float bow = Abs(turn) * (.09f + .46f * open - .21f * peel);
        float root = -1.18f + .95f * peel;
        float alpha = 1f - Smooth(.82f, 1f, progress);
        Vector2 At(float advance, float cross) => crest + along * (advance * length) + across * (cross * width);

        string body = progress < .27f ? "#ff9237" : progress < .66f ? "#eb5929" : "#a33927";
        canvas.Poly(body, alpha,
            At(root, -.04f), At(root + .22f, -.44f), At(-.23f, -.69f), At(.15f, -.63f),
            At(.43f, -.73f), At(.84f, -.50f), At(1.07f, -.19f), At(.98f, .26f),
            At(.66f, .50f + bow), At(.32f, .56f + bow), At(.55f, .26f + .18f * bow),
            At(.28f, .14f), At(.02f, .52f), At(root + .27f, .36f));
        string underside = progress < .57f ? "#d24724" : "#813026";
        canvas.Poly(underside, alpha,
            At(root, -.04f), At(root + .27f, .36f), At(.02f, .52f), At(.28f, .14f),
            At(-.13f, .22f), At(root + .27f, .05f));
        string crestColor = progress < .30f ? "#ffcb60" : progress < .62f ? "#ff9739" : "#d34b28";
        canvas.Poly(crestColor, alpha,
            At(-.39f + .23f * peel, -.22f), At(.15f, -.63f), At(.43f, -.73f),
            At(.84f, -.50f), At(.98f, -.16f), At(.89f, .19f), At(.64f, .48f + bow),
            At(.42f, .51f + bow), At(.70f, .18f + .13f * bow), At(.58f, -.15f),
            At(.23f, -.29f), At(-.02f, -.05f));
        float glow = alpha * (1f - Smooth(.43f, .70f, progress));
        if (glow <= 0f) return;
        string rim = progress < .26f ? "#ffdc83" : "#ffb446";
        canvas.Poly(rim, glow,
            At(-.16f, -.29f), At(.22f, -.55f), At(.43f, -.73f), At(.73f, -.54f),
            At(.83f, -.31f), At(.55f, -.37f), At(.35f, -.46f), At(.06f, -.20f));
        canvas.Poly(rim, glow * .87f,
            At(.91f, .03f), At(.89f, .19f), At(.64f, .48f + bow),
            At(.49f, .50f + bow), At(.72f, .27f + .24f * bow));
    }

    /// <summary>先甩出细长火星，再让较厚的断焰沿较低的弧线飞离，冷成小块。</summary>
    /// <param name="point">实际撞点在画层中的位置。</param>
    /// <param name="axis">火球推进的画面方向。</param>
    /// <param name="shape">火屑沿实际爆区的宽窄开始散开。</param>
    /// <param name="radius">最终爆区半径，单位为画布像素。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    /// <param name="seed">本次施放的编号。</param>
    private void PaintBasicEmbers(Vector2 point, Vector2 axis, in CombatFootprint shape, float radius,
        float age, int seed)
    {
        if (age >= .49f) return;
        Vector2 side = new(-axis.y, axis.x);
        for (int index = 0; index < 15; index++)
        {
            bool spark = index < 9;
            float scatter = Noise(index, seed + 41);
            float delay = (spark ? .005f : .069f) + scatter * (spark ? .034f : .069f);
            float life = (spark ? .15f : .24f) + .10f * Noise(index, seed + 12);
            float progress = (age - delay) / life;
            if (progress < 0f || progress >= 1f) continue;

            float angle = index * 2.39996f + .71f * Noise(index, seed + 27);
            Vector2 ray = shape.Project(axis * (.40f + .86f * Cos(angle)) + side * Sin(angle));
            float travel = progress * (2f - progress);
            float distance = radius * (spark
                ? Lerp(.27f, 1.06f + .46f * scatter, travel)
                : Lerp(.43f, .80f + .34f * scatter, travel));
            float lift = radius * (spark ? .21f + .41f * scatter : .18f + .19f * scatter);
            Vector2 chip = point + ray * distance - Vector2.up * (4f * progress * (1f - progress) * lift);
            float size = radius * (spark ? .045f + .022f * scatter : .083f + .051f * scatter);
            float alpha = 1f - Smooth(.67f, 1f, progress);
            if (spark && progress < .47f)
            {
                Vector2 heading = ScreenAxis(ray * (1f - progress) - Vector2.up * (.37f - .74f * progress));
                Vector2 tail = chip - heading * Max(2f, size * Lerp(4f, 1f, progress));
                front.Bar(chip, tail, Max(.55f, size * .46f), "#c44925", alpha);
                front.Bar(chip, Vector2.Lerp(chip, tail, .58f), .55f, "#ffb748", alpha);
                continue;
            }

            size = Max(1f, size * (1f - .64f * progress));
            string color = progress < .38f ? "#ef6c2b" : progress < .66f ? "#be4927" : "#803628";
            front.Box(chip.x - size * .5f, chip.y - size * .4f, size, size * .78f, color, alpha);
            if (!spark && progress < .36f)
                front.Box(chip.x - size * .39f, chip.y - size * .35f, size * .52f, 1f, "#ffad49", alpha);
        }
    }

    /// <summary>顺来势甩出的火屑飞得更远，两侧的暗屑晚一些离开撞点。</summary>
    /// <param name="point">按实际接触高度换算的画面位置。</param>
    /// <param name="axis">撞击在画面中的来向。</param>
    /// <param name="shape">实际爆区的方向和宽窄。</param>
    /// <param name="radius">最终爆区半径，单位为画布像素。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    /// <param name="seed">火屑使用的施放编号。</param>
    private void PaintContactEmbers(Vector2 point, Vector2 axis, in CombatFootprint shape, float radius, float age, int seed)
    {
        if (age < .045f || age >= .49f) return;
        Vector2 side = new(-axis.y, axis.x);
        for (int index = 0; index < 12; index++)
        {
            bool forward = index < 8;
            float delay = (forward ? .045f : .075f) + .045f * Noise(index, seed + 5);
            float progress = (age - delay) / ((forward ? .22f : .18f) + .14f * Noise(index, seed + 12));
            if (progress < 0f || progress >= 1f) continue;
            float lateral = (Noise(index, seed + 27) - .5f) * (forward ? 1.18f : 1.80f);
            Vector2 ray = shape.Project(axis * (forward ? .92f : -.38f) + side * lateral);
            float distance = radius * Lerp(.16f, .58f + .48f * Noise(index, seed + 41), progress * (2f - progress));
            float lift = radius * progress * (1f - progress) * Lerp(.52f, 1.38f, Noise(index, seed + 52));
            Vector2 chip = point + ray * distance - Vector2.up * lift;
            float size = Max(1f, radius * (.043f + .048f * Noise(index, seed + 63)) * (1f - .45f * progress));
            float alpha = .94f * (1f - Smooth(.58f, 1f, progress));
            string color = forward && progress < .23f ? "#ffae4f" : progress < .54f ? "#cf4d29" : "#842a24";
            if (forward && progress < .37f)
                front.Bar(chip, chip - ray * (size * Lerp(2.3f, .70f, progress / .37f)), size * .50f, color, alpha);
            else
                front.Box(chip.x - size * .5f, chip.y - size * .5f, size, size, color, alpha);
        }
    }

    /// <summary>陨火触地的重心在底部。短暂亮核被压散，热碎屑沿低角度甩向四周。</summary>
    private void PaintMeteorImpact(Vector2 point, Vector2 axis, float radius, float area,
        float age, int seed, bool touchesGround)
    {
        float force = 1f - Smooth(.092f, .33f, age);
        if (area >= .55f && force > .015f)
            front.MeteorImpact(point, axis, radius, area, age, seed, touchesGround);
        PaintHotFragments(point, axis, radius, age, seed, 20, touchesGround);
    }

    /// <summary>火星按初速甩出，逐渐变暗。地面落点还会带起几粒重而暗的炽屑。</summary>
    private void PaintHotFragments(Vector2 point, Vector2 forward, float radius, float age, int seed, int count, bool grit)
    {
        if (age < .021f || age > .49f) return;
        IPixelWorldMarks frontMarks = FrontMarks;
        for (int i = 0; i < count; i++)
        {
            float t = (age - .021f) / (.21f + Noise(i, seed + 19) * .26f);
            if (t >= 1f) continue;
            float angle = i * 2.39996f + seed * .083f;
            Vector2 ray = new Vector2(Cos(angle), Sin(angle)) * .81f + forward * .19f;
            float distance = radius * (.29f + Noise(i, seed + 4) * .73f) * (1f - (1f - t) * (1f - t));
            bool heavy = grit && i % 4 == 0;
            float lift = 4f * t * (1f - t) * radius * (heavy ? .19f : .26f + Noise(i, seed + 38) * .22f);
            Vector2 chip = point + ray * distance - Vector2.up * lift;
            string color = heavy ? (t < .34f ? "#ad5935" : "#64382a") : t < .25f ? "#ffe4aa" : t < .63f ? "#fb9b48" : "#b83d23";
            float size = Max(1f, radius * (heavy ? .072f : .039f));
            frontMarks.Box(chip.x, chip.y, size, heavy ? size * .65f : size, color, (1f - t) * (heavy ? .90f : .74f));
        }
    }

    private static Vector2 ScreenAxis(Vector2 direction) => direction.sqrMagnitude < .0001f ? Vector2.right : direction.normalized;
}
