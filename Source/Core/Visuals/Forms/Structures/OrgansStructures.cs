namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription HornEvilspotter() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [new() { Id = "length", Values = [0.9f] }, new() { Id = "radius", Values = [0.18f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "horn_evilspotter",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.horn_evilspotter", "organ.contact"],
                Id = "horn",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("horn.0", 0, [0, 0, 0], [0.00399f, -0.00884f, 0.072755f], 0.188103f),
            Strike("horn.1", 0, [0.00399f, -0.00884f, 0.072755f], [0.007364f, -0.017072f, 0.145615f], 0.172649f),
            Strike("horn.2", 0, [0.007364f, -0.017072f, 0.145615f], [0.011754f, -0.026307f, 0.218296f], 0.158026f),
            Strike("horn.3", 0, [0.011754f, -0.026307f, 0.218296f], [0.018772f, -0.03813f, 0.290384f], 0.155556f),
            Strike("horn.4", 0, [0.018772f, -0.03813f, 0.290384f], [0.0315f, -0.05245f, 0.361201f], 0.145239f),
            Strike("horn.5", 0, [0.0315f, -0.05245f, 0.361201f], [0.049408f, -0.067946f, 0.430671f], 0.131076f),
            Strike("horn.6", 0, [0.049408f, -0.067946f, 0.430671f], [0.067084f, -0.085895f, 0.499605f], 0.119103f),
            Strike("horn.7", 0, [0.067084f, -0.085895f, 0.499605f], [0.078761f, -0.107961f, 0.56856f], 0.114198f),
            Strike("horn.8", 0, [0.078761f, -0.107961f, 0.56856f], [0.07815f, -0.136155f, 0.636195f], 0.097034f),
            Strike("horn.9", 0, [0.07815f, -0.136155f, 0.636195f], [0.069129f, -0.170226f, 0.700535f], 0.082291f),
            Strike("horn.10", 0, [0.069129f, -0.170226f, 0.700535f], [0.052919f, -0.207f, 0.761914f], 0.075089f),
            Strike("horn.11", 0, [0.052919f, -0.207f, 0.761914f], [0.026732f, -0.243579f, 0.81977f], 0.061041f),
            Strike("horn.12", 0, [0.026732f, -0.243579f, 0.81977f], [-0.020455f, -0.274197f, 0.865781f], 0.042545f),
            Strike("horn.13", 0, [-0.020455f, -0.274197f, 0.865781f], [-0.08f, -0.3f, 0.9f], 0.026652f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription ShellBlack() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [
                    new() { Id = "rows", Values = [5] },
                    new() { Id = "columns", Values = [5] },
                    new() { Id = "spacing", Values = [0.31f, 0.29f] },
                    new() { Id = "thickness", Values = [0.085f] }
                ]
            },
            Connections = [
                new() {
                    Id = "plate_2_2/plate_0_1",
                    Parent = "plate_2_2",
                    Child = "plate_0_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_0_2",
                    Parent = "plate_2_2",
                    Child = "plate_0_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_0_3",
                    Parent = "plate_2_2",
                    Child = "plate_0_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_1_0",
                    Parent = "plate_2_2",
                    Child = "plate_1_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_1_1",
                    Parent = "plate_2_2",
                    Child = "plate_1_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_1_2",
                    Parent = "plate_2_2",
                    Child = "plate_1_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_1_3",
                    Parent = "plate_2_2",
                    Child = "plate_1_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_2_0",
                    Parent = "plate_2_2",
                    Child = "plate_2_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_2_1",
                    Parent = "plate_2_2",
                    Child = "plate_2_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_2_3",
                    Parent = "plate_2_2",
                    Child = "plate_2_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_2_4",
                    Parent = "plate_2_2",
                    Child = "plate_2_4",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_3_0",
                    Parent = "plate_2_2",
                    Child = "plate_3_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_3_1",
                    Parent = "plate_2_2",
                    Child = "plate_3_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_3_2",
                    Parent = "plate_2_2",
                    Child = "plate_3_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_3_3",
                    Parent = "plate_2_2",
                    Child = "plate_3_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_4_1",
                    Parent = "plate_2_2",
                    Child = "plate_4_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_4_2",
                    Parent = "plate_2_2",
                    Child = "plate_4_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "plate_2_2/plate_4_3",
                    Parent = "plate_2_2",
                    Child = "plate_4_3",
                    Position = [0, 0, 0],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "shell_black",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_2_2",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_0_1",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_0_2",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_0_3",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_1_0",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_1_1",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_1_2",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_1_3",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_2_0",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_2_1",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_2_3",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_2_4",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_3_0",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_3_1",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_3_2",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_3_3",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_4_1",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_4_2",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.shell_black", "organ.contact"],
                Id = "plate_4_3",
                Surface = "shell",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("plate_2_2.0", 0, [-0.12f, 0, 0.04f], [0.12f, 0, 0.04f], 0.176259f),
            Strike("plate_0_1.0", 1, [-0.43f, -0.58f, -0.10261131f], [-0.19f, -0.58f, -0.10261131f], 0.217244f),
            Strike("plate_0_2.0", 2, [-0.12f, -0.58f, -0.057182223f], [0.12f, -0.58f, -0.057182223f], 0.200447f),
            Strike("plate_0_3.0", 3, [0.19f, -0.58f, -0.10261131f], [0.43f, -0.58f, -0.10261131f], 0.217244f),
            Strike("plate_1_0.0", 4, [-0.585f, -0.29f, -0.08651101f], [-0.345f, -0.29f, -0.08651101f], 0.208694f),
            Strike("plate_1_1.0", 5, [-0.275f, -0.29f, 0.0043471716f], [-0.035f, -0.29f, 0.0043471716f], 0.193214f),
            Strike("plate_1_2.0", 6, [0.035f, -0.29f, 0.0043471716f], [0.275f, -0.29f, 0.0043471716f], 0.193214f),
            Strike("plate_1_3.0", 7, [0.345f, -0.29f, -0.08651101f], [0.585f, -0.29f, -0.08651101f], 0.208694f),
            Strike("plate_2_0.0", 8, [-0.74f, 0, -0.14171636f], [-0.5f, 0, -0.14171636f], 0.200751f),
            Strike("plate_2_1.0", 9, [-0.43f, 0, -0.005429091f], [-0.19f, 0, -0.005429091f], 0.186746f),
            Strike("plate_2_3.0", 10, [0.19f, 0, -0.005429091f], [0.43f, 0, -0.005429091f], 0.186746f),
            Strike("plate_2_4.0", 11, [0.5f, 0, -0.14171636f], [0.74f, 0, -0.14171636f], 0.200751f),
            Strike("plate_3_0.0", 12, [-0.585f, 0.29f, -0.08651101f], [-0.345f, 0.29f, -0.08651101f], 0.208694f),
            Strike("plate_3_1.0", 13, [-0.275f, 0.29f, 0.0043471716f], [-0.035f, 0.29f, 0.0043471716f], 0.193214f),
            Strike("plate_3_2.0", 14, [0.035f, 0.29f, 0.0043471716f], [0.275f, 0.29f, 0.0043471716f], 0.193214f),
            Strike("plate_3_3.0", 15, [0.345f, 0.29f, -0.08651101f], [0.585f, 0.29f, -0.08651101f], 0.208694f),
            Strike("plate_4_1.0", 16, [-0.43f, 0.58f, -0.10261131f], [-0.19f, 0.58f, -0.10261131f], 0.217244f),
            Strike("plate_4_2.0", 17, [-0.12f, 0.58f, -0.057182223f], [0.12f, 0.58f, -0.057182223f], 0.200447f),
            Strike("plate_4_3.0", 18, [0.19f, 0.58f, -0.10261131f], [0.43f, 0.58f, -0.10261131f], 0.217244f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Tails1() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [
                    new() { Id = "tails", Values = [1] },
                    new() { Id = "spread", Values = [1.9f] },
                    new() { Id = "rows", Values = [20] },
                    new() { Id = "sides", Values = [12] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "tails1",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.tails1", "organ.contact"],
                Id = "tail_0",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.0",
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("tail_0.0", 0, [0, 0, 0], [-0.002722f, -0.021547f, 0.155083f], 0.129363f),
            Strike("tail_0.1", 0, [-0.002722f, -0.021547f, 0.155083f], [0.004596f, -0.054569f, 0.30785f], 0.164262f),
            Strike("tail_0.2", 0, [0.004596f, -0.054569f, 0.30785f], [0.022288f, -0.098355f, 0.457157f], 0.182632f),
            Strike("tail_0.3", 0, [0.022288f, -0.098355f, 0.457157f], [0.042878f, -0.145585f, 0.605048f], 0.187533f),
            Strike("tail_0.4", 0, [0.042878f, -0.145585f, 0.605048f], [0.063104f, -0.193592f, 0.752746f], 0.187533f),
            Strike("tail_0.5", 0, [0.063104f, -0.193592f, 0.752746f], [0.080123f, -0.240394f, 0.901297f], 0.180457f),
            Strike("tail_0.6", 0, [0.080123f, -0.240394f, 0.901297f], [0.092455f, -0.28553f, 1.05067f], 0.162722f),
            Strike("tail_0.7", 0, [0.092455f, -0.28553f, 1.05067f], [0.10218f, -0.330412f, 1.200395f], 0.135765f),
            Strike("tail_0.8", 0, [0.10218f, -0.330412f, 1.200395f], [0.110822f, -0.375177f, 1.350222f], 0.101116f),
            Strike("tail_0.9", 0, [0.110822f, -0.375177f, 1.350222f], [0.12f, -0.42f, 1.5f], 0.059956f)
        ],
        Controls = [
            new() {
                Id = "tail.0",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.16131f, -0.427696f, -0.006874f],
                Maximum = [0.244015f, 0.089452f, 1.5f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription Tails3() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [
                    new() { Id = "tails", Values = [3] },
                    new() { Id = "spread", Values = [1.9f] },
                    new() { Id = "rows", Values = [20] },
                    new() { Id = "sides", Values = [12] }
                ]
            },
            Connections = [
                new() { Id = "tail_0/tail_1", Parent = "tail_0", Child = "tail_1", Position = [0, 0, 0], Detachable = false },
                new() { Id = "tail_0/tail_2", Parent = "tail_0", Child = "tail_2", Position = [0, 0, 0], Detachable = false }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "tails3",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.tails3", "organ.contact"],
                Id = "tail_0",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails3", "organ.contact"],
                Id = "tail_1",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails3", "organ.contact"],
                Id = "tail_2",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.2",
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("tail_0.0", 0, [0, 0, 0], [-0.071372f, -0.01988f, 0.143347f], 0.129364f),
            Strike("tail_0.1", 0, [-0.071372f, -0.01988f, 0.143347f], [-0.149555f, -0.04755f, 0.28164f], 0.164263f),
            Strike("tail_0.2", 0, [-0.149555f, -0.04755f, 0.28164f], [-0.237131f, -0.082556f, 0.41258f], 0.182633f),
            Strike("tail_0.3", 0, [-0.237131f, -0.082556f, 0.41258f], [-0.327562f, -0.120482f, 0.540738f], 0.187532f),
            Strike("tail_0.4", 0, [-0.327562f, -0.120482f, 0.540738f], [-0.41783f, -0.160746f, 0.668301f], 0.187532f),
            Strike("tail_0.5", 0, [-0.41783f, -0.160746f, 0.668301f], [-0.505627f, -0.203601f, 0.796742f], 0.180457f),
            Strike("tail_0.6", 0, [-0.505627f, -0.203601f, 0.796742f], [-0.58703f, -0.250309f, 0.927962f], 0.162722f),
            Strike("tail_0.7", 0, [-0.58703f, -0.250309f, 0.927962f], [-0.659004f, -0.303752f, 1.062101f], 0.135765f),
            Strike("tail_0.8", 0, [-0.659004f, -0.303752f, 1.062101f], [-0.724854f, -0.361998f, 1.197412f], 0.101116f),
            Strike("tail_0.9", 0, [-0.724854f, -0.361998f, 1.197412f], [-0.791025f, -0.42f, 1.332673f], 0.059956f),
            Strike("tail_1.0", 1, [0, 0, 0], [-0.002722f, -0.021547f, 0.155083f], 0.129363f),
            Strike("tail_1.1", 1, [-0.002722f, -0.021547f, 0.155083f], [0.004596f, -0.054569f, 0.30785f], 0.164262f),
            Strike("tail_1.2", 1, [0.004596f, -0.054569f, 0.30785f], [0.022288f, -0.098355f, 0.457157f], 0.182632f),
            Strike("tail_1.3", 1, [0.022288f, -0.098355f, 0.457157f], [0.042878f, -0.145585f, 0.605048f], 0.187533f),
            Strike("tail_1.4", 1, [0.042878f, -0.145585f, 0.605048f], [0.063104f, -0.193592f, 0.752746f], 0.187533f),
            Strike("tail_1.5", 1, [0.063104f, -0.193592f, 0.752746f], [0.080123f, -0.240394f, 0.901297f], 0.180457f),
            Strike("tail_1.6", 1, [0.080123f, -0.240394f, 0.901297f], [0.092455f, -0.28553f, 1.05067f], 0.162722f),
            Strike("tail_1.7", 1, [0.092455f, -0.28553f, 1.05067f], [0.10218f, -0.330412f, 1.200395f], 0.135765f),
            Strike("tail_1.8", 1, [0.10218f, -0.330412f, 1.200395f], [0.110822f, -0.375177f, 1.350222f], 0.101116f),
            Strike("tail_1.9", 1, [0.110822f, -0.375177f, 1.350222f], [0.12f, -0.42f, 1.5f], 0.059956f),
            Strike("tail_2.0", 2, [0, 0, 0], [0.073947f, -0.022269f, 0.157031f], 0.129363f),
            Strike("tail_2.1", 2, [0.073947f, -0.022269f, 0.157031f], [0.168727f, -0.05211f, 0.30068f], 0.164263f),
            Strike("tail_2.2", 2, [0.168727f, -0.05211f, 0.30068f], [0.282831f, -0.086689f, 0.428762f], 0.182632f),
            Strike("tail_2.3", 2, [0.282831f, -0.086689f, 0.428762f], [0.402211f, -0.123245f, 0.551436f], 0.187533f),
            Strike("tail_2.4", 2, [0.402211f, -0.123245f, 0.551436f], [0.522299f, -0.161814f, 0.672798f], 0.187533f),
            Strike("tail_2.5", 2, [0.522299f, -0.161814f, 0.672798f], [0.639914f, -0.203065f, 0.795679f], 0.180457f),
            Strike("tail_2.6", 2, [0.639914f, -0.203065f, 0.795679f], [0.749745f, -0.248836f, 0.923947f], 0.162722f),
            Strike("tail_2.7", 2, [0.749745f, -0.248836f, 0.923947f], [0.848224f, -0.302296f, 1.058344f], 0.135765f),
            Strike("tail_2.8", 2, [0.848224f, -0.302296f, 1.058344f], [0.939483f, -0.361252f, 1.195559f], 0.101116f),
            Strike("tail_2.9", 2, [0.939483f, -0.361252f, 1.195559f], [1.031025f, -0.42f, 1.332673f], 0.059957f)
        ],
        Controls = [
            new() {
                Id = "tail.0",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.791025f, -0.42546f, -0.020554f],
                Maximum = [0.043309f, 0.114853f, 1.332673f]
            },
            new() {
                Id = "tail.1",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.16131f, -0.427696f, -0.006874f],
                Maximum = [0.244015f, 0.089452f, 1.5f]
            },
            new() {
                Id = "tail.2",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.043357f, -0.425464f, -0.020553f],
                Maximum = [1.031025f, 0.11098f, 1.332673f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription Tails6() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [
                    new() { Id = "tails", Values = [6] },
                    new() { Id = "spread", Values = [1.9f] },
                    new() { Id = "rows", Values = [20] },
                    new() { Id = "sides", Values = [12] }
                ]
            },
            Connections = [
                new() { Id = "tail_0/tail_1", Parent = "tail_0", Child = "tail_1", Position = [0, 0, 0], Detachable = false },
                new() { Id = "tail_0/tail_2", Parent = "tail_0", Child = "tail_2", Position = [0, 0, 0], Detachable = false },
                new() { Id = "tail_0/tail_3", Parent = "tail_0", Child = "tail_3", Position = [0, 0, 0], Detachable = false },
                new() { Id = "tail_0/tail_4", Parent = "tail_0", Child = "tail_4", Position = [0, 0, 0], Detachable = false },
                new() { Id = "tail_0/tail_5", Parent = "tail_0", Child = "tail_5", Position = [0, 0, 0], Detachable = false }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "tails6",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_0",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_1",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_2",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_3",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.3",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_4",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.4",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.tails6", "organ.contact"],
                Id = "tail_5",
                Surface = "fur",
                Pivot = [0, 0, 0],
                Control = "tail.5",
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("tail_0.0", 0, [0, 0, 0], [-0.071372f, -0.01988f, 0.143347f], 0.129364f),
            Strike("tail_0.1", 0, [-0.071372f, -0.01988f, 0.143347f], [-0.149555f, -0.04755f, 0.28164f], 0.164263f),
            Strike("tail_0.2", 0, [-0.149555f, -0.04755f, 0.28164f], [-0.237131f, -0.082556f, 0.41258f], 0.182633f),
            Strike("tail_0.3", 0, [-0.237131f, -0.082556f, 0.41258f], [-0.327562f, -0.120482f, 0.540738f], 0.187532f),
            Strike("tail_0.4", 0, [-0.327562f, -0.120482f, 0.540738f], [-0.41783f, -0.160746f, 0.668301f], 0.187532f),
            Strike("tail_0.5", 0, [-0.41783f, -0.160746f, 0.668301f], [-0.505627f, -0.203601f, 0.796742f], 0.180457f),
            Strike("tail_0.6", 0, [-0.505627f, -0.203601f, 0.796742f], [-0.58703f, -0.250309f, 0.927962f], 0.162722f),
            Strike("tail_0.7", 0, [-0.58703f, -0.250309f, 0.927962f], [-0.659004f, -0.303752f, 1.062101f], 0.135765f),
            Strike("tail_0.8", 0, [-0.659004f, -0.303752f, 1.062101f], [-0.724854f, -0.361998f, 1.197412f], 0.101116f),
            Strike("tail_0.9", 0, [-0.724854f, -0.361998f, 1.197412f], [-0.791025f, -0.42f, 1.332673f], 0.059956f),
            Strike("tail_1.0", 1, [0, 0, 0], [-0.049904f, -0.020542f, 0.148456f], 0.129363f),
            Strike("tail_1.1", 1, [-0.049904f, -0.020542f, 0.148456f], [-0.103444f, -0.050788f, 0.293869f], 0.164263f),
            Strike("tail_1.2", 1, [-0.103444f, -0.050788f, 0.293869f], [-0.162839f, -0.090621f, 0.434712f], 0.182632f),
            Strike("tail_1.3", 1, [-0.162839f, -0.090621f, 0.434712f], [-0.223345f, -0.134016f, 0.574038f], 0.187532f),
            Strike("tail_1.4", 1, [-0.223345f, -0.134016f, 0.574038f], [-0.282099f, -0.17921f, 0.71354f], 0.187532f),
            Strike("tail_1.5", 1, [-0.282099f, -0.17921f, 0.71354f], [-0.336237f, -0.22531f, 0.854595f], 0.180457f),
            Strike("tail_1.6", 1, [-0.336237f, -0.22531f, 0.854595f], [-0.381373f, -0.272124f, 0.998514f], 0.162722f),
            Strike("tail_1.7", 1, [-0.381373f, -0.272124f, 0.998514f], [-0.418072f, -0.320865f, 1.14421f], 0.135766f),
            Strike("tail_1.8", 1, [-0.418072f, -0.320865f, 1.14421f], [-0.450659f, -0.370563f, 1.290571f], 0.101117f),
            Strike("tail_1.9", 1, [-0.450659f, -0.370563f, 1.290571f], [-0.484388f, -0.42f, 1.43676f], 0.059957f),
            Strike("tail_2.0", 2, [0, 0, 0], [-0.019776f, -0.021175f, 0.152919f], 0.129363f),
            Strike("tail_2.1", 2, [-0.019776f, -0.021175f, 0.152919f], [-0.034927f, -0.053627f, 0.304279f], 0.164263f),
            Strike("tail_2.2", 2, [-0.034927f, -0.053627f, 0.304279f], [-0.045883f, -0.097118f, 0.453321f], 0.182632f),
            Strike("tail_2.3", 2, [-0.045883f, -0.097118f, 0.453321f], [-0.055145f, -0.144259f, 0.601373f], 0.187533f),
            Strike("tail_2.4", 2, [-0.055145f, -0.144259f, 0.601373f], [-0.063409f, -0.192293f, 0.749196f], 0.187533f),
            Strike("tail_2.5", 2, [-0.063409f, -0.192293f, 0.749196f], [-0.070962f, -0.239213f, 0.897427f], 0.180457f),
            Strike("tail_2.6", 2, [-0.070962f, -0.239213f, 0.897427f], [-0.077324f, -0.284553f, 1.046166f], 0.162721f),
            Strike("tail_2.7", 2, [-0.077324f, -0.284553f, 1.046166f], [-0.082343f, -0.329737f, 1.195024f], 0.135765f),
            Strike("tail_2.8", 2, [-0.082343f, -0.329737f, 1.195024f], [-0.086799f, -0.374852f, 1.343922f], 0.101117f),
            Strike("tail_2.9", 2, [-0.086799f, -0.374852f, 1.343922f], [-0.091522f, -0.42f, 1.492802f], 0.059957f),
            Strike("tail_3.0", 3, [0, 0, 0], [0.014908f, -0.021927f, 0.157019f], 0.129364f),
            Strike("tail_3.1", 3, [0.014908f, -0.021927f, 0.157019f], [0.044846f, -0.054991f, 0.309674f], 0.164263f),
            Strike("tail_3.2", 3, [0.044846f, -0.054991f, 0.309674f], [0.090268f, -0.097844f, 0.456156f], 0.182632f),
            Strike("tail_3.3", 3, [0.090268f, -0.097844f, 0.456156f], [0.139486f, -0.143857f, 0.600462f], 0.187533f),
            Strike("tail_3.4", 3, [0.139486f, -0.143857f, 0.600462f], [0.187335f, -0.190872f, 0.744903f], 0.187533f),
            Strike("tail_3.5", 3, [0.187335f, -0.190872f, 0.744903f], [0.229011f, -0.237363f, 0.891396f], 0.180457f),
            Strike("tail_3.6", 3, [0.229011f, -0.237363f, 0.891396f], [0.260613f, -0.282879f, 1.040672f], 0.162722f),
            Strike("tail_3.7", 3, [0.260613f, -0.282879f, 1.040672f], [0.285698f, -0.328561f, 1.191157f], 0.135765f),
            Strike("tail_3.8", 3, [0.285698f, -0.328561f, 1.191157f], [0.30799f, -0.37429f, 1.342072f], 0.101116f),
            Strike("tail_3.9", 3, [0.30799f, -0.37429f, 1.342072f], [0.331522f, -0.42f, 1.492802f], 0.059957f),
            Strike("tail_4.0", 4, [0, 0, 0], [0.04856f, -0.022405f, 0.15882f], 0.129363f),
            Strike("tail_4.1", 4, [0.04856f, -0.022405f, 0.15882f], [0.117771f, -0.054222f, 0.307728f], 0.164263f),
            Strike("tail_4.2", 4, [0.117771f, -0.054222f, 0.307728f], [0.207008f, -0.093071f, 0.444144f], 0.182633f),
            Strike("tail_4.3", 4, [0.207008f, -0.093071f, 0.444144f], [0.301121f, -0.134463f, 0.576528f], 0.187533f),
            Strike("tail_4.4", 4, [0.301121f, -0.134463f, 0.576528f], [0.394263f, -0.177556f, 0.709052f], 0.187533f),
            Strike("tail_4.5", 4, [0.394263f, -0.177556f, 0.709052f], [0.481309f, -0.222198f, 0.845125f], 0.180457f),
            Strike("tail_4.6", 4, [0.481309f, -0.222198f, 0.845125f], [0.554453f, -0.268832f, 0.988438f], 0.162722f),
            Strike("tail_4.7", 4, [0.554453f, -0.268832f, 0.988438f], [0.614865f, -0.318371f, 1.136695f], 0.135765f),
            Strike("tail_4.8", 4, [0.614865f, -0.318371f, 1.136695f], [0.668862f, -0.369352f, 1.286953f], 0.101117f),
            Strike("tail_4.9", 4, [0.668862f, -0.369352f, 1.286953f], [0.724388f, -0.42f, 1.43676f], 0.059957f),
            Strike("tail_5.0", 5, [0, 0, 0], [0.073947f, -0.022269f, 0.157031f], 0.129363f),
            Strike("tail_5.1", 5, [0.073947f, -0.022269f, 0.157031f], [0.168727f, -0.05211f, 0.30068f], 0.164263f),
            Strike("tail_5.2", 5, [0.168727f, -0.05211f, 0.30068f], [0.282831f, -0.086689f, 0.428762f], 0.182632f),
            Strike("tail_5.3", 5, [0.282831f, -0.086689f, 0.428762f], [0.402211f, -0.123245f, 0.551436f], 0.187533f),
            Strike("tail_5.4", 5, [0.402211f, -0.123245f, 0.551436f], [0.522299f, -0.161814f, 0.672798f], 0.187533f),
            Strike("tail_5.5", 5, [0.522299f, -0.161814f, 0.672798f], [0.639914f, -0.203065f, 0.795679f], 0.180457f),
            Strike("tail_5.6", 5, [0.639914f, -0.203065f, 0.795679f], [0.749745f, -0.248836f, 0.923947f], 0.162722f),
            Strike("tail_5.7", 5, [0.749745f, -0.248836f, 0.923947f], [0.848224f, -0.302296f, 1.058344f], 0.135765f),
            Strike("tail_5.8", 5, [0.848224f, -0.302296f, 1.058344f], [0.939483f, -0.361252f, 1.195559f], 0.101116f),
            Strike("tail_5.9", 5, [0.939483f, -0.361252f, 1.195559f], [1.031025f, -0.42f, 1.332673f], 0.059957f)
        ],
        Controls = [
            new() {
                Id = "tail.0",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.791025f, -0.42546f, -0.020554f],
                Maximum = [0.043309f, 0.114853f, 1.332673f]
            },
            new() {
                Id = "tail.1",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.502602f, -0.430085f, -0.015877f],
                Maximum = [0.058623f, 0.11265f, 1.43676f]
            },
            new() {
                Id = "tail.2",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.244509f, -0.427505f, -0.008914f],
                Maximum = [0.13636f, 0.090184f, 1.492802f]
            },
            new() {
                Id = "tail.3",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.119549f, -0.427267f, -0.008913f],
                Maximum = [0.394239f, 0.088944f, 1.492802f]
            },
            new() {
                Id = "tail.4",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.06041f, -0.429671f, -0.015876f],
                Maximum = [0.725373f, 0.109667f, 1.43676f]
            },
            new() {
                Id = "tail.5",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.043357f, -0.425464f, -0.020553f],
                Maximum = [1.031025f, 0.11098f, 1.332673f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription WingFierce() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [new() { Id = "membrane", Values = [1] }, new() { Id = "feathers", Values = [0] }]
            },
            Connections = [
                new() {
                    Id = "left_arm/left_finger_0",
                    Parent = "left_arm",
                    Child = "left_finger_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_finger_1",
                    Parent = "left_arm",
                    Child = "left_finger_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_1_0",
                    Parent = "left_arm",
                    Child = "left_membrane_1_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_1_1",
                    Parent = "left_arm",
                    Child = "left_membrane_1_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_1_2",
                    Parent = "left_arm",
                    Child = "left_membrane_1_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_1_3",
                    Parent = "left_arm",
                    Child = "left_membrane_1_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_finger_2",
                    Parent = "left_arm",
                    Child = "left_finger_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_2_0",
                    Parent = "left_arm",
                    Child = "left_membrane_2_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_2_1",
                    Parent = "left_arm",
                    Child = "left_membrane_2_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_2_2",
                    Parent = "left_arm",
                    Child = "left_membrane_2_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_2_3",
                    Parent = "left_arm",
                    Child = "left_membrane_2_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_finger_3",
                    Parent = "left_arm",
                    Child = "left_finger_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_3_0",
                    Parent = "left_arm",
                    Child = "left_membrane_3_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_3_1",
                    Parent = "left_arm",
                    Child = "left_membrane_3_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_3_2",
                    Parent = "left_arm",
                    Child = "left_membrane_3_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_membrane_3_3",
                    Parent = "left_arm",
                    Child = "left_membrane_3_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_arm",
                    Parent = "left_arm",
                    Child = "right_arm",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_finger_0",
                    Parent = "left_arm",
                    Child = "right_finger_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_finger_1",
                    Parent = "left_arm",
                    Child = "right_finger_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_1_0",
                    Parent = "left_arm",
                    Child = "right_membrane_1_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_1_1",
                    Parent = "left_arm",
                    Child = "right_membrane_1_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_1_2",
                    Parent = "left_arm",
                    Child = "right_membrane_1_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_1_3",
                    Parent = "left_arm",
                    Child = "right_membrane_1_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_finger_2",
                    Parent = "left_arm",
                    Child = "right_finger_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_2_0",
                    Parent = "left_arm",
                    Child = "right_membrane_2_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_2_1",
                    Parent = "left_arm",
                    Child = "right_membrane_2_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_2_2",
                    Parent = "left_arm",
                    Child = "right_membrane_2_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_2_3",
                    Parent = "left_arm",
                    Child = "right_membrane_2_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_finger_3",
                    Parent = "left_arm",
                    Child = "right_finger_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_3_0",
                    Parent = "left_arm",
                    Child = "right_membrane_3_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_3_1",
                    Parent = "left_arm",
                    Child = "right_membrane_3_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_3_2",
                    Parent = "left_arm",
                    Child = "right_membrane_3_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_membrane_3_3",
                    Parent = "left_arm",
                    Child = "right_membrane_3_3",
                    Position = [0, 0, 0],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "wing_fierce",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_arm",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_finger_0",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_finger_1",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_1_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_1_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_1_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_1_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_finger_2",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_2_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_2_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_2_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_2_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_finger_3",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_3_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_3_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_3_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "left_membrane_3_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_arm",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_finger_0",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_finger_1",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_1_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_1_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_1_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_1_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_finger_2",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_2_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_2_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_2_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_2_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_finger_3",
                Surface = "ivory",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_3_0",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_3_1",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_3_2",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fierce", "organ.contact"],
                Id = "right_membrane_3_3",
                Surface = "membrane",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("left_arm.0", 0, [0, 0, 0], [-0.173195f, -0.015121f, 0.070509f], 0.078377f),
            Strike("left_arm.1", 0, [-0.173195f, -0.015121f, 0.070509f], [-0.34905f, -0.039798f, 0.129771f], 0.067844f),
            Strike("left_arm.2", 0, [-0.34905f, -0.039798f, 0.129771f], [-0.522256f, -0.103078f, 0.162929f], 0.060518f),
            Strike("left_arm.3", 0, [-0.522256f, -0.103078f, 0.162929f], [-0.696787f, -0.169134f, 0.179589f], 0.051115f),
            Strike("left_arm.4", 0, [-0.696787f, -0.169134f, 0.179589f], [-0.88075f, -0.161997f, 0.172431f], 0.049204f),
            Strike("left_arm.5", 0, [-0.88075f, -0.161997f, 0.172431f], [-1.043006f, -0.075314f, 0.137849f], 0.031288f),
            Strike("left_arm.6", 0, [-1.043006f, -0.075314f, 0.137849f], [-1.2f, 0.02f, 0.1f], 0.017729f),
            Strike("left_finger_0.0", 1, [-0.4f, -0.1f, 0.13f], [-0.47f, -0.012501f, 0.11f], 0.026128f),
            Strike("left_finger_0.1", 1, [-0.47f, -0.012501f, 0.11f], [-0.54f, 0.075f, 0.09f], 0.019411f),
            Strike("left_finger_0.2", 1, [-0.54f, 0.075f, 0.09f], [-0.61f, 0.162501f, 0.07f], 0.015863f),
            Strike("left_finger_0.3", 1, [-0.61f, 0.162501f, 0.07f], [-0.68f, 0.25f, 0.05f], 0.008802f),
            Strike("left_finger_1.0", 2, [-0.666667f, -0.073333f, 0.13f], [-0.751666f, 0.068292f, 0.11f], 0.026128f),
            Strike("left_finger_1.1", 2, [-0.751666f, 0.068292f, 0.11f], [-0.836666f, 0.209919f, 0.09f], 0.019411f),
            Strike("left_finger_1.2", 2, [-0.836666f, 0.209919f, 0.09f], [-0.921667f, 0.351547f, 0.07f], 0.015863f),
            Strike("left_finger_1.3", 2, [-0.921667f, 0.351547f, 0.07f], [-1.006667f, 0.493173f, 0.05f], 0.008802f),
            Strike("left_membrane_1_0.0", 3, [-0.435f, -0.05625f, 0.12f], [-0.70916665f, -0.0025200394f, 0.12f], 0.085601f),
            Strike("left_membrane_1_1.0", 4, [-0.505f, 0.03125f, 0.1f], [-0.7941667f, 0.13910654f, 0.1f], 0.085601f),
            Strike("left_membrane_1_2.0", 5, [-0.575f, 0.11875f, 0.08f], [-0.87916666f, 0.28073314f, 0.08f], 0.085601f),
            Strike("left_membrane_1_3.0", 6, [-0.645f, 0.20625f, 0.06f], [-0.96416664f, 0.42235973f, 0.06f], 0.085601f),
            Strike("left_finger_2.0", 7, [-0.933333f, -0.046667f, 0.13f], [-1.033333f, 0.094959f, 0.11f], 0.026128f),
            Strike("left_finger_2.1", 7, [-1.033333f, 0.094959f, 0.11f], [-1.133333f, 0.236586f, 0.09f], 0.019411f),
            Strike("left_finger_2.2", 7, [-1.133333f, 0.236586f, 0.09f], [-1.233334f, 0.378214f, 0.07f], 0.015863f),
            Strike("left_finger_2.3", 7, [-1.233334f, 0.378214f, 0.07f], [-1.333333f, 0.51984f, 0.05f], 0.008802f),
            Strike("left_membrane_2_0.0", 8, [-0.709167f, -0.00251975f, 0.12f], [-0.98333335f, 0.024146628f, 0.12f], 0.089561f),
            Strike("left_membrane_2_1.0", 9, [-0.794167f, 0.13910675f, 0.1f], [-1.0833334f, 0.16577321f, 0.1f], 0.089561f),
            Strike("left_membrane_2_2.0", 10, [-0.879167f, 0.28073326f, 0.08f], [-1.1833333f, 0.3073998f, 0.08f], 0.089561f),
            Strike("left_membrane_2_3.0", 11, [-0.964167f, 0.42235976f, 0.06f], [-1.2833333f, 0.44902638f, 0.06f], 0.089561f),
            Strike("left_finger_3.0", 12, [-1.2f, -0.02f, 0.13f], [-1.314999f, 0.067499f, 0.11f], 0.026127f),
            Strike("left_finger_3.1", 12, [-1.314999f, 0.067499f, 0.11f], [-1.429999f, 0.155f, 0.09f], 0.019411f),
            Strike("left_finger_3.2", 12, [-1.429999f, 0.155f, 0.09f], [-1.545001f, 0.242501f, 0.07f], 0.015863f),
            Strike("left_finger_3.3", 12, [-1.545001f, 0.242501f, 0.07f], [-1.66f, 0.33f, 0.05f], 0.008802f),
            Strike("left_membrane_3_0.0", 13, [-0.983333f, 0.024146374f, 0.12f], [-1.2575f, 0.02375f, 0.12f], 0.089561f),
            Strike("left_membrane_3_1.0", 14, [-1.083333f, 0.16577312f, 0.1f], [-1.3725f, 0.11125f, 0.1f], 0.089561f),
            Strike("left_membrane_3_2.0", 15, [-1.183333f, 0.30739987f, 0.08f], [-1.4875f, 0.19875f, 0.08f], 0.089561f),
            Strike("left_membrane_3_3.0", 16, [-1.283333f, 0.4490266f, 0.06f], [-1.6025f, 0.28625f, 0.06f], 0.089561f),
            Strike("right_arm.0", 17, [0, 0, 0], [0.173195f, -0.015121f, 0.070509f], 0.078377f),
            Strike("right_arm.1", 17, [0.173195f, -0.015121f, 0.070509f], [0.34905f, -0.039798f, 0.129771f], 0.067844f),
            Strike("right_arm.2", 17, [0.34905f, -0.039798f, 0.129771f], [0.522256f, -0.103078f, 0.162929f], 0.060518f),
            Strike("right_arm.3", 17, [0.522256f, -0.103078f, 0.162929f], [0.696787f, -0.169134f, 0.179589f], 0.051115f),
            Strike("right_arm.4", 17, [0.696787f, -0.169134f, 0.179589f], [0.88075f, -0.161997f, 0.172431f], 0.049204f),
            Strike("right_arm.5", 17, [0.88075f, -0.161997f, 0.172431f], [1.043006f, -0.075314f, 0.137849f], 0.031288f),
            Strike("right_arm.6", 17, [1.043006f, -0.075314f, 0.137849f], [1.2f, 0.02f, 0.1f], 0.017729f),
            Strike("right_finger_0.0", 18, [0.4f, -0.1f, 0.13f], [0.47f, -0.012501f, 0.11f], 0.026128f),
            Strike("right_finger_0.1", 18, [0.47f, -0.012501f, 0.11f], [0.54f, 0.075f, 0.09f], 0.019411f),
            Strike("right_finger_0.2", 18, [0.54f, 0.075f, 0.09f], [0.61f, 0.162501f, 0.07f], 0.015863f),
            Strike("right_finger_0.3", 18, [0.61f, 0.162501f, 0.07f], [0.68f, 0.25f, 0.05f], 0.008802f),
            Strike("right_finger_1.0", 19, [0.666667f, -0.073333f, 0.13f], [0.751666f, 0.068292f, 0.11f], 0.026128f),
            Strike("right_finger_1.1", 19, [0.751666f, 0.068292f, 0.11f], [0.836666f, 0.209919f, 0.09f], 0.019411f),
            Strike("right_finger_1.2", 19, [0.836666f, 0.209919f, 0.09f], [0.921667f, 0.351547f, 0.07f], 0.015863f),
            Strike("right_finger_1.3", 19, [0.921667f, 0.351547f, 0.07f], [1.006667f, 0.493173f, 0.05f], 0.008802f),
            Strike("right_membrane_1_0.0", 20, [0.435f, -0.05625f, 0.12f], [0.70916665f, -0.0025200394f, 0.12f], 0.085601f),
            Strike("right_membrane_1_1.0", 21, [0.505f, 0.03125f, 0.1f], [0.7941667f, 0.13910654f, 0.1f], 0.085601f),
            Strike("right_membrane_1_2.0", 22, [0.575f, 0.11875f, 0.08f], [0.87916666f, 0.28073314f, 0.08f], 0.085601f),
            Strike("right_membrane_1_3.0", 23, [0.645f, 0.20625f, 0.06f], [0.96416664f, 0.42235973f, 0.06f], 0.085601f),
            Strike("right_finger_2.0", 24, [0.933333f, -0.046667f, 0.13f], [1.033333f, 0.094959f, 0.11f], 0.026128f),
            Strike("right_finger_2.1", 24, [1.033333f, 0.094959f, 0.11f], [1.133333f, 0.236586f, 0.09f], 0.019411f),
            Strike("right_finger_2.2", 24, [1.133333f, 0.236586f, 0.09f], [1.233334f, 0.378214f, 0.07f], 0.015863f),
            Strike("right_finger_2.3", 24, [1.233334f, 0.378214f, 0.07f], [1.333333f, 0.51984f, 0.05f], 0.008802f),
            Strike("right_membrane_2_0.0", 25, [0.709167f, -0.00251975f, 0.12f], [0.98333335f, 0.024146628f, 0.12f], 0.089561f),
            Strike("right_membrane_2_1.0", 26, [0.794167f, 0.13910675f, 0.1f], [1.0833334f, 0.16577321f, 0.1f], 0.089561f),
            Strike("right_membrane_2_2.0", 27, [0.879167f, 0.28073326f, 0.08f], [1.1833333f, 0.3073998f, 0.08f], 0.089561f),
            Strike("right_membrane_2_3.0", 28, [0.964167f, 0.42235976f, 0.06f], [1.2833333f, 0.44902638f, 0.06f], 0.089561f),
            Strike("right_finger_3.0", 29, [1.2f, -0.02f, 0.13f], [1.314999f, 0.067499f, 0.11f], 0.026127f),
            Strike("right_finger_3.1", 29, [1.314999f, 0.067499f, 0.11f], [1.429999f, 0.155f, 0.09f], 0.019411f),
            Strike("right_finger_3.2", 29, [1.429999f, 0.155f, 0.09f], [1.545001f, 0.242501f, 0.07f], 0.015863f),
            Strike("right_finger_3.3", 29, [1.545001f, 0.242501f, 0.07f], [1.66f, 0.33f, 0.05f], 0.008802f),
            Strike("right_membrane_3_0.0", 30, [0.983333f, 0.024146374f, 0.12f], [1.2575f, 0.02375f, 0.12f], 0.089561f),
            Strike("right_membrane_3_1.0", 31, [1.083333f, 0.16577312f, 0.1f], [1.3725f, 0.11125f, 0.1f], 0.089561f),
            Strike("right_membrane_3_2.0", 32, [1.183333f, 0.30739987f, 0.08f], [1.4875f, 0.19875f, 0.08f], 0.089561f),
            Strike("right_membrane_3_3.0", 33, [1.283333f, 0.4490266f, 0.06f], [1.6025f, 0.28625f, 0.06f], 0.089561f)
        ],
        Controls = [
            new() {
                Id = "wing.left",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.66f, -0.214716f, -0.06099f],
                Maximum = [0.02474f, 0.51984f, 0.213579f]
            },
            new() {
                Id = "wing.right",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.02474f, -0.214716f, -0.06099f],
                Maximum = [1.66f, 0.51984f, 0.213579f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription WingFupeng() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeOrganForms",
                Parameters = [new() { Id = "membrane", Values = [0] }, new() { Id = "feathers", Values = [18] }]
            },
            Connections = [
                new() {
                    Id = "left_arm/left_feather_0",
                    Parent = "left_arm",
                    Child = "left_feather_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_1",
                    Parent = "left_arm",
                    Child = "left_feather_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_2",
                    Parent = "left_arm",
                    Child = "left_feather_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_3",
                    Parent = "left_arm",
                    Child = "left_feather_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_4",
                    Parent = "left_arm",
                    Child = "left_feather_4",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_5",
                    Parent = "left_arm",
                    Child = "left_feather_5",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_6",
                    Parent = "left_arm",
                    Child = "left_feather_6",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_7",
                    Parent = "left_arm",
                    Child = "left_feather_7",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/left_feather_8",
                    Parent = "left_arm",
                    Child = "left_feather_8",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_arm",
                    Parent = "left_arm",
                    Child = "right_arm",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_0",
                    Parent = "left_arm",
                    Child = "right_feather_0",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_1",
                    Parent = "left_arm",
                    Child = "right_feather_1",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_2",
                    Parent = "left_arm",
                    Child = "right_feather_2",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_3",
                    Parent = "left_arm",
                    Child = "right_feather_3",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_4",
                    Parent = "left_arm",
                    Child = "right_feather_4",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_5",
                    Parent = "left_arm",
                    Child = "right_feather_5",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_6",
                    Parent = "left_arm",
                    Child = "right_feather_6",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_7",
                    Parent = "left_arm",
                    Child = "right_feather_7",
                    Position = [0, 0, 0],
                    Detachable = false
                },
                new() {
                    Id = "left_arm/right_feather_8",
                    Parent = "left_arm",
                    Child = "right_feather_8",
                    Position = [0, 0, 0],
                    Detachable = false
                }
            ],
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "wing_fupeng",
        Forward = [0, -1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_arm",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_0",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_1",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_2",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_3",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_4",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_5",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_6",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_7",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "left_feather_8",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.left",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_arm",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_0",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_1",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_2",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_3",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_4",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_5",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_6",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_7",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.wing_fupeng", "organ.contact"],
                Id = "right_feather_8",
                Surface = "feather",
                Pivot = [0, 0, 0],
                Control = "wing.right",
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("left_arm.0", 0, [0, 0, 0], [-0.173195f, -0.015121f, 0.070509f], 0.078377f),
            Strike("left_arm.1", 0, [-0.173195f, -0.015121f, 0.070509f], [-0.34905f, -0.039798f, 0.129771f], 0.067844f),
            Strike("left_arm.2", 0, [-0.34905f, -0.039798f, 0.129771f], [-0.522256f, -0.103078f, 0.162929f], 0.060518f),
            Strike("left_arm.3", 0, [-0.522256f, -0.103078f, 0.162929f], [-0.696787f, -0.169134f, 0.179589f], 0.051115f),
            Strike("left_arm.4", 0, [-0.696787f, -0.169134f, 0.179589f], [-0.88075f, -0.161997f, 0.172431f], 0.049204f),
            Strike("left_arm.5", 0, [-0.88075f, -0.161997f, 0.172431f], [-1.043006f, -0.075314f, 0.137849f], 0.031288f),
            Strike("left_arm.6", 0, [-1.043006f, -0.075314f, 0.137849f], [-1.2f, 0.02f, 0.1f], 0.017729f),
            Strike("left_feather_0.0", 1, [-0.4f, -0.1f, 0.13f], [-0.431444f, -0.026176f, 0.129832f], 0.084044f),
            Strike("left_feather_0.1", 1, [-0.431444f, -0.026176f, 0.129832f], [-0.461448f, 0.048268f, 0.129943f], 0.102088f),
            Strike("left_feather_0.2", 1, [-0.461448f, 0.048268f, 0.129943f], [-0.497653f, 0.119668f, 0.128825f], 0.105919f),
            Strike("left_feather_0.3", 1, [-0.497653f, 0.119668f, 0.128825f], [-0.549787f, 0.177557f, 0.124159f], 0.103604f),
            Strike("left_feather_0.4", 1, [-0.549787f, 0.177557f, 0.124159f], [-0.614277f, 0.215395f, 0.116091f], 0.088533f),
            Strike("left_feather_0.5", 1, [-0.614277f, 0.215395f, 0.116091f], [-0.68f, 0.25f, 0.1076f], 0.057175f),
            Strike("left_feather_1.0", 2, [-0.5f, -0.09f, 0.13f], [-0.537379f, -0.005359f, 0.129691f], 0.084044f),
            Strike("left_feather_1.1", 2, [-0.537379f, -0.005359f, 0.129691f], [-0.574694f, 0.079313f, 0.129396f], 0.102088f),
            Strike("left_feather_1.2", 2, [-0.574694f, 0.079313f, 0.129396f], [-0.619746f, 0.159626f, 0.127219f], 0.10625f),
            Strike("left_feather_1.3", 2, [-0.619746f, 0.159626f, 0.127219f], [-0.676739f, 0.229799f, 0.121852f], 0.103604f),
            Strike("left_feather_1.4", 2, [-0.676739f, 0.229799f, 0.121852f], [-0.739631f, 0.292718f, 0.114722f], 0.088533f),
            Strike("left_feather_1.5", 2, [-0.739631f, 0.292718f, 0.114722f], [-0.8025f, 0.355671f, 0.1076f], 0.057176f),
            Strike("left_feather_2.0", 3, [-0.6f, -0.08f, 0.13f], [-0.643177f, 0.015614f, 0.129551f], 0.084044f),
            Strike("left_feather_2.1", 3, [-0.643177f, 0.015614f, 0.129551f], [-0.687377f, 0.110722f, 0.128818f], 0.102088f),
            Strike("left_feather_2.2", 3, [-0.687377f, 0.110722f, 0.128818f], [-0.739547f, 0.200998f, 0.125785f], 0.106306f),
            Strike("left_feather_2.3", 3, [-0.739547f, 0.200998f, 0.125785f], [-0.799525f, 0.284826f, 0.120332f], 0.103604f),
            Strike("left_feather_2.4", 3, [-0.799525f, 0.284826f, 0.120332f], [-0.862479f, 0.365564f, 0.113893f], 0.088532f),
            Strike("left_feather_2.5", 3, [-0.862479f, 0.365564f, 0.113893f], [-0.925f, 0.446777f, 0.1076f], 0.057175f),
            Strike("left_feather_3.0", 4, [-0.7f, -0.07f, 0.13f], [-0.747297f, 0.033996f, 0.129442f], 0.084044f),
            Strike("left_feather_3.1", 4, [-0.747297f, 0.033996f, 0.129442f], [-0.796424f, 0.13706f, 0.128368f], 0.102088f),
            Strike("left_feather_3.2", 4, [-0.796424f, 0.13706f, 0.128368f], [-0.853767f, 0.235026f, 0.124881f], 0.106156f),
            Strike("left_feather_3.3", 4, [-0.853767f, 0.235026f, 0.124881f], [-0.917158f, 0.328128f, 0.119507f], 0.103605f),
            Strike("left_feather_3.4", 4, [-0.917158f, 0.328128f, 0.119507f], [-0.982597f, 0.419287f, 0.113465f], 0.088532f),
            Strike("left_feather_3.5", 4, [-0.982597f, 0.419287f, 0.113465f], [-1.0475f, 0.51097f, 0.1076f], 0.057176f),
            Strike("left_feather_4.0", 5, [-0.8f, -0.06f, 0.13f], [-0.848898f, 0.048418f, 0.129387f], 0.084044f),
            Strike("left_feather_4.1", 5, [-0.848898f, 0.048418f, 0.129387f], [-0.900515f, 0.155454f, 0.128142f], 0.102088f),
            Strike("left_feather_4.2", 5, [-0.900515f, 0.155454f, 0.128142f], [-0.962152f, 0.256268f, 0.12448f], 0.106056f),
            Strike("left_feather_4.3", 5, [-0.962152f, 0.256268f, 0.12448f], [-1.030268f, 0.351917f, 0.119163f], 0.103605f),
            Strike("left_feather_4.4", 5, [-1.030268f, 0.351917f, 0.119163f], [-1.100472f, 0.445639f, 0.113291f], 0.088532f),
            Strike("left_feather_4.5", 5, [-1.100472f, 0.445639f, 0.113291f], [-1.17f, 0.54f, 0.1076f], 0.057176f),
            Strike("left_feather_5.0", 6, [-0.9f, -0.05f, 0.13f], [-0.947829f, 0.058694f, 0.12939f], 0.084044f),
            Strike("left_feather_5.1", 6, [-0.947829f, 0.058694f, 0.12939f], [-0.999377f, 0.165537f, 0.128157f], 0.102088f),
            Strike("left_feather_5.2", 6, [-0.999377f, 0.165537f, 0.128157f], [-1.06483f, 0.263637f, 0.12449f], 0.106087f),
            Strike("left_feather_5.3", 6, [-1.06483f, 0.263637f, 0.12449f], [-1.139159f, 0.354294f, 0.119165f], 0.103605f),
            Strike("left_feather_5.4", 6, [-1.139159f, 0.354294f, 0.119165f], [-1.216277f, 0.442174f, 0.113294f], 0.088532f),
            Strike("left_feather_5.5", 6, [-1.216277f, 0.442174f, 0.113294f], [-1.2925f, 0.53097f, 0.1076f], 0.057176f),
            Strike("left_feather_6.0", 7, [-1, -0.04f, 0.13f], [-1.044672f, 0.065861f, 0.129439f], 0.084044f),
            Strike("left_feather_6.1", 7, [-1.044672f, 0.065861f, 0.129439f], [-1.093677f, 0.169636f, 0.128359f], 0.102088f),
            Strike("left_feather_6.2", 7, [-1.093677f, 0.169636f, 0.128359f], [-1.162267f, 0.260633f, 0.124805f], 0.106257f),
            Strike("left_feather_6.3", 7, [-1.162267f, 0.260633f, 0.124805f], [-1.244189f, 0.338853f, 0.119413f], 0.103604f),
            Strike("left_feather_6.4", 7, [-1.244189f, 0.338853f, 0.119413f], [-1.330136f, 0.412116f, 0.113425f], 0.088532f),
            Strike("left_feather_6.5", 7, [-1.330136f, 0.412116f, 0.113425f], [-1.415f, 0.486777f, 0.1076f], 0.057176f),
            Strike("left_feather_7.0", 8, [-1.1f, -0.03f, 0.13f], [-1.140743f, 0.072173f, 0.129502f], 0.084045f),
            Strike("left_feather_7.1", 8, [-1.140743f, 0.072173f, 0.129502f], [-1.185618f, 0.172445f, 0.128632f], 0.102088f),
            Strike("left_feather_7.2", 8, [-1.185618f, 0.172445f, 0.128632f], [-1.256789f, 0.254606f, 0.125241f], 0.106559f),
            Strike("left_feather_7.3", 8, [-1.256789f, 0.254606f, 0.125241f], [-1.347339f, 0.31374f, 0.119739f], 0.103605f),
            Strike("left_feather_7.4", 8, [-1.347339f, 0.31374f, 0.119739f], [-1.442928f, 0.363681f, 0.113603f], 0.088533f),
            Strike("left_feather_7.5", 8, [-1.442928f, 0.363681f, 0.113603f], [-1.5375f, 0.415671f, 0.1076f], 0.057176f),
            Strike("left_feather_8.0", 9, [-1.2f, -0.02f, 0.13f], [-1.237743f, 0.080563f, 0.12954f], 0.084044f),
            Strike("left_feather_8.1", 9, [-1.237743f, 0.080563f, 0.12954f], [-1.279107f, 0.179542f, 0.12882f], 0.102088f),
            Strike("left_feather_8.2", 9, [-1.279107f, 0.179542f, 0.12882f], [-1.354362f, 0.253149f, 0.125469f], 0.107031f),
            Strike("left_feather_8.3", 9, [-1.354362f, 0.253149f, 0.125469f], [-1.453907f, 0.287448f, 0.119827f], 0.103605f),
            Strike("left_feather_8.4", 9, [-1.453907f, 0.287448f, 0.119827f], [-1.557233f, 0.307309f, 0.113669f], 0.088533f),
            Strike("left_feather_8.5", 9, [-1.557233f, 0.307309f, 0.113669f], [-1.66f, 0.33f, 0.1076f], 0.057176f),
            Strike("right_arm.0", 10, [0, 0, 0], [0.173195f, -0.015121f, 0.070509f], 0.078377f),
            Strike("right_arm.1", 10, [0.173195f, -0.015121f, 0.070509f], [0.34905f, -0.039798f, 0.129771f], 0.067844f),
            Strike("right_arm.2", 10, [0.34905f, -0.039798f, 0.129771f], [0.522256f, -0.103078f, 0.162929f], 0.060518f),
            Strike("right_arm.3", 10, [0.522256f, -0.103078f, 0.162929f], [0.696787f, -0.169134f, 0.179589f], 0.051115f),
            Strike("right_arm.4", 10, [0.696787f, -0.169134f, 0.179589f], [0.88075f, -0.161997f, 0.172431f], 0.049204f),
            Strike("right_arm.5", 10, [0.88075f, -0.161997f, 0.172431f], [1.043006f, -0.075314f, 0.137849f], 0.031288f),
            Strike("right_arm.6", 10, [1.043006f, -0.075314f, 0.137849f], [1.2f, 0.02f, 0.1f], 0.017729f),
            Strike("right_feather_0.0", 11, [0.4f, -0.1f, 0.13f], [0.431444f, -0.026176f, 0.129832f], 0.084044f),
            Strike("right_feather_0.1", 11, [0.431444f, -0.026176f, 0.129832f], [0.461448f, 0.048268f, 0.129943f], 0.102088f),
            Strike("right_feather_0.2", 11, [0.461448f, 0.048268f, 0.129943f], [0.497653f, 0.119668f, 0.128825f], 0.105919f),
            Strike("right_feather_0.3", 11, [0.497653f, 0.119668f, 0.128825f], [0.549787f, 0.177557f, 0.124159f], 0.103604f),
            Strike("right_feather_0.4", 11, [0.549787f, 0.177557f, 0.124159f], [0.614277f, 0.215395f, 0.116091f], 0.088533f),
            Strike("right_feather_0.5", 11, [0.614277f, 0.215395f, 0.116091f], [0.68f, 0.25f, 0.1076f], 0.057175f),
            Strike("right_feather_1.0", 12, [0.5f, -0.09f, 0.13f], [0.537379f, -0.005359f, 0.129691f], 0.084044f),
            Strike("right_feather_1.1", 12, [0.537379f, -0.005359f, 0.129691f], [0.574694f, 0.079313f, 0.129396f], 0.102088f),
            Strike("right_feather_1.2", 12, [0.574694f, 0.079313f, 0.129396f], [0.619746f, 0.159626f, 0.127219f], 0.10625f),
            Strike("right_feather_1.3", 12, [0.619746f, 0.159626f, 0.127219f], [0.676739f, 0.229799f, 0.121852f], 0.103604f),
            Strike("right_feather_1.4", 12, [0.676739f, 0.229799f, 0.121852f], [0.739631f, 0.292718f, 0.114722f], 0.088533f),
            Strike("right_feather_1.5", 12, [0.739631f, 0.292718f, 0.114722f], [0.8025f, 0.355671f, 0.1076f], 0.057176f),
            Strike("right_feather_2.0", 13, [0.6f, -0.08f, 0.13f], [0.643177f, 0.015614f, 0.129551f], 0.084044f),
            Strike("right_feather_2.1", 13, [0.643177f, 0.015614f, 0.129551f], [0.687377f, 0.110722f, 0.128818f], 0.102088f),
            Strike("right_feather_2.2", 13, [0.687377f, 0.110722f, 0.128818f], [0.739547f, 0.200998f, 0.125785f], 0.106306f),
            Strike("right_feather_2.3", 13, [0.739547f, 0.200998f, 0.125785f], [0.799525f, 0.284826f, 0.120332f], 0.103604f),
            Strike("right_feather_2.4", 13, [0.799525f, 0.284826f, 0.120332f], [0.862479f, 0.365564f, 0.113893f], 0.088532f),
            Strike("right_feather_2.5", 13, [0.862479f, 0.365564f, 0.113893f], [0.925f, 0.446777f, 0.1076f], 0.057175f),
            Strike("right_feather_3.0", 14, [0.7f, -0.07f, 0.13f], [0.747297f, 0.033996f, 0.129442f], 0.084044f),
            Strike("right_feather_3.1", 14, [0.747297f, 0.033996f, 0.129442f], [0.796424f, 0.13706f, 0.128368f], 0.102088f),
            Strike("right_feather_3.2", 14, [0.796424f, 0.13706f, 0.128368f], [0.853767f, 0.235026f, 0.124881f], 0.106156f),
            Strike("right_feather_3.3", 14, [0.853767f, 0.235026f, 0.124881f], [0.917158f, 0.328128f, 0.119507f], 0.103605f),
            Strike("right_feather_3.4", 14, [0.917158f, 0.328128f, 0.119507f], [0.982597f, 0.419287f, 0.113465f], 0.088532f),
            Strike("right_feather_3.5", 14, [0.982597f, 0.419287f, 0.113465f], [1.0475f, 0.51097f, 0.1076f], 0.057176f),
            Strike("right_feather_4.0", 15, [0.8f, -0.06f, 0.13f], [0.848898f, 0.048418f, 0.129387f], 0.084044f),
            Strike("right_feather_4.1", 15, [0.848898f, 0.048418f, 0.129387f], [0.900515f, 0.155454f, 0.128142f], 0.102088f),
            Strike("right_feather_4.2", 15, [0.900515f, 0.155454f, 0.128142f], [0.962152f, 0.256268f, 0.12448f], 0.106056f),
            Strike("right_feather_4.3", 15, [0.962152f, 0.256268f, 0.12448f], [1.030268f, 0.351917f, 0.119163f], 0.103605f),
            Strike("right_feather_4.4", 15, [1.030268f, 0.351917f, 0.119163f], [1.100472f, 0.445639f, 0.113291f], 0.088532f),
            Strike("right_feather_4.5", 15, [1.100472f, 0.445639f, 0.113291f], [1.17f, 0.54f, 0.1076f], 0.057176f),
            Strike("right_feather_5.0", 16, [0.9f, -0.05f, 0.13f], [0.947829f, 0.058694f, 0.12939f], 0.084044f),
            Strike("right_feather_5.1", 16, [0.947829f, 0.058694f, 0.12939f], [0.999377f, 0.165537f, 0.128157f], 0.102088f),
            Strike("right_feather_5.2", 16, [0.999377f, 0.165537f, 0.128157f], [1.06483f, 0.263637f, 0.12449f], 0.106087f),
            Strike("right_feather_5.3", 16, [1.06483f, 0.263637f, 0.12449f], [1.139159f, 0.354294f, 0.119165f], 0.103605f),
            Strike("right_feather_5.4", 16, [1.139159f, 0.354294f, 0.119165f], [1.216277f, 0.442174f, 0.113294f], 0.088532f),
            Strike("right_feather_5.5", 16, [1.216277f, 0.442174f, 0.113294f], [1.2925f, 0.53097f, 0.1076f], 0.057176f),
            Strike("right_feather_6.0", 17, [1, -0.04f, 0.13f], [1.044672f, 0.065861f, 0.129439f], 0.084044f),
            Strike("right_feather_6.1", 17, [1.044672f, 0.065861f, 0.129439f], [1.093677f, 0.169636f, 0.128359f], 0.102088f),
            Strike("right_feather_6.2", 17, [1.093677f, 0.169636f, 0.128359f], [1.162267f, 0.260633f, 0.124805f], 0.106257f),
            Strike("right_feather_6.3", 17, [1.162267f, 0.260633f, 0.124805f], [1.244189f, 0.338853f, 0.119413f], 0.103604f),
            Strike("right_feather_6.4", 17, [1.244189f, 0.338853f, 0.119413f], [1.330136f, 0.412116f, 0.113425f], 0.088532f),
            Strike("right_feather_6.5", 17, [1.330136f, 0.412116f, 0.113425f], [1.415f, 0.486777f, 0.1076f], 0.057176f),
            Strike("right_feather_7.0", 18, [1.1f, -0.03f, 0.13f], [1.140743f, 0.072173f, 0.129502f], 0.084045f),
            Strike("right_feather_7.1", 18, [1.140743f, 0.072173f, 0.129502f], [1.185618f, 0.172445f, 0.128632f], 0.102088f),
            Strike("right_feather_7.2", 18, [1.185618f, 0.172445f, 0.128632f], [1.256789f, 0.254606f, 0.125241f], 0.106559f),
            Strike("right_feather_7.3", 18, [1.256789f, 0.254606f, 0.125241f], [1.347339f, 0.31374f, 0.119739f], 0.103605f),
            Strike("right_feather_7.4", 18, [1.347339f, 0.31374f, 0.119739f], [1.442928f, 0.363681f, 0.113603f], 0.088533f),
            Strike("right_feather_7.5", 18, [1.442928f, 0.363681f, 0.113603f], [1.5375f, 0.415671f, 0.1076f], 0.057176f),
            Strike("right_feather_8.0", 19, [1.2f, -0.02f, 0.13f], [1.237743f, 0.080563f, 0.12954f], 0.084044f),
            Strike("right_feather_8.1", 19, [1.237743f, 0.080563f, 0.12954f], [1.279107f, 0.179542f, 0.12882f], 0.102088f),
            Strike("right_feather_8.2", 19, [1.279107f, 0.179542f, 0.12882f], [1.354362f, 0.253149f, 0.125469f], 0.107031f),
            Strike("right_feather_8.3", 19, [1.354362f, 0.253149f, 0.125469f], [1.453907f, 0.287448f, 0.119827f], 0.103605f),
            Strike("right_feather_8.4", 19, [1.453907f, 0.287448f, 0.119827f], [1.557233f, 0.307309f, 0.113669f], 0.088533f),
            Strike("right_feather_8.5", 19, [1.557233f, 0.307309f, 0.113669f], [1.66f, 0.33f, 0.1076f], 0.057176f)
        ],
        Controls = [
            new() {
                Id = "wing.left",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.66f, -0.214716f, -0.06099f],
                Maximum = [0.02474f, 0.54f, 0.213579f]
            },
            new() {
                Id = "wing.right",
                Parent = null,
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.02474f, -0.214716f, -0.06099f],
                Maximum = [1.66f, 0.54f, 0.213579f]
            }
        ],
        Motions = [],
    };
}
