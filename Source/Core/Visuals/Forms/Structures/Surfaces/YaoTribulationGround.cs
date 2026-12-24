using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] YaoTribulationGroundSurface() =>
    [
        Patch("crest", new(0, 0, 0.302263f), new(5, 5, 0.55452603f),
            () => new Surface(PurificationSurgePart0Points(), Repeat(96, 13, Repeat(12, 1, [1,13,0,13,1,14])), order: PurificationSurgePart0Order()))
    ];
}
