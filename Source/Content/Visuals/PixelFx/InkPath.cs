using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>一段法体的已行路线。施放时随所属画笔取样，提交到工作池后本拍只读。</summary>
internal sealed class InkPath
{
    /// <summary>固定间距记下最近的实走位置。第一点总是这一拍的头部。</summary>
    private readonly Vector3[] points = new Vector3[25];
    /// <summary>有效点数。读档、换界、重开时没有旧尾迹。</summary>
    private int count;
    /// <summary>采样中断时舍弃旧段，不能越过空缺连线。</summary>
    private float last;

    /// <summary>驻留折带与历史尾迹复用同一块定长内存。一条脊线按节点读，不用时间推测长度。</summary>
    internal int Knots=>count;

    /// <summary>碰撞后的余势只认当时的折点。主体可以继续运动，不能把已经折断的部分也带走。</summary>
    internal InkPath Snapshot()
    {
        var frozen=new InkPath();
        System.Array.Copy(points,frozen.points,count);
        frozen.count=count;
        return frozen;
    }
    internal Vector3 this[int index]=>points[index];

    /// <summary>截面的前后两圈按实际碰撞顶点取样。只交付数值，不让绘制线程持有判定对象。</summary>
    internal void Surface(in Core.Skills.AbilityPrism.Frame profile)
    {
        Begin();
        if(profile.VertexCount>points.Length)throw new System.ArgumentException("截面超过单节容纳的顶点数");
        for(int i=0;i<profile.VertexCount;i++)Push(profile.Vertex(i));
    }

    /// <summary>仅在本段送去画之前，用真实的各节位置重新填入。</summary>
    internal void Begin()=>count=0;
    internal void Push(Vector3 knot)
    {
        if(count<points.Length)points[count++]=knot;
    }

    /// <summary>沿地图和离地高度一起记录弯折，短移只更新头部。</summary>
    internal void Append(in Vector3 point, float age, float step)
    {
        if (age < last || age - last > .24f) count = 0;
        last = age;
        if (count < 2 || (points[1] - point).sqrMagnitude > step * step)
        {
            count = Mathf.Min(points.Length, count + 1);
            for (int i = count - 1; i > 0; i--) points[i] = points[i - 1];
        }
        points[0] = point;
    }

    /// <summary>从头沿脊线退回一段真距离，返回剩余的未展开长度。</summary>
    internal Vector3 Behind(float distance, out float rest)
    {
        for (int i = 1; i < count; i++)
        {
            float step = (points[i] - points[i - 1]).magnitude;
            if (step > .0001f && distance <= step)
            {
                rest = 0;
                return Vector3.Lerp(points[i - 1], points[i], distance / step);
            }
            distance -= step;
        }
        rest = Mathf.Max(0, distance);
        return points[count - 1];
    }
}
