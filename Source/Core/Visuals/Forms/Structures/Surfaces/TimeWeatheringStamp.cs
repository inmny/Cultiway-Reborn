using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] TimeWeatheringStampSurface() =>
    [
        Patch("slate", new(0.0001155138f, 0.030000001f, 0.095f), new(1.339625f, 1.1099999f, 0.25f),
            () => new Surface(TimeFoldImprintPart0Points(), Series(276), order: SignalSightTabletPart0Order())),
        Patch("crest", new(0, 0.008289501f, 0.267f), new(0.716156f, 0.629421f, 0.156f),
            () => new Surface(TimeFoldImprintPart1Points(), Series(348), order: TimeFoldImprintPart1Order())),
        Patch("left", new(-0.41f, -0.040000003f, 0.24f), new(0.150688f, 0.174f, 0.072999984f),
            () => new Surface(TimeFoldImprintPart2Points(), IceSharedSwordPart2Faces(), order: GuardSealPart0Order())),
        Patch("right", new(0.41f, -0.040000003f, 0.24f), new(0.150688f, 0.174f, 0.072999984f),
            () => new Surface(TimeFoldImprintPart3Points(), IceSharedSwordPart2Faces(), order: GuardSealPart0Order()))
    ];
}
