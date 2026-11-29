using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用有厚度的岩面、短促压缩和贴地退势画出一次斜顶。</summary>
internal sealed partial class StoneWedgeDrawing : IDisposable
{
    /// <summary>每格的像素数，以及覆盖脚点、楔尖和余屑的画布大小。</summary>
    private const int Density = 16, Size = 56;

    /// <summary>岩石从暗脚、断面到受光顶面所用的实色。</summary>
    private const string Ink = "#302824", Dark = "#514038", Stone = "#785d4b", Cut = "#97806a",
        Light = "#bc9d77", Rim = "#d8bb8c", Contact = "#f4d7a0", Dust = "#907758";

    /// <summary>地面影和土屑与离地岩面分开画。</summary>
    private readonly PixelWorldCanvas ground, rock;

    /// <summary>每次施放用自己的稳定余屑走势。</summary>
    private readonly int seed;

    /// <summary>巨相留出岩层展开的画布，普通石楔使用原尺寸。</summary>
    private readonly SpellAppearance appearance;
    private readonly int size;

    /// <summary>建立脚下图层和能在原版建筑外缘显示的楔面图层。</summary>
    /// <param name="parent">专属施放的图层根。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="appearance">本次生成岩层所用的外观。</param>
    internal StoneWedgeDrawing(Transform parent, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        size = appearance.Target > 1f ? 512 : Size;
        ground = new PixelWorldCanvas(parent, "石楔 · 脚下", RenderSortingLayerNames.Objects_4, -105,
            size, size, Density);
        rock = new PixelWorldCanvas(parent, "石楔 · 岩面", RenderSortingLayerNames.EffectsTop_5, 0,
            size, size, Density);
    }

    /// <summary>从压低的短石脚过渡到完整楔形。命中后楔尖先压扁，再沿原根部回落。</summary>
    /// <param name="root">当前石脚或空收位置。</param>
    /// <param name="forward">建筑受击边的实际入射方向。</param>
    /// <param name="contact">锁定的建筑实际接触点。</param>
    /// <param name="age">施放经过的秒数。</param>
    /// <param name="raised">已经顶出的进度。</param>
    /// <param name="after">进入收势后的秒数，尚未收势时为负数。</param>
    /// <param name="struck">原版建筑确实扣除了生命值。</param>
    internal void Draw(Vector2 root, Vector2 forward, Vector2 contact, float age, float raised, float after, bool struck)
    {
        ground.Place(root, false);
        rock.Place(root, false);
        ground.Clear();
        rock.Clear();

        float settle = after < 0f ? 0f : SmoothStep(0f, 1f, InverseLerp(struck ? .042f : .01f, struck ? .21f : .15f, after));
        float load = after < 0f ? SmoothStep(0f, 1f, InverseLerp(.018f, .11f, age)) : 1f;
        float rise = raised;
        if (after >= 0f && !struck)
            rise = Max(Min(raised, .38f), .28f * Sin(PI * InverseLerp(-.035f, .15f, after)));
        float length = Lerp(.21f, StoneWedgeCast.Setback, rise) * Lerp(1f, .30f, settle);
        float height = Lerp(.055f, .51f, rise) * (1f - .64f * SmoothStep(0f, 1f, InverseLerp(0f, .09f, Max(0f, after))));
        float width = Lerp(.17f, StoneWedgeCast.HalfWidth, load) * Lerp(1f, .65f, settle);
        float alpha = load * (1f - settle);
        var view = new WedgeView(forward, size);
        if (alpha > .02f)
        {
            ground.Poly(Ink, alpha * .64f, view.At(-.16f, 0f), view.At(.09f, -width * 1.18f),
                view.At(length * .90f, -width * .76f), view.At(length, 0f),
                view.At(length * .73f, width * .87f), view.At(.04f, width * 1.16f));
        }
        if (appearance.Target > 1f)
            DrawEscarpment(view, age, raised, after, struck, load, settle, contact - root);
        if (alpha > .02f)
        {
            DrawRock(view, length, width, height, load, alpha);
        }
        if (after >= 0f)
        {
            DrawSettle(view, after, struck);
            if (struck) DrawContact(view, contact - root, after);
        }

        ground.Publish();
        rock.Publish();
    }

    /// <summary>暗侧面撑住轮廓，浅色斜面把宽脚的力引到窄楔口。</summary>
    /// <param name="view">实际入射方向对应的屏幕投影。</param>
    /// <param name="length">这拍楔口离脚点的距离。</param>
    /// <param name="width">这拍岩脚的半宽。</param>
    /// <param name="height">楔口上沿高度。</param>
    /// <param name="load">掌握脚下压实程度的进度。</param>
    /// <param name="alpha">当前实体的可见程度。</param>
    private void DrawRock(WedgeView view, float length, float width, float height, float load, float alpha)
    {
        float near = view.Across.y > 0f ? -1f : 1f;
        float rim = width * .43f;
        float lip = height * .56f;
        Vector2 heel = view.At(0f, 0f, .06f * load);
        Vector2 shoulder = view.At(length * .28f, near * width, .08f * load);
        Vector2 crown = view.At(length * .24f, -near * width * .81f, height * .31f + .025f);
        Vector2 bladeNear = view.At(length, near * rim, height * .84f);
        Vector2 bladeFar = view.At(length, -near * rim, height);
        Vector2 baseHeel = view.At(.04f, near * width * .61f, -.055f);
        Vector2 baseShoulder = view.At(length * .42f, near * width, -.035f);
        Vector2 baseBlade = view.At(length, near * rim, lip);

        rock.Poly(Ink, alpha, heel, crown, bladeFar, bladeNear, baseBlade, baseShoulder, baseHeel);
        rock.Poly(Dark, alpha, heel, shoulder, bladeNear, baseBlade, baseShoulder, baseHeel);
        rock.Poly(Stone, alpha, shoulder, view.At(length * .61f, near * width * .69f, height * .44f),
            baseBlade, baseShoulder);
        rock.Poly(Cut, alpha, heel, crown, bladeFar, bladeNear, shoulder);
        rock.Poly(Light, alpha, crown, bladeFar, bladeNear,
            view.At(length * .58f, near * width * .29f, height * .47f));
        rock.Poly(Stone, alpha, heel, shoulder,
            view.At(length * .55f, near * width * .45f, height * .36f), crown);
        if (view.Forward.y <= 0f)
            rock.Poly(Stone, alpha, bladeNear, bladeFar, view.At(length, -near * rim, lip), baseBlade);
        if (height > .14f)
            rock.Bar(Vector2.Lerp(crown, bladeFar, .30f), bladeFar, .56f, Rim, alpha);
    }

    /// <summary>只在真实扣血的接点短促压亮楔口，让石屑往来向散开。</summary>
    /// <param name="view">实际入射方向对应的屏幕投影。</param>
    /// <param name="offset">从地面根部到真实建筑接点的位移。</param>
    /// <param name="after">接触以后经过的秒数。</param>
    private void DrawContact(WedgeView view, Vector2 offset, float after)
    {
        float length = Vector2.Dot(offset, view.Forward);
        float height = StoneWedgeCast.ContactHeight;
        float flash = 1f - InverseLerp(.019f, .081f, after);
        if (flash > 0f)
        {
            rock.Poly(Rim, flash, view.At(length - .15f, -.09f, height - .07f),
                view.At(length, -.13f, height - .03f), view.At(length, .12f, height + .04f),
                view.At(length - .06f, .07f, height + .07f));
            rock.Bar(view.At(length, -.063f, height - .02f),
                view.At(length, .065f, height + .04f), .65f, Contact, flash);
        }

        float life = 1f - InverseLerp(.035f, .16f, after);
        if (life <= 0f) return;
        for (int chip = 0; chip < 4; chip++)
        {
            float side = PixelMotion.Noise(seed, chip * 3);
            float back = after * (1.1f + PixelMotion.Noise(seed, chip * 3 + 1) * .58f);
            float lift = height + after * (1.05f + PixelMotion.Noise(seed, chip * 3 + 2) * .55f) - 12f * after * after;
            Vector2 pixel = view.At(length - back, side * (.065f + after * 1.05f), lift);
            rock.Box(pixel.x, pixel.y, chip == 0 ? 2f : 1f, 1f, chip == 0 ? Rim : Cut, life);
        }
    }

    /// <summary>画脚下挤出的几粒碎土，沿原石脚退开并在原地回暗。</summary>
    /// <param name="view">当前石脚的方向。</param>
    /// <param name="after">进入收势后经过的秒数。</param>
    /// <param name="struck">这拍是否实际扣血。</param>
    private void DrawSettle(WedgeView view, float after, bool struck)
    {
        float fade = 1f - InverseLerp(.04f, struck ? .28f : .19f, after);
        if (fade <= 0f) return;
        for (int chip = 0; chip < 7; chip++)
        {
            float scatter = PixelMotion.Noise(seed + 37, chip);
            float walk = (1f - Exp(-after * 13f)) * (.65f + .18f * scatter);
            float side = (chip % 2 == 0 ? -1f : 1f) * (.11f + chip * .035f + walk * .16f);
            Vector2 pixel = view.At(.13f - walk * .54f, side);
            ground.Box(pixel.x, pixel.y, chip < 2 ? 2f : 1f, 1f, chip < 4 ? Dark : Dust, fade * .82f);
        }
    }

    /// <summary>原版世界平面和离地高度投到带整数像素的画布。</summary>
    /// <param name="forward">从石脚通到建筑外沿的平面方向。</param>
    /// <param name="size">画布宽度。</param>
    private readonly struct WedgeView(Vector2 forward, int size)
    {
        /// <summary>楔面的平面前向与横向。</summary>
        internal readonly Vector2 Forward = forward;
        internal readonly Vector2 Across = new(-forward.y, forward.x);

        /// <summary>把岩面的局部点转换成画布坐标。</summary>
        /// <param name="along">沿石楔的距离。</param>
        /// <param name="side">岩面横向的距离。</param>
        /// <param name="height">原版平面上方的高度。</param>
        internal Vector2 At(float along, float side, float height = 0f)
        {
            Vector2 point = Forward * along + Across * side;
            return new Vector2(size * .5f + point.x * Density, size * .5f - (point.y + height) * Density);
        }
    }

    /// <summary>地面发生变化时移去原来的图形。</summary>
    internal void Clear()
    {
        ground.Clear();
        rock.Clear();
        ground.Publish();
        rock.Publish();
    }

    /// <summary>归还本次施放的两张临时画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        rock.Dispose();
    }
}
