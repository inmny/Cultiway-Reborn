namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription Branch() => new() {
        Structure = new() {
            Kind = "branch",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "branch",
                Parameters = [
                    new() {
                        Id = "paths",
                        Values = [0, 0, 0, 0.03f, -0.02f, 0.55f, -0.08f, 0.03f, 1.1f, 0.06f, 0.02f, 1.75f, -0.035f, 0.01f, 0.65f, -0.26f, 0.04f, 0.93f, -0.5f, -0.04f, 1.23f, -0.63f, 0.02f, 1.46f, -0.04f, 0.025f, 1.05f, 0.22f, 0.07f, 1.27f, 0.42f, 0.12f, 1.55f, 0.48f, 0.14f, 1.72f]
                    },
                    new() { Id = "rows", Values = [28] },
                    new() { Id = "sides", Values = [10] },
                    new() { Id = "radii", Values = [0.095f, 0.045f] }
                ]
            },
            Connections = [
                new() {
                    Id = "trunk/branch_1",
                    Parent = "trunk",
                    Child = "branch_1",
                    Position = [-0.035f, 0.01f, 0.65f],
                    Detachable = true
                },
                new() {
                    Id = "trunk/branch_2",
                    Parent = "trunk",
                    Child = "branch_2",
                    Position = [-0.04f, 0.025f, 1.05f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "branch",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["branch.trunk"], Id = "trunk", Surface = "wood", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["branch.lateral"],
                Id = "branch_1",
                Surface = "wood",
                Pivot = [-0.035f, 0.01f, 0.65f],
                UseMatterSurface = true
            },
            new() {
                Roles = ["branch.lateral"],
                Id = "branch_2",
                Surface = "wood",
                Pivot = [-0.04f, 0.025f, 1.05f],
                UseMatterSurface = true
            }
        ],
        Anchors = [
            Socket("tip_0", 0, [0.06f, 0.02f, 1.75f], [0.21058795f, -0.015052752f, 0.977459f]),
            Socket("tip_1", 1, [-0.63f, 0.02f, 1.46f], [-0.4798091f, 0.22152999f, 0.848945f]),
            Socket("tip_2", 2, [0.48f, 0.14f, 1.72f], [0.3307459f, 0.11025698f, 0.93725693f])
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("body_0", 0, [0, 0, 0], [0.06f, 0.02f, 1.75f], 0.1f),
            Strike("body_1", 1, [-0.035f, 0.01f, 0.65f], [-0.63f, 0.02f, 1.46f], 0.055f),
            Strike("body_2", 2, [-0.04f, 0.025f, 1.05f], [0.48f, 0.14f, 1.72f], 0.055f)
        ],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Hand() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "hand",
                Parameters = [
                    new() { Id = "fingers", Values = [5] },
                    new() { Id = "palmDepth", Values = [0.025f] },
                    new() {
                        Id = "joints",
                        Values = [-0.031f, 0.041f, 0, -0.031f, 0.0773f, 0, -0.01f, 0.041f, 0, -0.01f, 0.08555f, 0, 0.011f, 0.041f, 0, 0.011f, 0.0817f, 0, 0.032f, 0.041f, 0, 0.032f, 0.07125f, 0, -0.052f, -0.005f, 0, -0.052f, 0.0225f, 0]
                    }
                ]
            },
            Connections = [
                new() {
                    Id = "palm/finger_0_0",
                    Parent = "palm",
                    Child = "finger_0_0",
                    Position = [-0.031f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_0_0/finger_0_1",
                    Parent = "finger_0_0",
                    Child = "finger_0_1",
                    Position = [-0.031f, 0.0773f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_1_0",
                    Parent = "palm",
                    Child = "finger_1_0",
                    Position = [-0.01f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_1_0/finger_1_1",
                    Parent = "finger_1_0",
                    Child = "finger_1_1",
                    Position = [-0.01f, 0.08555f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_2_0",
                    Parent = "palm",
                    Child = "finger_2_0",
                    Position = [0.011f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_2_0/finger_2_1",
                    Parent = "finger_2_0",
                    Child = "finger_2_1",
                    Position = [0.011f, 0.0817f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_3_0",
                    Parent = "palm",
                    Child = "finger_3_0",
                    Position = [0.032f, 0.041f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_3_0/finger_3_1",
                    Parent = "finger_3_0",
                    Child = "finger_3_1",
                    Position = [0.032f, 0.07125f, 0],
                    Detachable = true
                },
                new() {
                    Id = "palm/finger_4_0",
                    Parent = "palm",
                    Child = "finger_4_0",
                    Position = [-0.052f, -0.005f, 0],
                    Detachable = true
                },
                new() {
                    Id = "finger_4_0/finger_4_1",
                    Parent = "finger_4_0",
                    Child = "finger_4_1",
                    Position = [-0.052f, 0.0225f, 0],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "hand",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["body.palm"], Id = "palm", Surface = "skin", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["body.finger"],
                Id = "finger_0_0",
                Surface = "skin",
                Pivot = [-0.031f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_0_1",
                Surface = "skin",
                Pivot = [-0.031f, 0.0773f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_1_0",
                Surface = "skin",
                Pivot = [-0.01f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_1_1",
                Surface = "skin",
                Pivot = [-0.01f, 0.08555f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_2_0",
                Surface = "skin",
                Pivot = [0.011f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_2_1",
                Surface = "skin",
                Pivot = [0.011f, 0.0817f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_3_0",
                Surface = "skin",
                Pivot = [0.032f, 0.041f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_3_1",
                Surface = "skin",
                Pivot = [0.032f, 0.07125f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_4_0",
                Surface = "skin",
                Pivot = [-0.052f, -0.005f, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["body.finger"],
                Id = "finger_4_1",
                Surface = "skin",
                Pivot = [-0.052f, 0.0225f, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [
            Socket("finger_0", 2, [-0.031f, 0.107f, 0], [0, 1, 0]),
            Socket("finger_1", 4, [-0.01f, 0.122f, 0], [0, 1, 0]),
            Socket("finger_2", 6, [0.011f, 0.115f, 0], [0, 1, 0]),
            Socket("finger_3", 8, [0.032f, 0.096f, 0], [0, 1, 0]),
            Socket("finger_4", 10, [-0.052f, 0.045f, 0], [0, 1, 0]),
            Socket("wrist", 0, [0, -0.04f, 0], [0, 1, 0]),
            Socket("grip", 0, [0, 0.02f, -0.025f], [1, 0, 0])
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("palm", 0, [0, -0.015f, 0.01f], [0, 0.067f, 0.01f], 0.042f)],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription Limb() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "limb",
                Parameters = [new() { Id = "length", Values = [1] }, new() { Id = "sides", Values = [16] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "limb",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [new() { Roles = ["body.limb"], Id = "segment", Surface = "skin", Pivot = [0, 0, 0], UseMatterSurface = true }],
        Anchors = [Socket("start", 0, [0, 0, 0], [0, 0, 1]), Socket("end", 0, [0, 0, 1], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
