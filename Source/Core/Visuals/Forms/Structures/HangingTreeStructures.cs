namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription HangingGrip() => new() {
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHangingTree",
                Parameters = [
                    new() {
                        Id = "branches",
                        Values = [0, 0, 0.14f, 0.51f, -0.68f, 0.31f, 1.45f, -1.16f, 0.65f, 2.67f, -0.87f, 0.71f, 3.29f, -0.34f, 0.62f, 0, 0, 0.14f, 0.51f, 0.68f, 0.31f, 1.45f, 1.16f, 0.65f, 2.67f, 0.87f, 0.71f, 3.29f, 0.34f, 0.62f]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "claw_inner/claw_inner_offshoot",
                    Parent = "claw_inner",
                    Child = "claw_inner_offshoot",
                    Position = [1.5406386f, -1.165923f, 0.6657731f],
                    Detachable = false
                },
                new() {
                    Id = "claw_outer/claw_outer_offshoot",
                    Parent = "claw_outer",
                    Child = "claw_outer_offshoot",
                    Position = [1.5406386f, 1.165923f, 0.6657731f],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "hanging_grip",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["branch.lateral"],
                Id = "claw_inner",
                Surface = "hanging_bark",
                Pivot = [0, 0, 0.14f],
                Control = "claw_inner",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "claw_inner_offshoot",
                Surface = "hanging_root_tips",
                Pivot = [1.5406386f, -1.165923f, 0.6657731f],
                Control = "claw_inner",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "claw_outer",
                Surface = "hanging_bark",
                Pivot = [0, 0, 0.14f],
                Control = "claw_outer",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "claw_outer_offshoot",
                Surface = "hanging_root_tips",
                Pivot = [1.5406386f, 1.165923f, 0.6657731f],
                Control = "claw_outer",
                UseMatterSurface = true
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("claw_inner_0", 0, [0.15744762f, -0.23337342f, 0.19167414f], [0.5928972f, -0.74801147f, 0.34101114f], 0.31642112f, "claw_inner", "claw_inner"),
            Strike("claw_inner_1", 0, [0.5928972f, -0.74801147f, 0.34101114f], [1.2280877f, -1.1108171f, 0.59239984f], 0.2685656f, "claw_inner", "claw_inner"),
            Strike("claw_inner_2", 0, [1.2280877f, -1.1108171f, 0.59239984f], [2.0241334f, -1.1051856f, 0.70927054f], 0.20993106f, "claw_inner", "claw_inner"),
            Strike("claw_inner_3", 0, [2.0241334f, -1.1051856f, 0.70927054f], [2.6391344f, -0.8853719f, 0.7110498f], 0.1520081f, "claw_inner", "claw_inner"),
            Strike("claw_inner_4", 0, [2.6391344f, -0.8853719f, 0.7110498f], [3.028238f, -0.5942113f, 0.6675858f], 0.0937821f, "claw_inner", "claw_inner"),
            Strike("claw_inner_5", 0, [3.028238f, -0.5942113f, 0.6675858f], [3.229479f, -0.39418444f, 0.6295564f], 0.039791364f, "claw_inner", "claw_inner"),
            Strike("claw_outer_0", 2, [0.15744762f, 0.23337342f, 0.19167414f], [0.5928972f, 0.74801147f, 0.34101114f], 0.31642112f, "claw_outer", "claw_outer"),
            Strike("claw_outer_1", 2, [0.5928972f, 0.74801147f, 0.34101114f], [1.2280877f, 1.1108171f, 0.59239984f], 0.2685656f, "claw_outer", "claw_outer"),
            Strike("claw_outer_2", 2, [1.2280877f, 1.1108171f, 0.59239984f], [2.0241334f, 1.1051856f, 0.70927054f], 0.20993106f, "claw_outer", "claw_outer"),
            Strike("claw_outer_3", 2, [2.0241334f, 1.1051856f, 0.70927054f], [2.6391344f, 0.8853719f, 0.7110498f], 0.1520081f, "claw_outer", "claw_outer"),
            Strike("claw_outer_4", 2, [2.6391344f, 0.8853719f, 0.7110498f], [3.028238f, 0.5942113f, 0.6675858f], 0.0937821f, "claw_outer", "claw_outer"),
            Strike("claw_outer_5", 2, [3.028238f, 0.5942113f, 0.6675858f], [3.229479f, 0.39418444f, 0.6295564f], 0.039791364f, "claw_outer", "claw_outer")
        ],
        Controls = [
            new() {
                Id = "claw_inner",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.370693f, -1.489584f, -0.231249f],
                Maximum = [3.29f, 0.25228f, 0.972356f]
            },
            new() {
                Id = "claw_outer",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.330529f, -0.240562f, -0.275043f],
                Maximum = [3.29f, 1.492622f, 1.010242f]
            }
        ],
        Motions = [
            new() {
                Id = "close",
                Duration = 1.15f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0, 0, 0, 0], [-0.007167f, 0.04441f, -0.159157f, 0.986228f, 0.007167f, 0.04441f, 0.159157f, 0.986228f]),
                    Key(0.033824f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.007123f, 0.044301f, -0.158581f, 0.986326f, 0.007123f, 0.044301f, 0.158581f, 0.986326f]),
                    Key(0.067647f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.006995f, 0.043984f, -0.156897f, 0.98661f, 0.006995f, 0.043984f, 0.156897f, 0.98661f]),
                    Key(0.101471f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.00679f, 0.04347f, -0.154175f, 0.987063f, 0.00679f, 0.04347f, 0.154175f, 0.987063f]),
                    Key(0.135294f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.006517f, 0.042771f, -0.150482f, 0.987666f, 0.006517f, 0.042771f, 0.150482f, 0.987666f]),
                    Key(0.169118f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.006184f, 0.0419f, -0.145886f, 0.988394f, 0.006184f, 0.0419f, 0.145886f, 0.988394f]),
                    Key(0.202941f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.005803f, 0.040869f, -0.140453f, 0.989226f, 0.005803f, 0.040869f, 0.140453f, 0.989226f]),
                    Key(0.236765f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.005381f, 0.039689f, -0.134252f, 0.990138f, 0.005381f, 0.039689f, 0.134252f, 0.990138f]),
                    Key(0.270588f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.004931f, 0.038373f, -0.127349f, 0.991103f, 0.004931f, 0.038373f, 0.127349f, 0.991103f]),
                    Key(0.304412f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.00446f, 0.036933f, -0.119812f, 0.992099f, 0.00446f, 0.036933f, 0.119812f, 0.992099f]),
                    Key(0.338235f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.00398f, 0.035381f, -0.11171f, 0.993103f, 0.00398f, 0.035381f, 0.11171f, 0.993103f]),
                    Key(0.372059f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.003499f, 0.03373f, -0.103111f, 0.994092f, 0.003499f, 0.03373f, 0.103111f, 0.994092f]),
                    Key(0.405882f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.003025f, 0.031992f, -0.094084f, 0.995045f, 0.003025f, 0.031992f, 0.094084f, 0.995045f]),
                    Key(0.439706f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.002567f, 0.030181f, -0.084699f, 0.995946f, 0.002567f, 0.030181f, 0.084699f, 0.995946f]),
                    Key(0.473529f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.002131f, 0.02831f, -0.075024f, 0.996777f, 0.002131f, 0.02831f, 0.075024f, 0.996777f]),
                    Key(0.507353f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.001723f, 0.026393f, -0.065131f, 0.997526f, 0.001723f, 0.026393f, 0.065131f, 0.997526f]),
                    Key(0.541176f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.001349f, 0.024443f, -0.055091f, 0.998181f, 0.001349f, 0.024443f, 0.055091f, 0.998181f]),
                    Key(0.575f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.001012f, 0.022475f, -0.044973f, 0.998735f, 0.001012f, 0.022475f, 0.044973f, 0.998735f]),
                    Key(0.608824f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.000715f, 0.020503f, -0.03485f, 0.999182f, 0.000715f, 0.020503f, 0.03485f, 0.999182f]),
                    Key(0.642647f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.00046f, 0.018541f, -0.024793f, 0.999521f, 0.00046f, 0.018541f, 0.024793f, 0.999521f]),
                    Key(0.676471f, 1, 0, [0, 0, 0, 0, 0, 0], [-0.000247f, 0.016603f, -0.014872f, 0.999752f, 0.000247f, 0.016603f, 0.014872f, 0.999752f]),
                    Key(0.710294f, 1, 0, [0, 0, 0, 0, 0, 0], [-7.6e-05f, 0.014705f, -0.00516f, 0.999879f, 7.6e-05f, 0.014705f, 0.00516f, 0.999879f]),
                    Key(0.744118f, 1, 0, [0, 0, 0, 0, 0, 0], [5.5e-05f, 0.012859f, 0.004272f, 0.999908f, -5.5e-05f, 0.012859f, -0.004272f, 0.999908f]),
                    Key(0.777941f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000148f, 0.011082f, 0.013353f, 0.999849f, -0.000148f, 0.011082f, -0.013353f, 0.999849f]),
                    Key(0.811765f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000207f, 0.009386f, 0.022012f, 0.999714f, -0.000207f, 0.009386f, -0.022012f, 0.999714f]),
                    Key(0.845588f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000235f, 0.007786f, 0.030179f, 0.999514f, -0.000235f, 0.007786f, -0.030179f, 0.999514f]),
                    Key(0.879412f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000238f, 0.006297f, 0.037782f, 0.999266f, -0.000238f, 0.006297f, -0.037782f, 0.999266f]),
                    Key(0.913235f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000221f, 0.004932f, 0.044751f, 0.998986f, -0.000221f, 0.004932f, -0.044751f, 0.998986f]),
                    Key(0.947059f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000189f, 0.003705f, 0.051018f, 0.998691f, -0.000189f, 0.003705f, -0.051018f, 0.998691f]),
                    Key(0.980882f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000149f, 0.002629f, 0.05651f, 0.998399f, -0.000149f, 0.002629f, -0.05651f, 0.998399f]),
                    Key(1.014706f, 1, 0, [0, 0, 0, 0, 0, 0], [0.000105f, 0.001719f, 0.061161f, 0.998126f, -0.000105f, 0.001719f, -0.061161f, 0.998126f]),
                    Key(1.048529f, 1, 0, [0, 0, 0, 0, 0, 0], [6.4e-05f, 0.000987f, 0.064898f, 0.997891f, -6.4e-05f, 0.000987f, -0.064898f, 0.997891f]),
                    Key(1.082353f, 1, 0, [0, 0, 0, 0, 0, 0], [3e-05f, 0.000448f, 0.067654f, 0.997709f, -3e-05f, 0.000448f, -0.067654f, 0.997709f]),
                    Key(1.116176f, 1, 0, [0, 0, 0, 0, 0, 0], [8e-06f, 0.000114f, 0.069359f, 0.997592f, -8e-06f, 0.000114f, -0.069359f, 0.997592f]),
                    Key(1.15f, 1, 0, [0, 0, 0, 0, 0, 0], [0, 0, 0.069943f, 0.997551f, 0, 0, -0.069943f, 0.997551f])
                ],
                Markers = [new() { Id = "closed", At = 1.15f }]
            }
        ],
    };

    internal static FormDescription HangingLateralRoot() => new() {
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHangingTree",
                Parameters = [
                    new() {
                        Id = "path",
                        Values = [0, 0, 0, -0.64f, 0.26f, -1.21f, -1.69f, 0.4f, -2.88f, -2.77f, 0.25f, -4.96f, -3.2f, 0.51f, -7.34f]
                    },
                    new() { Id = "radius", Values = [0.46f] },
                    new() {
                        Id = "twigs",
                        Values = [0.4f, -0.41f, 0.51f, -1.15f, 0.52f, 0.15f, -0.75f, -0.98f, 0.62f, -0.65f, 0.2f, -0.88f]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "root/fibres_0",
                    Parent = "root",
                    Child = "fibres_0",
                    Position = [-1.6360995f, 0.39916041f, -2.7871327f],
                    Detachable = false
                },
                new() {
                    Id = "root/fibres_1",
                    Parent = "root",
                    Child = "fibres_1",
                    Position = [-2.1298504f, 0.3489482f, -3.631124f],
                    Detachable = false
                },
                new() {
                    Id = "root/fibres_2",
                    Parent = "root",
                    Child = "fibres_2",
                    Position = [-2.5146146f, 0.27211356f, -4.3468385f],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "hanging_lateral_root",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["branch.trunk"],
                Id = "root",
                Surface = "hanging_bark",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_0",
                Surface = "hanging_root_tips",
                Pivot = [-1.6360995f, 0.39916041f, -2.7871327f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_1",
                Surface = "hanging_root_tips",
                Pivot = [-2.1298504f, 0.3489482f, -3.631124f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_2",
                Surface = "hanging_root_tips",
                Pivot = [-2.5146146f, 0.27211356f, -4.3468385f],
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("root_tip", 0, [-3.2f, 0.51f, -7.34f], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("shaft_1", 0, [0, 0, 0], [-0.518169f, 0.22336945f, -0.99381006f], 0.3937991f),
            Strike("shaft_2", 0, [-0.518169f, 0.22336945f, -0.99381006f], [-1.2022699f, 0.36515582f, -2.0965796f], 0.3466143f),
            Strike("shaft_3", 0, [-1.2022699f, 0.36515582f, -2.0965796f], [-1.8826582f, 0.3884674f, -3.2100987f], 0.29510042f),
            Strike("shaft_4", 0, [-1.8826582f, 0.3884674f, -3.2100987f], [-2.4422574f, 0.28546214f, -4.201081f], 0.24499819f),
            Strike("shaft_5", 0, [-2.4422574f, 0.28546214f, -4.201081f], [-2.8803425f, 0.2691252f, -5.339726f], 0.18306634f),
            Strike("shaft_6", 0, [-2.8803425f, 0.2691252f, -5.339726f], [-3.0390844f, 0.3650133f, -6.2178807f], 0.12778653f),
            Strike("shaft_7", 0, [-3.0390844f, 0.3650133f, -6.2178807f], [-3.1270094f, 0.45342585f, -6.875623f], 0.07399648f),
            Strike("tip", 0, [-3.1562154f, 0.4790619f, -7.075992f], [-3.1887035f, 0.50288105f, -7.2760754f], 0.055f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription HangingRoot() => new() {
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHangingTree",
                Parameters = [
                    new() {
                        Id = "path",
                        Values = [0, 0, 0, 0.2f, 0.16f, -1.55f, 0.55f, -0.2f, -3.33f, -0.05f, -0.41f, -5.45f, 0.21f, -0.23f, -7.68f]
                    },
                    new() { Id = "radius", Values = [0.67f] },
                    new() {
                        Id = "twigs",
                        Values = [0.37f, 0.52f, -0.66f, -0.99f, 0.53f, -0.65f, 0.33f, -1.04f, 0.72f, 0.49f, 0.4f, -0.86f]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "root/fibres_0",
                    Parent = "root",
                    Child = "fibres_0",
                    Position = [0.5141156f, -0.10035664f, -2.8390765f],
                    Detachable = false
                },
                new() {
                    Id = "root/fibres_1",
                    Parent = "root",
                    Child = "fibres_1",
                    Position = [0.3789561f, -0.30415744f, -4.0633125f],
                    Detachable = false
                },
                new() {
                    Id = "root/fibres_2",
                    Parent = "root",
                    Child = "fibres_2",
                    Position = [-0.0530717f, -0.41017896f, -5.4925575f],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "hanging_root",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["branch.trunk"],
                Id = "root",
                Surface = "hanging_bark",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_0",
                Surface = "hanging_root_tips",
                Pivot = [0.5141156f, -0.10035664f, -2.8390765f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_1",
                Surface = "hanging_root_tips",
                Pivot = [0.3789561f, -0.30415744f, -4.0633125f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "fibres_2",
                Surface = "hanging_root_tips",
                Pivot = [-0.0530717f, -0.41017896f, -5.4925575f],
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("root_tip", 0, [0.21f, -0.23f, -7.68f], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("shaft_1", 0, [0, 0, 0], [0.13285033f, 0.14770621f, -1.0899489f], 0.573577f),
            Strike("shaft_2", 0, [0.13285033f, 0.14770621f, -1.0899489f], [0.39033577f, 0.03177479f, -2.3156867f], 0.5048513f),
            Strike("shaft_3", 0, [0.39033577f, 0.03177479f, -2.3156867f], [0.5275544f, -0.23068814f, -3.535429f], 0.42982018f),
            Strike("shaft_4", 0, [0.5275544f, -0.23068814f, -3.535429f], [0.18131773f, -0.36219043f, -4.577628f], 0.3568452f),
            Strike("shaft_5", 0, [0.18131773f, -0.36219043f, -4.577628f], [-0.059025872f, -0.4061511f, -5.7298207f], 0.2666401f),
            Strike("shaft_6", 0, [-0.059025872f, -0.4061511f, -5.7298207f], [0.031162094f, -0.34119922f, -6.5922995f], 0.18612385f),
            Strike("shaft_7", 0, [0.031162094f, -0.34119922f, -6.5922995f], [0.14330477f, -0.27278367f, -7.2278914f], 0.10777748f),
            Strike("tip", 0, [0.17489457f, -0.25307906f, -7.422231f], [0.202369f, -0.23520333f, -7.6173687f], 0.055f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription HangingTree() => new() {
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHangingTree",
                Parameters = [
                    new() {
                        Id = "trunk",
                        Values = [0, 0, -0.16f, 0.1f, 0.06f, 0.65f, -0.21f, 0.22f, 1.6f, -0.12f, 0.47f, 2.6f, 0.28f, 0.66f, 3.03f]
                    },
                    new() {
                        Id = "branches",
                        Values = [-0.07f, 0.14f, 1.15f, -0.87f, 0.35f, 1.7f, -1.9f, 0.49f, 2.33f, -3.04f, 0.76f, 2.58f, -0.08f, 0.26f, 1.62f, 0.91f, 0.57f, 2.09f, 1.85f, 1.45f, 2.57f, 2.91f, 2.04f, 2.78f, -0.09f, 0.18f, 1.38f, 0.32f, -0.63f, 1.91f, 0.67f, -1.38f, 2.34f, 0.92f, -2.64f, 2.62f, -0.19f, 0.3f, 1.85f, -0.7f, 0.96f, 2.58f, -0.91f, 1.8f, 3.05f, -1.37f, 2.64f, 3.26f, -0.02f, 0.37f, 2.21f, 0.66f, 0.4f, 2.83f, 1.6f, 0.26f, 3.34f, 2.34f, -0.04f, 3.47f]
                    },
                    new() { Id = "sockets", Values = [-0.25f, 0.03f, 0.17f, -0.6f, 0.16f, 0.35f, 0.52f, -0.12f, 0.29f] }
                ]
            },
            Connections = [
                new() {
                    Id = "trunk/bough_0",
                    Parent = "trunk",
                    Child = "bough_0",
                    Position = [-0.07f, 0.14f, 1.15f],
                    Detachable = false
                },
                new() {
                    Id = "bough_0/bough_0_crown_0",
                    Parent = "bough_0",
                    Child = "bough_0_crown_0",
                    Position = [-1.6634f, 0.5737f, 2.5675f],
                    Detachable = false
                },
                new() {
                    Id = "bough_0/bough_0_crown_1",
                    Parent = "bough_0",
                    Child = "bough_0_crown_1",
                    Position = [-2.9118626f, 1.1757716f, 2.88f],
                    Detachable = false
                },
                new() {
                    Id = "bough_0/bough_0_crown_2",
                    Parent = "bough_0",
                    Child = "bough_0_crown_2",
                    Position = [-3.1402142f, 0.14818116f, 2.7125f],
                    Detachable = false
                },
                new() {
                    Id = "trunk/bough_1",
                    Parent = "trunk",
                    Child = "bough_1",
                    Position = [-0.08f, 0.26f, 1.62f],
                    Detachable = false
                },
                new() {
                    Id = "bough_1/bough_1_crown_0",
                    Parent = "bough_1",
                    Child = "bough_1_crown_0",
                    Position = [1.7130812f, 2.0199559f, 2.7951f],
                    Detachable = false
                },
                new() {
                    Id = "bough_1/bough_1_crown_1",
                    Parent = "bough_1",
                    Child = "bough_1_crown_1",
                    Position = [2.443328f, 1.1756499f, 3.096f],
                    Detachable = false
                },
                new() {
                    Id = "bough_1/bough_1_crown_2",
                    Parent = "bough_1",
                    Child = "bough_1_crown_2",
                    Position = [3.3063445f, 2.2863915f, 2.9169f],
                    Detachable = false
                },
                new() {
                    Id = "trunk/bough_2",
                    Parent = "trunk",
                    Child = "bough_2",
                    Position = [-0.09f, 0.18f, 1.38f],
                    Detachable = false
                },
                new() {
                    Id = "bough_2/bough_2_crown_0",
                    Parent = "bough_2",
                    Child = "bough_2_crown_0",
                    Position = [0.89210224f, -2.3813853f, 2.5868f],
                    Detachable = false
                },
                new() {
                    Id = "bough_2/bough_2_crown_1",
                    Parent = "bough_2",
                    Child = "bough_2_crown_1",
                    Position = [1.2152005f, -1.6682166f, 2.908f],
                    Detachable = false
                },
                new() {
                    Id = "bough_2/bough_2_crown_2",
                    Parent = "bough_2",
                    Child = "bough_2_crown_2",
                    Position = [0.3086726f, -2.4105082f, 2.7492f],
                    Detachable = false
                },
                new() {
                    Id = "trunk/bough_3",
                    Parent = "trunk",
                    Child = "bough_3",
                    Position = [-0.19f, 0.3f, 1.85f],
                    Detachable = false
                },
                new() {
                    Id = "bough_3/bough_3_crown_0",
                    Parent = "bough_3",
                    Child = "bough_3_crown_0",
                    Position = [-0.8152679f, 2.6371818f, 3.2751f],
                    Detachable = false
                },
                new() {
                    Id = "bough_3/bough_3_crown_1",
                    Parent = "bough_3",
                    Child = "bough_3_crown_1",
                    Position = [-1.7669659f, 2.194174f, 3.576f],
                    Detachable = false
                },
                new() {
                    Id = "bough_3/bough_3_crown_2",
                    Parent = "bough_3",
                    Child = "bough_3_crown_2",
                    Position = [-0.91104764f, 2.0928786f, 3.3969f],
                    Detachable = false
                },
                new() {
                    Id = "trunk/bough_4",
                    Parent = "trunk",
                    Child = "bough_4",
                    Position = [-0.02f, 0.37f, 2.21f],
                    Detachable = false
                },
                new() {
                    Id = "bough_4/bough_4_crown_0",
                    Parent = "bough_4",
                    Child = "bough_4_crown_0",
                    Position = [1.3102807f, -0.13239303f, 3.5403f],
                    Detachable = false
                },
                new() {
                    Id = "bough_4/bough_4_crown_1",
                    Parent = "bough_4",
                    Child = "bough_4_crown_1",
                    Position = [2.5655806f, -0.2144749f, 3.818f],
                    Detachable = false
                },
                new() {
                    Id = "bough_4/bough_4_crown_2",
                    Parent = "bough_4",
                    Child = "bough_4_crown_2",
                    Position = [2.1980355f, 0.61967194f, 3.6157f],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "hanging_tree",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["branch.trunk"],
                Id = "trunk",
                Surface = "hanging_bark",
                Pivot = [0, 0, -0.16f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "bough_0",
                Surface = "hanging_bark",
                Pivot = [-0.07f, 0.14f, 1.15f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_0_crown_0",
                Surface = "hanging_leaf_inner",
                Pivot = [-1.6634f, 0.5737f, 2.5675f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_0_crown_1",
                Surface = "hanging_leaf_lit",
                Pivot = [-2.9118626f, 1.1757716f, 2.88f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_0_crown_2",
                Surface = "hanging_leaf_inner",
                Pivot = [-3.1402142f, 0.14818116f, 2.7125f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "bough_1",
                Surface = "hanging_bark",
                Pivot = [-0.08f, 0.26f, 1.62f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_1_crown_0",
                Surface = "hanging_leaf_inner",
                Pivot = [1.7130812f, 2.0199559f, 2.7951f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_1_crown_1",
                Surface = "hanging_leaf_lit",
                Pivot = [2.443328f, 1.1756499f, 3.096f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_1_crown_2",
                Surface = "hanging_leaf_inner",
                Pivot = [3.3063445f, 2.2863915f, 2.9169f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "bough_2",
                Surface = "hanging_bark",
                Pivot = [-0.09f, 0.18f, 1.38f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_2_crown_0",
                Surface = "hanging_leaf_inner",
                Pivot = [0.89210224f, -2.3813853f, 2.5868f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_2_crown_1",
                Surface = "hanging_leaf_lit",
                Pivot = [1.2152005f, -1.6682166f, 2.908f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_2_crown_2",
                Surface = "hanging_leaf_inner",
                Pivot = [0.3086726f, -2.4105082f, 2.7492f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "bough_3",
                Surface = "hanging_bark",
                Pivot = [-0.19f, 0.3f, 1.85f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_3_crown_0",
                Surface = "hanging_leaf_inner",
                Pivot = [-0.8152679f, 2.6371818f, 3.2751f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_3_crown_1",
                Surface = "hanging_leaf_lit",
                Pivot = [-1.7669659f, 2.194174f, 3.576f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_3_crown_2",
                Surface = "hanging_leaf_inner",
                Pivot = [-0.91104764f, 2.0928786f, 3.3969f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "bough_4",
                Surface = "hanging_bark",
                Pivot = [-0.02f, 0.37f, 2.21f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_4_crown_0",
                Surface = "hanging_leaf_inner",
                Pivot = [1.3102807f, -0.13239303f, 3.5403f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_4_crown_1",
                Surface = "hanging_leaf_lit",
                Pivot = [2.5655806f, -0.2144749f, 3.818f],
                Control = "crown",
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.foliage"],
                Id = "bough_4_crown_2",
                Surface = "hanging_leaf_inner",
                Pivot = [2.1980355f, 0.61967194f, 3.6157f],
                Control = "crown",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() {
                BuildAt = 0,
                Id = "main",
                Part = 0,
                Position = [-0.25f, 0.03f, 0.17f],
                Direction = [0, 0, 1],
                Control = "crown"
            },
            new() {
                BuildAt = 0,
                Id = "west",
                Part = 0,
                Position = [-0.6f, 0.16f, 0.35f],
                Direction = [0, 0, 1],
                Control = "crown"
            },
            new() {
                BuildAt = 0,
                Id = "east",
                Part = 0,
                Position = [0.52f, -0.12f, 0.29f],
                Direction = [0, 0, 1],
                Control = "crown"
            }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [
            new() {
                Id = "crown",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-4.43135f, -3.294704f, -0.274894f],
                Maximum = [4.432733f, 3.507816f, 4.399712f]
            }
        ],
        Motions = [
            new() {
                Id = "settle",
                Duration = 0.56f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 1.15f], [0.038683f, -0.024644f, 0.054016f, 0.997486f]),
                    Key(0.021538f, 1, 0, [0, 0, 0.980929f], [0.034971f, -0.0235f, 0.052032f, 0.997756f]),
                    Key(0.043077f, 1, 0, [0, 0, 0.82729f], [0.027322f, -0.022174f, 0.050127f, 0.998123f]),
                    Key(0.064615f, 1, 0, [0, 0, 0.690501f], [0.016966f, -0.020749f, 0.04826f, 0.998475f]),
                    Key(0.086154f, 1, 0, [0, 0, 0.571352f], [0.005371f, -0.019308f, 0.046393f, 0.998722f]),
                    Key(0.107692f, 1, 0, [0, 0, 0.470013f], [-0.005947f, -0.017925f, 0.044494f, 0.998831f]),
                    Key(0.129231f, 1, 0, [0, 0, 0.385988f], [-0.015633f, -0.016659f, 0.042542f, 0.998833f]),
                    Key(0.150769f, 1, 0, [0, 0, 0.318207f], [-0.022642f, -0.01554f, 0.040528f, 0.998801f]),
                    Key(0.172308f, 1, 0, [0, 0, 0.26507f], [-0.026363f, -0.014578f, 0.038452f, 0.998806f]),
                    Key(0.193846f, 1, 0, [0, 0, 0.2246f], [-0.026651f, -0.013757f, 0.036322f, 0.99889f]),
                    Key(0.215385f, 1, 0, [0, 0, 0.194548f], [-0.023817f, -0.013043f, 0.03415f, 0.999048f]),
                    Key(0.236923f, 1, 0, [0, 0, 0.172567f], [-0.018544f, -0.012396f, 0.031953f, 0.99924f]),
                    Key(0.258462f, 1, 0, [0, 0, 0.156345f], [-0.011767f, -0.011771f, 0.029745f, 0.999419f]),
                    Key(0.28f, 1, 0, [0, 0, 0.14375f], [-0.004523f, -0.011129f, 0.027542f, 0.999548f]),
                    Key(0.301538f, 1, 0, [0, 0, 0.132945f], [0.002198f, -0.010444f, 0.025355f, 0.999622f]),
                    Key(0.323077f, 1, 0, [0, 0, 0.122478f], [0.007589f, -0.009698f, 0.023191f, 0.999655f]),
                    Key(0.344615f, 1, 0, [0, 0, 0.111339f], [0.011126f, -0.008891f, 0.021052f, 0.999677f]),
                    Key(0.366154f, 1, 0, [0, 0, 0.098977f], [0.01261f, -0.008029f, 0.018936f, 0.999709f]),
                    Key(0.387692f, 1, 0, [0, 0, 0.085286f], [0.012171f, -0.007129f, 0.016836f, 0.999759f]),
                    Key(0.409231f, 1, 0, [0, 0, 0.070551f], [0.010217f, -0.006209f, 0.014744f, 0.99982f]),
                    Key(0.430769f, 1, 0, [0, 0, 0.055369f], [0.007338f, -0.005286f, 0.012653f, 0.999879f]),
                    Key(0.452308f, 1, 0, [0, 0, 0.040545f], [0.0042f, -0.004372f, 0.010558f, 0.999926f]),
                    Key(0.473846f, 1, 0, [0, 0, 0.026978f], [0.001425f, -0.003474f, 0.008456f, 0.999957f]),
                    Key(0.495385f, 1, 0, [0, 0, 0.015539f], [-0.000512f, -0.002593f, 0.006347f, 0.999976f]),
                    Key(0.516923f, 1, 0, [0, 0, 0.006958f], [-0.001356f, -0.001725f, 0.004233f, 0.999989f]),
                    Key(0.538462f, 1, 0, [0, 0, 0.001722f], [-0.001105f, -0.000863f, 0.002116f, 0.999997f]),
                    Key(0.56f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = [new() { Id = "stable", At = 0.56f }]
            }
        ],
    };
}
