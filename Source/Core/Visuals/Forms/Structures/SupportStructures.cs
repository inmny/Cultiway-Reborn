namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription BattleKnot() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBattle",
                Parameters = [new() { Id = "radius", Values = [0.335f] }, new() { Id = "loops", Values = [2] }]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "battle_knot",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.carrier"],
                Id = "loop_0",
                Surface = "battle_copper",
                Pivot = [0, 0, 0],
                Control = "knot"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "loop_1",
                Surface = "battle_copper",
                Pivot = [0, 0, 0],
                Control = "knot"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "heart",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "knot"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("heart", 2, [0, 0, 0], [0, 0, 0], 0.15f, "knot", "knot")],
        Controls = [
            new() {
                Id = "knot",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.335f, -0.335f, -0.278593f],
                Maximum = [0.335f, 0.335f, 0.278593f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 0.8f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.025f, 1, 0, [0, 0, 0.003512f], [0, 0, 0.017557f, 0.999846f]),
                    Key(0.05f, 1, 0, [0, 0, 0.006888f], [0, 0, 0.034435f, 0.999407f]),
                    Key(0.075f, 1, 0, [0, 0, 0.01f], [0, 0, 0.04998f, 0.99875f]),
                    Key(0.1f, 1, 0, [0, 0, 0.012728f], [0, 0, 0.063597f, 0.997976f]),
                    Key(0.125f, 1, 0, [0, 0, 0.014966f], [0, 0, 0.074762f, 0.997201f]),
                    Key(0.15f, 1, 0, [0, 0, 0.01663f], [0, 0, 0.083053f, 0.996545f]),
                    Key(0.175f, 1, 0, [0, 0, 0.017654f], [0, 0, 0.088156f, 0.996107f]),
                    Key(0.2f, 1, 0, [0, 0, 0.018f], [0, 0, 0.089879f, 0.995953f]),
                    Key(0.225f, 1, 0, [0, 0, 0.017654f], [0, 0, 0.088156f, 0.996107f]),
                    Key(0.25f, 1, 0, [0, 0, 0.01663f], [0, 0, 0.083053f, 0.996545f]),
                    Key(0.275f, 1, 0, [0, 0, 0.014966f], [0, 0, 0.074762f, 0.997201f]),
                    Key(0.3f, 1, 0, [0, 0, 0.012728f], [0, 0, 0.063597f, 0.997976f]),
                    Key(0.325f, 1, 0, [0, 0, 0.01f], [0, 0, 0.04998f, 0.99875f]),
                    Key(0.35f, 1, 0, [0, 0, 0.006888f], [0, 0, 0.034435f, 0.999407f]),
                    Key(0.375f, 1, 0, [0, 0, 0.003512f], [0, 0, 0.017557f, 0.999846f]),
                    Key(0.4f, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.425f, 1, 0, [0, 0, -0.003512f], [0, 0, -0.017557f, 0.999846f]),
                    Key(0.45f, 1, 0, [0, 0, -0.006888f], [0, 0, -0.034435f, 0.999407f]),
                    Key(0.475f, 1, 0, [0, 0, -0.01f], [0, 0, -0.04998f, 0.99875f]),
                    Key(0.5f, 1, 0, [0, 0, -0.012728f], [0, 0, -0.063597f, 0.997976f]),
                    Key(0.525f, 1, 0, [0, 0, -0.014966f], [0, 0, -0.074762f, 0.997201f]),
                    Key(0.55f, 1, 0, [0, 0, -0.01663f], [0, 0, -0.083053f, 0.996545f]),
                    Key(0.575f, 1, 0, [0, 0, -0.017654f], [0, 0, -0.088156f, 0.996107f]),
                    Key(0.6f, 1, 0, [0, 0, -0.018f], [0, 0, -0.089879f, 0.995953f]),
                    Key(0.625f, 1, 0, [0, 0, -0.017654f], [0, 0, -0.088156f, 0.996107f]),
                    Key(0.65f, 1, 0, [0, 0, -0.01663f], [0, 0, -0.083053f, 0.996545f]),
                    Key(0.675f, 1, 0, [0, 0, -0.014966f], [0, 0, -0.074762f, 0.997201f]),
                    Key(0.7f, 1, 0, [0, 0, -0.012728f], [0, 0, -0.063597f, 0.997976f]),
                    Key(0.725f, 1, 0, [0, 0, -0.01f], [0, 0, -0.04998f, 0.99875f]),
                    Key(0.75f, 1, 0, [0, 0, -0.006888f], [0, 0, -0.034435f, 0.999407f]),
                    Key(0.775f, 1, 0, [0, 0, -0.003512f], [0, 0, -0.017557f, 0.999846f]),
                    Key(0.8f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = []
            },
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, 0], [0, 0, 0.031661f, 0.999499f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, 0], [0, 0, 0.063292f, 0.997995f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, 0], [0, 0, 0.094857f, 0.995491f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, 0], [0, 0, 0.126328f, 0.991989f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, 0], [0, 0, 0.157673f, 0.987491f]),
                    Key(0.125f, 1, 0.5f, [0, 0, 0], [0, 0, 0.188859f, 0.982004f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, 0], [0, 0, 0.219855f, 0.975532f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, 0], [0, 0, 0.250633f, 0.968082f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, 0], [0, 0, 0.281157f, 0.959662f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, 0], [0, 0, 0.3114f, 0.950279f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, 0], [0, 0, 0.341332f, 0.939943f]),
                    Key(0.25f, 1, 1, [0, 0, 0], [0, 0, 0.37092f, 0.928665f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription GuardSeal() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeGuard",
                Parameters = [new() { Id = "radius", Values = [0.36f] }, new() { Id = "depth", Values = [0.18f] }]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "guard_seal",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["support.carrier"], Id = "body", Surface = "guard_enamel", Pivot = [0, 0, 0], Control = "seal" },
            new() {
                Roles = ["support.carrier"],
                Id = "rim",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "seal"
            },
            new() { Roles = ["support.carrier"], Id = "heart", Surface = "guard_enamel", Pivot = [0, 0, 0], Control = "seal" }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("centre", 0, [-0.22f, 0, 0], [0.22f, 0, 0], 0.08f, "seal", "seal"),
            Strike("side_-0.14", 0, [-0.13f, -0.14f, 0], [0.13f, -0.14f, 0], 0.08f, "seal", "seal"),
            Strike("side_0.14", 0, [-0.13f, 0.14f, 0], [0.13f, 0.14f, 0], 0.08f, "seal", "seal")
        ],
        Controls = [
            new() {
                Id = "seal",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.318f, -0.36f, -0.09f],
                Maximum = [0.318f, 0.36f, 0.165f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 1.2f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.0375f, 1, 0, [0, 0, 0.002341f], [0, 0, 0, 1]),
                    Key(0.075f, 1, 0, [0, 0, 0.004592f], [0, 0, 0, 1]),
                    Key(0.1125f, 1, 0, [0, 0, 0.006667f], [0, 0, 0, 1]),
                    Key(0.15f, 1, 0, [0, 0, 0.008485f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0, [0, 0, 0.009978f], [0, 0, 0, 1]),
                    Key(0.225f, 1, 0, [0, 0, 0.011087f], [0, 0, 0, 1]),
                    Key(0.2625f, 1, 0, [0, 0, 0.011769f], [0, 0, 0, 1]),
                    Key(0.3f, 1, 0, [0, 0, 0.012f], [0, 0, 0, 1]),
                    Key(0.3375f, 1, 0, [0, 0, 0.011769f], [0, 0, 0, 1]),
                    Key(0.375f, 1, 0, [0, 0, 0.011087f], [0, 0, 0, 1]),
                    Key(0.4125f, 1, 0, [0, 0, 0.009978f], [0, 0, 0, 1]),
                    Key(0.45f, 1, 0, [0, 0, 0.008485f], [0, 0, 0, 1]),
                    Key(0.4875f, 1, 0, [0, 0, 0.006667f], [0, 0, 0, 1]),
                    Key(0.525f, 1, 0, [0, 0, 0.004592f], [0, 0, 0, 1]),
                    Key(0.5625f, 1, 0, [0, 0, 0.002341f], [0, 0, 0, 1]),
                    Key(0.6f, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.6375f, 1, 0, [0, 0, -0.002341f], [0, 0, 0, 1]),
                    Key(0.675f, 1, 0, [0, 0, -0.004592f], [0, 0, 0, 1]),
                    Key(0.7125f, 1, 0, [0, 0, -0.006667f], [0, 0, 0, 1]),
                    Key(0.75f, 1, 0, [0, 0, -0.008485f], [0, 0, 0, 1]),
                    Key(0.7875f, 1, 0, [0, 0, -0.009978f], [0, 0, 0, 1]),
                    Key(0.825f, 1, 0, [0, 0, -0.011087f], [0, 0, 0, 1]),
                    Key(0.8625f, 1, 0, [0, 0, -0.011769f], [0, 0, 0, 1]),
                    Key(0.9f, 1, 0, [0, 0, -0.012f], [0, 0, 0, 1]),
                    Key(0.9375f, 1, 0, [0, 0, -0.011769f], [0, 0, 0, 1]),
                    Key(0.975f, 1, 0, [0, 0, -0.011087f], [0, 0, 0, 1]),
                    Key(1.0125f, 1, 0, [0, 0, -0.009978f], [0, 0, 0, 1]),
                    Key(1.05f, 1, 0, [0, 0, -0.008485f], [0, 0, 0, 1]),
                    Key(1.0875f, 1, 0, [0, 0, -0.006667f], [0, 0, 0, 1]),
                    Key(1.125f, 1, 0, [0, 0, -0.004592f], [0, 0, 0, 1]),
                    Key(1.1625f, 1, 0, [0, 0, -0.002341f], [0, 0, 0, 1]),
                    Key(1.2f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = []
            },
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, -0.007917f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, -0.015833f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, -0.02375f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, -0.031667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, -0.039583f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, -0.0475f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, -0.055417f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, -0.063333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, -0.07125f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, -0.079167f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, -0.087083f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, -0.095f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription HasteVanes() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHaste",
                Parameters = [new() { Id = "vanes", Values = [3] }, new() { Id = "depth", Values = [0.19f] }]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "haste_vanes",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.carrier"],
                Id = "core",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "core"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "vane_0",
                Surface = "haste_gold",
                Pivot = [0, 0, 0],
                Control = "vane_0"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "vane_1",
                Surface = "haste_gold",
                Pivot = [0, 0, 0],
                Control = "vane_1"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "vane_2",
                Surface = "haste_gold",
                Pivot = [0, 0, 0],
                Control = "vane_2"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core", 0, [0, 0, -0.02f], [0, 0, 0.02f], 0.075f, "core", "core")],
        Controls = [
            new() {
                Id = "core",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.112583f, -0.13f, -0.1f],
                Maximum = [0.112583f, 0.13f, 0.1f]
            },
            new() {
                Id = "vane_0",
                Parent = "core",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.025025f, -0.163165f, -0.095f],
                Maximum = [0.532449f, 0.359855f, 0.095f]
            },
            new() {
                Id = "vane_1",
                Parent = "core",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.504774f, -0.050568f, -0.095f],
                Maximum = [0.102871f, 0.429409f, 0.095f]
            },
            new() {
                Id = "vane_2",
                Parent = "core",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.282528f, -0.563944f, -0.095f],
                Maximum = [0.163482f, 0.050492f, 0.095f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 0.65f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0.038643f, 0.999253f, 0, 0, 0.059093f, 0.998253f, 0, 0, 0.051769f, 0.998659f]),
                    Key(0.020313f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.017558f, 0.999846f, 0, 0, 0.046846f, 0.998902f, 0, 0, 0.059944f, 0.998202f, 0, 0, 0.044873f, 0.998993f]),
                    Key(0.040625f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.034435f, 0.999407f, 0, 0, 0.053247f, 0.998581f, 0, 0, 0.058495f, 0.998288f, 0, 0, 0.03625f, 0.999343f]),
                    Key(0.060938f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.049981f, 0.99875f, 0, 0, 0.057602f, 0.99834f, 0, 0, 0.0548f, 0.998497f, 0, 0, 0.026232f, 0.999656f]),
                    Key(0.08125f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.063597f, 0.997976f, 0, 0, 0.059746f, 0.998214f, 0, 0, 0.049001f, 0.998799f, 0, 0, 0.015203f, 0.999884f]),
                    Key(0.101563f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.074763f, 0.997201f, 0, 0, 0.059596f, 0.998223f, 0, 0, 0.041317f, 0.999146f, 0, 0, 0.003588f, 0.999994f]),
                    Key(0.121875f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.083053f, 0.996545f, 0, 0, 0.057158f, 0.998365f, 0, 0, 0.032043f, 0.999486f, 0, 0, -0.008165f, 0.999967f]),
                    Key(0.142188f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.088156f, 0.996107f, 0, 0, 0.052525f, 0.99862f, 0, 0, 0.021535f, 0.999768f, 0, 0, -0.019604f, 0.999808f]),
                    Key(0.1625f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.089879f, 0.995953f, 0, 0, 0.045874f, 0.998947f, 0, 0, 0.010198f, 0.999948f, 0, 0, -0.030286f, 0.999541f]),
                    Key(0.182813f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.088156f, 0.996107f, 0, 0, 0.037459f, 0.999298f, 0, 0, -0.001533f, 0.999999f, 0, 0, -0.039803f, 0.999208f]),
                    Key(0.203125f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.083053f, 0.996545f, 0, 0, 0.027602f, 0.999619f, 0, 0, -0.013205f, 0.999913f, 0, 0, -0.047787f, 0.998858f]),
                    Key(0.223438f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.074762f, 0.997201f, 0, 0, 0.016681f, 0.999861f, 0, 0, -0.024368f, 0.999703f, 0, 0, -0.053934f, 0.998544f]),
                    Key(0.24375f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.063597f, 0.997976f, 0, 0, 0.005118f, 0.999987f, 0, 0, -0.034591f, 0.999402f, 0, 0, -0.058009f, 0.998316f]),
                    Key(0.264063f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.04998f, 0.99875f, 0, 0, -0.006644f, 0.999978f, 0, 0, -0.043483f, 0.999054f, 0, 0, -0.059857f, 0.998207f]),
                    Key(0.284375f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.034435f, 0.999407f, 0, 0, -0.018148f, 0.999835f, 0, 0, -0.050702f, 0.998714f, 0, 0, -0.059407f, 0.998234f]),
                    Key(0.304688f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0.017557f, 0.999846f, 0, 0, -0.028954f, 0.999581f, 0, 0, -0.055972f, 0.998432f, 0, 0, -0.056676f, 0.998393f]),
                    Key(0.325f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, -0.038643f, 0.999253f, 0, 0, -0.059093f, 0.998253f, 0, 0, -0.051769f, 0.998659f]),
                    Key(0.345313f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.017558f, 0.999846f, 0, 0, -0.046846f, 0.998902f, 0, 0, -0.059944f, 0.998202f, 0, 0, -0.044873f, 0.998993f]),
                    Key(0.365625f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.034435f, 0.999407f, 0, 0, -0.053247f, 0.998581f, 0, 0, -0.058495f, 0.998288f, 0, 0, -0.03625f, 0.999343f]),
                    Key(0.385938f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.049981f, 0.99875f, 0, 0, -0.057602f, 0.99834f, 0, 0, -0.0548f, 0.998497f, 0, 0, -0.026232f, 0.999656f]),
                    Key(0.40625f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.063597f, 0.997976f, 0, 0, -0.059746f, 0.998214f, 0, 0, -0.049001f, 0.998799f, 0, 0, -0.015203f, 0.999884f]),
                    Key(0.426563f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.074763f, 0.997201f, 0, 0, -0.059596f, 0.998223f, 0, 0, -0.041317f, 0.999146f, 0, 0, -0.003588f, 0.999994f]),
                    Key(0.446875f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.083053f, 0.996545f, 0, 0, -0.057158f, 0.998365f, 0, 0, -0.032043f, 0.999486f, 0, 0, 0.008165f, 0.999967f]),
                    Key(0.467188f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.088156f, 0.996107f, 0, 0, -0.052525f, 0.99862f, 0, 0, -0.021535f, 0.999768f, 0, 0, 0.019604f, 0.999808f]),
                    Key(0.4875f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.089879f, 0.995953f, 0, 0, -0.045874f, 0.998947f, 0, 0, -0.010198f, 0.999948f, 0, 0, 0.030286f, 0.999541f]),
                    Key(0.507813f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.088156f, 0.996107f, 0, 0, -0.037459f, 0.999298f, 0, 0, 0.001533f, 0.999999f, 0, 0, 0.039803f, 0.999208f]),
                    Key(0.528125f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.083053f, 0.996545f, 0, 0, -0.027602f, 0.999619f, 0, 0, 0.013205f, 0.999913f, 0, 0, 0.047787f, 0.998858f]),
                    Key(0.548438f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.074762f, 0.997201f, 0, 0, -0.016681f, 0.999861f, 0, 0, 0.024368f, 0.999703f, 0, 0, 0.053934f, 0.998544f]),
                    Key(0.56875f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.063597f, 0.997976f, 0, 0, -0.005118f, 0.999987f, 0, 0, 0.034591f, 0.999402f, 0, 0, 0.058009f, 0.998316f]),
                    Key(0.589063f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.04998f, 0.99875f, 0, 0, 0.006644f, 0.999978f, 0, 0, 0.043483f, 0.999054f, 0, 0, 0.059857f, 0.998207f]),
                    Key(0.609375f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.034435f, 0.999407f, 0, 0, 0.018148f, 0.999835f, 0, 0, 0.050702f, 0.998714f, 0, 0, 0.059407f, 0.998234f]),
                    Key(0.629688f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, -0.017557f, 0.999846f, 0, 0, 0.028954f, 0.999581f, 0, 0, 0.055972f, 0.998432f, 0, 0, 0.056676f, 0.998393f]),
                    Key(0.65f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0.038643f, 0.999253f, 0, 0, 0.059093f, 0.998253f, 0, 0, 0.051769f, 0.998659f])
                ],
                Markers = []
            },
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, 0, 0, 0, 0.007083f, 0, 0, 0.014166f, 0, 0, 0.02125f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, 0, 0, 0, 0.014167f, 0, 0, 0.028334f, 0, 0, 0.0425f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, 0, 0, 0, 0.02125f, 0, 0, 0.0425f, 0, 0, 0.06375f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, 0, 0, 0, 0.028333f, 0, 0, 0.056666f, 0, 0, 0.085f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, 0, 0, 0, 0.035417f, 0, 0, 0.070834f, 0, 0, 0.10625f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, 0, 0, 0, 0.0425f, 0, 0, 0.085f, 0, 0, 0.1275f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, 0, 0, 0, 0.049583f, 0, 0, 0.099166f, 0, 0, 0.14875f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, 0, 0, 0, 0.056667f, 0, 0, 0.113334f, 0, 0, 0.17f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, 0, 0, 0, 0.06375f, 0, 0, 0.1275f, 0, 0, 0.19125f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, 0, 0, 0, 0.070833f, 0, 0, 0.141666f, 0, 0, 0.2125f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, 0, 0, 0, 0.077917f, 0, 0, 0.155834f, 0, 0, 0.23375f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, 0, 0, 0, 0.085f, 0, 0, 0.17f, 0, 0, 0.255f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription HealingSeed() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeSeed",
                Parameters = [
                    new() { Id = "leaves", Values = [3] },
                    new() { Id = "length", Values = [0.48f] },
                    new() { Id = "width", Values = [0.16f] }
                ]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "healing_seed",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.carrier"],
                Id = "leaf_0",
                Surface = "restoration_jade",
                Pivot = [0, 0, 0],
                Control = "bud"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "leaf_1",
                Surface = "restoration_jade",
                Pivot = [0, 0, 0],
                Control = "bud"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "leaf_2",
                Surface = "restoration_jade",
                Pivot = [0, 0, 0],
                Control = "bud"
            },
            new() {
                Roles = ["support.carrier"],
                Id = "seed",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "bud"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("bud", 3, [0, 0, -0.14f], [0, 0, 0.14f], 0.17f, "bud", "bud")],
        Controls = [
            new() {
                Id = "bud",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.423258f, -0.48f, -0.27f],
                Maximum = [0.423258f, 0.48f, 0.27f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 1.2f,
                Loop = true,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.0375f, 1, 0, [0, 0, 0.003902f], [0, 0, 0, 1]),
                    Key(0.075f, 1, 0, [0, 0, 0.007654f], [0, 0, 0, 1]),
                    Key(0.1125f, 1, 0, [0, 0, 0.011111f], [0, 0, 0, 1]),
                    Key(0.15f, 1, 0, [0, 0, 0.014142f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0, [0, 0, 0.016629f], [0, 0, 0, 1]),
                    Key(0.225f, 1, 0, [0, 0, 0.018478f], [0, 0, 0, 1]),
                    Key(0.2625f, 1, 0, [0, 0, 0.019616f], [0, 0, 0, 1]),
                    Key(0.3f, 1, 0, [0, 0, 0.02f], [0, 0, 0, 1]),
                    Key(0.3375f, 1, 0, [0, 0, 0.019616f], [0, 0, 0, 1]),
                    Key(0.375f, 1, 0, [0, 0, 0.018478f], [0, 0, 0, 1]),
                    Key(0.4125f, 1, 0, [0, 0, 0.016629f], [0, 0, 0, 1]),
                    Key(0.45f, 1, 0, [0, 0, 0.014142f], [0, 0, 0, 1]),
                    Key(0.4875f, 1, 0, [0, 0, 0.011111f], [0, 0, 0, 1]),
                    Key(0.525f, 1, 0, [0, 0, 0.007654f], [0, 0, 0, 1]),
                    Key(0.5625f, 1, 0, [0, 0, 0.003902f], [0, 0, 0, 1]),
                    Key(0.6f, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.6375f, 1, 0, [0, 0, -0.003902f], [0, 0, 0, 1]),
                    Key(0.675f, 1, 0, [0, 0, -0.007654f], [0, 0, 0, 1]),
                    Key(0.7125f, 1, 0, [0, 0, -0.011111f], [0, 0, 0, 1]),
                    Key(0.75f, 1, 0, [0, 0, -0.014142f], [0, 0, 0, 1]),
                    Key(0.7875f, 1, 0, [0, 0, -0.016629f], [0, 0, 0, 1]),
                    Key(0.825f, 1, 0, [0, 0, -0.018478f], [0, 0, 0, 1]),
                    Key(0.8625f, 1, 0, [0, 0, -0.019616f], [0, 0, 0, 1]),
                    Key(0.9f, 1, 0, [0, 0, -0.02f], [0, 0, 0, 1]),
                    Key(0.9375f, 1, 0, [0, 0, -0.019616f], [0, 0, 0, 1]),
                    Key(0.975f, 1, 0, [0, 0, -0.018478f], [0, 0, 0, 1]),
                    Key(1.0125f, 1, 0, [0, 0, -0.016629f], [0, 0, 0, 1]),
                    Key(1.05f, 1, 0, [0, 0, -0.014142f], [0, 0, 0, 1]),
                    Key(1.0875f, 1, 0, [0, 0, -0.011111f], [0, 0, 0, 1]),
                    Key(1.125f, 1, 0, [0, 0, -0.007654f], [0, 0, 0, 1]),
                    Key(1.1625f, 1, 0, [0, 0, -0.003902f], [0, 0, 0, 1]),
                    Key(1.2f, 1, 0, [0, 0, 0], [0, 0, 0, 1])
                ],
                Markers = []
            },
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, 0.01f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, 0.02f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, 0.03f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, 0.04f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, 0.05f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, 0.06f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, 0.07f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, 0.08f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, 0.09f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, 0.1f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, 0.11f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, 0.12f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription LifeTissueJoin() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeLifeTissue",
                Parameters = [new() { Id = "height", Values = [0.85f] }]
            },
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "life_tissue_join",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["support.surface"], Id = "fibre_0", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "fibre_1", Surface = "living_tissue", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "fibre_2", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "fibre_3", Surface = "living_tissue", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "fibre_4", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "stitch", Surface = "living_sap", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription LifeWoodGraft() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeLifeWood",
                Parameters = [new() { Id = "branches", Values = [4] }, new() { Id = "height", Values = [1.1f] }]
            },
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "life_wood_graft",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["support.surface"], Id = "stock", Surface = "living_bark", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "branch_0", Surface = "living_bark", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_0_0", Surface = "restoration_jade", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_0_1", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "branch_1", Surface = "living_bark", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_1_0", Surface = "restoration_jade", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_1_1", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "branch_2", Surface = "living_bark", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_2_0", Surface = "restoration_jade", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_2_1", Surface = "living_sap", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "branch_3", Surface = "living_bark", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_3_0", Surface = "restoration_jade", Pivot = [0, 0, 0] },
            new() { Roles = ["support.surface"], Id = "leaf_3_1", Surface = "living_sap", Pivot = [0, 0, 0] }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };

    internal static FormDescription PurificationSurge() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePurificationSurge",
                Parameters = [
                    new() { Id = "radius", Values = [2.5f] },
                    new() {
                        Id = "profile",
                        Values = [0, 0.025f, 0.8f, 0.025f, 2.25f, 0.026f, 2.5f, 0.055f, 2.5f, 0.135f, 2.38f, 0.25f, 2.2f, 0.41f, 1.98f, 0.38f, 1.75f, 0.235f, 1.48f, 0.153f, 1.12f, 0.125f, 0.48f, 0.145f, 0, 0.17f]
                    }
                ]
            },
            Changes = ["transform", "motion", "ground"]
        },
        ConformToGround = true,
        Id = "purification_surge",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.front"],
                Id = "crest",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0],
                Control = "crest"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "wash",
                Part = 0,
                A = [0, 0, 0.1f],
                AControl = "crest",
                Sector = new() { Radius = 2.5f, Angle = 360, Direction = 0, HalfThickness = 0.14f }
            }
        ],
        Controls = [
            new() {
                Id = "crest",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.5f, -2.5f, 0.025f],
                Maximum = [2.5f, 2.5f, 0.579526f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0, 0.01f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0, 0.02f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0, 0.03f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0, 0.04f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0, 0.05f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0, 0.06f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0, 0.07f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0, 0.08f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0, 0.09f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0, 0.1f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0, 0.11f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0, 0.12f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription PurificationWave() => new() {
        Structure = new() {
            Kind = "surface",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeWave",
                Parameters = [
                    new() { Id = "radius", Values = [2.5f] },
                    new() { Id = "width", Values = [0.84f] },
                    new() { Id = "duration", Values = [0.9f] }
                ]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "purification_wave",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.front"],
                Id = "wave",
                Surface = "purification_pearl",
                Pivot = [0, 0, 0.32f],
                Control = "wave"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("front_0", 0, [2.08f, 0, 0.32f], [2.0622053f, 0.27149448f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_1", 0, [2.0622053f, 0.27149448f, 0.32f], [2.0091257f, 0.5383436f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_2", 0, [2.0091257f, 0.5383436f, 0.32f], [1.9216695f, 0.7959815f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_3", 0, [1.9216695f, 0.7959815f, 0.32f], [1.8013328f, 1.04f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_4", 0, [1.8013328f, 1.04f, 0.32f], [1.650175f, 1.2662238f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_5", 0, [1.650175f, 1.2662238f, 0.32f], [1.4707822f, 1.4707822f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_6", 0, [1.4707822f, 1.4707822f, 0.32f], [1.2662238f, 1.650175f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_7", 0, [1.2662238f, 1.650175f, 0.32f], [1.04f, 1.8013328f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_8", 0, [1.04f, 1.8013328f, 0.32f], [0.7959815f, 1.9216695f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_9", 0, [0.7959815f, 1.9216695f, 0.32f], [0.5383436f, 2.0091257f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_10", 0, [0.5383436f, 2.0091257f, 0.32f], [0.27149448f, 2.0622053f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_11", 0, [0.27149448f, 2.0622053f, 0.32f], [1.2736326e-16f, 2.08f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_12", 0, [1.2736326e-16f, 2.08f, 0.32f], [-0.27149448f, 2.0622053f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_13", 0, [-0.27149448f, 2.0622053f, 0.32f], [-0.5383436f, 2.0091257f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_14", 0, [-0.5383436f, 2.0091257f, 0.32f], [-0.7959815f, 1.9216695f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_15", 0, [-0.7959815f, 1.9216695f, 0.32f], [-1.04f, 1.8013328f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_16", 0, [-1.04f, 1.8013328f, 0.32f], [-1.2662238f, 1.650175f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_17", 0, [-1.2662238f, 1.650175f, 0.32f], [-1.4707822f, 1.4707822f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_18", 0, [-1.4707822f, 1.4707822f, 0.32f], [-1.650175f, 1.2662238f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_19", 0, [-1.650175f, 1.2662238f, 0.32f], [-1.8013328f, 1.04f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_20", 0, [-1.8013328f, 1.04f, 0.32f], [-1.9216695f, 0.7959815f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_21", 0, [-1.9216695f, 0.7959815f, 0.32f], [-2.0091257f, 0.5383436f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_22", 0, [-2.0091257f, 0.5383436f, 0.32f], [-2.0622053f, 0.27149448f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_23", 0, [-2.0622053f, 0.27149448f, 0.32f], [-2.08f, 2.5472652e-16f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_24", 0, [-2.08f, 2.5472652e-16f, 0.32f], [-2.0622053f, -0.27149448f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_25", 0, [-2.0622053f, -0.27149448f, 0.32f], [-2.0091257f, -0.5383436f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_26", 0, [-2.0091257f, -0.5383436f, 0.32f], [-1.9216695f, -0.7959815f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_27", 0, [-1.9216695f, -0.7959815f, 0.32f], [-1.8013328f, -1.04f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_28", 0, [-1.8013328f, -1.04f, 0.32f], [-1.650175f, -1.2662238f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_29", 0, [-1.650175f, -1.2662238f, 0.32f], [-1.4707822f, -1.4707822f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_30", 0, [-1.4707822f, -1.4707822f, 0.32f], [-1.2662238f, -1.650175f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_31", 0, [-1.2662238f, -1.650175f, 0.32f], [-1.04f, -1.8013328f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_32", 0, [-1.04f, -1.8013328f, 0.32f], [-0.7959815f, -1.9216695f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_33", 0, [-0.7959815f, -1.9216695f, 0.32f], [-0.5383436f, -2.0091257f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_34", 0, [-0.5383436f, -2.0091257f, 0.32f], [-0.27149448f, -2.0622053f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_35", 0, [-0.27149448f, -2.0622053f, 0.32f], [-3.820898e-16f, -2.08f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_36", 0, [-3.820898e-16f, -2.08f, 0.32f], [0.27149448f, -2.0622053f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_37", 0, [0.27149448f, -2.0622053f, 0.32f], [0.5383436f, -2.0091257f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_38", 0, [0.5383436f, -2.0091257f, 0.32f], [0.7959815f, -1.9216695f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_39", 0, [0.7959815f, -1.9216695f, 0.32f], [1.04f, -1.8013328f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_40", 0, [1.04f, -1.8013328f, 0.32f], [1.2662238f, -1.650175f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_41", 0, [1.2662238f, -1.650175f, 0.32f], [1.4707822f, -1.4707822f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_42", 0, [1.4707822f, -1.4707822f, 0.32f], [1.650175f, -1.2662238f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_43", 0, [1.650175f, -1.2662238f, 0.32f], [1.8013328f, -1.04f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_44", 0, [1.8013328f, -1.04f, 0.32f], [1.9216695f, -0.7959815f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_45", 0, [1.9216695f, -0.7959815f, 0.32f], [2.0091257f, -0.5383436f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_46", 0, [2.0091257f, -0.5383436f, 0.32f], [2.0622053f, -0.27149448f, 0.32f], 0.225f, "wave", "wave"),
            Strike("front_47", 0, [2.0622053f, -0.27149448f, 0.32f], [2.08f, -5.0945305e-16f, 0.32f], 0.225f, "wave", "wave")
        ],
        Controls = [
            new() {
                Id = "wave",
                Parent = "",
                Position = [0, 0, 0.32f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.5f, -2.5f, 0.089f],
                Maximum = [2.5f, 2.5f, 0.551f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 0.9f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0.14f], [0, 0, 0, 1]),
                    Key(0.01875f, 1, 0, [0, 0, 0.140231f], [0, 0, 0, 1]),
                    Key(0.0375f, 1, 0, [0, 0, 0.140911f], [0, 0, 0, 1]),
                    Key(0.05625f, 1, 0, [0, 0, 0.142021f], [0, 0, 0, 1]),
                    Key(0.075f, 1, 0, [0, 0, 0.143542f], [0, 0, 0, 1]),
                    Key(0.09375f, 1, 0, [0, 0, 0.145452f], [0, 0, 0, 1]),
                    Key(0.1125f, 1, 0, [0, 0, 0.147734f], [0, 0, 0, 1]),
                    Key(0.13125f, 1, 0, [0, 0, 0.150368f], [0, 0, 0, 1]),
                    Key(0.15f, 1, 0, [0, 0, 0.153333f], [0, 0, 0, 1]),
                    Key(0.16875f, 1, 0, [0, 0, 0.156611f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0, [0, 0, 0.160182f], [0, 0, 0, 1]),
                    Key(0.20625f, 1, 0, [0, 0, 0.164027f], [0, 0, 0, 1]),
                    Key(0.225f, 1, 0, [0, 0, 0.168125f], [0, 0, 0, 1]),
                    Key(0.24375f, 1, 0, [0, 0, 0.172458f], [0, 0, 0, 1]),
                    Key(0.2625f, 1, 0, [0, 0, 0.177005f], [0, 0, 0, 1]),
                    Key(0.28125f, 1, 0, [0, 0, 0.181748f], [0, 0, 0, 1]),
                    Key(0.3f, 1, 0, [0, 0, 0.186667f], [0, 0, 0, 1]),
                    Key(0.31875f, 1, 0, [0, 0, 0.191742f], [0, 0, 0, 1]),
                    Key(0.3375f, 1, 0, [0, 0, 0.196953f], [0, 0, 0, 1]),
                    Key(0.35625f, 1, 0, [0, 0, 0.202282f], [0, 0, 0, 1]),
                    Key(0.375f, 1, 0, [0, 0, 0.207708f], [0, 0, 0, 1]),
                    Key(0.39375f, 1, 0, [0, 0, 0.213213f], [0, 0, 0, 1]),
                    Key(0.4125f, 1, 0, [0, 0, 0.218776f], [0, 0, 0, 1]),
                    Key(0.43125f, 1, 0, [0, 0, 0.224378f], [0, 0, 0, 1]),
                    Key(0.45f, 1, 0, [0, 0, 0.23f], [0, 0, 0, 1]),
                    Key(0.46875f, 1, 0, [0, 0, 0.235622f], [0, 0, 0, 1]),
                    Key(0.4875f, 1, 0, [0, 0, 0.241224f], [0, 0, 0, 1]),
                    Key(0.50625f, 1, 0, [0, 0, 0.246787f], [0, 0, 0, 1]),
                    Key(0.525f, 1, 0, [0, 0, 0.252292f], [0, 0, 0, 1]),
                    Key(0.54375f, 1, 0, [0, 0, 0.257718f], [0, 0, 0, 1]),
                    Key(0.5625f, 1, 0, [0, 0, 0.263047f], [0, 0, 0, 1]),
                    Key(0.58125f, 1, 0, [0, 0, 0.268258f], [0, 0, 0, 1]),
                    Key(0.6f, 1, 0, [0, 0, 0.273333f], [0, 0, 0, 1]),
                    Key(0.61875f, 1, 0, [0, 0, 0.278252f], [0, 0, 0, 1]),
                    Key(0.6375f, 1, 0, [0, 0, 0.282995f], [0, 0, 0, 1]),
                    Key(0.65625f, 1, 0, [0, 0, 0.287542f], [0, 0, 0, 1]),
                    Key(0.675f, 1, 0, [0, 0, 0.291875f], [0, 0, 0, 1]),
                    Key(0.69375f, 1, 0, [0, 0, 0.295973f], [0, 0, 0, 1]),
                    Key(0.7125f, 1, 0, [0, 0, 0.299818f], [0, 0, 0, 1]),
                    Key(0.73125f, 1, 0, [0, 0, 0.303389f], [0, 0, 0, 1]),
                    Key(0.75f, 1, 0, [0, 0, 0.306667f], [0, 0, 0, 1]),
                    Key(0.76875f, 1, 0, [0, 0, 0.309632f], [0, 0, 0, 1]),
                    Key(0.7875f, 1, 0, [0, 0, 0.312266f], [0, 0, 0, 1]),
                    Key(0.80625f, 1, 0, [0, 0, 0.314548f], [0, 0, 0, 1]),
                    Key(0.825f, 1, 0, [0, 0, 0.316458f], [0, 0, 0, 1]),
                    Key(0.84375f, 1, 0, [0, 0, 0.317979f], [0, 0, 0, 1]),
                    Key(0.8625f, 1, 0, [0, 0, 0.319089f], [0, 0, 0, 1]),
                    Key(0.88125f, 1, 0, [0, 0, 0.319769f], [0, 0, 0, 1]),
                    Key(0.9f, 1, 0, [0, 0, 0.32f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription RejuvenationBloom() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBloom",
                Parameters = [
                    new() { Id = "leaves", Values = [6] },
                    new() { Id = "radius", Values = [2.5f] },
                    new() { Id = "height", Values = [0.5f] }
                ]
            },
            Changes = ["transform", "motion"]
        },
        ConformToGround = false,
        Id = "rejuvenation_bloom",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.surface"],
                Id = "leaf_0",
                Surface = "living_leaf",
                Pivot = [1.05f, 0, 0.24f],
                Control = "leaf_0"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_1",
                Surface = "living_leaf",
                Pivot = [0.525f, 0.9093267f, 0.24f],
                Control = "leaf_1"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_2",
                Surface = "living_leaf",
                Pivot = [-0.525f, 0.9093267f, 0.24f],
                Control = "leaf_2"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_3",
                Surface = "living_leaf",
                Pivot = [-1.05f, 1.2858791e-16f, 0.24f],
                Control = "leaf_3"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_4",
                Surface = "living_leaf",
                Pivot = [-0.525f, -0.9093267f, 0.24f],
                Control = "leaf_4"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_5",
                Surface = "living_leaf",
                Pivot = [0.525f, -0.9093267f, 0.24f],
                Control = "leaf_5"
            },
            new() {
                Roles = ["support.surface"],
                Id = "heart",
                Surface = "living_sap",
                Pivot = [0, 0, 0.26f],
                Control = "heart"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_0",
                Surface = "living_sap",
                Pivot = [1.05f, 0, 0.24f],
                Control = "leaf_0"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_1",
                Surface = "living_sap",
                Pivot = [0.525f, 0.9093267f, 0.24f],
                Control = "leaf_1"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_2",
                Surface = "living_sap",
                Pivot = [-0.525f, 0.9093267f, 0.24f],
                Control = "leaf_2"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_3",
                Surface = "living_sap",
                Pivot = [-1.05f, 1.2858791e-16f, 0.24f],
                Control = "leaf_3"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_4",
                Surface = "living_sap",
                Pivot = [-0.525f, -0.9093267f, 0.24f],
                Control = "leaf_4"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_5",
                Surface = "living_sap",
                Pivot = [0.525f, -0.9093267f, 0.24f],
                Control = "leaf_5"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("leaf_0", 0, [0.35f, 0, 0.24f], [2.17f, 0, 0.24f], 0.23f, "leaf_0", "leaf_0"),
            Strike("leaf_1", 1, [0.175f, 0.3031089f, 0.24f], [1.085f, 1.8792751f, 0.24f], 0.23f, "leaf_1", "leaf_1"),
            Strike("leaf_2", 2, [-0.175f, 0.3031089f, 0.24f], [-1.085f, 1.8792751f, 0.24f], 0.23f, "leaf_2", "leaf_2"),
            Strike("leaf_3", 3, [-0.35f, 4.2862637e-17f, 0.24f], [-2.17f, 2.6574836e-16f, 0.24f], 0.23f, "leaf_3", "leaf_3"),
            Strike("leaf_4", 4, [-0.175f, -0.3031089f, 0.24f], [-1.085f, -1.8792751f, 0.24f], 0.23f, "leaf_4", "leaf_4"),
            Strike("leaf_5", 5, [0.175f, -0.3031089f, 0.24f], [1.085f, -1.8792751f, 0.24f], 0.23f, "leaf_5", "leaf_5"),
            Strike("heart", 6, [-0.3f, 0, 0.26f], [0.3f, 0, 0.26f], 0.24f, "heart", "heart")
        ],
        Controls = [
            new() {
                Id = "leaf_0",
                Parent = "",
                Position = [1.05f, 0, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.35f, -0.204894f, 0.096003f],
                Maximum = [2.39f, 0.395106f, 0.22f]
            },
            new() {
                Id = "leaf_1",
                Parent = "",
                Position = [0.525f, 0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.134531f, 0.303109f, 0.096003f],
                Maximum = [1.259291f, 2.041534f, 0.22f]
            },
            new() {
                Id = "leaf_2",
                Parent = "",
                Position = [-0.525f, 0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.182375f, 0.301725f, 0.096003f],
                Maximum = [-0.162066f, 2.09919f, 0.22f]
            },
            new() {
                Id = "leaf_3",
                Parent = "",
                Position = [-1.05f, 1.2858791e-16f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.39f, -0.395106f, 0.096003f],
                Maximum = [-0.35f, 0.204894f, 0.22f]
            },
            new() {
                Id = "leaf_4",
                Parent = "",
                Position = [-0.525f, -0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.259291f, -2.041534f, 0.096003f],
                Maximum = [-0.134531f, -0.303109f, 0.22f]
            },
            new() {
                Id = "leaf_5",
                Parent = "",
                Position = [0.525f, -0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.162066f, -2.09919f, 0.096003f],
                Maximum = [1.182375f, -0.301725f, 0.22f]
            },
            new() {
                Id = "heart",
                Parent = "",
                Position = [0, 0, 0.26f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.28f, -0.28f, 0.0312f],
                Maximum = [0.28f, 0.28f, 0.2888f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 1,
                Loop = true,
                Keys = [
                    Key(0, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.025f, 1, 0,
                        [1.05f, 0, 0.243911f, 0.525f, 0.909327f, 0.243911f, -0.525f, 0.909327f, 0.243911f, -1.05f, 0, 0.243911f, -0.525f, -0.909327f, 0.243911f, 0.525f, -0.909327f, 0.243911f, 0, 0, 0.263911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.05f, 1, 0,
                        [1.05f, 0, 0.247725f, 0.525f, 0.909327f, 0.247725f, -0.525f, 0.909327f, 0.247725f, -1.05f, 0, 0.247725f, -0.525f, -0.909327f, 0.247725f, 0.525f, -0.909327f, 0.247725f, 0, 0, 0.267725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.075f, 1, 0,
                        [1.05f, 0, 0.25135f, 0.525f, 0.909327f, 0.25135f, -0.525f, 0.909327f, 0.25135f, -1.05f, 0, 0.25135f, -0.525f, -0.909327f, 0.25135f, 0.525f, -0.909327f, 0.25135f, 0, 0, 0.27135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1f, 1, 0,
                        [1.05f, 0, 0.254695f, 0.525f, 0.909327f, 0.254695f, -0.525f, 0.909327f, 0.254695f, -1.05f, 0, 0.254695f, -0.525f, -0.909327f, 0.254695f, 0.525f, -0.909327f, 0.254695f, 0, 0, 0.274695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.125f, 1, 0,
                        [1.05f, 0, 0.257678f, 0.525f, 0.909327f, 0.257678f, -0.525f, 0.909327f, 0.257678f, -1.05f, 0, 0.257678f, -0.525f, -0.909327f, 0.257678f, 0.525f, -0.909327f, 0.257678f, 0, 0, 0.277678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.15f, 1, 0,
                        [1.05f, 0, 0.260225f, 0.525f, 0.909327f, 0.260225f, -0.525f, 0.909327f, 0.260225f, -1.05f, 0, 0.260225f, -0.525f, -0.909327f, 0.260225f, 0.525f, -0.909327f, 0.260225f, 0, 0, 0.280225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.175f, 1, 0,
                        [1.05f, 0, 0.262275f, 0.525f, 0.909327f, 0.262275f, -0.525f, 0.909327f, 0.262275f, -1.05f, 0, 0.262275f, -0.525f, -0.909327f, 0.262275f, 0.525f, -0.909327f, 0.262275f, 0, 0, 0.282275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.2f, 1, 0,
                        [1.05f, 0, 0.263776f, 0.525f, 0.909327f, 0.263776f, -0.525f, 0.909327f, 0.263776f, -1.05f, 0, 0.263776f, -0.525f, -0.909327f, 0.263776f, 0.525f, -0.909327f, 0.263776f, 0, 0, 0.283776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.225f, 1, 0,
                        [1.05f, 0, 0.264692f, 0.525f, 0.909327f, 0.264692f, -0.525f, 0.909327f, 0.264692f, -1.05f, 0, 0.264692f, -0.525f, -0.909327f, 0.264692f, 0.525f, -0.909327f, 0.264692f, 0, 0, 0.284692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.25f, 1, 0,
                        [1.05f, 0, 0.265f, 0.525f, 0.909327f, 0.265f, -0.525f, 0.909327f, 0.265f, -1.05f, 0, 0.265f, -0.525f, -0.909327f, 0.265f, 0.525f, -0.909327f, 0.265f, 0, 0, 0.285f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.275f, 1, 0,
                        [1.05f, 0, 0.264692f, 0.525f, 0.909327f, 0.264692f, -0.525f, 0.909327f, 0.264692f, -1.05f, 0, 0.264692f, -0.525f, -0.909327f, 0.264692f, 0.525f, -0.909327f, 0.264692f, 0, 0, 0.284692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3f, 1, 0,
                        [1.05f, 0, 0.263776f, 0.525f, 0.909327f, 0.263776f, -0.525f, 0.909327f, 0.263776f, -1.05f, 0, 0.263776f, -0.525f, -0.909327f, 0.263776f, 0.525f, -0.909327f, 0.263776f, 0, 0, 0.283776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.325f, 1, 0,
                        [1.05f, 0, 0.262275f, 0.525f, 0.909327f, 0.262275f, -0.525f, 0.909327f, 0.262275f, -1.05f, 0, 0.262275f, -0.525f, -0.909327f, 0.262275f, 0.525f, -0.909327f, 0.262275f, 0, 0, 0.282275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.35f, 1, 0,
                        [1.05f, 0, 0.260225f, 0.525f, 0.909327f, 0.260225f, -0.525f, 0.909327f, 0.260225f, -1.05f, 0, 0.260225f, -0.525f, -0.909327f, 0.260225f, 0.525f, -0.909327f, 0.260225f, 0, 0, 0.280225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.375f, 1, 0,
                        [1.05f, 0, 0.257678f, 0.525f, 0.909327f, 0.257678f, -0.525f, 0.909327f, 0.257678f, -1.05f, 0, 0.257678f, -0.525f, -0.909327f, 0.257678f, 0.525f, -0.909327f, 0.257678f, 0, 0, 0.277678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.4f, 1, 0,
                        [1.05f, 0, 0.254695f, 0.525f, 0.909327f, 0.254695f, -0.525f, 0.909327f, 0.254695f, -1.05f, 0, 0.254695f, -0.525f, -0.909327f, 0.254695f, 0.525f, -0.909327f, 0.254695f, 0, 0, 0.274695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.425f, 1, 0,
                        [1.05f, 0, 0.25135f, 0.525f, 0.909327f, 0.25135f, -0.525f, 0.909327f, 0.25135f, -1.05f, 0, 0.25135f, -0.525f, -0.909327f, 0.25135f, 0.525f, -0.909327f, 0.25135f, 0, 0, 0.27135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.45f, 1, 0,
                        [1.05f, 0, 0.247725f, 0.525f, 0.909327f, 0.247725f, -0.525f, 0.909327f, 0.247725f, -1.05f, 0, 0.247725f, -0.525f, -0.909327f, 0.247725f, 0.525f, -0.909327f, 0.247725f, 0, 0, 0.267725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.475f, 1, 0,
                        [1.05f, 0, 0.243911f, 0.525f, 0.909327f, 0.243911f, -0.525f, 0.909327f, 0.243911f, -1.05f, 0, 0.243911f, -0.525f, -0.909327f, 0.243911f, 0.525f, -0.909327f, 0.243911f, 0, 0, 0.263911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.5f, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.525f, 1, 0,
                        [1.05f, 0, 0.236089f, 0.525f, 0.909327f, 0.236089f, -0.525f, 0.909327f, 0.236089f, -1.05f, 0, 0.236089f, -0.525f, -0.909327f, 0.236089f, 0.525f, -0.909327f, 0.236089f, 0, 0, 0.256089f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.55f, 1, 0,
                        [1.05f, 0, 0.232275f, 0.525f, 0.909327f, 0.232275f, -0.525f, 0.909327f, 0.232275f, -1.05f, 0, 0.232275f, -0.525f, -0.909327f, 0.232275f, 0.525f, -0.909327f, 0.232275f, 0, 0, 0.252275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.575f, 1, 0,
                        [1.05f, 0, 0.22865f, 0.525f, 0.909327f, 0.22865f, -0.525f, 0.909327f, 0.22865f, -1.05f, 0, 0.22865f, -0.525f, -0.909327f, 0.22865f, 0.525f, -0.909327f, 0.22865f, 0, 0, 0.24865f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.6f, 1, 0,
                        [1.05f, 0, 0.225305f, 0.525f, 0.909327f, 0.225305f, -0.525f, 0.909327f, 0.225305f, -1.05f, 0, 0.225305f, -0.525f, -0.909327f, 0.225305f, 0.525f, -0.909327f, 0.225305f, 0, 0, 0.245305f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.625f, 1, 0,
                        [1.05f, 0, 0.222322f, 0.525f, 0.909327f, 0.222322f, -0.525f, 0.909327f, 0.222322f, -1.05f, 0, 0.222322f, -0.525f, -0.909327f, 0.222322f, 0.525f, -0.909327f, 0.222322f, 0, 0, 0.242322f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.65f, 1, 0,
                        [1.05f, 0, 0.219775f, 0.525f, 0.909327f, 0.219775f, -0.525f, 0.909327f, 0.219775f, -1.05f, 0, 0.219775f, -0.525f, -0.909327f, 0.219775f, 0.525f, -0.909327f, 0.219775f, 0, 0, 0.239775f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.675f, 1, 0,
                        [1.05f, 0, 0.217725f, 0.525f, 0.909327f, 0.217725f, -0.525f, 0.909327f, 0.217725f, -1.05f, 0, 0.217725f, -0.525f, -0.909327f, 0.217725f, 0.525f, -0.909327f, 0.217725f, 0, 0, 0.237725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.7f, 1, 0,
                        [1.05f, 0, 0.216224f, 0.525f, 0.909327f, 0.216224f, -0.525f, 0.909327f, 0.216224f, -1.05f, 0, 0.216224f, -0.525f, -0.909327f, 0.216224f, 0.525f, -0.909327f, 0.216224f, 0, 0, 0.236224f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.725f, 1, 0,
                        [1.05f, 0, 0.215308f, 0.525f, 0.909327f, 0.215308f, -0.525f, 0.909327f, 0.215308f, -1.05f, 0, 0.215308f, -0.525f, -0.909327f, 0.215308f, 0.525f, -0.909327f, 0.215308f, 0, 0, 0.235308f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.75f, 1, 0,
                        [1.05f, 0, 0.215f, 0.525f, 0.909327f, 0.215f, -0.525f, 0.909327f, 0.215f, -1.05f, 0, 0.215f, -0.525f, -0.909327f, 0.215f, 0.525f, -0.909327f, 0.215f, 0, 0, 0.235f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.775f, 1, 0,
                        [1.05f, 0, 0.215308f, 0.525f, 0.909327f, 0.215308f, -0.525f, 0.909327f, 0.215308f, -1.05f, 0, 0.215308f, -0.525f, -0.909327f, 0.215308f, 0.525f, -0.909327f, 0.215308f, 0, 0, 0.235308f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.8f, 1, 0,
                        [1.05f, 0, 0.216224f, 0.525f, 0.909327f, 0.216224f, -0.525f, 0.909327f, 0.216224f, -1.05f, 0, 0.216224f, -0.525f, -0.909327f, 0.216224f, 0.525f, -0.909327f, 0.216224f, 0, 0, 0.236224f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.825f, 1, 0,
                        [1.05f, 0, 0.217725f, 0.525f, 0.909327f, 0.217725f, -0.525f, 0.909327f, 0.217725f, -1.05f, 0, 0.217725f, -0.525f, -0.909327f, 0.217725f, 0.525f, -0.909327f, 0.217725f, 0, 0, 0.237725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.85f, 1, 0,
                        [1.05f, 0, 0.219775f, 0.525f, 0.909327f, 0.219775f, -0.525f, 0.909327f, 0.219775f, -1.05f, 0, 0.219775f, -0.525f, -0.909327f, 0.219775f, 0.525f, -0.909327f, 0.219775f, 0, 0, 0.239775f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.875f, 1, 0,
                        [1.05f, 0, 0.222322f, 0.525f, 0.909327f, 0.222322f, -0.525f, 0.909327f, 0.222322f, -1.05f, 0, 0.222322f, -0.525f, -0.909327f, 0.222322f, 0.525f, -0.909327f, 0.222322f, 0, 0, 0.242322f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.9f, 1, 0,
                        [1.05f, 0, 0.225305f, 0.525f, 0.909327f, 0.225305f, -0.525f, 0.909327f, 0.225305f, -1.05f, 0, 0.225305f, -0.525f, -0.909327f, 0.225305f, 0.525f, -0.909327f, 0.225305f, 0, 0, 0.245305f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.925f, 1, 0,
                        [1.05f, 0, 0.22865f, 0.525f, 0.909327f, 0.22865f, -0.525f, 0.909327f, 0.22865f, -1.05f, 0, 0.22865f, -0.525f, -0.909327f, 0.22865f, 0.525f, -0.909327f, 0.22865f, 0, 0, 0.24865f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.95f, 1, 0,
                        [1.05f, 0, 0.232275f, 0.525f, 0.909327f, 0.232275f, -0.525f, 0.909327f, 0.232275f, -1.05f, 0, 0.232275f, -0.525f, -0.909327f, 0.232275f, 0.525f, -0.909327f, 0.232275f, 0, 0, 0.252275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.975f, 1, 0,
                        [1.05f, 0, 0.236089f, 0.525f, 0.909327f, 0.236089f, -0.525f, 0.909327f, 0.236089f, -1.05f, 0, 0.236089f, -0.525f, -0.909327f, 0.236089f, 0.525f, -0.909327f, 0.236089f, 0, 0, 0.256089f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription RejuvenationGround() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeBloom",
                Parameters = [
                    new() { Id = "leaves", Values = [6] },
                    new() { Id = "radius", Values = [2.5f] },
                    new() { Id = "height", Values = [0.5f] }
                ]
            },
            Changes = ["transform", "motion", "ground"]
        },
        ConformToGround = true,
        Id = "rejuvenation_ground",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() {
                Roles = ["support.surface"],
                Id = "leaf_0",
                Surface = "living_leaf",
                Pivot = [1.05f, 0, 0.24f],
                Control = "leaf_0"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_1",
                Surface = "living_leaf",
                Pivot = [0.525f, 0.9093267f, 0.24f],
                Control = "leaf_1"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_2",
                Surface = "living_leaf",
                Pivot = [-0.525f, 0.9093267f, 0.24f],
                Control = "leaf_2"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_3",
                Surface = "living_leaf",
                Pivot = [-1.05f, 1.2858791e-16f, 0.24f],
                Control = "leaf_3"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_4",
                Surface = "living_leaf",
                Pivot = [-0.525f, -0.9093267f, 0.24f],
                Control = "leaf_4"
            },
            new() {
                Roles = ["support.surface"],
                Id = "leaf_5",
                Surface = "living_leaf",
                Pivot = [0.525f, -0.9093267f, 0.24f],
                Control = "leaf_5"
            },
            new() {
                Roles = ["support.surface"],
                Id = "heart",
                Surface = "living_sap",
                Pivot = [0, 0, 0.26f],
                Control = "heart"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_0",
                Surface = "living_sap",
                Pivot = [1.05f, 0, 0.24f],
                Control = "leaf_0"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_1",
                Surface = "living_sap",
                Pivot = [0.525f, 0.9093267f, 0.24f],
                Control = "leaf_1"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_2",
                Surface = "living_sap",
                Pivot = [-0.525f, 0.9093267f, 0.24f],
                Control = "leaf_2"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_3",
                Surface = "living_sap",
                Pivot = [-1.05f, 1.2858791e-16f, 0.24f],
                Control = "leaf_3"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_4",
                Surface = "living_sap",
                Pivot = [-0.525f, -0.9093267f, 0.24f],
                Control = "leaf_4"
            },
            new() {
                Roles = ["support.surface"],
                Id = "sap_5",
                Surface = "living_sap",
                Pivot = [0.525f, -0.9093267f, 0.24f],
                Control = "leaf_5"
            },
            new() {
                Roles = ["support.surface"],
                Id = "ground",
                Surface = "restoration_jade",
                Pivot = [0, 0, 0],
                Control = "ground"
            }
        ],
        Anchors = [],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            new() {
                Id = "ground",
                Part = 13,
                A = [0, 0, 0.11f],
                AControl = "ground",
                Sector = new() { Radius = 2.5f, Angle = 360, Direction = 0, HalfThickness = 0.14f }
            }
        ],
        Controls = [
            new() {
                Id = "leaf_0",
                Parent = "",
                Position = [1.05f, 0, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.35f, -0.204894f, 0.096003f],
                Maximum = [2.39f, 0.395106f, 0.22f]
            },
            new() {
                Id = "leaf_1",
                Parent = "",
                Position = [0.525f, 0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.134531f, 0.303109f, 0.096003f],
                Maximum = [1.259291f, 2.041534f, 0.22f]
            },
            new() {
                Id = "leaf_2",
                Parent = "",
                Position = [-0.525f, 0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.182375f, 0.301725f, 0.096003f],
                Maximum = [-0.162066f, 2.09919f, 0.22f]
            },
            new() {
                Id = "leaf_3",
                Parent = "",
                Position = [-1.05f, 1.2858791e-16f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.39f, -0.395106f, 0.096003f],
                Maximum = [-0.35f, 0.204894f, 0.22f]
            },
            new() {
                Id = "leaf_4",
                Parent = "",
                Position = [-0.525f, -0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.259291f, -2.041534f, 0.096003f],
                Maximum = [-0.134531f, -0.303109f, 0.22f]
            },
            new() {
                Id = "leaf_5",
                Parent = "",
                Position = [0.525f, -0.9093267f, 0.24f],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.162066f, -2.09919f, 0.096003f],
                Maximum = [1.182375f, -0.301725f, 0.22f]
            },
            new() {
                Id = "heart",
                Parent = "",
                Position = [0, 0, 0.26f],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.28f, -0.28f, 0.0312f],
                Maximum = [0.28f, 0.28f, 0.2888f]
            },
            new() {
                Id = "ground",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-2.5f, -2.5f, 0.03f],
                Maximum = [2.5f, 2.5f, 0.13f]
            }
        ],
        Motions = [
            new() {
                Id = "run",
                Duration = 1,
                Loop = true,
                Keys = [
                    Key(0, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f, 0, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.025f, 1, 0,
                        [1.05f, 0, 0.243911f, 0.525f, 0.909327f, 0.243911f, -0.525f, 0.909327f, 0.243911f, -1.05f, 0, 0.243911f, -0.525f, -0.909327f, 0.243911f, 0.525f, -0.909327f, 0.243911f, 0, 0, 0.263911f, 0, 0, 0.003911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.05f, 1, 0,
                        [1.05f, 0, 0.247725f, 0.525f, 0.909327f, 0.247725f, -0.525f, 0.909327f, 0.247725f, -1.05f, 0, 0.247725f, -0.525f, -0.909327f, 0.247725f, 0.525f, -0.909327f, 0.247725f, 0, 0, 0.267725f, 0, 0, 0.007725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.075f, 1, 0,
                        [1.05f, 0, 0.25135f, 0.525f, 0.909327f, 0.25135f, -0.525f, 0.909327f, 0.25135f, -1.05f, 0, 0.25135f, -0.525f, -0.909327f, 0.25135f, 0.525f, -0.909327f, 0.25135f, 0, 0, 0.27135f, 0, 0, 0.01135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1f, 1, 0,
                        [1.05f, 0, 0.254695f, 0.525f, 0.909327f, 0.254695f, -0.525f, 0.909327f, 0.254695f, -1.05f, 0, 0.254695f, -0.525f, -0.909327f, 0.254695f, 0.525f, -0.909327f, 0.254695f, 0, 0, 0.274695f, 0, 0, 0.014695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.125f, 1, 0,
                        [1.05f, 0, 0.257678f, 0.525f, 0.909327f, 0.257678f, -0.525f, 0.909327f, 0.257678f, -1.05f, 0, 0.257678f, -0.525f, -0.909327f, 0.257678f, 0.525f, -0.909327f, 0.257678f, 0, 0, 0.277678f, 0, 0, 0.017678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.15f, 1, 0,
                        [1.05f, 0, 0.260225f, 0.525f, 0.909327f, 0.260225f, -0.525f, 0.909327f, 0.260225f, -1.05f, 0, 0.260225f, -0.525f, -0.909327f, 0.260225f, 0.525f, -0.909327f, 0.260225f, 0, 0, 0.280225f, 0, 0, 0.020225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.175f, 1, 0,
                        [1.05f, 0, 0.262275f, 0.525f, 0.909327f, 0.262275f, -0.525f, 0.909327f, 0.262275f, -1.05f, 0, 0.262275f, -0.525f, -0.909327f, 0.262275f, 0.525f, -0.909327f, 0.262275f, 0, 0, 0.282275f, 0, 0, 0.022275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.2f, 1, 0,
                        [1.05f, 0, 0.263776f, 0.525f, 0.909327f, 0.263776f, -0.525f, 0.909327f, 0.263776f, -1.05f, 0, 0.263776f, -0.525f, -0.909327f, 0.263776f, 0.525f, -0.909327f, 0.263776f, 0, 0, 0.283776f, 0, 0, 0.023776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.225f, 1, 0,
                        [1.05f, 0, 0.264692f, 0.525f, 0.909327f, 0.264692f, -0.525f, 0.909327f, 0.264692f, -1.05f, 0, 0.264692f, -0.525f, -0.909327f, 0.264692f, 0.525f, -0.909327f, 0.264692f, 0, 0, 0.284692f, 0, 0, 0.024692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.25f, 1, 0,
                        [1.05f, 0, 0.265f, 0.525f, 0.909327f, 0.265f, -0.525f, 0.909327f, 0.265f, -1.05f, 0, 0.265f, -0.525f, -0.909327f, 0.265f, 0.525f, -0.909327f, 0.265f, 0, 0, 0.285f, 0, 0, 0.025f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.275f, 1, 0,
                        [1.05f, 0, 0.264692f, 0.525f, 0.909327f, 0.264692f, -0.525f, 0.909327f, 0.264692f, -1.05f, 0, 0.264692f, -0.525f, -0.909327f, 0.264692f, 0.525f, -0.909327f, 0.264692f, 0, 0, 0.284692f, 0, 0, 0.024692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.3f, 1, 0,
                        [1.05f, 0, 0.263776f, 0.525f, 0.909327f, 0.263776f, -0.525f, 0.909327f, 0.263776f, -1.05f, 0, 0.263776f, -0.525f, -0.909327f, 0.263776f, 0.525f, -0.909327f, 0.263776f, 0, 0, 0.283776f, 0, 0, 0.023776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.325f, 1, 0,
                        [1.05f, 0, 0.262275f, 0.525f, 0.909327f, 0.262275f, -0.525f, 0.909327f, 0.262275f, -1.05f, 0, 0.262275f, -0.525f, -0.909327f, 0.262275f, 0.525f, -0.909327f, 0.262275f, 0, 0, 0.282275f, 0, 0, 0.022275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.35f, 1, 0,
                        [1.05f, 0, 0.260225f, 0.525f, 0.909327f, 0.260225f, -0.525f, 0.909327f, 0.260225f, -1.05f, 0, 0.260225f, -0.525f, -0.909327f, 0.260225f, 0.525f, -0.909327f, 0.260225f, 0, 0, 0.280225f, 0, 0, 0.020225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.375f, 1, 0,
                        [1.05f, 0, 0.257678f, 0.525f, 0.909327f, 0.257678f, -0.525f, 0.909327f, 0.257678f, -1.05f, 0, 0.257678f, -0.525f, -0.909327f, 0.257678f, 0.525f, -0.909327f, 0.257678f, 0, 0, 0.277678f, 0, 0, 0.017678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.4f, 1, 0,
                        [1.05f, 0, 0.254695f, 0.525f, 0.909327f, 0.254695f, -0.525f, 0.909327f, 0.254695f, -1.05f, 0, 0.254695f, -0.525f, -0.909327f, 0.254695f, 0.525f, -0.909327f, 0.254695f, 0, 0, 0.274695f, 0, 0, 0.014695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.425f, 1, 0,
                        [1.05f, 0, 0.25135f, 0.525f, 0.909327f, 0.25135f, -0.525f, 0.909327f, 0.25135f, -1.05f, 0, 0.25135f, -0.525f, -0.909327f, 0.25135f, 0.525f, -0.909327f, 0.25135f, 0, 0, 0.27135f, 0, 0, 0.01135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.45f, 1, 0,
                        [1.05f, 0, 0.247725f, 0.525f, 0.909327f, 0.247725f, -0.525f, 0.909327f, 0.247725f, -1.05f, 0, 0.247725f, -0.525f, -0.909327f, 0.247725f, 0.525f, -0.909327f, 0.247725f, 0, 0, 0.267725f, 0, 0, 0.007725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.475f, 1, 0,
                        [1.05f, 0, 0.243911f, 0.525f, 0.909327f, 0.243911f, -0.525f, 0.909327f, 0.243911f, -1.05f, 0, 0.243911f, -0.525f, -0.909327f, 0.243911f, 0.525f, -0.909327f, 0.243911f, 0, 0, 0.263911f, 0, 0, 0.003911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.5f, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f, 0, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.525f, 1, 0,
                        [1.05f, 0, 0.236089f, 0.525f, 0.909327f, 0.236089f, -0.525f, 0.909327f, 0.236089f, -1.05f, 0, 0.236089f, -0.525f, -0.909327f, 0.236089f, 0.525f, -0.909327f, 0.236089f, 0, 0, 0.256089f, 0, 0, -0.003911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.55f, 1, 0,
                        [1.05f, 0, 0.232275f, 0.525f, 0.909327f, 0.232275f, -0.525f, 0.909327f, 0.232275f, -1.05f, 0, 0.232275f, -0.525f, -0.909327f, 0.232275f, 0.525f, -0.909327f, 0.232275f, 0, 0, 0.252275f, 0, 0, -0.007725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.575f, 1, 0,
                        [1.05f, 0, 0.22865f, 0.525f, 0.909327f, 0.22865f, -0.525f, 0.909327f, 0.22865f, -1.05f, 0, 0.22865f, -0.525f, -0.909327f, 0.22865f, 0.525f, -0.909327f, 0.22865f, 0, 0, 0.24865f, 0, 0, -0.01135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.6f, 1, 0,
                        [1.05f, 0, 0.225305f, 0.525f, 0.909327f, 0.225305f, -0.525f, 0.909327f, 0.225305f, -1.05f, 0, 0.225305f, -0.525f, -0.909327f, 0.225305f, 0.525f, -0.909327f, 0.225305f, 0, 0, 0.245305f, 0, 0, -0.014695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.625f, 1, 0,
                        [1.05f, 0, 0.222322f, 0.525f, 0.909327f, 0.222322f, -0.525f, 0.909327f, 0.222322f, -1.05f, 0, 0.222322f, -0.525f, -0.909327f, 0.222322f, 0.525f, -0.909327f, 0.222322f, 0, 0, 0.242322f, 0, 0, -0.017678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.65f, 1, 0,
                        [1.05f, 0, 0.219775f, 0.525f, 0.909327f, 0.219775f, -0.525f, 0.909327f, 0.219775f, -1.05f, 0, 0.219775f, -0.525f, -0.909327f, 0.219775f, 0.525f, -0.909327f, 0.219775f, 0, 0, 0.239775f, 0, 0, -0.020225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.675f, 1, 0,
                        [1.05f, 0, 0.217725f, 0.525f, 0.909327f, 0.217725f, -0.525f, 0.909327f, 0.217725f, -1.05f, 0, 0.217725f, -0.525f, -0.909327f, 0.217725f, 0.525f, -0.909327f, 0.217725f, 0, 0, 0.237725f, 0, 0, -0.022275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.7f, 1, 0,
                        [1.05f, 0, 0.216224f, 0.525f, 0.909327f, 0.216224f, -0.525f, 0.909327f, 0.216224f, -1.05f, 0, 0.216224f, -0.525f, -0.909327f, 0.216224f, 0.525f, -0.909327f, 0.216224f, 0, 0, 0.236224f, 0, 0, -0.023776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.725f, 1, 0,
                        [1.05f, 0, 0.215308f, 0.525f, 0.909327f, 0.215308f, -0.525f, 0.909327f, 0.215308f, -1.05f, 0, 0.215308f, -0.525f, -0.909327f, 0.215308f, 0.525f, -0.909327f, 0.215308f, 0, 0, 0.235308f, 0, 0, -0.024692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.75f, 1, 0,
                        [1.05f, 0, 0.215f, 0.525f, 0.909327f, 0.215f, -0.525f, 0.909327f, 0.215f, -1.05f, 0, 0.215f, -0.525f, -0.909327f, 0.215f, 0.525f, -0.909327f, 0.215f, 0, 0, 0.235f, 0, 0, -0.025f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.775f, 1, 0,
                        [1.05f, 0, 0.215308f, 0.525f, 0.909327f, 0.215308f, -0.525f, 0.909327f, 0.215308f, -1.05f, 0, 0.215308f, -0.525f, -0.909327f, 0.215308f, 0.525f, -0.909327f, 0.215308f, 0, 0, 0.235308f, 0, 0, -0.024692f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.8f, 1, 0,
                        [1.05f, 0, 0.216224f, 0.525f, 0.909327f, 0.216224f, -0.525f, 0.909327f, 0.216224f, -1.05f, 0, 0.216224f, -0.525f, -0.909327f, 0.216224f, 0.525f, -0.909327f, 0.216224f, 0, 0, 0.236224f, 0, 0, -0.023776f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.825f, 1, 0,
                        [1.05f, 0, 0.217725f, 0.525f, 0.909327f, 0.217725f, -0.525f, 0.909327f, 0.217725f, -1.05f, 0, 0.217725f, -0.525f, -0.909327f, 0.217725f, 0.525f, -0.909327f, 0.217725f, 0, 0, 0.237725f, 0, 0, -0.022275f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.85f, 1, 0,
                        [1.05f, 0, 0.219775f, 0.525f, 0.909327f, 0.219775f, -0.525f, 0.909327f, 0.219775f, -1.05f, 0, 0.219775f, -0.525f, -0.909327f, 0.219775f, 0.525f, -0.909327f, 0.219775f, 0, 0, 0.239775f, 0, 0, -0.020225f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.875f, 1, 0,
                        [1.05f, 0, 0.222322f, 0.525f, 0.909327f, 0.222322f, -0.525f, 0.909327f, 0.222322f, -1.05f, 0, 0.222322f, -0.525f, -0.909327f, 0.222322f, 0.525f, -0.909327f, 0.222322f, 0, 0, 0.242322f, 0, 0, -0.017678f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.9f, 1, 0,
                        [1.05f, 0, 0.225305f, 0.525f, 0.909327f, 0.225305f, -0.525f, 0.909327f, 0.225305f, -1.05f, 0, 0.225305f, -0.525f, -0.909327f, 0.225305f, 0.525f, -0.909327f, 0.225305f, 0, 0, 0.245305f, 0, 0, -0.014695f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.925f, 1, 0,
                        [1.05f, 0, 0.22865f, 0.525f, 0.909327f, 0.22865f, -0.525f, 0.909327f, 0.22865f, -1.05f, 0, 0.22865f, -0.525f, -0.909327f, 0.22865f, 0.525f, -0.909327f, 0.22865f, 0, 0, 0.24865f, 0, 0, -0.01135f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.95f, 1, 0,
                        [1.05f, 0, 0.232275f, 0.525f, 0.909327f, 0.232275f, -0.525f, 0.909327f, 0.232275f, -1.05f, 0, 0.232275f, -0.525f, -0.909327f, 0.232275f, 0.525f, -0.909327f, 0.232275f, 0, 0, 0.252275f, 0, 0, -0.007725f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.975f, 1, 0,
                        [1.05f, 0, 0.236089f, 0.525f, 0.909327f, 0.236089f, -0.525f, 0.909327f, 0.236089f, -1.05f, 0, 0.236089f, -0.525f, -0.909327f, 0.236089f, 0.525f, -0.909327f, 0.236089f, 0, 0, 0.256089f, 0, 0, -0.003911f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(1, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f, 0, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            },
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0,
                        [1.05f, 0, 0.24f, 0.525f, 0.909327f, 0.24f, -0.525f, 0.909327f, 0.24f, -1.05f, 0, 0.24f, -0.525f, -0.909327f, 0.24f, 0.525f, -0.909327f, 0.24f, 0, 0, 0.26f, 0, 0, 0],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f,
                        [1.044313f, 0, 0.234583f, 0.522156f, 0.904401f, 0.234583f, -0.522156f, 0.904401f, 0.234583f, -1.044313f, 0, 0.234583f, -0.522156f, -0.904401f, 0.234583f, 0.522156f, -0.904401f, 0.234583f, 0, 0, 0.254583f, 0, 0, -0.005417f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f,
                        [1.038625f, 0, 0.229167f, 0.519312f, 0.899476f, 0.229167f, -0.519312f, 0.899476f, 0.229167f, -1.038625f, 0, 0.229167f, -0.519312f, -0.899476f, 0.229167f, 0.519312f, -0.899476f, 0.229167f, 0, 0, 0.249167f, 0, 0, -0.010833f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f,
                        [1.032938f, 0, 0.22375f, 0.516469f, 0.89455f, 0.22375f, -0.516469f, 0.89455f, 0.22375f, -1.032938f, 0, 0.22375f, -0.516469f, -0.89455f, 0.22375f, 0.516469f, -0.89455f, 0.22375f, 0, 0, 0.24375f, 0, 0, -0.01625f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f,
                        [1.02725f, 0, 0.218333f, 0.513625f, 0.889625f, 0.218333f, -0.513625f, 0.889625f, 0.218333f, -1.02725f, 0, 0.218333f, -0.513625f, -0.889625f, 0.218333f, 0.513625f, -0.889625f, 0.218333f, 0, 0, 0.238333f, 0, 0, -0.021667f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f,
                        [1.021562f, 0, 0.212917f, 0.510781f, 0.884699f, 0.212917f, -0.510781f, 0.884699f, 0.212917f, -1.021562f, 0, 0.212917f, -0.510781f, -0.884699f, 0.212917f, 0.510781f, -0.884699f, 0.212917f, 0, 0, 0.232917f, 0, 0, -0.027083f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f,
                        [1.015875f, 0, 0.2075f, 0.507938f, 0.879774f, 0.2075f, -0.507937f, 0.879774f, 0.2075f, -1.015875f, 0, 0.2075f, -0.507938f, -0.879774f, 0.2075f, 0.507938f, -0.879774f, 0.2075f, 0, 0, 0.2275f, 0, 0, -0.0325f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f,
                        [1.010188f, 0, 0.202083f, 0.505094f, 0.874848f, 0.202083f, -0.505094f, 0.874848f, 0.202083f, -1.010188f, 0, 0.202083f, -0.505094f, -0.874848f, 0.202083f, 0.505094f, -0.874848f, 0.202083f, 0, 0, 0.222083f, 0, 0, -0.037917f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f,
                        [1.0045f, 0, 0.196667f, 0.50225f, 0.869922f, 0.196667f, -0.50225f, 0.869922f, 0.196667f, -1.0045f, 0, 0.196667f, -0.50225f, -0.869922f, 0.196667f, 0.50225f, -0.869922f, 0.196667f, 0, 0, 0.216667f, 0, 0, -0.043333f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f,
                        [0.998813f, 0, 0.19125f, 0.499406f, 0.864997f, 0.19125f, -0.499406f, 0.864997f, 0.19125f, -0.998813f, 0, 0.19125f, -0.499406f, -0.864997f, 0.19125f, 0.499406f, -0.864997f, 0.19125f, 0, 0, 0.21125f, 0, 0, -0.04875f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f,
                        [0.993125f, 0, 0.185833f, 0.496563f, 0.860072f, 0.185833f, -0.496563f, 0.860072f, 0.185833f, -0.993125f, 0, 0.185833f, -0.496563f, -0.860072f, 0.185833f, 0.496563f, -0.860072f, 0.185833f, 0, 0, 0.205833f, 0, 0, -0.054167f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f,
                        [0.987437f, 0, 0.180417f, 0.493719f, 0.855146f, 0.180417f, -0.493719f, 0.855146f, 0.180417f, -0.987437f, 0, 0.180417f, -0.493719f, -0.855146f, 0.180417f, 0.493719f, -0.855146f, 0.180417f, 0, 0, 0.200417f, 0, 0, -0.059583f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.25f, 1, 1,
                        [0.98175f, 0, 0.175f, 0.490875f, 0.85022f, 0.175f, -0.490875f, 0.85022f, 0.175f, -0.98175f, 0, 0.175f, -0.490875f, -0.85022f, 0.175f, 0.490875f, -0.85022f, 0.175f, 0, 0, 0.195f, 0, 0, -0.065f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
