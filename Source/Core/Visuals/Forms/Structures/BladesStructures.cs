namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FireBlade() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.44f] },
                    new() { Id = "tongues", Values = [5] },
                    new() { Id = "depth", Values = [0.28f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "fire_blade",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "front",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tongue_0",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tongue_1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tongue_2",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tongue_3",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tongue_4",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-1.548f, 0, 0.0298f], [-1.3545f, 0, 0.109534375f], 0.03691919f, "root", "root"),
            Strike("edge_1", 0, [-1.3545f, 0, 0.109534375f], [-1.161f, 0, 0.1786375f], 0.05594522f, "root", "root"),
            Strike("edge_2", 0, [-1.161f, 0, 0.1786375f], [-0.9675f, 0, 0.23710938f], 0.06942868f, "root", "root"),
            Strike("edge_3", 0, [-0.9675f, 0, 0.23710938f], [-0.774f, 0, 0.28495f], 0.079593726f, "root", "root"),
            Strike("edge_4", 0, [-0.774f, 0, 0.28495f], [-0.5805f, 0, 0.32215938f], 0.08730486f, "root", "root"),
            Strike("edge_5", 0, [-0.5805f, 0, 0.32215938f], [-0.387f, 0, 0.3487375f], 0.09300104f, "root", "root"),
            Strike("edge_6", 0, [-0.387f, 0, 0.3487375f], [-0.1935f, 0, 0.36468437f], 0.096930996f, "root", "root"),
            Strike("edge_7", 0, [-0.1935f, 0, 0.36468437f], [0, 0, 0.37f], 0.09923869f, "root", "root"),
            Strike("edge_8", 0, [0, 0, 0.37f], [0.1935f, 0, 0.36468437f], 0.09923869f, "root", "root"),
            Strike("edge_9", 0, [0.1935f, 0, 0.36468437f], [0.387f, 0, 0.3487375f], 0.096930996f, "root", "root"),
            Strike("edge_10", 0, [0.387f, 0, 0.3487375f], [0.5805f, 0, 0.32215938f], 0.09300104f, "root", "root"),
            Strike("edge_11", 0, [0.5805f, 0, 0.32215938f], [0.774f, 0, 0.28495f], 0.08730486f, "root", "root"),
            Strike("edge_12", 0, [0.774f, 0, 0.28495f], [0.9675f, 0, 0.23710938f], 0.079593726f, "root", "root"),
            Strike("edge_13", 0, [0.9675f, 0, 0.23710938f], [1.161f, 0, 0.1786375f], 0.06942868f, "root", "root"),
            Strike("edge_14", 0, [1.161f, 0, 0.1786375f], [1.3545f, 0, 0.109534375f], 0.05594522f, "root", "root"),
            Strike("edge_15", 0, [1.3545f, 0, 0.109534375f], [1.548f, 0, 0.0298f], 0.03691919f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.72f, -0.16f, -0.95f],
                Maximum = [1.72f, 0.1536f, 0.65f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.013333f, -0.005f], [-0.005f, 0, 0, 0.999988f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.026667f, -0.01f], [-0.01f, 0, 0, 0.99995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.04f, -0.015f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.053333f, -0.02f], [-0.019999f, 0, 0, 0.9998f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.066667f, -0.025f], [-0.024997f, 0, 0, 0.999688f]),
                    Key(0.125f, 1, 0.5f, [0, 0.08f, -0.03f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.093333f, -0.035f], [-0.034993f, 0, 0, 0.999388f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.106667f, -0.04f], [-0.039989f, 0, 0, 0.9992f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.12f, -0.045f], [-0.044985f, 0, 0, 0.998988f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.133333f, -0.05f], [-0.049979f, 0, 0, 0.99875f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.146667f, -0.055f], [-0.054972f, 0, 0, 0.998488f]),
                    Key(0.25f, 1, 1, [0, 0.16f, -0.06f], [-0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FireBladeBright() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [new() { Id = "span", Values = [3.04f] }, new() { Id = "ridgeDepth", Values = [0.38f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "fire_blade_bright",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "ridge",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "lip",
                Surface = "solar_kernel",
                Pivot = [0, 0, 0],
                Control = "root"
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 1, [-1.368f, 0, -0.1346f], [-1.197f, 0, -0.009303125f], 0.029535351f, "root", "root"),
            Strike("edge_1", 1, [-1.197f, 0, -0.009303125f], [-1.026f, 0, 0.0992875f], 0.044756178f, "root", "root"),
            Strike("edge_2", 1, [-1.026f, 0, 0.0992875f], [-0.855f, 0, 0.19117187f], 0.055542942f, "root", "root"),
            Strike("edge_3", 1, [-0.855f, 0, 0.19117187f], [-0.684f, 0, 0.26635f], 0.06367499f, "root", "root"),
            Strike("edge_4", 1, [-0.684f, 0, 0.26635f], [-0.513f, 0, 0.3248219f], 0.06984389f, "root", "root"),
            Strike("edge_5", 1, [-0.513f, 0, 0.3248219f], [-0.342f, 0, 0.3665875f], 0.074400835f, "root", "root"),
            Strike("edge_6", 1, [-0.342f, 0, 0.3665875f], [-0.171f, 0, 0.39164686f], 0.07754479f, "root", "root"),
            Strike("edge_7", 1, [-0.171f, 0, 0.39164686f], [0, 0, 0.4f], 0.07939095f, "root", "root"),
            Strike("edge_8", 1, [0, 0, 0.4f], [0.171f, 0, 0.39164686f], 0.07939095f, "root", "root"),
            Strike("edge_9", 1, [0.171f, 0, 0.39164686f], [0.342f, 0, 0.3665875f], 0.07754479f, "root", "root"),
            Strike("edge_10", 1, [0.342f, 0, 0.3665875f], [0.513f, 0, 0.3248219f], 0.074400835f, "root", "root"),
            Strike("edge_11", 1, [0.513f, 0, 0.3248219f], [0.684f, 0, 0.26635f], 0.06984389f, "root", "root"),
            Strike("edge_12", 1, [0.684f, 0, 0.26635f], [0.855f, 0, 0.19117187f], 0.06367499f, "root", "root"),
            Strike("edge_13", 1, [0.855f, 0, 0.19117187f], [1.026f, 0, 0.0992875f], 0.055542942f, "root", "root"),
            Strike("edge_14", 1, [1.026f, 0, 0.0992875f], [1.197f, 0, -0.009303125f], 0.044756178f, "root", "root"),
            Strike("edge_15", 1, [1.197f, 0, -0.009303125f], [1.368f, 0, -0.1346f], 0.029535351f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.52f, -0.215f, -0.498497f],
                Maximum = [1.52f, 0.1574f, 0.55f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FireBladeFork() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.48f] },
                    new() { Id = "gap", Values = [0.6f] },
                    new() { Id = "branches", Values = [2] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "fire_blade_fork",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "branch_-1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "branch_1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-0.372f, 0.152f, 0.8519f], [-0.5016f, 0.1376f, 0.875696f], 0.033227272f, "root", "root"),
            Strike("edge_1", 0, [-0.5016f, 0.1376f, 0.875696f], [-0.6312f, 0.1232f, 0.879404f], 0.058056973f, "root", "root"),
            Strike("edge_2", 0, [-0.6312f, 0.1232f, 0.879404f], [-0.7608f, 0.1088f, 0.863024f], 0.0731829f, "root", "root"),
            Strike("edge_3", 0, [-0.7608f, 0.1088f, 0.863024f], [-0.8904f, 0.0944f, 0.826556f], 0.08280829f, "root", "root"),
            Strike("edge_4", 0, [-0.8904f, 0.0944f, 0.826556f], [-1.02f, 0.08f, 0.77f], 0.08823889f, "root", "root"),
            Strike("edge_5", 0, [-1.02f, 0.08f, 0.77f], [-1.1496f, 0.0656f, 0.693356f], 0.08823889f, "root", "root"),
            Strike("edge_6", 0, [-1.1496f, 0.0656f, 0.693356f], [-1.2792f, 0.0512f, 0.596624f], 0.08280829f, "root", "root"),
            Strike("edge_7", 0, [-1.2792f, 0.0512f, 0.596624f], [-1.4088f, 0.0368f, 0.479804f], 0.0731829f, "root", "root"),
            Strike("edge_8", 0, [-1.4088f, 0.0368f, 0.479804f], [-1.5384f, 0.0224f, 0.342896f], 0.058056973f, "root", "root"),
            Strike("edge_9", 0, [-1.5384f, 0.0224f, 0.342896f], [-1.668f, 0.008f, 0.1859f], 0.033227272f, "root", "root"),
            Strike("edge_10", 1, [0.372f, 0.008f, 0.8519f], [0.5016f, 0.0224f, 0.875696f], 0.033227272f, "root", "root"),
            Strike("edge_11", 1, [0.5016f, 0.0224f, 0.875696f], [0.6312f, 0.0368f, 0.879404f], 0.058056973f, "root", "root"),
            Strike("edge_12", 1, [0.6312f, 0.0368f, 0.879404f], [0.7608f, 0.0512f, 0.863024f], 0.0731829f, "root", "root"),
            Strike("edge_13", 1, [0.7608f, 0.0512f, 0.863024f], [0.8904f, 0.0656f, 0.826556f], 0.08280829f, "root", "root"),
            Strike("edge_14", 1, [0.8904f, 0.0656f, 0.826556f], [1.02f, 0.08f, 0.77f], 0.08823889f, "root", "root"),
            Strike("edge_15", 1, [1.02f, 0.08f, 0.77f], [1.1496f, 0.0944f, 0.693356f], 0.08823889f, "root", "root"),
            Strike("edge_16", 1, [1.1496f, 0.0944f, 0.693356f], [1.2792f, 0.1088f, 0.596624f], 0.08280829f, "root", "root"),
            Strike("edge_17", 1, [1.2792f, 0.1088f, 0.596624f], [1.4088f, 0.1232f, 0.479804f], 0.0731829f, "root", "root"),
            Strike("edge_18", 1, [1.4088f, 0.1232f, 0.479804f], [1.5384f, 0.1376f, 0.342896f], 0.058056973f, "root", "root"),
            Strike("edge_19", 1, [1.5384f, 0.1376f, 0.342896f], [1.668f, 0.152f, 0.1859f], 0.033227272f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.74f, -0.095994f, 0.065708f],
                Maximum = [1.74f, 0.250277f, 1.148233f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.013333f, -0.005f], [-0.005f, 0, 0, 0.999988f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.026667f, -0.01f], [-0.01f, 0, 0, 0.99995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.04f, -0.015f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.053333f, -0.02f], [-0.019999f, 0, 0, 0.9998f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.066667f, -0.025f], [-0.024997f, 0, 0, 0.999688f]),
                    Key(0.125f, 1, 0.5f, [0, 0.08f, -0.03f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.093333f, -0.035f], [-0.034993f, 0, 0, 0.999388f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.106667f, -0.04f], [-0.039989f, 0, 0, 0.9992f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.12f, -0.045f], [-0.044985f, 0, 0, 0.998988f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.133333f, -0.05f], [-0.049979f, 0, 0, 0.99875f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.146667f, -0.055f], [-0.054972f, 0, 0, 0.998488f]),
                    Key(0.25f, 1, 1, [0, 0.16f, -0.06f], [-0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FireBladeHook() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [new() { Id = "span", Values = [3.4f] }, new() { Id = "arcDepth", Values = [1.1f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "fire_blade_hook",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "face",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "tip",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 1, [-1.53f, -0.063f, -0.44512f], [-1.33875f, -0.055125f, -0.16891633f], 0.03691919f, "root", "root"),
            Strike("edge_1", 1, [-1.33875f, -0.055125f, -0.16891633f], [-1.1475f, -0.04725f, 0.06269938f], 0.05594522f, "root", "root"),
            Strike("edge_2", 1, [-1.1475f, -0.04725f, 0.06269938f], [-0.95625f, -0.039375f, 0.25211915f], 0.06942868f, "root", "root"),
            Strike("edge_3", 1, [-0.95625f, -0.039375f, 0.25211915f], [-0.765f, -0.0315f, 0.401735f], 0.079593726f, "root", "root"),
            Strike("edge_4", 1, [-0.765f, -0.0315f, 0.401735f], [-0.57375f, -0.023625f, 0.51393896f], 0.08730486f, "root", "root"),
            Strike("edge_5", 1, [-0.57375f, -0.023625f, 0.51393896f], [-0.3825f, -0.01575f, 0.5911231f], 0.09300104f, "root", "root"),
            Strike("edge_6", 1, [-0.3825f, -0.01575f, 0.5911231f], [-0.19125f, -0.007875f, 0.6356794f], 0.096930996f, "root", "root"),
            Strike("edge_7", 1, [-0.19125f, -0.007875f, 0.6356794f], [0, 0, 0.65f], 0.09923869f, "root", "root"),
            Strike("edge_8", 1, [0, 0, 0.65f], [0.19125f, 0.007875f, 0.6364768f], 0.09923869f, "root", "root"),
            Strike("edge_9", 1, [0.19125f, 0.007875f, 0.6364768f], [0.3825f, 0.01575f, 0.5975019f], 0.096930996f, "root", "root"),
            Strike("edge_10", 1, [0.3825f, 0.01575f, 0.5975019f], [0.57375f, 0.023625f, 0.53546727f], 0.09300104f, "root", "root"),
            Strike("edge_11", 1, [0.57375f, 0.023625f, 0.53546727f], [0.765f, 0.0315f, 0.452765f], 0.08730486f, "root", "root"),
            Strike("edge_12", 1, [0.765f, 0.0315f, 0.452765f], [0.95625f, 0.039375f, 0.35178712f], 0.079593726f, "root", "root"),
            Strike("edge_13", 1, [0.95625f, 0.039375f, 0.35178712f], [1.1475f, 0.04725f, 0.23492563f], 0.06942868f, "root", "root"),
            Strike("edge_14", 1, [1.1475f, 0.04725f, 0.23492563f], [1.33875f, 0.055125f, 0.10457258f], 0.05594522f, "root", "root"),
            Strike("edge_15", 1, [1.33875f, 0.055125f, 0.10457258f], [1.53f, 0.063f, -0.03688f], 0.03691919f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.7f, -0.1641f, -0.906059f],
                Maximum = [1.7f, 0.157892f, 0.84f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription SwordQi() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.7f] },
                    new() { Id = "bevel", Values = [0.076f] },
                    new() { Id = "backDepth", Values = [0.78f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "sword_qi",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "edge",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "ridge",
                Surface = "bronze",
                Pivot = [0, 0, 0],
                Control = "root"
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "edge_0",
                Part = 0,
                A = [0, 0, 0],
                AControl = "root",
                Path = new() { Points = [[-1.665f, -0.075f], [0, 0.42f], [1.665f, -0.075f]], HalfWidth = 0.1f, HalfThickness = 0.05f }
            }
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.85f, -0.1819f, -0.502f],
                Maximum = [1.85f, 0.1819f, 0.462f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.013333f, -0.005f], [-0.005f, 0, 0, 0.999988f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.026667f, -0.01f], [-0.01f, 0, 0, 0.99995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.04f, -0.015f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.053333f, -0.02f], [-0.019999f, 0, 0, 0.9998f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.066667f, -0.025f], [-0.024997f, 0, 0, 0.999688f]),
                    Key(0.125f, 1, 0.5f, [0, 0.08f, -0.03f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.093333f, -0.035f], [-0.034993f, 0, 0, 0.999388f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.106667f, -0.04f], [-0.039989f, 0, 0, 0.9992f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.12f, -0.045f], [-0.044985f, 0, 0, 0.998988f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.133333f, -0.05f], [-0.049979f, 0, 0, 0.99875f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.146667f, -0.055f], [-0.054972f, 0, 0, 0.998488f]),
                    Key(0.25f, 1, 1, [0, 0.16f, -0.06f], [-0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription SwordQi1() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [2.5f] },
                    new() { Id = "bevel", Values = [0.071f] },
                    new() { Id = "backDepth", Values = [0.22f] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "sword_qi_1",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "edge",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "ridge",
                Surface = "gold",
                Pivot = [0, 0, 0],
                Control = "root"
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-1.125f, 0, -0.1922f], [-0.984375f, 0, -0.03870781f], 0.029535351f, "root", "root"),
            Strike("edge_1", 0, [-0.984375f, 0, -0.03870781f], [-0.84375f, 0, 0.09529375f], 0.044756178f, "root", "root"),
            Strike("edge_2", 0, [-0.84375f, 0, 0.09529375f], [-0.703125f, 0, 0.20980468f], 0.055542942f, "root", "root"),
            Strike("edge_3", 0, [-0.703125f, 0, 0.20980468f], [-0.5625f, 0, 0.304825f], 0.06367499f, "root", "root"),
            Strike("edge_4", 0, [-0.5625f, 0, 0.304825f], [-0.421875f, 0, 0.38035467f], 0.06984389f, "root", "root"),
            Strike("edge_5", 0, [-0.421875f, 0, 0.38035467f], [-0.28125f, 0, 0.43639374f], 0.074400835f, "root", "root"),
            Strike("edge_6", 0, [-0.28125f, 0, 0.43639374f], [-0.140625f, 0, 0.47294217f], 0.07754479f, "root", "root"),
            Strike("edge_7", 0, [-0.140625f, 0, 0.47294217f], [0, 0, 0.49f], 0.07939095f, "root", "root"),
            Strike("edge_8", 0, [0, 0, 0.49f], [0.140625f, 0, 0.4875672f], 0.07939095f, "root", "root"),
            Strike("edge_9", 0, [0.140625f, 0, 0.4875672f], [0.28125f, 0, 0.46564376f], 0.07754479f, "root", "root"),
            Strike("edge_10", 0, [0.28125f, 0, 0.46564376f], [0.421875f, 0, 0.42422968f], 0.074400835f, "root", "root"),
            Strike("edge_11", 0, [0.421875f, 0, 0.42422968f], [0.5625f, 0, 0.363325f], 0.06984389f, "root", "root"),
            Strike("edge_12", 0, [0.5625f, 0, 0.363325f], [0.703125f, 0, 0.2829297f], 0.06367499f, "root", "root"),
            Strike("edge_13", 0, [0.703125f, 0, 0.2829297f], [0.84375f, 0, 0.18304375f], 0.055542942f, "root", "root"),
            Strike("edge_14", 0, [0.84375f, 0, 0.18304375f], [0.984375f, 0, 0.063667186f], 0.044756178f, "root", "root"),
            Strike("edge_15", 0, [0.984375f, 0, 0.063667186f], [1.125f, 0, -0.0752f], 0.029535351f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.25f, -0.153f, -0.52692f],
                Maximum = [1.25f, 0.07828f, 0.585423f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription WindBlade() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.5f] },
                    new() { Id = "layers", Values = [3] },
                    new() { Id = "depth", Values = [0.29f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "wind_blade",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "front",
                Surface = "wind_pressure",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "flow_-1",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "flow_1",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-1.575f, 0, -0.0832f], [-1.378125f, 0, 0.0534875f], 0.03691919f, "root", "root"),
            Strike("edge_1", 0, [-1.378125f, 0, 0.0534875f], [-1.18125f, 0, 0.17195f], 0.05594522f, "root", "root"),
            Strike("edge_2", 0, [-1.18125f, 0, 0.17195f], [-0.984375f, 0, 0.2721875f], 0.06942868f, "root", "root"),
            Strike("edge_3", 0, [-0.984375f, 0, 0.2721875f], [-0.7875f, 0, 0.3542f], 0.079593726f, "root", "root"),
            Strike("edge_4", 0, [-0.7875f, 0, 0.3542f], [-0.590625f, 0, 0.4179875f], 0.08730486f, "root", "root"),
            Strike("edge_5", 0, [-0.590625f, 0, 0.4179875f], [-0.39375f, 0, 0.46355f], 0.09300104f, "root", "root"),
            Strike("edge_6", 0, [-0.39375f, 0, 0.46355f], [-0.196875f, 0, 0.4908875f], 0.096930996f, "root", "root"),
            Strike("edge_7", 0, [-0.196875f, 0, 0.4908875f], [0, 0, 0.5f], 0.09923869f, "root", "root"),
            Strike("edge_8", 0, [0, 0, 0.5f], [0.196875f, 0, 0.4908875f], 0.09923869f, "root", "root"),
            Strike("edge_9", 0, [0.196875f, 0, 0.4908875f], [0.39375f, 0, 0.46355f], 0.096930996f, "root", "root"),
            Strike("edge_10", 0, [0.39375f, 0, 0.46355f], [0.590625f, 0, 0.4179875f], 0.09300104f, "root", "root"),
            Strike("edge_11", 0, [0.590625f, 0, 0.4179875f], [0.7875f, 0, 0.3542f], 0.08730486f, "root", "root"),
            Strike("edge_12", 0, [0.7875f, 0, 0.3542f], [0.984375f, 0, 0.2721875f], 0.079593726f, "root", "root"),
            Strike("edge_13", 0, [0.984375f, 0, 0.2721875f], [1.18125f, 0, 0.17195f], 0.06942868f, "root", "root"),
            Strike("edge_14", 0, [1.18125f, 0, 0.17195f], [1.378125f, 0, 0.0534875f], 0.05594522f, "root", "root"),
            Strike("edge_15", 0, [1.378125f, 0, 0.0534875f], [1.575f, 0, -0.0832f], 0.03691919f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.75f, -0.22f, -0.552076f],
                Maximum = [1.75f, 0.2144f, 0.79f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.013333f, -0.005f], [-0.005f, 0, 0, 0.999988f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.026667f, -0.01f], [-0.01f, 0, 0, 0.99995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.04f, -0.015f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.053333f, -0.02f], [-0.019999f, 0, 0, 0.9998f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.066667f, -0.025f], [-0.024997f, 0, 0, 0.999688f]),
                    Key(0.125f, 1, 0.5f, [0, 0.08f, -0.03f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.093333f, -0.035f], [-0.034993f, 0, 0, 0.999388f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.106667f, -0.04f], [-0.039989f, 0, 0, 0.9992f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.12f, -0.045f], [-0.044985f, 0, 0, 0.998988f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.133333f, -0.05f], [-0.049979f, 0, 0, 0.99875f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.146667f, -0.055f], [-0.054972f, 0, 0, 0.998488f]),
                    Key(0.25f, 1, 1, [0, 0.16f, -0.06f], [-0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WindBlade1() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [2.72f] },
                    new() { Id = "layers", Values = [2] },
                    new() { Id = "depth", Values = [0.23f] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "wind_blade_1",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "crest",
                Surface = "wind_pressure",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "heel",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-1.224f, -0.072f, -0.27308f], [-1.071f, -0.063f, -0.09294676f], 0.044303026f, "root", "root"),
            Strike("edge_1", 0, [-1.071f, -0.063f, -0.09294676f], [-0.918f, -0.054f, 0.057070937f], 0.06713426f, "root", "root"),
            Strike("edge_2", 0, [-0.918f, -0.054f, 0.057070937f], [-0.765f, -0.045f, 0.17885254f], 0.08331441f, "root", "root"),
            Strike("edge_3", 0, [-0.765f, -0.045f, 0.17885254f], [-0.612f, -0.036f, 0.2742775f], 0.09551247f, "root", "root"),
            Strike("edge_4", 0, [-0.612f, -0.036f, 0.2742775f], [-0.459f, -0.027f, 0.34522527f], 0.10476583f, "root", "root"),
            Strike("edge_5", 0, [-0.459f, -0.027f, 0.34522527f], [-0.306f, -0.018f, 0.3935753f], 0.11160125f, "root", "root"),
            Strike("edge_6", 0, [-0.306f, -0.018f, 0.3935753f], [-0.153f, -0.009f, 0.42120707f], 0.1163172f, "root", "root"),
            Strike("edge_7", 0, [-0.153f, -0.009f, 0.42120707f], [0, 0, 0.43f], 0.11908643f, "root", "root"),
            Strike("edge_8", 0, [0, 0, 0.43f], [0.153f, 0.009f, 0.42183354f], 0.11908643f, "root", "root"),
            Strike("edge_9", 0, [0.153f, 0.009f, 0.42183354f], [0.306f, 0.018f, 0.3985872f], 0.1163172f, "root", "root"),
            Strike("edge_10", 0, [0.306f, 0.018f, 0.3985872f], [0.459f, 0.027f, 0.36214036f], 0.11160125f, "root", "root"),
            Strike("edge_11", 0, [0.459f, 0.027f, 0.36214036f], [0.612f, 0.036f, 0.3143725f], 0.10476583f, "root", "root"),
            Strike("edge_12", 0, [0.612f, 0.036f, 0.3143725f], [0.765f, 0.045f, 0.25716308f], 0.09551247f, "root", "root"),
            Strike("edge_13", 0, [0.765f, 0.045f, 0.25716308f], [0.918f, 0.054f, 0.19239156f], 0.08331441f, "root", "root"),
            Strike("edge_14", 0, [0.918f, 0.054f, 0.19239156f], [1.071f, 0.063f, 0.12193738f], 0.06713426f, "root", "root"),
            Strike("edge_15", 0, [1.071f, 0.063f, 0.12193738f], [1.224f, 0.072f, 0.04768f], 0.044303026f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.36f, -0.317163f, -0.654099f],
                Maximum = [1.36f, 0.178942f, 0.58f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription YinBlade() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.44f] },
                    new() { Id = "profile", Values = [0] },
                    new() { Id = "depth", Values = [0.3f] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "yin_blade",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "back",
                Surface = "yin_depth",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "edge",
                Surface = "yin_moon",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 1, [-1.648f, 0, -0.30626f], [-1.4545f, 0, -0.10992359f], 0.033227272f, "root", "root"),
            Strike("edge_1", 1, [-1.4545f, 0, -0.10992359f], [-1.261f, 0, 0.0535825f], 0.0503507f, "root", "root"),
            Strike("edge_2", 1, [-1.261f, 0, 0.0535825f], [-1.0675f, 0, 0.1863086f], 0.06248581f, "root", "root"),
            Strike("edge_3", 1, [-1.0675f, 0, 0.1863086f], [-0.874f, 0, 0.290305f], 0.07163435f, "root", "root"),
            Strike("edge_4", 1, [-0.874f, 0, 0.290305f], [-0.6805f, 0, 0.36762202f], 0.078574374f, "root", "root"),
            Strike("edge_5", 1, [-0.6805f, 0, 0.36762202f], [-0.487f, 0, 0.42031f], 0.08370093f, "root", "root"),
            Strike("edge_6", 1, [-0.487f, 0, 0.42031f], [-0.2935f, 0, 0.45041922f], 0.087237895f, "root", "root"),
            Strike("edge_7", 1, [-0.2935f, 0, 0.45041922f], [-0.1f, 0, 0.46f], 0.089314826f, "root", "root"),
            Strike("edge_8", 1, [-0.1f, 0, 0.46f], [0.0935f, 0, 0.45110264f], 0.089314826f, "root", "root"),
            Strike("edge_9", 1, [0.0935f, 0, 0.45110264f], [0.287f, 0, 0.4257775f], 0.087237895f, "root", "root"),
            Strike("edge_10", 1, [0.287f, 0, 0.4257775f], [0.4805f, 0, 0.38607484f], 0.08370093f, "root", "root"),
            Strike("edge_11", 1, [0.4805f, 0, 0.38607484f], [0.674f, 0, 0.334045f], 0.078574374f, "root", "root"),
            Strike("edge_12", 1, [0.674f, 0, 0.334045f], [0.8675f, 0, 0.2717383f], 0.07163435f, "root", "root"),
            Strike("edge_13", 1, [0.8675f, 0, 0.2717383f], [1.061f, 0, 0.201205f], 0.06248581f, "root", "root"),
            Strike("edge_14", 1, [1.061f, 0, 0.201205f], [1.2545f, 0, 0.12449547f], 0.0503507f, "root", "root"),
            Strike("edge_15", 1, [1.2545f, 0, 0.12449547f], [1.448f, 0, 0.04366f], 0.033227272f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.82f, -0.18f, -0.745346f],
                Maximum = [1.62f, 0.1728f, 0.6f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription YinBlade0() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBladeForms",
                Parameters = [
                    new() { Id = "span", Values = [3.44f] },
                    new() { Id = "profile", Values = [0] },
                    new() { Id = "depth", Values = [0.59f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "yin_blade_0",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "hooked_body",
                Surface = "yin_wrap",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "bevel",
                Surface = "yin_moon",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 1, [-1.648f, 0, -0.30626f], [-1.4545f, 0, -0.10992359f], 0.033227272f, "root", "root"),
            Strike("edge_1", 1, [-1.4545f, 0, -0.10992359f], [-1.261f, 0, 0.0535825f], 0.0503507f, "root", "root"),
            Strike("edge_2", 1, [-1.261f, 0, 0.0535825f], [-1.0675f, 0, 0.1863086f], 0.06248581f, "root", "root"),
            Strike("edge_3", 1, [-1.0675f, 0, 0.1863086f], [-0.874f, 0, 0.290305f], 0.07163435f, "root", "root"),
            Strike("edge_4", 1, [-0.874f, 0, 0.290305f], [-0.6805f, 0, 0.36762202f], 0.078574374f, "root", "root"),
            Strike("edge_5", 1, [-0.6805f, 0, 0.36762202f], [-0.487f, 0, 0.42031f], 0.08370093f, "root", "root"),
            Strike("edge_6", 1, [-0.487f, 0, 0.42031f], [-0.2935f, 0, 0.45041922f], 0.087237895f, "root", "root"),
            Strike("edge_7", 1, [-0.2935f, 0, 0.45041922f], [-0.1f, 0, 0.46f], 0.089314826f, "root", "root"),
            Strike("edge_8", 1, [-0.1f, 0, 0.46f], [0.0935f, 0, 0.45110264f], 0.089314826f, "root", "root"),
            Strike("edge_9", 1, [0.0935f, 0, 0.45110264f], [0.287f, 0, 0.4257775f], 0.087237895f, "root", "root"),
            Strike("edge_10", 1, [0.287f, 0, 0.4257775f], [0.4805f, 0, 0.38607484f], 0.08370093f, "root", "root"),
            Strike("edge_11", 1, [0.4805f, 0, 0.38607484f], [0.674f, 0, 0.334045f], 0.078574374f, "root", "root"),
            Strike("edge_12", 1, [0.674f, 0, 0.334045f], [0.8675f, 0, 0.2717383f], 0.07163435f, "root", "root"),
            Strike("edge_13", 1, [0.8675f, 0, 0.2717383f], [1.061f, 0, 0.201205f], 0.06248581f, "root", "root"),
            Strike("edge_14", 1, [1.061f, 0, 0.201205f], [1.2545f, 0, 0.12449547f], 0.0503507f, "root", "root"),
            Strike("edge_15", 1, [1.2545f, 0, 0.12449547f], [1.448f, 0, 0.04366f], 0.033227272f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.82f, -0.2f, -0.533f],
                Maximum = [1.62f, 0.2f, 0.544205f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.013333f, -0.005f], [-0.005f, 0, 0, 0.999988f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.026667f, -0.01f], [-0.01f, 0, 0, 0.99995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.04f, -0.015f], [-0.014999f, 0, 0, 0.999888f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.053333f, -0.02f], [-0.019999f, 0, 0, 0.9998f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.066667f, -0.025f], [-0.024997f, 0, 0, 0.999688f]),
                    Key(0.125f, 1, 0.5f, [0, 0.08f, -0.03f], [-0.029996f, 0, 0, 0.99955f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.093333f, -0.035f], [-0.034993f, 0, 0, 0.999388f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.106667f, -0.04f], [-0.039989f, 0, 0, 0.9992f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.12f, -0.045f], [-0.044985f, 0, 0, 0.998988f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.133333f, -0.05f], [-0.049979f, 0, 0, 0.99875f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.146667f, -0.055f], [-0.054972f, 0, 0, 0.998488f]),
                    Key(0.25f, 1, 1, [0, 0.16f, -0.06f], [-0.059964f, 0, 0, 0.998201f])
                ],
                Markers = []
            }
        ],
    };
}
