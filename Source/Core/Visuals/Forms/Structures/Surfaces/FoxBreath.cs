using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] FoxBreathSurface() =>
    [
        Patch("envelope", new(0, 0.133299f, 2.1f), new(1.7156f, 1.561196f, 4.2f),
            () => new Surface(Throat(false), Repeat(32, 11, Repeat(10, 1, [0,11,1,12,1,11])))),
        Patch("core", new(0, 0.142498f, 1.7578f), new(0.797812f, 0.72600996f, 3.5156f),
            () => new Surface(Throat(true), Repeat(32, 9, Repeat(8, 1, [0,9,1,10,1,9]))))
    ];

}
