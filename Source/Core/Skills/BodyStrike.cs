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

    /// <summary>半个扫角的投影，所有观察者共用这份编译结果。</summary>
    private readonly float halfCos, halfSin;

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
        halfCos = Mathf.Cos(Arc * .5f * Mathf.Deg2Rad);
        halfSin = Mathf.Sin(Arc * .5f * Mathf.Deg2Rad);
        if (!(near >= 0f && far >= near && far > 0f && far <= 8f && radius > 0f && radius <= 2f &&
              height >= 0f && height <= 4f && Mathf.Abs(Arc) <= 150f && (near < far || Arc != 0f)))
            throw new InvalidDataException("Body/Strike：出手范围、半径或离地高度无效");
    }

    /// <summary>最远能够碰到的距离，包含接触半径。</summary>
    internal float Reach => far + radius;

    /// <summary>直接算出原观察所用的起、中、末三个球心和半径，均以本次真实脚点、朝向和体高换算。</summary>
    internal void MeasurePath(Vector3 foot, Vector3 forward, float size, out Vector3 start, out Vector3 middle,
        out Vector3 end, out float width)
    {
        foot.z += size * height;
        Vector3 axis = new(forward.x * halfCos, forward.y * halfCos, forward.z);
        Vector3 side = new(-forward.y * halfSin, forward.x * halfSin, 0f);
        start = foot + (axis - side) * (size * near);
        middle = foot + forward * (size * Mathf.Lerp(near, far, .5f));
        end = foot + (axis + side) * (size * far);
        width = radius * size;
    }

    /// <summary>在地图上按本段进度取中心和方向。横扫时两者使用同一个扫角。</summary>
    /// <param name="frame">实际脚点、体高及起手朝向。</param><param name="progress">本段伸出进度。</param>
    /// <param name="age">已确认的世界秒数。</param>
    internal BodyPose Sample(in BodyFrame frame, float progress, float age)
    {
        Vector3 forward = frame.Forward;
        Vector3 start = frame.Foot + Vector3.forward * (frame.Height * height);
        Quaternion aim = Quaternion.LookRotation(forward, Vector3.forward);
        Vector3 initial = forward, direction = forward;
        Quaternion contact = aim;
        if (Arc != 0f)
        {
            initial = new Vector3(forward.x * halfCos + forward.y * halfSin,
                forward.y * halfCos - forward.x * halfSin, forward.z);
            Quaternion turn = Quaternion.AngleAxis((progress - .5f) * Arc, Vector3.forward);
            direction = turn * forward;
            contact = turn * aim;
        }
        Vector3 center = start + direction * (frame.Height * Mathf.Lerp(near, far, progress));
        return new BodyPose(in frame, age, start + initial * (frame.Height * near), center, aim, contact);
    }

    /// <summary>接触球由共同预测器沿世界时钟连续扫过。</summary>
    /// <param name="center">该时点的地图接触中心。</param><param name="bodyHeight">人物实际体高。</param>
    internal AbilityCapsule Shape(Vector3 center, float bodyHeight) => new(-1, center, center, radius * bodyHeight, "physical");
}
