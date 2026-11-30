using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Core.Skills.Shared;

[Flags]
public enum SkillAnimationGameplayFlags : byte
{
    /// <summary>阶段只播放动画，不执行玩法逻辑。</summary>
    None = 0,

    /// <summary>阶段允许轨迹系统更新位置和朝向。</summary>
    Movement = 1 << 0,

    /// <summary>阶段允许检测并结算法术碰撞。</summary>
    Collision = 1 << 1,

    /// <summary>阶段允许执行元素掠地效果和词条 OnTravel 回调。</summary>
    TravelEffects = 1 << 2,

    /// <summary>阶段启用全部玩法逻辑。</summary>
    All = Movement | Collision | TravelEffects,
}

/// <summary>
/// 单个动画片段对实体本体与运动配置中动画参数的可选覆盖。
/// 未设置的参数继续继承上层配置。
/// </summary>
public sealed class SkillEntityAnimationSettings
{
    public static SkillEntityAnimationSettings Inherit { get; } = new(null, null);

    public float? FrameIntervalOverride { get; }
    public bool? LoopOverride { get; }

    private SkillEntityAnimationSettings(float? frameIntervalOverride, bool? loopOverride)
    {
        FrameIntervalOverride = frameIntervalOverride;
        LoopOverride = loopOverride;
    }

    /// <summary>
    /// 覆盖每秒播放的动画帧数。
    /// </summary>
    public SkillEntityAnimationSettings WithFrameRate(float framesPerSecond)
    {
        if (float.IsNaN(framesPerSecond) || float.IsInfinity(framesPerSecond) || framesPerSecond <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
        }

        return WithFrameInterval(1f / framesPerSecond);
    }

    /// <summary>
    /// 覆盖相邻动画帧之间的秒数。
    /// </summary>
    public SkillEntityAnimationSettings WithFrameInterval(float seconds)
    {
        if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        return new SkillEntityAnimationSettings(seconds, LoopOverride);
    }

    /// <summary>
    /// 覆盖动画播放完毕后是否循环。
    /// </summary>
    public SkillEntityAnimationSettings WithLoop(bool loop)
    {
        return new SkillEntityAnimationSettings(FrameIntervalOverride, loop);
    }

    public float ResolveFrameInterval(float inheritedValue)
    {
        return Mathf.Max(0.01f, FrameIntervalOverride ?? inheritedValue);
    }

    public bool ResolveLoop(bool inheritedValue)
    {
        return LoopOverride ?? inheritedValue;
    }

}

/// <summary>
/// 法术变体中一个阶段的原编号和时间输入。
/// </summary>
public sealed class SkillEntityAnimationClip
{
    public string EffectPath { get; }
    public int FrameCount { get; }
    public SkillEntityAnimationSettings Settings { get; }

    internal SkillEntityAnimationClip(string effectPath, int frameCount, SkillEntityAnimationSettings settings)
    {
        EffectPath = effectPath;
        FrameCount = frameCount;
        Settings = settings;
    }
}

/// <summary>
/// 隶属于单个法术实体的动画变体，不注册到全局资产库。
/// </summary>
public sealed class SkillEntityAnimation
{
    /// <summary>由已发布变体取出的时间参数，键保留旧变体路径。</summary>
    private static Dictionary<string, int> frameCounts;

    /// <summary>读取原变体的阶段长度输入。</summary>
    /// <param name="id">阶段的稳定编号。</param>
    internal static int FrameCount(string id)
    {
        frameCounts ??= JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(
            Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "SkillTiming.json")));
        if (!frameCounts.TryGetValue(id, out int count) || count <= 0)
            throw new InvalidDataException("法术阶段缺少时间资料：" + id);
        return count;
    }
    public SkillEntityAnimationClip Appearance { get; }
    public SkillEntityAnimationClip Runtime { get; }
    public SkillEntityAnimationClip Dissipation { get; }
    public float Scale { get; }
    public SkillAnimationGameplayFlags AppearanceGameplay { get; }
    public bool HasAppearance => Appearance != null;
    public bool HasDissipation => Dissipation != null;
    public bool HasLifecycle => HasAppearance || HasDissipation;

    /// <summary>给只保存施放资料的载体登记一帧预览，实际演出可由独立代码提供。</summary>
    internal static SkillEntityAnimation CreateStill(string id, float scale) =>
        new(new SkillEntityAnimationClip(id, 1, SkillEntityAnimationSettings.Inherit), scale);

    private SkillEntityAnimation(
        SkillEntityAnimationClip runtime,
        float scale,
        SkillEntityAnimationClip appearance = null,
        SkillEntityAnimationClip dissipation = null,
        SkillAnimationGameplayFlags appearanceGameplay = SkillAnimationGameplayFlags.None)
    {
        Runtime = runtime;
        Scale = scale;
        Appearance = appearance;
        Dissipation = dissipation;
        AppearanceGameplay = appearanceGameplay;
    }

    public static SkillEntityAnimation Create(string runtimePath, float scale = 0.1f,
        SkillEntityAnimationSettings settings = null)
    {
        return new SkillEntityAnimation(CreateClip(runtimePath, settings), scale);
    }

    public SkillEntityAnimation WithAppearance(string effectPath,
        SkillEntityAnimationSettings settings = null,
        SkillAnimationGameplayFlags gameplay = SkillAnimationGameplayFlags.None)
    {
        if (Appearance != null)
        {
            throw new InvalidOperationException("同一个法术动画变体不能重复配置出现片段");
        }
        if ((gameplay & ~SkillAnimationGameplayFlags.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gameplay));
        }

        ValidateTransientSettings(settings, nameof(settings));
        return new SkillEntityAnimation(
            Runtime,
            Scale,
            CreateClip(effectPath, settings),
            Dissipation,
            gameplay);
    }

    public SkillEntityAnimation WithDissipation(string effectPath,
        SkillEntityAnimationSettings settings = null)
    {
        if (Dissipation != null)
        {
            throw new InvalidOperationException("同一个法术动画变体不能重复配置消散片段");
        }

        ValidateTransientSettings(settings, nameof(settings));
        return new SkillEntityAnimation(
            Runtime,
            Scale,
            Appearance,
            CreateClip(effectPath, settings),
            AppearanceGameplay);
    }

    private static SkillEntityAnimationClip CreateClip(string effectPath, SkillEntityAnimationSettings settings)
    {
        if (string.IsNullOrWhiteSpace(effectPath))
        {
            throw new ArgumentException("法术动画片段必须提供资源路径", nameof(effectPath));
        }

        return new SkillEntityAnimationClip(
            effectPath,
            FrameCount(effectPath),
            settings ?? SkillEntityAnimationSettings.Inherit);
    }

    private static void ValidateTransientSettings(SkillEntityAnimationSettings settings, string paramName)
    {
        if (settings != null && settings.LoopOverride == true)
        {
            throw new ArgumentException("出现和消散片段必须是非循环动画", paramName);
        }
    }
}
