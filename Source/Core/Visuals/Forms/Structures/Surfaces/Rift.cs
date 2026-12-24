using static System.Math;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] RiftBurstSurface() =>
    [
        Patch("broken_surface", new(0, 0, 0.1744635f), new(4, 4, 0.282249f),
            () => new Surface(Crest([(0,.035),(.88,.035),(1.76,.035),(2,.051),(2,.075),(1.86,.153),(1.56,.200),
                (1.22,.154),(.72,.128),(.23,.117),(0,.094)], (a,r,z) => Smooth(z,.058,.14) * Smooth(r,.33,1.7) *
                (.055*Sin(a*8-r*4)+.066*Cos(a*3+r*4))), Repeat(96, 11, Repeat(10, 1, [0,11,1,12,1,11]))))
    ];

}
