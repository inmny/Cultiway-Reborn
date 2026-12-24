namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription WaterArrow() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeWaterProjectileForms",
                Parameters = [
                    new() { Id = "variant", Values = [0] },
                    new() { Id = "length", Values = [2.71f] },
                    new() { Id = "span", Values = [0.76f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "water_arrow",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "water_shaft",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "flow_vanes",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 2.44f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.18f], [0, 0, 1.23f], 0.07f, "root", "root"),
            Strike("core_1", 0, [0, 0, 1.43f], [0, 0, 1.86f], 0.11f, "root", "root"),
            Strike("core_2", 0, [0, 0, 1.9f], [0, 0, 2.2f], 0.04f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.38f, -0.162f, -0.42f],
                Maximum = [0.38f, 0.162f, 2.44f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.016666f, -0.005f], [0.007083f, 0, 0, 0.999975f]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.033334f, -0.01f], [0.014166f, 0, 0, 0.9999f]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.05f, -0.015f], [0.021248f, 0, 0, 0.999774f]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.066666f, -0.02f], [0.028329f, 0, 0, 0.999599f]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.083334f, -0.025f], [0.035409f, 0, 0, 0.999373f]),
                    Key(0.125f, 1, 0.5f, [0, -0.1f, -0.03f], [0.042487f, 0, 0, 0.999097f]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.116666f, -0.035f], [0.049563f, 0, 0, 0.998771f]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.133334f, -0.04f], [0.056636f, 0, 0, 0.998395f]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.15f, -0.045f], [0.063707f, 0, 0, 0.997969f]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.166666f, -0.05f], [0.070774f, 0, 0, 0.997492f]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.183334f, -0.055f], [0.077838f, 0, 0, 0.996966f]),
                    Key(0.25f, 1, 1, [0, -0.2f, -0.06f], [0.084898f, 0, 0, 0.99639f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WaterBlade() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeWaterProjectileForms",
                Parameters = [
                    new() { Id = "variant", Values = [0] },
                    new() { Id = "span", Values = [3.6f] },
                    new() { Id = "depth", Values = [0.35f] },
                    new() { Id = "thickness", Values = [0.17f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "water_blade",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "sheet",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.edge"],
                Id = "rolled_lip",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("edge_0", 0, [-1.62f, 0, -0.073746145f], [-1.4175f, 0, 0.045096934f], 0.044303026f, "root", "root"),
            Strike("edge_1", 0, [-1.4175f, 0, 0.045096934f], [-1.215f, 0, 0.17297147f], 0.06713426f, "root", "root"),
            Strike("edge_2", 0, [-1.215f, 0, 0.17297147f], [-1.0125f, 0, 0.2793611f], 0.08331441f, "root", "root"),
            Strike("edge_3", 0, [-1.0125f, 0, 0.2793611f], [-0.81f, 0, 0.3401484f], 0.09551247f, "root", "root"),
            Strike("edge_4", 0, [-0.81f, 0, 0.3401484f], [-0.6075f, 0, 0.3602977f], 0.10476583f, "root", "root"),
            Strike("edge_5", 0, [-0.6075f, 0, 0.3602977f], [-0.405f, 0, 0.36918613f], 0.11160125f, "root", "root"),
            Strike("edge_6", 0, [-0.405f, 0, 0.36918613f], [-0.2025f, 0, 0.3929738f], 0.1163172f, "root", "root"),
            Strike("edge_7", 0, [-0.2025f, 0, 0.3929738f], [0, 0, 0.43f], 0.11908643f, "root", "root"),
            Strike("edge_8", 0, [0, 0, 0.43f], [0.2025f, 0, 0.45234492f], 0.11908643f, "root", "root"),
            Strike("edge_9", 0, [0.2025f, 0, 0.45234492f], [0.405f, 0, 0.43208888f], 0.1163172f, "root", "root"),
            Strike("edge_10", 0, [0.405f, 0, 0.43208888f], [0.6075f, 0, 0.36757106f], 0.11160125f, "root", "root"),
            Strike("edge_11", 0, [0.6075f, 0, 0.36757106f], [0.81f, 0, 0.28495163f], 0.10476583f, "root", "root"),
            Strike("edge_12", 0, [0.81f, 0, 0.28495163f], [1.0125f, 0, 0.21360767f], 0.09551247f, "root", "root"),
            Strike("edge_13", 0, [1.0125f, 0, 0.21360767f], [1.215f, 0, 0.15850353f], 0.08331441f, "root", "root"),
            Strike("edge_14", 0, [1.215f, 0, 0.15850353f], [1.4175f, 0, 0.095521815f], 0.06713426f, "root", "root"),
            Strike("edge_15", 0, [1.4175f, 0, 0.095521815f], [1.62f, 0, -0.0058538564f], 0.044303026f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-1.803404f, -0.167417f, -0.383523f],
                Maximum = [1.804642f, 0.211653f, 0.799211f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.016666f, -0.005f], [0.007083f, 0, 0, 0.999975f]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.033334f, -0.01f], [0.014166f, 0, 0, 0.9999f]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.05f, -0.015f], [0.021248f, 0, 0, 0.999774f]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.066666f, -0.02f], [0.028329f, 0, 0, 0.999599f]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.083334f, -0.025f], [0.035409f, 0, 0, 0.999373f]),
                    Key(0.125f, 1, 0.5f, [0, -0.1f, -0.03f], [0.042487f, 0, 0, 0.999097f]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.116666f, -0.035f], [0.049563f, 0, 0, 0.998771f]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.133334f, -0.04f], [0.056636f, 0, 0, 0.998395f]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.15f, -0.045f], [0.063707f, 0, 0, 0.997969f]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.166666f, -0.05f], [0.070774f, 0, 0, 0.997492f]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.183334f, -0.055f], [0.077838f, 0, 0, 0.996966f]),
                    Key(0.25f, 1, 1, [0, -0.2f, -0.06f], [0.084898f, 0, 0, 0.99639f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WaterOrb() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeWaterProjectileForms",
                Parameters = [
                    new() { Id = "variant", Values = [0] },
                    new() { Id = "radius", Values = [0.49f] },
                    new() { Id = "rolls", Values = [1.06f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "water_orb",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "drop",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "wrapped_lip",
                Surface = "tidal_water",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, -0.1f], [0, 0, 0.13f], 0.305f, "root", "root"),
            Strike("core_1", 1, [0.30662355f, 0.22925678f, -0.28777778f], [0.27130353f, 0.2738228f, -0.27222222f], 0.03959599f, "root", "root"),
            Strike("core_2", 1, [0.27130353f, 0.2738228f, -0.27222222f], [0.22950391f, 0.31294414f, -0.25666666f], 0.04458509f, "root", "root"),
            Strike("core_3", 1, [0.22950391f, 0.31294414f, -0.25666666f], [0.18206461f, 0.3456787f, -0.24111111f], 0.049095534f, "root", "root"),
            Strike("core_4", 1, [0.18206461f, 0.3456787f, -0.24111111f], [0.12996249f, 0.37121406f, -0.22555555f], 0.053207003f, "root", "root"),
            Strike("core_5", 1, [0.12996249f, 0.37121406f, -0.22555555f], [0.07429126f, 0.38888747f, -0.21f], 0.056969963f, "root", "root"),
            Strike("core_6", 1, [0.07429126f, 0.38888747f, -0.21f], [0.016238574f, 0.39820236f, -0.19444445f], 0.0604181f, "root", "root"),
            Strike("core_7", 1, [0.016238574f, 0.39820236f, -0.19444445f], [-0.04293927f, 0.39884192f, -0.17888889f], 0.06357471f, "root", "root"),
            Strike("core_8", 1, [-0.04293927f, 0.39884192f, -0.17888889f], [-0.10194456f, 0.3906782f, -0.16333333f], 0.06645633f, "root", "root"),
            Strike("core_9", 1, [-0.10194456f, 0.3906782f, -0.16333333f], [-0.15946658f, 0.3737776f, -0.14777778f], 0.06907491f, "root", "root"),
            Strike("core_10", 1, [-0.15946658f, 0.3737776f, -0.14777778f], [-0.21421076f, 0.34840184f, -0.13222222f], 0.07143918f, "root", "root"),
            Strike("core_11", 1, [-0.21421076f, 0.34840184f, -0.13222222f], [-0.26492774f, 0.31500453f, -0.11666667f], 0.07355556f, "root", "root"),
            Strike("core_12", 1, [-0.26492774f, 0.31500453f, -0.11666667f], [-0.3104419f, 0.27422348f, -0.101111114f], 0.07542881f, "root", "root"),
            Strike("core_13", 1, [-0.3104419f, 0.27422348f, -0.101111114f], [-0.34967846f, 0.22686881f, -0.08555555f], 0.07706248f, "root", "root"),
            Strike("core_14", 1, [-0.34967846f, 0.22686881f, -0.08555555f], [-0.38168868f, 0.17390703f, -0.07f], 0.07845914f, "root", "root"),
            Strike("core_15", 1, [-0.38168868f, 0.17390703f, -0.07f], [-0.40567282f, 0.11644137f, -0.054444443f], 0.07962072f, "root", "root"),
            Strike("core_16", 1, [-0.40567282f, 0.11644137f, -0.054444443f], [-0.42099944f, 0.055688858f, -0.03888889f], 0.080548584f, "root", "root"),
            Strike("core_17", 1, [-0.42099944f, 0.055688858f, -0.03888889f], [-0.42722192f, -0.0070453906f, -0.023333333f], 0.08124374f, "root", "root"),
            Strike("core_18", 1, [-0.42722192f, -0.0070453906f, -0.023333333f], [-0.4240904f, -0.07039623f, -0.007777778f], 0.08170683f, "root", "root"),
            Strike("core_19", 1, [-0.4240904f, -0.07039623f, -0.007777778f], [-0.41155982f, -0.13296819f, 0.007777778f], 0.081938274f, "root", "root"),
            Strike("core_20", 1, [-0.41155982f, -0.13296819f, 0.007777778f], [-0.38979346f, -0.19336618f, 0.023333333f], 0.08170683f, "root", "root"),
            Strike("core_21", 1, [-0.38979346f, -0.19336618f, 0.023333333f], [-0.35916165f, -0.25022665f, 0.03888889f], 0.08124374f, "root", "root"),
            Strike("core_22", 1, [-0.35916165f, -0.25022665f, 0.03888889f], [-0.32023615f, -0.30224824f, 0.054444443f], 0.080548584f, "root", "root"),
            Strike("core_23", 1, [-0.32023615f, -0.30224824f, 0.054444443f], [-0.27377954f, -0.34822166f, 0.07f], 0.07962072f, "root", "root"),
            Strike("core_24", 1, [-0.27377954f, -0.34822166f, 0.07f], [-0.22073083f, -0.38705748f, 0.08555555f], 0.07845914f, "root", "root"),
            Strike("core_25", 1, [-0.22073083f, -0.38705748f, 0.08555555f], [-0.16218624f, -0.41781205f, 0.101111114f], 0.07706248f, "root", "root"),
            Strike("core_26", 1, [-0.16218624f, -0.41781205f, 0.101111114f], [-0.09937691f, -0.43971f, 0.11666667f], 0.07542881f, "root", "root"),
            Strike("core_27", 1, [-0.09937691f, -0.43971f, 0.11666667f], [-0.033642903f, -0.45216346f, 0.13222222f], 0.07355556f, "root", "root"),
            Strike("core_28", 1, [-0.033642903f, -0.45216346f, 0.13222222f], [0.03359534f, -0.4547875f, 0.14777778f], 0.07143918f, "root", "root"),
            Strike("core_29", 1, [0.03359534f, -0.4547875f, 0.14777778f], [0.10086766f, -0.44741073f, 0.16333333f], 0.06907491f, "root", "root"),
            Strike("core_30", 1, [0.10086766f, -0.44741073f, 0.16333333f], [0.16668637f, -0.43008173f, 0.17888889f], 0.06645633f, "root", "root"),
            Strike("core_31", 1, [0.16668637f, -0.43008173f, 0.17888889f], [0.22957909f, -0.40307036f, 0.19444445f], 0.06357471f, "root", "root"),
            Strike("core_32", 1, [0.22957909f, -0.40307036f, 0.19444445f], [0.28812176f, -0.36686432f, 0.21f], 0.0604181f, "root", "root"),
            Strike("core_33", 1, [0.28812176f, -0.36686432f, 0.21f], [0.34097075f, -0.3221607f, 0.22555555f], 0.056969963f, "root", "root"),
            Strike("core_34", 1, [0.34097075f, -0.3221607f, 0.22555555f], [0.38689366f, -0.2698527f, 0.24111111f], 0.053207003f, "root", "root"),
            Strike("core_35", 1, [0.38689366f, -0.2698527f, 0.24111111f], [0.424798f, -0.21101214f, 0.25666666f], 0.049095534f, "root", "root"),
            Strike("core_36", 1, [0.424798f, -0.21101214f, 0.25666666f], [0.45375693f, -0.1468675f, 0.27222222f], 0.04458509f, "root", "root"),
            Strike("core_37", 1, [0.45375693f, -0.1468675f, 0.27222222f], [0.4730317f, -0.078778274f, 0.28777778f], 0.03959599f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.545808f, -0.558438f, -0.47f],
                Maximum = [0.531369f, 0.495128f, 0.47f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.016666f, -0.005f], [0.007083f, 0, 0, 0.999975f]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.033334f, -0.01f], [0.014166f, 0, 0, 0.9999f]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.05f, -0.015f], [0.021248f, 0, 0, 0.999774f]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.066666f, -0.02f], [0.028329f, 0, 0, 0.999599f]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.083334f, -0.025f], [0.035409f, 0, 0, 0.999373f]),
                    Key(0.125f, 1, 0.5f, [0, -0.1f, -0.03f], [0.042487f, 0, 0, 0.999097f]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.116666f, -0.035f], [0.049563f, 0, 0, 0.998771f]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.133334f, -0.04f], [0.056636f, 0, 0, 0.998395f]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.15f, -0.045f], [0.063707f, 0, 0, 0.997969f]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.166666f, -0.05f], [0.070774f, 0, 0, 0.997492f]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.183334f, -0.055f], [0.077838f, 0, 0, 0.996966f]),
                    Key(0.25f, 1, 1, [0, -0.2f, -0.06f], [0.084898f, 0, 0, 0.99639f])
                ],
                Markers = []
            }
        ],
    };
}
