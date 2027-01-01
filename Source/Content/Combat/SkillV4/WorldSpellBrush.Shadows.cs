using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>已经按自身细部绘制地影的形体，避免在手绘投影上再盖一次包围体。</summary>
internal interface ISpellShadowArt { }

/// <summary>立体画稿可提供可见底面。未指定时沿用碰撞体推算的地影。</summary>
internal interface IShadowFootprint
{
    /// <summary>相对于法体半宽的横向与纵向半径。</summary>
    Vector2 Footprint { get; }
}

internal sealed partial class WorldSpellBrush
{
    /// <summary>同一施放的法体、施法源、投送物合用一张地面画布。</summary>
    private PixelWorldCanvas shade;

    /// <summary>只在第一次投影时加入场地所属的地层，低于地面提示与触地反馈。</summary>
    internal PixelWorldCanvas Shade => shade ??= PixelWorldCanvas.ShadowPlane(root, worldArea);

    /// <summary>取实际成形的实体截面。地表作用区、附身和人物的原版脚影由各自的画层负责。</summary>
    public void PaintShadow(in SpellFrame frame, SpellRecipe recipe, float formed)
    {
        if (!Config.shadows_active || formed <= .02f || recipe.Shape is ISpellShadowArt or IWorldSpellGroundBurst ||
            recipe.SurfaceBound || recipe.WornProtection || recipe.Extent == SpellExtent.Surface) return;
        if (recipe.Extent is SpellExtent.Strike or SpellExtent.Attached &&
            !frame.MovingPreparation && recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still) return;

        SpellVolume volume = recipe.Shape.Measure(frame);
        Vector3 half = volume.Half;
        if (volume.Centre.z <= .04f || half.x <= 0f || half.y <= 0f) return;
        if (half.z < .055f)
        {
            // 修地等投送只声明了最终作用地格，运动中的光核只留细小投影。
            if (frame.Position.z > .1f && recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still)
            {
                float r = Mathf.Min(.21f * frame.DetailScale, Mathf.Min(half.x, half.y)) * formed;
                Shade.Shadow(frame.Position, r, r * .61f, formed * .75f);
            }
            return;
        }
        // 浅薄的场、波面和扫掠范围没有与之同宽的实体。
        float minor = Mathf.Min(half.x, half.y);
        if (minor > half.z * 4f) return;
        float amount = Mathf.SmoothStep(0f, 1f, formed);
        if (recipe.Shape is IShadowFootprint { Footprint: var baseSize } && baseSize.x > 0 && baseSize.y > 0)
        {
            float scale = half.x * formed;
            Shade.Shadow(volume.Centre, baseSize.x * scale, baseSize.y * scale, amount, frame.Side);
            return;
        }
        Vector2 axis = volume.Forward;
        float length = half.y, width = half.x;
        if (length < width)
        {
            (width, length) = (length, width);
            axis = Vector2.Perpendicular(axis);
        }
        if (length > width * 2f)
            Shade.Shadow(volume.Centre, length * formed, width * formed, amount, axis, PixelShadow.Outline.Shaft);
        else
            Shade.Shadow(volume.Centre, length * formed, width * .64f * formed, amount,
                length < width * 1.15f ? Vector2.right : axis);
    }
}
