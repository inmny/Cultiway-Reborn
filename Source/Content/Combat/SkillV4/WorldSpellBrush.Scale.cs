using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush : ISpellDetailBrush
{
    /// <summary>按配方的作用部位选取纹理挂点。独立提供精确截面的画法自行提交，保留既有身体和模型动作。</summary>
    public void PaintMaterial(in SpellFrame frame, SpellRecipe recipe, bool preparing)
    {
        if (recipe.Material == null || recipe.Shape is IInkBody or FieldOperation || Cast?.Batch == null) return;
        var skin = SpellSkin.For(recipe.Material);
        int seed = Seed + frame.Seed;
        if (recipe.Extent == SpellExtent.Surface)
        {
            // 原有地表负责实际裁边。动态只从已确认地格采样，不扫描整片面积。
            var field = Ground(frame.Seed);
            if (field == null || field.Active.Count == 0 || preparing) return;
            int stride = Mathf.Max(1, (field.Active.Count + 7) / 8);
            for (int i = 0; i < field.Active.Count; i += stride)
            {
                var cell = field.Active[i].Cell;
                Vector2 centre = (Vector2)cell + Vector2.one * .5f;
                Paint(skin.Texture, new(centre, Vector2.right * .29f, Vector2.up * .18f,
                    frame.Age, .68f, 1, seed + i), skin.Color);
            }
            return;
        }

        // 准备阶段尚未形成完整法体，只在出口提示蓄力，不预演命中。
        float size = Mathf.Clamp(Mathf.Sqrt(frame.DetailScale), .48f, 2.4f);
        if (preparing)
        {
            if (frame.Progress > .06f && !Crowded(frame.Position, 5))
                Paint(InkPatterns.Gather, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                    frame.Age, frame.Progress, size * .54f, seed), skin.Color, 1.1f);
            return;
        }
        var volume = recipe.Shape.Measure(frame);
        Vector2 centrePoint = InkPose.Project(volume.Centre);
        if (Crowded(volume.Centre, 8)) return;
        float time = frame.Age;
        float phase = Mathf.Clamp01(time * 12 + .28f);
        Vector2 x, y;
        if (recipe.Shape is ISpellTravel)
        {
            // 跟实际脚点和当前速度，停步后不再拉长尾迹。
            Vector2 velocity = frame.Velocity;
            if (velocity.sqrMagnitude < .01f) return;
            x = Vector2.ClampMagnitude(velocity * Mathf.Min(time, .033f), .69f);
            centrePoint = InkPose.Project(frame.Position) - x;
            y = Vector2.Perpendicular(x.normalized) * .21f;
        }
        else if (recipe.Extent == SpellExtent.Attached || recipe.WornProtection)
        {
            // 贴身表现要露出脸和脚，避免用搜索半径围住整片战场。
            x = Vector2.right * Mathf.Clamp(volume.Half.x, .28f, .8f);
            y = Vector2.up * Mathf.Clamp(volume.Half.z, .28f, .76f);
        }
        else
        {
            // 飞行、击打、定点术沿法体自身的长短轴取样。面积很大的形体保留原有裁边。
            x = volume.Forward * Mathf.Min(2.5f, volume.Half.y);
            y = Vector2.Perpendicular(volume.Forward) * Mathf.Min(2.5f, volume.Half.x);
            if (volume.Half.z > volume.Half.x && !volume.Round && frame.Velocity.sqrMagnitude < .04f)
                y = Vector2.up * Mathf.Min(2.5f, volume.Half.z * HeightProjection);
            if (x.sqrMagnitude + y.sqrMagnitude < .001f) return;
        }
        Paint(skin.Texture, new(centrePoint, x, y, time, phase, size, seed), skin.Color);
    }
}
