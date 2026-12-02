using System.IO;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>一次近身发力的实际范围。距离与高度以人物体高为单位。</summary>
public sealed class BodyStrike
{
    /// <summary>从准备到恢复的世界秒数。</summary>
    public float Seconds;

    /// <summary>开始出手时的前向距离。</summary>
    public float Near;

    /// <summary>发力到顶时的前向距离。</summary>
    public float Far;

    /// <summary>接触范围的半径。</summary>
    public float Radius;

    /// <summary>接触范围离脚下的高度。</summary>
    public float Height;

    /// <summary>横扫的起止夹角，零表示直线出手。</summary>
    public float Arc;
}

/// <summary>编译时冻结单次近身发力的数据，模拟只读取数值。</summary>
internal readonly struct CompiledBodyStrike
{
    /// <summary>起手、达到最远位置、范围半径和高度均按体高换算。</summary>
    private readonly float near, far, radius, height;

    /// <summary>横扫的起止夹角，正负决定横扫方向。</summary>
    internal float Arc { get; }

    /// <summary>读取已填好的前向范围。</summary>
    /// <param name="definition">战技制作资料。</param>
    internal CompiledBodyStrike(BodyStrike definition)
    {
        near = definition.Near;
        far = definition.Far;
        radius = definition.Radius;
        height = definition.Height;
        Arc = definition.Arc;
        if (!(near >= 0f && far >= near && far > 0f && far <= 8f && radius > 0f && radius <= 2f &&
              height >= 0f && height <= 4f && Mathf.Abs(Arc) <= 150f && (near < far || Arc != 0f)))
            throw new InvalidDataException("Body/Strike：出手范围、半径或离地高度无效");
    }

    /// <summary>最远能够碰到的距离，包含接触半径。</summary>
    internal float Reach => far + radius;

    /// <summary>从实际脚点和出手方向计算当刻接触中心。</summary>
    /// <param name="foot">实际脚下位置。</param><param name="forward">锁定的出手方向。</param>
    /// <param name="size">人物体高。</param><param name="progress">正在伸出的进度。</param>
    internal Vector3 Center(Vector3 foot, Vector3 forward, float size, float progress)
    {
        if (Arc != 0f) forward = Quaternion.AngleAxis((progress - .5f) * Arc, Vector3.forward) * forward;
        return foot + forward * (size * Mathf.Lerp(near, far, progress)) + Vector3.forward * (size * height);
    }

    /// <summary>接触球由共同预测器沿世界时钟连续扫过。</summary>
    /// <param name="pose">已经确认的脚下与发力点。</param>
    internal AbilityCapsule Shape(in BodyPose pose) => new(-1, pose.Hand, pose.Hand, radius * pose.Height, "physical");
}
