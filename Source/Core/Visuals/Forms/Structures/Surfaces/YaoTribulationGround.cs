using static System.Math;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] YaoTribulationGroundSurface() =>
    [
        Patch("crest", new(0, 0, 0.302263f), new(5, 5, 0.55452603f),
            () => new Surface(Crest([(0,.025),(.8,.025),(2.25,.026),(2.5,.055),(2.5,.135),(2.38,.25),(2.2,.41),
                (1.98,.38),(1.75,.235),(1.48,.153),(1.12,.125),(.48,.145),(0,.17)],
                (a,r,z) => Smooth(z,.12,.40) * (.11*Sin(a*5+r*3)+.065*Cos(a*8))), Repeat(96, 13, Repeat(12, 1, [1,13,0,13,1,14]))))
    ];
}
