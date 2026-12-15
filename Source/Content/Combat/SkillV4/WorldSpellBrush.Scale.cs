using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush : ISpellDetailBrush
{
    /// <summary>按实际法体的表面和运动补画细节。贴地材质和护面由自己的裁边画稿处理。</summary>
    public void PaintScale(in SpellFrame frame, in SpellVolume volume, SpellRecipe recipe)
    {
        if (recipe.Extent is SpellExtent.Surface or SpellExtent.Guard || recipe.Material == null) return;
        float strength = Mathf.SmoothStep(0f, 1f, (SpellScale.Horizontal(frame.Size) - 1.12f) / 1.8f);
        if (strength < .01f || volume.Half.z < .055f) return;
        var ink = SpellSourceRuntime.Palette(recipe.Material);
        if (volume.Half.y > volume.Half.x * 3f && frame.Velocity.sqrMagnitude > .01f)
        {
            PaintRidge(frame, volume, ink, strength);
            return;
        }
        if (!volume.Round || volume.Half.x < .32f || volume.Half.z < volume.Half.x * .4f) return;
        float radius = Mathf.Min(volume.Half.x, volume.Half.y);
        int count = Mathf.Clamp(Mathf.CeilToInt(radius * 6f), 4, 22);
        for (int i = 0; i < count; i++)
        {
            float offset = PixelMotion.Noise(frame.Seed, i + 123);
            float t = Mathf.Repeat(frame.Age * (.8f + offset) + i * .618f, 1f);
            float alpha = strength * Mathf.Sin(t * Mathf.PI);
            float angle = offset * 6.28f + t * 1.7f;
            float h = t * 1.6f - .8f;
            Vector3 a = volume.Rim(angle, h, .96f);
            Vector3 b = volume.Rim(angle + .28f, h + .1f, 1.02f);
            ISpellBrush side = Mathf.Sin(angle) * frame.Forward.y + Mathf.Cos(angle) * frame.Side.y > 0f
                ? BehindActors : this;
            side.Line(a, b, .105f, ink.Ridge, alpha * .69f);
            side.Line(Vector3.Lerp(a, b, .46f), b, .048f, ink.Flash, alpha);
        }
    }

    /// <summary>在长条形法体的两侧镶入随离手时间点亮的短纹，方向跟随真实刃脊。</summary>
    private void PaintRidge(in SpellFrame frame, in SpellVolume volume, SpellSourceRuntime.Ink ink, float strength)
    {
        Vector3 along = (Vector3)volume.Forward * volume.Half.y;
        Vector3 across = (Vector3)frame.Side * volume.Half.x;
        int count = Mathf.Clamp(Mathf.FloorToInt(volume.Half.y * 2f), 2, 12);
        for (int i = 0; i < count; i++)
        {
            float t = (i + .5f) / count;
            Vector3 root = volume.Centre + along * (t * 1.28f - .64f);
            float light = Mathf.Clamp01(1f - Mathf.Abs(t - Mathf.Repeat(frame.Age * 2f, 1f)) * 3f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 edge = root + across * (sign * .76f) - along * (.46f / count);
                Line(root, edge, .075f, ink.Deep, strength * .7f);
                Line(root + along * .026f, edge, .044f, ink.Wisp, strength * (.33f + light * .67f));
            }
        }
    }
}
