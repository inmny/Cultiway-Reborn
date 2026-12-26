using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals;

/// <summary>纯数值的降水取样。调用方提供起落时刻与落点，受益、伤害和地表结算不由画面决定。</summary>
internal readonly struct Precipitation(float gravity, float sway, float slant, float density, float tail, float splash)
{
    /// <summary>每片雨脚的取样密度、拖尾和接触时间占比。</summary>
    internal readonly float Density = density, Tail = tail, Splash = splash;
    /// <summary>视角无关的下坠参数。法术水滴和天气水滴采用同一条加速曲线。</summary>
    internal static Precipitation Of(Matter kind) => kind switch
    {
        Matter.Nectar => new(.92f, .04f, .21f, 15, .43f, .25f),
        Matter.Ice => new(.59f, .12f, .49f, 24, .19f, .21f),
        _ => new(.72f, 0, 1, 43, 1.52f, .14f)
    };

    /// <summary>返回距离地面的二维投影，任意风向都严格抵达零点。</summary>
    internal Vector2 Above(float t, float height, float drift, float seed = 0)
    {
        t = Clamp01(t);
        return new Vector2(drift * slant * (1 - t) + height * sway * Sin(PI * t) * Sin(seed + t * 7),
            height * (1 - t) * (1 + gravity * t));
    }

    /// <summary>材料离开接触点的抛物线高度。</summary>
    internal static float Rebound(float u) => 4 * u * (1 - u);
}
