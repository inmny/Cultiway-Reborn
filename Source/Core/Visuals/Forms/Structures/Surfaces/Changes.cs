using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>局部取样控制点和面片连接。相同拓扑共用生成过程，不含显示通道。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry[] FractureSlabSurface() =>
    [
        Patch("plate_0", new(-1.6428399f, -1.112136f, 0.21f), new(1.783894f, 1.9757279f, 0.42f),
            () => new Surface(FractureSlabPart0Points(), Series(60), order: FractureSlabPart0Order())),
        Patch("plate_1", new(-0.20211104f, -1.231339f, 0.21f), new(1.8440721f, 1.6796421f, 0.42f),
            () => new Surface(FractureSlabPart1Points(), Series(36), order: [0,1,2,2,3,0,4,5,6,6,7,4,0,3,6,3,7,6,3,2,7,2,4,7,2,1,4,1,5,4,1,0,5,0,6,5])),
        Patch("plate_2", new(1.569782f, -0.9974395f, 0.21f), new(2.037436f, 1.923919f, 0.42f),
            () => new Surface(FractureSlabPart2Points(), Series(48), order: FractureSlabPart2Order())),
        Patch("plate_3", new(-1.6898334f, 0.761243f, 0.21f), new(1.8203329f, 1.896316f, 0.42f),
            () => new Surface(FractureSlabPart3Points(), Series(48), order: FractureSlabPart2Order())),
        Patch("plate_4", new(0.027151495f, 0.15983352f, 0.21f), new(1.8664391f, 1.536689f, 0.42f),
            () => new Surface(FractureSlabPart4Points(), Series(72), order: FractureSlabPart4Order())),
        Patch("plate_5", new(1.7400404f, 0.501197f, 0.21f), new(1.719919f, 2.038172f, 0.42f),
            () => new Surface(FractureSlabPart5Points(), Series(60), order: FractureSlabPart0Order())),
        Patch("plate_6", new(-0.8062395f, 1.1972125f, 0.21f), new(1.904005f, 1.631759f, 0.42f),
            () => new Surface(FractureSlabPart6Points(), Series(48), order: FractureSlabPart2Order())),
        Patch("plate_7", new(1.017601f, 1.2387195f, 0.21f), new(1.883666f, 1.7225609f, 0.42f),
            () => new Surface(FractureSlabPart7Points(), Series(48), order: FractureSlabPart2Order()))
    ];

    private static int[] FractureSlabPart0Order() =>
        [0,1,2,3,4,0,2,5,3,3,0,2,6,7,8,8,9,10,10,11,6,6,8,10,0,4,8,4,9,8,4,3,9,3,10,9,
        3,5,10,5,11,10,5,2,11,2,6,11,2,1,6,1,7,6,1,0,7,0,8,7];

    private static Vector3[] FractureSlabPart0Points() =>
        Points3([-2.4f,-1.4f,0,-2.534787f,-0.186915f,0,-0.906068f,-0.124272f,0,-1.124147f,-2.07116f,0,-1.6f,-2.1f,0,-0.750893f,-0.391518f,0,-0.906068f,-0.124272f,0.42f,
        -2.534787f,-0.186915f,0.42f,-2.4f,-1.4f,0.42f,-1.6f,-2.1f,0.42f,-1.124147f,-2.07116f,0.42f,-0.750893f,-0.391518f,0.42f]);

    private static Vector3[] FractureSlabPart1Points() =>
        Points3([-1.124147f,-2.07116f,0,-0.750893f,-0.391518f,0,0.551064f,-0.608511f,0,0.719925f,-1.959399f,0,0.551064f,-0.608511f,0.42f,-0.750893f,-0.391518f,0.42f,-1.124147f,-2.07116f,0.42f,
        0.719925f,-1.959399f,0.42f]);

    private static int[] FractureSlabPart2Order() =>
        [0,1,2,3,4,0,0,2,3,5,6,7,7,8,9,9,5,7,0,4,7,4,8,7,4,3,8,3,9,8,3,2,9,2,5,9,
        2,1,5,1,6,5,1,0,6,0,7,6];

    private static Vector3[] FractureSlabPart2Points() =>
        Points3([0.719925f,-1.959399f,0,0.551064f,-0.608511f,0,0.960371f,-0.03548f,0,2.5885f,-0.517889f,0,1.7f,-1.9f,0,0.960371f,-0.03548f,0.42f,0.551064f,-0.608511f,0.42f,
        0.719925f,-1.959399f,0.42f,1.7f,-1.9f,0.42f,2.5885f,-0.517889f,0.42f]);

    private static Vector3[] FractureSlabPart3Points() =>
        Points3([-1.758242f,1.709401f,0,-0.779667f,0.381333f,0,-0.906068f,-0.124272f,0,-2.534787f,-0.186915f,0,-2.6f,0.4f,0,-0.906068f,-0.124272f,0.42f,-0.779667f,0.381333f,0.42f,
        -1.758242f,1.709401f,0.42f,-2.6f,0.4f,0.42f,-2.534787f,-0.186915f,0.42f]);

    private static int[] FractureSlabPart4Order() =>
        [0,1,2,3,4,0,5,6,3,0,2,5,5,3,0,7,8,9,9,10,11,11,12,13,13,7,9,9,11,13,0,4,9,4,10,9,
        4,3,10,3,11,10,3,6,11,6,12,11,6,5,12,5,13,12,5,2,13,2,7,13,2,1,7,1,8,7,1,0,8,0,9,8];

    private static Vector3[] FractureSlabPart4Points() =>
        Points3([-0.779667f,0.381333f,0,0.145763f,0.928178f,0,0.880081f,0.377439f,0,-0.750893f,-0.391518f,0,-0.906068f,-0.124272f,0,0.960371f,-0.03548f,0,0.551064f,-0.608511f,0,
        0.880081f,0.377439f,0.42f,0.145763f,0.928178f,0.42f,-0.779667f,0.381333f,0.42f,-0.906068f,-0.124272f,0.42f,-0.750893f,-0.391518f,0.42f,0.551064f,-0.608511f,0.42f,0.960371f,-0.03548f,0.42f]);

    private static Vector3[] FractureSlabPart5Points() =>
        Points3([2.5885f,-0.517889f,0,0.960371f,-0.03548f,0,0.880081f,0.377439f,0,2.2f,1.4f,0,2.6f,-0.5f,0,1.959434f,1.520283f,0,0.880081f,0.377439f,0.42f,
        0.960371f,-0.03548f,0.42f,2.5885f,-0.517889f,0.42f,2.6f,-0.5f,0.42f,2.2f,1.4f,0.42f,1.959434f,1.520283f,0.42f]);

    private static Vector3[] FractureSlabPart6Points() =>
        Points3([0.075768f,2.013092f,0,0.145763f,0.928178f,0,-0.779667f,0.381333f,0,-1.758242f,1.709401f,0,-1.7f,1.8f,0,-0.779667f,0.381333f,0.42f,0.145763f,0.928178f,0.42f,
        0.075768f,2.013092f,0.42f,-1.7f,1.8f,0.42f,-1.758242f,1.709401f,0.42f]);

    private static Vector3[] FractureSlabPart7Points() =>
        Points3([1.959434f,1.520283f,0,0.880081f,0.377439f,0,0.145763f,0.928178f,0,0.075768f,2.013092f,0,0.8f,2.1f,0,0.145763f,0.928178f,0.42f,0.880081f,0.377439f,0.42f,
        1.959434f,1.520283f,0.42f,0.8f,2.1f,0.42f,0.075768f,2.013092f,0.42f]);
}
