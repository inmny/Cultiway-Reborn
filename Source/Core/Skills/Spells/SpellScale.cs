using System;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>规模改变的作用部分。宿主和单体目标的身份始终由原术决定。</summary>
internal enum SpellExtent { Body, Surface, Guard, Strike, Attached }

/// <summary>额外投入的来源。已学定义只记录选择，收取的份额归释放实例。</summary>
[Flags]
internal enum ScaleChange { None = 0, Grow = 1, Absorb = 2, Store = 4, Divide = 8 }

/// <summary>本次施放的每份实际投入，宽度与面积分别折算，原生组内的法体共用一份起势。</summary>
internal readonly struct SpellScale
{
    /// <summary>实际形体相对原始形体的比例。</summary>
    internal readonly Vector3 Body;
    /// <summary>原有单次作用强度的增益，独立于覆盖面积。</summary>
    internal readonly float Power;
    /// <summary>实际挡面的耐力倍率。</summary>
    internal readonly float Stability;

    /// <summary>给一份法体分配投入。放大的主体越多，每份获得的增量越小。</summary>
    internal SpellScale(SpellExtent extent, float capacity, int groups, Vector3 concentrate, float trial)
    {
        float share = 1f / Mathf.Max(1, groups);
        float extra = Mathf.Max(0f, capacity * capacity - 1f);
        float width = Mathf.Sqrt(1f + (extra + concentrate.x * concentrate.x - 1f) * share);
        float height = Mathf.Sqrt(1f + (extra + concentrate.z * concentrate.z - 1f) * share);
        float gain = Mathf.Sqrt(width);
        Power = extent == SpellExtent.Attached ? Mathf.Min(1.6f, gain) : 1f;
        Stability = extent == SpellExtent.Guard ? gain : 1f;
        Body = extent switch
        {
            SpellExtent.Surface => new Vector3(width, width, 1f),
            SpellExtent.Guard => new Vector3(width, gain, height),
            SpellExtent.Attached => Vector3.one * Mathf.Min(1.75f, gain),
            SpellExtent.Strike => Vector3.one * Mathf.Min(3f, width),
            _ => new Vector3(width, width, height),
        };
        Body *= trial;
    }

    /// <summary>使用同一分摊口径计算演武布景、战斗选距和正式出手时的尺寸。</summary>
    internal static SpellScale Plan(SpellRecipe recipe, float capacity, SpellRecipe member = null)
    {
        member ??= recipe;
        int groups = recipe.Swarm?.Count ?? Mathf.Max(1, Mathf.CeilToInt((float)recipe.Count / recipe.NativeCount));
        return new SpellScale(member.Extent, capacity, groups, member.Concentration, recipe.TrialScale);
    }

    /// <summary>两份投入各含一份原型，将增量面积合并到同一个法体。</summary>
    internal static Vector3 Combine(Vector3 original, float addition)
    {
        float extra = Mathf.Max(0f, addition * addition - 1f);
        return new Vector3(Mathf.Sqrt(original.x * original.x + extra),
            Mathf.Sqrt(original.y * original.y + extra), Mathf.Sqrt(original.z * original.z + extra));
    }

    /// <summary>平面长短轴中较大的一轴，用作圆形落击与扩散的尺度。</summary>
    internal static float Horizontal(Vector3 size) => Mathf.Max(size.x, size.y);

    /// <summary>原型自带的形变和时间曲线与本次投入相乘。</summary>
    internal static Vector3 Sample(SpellRecipe recipe, float age, float duration, float remaining)
    {
        float t = recipe.GrowthSeconds > 0f ? Mathf.Clamp01(age / recipe.GrowthSeconds) : 1f;
        var shape = Vector3.Scale(recipe.Size, Vector3.LerpUnclamped(Vector3.one, recipe.Growth, t));
        if ((recipe.Changes & ScaleChange.Grow) != 0)
            remaining *= Mathf.SmoothStep(1f, 1.8f, age / Mathf.Max(.01f, duration * .8f));
        return shape * remaining;
    }
}

/// <summary>主世界和演武都在排位前确定本轮实际的出手规模。</summary>
internal interface ISpellScaleSource
{
    /// <summary>分摊每一组的投入，仅调整本轮的独立副本。</summary>
    SpellRecipe Allocate(SpellRecipe recipe, int depth);
}
