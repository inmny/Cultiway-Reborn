using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画一片折光以及触地后错时退去的浅亮裂边和紫褐暗根。</summary>
internal sealed class ClearCorruptionDrawing : IDisposable
{
    /// <summary>地面以一格为边界，光片画布留出飞行轮廓的空间。</summary>
    private const int Density = 20, FlightSize = 44;

    /// <summary>光片的深折面、淡绿色主体和短亮尖。</summary>
    private const string Fold = "#485D54", Face = "#9FC5A0", Crest = "#CDE0B1", Glint = "#F6ECC2";

    /// <summary>分别放置飞行薄片和一格内的暗根。</summary>
    private readonly PixelWorldCanvas flight, surface;

    /// <summary>只在巨相下持有的折光画层。像素密度保持固定，整片光按世界尺寸作画。</summary>
    private const int FoldSize = 720, FoldDensity = 16;
    private readonly PixelWorldCanvas raisedFold;

    /// <summary>该格中心相对于实际触点的位置和光片的两个轴。</summary>
    private Vector2 offset;
    private readonly Vector2 direction, side;

    /// <summary>让触地后的像素全部裁在该格，保留原版地面和人物的遮挡。</summary>
    /// <param name="parent">本次施放的画布根。</param>
    /// <param name="centre">待洗格的中心。</param>
    /// <param name="touch">光片的触地点。</param>
    /// <param name="direction">实际出手来向。</param>
    /// <param name="grand">是否需要在确认清洗后画巨相。</param>
    internal ClearCorruptionDrawing(Transform parent, Vector2 centre, Vector2 touch, Vector2 direction, bool grand)
    {
        offset = centre - touch;
        this.direction = direction;
        side = new Vector2(-direction.y, direction.x);
        flight = new PixelWorldCanvas(parent, "洗蚀 · 浅光", RenderSortingLayerNames.EffectsTop_5, 0,
            FlightSize, FlightSize, Density);
        surface = new PixelWorldCanvas(parent, "洗蚀 · 裂根", RenderSortingLayerNames.EffectsBack_3, 0,
            Density, Density, Density);
        surface.Place(centre, false);
        if (grand)
            raisedFold = new PixelWorldCanvas(parent, "洗蚀 · 升折", RenderSortingLayerNames.EffectsTop_5, 1,
                FoldSize, FoldSize, FoldDensity);
    }

    /// <summary>用实际碰到的格心和触点摆放洗净画层。</summary>
    internal void PlaceTarget(Vector2 centre, Vector2 touch)
    {
        offset = centre - touch;
        surface.Place(centre, false);
    }

    /// <summary>以深折面托住一段浅光，越贴近地面就越薄、越宽。</summary>
    /// <param name="tip">光片前端的实际位置和离地高度。</param>
    /// <param name="length">从尖端到暗尾的长度。</param>
    /// <param name="width">折面的半宽。</param>
    /// <param name="opacity">当前可见程度。</param>
    internal void Sliver(Vector3 tip, float length, float width, float opacity)
    {
        flight.Clear();
        flight.Place((Vector2)tip + Vector2.up * tip.z, false);
        Vector2 At(float along, float across, float lift = 0f)
        {
            Vector2 point = direction * (length * along) + side * (width * across) + Vector2.up * lift;
            return new Vector2(FlightSize * .5f + point.x * Density, FlightSize * .5f - point.y * Density);
        }

        float rise = Min(.15f, tip.z * .26f);
        Vector2 nose = At(0f, 0f), toe = At(-.21f, -.72f),
            heel = At(-.80f, -.55f), tail = At(-1f, .22f);
        Vector2 lip = At(-.30f, .79f, rise), back = At(-.64f, .94f, rise), pleat = At(-.50f, .04f, rise * .5f);
        flight.Poly(Fold, opacity, tail, back, lip, nose, toe, heel);
        flight.Poly(Face, opacity, tail, back, lip, nose, toe, pleat);
        flight.Poly(Crest, opacity, back, lip, nose, toe, pleat);
        flight.Poly(Glint, opacity, Vector2.Lerp(back, lip, .65f), lip, nose, Vector2.Lerp(nose, pleat, .45f));
        flight.Publish();
    }

    /// <summary>光片触地后压成破碎亮边，随暗根退开，透出原版草皮的颜色和纹理。</summary>
    /// <param name="touch">光片实际接触的位置。</param>
    /// <param name="age">实际洗净后的世界秒数。</param>
    internal void Wash(Vector3 touch, float age)
    {
        float crush = InverseLerp(0f, .085f, age);
        Sliver(touch, Lerp(.73f, .27f, crush), Lerp(.23f, .10f, crush), 1f - crush);
        surface.Clear();
        float travel = SmoothStep(0f, 1.13f, InverseLerp(0f, .23f, age));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.15f, .32f, age));
        surface.SpellInk(PixelSpellInk.CorruptionWash, new Rect(0, 0, Density, Density),
                new Vector4(offset.x, offset.y, direction.x, direction.y), new Vector4(Density, travel, fade, crush));
        surface.Publish();
    }

    /// <summary>施放结束或换世界时回收两张临时画布。</summary>
    public void Dispose()
    {
        flight.Dispose();
        surface.Dispose();
        raisedFold?.Dispose();
    }
}
