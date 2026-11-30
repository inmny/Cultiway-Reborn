using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>给窄刃画出铁阙巨相。外层铁影从刃尖上方展开，地面实线仍标记原刃能及的位置。</summary>
/// <param name="root">本次施放的画层根。</param>
/// <param name="centre">真实刃线中点。</param>
/// <param name="face">中阙为零，两翼分别斜向东西。</param>
/// <param name="appearance">阵位的外观大小及生长时长。</param>
/// <param name="seed">实际施放编号派生的碎片种子。</param>
internal sealed class HangingBladeGrandDrawing(Transform root, Vector2 centre, int face,
    SpellAppearance appearance, int seed) : IDisposable
{
    /// <summary>回收外层铁片的时长。原刃在更短时间内收势。</summary>
    internal const float RecoverFor = .58f;

    /// <summary>把画面数值换算成地块并固定刃尖的画布局部坐标。</summary>
    private const int Density = 8;
    private const int GroundWidth = 176, GroundHeight = 64, AirWidth = 480, AirHeight = 208;
    private static readonly Vector2 GroundOrigin = new(GroundWidth * .5f, GroundHeight * .5f),
        Tip = new(AirWidth * .5f, 178f);

    /// <summary>暗边、冷铁、斜切面、铜饰及接触亮屑。</summary>
    private const string Dark = "#16283A", Iron = "#52869D", Plate = "#A8D6DE", Fold = "#385B71",
        Bevel = "#F0FCED", Brass = "#FFC980", Flash = "#FFF6C8";

    /// <summary>分别收放地面刻痕和铁阙剪影。</summary>
    private readonly PixelWorldCanvas ground = new(root, "悬剑 · 阙影", RenderSortingLayerNames.Objects_4,
        -105, GroundWidth, GroundHeight, Density);
    private readonly PixelWorldCanvas air = new(root, "悬剑 · 铁阙", RenderSortingLayerNames.EffectsTop_5,
        0, AirWidth, AirHeight, Density);

    /// <summary>随原刃下降和触碰，逐步扩开肩甲与地面刻痕，最后从触点向两侧掉落。</summary>
    /// <param name="time">本阵位经过的时间。</param>
    /// <param name="height">实际刃口离地高度。</param>
    /// <param name="age">实际接触之前为负，之后为接触年龄。</param>
    /// <param name="contact">墙、屏障或实地上的真实触点。</param>
    /// <param name="blocked">是否停在墙顶或屏障。</param>
    internal void Draw(float time, float height, float age, Vector3 contact, bool blocked,
        Vector2? position = null, float? size = null)
    {
        if (position.HasValue) centre = position.Value;
        float strength = size.HasValue ? (size.Value - 1f) / 5f :
            Clamp01((appearance.At(time, appearance.Seconds) - 1f) / 5f);
        float opening = SmoothStep(0f, 1f, InverseLerp(.025f, .22f, time));
        float drop = InverseLerp(HangingBladeCast.FallAt, HangingBladeCast.FallAt + HangingBladeCast.FallFor, time);
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * (height + (Tip.y - AirHeight * .5f) / Density), false);
        ground.Clear();
        air.Clear();
        if (age < 0f)
        {
            DrawMarks(strength, InverseLerp(0f, .06f, time), drop);
            DrawSteel(strength, opening, drop, 0f);
        }
        else
        {
            float fold = InverseLerp(0f, .29f, age);
            if (fold < 1f) DrawSteel(strength, opening, 1f, fold);
            if (!blocked) DrawLanding(contact, strength, age);
            DrawSplinters(contact, height, strength, age, blocked);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>按生长阶段伸出两组铜刻。与刃口留空，区别于中间的真实窄带。</summary>
    /// <param name="strength">外形已经长出的比例。</param>
    /// <param name="opening">成形进度。</param>
    /// <param name="drop">下坠进度。</param>
    private void DrawMarks(float strength, float opening, float drop)
    {
        float reach = Lerp(20f, 76f, strength);
        float depth = Lerp(6f, 22f, strength) * Lerp(.75f, 1f, opening);
        float half = HangingBladeCast.HalfSpan * Density;
        Vector2 left = GroundOrigin - Vector2.right * half, right = GroundOrigin + Vector2.right * half;
        ground.Bar(left, right, 3.3f, Dark, opening);
        ground.Bar(left, right, 1.6f, Brass, opening * Lerp(.62f, 1f, drop));
        for (int sign = -1; sign <= 1; sign += 2)
        for (int row = -1; row <= 1; row += 2)
        {
            Vector2 outer = GroundOrigin + new Vector2(sign * reach, row * depth);
            Vector2 joint = outer + new Vector2(-sign * Lerp(2f, 10f, strength), -row * 2f);
            Vector2 inner = GroundOrigin + new Vector2(sign * 7f, row * depth * .54f);
            ground.Bar(inner, joint, Lerp(1.5f, 3f, strength), Dark, opening * .86f);
            ground.Bar(Vector2.Lerp(inner, joint, .40f), joint, 1.65f, Plate, opening * .85f);
            ground.Bar(joint, outer, 1.35f, Brass, opening * Lerp(.65f, .95f, drop));
            ground.Box(outer.x, outer.y, 3f, 3f, Plate, opening);
        }
    }

    /// <summary>触地后让亮刃线回暗，抛出的铁片用短影贴地，逐枚熄掉。</summary>
    /// <param name="contact">真实地面接触点。</param>
    /// <param name="strength">铁阙已经长出的比例。</param>
    /// <param name="age">实际触地后经过的时间。</param>
    private void DrawLanding(Vector2 contact, float strength, float age)
    {
        Vector2 delta = contact - centre;
        Vector2 touch = GroundOrigin + new Vector2(delta.x, -delta.y) * Density;
        float half = HangingBladeCast.HalfSpan * Density;
        float edge = 1f - InverseLerp(.04f, .24f, age);
        ground.Bar(touch - Vector2.right * half, touch + Vector2.right * half, 3.6f, Dark, edge);
        ground.Bar(touch - Vector2.right * half, touch + Vector2.right * half, 1.65f, Flash, edge);

        for (int index = 0; index < 9; index++)
        {
            float grain = PixelMotion.Noise(seed, index + 47);
            float since = age - Lerp(.05f, .16f, grain);
            float progress = since / Lerp(.24f, .40f, grain);
            if (progress is < 0f or >= 1f) continue;
            float sign = index % 2 == 0 ? -1f : 1f;
            float run = PixelMotion.EaseOut(progress) * Lerp(18f, 60f, strength);
            Vector2 mark = touch + new Vector2(sign * run * Lerp(.63f, 1f, grain), (grain - .5f) * run * .58f);
            float remain = 1f - InverseLerp(.27f, 1f, progress);
            Vector2 nick = new(sign * (1.5f + grain * 3f) * remain, (grain - .5f) * 4f * remain);
            ground.Bar(mark, mark + nick, 2.3f, Dark, remain * .9f);
            ground.Bar(mark - Vector2.up, mark + nick - Vector2.up, 1.15f, Plate, remain * .84f);
        }
    }

    /// <summary>让铁脊先成形，交叠的肩甲沿高度逐段张开，接触时从肩和尖之间折收。</summary>
    /// <param name="strength">外形已经长出的比例。</param>
    /// <param name="opening">成形进度。</param>
    /// <param name="drop">下坠进度。</param>
    /// <param name="fold">接触后铁面收拢的比例。</param>
    private void DrawSteel(float strength, float opening, float drop, float fold)
    {
        float broad = Lerp(35f, 150f, strength) * opening * (1f - .70f * fold);
        float tall = Lerp(40f, 126f, strength) * Lerp(.68f, 1f, opening) * (1f - .30f * fold);
        float shear = face * broad * Lerp(.54f, .17f, drop);
        float alpha = opening * (1f - fold);
        Vector2 P(float x, float y) => Tip + new Vector2(x + shear * y / tall, -y);
        float leftWidth = broad * (face > 0 ? 1f : face < 0 ? .61f : .86f);
        float rightWidth = broad * (face < 0 ? 1f : face > 0 ? .61f : .86f);
        if (drop > 0f && fold == 0f)
        {
            float wake = Sin(drop * PI) * alpha;
            for (int lane = -1; lane <= 1; lane++)
            {
                float x = lane * broad * .31f;
                air.Bar(P(x, tall * .80f), P(x - shear * .25f, tall + 22f - Abs(lane) * 7f),
                    lane == 0 ? 2.5f : 1.5f, Plate, wake * .75f);
            }
        }

        // 中阙露出对称的横刃。两翼的长刃与斜背各偏一侧，叠在一起时也有不同的边。
        Vector2 toeLeft = P(-4f, 0f), toeRight = P(4f, 0f);
        Vector2 edgeLeft = P(-leftWidth, tall * (face < 0 ? .32f : .18f));
        Vector2 edgeRight = P(rightWidth, tall * (face > 0 ? .32f : .18f));
        Vector2 heelLeft = P(-leftWidth * .72f, tall * .61f), heelRight = P(rightWidth * .72f, tall * .61f);
        Vector2 neckLeft = P(-broad * .21f, tall * .76f), neckRight = P(broad * .21f, tall * .76f);
        float ridgeX = face == 0 ? broad * Lerp(-.19f, .21f, drop) : face * broad * Lerp(-.17f, .26f, drop);
        Vector2 ridge = P(ridgeX, tall * .57f), bevel = P(ridgeX * .51f, tall * .27f);
        air.Poly(Dark, alpha, toeLeft, toeRight, edgeRight, heelRight, neckRight, neckLeft, heelLeft, edgeLeft);
        air.Poly(Plate, alpha, toeLeft, bevel, ridge, neckLeft, heelLeft, edgeLeft);
        air.Poly(Fold, alpha, toeRight, edgeRight, heelRight, neckRight, ridge, bevel);
        air.Poly(Iron, alpha, bevel, P(broad * .40f, tall * .34f), heelRight, neckRight, ridge);
        air.Poly(Bevel, alpha, toeLeft, toeRight, edgeRight, P(rightWidth * .89f, tall * .21f),
            bevel, P(-leftWidth * .92f, tall * .23f), edgeLeft);
        air.Poly(Plate, alpha * .76f, toeLeft, toeRight, P(rightWidth * .67f, tall * .14f),
            P(-leftWidth * .59f, tall * .11f));
        air.Bar(edgeLeft, heelLeft, 1.65f, Bevel, alpha);
        air.Bar(heelRight, edgeRight, 2.05f, Dark, alpha);
        air.Bar(bevel, ridge, Lerp(1.3f, 2.5f, strength), Bevel, alpha);

        // 向下扣住刃背的护格与剑柄，用方块收住斜面的轮廓。
        Vector2 guardLeft = P(-broad * (face == 0 ? .55f : .40f), tall * .72f);
        Vector2 guardRight = P(broad * (face == 0 ? .55f : .40f), tall * .72f);
        air.Bar(guardLeft, guardRight, Lerp(2f, 5f, strength), Dark, alpha);
        air.Bar(guardLeft, guardRight, Lerp(1f, 2.4f, strength), Brass, alpha);
        air.Bar(P(0f, tall * .76f), P(0f, tall), Lerp(2f, 4.2f, strength), Fold, alpha);
        air.Bar(P(-broad * .15f, tall), P(broad * .15f, tall), 2.15f, Brass, alpha);
        for (int rib = 1; rib <= 4; rib++)
        {
            float y = tall * (.30f + rib * .075f);
            float detail = alpha * InverseLerp(rib * .08f, .55f, strength);
            float etched = leftWidth * (.70f - rib * .075f);
            Vector2 start = P(-etched, y), bend = P(-etched * .57f, y + tall * .032f);
            air.Bar(start, bend, 1.65f, Iron, detail);
            air.Bar(bend, P(ridgeX * .61f, y + tall * .045f), 1.1f, Iron, detail);
        }
    }

    /// <summary>由实际触点发出铁屑。挡住时向较窄的两侧反跳，触地时沿地面扇开。</summary>
    /// <param name="contact">实际触点。</param>
    /// <param name="height">上一画格停住时的刃高。</param>
    /// <param name="strength">外形已经长出的比例。</param>
    /// <param name="age">接触后的时间。</param>
    /// <param name="blocked">是否被挡面截断。</param>
    private void DrawSplinters(Vector3 contact, float height, float strength, float age, bool blocked)
    {
        Vector2 delta = (Vector2)contact - centre;
        Vector2 touch = Tip + new Vector2(delta.x, -delta.y - (contact.z - height)) * Density;
        float flash = 1f - InverseLerp(.01f, .16f, age);
        air.Bar(touch - Vector2.right * 4f, touch + Vector2.right * 4f, 1.1f, Flash, flash);
        int count = 6 + FloorToInt(strength * 12f);
        for (int index = 0; index < count; index++)
        {
            float grain = PixelMotion.Noise(seed, index);
            float progress = (age - .045f * grain) / Lerp(.21f, .52f, grain);
            if (progress is < 0f or >= 1f) continue;
            float travel = (index % 2 == 0 ? -1f : 1f) * (blocked ? .34f : 1f) * Lerp(11f, 52f, grain) * strength;
            float rise = 4f * progress * (1f - progress) * Lerp(7f, 26f, grain);
            Vector2 bit = touch + new Vector2(travel * progress, -rise + (index % 3 - 1) * 5f * progress);
            float fade = 1f - InverseLerp(.48f, 1f, progress);
            Vector2 shardEnd = bit + new Vector2(Sign(travel) * Lerp(2f, 9f, grain), progress * 6f - 3f) * fade;
            air.Bar(bit, shardEnd, Lerp(1f, 2.8f, grain) * fade, grain > .39f ? Bevel : Iron, fade);
        }
    }

    /// <summary>归还脚边和空中的专属画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
