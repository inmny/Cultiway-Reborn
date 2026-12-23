using Cultiway.Core.Skills.Visuals;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>辅助与功能法术使用的声明式世界视觉配置。</summary>
internal static class SkillWorldVisualProfiles
{
    /// <summary>抬升地形时的尘土与碎石反馈。</summary>
    public static SkillWorldVisualProfile RaiseTerrain { get; } = Local(
        SkillLocalEffectVisualKind.RaiseTerrain,
        Color32(171, 126, 70),
        Color32(105, 79, 53),
        Color32(231, 191, 112));

    /// <summary>降低地形时的收拢尘土与碎石反馈。</summary>
    public static SkillWorldVisualProfile LowerTerrain { get; } = Local(
        SkillLocalEffectVisualKind.LowerTerrain,
        Color32(124, 91, 62),
        Color32(78, 61, 52),
        Color32(191, 158, 108));

    /// <summary>填水时的扩散水纹与气泡反馈。</summary>
    public static SkillWorldVisualProfile FillWater { get; } = Local(
        SkillLocalEffectVisualKind.FillWater,
        Color32(55, 169, 224),
        Color32(29, 96, 157),
        Color32(183, 239, 255));

    /// <summary>排水时的收缩漩涡与气泡反馈。</summary>
    public static SkillWorldVisualProfile DrainWater { get; } = Local(
        SkillLocalEffectVisualKind.DrainWater,
        Color32(42, 132, 191),
        Color32(23, 68, 124),
        Color32(151, 223, 247));

    /// <summary>自然生长法阵、枝蔓环、根纹环与萌芽反馈。</summary>
    public static SkillWorldVisualProfile NatureGrowthField { get; } = new()
    {
        Field = new SkillFieldVisualProfile
        {
            BoundaryColor = Color32(92, 181, 76, 205),
            AccentMinRadius = 2.8f,
            PrimaryRing = Ring(
                SkillGlyphShape.Branch,
                10,
                0.8f,
                4f,
                Color32(80, 182, 70)),
            SecondaryRing = Ring(
                SkillGlyphShape.Branch,
                5,
                0.55f,
                -2f,
                Color32(54, 115, 56),
                0.14f,
                0.25f,
                0.42f),
            AccentRing = Ring(
                SkillGlyphShape.Mark,
                4,
                0.67f,
                -2f,
                Color32(192, 238, 147),
                0.10f,
                0.22f,
                0.32f)
        },
        LocalEffect = SkillLocalEffectVisualKind.NatureGrowth,
        PrimaryColor = Color32(77, 181, 69),
        SecondaryColor = Color32(77, 106, 48),
        GlowColor = Color32(217, 250, 158)
    };

    /// <summary>施肥成功时使用原版肥料颗粒和低矮生长脉冲。</summary>
    public static SkillWorldVisualProfile Fertilize { get; } = Local(
        SkillLocalEffectVisualKind.Fertilize,
        Color32(132, 183, 83),
        Color32(116, 78, 43),
        Color32(217, 232, 126));

    /// <summary>创建一个只包含局部成功反馈的视觉配置。</summary>
    private static SkillWorldVisualProfile Local(
        SkillLocalEffectVisualKind kind,
        Color primary,
        Color secondary,
        Color glow)
    {
        return new SkillWorldVisualProfile
        {
            LocalEffect = kind,
            PrimaryColor = primary,
            SecondaryColor = secondary,
            GlowColor = glow
        };
    }

    /// <summary>创建一个环形图元配置。</summary>
    private static SkillGlyphRingVisualProfile Ring(
        SkillGlyphShape shape,
        int count,
        float radiusRatio,
        float rotationSpeed,
        Color color,
        float sizeRadiusFactor = 0.18f,
        float minWorldSize = 0.32f,
        float maxWorldSize = 0.55f)
    {
        return new SkillGlyphRingVisualProfile
        {
            Shape = shape,
            Count = count,
            RadiusRatio = radiusRatio,
            RotationSpeed = rotationSpeed,
            Color = color,
            SizeRadiusFactor = sizeRadiusFactor,
            MinWorldSize = minWorldSize,
            MaxWorldSize = maxWorldSize
        };
    }

    /// <summary>以字节颜色构造 Unity 颜色，避免配置中散落难读的小数。</summary>
    private static Color Color32(byte r, byte g, byte b, byte a = 255)
    {
        return new UnityEngine.Color32(r, g, b, a);
    }
}
