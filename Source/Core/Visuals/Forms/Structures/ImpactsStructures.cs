namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription ChaosOrb() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "folds", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "chaos_orb",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "entropy_depth",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_0",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_1",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_2",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.05f], [0, 0, 0.05f], 0.3f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.468255f, -0.491428f, -0.5152f],
                Maximum = [0.468255f, 0.491428f, 0.5152f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription EarthBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "contactRadius", Values = [0.9f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "earth_burst",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.974195f, -1.014487f, -0.950049f],
                Maximum = [0.950049f, 0.950049f, 0.950049f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription EntropyBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "contactRadius", Values = [0.9f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "entropy_burst",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "entropy_veil",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.946779f, -0.91f, -0.91f],
                Maximum = [1.030841f, 0.973646f, 0.91f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FallingRock() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "falling_rock",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "boulder",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.25f], [0, 0, 0.28f], 0.51f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.83483f, -0.694607f, -1.024f],
                Maximum = [0.739515f, 0.804737f, 1.024f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FallingTimber() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "falling_timber",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "trunk",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "broken_branch",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.75f], [0.025f, 0, 0.82f], 0.19f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.37f, -0.37f, -1.05f],
                Maximum = [0.819201f, 0.37f, 1.18f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FireBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "contactRadius", Values = [0.9f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "fire_burst",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.954541f, -1.07937f, -0.91f],
                Maximum = [0.91f, 0.91f, 0.91f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription Fireball() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "radius", Values = [0.49f] }, new() { Id = "backFlares", Values = [3] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "fireball",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_0",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_1",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "flare_2",
                Surface = "flame_cast",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0.1f], 0.35f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.49f, -0.49f, -0.86f],
                Maximum = [0.49f, 0.49f, 0.49f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.010833f, -0.005f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.021667f, -0.01f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.0325f, -0.015f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.043333f, -0.02f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.054167f, -0.025f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0.065f, -0.03f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.075833f, -0.035f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.086667f, -0.04f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.0975f, -0.045f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.108333f, -0.05f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.119167f, -0.055f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0.13f, -0.06f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FlameMeteor() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "flame_meteor",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "body",
                Surface = "flame",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "back",
                Surface = "flame",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.28f], [0, 0, 0.36f], 0.42f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.617042f, -0.561508f, -1.55f],
                Maximum = [0.617042f, 0.561508f, 0.925563f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FlameMeteor0() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "shoulders", Values = [3] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "flame_meteor_0",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "crust",
                Surface = "meteor_crust",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "melt",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fire_shoulder_0",
                Surface = "flame_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fire_shoulder_1",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fire_shoulder_2",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.41f], [0, 0, -0.96f], 0.41f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.485767f, -0.512825f, -2.13f],
                Maximum = [0.555964f, 0.468805f, -0.043591f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.010833f, -0.005f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.021667f, -0.01f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.0325f, -0.015f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.043333f, -0.02f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.054167f, -0.025f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0.065f, -0.03f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.075833f, -0.035f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.086667f, -0.04f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.0975f, -0.045f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.108333f, -0.05f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.119167f, -0.055f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0.13f, -0.06f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription FlameMeteorImpact() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "contactRadius", Values = [0.9f] }, new() { Id = "folds", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "flame_meteor_impact",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heat",
                Surface = "meteor_heat",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_0",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_1",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_2",
                Surface = "meteor_crown",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.9f, -0.9f, -0.395951f],
                Maximum = [0.9f, 0.9f, -0.006f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription FlameMeteorImpactMotion() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [
                    new() { Id = "contactRadius", Values = [0.9f] },
                    new() { Id = "folds", Values = [3] },
                    new() { Id = "duration", Values = [0.22f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "flame_meteor_impact_motion",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heat",
                Surface = "meteor_heat",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_0",
                Surface = "meteor_crown",
                Pivot = [0.21596889f, 0.581169f, 0],
                Control = "fold_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_1",
                Surface = "meteor_crown",
                Pivot = [-0.60096925f, -0.15243351f, 0],
                Control = "fold_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_2",
                Surface = "meteor_crown",
                Pivot = [0.33332393f, -0.5227764f, 0],
                Control = "fold_2",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.9f, -0.9f, -0.077f],
                Maximum = [0.9f, 0.9f, -0.006f]
            },
            new() {
                Id = "fold_0",
                Parent = "root",
                Position = [0.21596889f, 0.581169f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.362044f, 0.135318f, -0.325564f],
                Maximum = [0.713873f, 0.866928f, -0.01f]
            },
            new() {
                Id = "fold_1",
                Parent = "root",
                Position = [-0.60096925f, -0.15243351f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.769287f, -0.573979f, -0.395951f],
                Maximum = [-0.366683f, 0.322276f, -0.022089f]
            },
            new() {
                Id = "fold_2",
                Parent = "root",
                Position = [0.33332393f, -0.5227764f, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.089216f, -0.825683f, -0.376455f],
                Maximum = [0.654496f, -0.191755f, -0.01f]
            }
        ],
        Motions = [
            new() {
                Id = "spread",
                Duration = 0.22f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0.33f,
                        [0, 0, 0, 0.118435f, 0.318706f, 0.14f, -0.329564f, -0.083593f, 0.14f, 0.182791f, -0.286684f, 0.14f],
                        [0, 0, 0, 1, 0.312601f, -0.116166f, 0, 0.942755f, -0.081991f, 0.323251f, 0, 0.942755f, -0.281192f, -0.179289f, 0, 0.942755f]),
                    Key(0.01f, 1, 0.264577f,
                        [0, 0, 0, 0.127868f, 0.344092f, 0.126459f, -0.329861f, -0.083668f, 0.139847f, 0.182791f, -0.286684f, 0.14f],
                        [0, 0, 0, 1, 0.276453f, -0.102733f, 0, 0.955521f, -0.081885f, 0.32283f, 0, 0.942908f, -0.281192f, -0.179289f, 0, 0.942755f]),
                    Key(0.02f, 1, 0.129883f,
                        [0, 0, 0, 0.15062f, 0.405317f, 0.093801f, -0.36086f, -0.091531f, 0.123856f, 0.183441f, -0.287705f, 0.139395f],
                        [0, 0, 0, 1, 0.187514f, -0.069682f, 0, 0.979787f, -0.070674f, 0.278631f, 0, 0.957794f, -0.279748f, -0.178368f, 0, 0.943359f]),
                    Key(0.03f, 1, 0.01828f,
                        [0, 0, 0, 0.178367f, 0.479983f, 0.053974f, -0.426604f, -0.108206f, 0.089943f, 0.20314f, -0.3186f, 0.121074f],
                        [0, 0, 0, 1, 0.076704f, -0.028504f, 0, 0.996646f, -0.046392f, 0.1829f, 0, 0.982036f, -0.23563f, -0.150238f, 0, 0.96016f]),
                    Key(0.04f, 1, 0,
                        [0, 0, 0, 0.202784f, 0.545688f, 0.018926f, -0.503929f, -0.12782f, 0.050057f, 0.240825f, -0.377704f, 0.086026f],
                        [0, 0, 0, 1, -0.021766f, 0.008089f, 0, 0.99973f, -0.017238f, 0.06796f, 0, 0.997539f, -0.149362f, -0.095234f, 0, 0.984186f]),
                    Key(0.05f, 1, 0,
                        [0, 0, 0, 0.215547f, 0.580034f, 0.000605f, -0.569673f, -0.144495f, 0.016144f, 0.283649f, -0.444867f, 0.046199f],
                        [0, 0, 0, 1, -0.073213f, 0.027207f, 0, 0.996945f, 0.00776f, -0.030594f, 0, 0.999502f, -0.049381f, -0.031485f, 0, 0.998284f]),
                    Key(0.06f, 1, 0,
                        [0, 0, 0, 0.215969f, 0.581169f, 0, -0.600672f, -0.152358f, 0.000153f, 0.318764f, -0.499941f, 0.013541f],
                        [0, 0, 0, 1, -0.07491f, 0.027837f, 0, 0.996802f, 0.019535f, -0.077017f, 0, 0.996838f, 0.033193f, 0.021164f, 0, 0.999225f]),
                    Key(0.07f, 1, 0,
                        [0, 0, 0, 0.215969f, 0.581169f, 0, -0.600969f, -0.152434f, 0, 0.333324f, -0.522776f, 0],
                        [0, 0, 0, 1, -0.07491f, 0.027837f, 0, 0.996802f, 0.019648f, -0.077462f, 0, 0.996802f, 0.067383f, 0.042964f, 0, 0.996802f]),
                    Key(0.08f, 1, 0.00845f,
                        [0, 0, 0, 0.216132f, 0.581609f, 0.001286f, -0.600969f, -0.152434f, 0, 0.333324f, -0.522776f, 0],
                        [0, 0, 0, 1, -0.072718f, 0.027023f, 0, 0.996986f, 0.019648f, -0.077462f, 0, 0.996802f, 0.067383f, 0.042964f, 0, 0.996802f]),
                    Key(0.09f, 1, 0.040777f,
                        [0, 0, 0, 0.216884f, 0.583632f, 0.007203f, -0.601981f, -0.15269f, 0.002863f, 0.333382f, -0.522868f, 0.000298f],
                        [0, 0, 0, 1, -0.06263f, 0.023274f, 0, 0.997765f, 0.018368f, -0.072416f, 0, 0.997205f, 0.066926f, 0.042672f, 0, 0.996845f]),
                    Key(0.1f, 1, 0.093835f,
                        [0, 0, 0, 0.218155f, 0.587051f, 0.017206f, -0.604799f, -0.153405f, 0.010833f, 0.334362f, -0.524405f, 0.005296f],
                        [0, 0, 0, 1, -0.045561f, 0.016931f, 0, 0.998818f, 0.014803f, -0.058361f, 0, 0.998186f, 0.059264f, 0.037787f, 0, 0.997527f]),
                    Key(0.11f, 1, 0.163919f,
                        [0, 0, 0, 0.219844f, 0.591596f, 0.030501f, -0.609093f, -0.154494f, 0.022981f, 0.336385f, -0.527577f, 0.01561f],
                        [0, 0, 0, 1, -0.022851f, 0.008492f, 0, 0.999703f, 0.009363f, -0.036915f, 0, 0.999275f, 0.043435f, 0.027694f, 0, 0.998672f]),
                    Key(0.12f, 1, 0.24733f,
                        [0, 0, 0, 0.22185f, 0.596996f, 0.046296f, -0.614537f, -0.155875f, 0.03838f, 0.339234f, -0.532046f, 0.030144f],
                        [0, 0, 0, 1, 0.004145f, -0.00154f, 0, 0.99999f, 0.002462f, -0.009706f, 0, 0.99995f, 0.021104f, 0.013456f, 0, 0.999687f]),
                    Key(0.13f, 1, 0.340365f,
                        [0, 0, 0, 0.224074f, 0.602979f, 0.063796f, -0.620801f, -0.157464f, 0.056099f, 0.342697f, -0.537477f, 0.047803f],
                        [0, 0, 0, 1, 0.034051f, -0.012654f, 0, 0.99934f, -0.005482f, 0.021612f, 0, 0.999751f, -0.006046f, -0.003855f, 0, 0.999974f]),
                    Key(0.14f, 1, 0.439322f,
                        [0, 0, 0, 0.226413f, 0.609273f, 0.082208f, -0.627557f, -0.159177f, 0.075212f, 0.346557f, -0.543531f, 0.06749f],
                        [0, 0, 0, 1, 0.065478f, -0.024332f, 0, 0.997557f, -0.014043f, 0.055366f, 0, 0.998367f, -0.036305f, -0.023148f, 0, 0.999073f]),
                    Key(0.15f, 1, 0.540501f,
                        [0, 0, 0, 0.228767f, 0.615608f, 0.10074f, -0.634478f, -0.160933f, 0.094788f, 0.3506f, -0.549871f, 0.088109f],
                        [0, 0, 0, 1, 0.097033f, -0.036059f, 0, 0.994628f, -0.022795f, 0.08987f, 0, 0.995693f, -0.067946f, -0.043323f, 0, 0.996748f]),
                    Key(0.16f, 1, 0.640199f,
                        [0, 0, 0, 0.231036f, 0.621713f, 0.118597f, -0.641234f, -0.162647f, 0.113901f, 0.35461f, -0.556161f, 0.108564f],
                        [0, 0, 0, 1, 0.127336f, -0.047319f, 0, 0.99073f, -0.031311f, 0.123445f, 0, 0.991857f, -0.099239f, -0.063275f, 0, 0.99305f]),
                    Key(0.17f, 1, 0.734715f,
                        [0, 0, 0, 0.233118f, 0.627316f, 0.134987f, -0.647499f, -0.164235f, 0.13162f, 0.358374f, -0.562064f, 0.127757f],
                        [0, 0, 0, 1, 0.15503f, -0.057611f, 0, 0.986228f, -0.039173f, 0.154441f, 0, 0.987225f, -0.128479f, -0.081919f, 0, 0.988323f]),
                    Key(0.18f, 1, 0.820346f,
                        [0, 0, 0, 0.234913f, 0.632146f, 0.149115f, -0.652942f, -0.165616f, 0.147019f, 0.361675f, -0.567241f, 0.144594f],
                        [0, 0, 0, 1, 0.178793f, -0.066442f, 0, 0.981641f, -0.045972f, 0.181246f, 0, 0.982363f, -0.154f, -0.098191f, 0, 0.98318f]),
                    Key(0.19f, 1, 0.893392f,
                        [0, 0, 0, 0.236319f, 0.635932f, 0.160189f, -0.657237f, -0.166706f, 0.159167f, 0.364299f, -0.571357f, 0.157978f],
                        [0, 0, 0, 1, 0.197337f, -0.073333f, 0, 0.977589f, -0.051311f, 0.202294f, 0, 0.97798f, -0.174185f, -0.111061f, 0, 0.97843f]),
                    Key(0.2f, 1, 0.950151f,
                        [0, 0, 0, 0.237237f, 0.638402f, 0.167415f, -0.660054f, -0.16742f, 0.167137f, 0.366031f, -0.574074f, 0.166812f],
                        [0, 0, 0, 1, 0.209395f, -0.077813f, 0, 0.97473f, -0.0548f, 0.21605f, 0, 0.974843f, -0.187451f, -0.11952f, 0, 0.974975f]),
                    Key(0.21f, 1, 0.986921f,
                        [0, 0, 0, 0.237566f, 0.639286f, 0.17f, -0.661066f, -0.167677f, 0.17f, 0.366656f, -0.575054f, 0.17f],
                        [0, 0, 0, 1, 0.213699f, -0.079413f, 0, 0.973666f, -0.056051f, 0.22098f, 0, 0.973666f, -0.192228f, -0.122565f, 0, 0.973666f]),
                    Key(0.22f, 1, 1,
                        [0, 0, 0, 0.237566f, 0.639286f, 0.17f, -0.661066f, -0.167677f, 0.17f, 0.366656f, -0.575054f, 0.17f],
                        [0, 0, 0, 1, 0.213699f, -0.079413f, 0, 0.973666f, -0.056051f, 0.22098f, 0, 0.973666f, -0.192228f, -0.122565f, 0, 0.973666f])
                ],
                Markers = [new() { Id = "spread", At = 0.07f }, new() { Id = "settle", At = 0.1f }]
            }
        ],
    };

    internal static FormDescription Icefall() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "crystals", Values = [4] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "icefall",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "crystal_0",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "crystal_1",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "crystal_2",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "crystal_3",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0.23f, 0, -0.44f], [0.23f, 0, 0.61f], 0.1f, "root", "root"),
            Strike("core_1", 1, [1.4083438e-17f, 0.23f, -0.44f], [1.4083438e-17f, 0.23f, 0.61f], 0.1f, "root", "root"),
            Strike("core_2", 2, [-0.23f, 2.8166876e-17f, -0.44f], [-0.23f, 2.8166876e-17f, 0.61f], 0.1f, "root", "root"),
            Strike("core_3", 3, [-4.2250314e-17f, -0.23f, -0.44f], [-4.2250314e-17f, -0.23f, 0.61f], 0.1f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.484991f, -0.461609f, -0.67f],
                Maximum = [0.445f, 0.479109f, 1.268231f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription LightningBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "contactRadius", Values = [0.9f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "lightning_burst",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "lightning_dense",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.927368f, -1.057744f, -0.91f],
                Maximum = [0.91f, 0.91f, 0.91f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription LightningCharge() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "lobes", Values = [4] }, new() { Id = "duration", Values = [0.58f] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "lightning_charge",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["impact.volume"],
                Id = "heart",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_0",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_3",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_3",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.25f, -0.25f, -0.3f],
                Maximum = [0.25f, 0.25f, 0.3f]
            },
            new() {
                Id = "lobe_0",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0, -0.164545f, -0.125f],
                Maximum = [0.62f, 0.164545f, 0.35f]
            },
            new() {
                Id = "lobe_1",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.573488f, -0.027358f, -0.299179f],
                Maximum = [0.02506f, 0.43946f, 0.119208f]
            },
            new() {
                Id = "lobe_2",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.302521f, -0.806084f, -0.158226f],
                Maximum = [0.143643f, 0.003312f, 0.186226f]
            },
            new() {
                Id = "lobe_3",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.027858f, -0.021353f, -0.123939f],
                Maximum = [0.324667f, 0.543562f, 0.285724f]
            }
        ],
        Motions = [
            new() {
                Id = "gather",
                Duration = 0.58f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0.72f,
                        [0, 0, 0, 1.13f, 0, 0.23f, -0.833255f, 0.763273f, 0.11f, 0.098874f, -1.125666f, -0.01f, 0.687437f, 0.896845f, -0.13f],
                        [0, 0, 0, 1, -0.151022f, 0.333688f, 0.383668f, 0.847728f, -0.100595f, -0.282943f, 0.371445f, 0.878551f, 0.208369f, 0.103915f, 0.356205f, 0.904932f, -0.156722f, 0.049164f, 0.338241f, 0.926614f]),
                    Key(0.024167f, 1, 0.680485f,
                        [0, 0, 0, 1.121695f, 0, 0.22831f, -0.832662f, 0.76273f, 0.109922f, 0.098874f, -1.125666f, -0.01f, 0.687437f, 0.896845f, -0.13f],
                        [0, 0, 0, 1, -0.148928f, 0.331818f, 0.38143f, 0.84984f, -0.100606f, -0.282719f, 0.371221f, 0.878717f, 0.208369f, 0.103915f, 0.356205f, 0.904932f, -0.156722f, 0.049164f, 0.338241f, 0.926614f]),
                    Key(0.048333f, 1, 0.578494f,
                        [0, 0, 0, 1.097935f, 0, 0.223474f, -0.822323f, 0.75326f, 0.108557f, 0.098574f, -1.122253f, -0.00997f, 0.687437f, 0.896845f, -0.13f],
                        [0, 0, 0, 1, -0.143005f, 0.326397f, 0.37496f, 0.855815f, -0.10078f, -0.278819f, 0.367289f, 0.881591f, 0.207866f, 0.103369f, 0.355237f, 0.905491f, -0.156722f, 0.049164f, 0.338241f, 0.926614f]),
                    Key(0.0725f, 1, 0.438839f,
                        [0, 0, 0, 1.060449f, 0, 0.215844f, -0.800206f, 0.733f, 0.105637f, 0.096791f, -1.10195f, -0.009789f, 0.68243f, 0.890313f, -0.129053f],
                        [0, 0, 0, 1, -0.133865f, 0.317645f, 0.36455f, 0.865035f, -0.101026f, -0.270482f, 0.358796f, 0.887636f, 0.204855f, 0.100149f, 0.349454f, 0.908783f, -0.155466f, 0.049206f, 0.335944f, 0.927659f]),
                    Key(0.096667f, 1, 0.286346f,
                        [0, 0, 0, 1.010969f, 0, 0.205772f, -0.767734f, 0.703255f, 0.10135f, 0.093566f, -1.06524f, -0.009463f, 0.665726f, 0.86852f, -0.125894f],
                        [0, 0, 0, 1, -0.122193f, 0.305725f, 0.350443f, 0.876807f, -0.101075f, -0.258259f, 0.346129f, 0.89626f, 0.199315f, 0.094439f, 0.338912f, 0.9146f, -0.151279f, 0.0493f, 0.328258f, 0.931091f]),
                    Key(0.120833f, 1, 0.145841f,
                        [0, 0, 0, 0.951226f, 0, 0.193612f, -0.72633f, 0.665329f, 0.095885f, 0.08909f, -1.014274f, -0.00901f, 0.638721f, 0.833289f, -0.120787f],
                        [0, 0, 0, 1, -0.108715f, 0.290799f, 0.332876f, 0.890399f, -0.100601f, -0.242719f, 0.329646f, 0.906808f, 0.191426f, 0.086752f, 0.324095f, 0.922384f, -0.144528f, 0.049308f, 0.315748f, 0.936474f]),
                    Key(0.145f, 1, 0.042133f,
                        [0, 0, 0, 0.882948f, 0, 0.179715f, -0.677413f, 0.62052f, 0.089427f, 0.083549f, -0.951198f, -0.00845f, 0.602887f, 0.786539f, -0.114011f],
                        [0, 0, 0, 1, -0.094165f, 0.273058f, 0.312117f, 0.905072f, -0.099267f, -0.224452f, 0.309716f, 0.918609f, 0.181355f, 0.077637f, 0.305478f, 0.931539f, -0.135605f, 0.049044f, 0.298997f, 0.943296f]),
                    Key(0.169167f, 1, 5.2e-05f,
                        [0, 0, 0, 0.807866f, 0, 0.164433f, -0.622406f, 0.570133f, 0.082165f, 0.077134f, -0.878162f, -0.007801f, 0.5597f, 0.730196f, -0.105844f],
                        [0, 0, 0, 1, -0.079255f, 0.252763f, 0.288502f, 0.920107f, -0.096775f, -0.204073f, 0.286751f, 0.931001f, 0.169289f, 0.067647f, 0.28356f, 0.941466f, -0.12492f, 0.048311f, 0.27859f, 0.951025f]),
                    Key(0.193333f, 1, 0,
                        [0, 0, 0, 0.727716f, 0, 0.148119f, -0.562733f, 0.515472f, 0.074288f, 0.070033f, -0.797319f, -0.007083f, 0.510636f, 0.666186f, -0.096565f],
                        [0, 0, 0, 1, -0.064643f, 0.230256f, 0.26245f, 0.934839f, -0.092892f, -0.182214f, 0.261223f, 0.943362f, 0.155456f, 0.057315f, 0.258875f, 0.951594f, -0.11289f, 0.046932f, 0.255137f, 0.959145f]),
                    Key(0.2175f, 1, 0,
                        [0, 0, 0, 0.64422f, 0, 0.131124f, -0.499813f, 0.457836f, 0.065981f, 0.062435f, -0.710811f, -0.006315f, 0.457167f, 0.596429f, -0.086454f],
                        [0, 0, 0, 1, -0.050905f, 0.205968f, 0.234469f, 0.948689f, -0.087487f, -0.159513f, 0.233671f, 0.955144f, 0.140137f, 0.047126f, 0.232012f, 0.961411f, -0.099938f, 0.044776f, 0.229277f, 0.967181f]),
                    Key(0.241667f, 1, 0,
                        [0, 0, 0, 0.559114f, 0, 0.113802f, -0.435068f, 0.398528f, 0.057434f, 0.054528f, -0.62079f, -0.005515f, 0.400768f, 0.522851f, -0.075789f],
                        [0, 0, 0, 1, -0.038509f, 0.18042f, 0.205157f, 0.961185f, -0.080541f, -0.136602f, 0.204714f, 0.965891f, 0.123676f, 0.037502f, 0.203615f, 0.970484f, -0.086486f, 0.041771f, 0.201697f, 0.974728f]),
                    Key(0.265833f, 1, 0,
                        [0, 0, 0, 0.47413f, 0, 0.096504f, -0.369924f, 0.338856f, 0.048835f, 0.046501f, -0.52941f, -0.004703f, 0.342918f, 0.447378f, -0.064849f],
                        [0, 0, 0, 1, -0.027795f, 0.154211f, 0.175188f, 0.971985f, -0.072164f, -0.114084f, 0.175031f, 0.975265f, 0.106477f, 0.028779f, 0.174382f, 0.978481f, -0.072947f, 0.037921f, 0.173119f, 0.981463f]),
                    Key(0.29f, 1, 0,
                        [0, 0, 0, 0.390992f, 0, 0.079582f, -0.305797f, 0.280114f, 0.040369f, 0.038543f, -0.438811f, -0.003898f, 0.285086f, 0.371929f, -0.053912f],
                        [0, 0, 0, 1, -0.018959f, 0.127994f, 0.145293f, 0.980891f, -0.062589f, -0.092516f, 0.145354f, 0.983054f, 0.088992f, 0.021193f, 0.145053f, 0.985186f, -0.059711f, 0.033309f, 0.1443f, 0.987169f]),
                    Key(0.314167f, 1, 0,
                        [0, 0, 0, 0.311435f, 0, 0.063389f, -0.244112f, 0.22361f, 0.032226f, 0.030843f, -0.351147f, -0.003119f, 0.228748f, 0.29843f, -0.043258f],
                        [0, 0, 0, 1, -0.012057f, 0.102461f, 0.116241f, 0.987848f, -0.052168f, -0.072397f, 0.11645f, 0.98918f, 0.071714f, 0.01488f, 0.1164f, 0.990498f, -0.047138f, 0.028097f, 0.116026f, 0.991729f]),
                    Key(0.338333f, 1, 0,
                        [0, 0, 0, 0.237192f, 0, 0.048278f, -0.186293f, 0.170647f, 0.024593f, 0.02359f, -0.26857f, -0.002386f, 0.175383f, 0.228808f, -0.033166f],
                        [0, 0, 0, 1, -0.007005f, 0.07832f, 0.088815f, 0.992939f, -0.041353f, -0.054153f, 0.089102f, 0.993689f, 0.055162f, 0.009872f, 0.089211f, 0.994435f, -0.03555f, 0.022521f, 0.089096f, 0.995134f]),
                    Key(0.3625f, 1, 0,
                        [0, 0, 0, 0.169988f, 0, 0.034599f, -0.133757f, 0.122523f, 0.017658f, 0.016972f, -0.193222f, -0.001717f, 0.12646f, 0.164982f, -0.023915f],
                        [0, 0, 0, 1, -0.003602f, 0.056267f, 0.063788f, 0.996369f, -0.030674f, -0.038135f, 0.064088f, 0.996743f, 0.039862f, 0.006105f, 0.064272f, 0.997117f, -0.025225f, 0.016875f, 0.064311f, 0.997468f]),
                    Key(0.386667f, 1, 0,
                        [0, 0, 0, 0.111556f, 0, 0.022706f, -0.087929f, 0.080544f, 0.011608f, 0.011178f, -0.127256f, -0.00113f, 0.083456f, 0.108878f, -0.015782f],
                        [0, 0, 0, 1, -0.001552f, 0.03698f, 0.041916f, 0.998435f, -0.020715f, -0.024625f, 0.042175f, 0.998592f, 0.026339f, 0.003444f, 0.042366f, 0.998749f, -0.0164f, 0.011499f, 0.042469f, 0.998897f]),
                    Key(0.410833f, 1, 0,
                        [0, 0, 0, 0.063629f, 0, 0.012951f, -0.050231f, 0.046013f, 0.006631f, 0.006396f, -0.072822f, -0.000647f, 0.047847f, 0.062422f, -0.009048f],
                        [0, 0, 0, 1, -0.000505f, 0.021108f, 0.023923f, 0.999491f, -0.012088f, -0.013853f, 0.024107f, 0.99954f, 0.015107f, 0.001697f, 0.024254f, 0.99959f, -0.009282f, 0.006762f, 0.024357f, 0.999637f]),
                    Key(0.435f, 1, 0,
                        [0, 0, 0, 0.027933f, 0, 0.005685f, -0.022084f, 0.020229f, 0.002915f, 0.002817f, -0.032066f, -0.000285f, 0.021105f, 0.027534f, -0.003991f],
                        [0, 0, 0, 1, -9.7e-05f, 0.009269f, 0.010505f, 0.999902f, -0.005396f, -0.006018f, 0.010601f, 0.999911f, 0.006662f, 0.000657f, 0.010682f, 0.999921f, -0.004053f, 0.003038f, 0.010745f, 0.999929f]),
                    Key(0.459167f, 1, 0,
                        [0, 0, 0, 0.006201f, 0, 0.001262f, -0.004909f, 0.004497f, 0.000648f, 0.000627f, -0.007139f, -6.3e-05f, 0.004706f, 0.00614f, -0.00089f],
                        [0, 0, 0, 1, -5e-06f, 0.002058f, 0.002332f, 0.999995f, -0.001211f, -0.001328f, 0.002357f, 0.999996f, 0.001484f, 0.000134f, 0.002378f, 0.999996f, -0.000898f, 0.000685f, 0.002396f, 0.999996f]),
                    Key(0.483333f, 1, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.5075f, 1, 0.098723f, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.531667f, 1, 0.444552f, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.555833f, 1, 0.822411f, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.58f, 1, 1, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription LightningContact() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "lobes", Values = [5] }, new() { Id = "duration", Values = [0.4f] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "lightning_contact",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["impact.volume"],
                Id = "heart",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_0",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_3",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_3",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_4",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_4",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.17f, -0.17f, -0.1105f],
                Maximum = [0.17f, 0.17f, 0.1105f]
            },
            new() {
                Id = "lobe_0",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0, -0.164545f, -0.125f],
                Maximum = [0.5f, 0.164545f, 0.35f]
            },
            new() {
                Id = "lobe_1",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.507123f, -0.027358f, -0.299179f],
                Maximum = [0.02506f, 0.378669f, 0.119208f]
            },
            new() {
                Id = "lobe_2",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.305881f, -0.746314f, -0.158226f],
                Maximum = [0.142173f, 0.003312f, 0.186226f]
            },
            new() {
                Id = "lobe_3",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.045401f, -0.021353f, -0.123939f],
                Maximum = [0.251665f, 0.448322f, 0.285724f]
            },
            new() {
                Id = "lobe_4",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.615032f, -0.217559f, -0.344641f],
                Maximum = [0.006226f, 0.134144f, 0.123086f]
            }
        ],
        Motions = [
            new() {
                Id = "release",
                Duration = 0.4f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0.42f, [0, 0, 0, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.016667f, 1, 0.327669f,
                        [0, 0, 0, 0.021921f, 0, -0.066263f, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f],
                        [0, 0, 0, 1, 0, 0.009786f, 0, 0.999952f, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.033333f, 1, 0.144188f,
                        [0, 0, 0, 0.080119f, 0, -0.082891f, -0.01555f, 0.014244f, -0.066025f, 0, 0, -0.06f, 0, 0, -0.06f, 0, 0, -0.06f],
                        [0, 0, 0, 1, 0, 0.03576f, 0, 0.99936f, -0.007122f, -0.007775f, 0, 0.999944f, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.05f, 1, 0.009782f,
                        [0, 0, 0, 0.163265f, 0, -0.106647f, -0.058014f, 0.053142f, -0.082478f, 0.001774f, -0.020193f, -0.065792f, 0, 0, -0.06f, 0, 0, -0.06f],
                        [0, 0, 0, 1, 0, 0.072822f, 0, 0.997345f, -0.026564f, -0.029f, 0, 0.999226f, 0.011178f, 0.000982f, 0, 0.999937f, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.066667f, 1, 0,
                        [0, 0, 0, 0.260017f, 0, -0.134291f, -0.11904f, 0.109042f, -0.106124f, 0.006758f, -0.076944f, -0.082069f, 0.011844f, 0.015452f, -0.065563f, 0, 0, -0.06f],
                        [0, 0, 0, 1, 0, 0.115819f, 0, 0.99327f, -0.054462f, -0.059455f, 0, 0.996744f, 0.042581f, 0.00374f, 0, 0.999086f, -0.009381f, 0.007191f, 0, 0.99993f, 0, 0, 0, 1]),
                    Key(0.083333f, 1, 0,
                        [0, 0, 0, 0.359031f, 0, -0.16258f, -0.190261f, 0.174282f, -0.133719f, 0.013965f, -0.158989f, -0.1056f, 0.04612f, 0.060169f, -0.08166f, -0.018394f, -0.003256f, -0.065337f],
                        [0, 0, 0, 1, 0, 0.159596f, 0, 0.987182f, -0.086899f, -0.094867f, 0, 0.99169f, 0.087897f, 0.007721f, 0, 0.9961f, -0.036518f, 0.027991f, 0, 0.998941f, 0.002152f, -0.012153f, 0, 0.999924f]),
                    Key(0.1f, 1, 0,
                        [0, 0, 0, 0.44898f, 0, -0.18828f, -0.263326f, 0.24121f, -0.16203f, 0.022402f, -0.255044f, -0.13315f, 0.095986f, 0.125225f, -0.10508f, -0.073258f, -0.012969f, -0.081256f],
                        [0, 0, 0, 1, 0, 0.199098f, 0, 0.97998f, -0.119965f, -0.130964f, 0, 0.984102f, 0.140713f, 0.01236f, 0, 0.989973f, -0.075913f, 0.058188f, 0, 0.995415f, 0.008566f, -0.048383f, 0, 0.998792f]),
                    Key(0.116667f, 1, 0,
                        [0, 0, 0, 0.51852f, 0, -0.208148f, -0.329869f, 0.302165f, -0.187813f, 0.031077f, -0.35381f, -0.161478f, 0.154543f, 0.20162f, -0.132581f, -0.153577f, -0.027189f, -0.104561f],
                        [0, 0, 0, 1, 0, 0.22942f, 0, 0.973327f, -0.149826f, -0.163563f, 0, 0.975089f, 0.1946f, 0.017093f, 0, 0.980734f, -0.121927f, 0.093458f, 0, 0.988129f, 0.017932f, -0.101291f, 0, 0.994695f]),
                    Key(0.133333f, 1, 0.000453f,
                        [0, 0, 0, 0.556311f, 0, -0.218946f, -0.381527f, 0.349485f, -0.207829f, 0.038998f, -0.443987f, -0.187342f, 0.214889f, 0.280349f, -0.160924f, -0.24818f, -0.043937f, -0.132011f],
                        [0, 0, 0, 1, 0, 0.245808f, 0, 0.969319f, -0.1728f, -0.188643f, 0, 0.966723f, 0.243293f, 0.02137f, 0, 0.969718f, -0.16891f, 0.129471f, 0, 0.977091f, 0.028896f, -0.163219f, 0, 0.986167f]),
                    Key(0.15f, 1, 0.015648f,
                        [0, 0, 0, 0.56f, 0, -0.22f, -0.409947f, 0.375517f, -0.21884f, 0.045173f, -0.514291f, -0.207506f, 0.270136f, 0.352424f, -0.18687f, -0.345916f, -0.06124f, -0.16037f],
                        [0, 0, 0, 1, 0, 0.247404f, 0, 0.968912f, -0.18535f, -0.202344f, 0, 0.961614f, 0.280837f, 0.024668f, 0, 0.959438f, -0.211389f, 0.162031f, 0, 0.963878f, 0.0401f, -0.226505f, 0, 0.973184f]),
                    Key(0.166667f, 1, 0.050319f,
                        [0, 0, 0, 0.56f, 0, -0.22f, -0.41294f, 0.378259f, -0.22f, 0.04861f, -0.553421f, -0.218729f, 0.31338f, 0.408842f, -0.20718f, -0.435612f, -0.07712f, -0.186396f],
                        [0, 0, 0, 1, 0, 0.247404f, 0, 0.968912f, -0.186668f, -0.203783f, 0, 0.961055f, 0.301552f, 0.026487f, 0, 0.953082f, -0.244198f, 0.18718f, 0, 0.951489f, 0.050232f, -0.283735f, 0, 0.957586f]),
                    Key(0.183333f, 1, 0.101639f,
                        [0, 0, 0, 0.560109f, 0, -0.21985f, -0.41294f, 0.378259f, -0.22f, 0.048999f, -0.557852f, -0.22f, 0.337723f, 0.440601f, -0.218613f, -0.506102f, -0.089599f, -0.206849f],
                        [0, 0, 0, 1, 0, 0.247242f, 0, 0.968954f, -0.186668f, -0.203783f, 0, 0.961055f, 0.303889f, 0.026692f, 0, 0.952334f, -0.262471f, 0.201186f, 0, 0.943733f, 0.058068f, -0.327999f, 0, 0.942892f]),
                    Key(0.2f, 1, 0.166794f,
                        [0, 0, 0, 0.563727f, 0, -0.214876f, -0.413017f, 0.378329f, -0.219857f, 0.048999f, -0.557852f, -0.22f, 0.340677f, 0.444454f, -0.22f, -0.546229f, -0.096703f, -0.218492f],
                        [0, 0, 0, 1, 0, 0.241871f, 0, 0.970308f, -0.186565f, -0.20367f, 0, 0.961099f, 0.303889f, 0.026692f, 0, 0.952334f, -0.264678f, 0.202877f, 0, 0.942755f, 0.062472f, -0.352875f, 0, 0.933582f]),
                    Key(0.216667f, 1, 0.242956f,
                        [0, 0, 0, 0.571852f, 0, -0.203703f, -0.416048f, 0.381106f, -0.214205f, 0.049008f, -0.55795f, -0.219866f, 0.340677f, 0.444454f, -0.22f, -0.551425f, -0.097623f, -0.22f],
                        [0, 0, 0, 1, 0, 0.22978f, 0, 0.973243f, -0.182475f, -0.199205f, 0, 0.962819f, 0.303747f, 0.02668f, 0, 0.952379f, -0.264678f, 0.202877f, 0, 0.942755f, 0.063039f, -0.356078f, 0, 0.932327f]),
                    Key(0.233333f, 1, 0.327299f,
                        [0, 0, 0, 0.58365f, 0, -0.187481f, -0.422926f, 0.387406f, -0.20138f, 0.049422f, -0.56266f, -0.213364f, 0.340732f, 0.444526f, -0.219875f, -0.551425f, -0.097623f, -0.22f],
                        [0, 0, 0, 1, 0, 0.212161f, 0, 0.977235f, -0.173168f, -0.189045f, 0, 0.966579f, 0.296869f, 0.026076f, 0, 0.954562f, -0.264574f, 0.202798f, 0, 0.942801f, 0.063039f, -0.356078f, 0, 0.932327f]),
                    Key(0.25f, 1, 0.41701f,
                        [0, 0, 0, 0.598287f, 0, -0.167355f, -0.432868f, 0.396513f, -0.182842f, 0.05037f, -0.573453f, -0.198466f, 0.344091f, 0.448908f, -0.212283f, -0.551506f, -0.097637f, -0.219887f],
                        [0, 0, 0, 1, 0, 0.190207f, 0, 0.981744f, -0.159653f, -0.174291f, 0, 0.971665f, 0.281053f, 0.024687f, 0, 0.959375f, -0.258238f, 0.197941f, 0, 0.945586f, 0.063019f, -0.355963f, 0, 0.932373f]),
                    Key(0.266667f, 1, 0.509261f,
                        [0, 0, 0, 0.614928f, 0, -0.144475f, -0.44509f, 0.407709f, -0.160052f, 0.051731f, -0.588953f, -0.177072f, 0.351853f, 0.459035f, -0.194739f, -0.55797f, -0.098782f, -0.210861f],
                        [0, 0, 0, 1, 0, 0.165132f, 0, 0.986271f, -0.142946f, -0.156052f, 0, 0.977351f, 0.258206f, 0.02268f, 0, 0.965824f, -0.243527f, 0.186665f, 0, 0.951762f, 0.061382f, -0.346716f, 0, 0.935959f]),
                    Key(0.283333f, 1, 0.601224f,
                        [0, 0, 0, 0.632736f, 0, -0.119988f, -0.458808f, 0.420275f, -0.134472f, 0.053385f, -0.607781f, -0.151083f, 0.362897f, 0.473443f, -0.169777f, -0.573007f, -0.101444f, -0.189864f],
                        [0, 0, 0, 1, 0, 0.13818f, 0, 0.990407f, -0.124085f, -0.135462f, 0, 0.982982f, 0.230256f, 0.020225f, 0, 0.97292f, -0.222437f, 0.1705f, 0, 0.959923f, 0.05755f, -0.325073f, 0, 0.943936f]),
                    Key(0.3f, 1, 0.690088f,
                        [0, 0, 0, 0.650879f, 0, -0.095041f, -0.47324f, 0.433494f, -0.107562f, 0.055211f, -0.628565f, -0.122396f, 0.376104f, 0.490673f, -0.139927f, -0.594126f, -0.105183f, -0.160373f],
                        [0, 0, 0, 1, 0, 0.110615f, 0, 0.993863f, -0.104134f, -0.113682f, 0, 0.988045f, 0.199181f, 0.017495f, 0, 0.979807f, -0.196993f, 0.150996f, 0, 0.968707f, 0.052116f, -0.294377f, 0, 0.954267f]),
                    Key(0.316667f, 1, 0.773024f,
                        [0, 0, 0, 0.668521f, 0, -0.070783f, -0.487601f, 0.446649f, -0.080783f, 0.057087f, -0.649926f, -0.092911f, 0.390353f, 0.509263f, -0.107721f, -0.618834f, -0.109557f, -0.125871f],
                        [0, 0, 0, 1, 0, 0.083729f, 0, 0.996489f, -0.084188f, -0.091907f, 0, 0.992202f, 0.16703f, 0.014671f, 0, 0.985843f, -0.169298f, 0.129768f, 0, 0.976984f, 0.045687f, -0.258065f, 0, 0.965047f]),
                    Key(0.333333f, 1, 0.847206f,
                        [0, 0, 0, 0.684827f, 0, -0.048363f, -0.501107f, 0.459021f, -0.055598f, 0.058893f, -0.670489f, -0.064529f, 0.404523f, 0.527749f, -0.075695f, -0.644638f, -0.114125f, -0.089839f],
                        [0, 0, 0, 1, 0, 0.058825f, 0, 0.998268f, -0.065361f, -0.071353f, 0, 0.995307f, 0.135911f, 0.011938f, 0, 0.990649f, -0.141541f, 0.108492f, 0, 0.983969f, 0.038902f, -0.219737f, 0, 0.974783f]),
                    Key(0.35f, 1, 0.909821f,
                        [0, 0, 0, 0.698963f, 0, -0.028926f, -0.512977f, 0.469894f, -0.033465f, 0.060508f, -0.688878f, -0.039146f, 0.417494f, 0.544672f, -0.046376f, -0.669047f, -0.118447f, -0.055755f],
                        [0, 0, 0, 1, 0, 0.037204f, 0, 0.999308f, -0.048772f, -0.053244f, 0, 0.99739f, 0.107966f, 0.009483f, 0, 0.994109f, -0.115972f, 0.088893f, 0, 0.989267f, 0.032425f, -0.183153f, 0, 0.98255f]),
                    Key(0.366667f, 1, 0.958039f,
                        [0, 0, 0, 0.710094f, 0, -0.013621f, -0.522425f, 0.478549f, -0.015847f, 0.061812f, -0.703717f, -0.018664f, 0.428147f, 0.558569f, -0.022299f, -0.689568f, -0.12208f, -0.0271f],
                        [0, 0, 0, 1, 0, 0.020167f, 0, 0.999797f, -0.035545f, -0.038804f, 0, 0.998614f, 0.085351f, 0.007497f, 0, 0.996323f, -0.09488f, 0.072726f, 0, 0.992829f, 0.026943f, -0.15219f, 0, 0.987984f]),
                    Key(0.383333f, 1, 0.989039f,
                        [0, 0, 0, 0.717384f, 0, -0.003597f, -0.528668f, 0.484268f, -0.004206f, 0.062682f, -0.713628f, -0.004983f, 0.43536f, 0.567979f, -0.005997f, -0.703708f, -0.124583f, -0.007355f],
                        [0, 0, 0, 1, 0, 0.009005f, 0, 0.999959f, -0.026798f, -0.029255f, 0, 0.999213f, 0.07022f, 0.006168f, 0, 0.997512f, -0.08056f, 0.06175f, 0, 0.994835f, 0.02315f, -0.130764f, 0, 0.991143f]),
                    Key(0.4f, 1, 1,
                        [0, 0, 0, 0.72f, 0, 0, -0.530923f, 0.486333f, 0, 0.062999f, -0.717239f, 0, 0.438013f, 0.571441f, 0, -0.708975f, -0.125515f, 0],
                        [0, 0, 0, 1, 0, 0.005f, 0, 0.999988f, -0.023636f, -0.025804f, 0, 0.999388f, 0.064705f, 0.005683f, 0, 0.997888f, -0.075285f, 0.057706f, 0, 0.995491f, 0.021734f, -0.122766f, 0, 0.992198f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription LightningStrike() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "forks", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "lightning_strike",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "channel",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_0",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.7f], [0, 0, 0.72f], 0.1f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.507538f, -0.534572f, -1.45f],
                Maximum = [0.841016f, 0.566878f, 1.34f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription LightningStrikeFocused() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "forks", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "lightning_strike_focused",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "channel",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_0",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fork_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.7f], [0, 0, 1.23f], 0.13f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.507538f, -0.534572f, -1.45f],
                Maximum = [0.841016f, 0.566878f, 1.34f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription ThunderOrb() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "lobes", Values = [6] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "thunder_orb",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "thunder_core",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "thunder_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "thunder_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "thunder_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.39f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.628109f, -0.530022f, -0.450539f],
                Maximum = [0.628109f, 0.530022f, 0.450539f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.010833f, -0.005f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.021667f, -0.01f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.0325f, -0.015f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.043333f, -0.02f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.054167f, -0.025f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, 0.065f, -0.03f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.075833f, -0.035f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.086667f, -0.04f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.0975f, -0.045f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.108333f, -0.05f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.119167f, -0.055f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, 0.13f, -0.06f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription ThunderOrb1() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "variant", Values = [1] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "thunder_orb_1",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "thunder_core",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "wake",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0.024f, 0, -0.08f], [0.02f, 0, 0.24f], 0.233f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.338f, -0.347074f, -0.94f],
                Maximum = [0.374f, 0.347074f, 0.45f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription ThunderOrb2() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "variant", Values = [2] }, new() { Id = "folds", Values = [2] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "thunder_orb_2",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "thunder_core",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "winding_0",
                Surface = "thunder_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "winding_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.22f], [0, 0, 0.22f], 0.31f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.505343f, -0.515289f, -0.590923f],
                Maximum = [0.505343f, 0.515289f, 0.570923f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription ThunderOrb3() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "variant", Values = [3] }, new() { Id = "folds", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "thunder_orb_3",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "thunder_amber",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_0",
                Surface = "thunder_amber",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_1",
                Surface = "thunder_core",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "fold_2",
                Surface = "thunder_amber",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.07f], [0, 0, 0.075f], 0.27f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.3808f, -0.423815f, -0.3128f],
                Maximum = [0.44593f, 0.375115f, 0.3128f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription ThunderOrbImpact() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [
                    new() { Id = "contactRadius", Values = [0.9f] },
                    new() { Id = "lobes", Values = [7] },
                    new() { Id = "duration", Values = [0.22f] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "thunder_orb_impact",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["impact.volume"],
                Id = "extent",
                Surface = "thunder_corona",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_0",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "lobe_0",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_1",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_1",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_2",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_2",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_3",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "lobe_3",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_4",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_4",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_5",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "lobe_5",
                UseMatterSurface = true
            },
            new() {
                Roles = ["impact.volume"],
                Id = "lobe_6",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "lobe_6",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.9f, -0.9f, -0.9f],
                Maximum = [0.9f, 0.9f, 0.9f]
            },
            new() {
                Id = "lobe_0",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.08f, -0.157938f, -0.232f],
                Maximum = [0.75f, 0.157938f, 0.190957f]
            },
            new() {
                Id = "lobe_1",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.597989f, 0.029143f, -0.019974f],
                Maximum = [-0.036403f, 0.457446f, 0.282468f]
            },
            new() {
                Id = "lobe_2",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.152026f, -0.744723f, -0.253001f],
                Maximum = [0.253848f, -0.071499f, 0.072987f]
            },
            new() {
                Id = "lobe_3",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.025211f, 0.045258f, -0.244895f],
                Maximum = [0.414811f, 0.650382f, 0.075975f]
            },
            new() {
                Id = "lobe_4",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.739426f, -0.231182f, -0.027697f],
                Maximum = [-0.064822f, 0.082291f, 0.304527f]
            },
            new() {
                Id = "lobe_5",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [0.052104f, -0.459009f, -0.217312f],
                Maximum = [0.612618f, 0.010952f, 0.185508f]
            },
            new() {
                Id = "lobe_6",
                Parent = "root",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.326069f, 0.062187f, -0.320803f],
                Maximum = [0.142231f, 0.663469f, 0.063065f]
            }
        ],
        Motions = [
            new() {
                Id = "spread",
                Duration = 0.22f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0.2f,
                        [0, 0, 0, -0.13f, 0, 0, 0.091254f, -0.08359f, -0.039816f, -0.011136f, 0.126787f, 0.026477f, -0.077735f, -0.101415f, 0.023925f, 0.121594f, 0.021527f, -0.040638f, -0.109665f, 0.069732f, 0.003321f, 0.032238f, -0.119819f, 0.038784f],
                        [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.009167f, 1, 0.134755f,
                        [0, 0, 0, -0.125872f, 0, 0, 0.091254f, -0.08359f, -0.039816f, -0.011136f, 0.126787f, 0.026477f, -0.06651f, -0.08677f, 0.02047f, 0.117733f, 0.020843f, -0.039348f, -0.109665f, 0.069732f, 0.003321f, 0.032238f, -0.119819f, 0.038784f],
                        [0, 0, 0, 1, 0, 0.003096f, 0, 0.999995f, 0, 0, 0, 1, 0, 0, 0, 1, -0.011174f, 0.008565f, 0, 0.999901f, 0.00054f, -0.003049f, 0, 0.999995f, 0, 0, 0, 1, 0, 0, 0, 1]),
                    Key(0.018333f, 1, 0.028187f,
                        [0, 0, 0, -0.092413f, 0, 0, 0.080249f, -0.073509f, -0.035014f, -0.010908f, 0.124185f, 0.025934f, -0.038126f, -0.04974f, 0.011734f, 0.086438f, 0.015303f, -0.028888f, -0.096439f, 0.061322f, 0.00292f, 0.031577f, -0.11736f, 0.037988f],
                        [0, 0, 0, 1, 0, 0.028186f, 0, 0.999603f, -0.007942f, -0.008671f, 0, 0.999931f, 0.001993f, 0.000175f, 0, 0.999998f, -0.039413f, 0.03021f, 0, 0.998766f, 0.004914f, -0.027755f, 0, 0.999603f, 0.006309f, 0.009922f, 0, 0.999931f, -0.001932f, -0.00052f, 0, 0.999998f]),
                    Key(0.0275f, 1, 0,
                        [0, 0, 0, -0.036281f, 0, 0, 0.048372f, -0.04431f, -0.021106f, -0.008274f, 0.094202f, 0.019673f, -0.00051f, -0.000665f, 0.000157f, 0.033935f, 0.006008f, -0.011341f, -0.058132f, 0.036964f, 0.00176f, 0.023953f, -0.089025f, 0.028816f],
                        [0, 0, 0, 1, 0, 0.070232f, 0, 0.997531f, -0.030937f, -0.033773f, 0, 0.998951f, 0.024959f, 0.002192f, 0, 0.999686f, -0.076755f, 0.058833f, 0, 0.995313f, 0.012243f, -0.069156f, 0, 0.997531f, 0.024576f, 0.038649f, 0, 0.998951f, -0.024195f, -0.00651f, 0, 0.999686f]),
                    Key(0.036667f, 1, 0,
                        [0, 0, 0, 0.029258f, 0, 0, 0.004814f, -0.00441f, -0.0021f, -0.003595f, 0.040932f, 0.008548f, 0.038405f, 0.050104f, -0.01182f, -0.027366f, -0.004845f, 0.009146f, -0.005785f, 0.003678f, 0.000175f, 0.010408f, -0.038682f, 0.012521f],
                        [0, 0, 0, 1, 0, 0.11916f, 0, 0.992875f, -0.062295f, -0.068006f, 0, 0.995738f, 0.065722f, 0.005773f, 0, 0.997821f, -0.115205f, 0.088305f, 0, 0.989409f, 0.020773f, -0.117335f, 0, 0.992875f, 0.049486f, 0.077825f, 0, 0.995738f, -0.063709f, -0.017141f, 0, 0.997821f]),
                    Key(0.045833f, 1, 0,
                        [0, 0, 0, 0.090932f, 0, 0, -0.04111f, 0.037657f, 0.017937f, 0.001992f, -0.022681f, -0.004737f, 0.070682f, 0.092213f, -0.021754f, -0.085052f, -0.015057f, 0.028425f, 0.049404f, -0.031414f, -0.001496f, -0.005767f, 0.021434f, -0.006938f],
                        [0, 0, 0, 1, 0, 0.164942f, 0, 0.986303f, -0.095208f, -0.103938f, 0, 0.990016f, 0.114249f, 0.010035f, 0, 0.993401f, -0.146892f, 0.112594f, 0, 0.982723f, 0.028754f, -0.162416f, 0, 0.986303f, 0.075631f, 0.118943f, 0, 0.990016f, -0.11075f, -0.029798f, 0, 0.993401f]),
                    Key(0.055f, 1, 0.000945f,
                        [0, 0, 0, 0.135489f, 0, 0, -0.080097f, 0.07337f, 0.034948f, 0.007353f, -0.083714f, -0.017482f, 0.088397f, 0.115324f, -0.027206f, -0.126728f, -0.022436f, 0.042354f, 0.096257f, -0.061206f, -0.002915f, -0.021286f, 0.079113f, -0.025608f],
                        [0, 0, 0, 1, 0, 0.197803f, 0, 0.980242f, -0.122974f, -0.134249f, 0, 0.983288f, 0.160552f, 0.014102f, 0, 0.986927f, -0.164184f, 0.125848f, 0, 0.978369f, 0.034482f, -0.194774f, 0, 0.980242f, 0.097688f, 0.153631f, 0, 0.983288f, -0.155635f, -0.041875f, 0, 0.986927f]),
                    Key(0.064167f, 1, 0.014975f,
                        [0, 0, 0, 0.15f, 0, 0, -0.102832f, 0.094195f, 0.044868f, 0.01135f, -0.129221f, -0.026986f, 0.089694f, 0.117017f, -0.027605f, -0.140301f, -0.024839f, 0.04689f, 0.123578f, -0.078579f, -0.003742f, -0.032857f, 0.122119f, -0.039528f],
                        [0, 0, 0, 1, 0, 0.20846f, 0, 0.978031f, -0.139069f, -0.15182f, 0, 0.978576f, 0.194852f, 0.017115f, 0, 0.980683f, -0.165448f, 0.126817f, 0, 0.978031f, 0.03634f, -0.205268f, 0, 0.978031f, 0.110473f, 0.173738f, 0, 0.978576f, -0.188885f, -0.050821f, 0, 0.980683f]),
                    Key(0.073333f, 1, 0.044278f,
                        [0, 0, 0, 0.15f, 0, 0, -0.105293f, 0.09645f, 0.045942f, 0.01285f, -0.146293f, -0.030551f, 0.089694f, 0.117017f, -0.027605f, -0.140301f, -0.024839f, 0.04689f, 0.126537f, -0.08046f, -0.003831f, -0.037198f, 0.138252f, -0.044751f],
                        [0, 0, 0, 1, 0, 0.20846f, 0, 0.978031f, -0.140807f, -0.153717f, 0, 0.978031f, 0.20766f, 0.01824f, 0, 0.978031f, -0.165448f, 0.126817f, 0, 0.978031f, 0.03634f, -0.205268f, 0, 0.978031f, 0.111854f, 0.17591f, 0, 0.978031f, -0.201301f, -0.054162f, 0, 0.978031f]),
                    Key(0.0825f, 1, 0.086911f,
                        [0, 0, 0, 0.15f, 0, 0, -0.105293f, 0.09645f, 0.045942f, 0.01285f, -0.146293f, -0.030551f, 0.089694f, 0.117017f, -0.027605f, -0.140301f, -0.024839f, 0.04689f, 0.126537f, -0.08046f, -0.003831f, -0.037198f, 0.138252f, -0.044751f],
                        [0, 0, 0, 1, 0, 0.20846f, 0, 0.978031f, -0.140807f, -0.153717f, 0, 0.978031f, 0.20766f, 0.01824f, 0, 0.978031f, -0.165448f, 0.126817f, 0, 0.978031f, 0.03634f, -0.205268f, 0, 0.978031f, 0.111854f, 0.17591f, 0, 0.978031f, -0.201301f, -0.054162f, 0, 0.978031f]),
                    Key(0.091667f, 1, 0.140922f,
                        [0, 0, 0, 0.149694f, 0, 0, -0.105078f, 0.096253f, 0.045848f, 0.012824f, -0.145994f, -0.030488f, 0.089511f, 0.116778f, -0.027549f, -0.140015f, -0.024788f, 0.046794f, 0.126279f, -0.080295f, -0.003824f, -0.037122f, 0.13797f, -0.044659f],
                        [0, 0, 0, 1, 0, 0.205562f, 0, 0.978644f, -0.138849f, -0.15158f, 0, 0.978644f, 0.204773f, 0.017986f, 0, 0.978644f, -0.163148f, 0.125054f, 0, 0.978644f, 0.035835f, -0.202414f, 0, 0.978644f, 0.110299f, 0.173464f, 0, 0.978644f, -0.198502f, -0.053408f, 0, 0.978644f]),
                    Key(0.100833f, 1, 0.204354f,
                        [0, 0, 0, 0.148596f, 0, 0, -0.104308f, 0.095547f, 0.045512f, 0.012729f, -0.144923f, -0.030265f, 0.088855f, 0.115921f, -0.027347f, -0.138988f, -0.024606f, 0.046451f, 0.125352f, -0.079707f, -0.003796f, -0.03685f, 0.136958f, -0.044332f],
                        [0, 0, 0, 1, 0, 0.195152f, 0, 0.980773f, -0.131818f, -0.143904f, 0, 0.980773f, 0.194404f, 0.017076f, 0, 0.980773f, -0.154886f, 0.118721f, 0, 0.980773f, 0.03402f, -0.192164f, 0, 0.980773f, 0.104713f, 0.16468f, 0, 0.980773f, -0.18845f, -0.050704f, 0, 0.980773f]),
                    Key(0.11f, 1, 0.275271f,
                        [0, 0, 0, 0.146821f, 0, 0, -0.103062f, 0.094406f, 0.044968f, 0.012577f, -0.143193f, -0.029903f, 0.087793f, 0.114537f, -0.02702f, -0.137328f, -0.024312f, 0.045896f, 0.123855f, -0.078755f, -0.00375f, -0.03641f, 0.135323f, -0.043802f],
                        [0, 0, 0, 1, 0, 0.17828f, 0, 0.98398f, -0.120422f, -0.131463f, 0, 0.98398f, 0.177596f, 0.015599f, 0, 0.98398f, -0.141495f, 0.108457f, 0, 0.98398f, 0.031079f, -0.17555f, 0, 0.98398f, 0.09566f, 0.150443f, 0, 0.98398f, -0.172158f, -0.04632f, 0, 0.98398f]),
                    Key(0.119167f, 1, 0.351717f,
                        [0, 0, 0, 0.144497f, 0, 0, -0.101431f, 0.092912f, 0.044257f, 0.012378f, -0.140926f, -0.02943f, 0.086404f, 0.112724f, -0.026593f, -0.135154f, -0.023927f, 0.04517f, 0.121895f, -0.077508f, -0.003691f, -0.035833f, 0.133181f, -0.043109f],
                        [0, 0, 0, 1, 0, 0.156107f, 0, 0.98774f, -0.105445f, -0.115113f, 0, 0.98774f, 0.155509f, 0.013659f, 0, 0.98774f, -0.123897f, 0.094968f, 0, 0.98774f, 0.027214f, -0.153717f, 0, 0.98774f, 0.083763f, 0.131732f, 0, 0.98774f, -0.150746f, -0.040559f, 0, 0.98774f]),
                    Key(0.128333f, 1, 0.431735f,
                        [0, 0, 0, 0.141752f, 0, 0, -0.099504f, 0.091147f, 0.043416f, 0.012143f, -0.138248f, -0.028871f, 0.084762f, 0.110582f, -0.026087f, -0.132586f, -0.023473f, 0.044312f, 0.119579f, -0.076035f, -0.003621f, -0.035152f, 0.13065f, -0.04229f],
                        [0, 0, 0, 1, 0, 0.129813f, 0, 0.991539f, -0.087684f, -0.095723f, 0, 0.991539f, 0.129315f, 0.011358f, 0, 0.991539f, -0.103028f, 0.078972f, 0, 0.991539f, 0.02263f, -0.127825f, 0, 0.991539f, 0.069654f, 0.109543f, 0, 0.991539f, -0.125355f, -0.033728f, 0, 0.991539f]),
                    Key(0.1375f, 1, 0.513391f,
                        [0, 0, 0, 0.138712f, 0, 0, -0.09737f, 0.089192f, 0.042485f, 0.011883f, -0.135284f, -0.028252f, 0.082944f, 0.108211f, -0.025528f, -0.129743f, -0.022969f, 0.043361f, 0.117014f, -0.074405f, -0.003543f, -0.034399f, 0.127848f, -0.041383f],
                        [0, 0, 0, 1, 0, 0.10059f, 0, 0.994928f, -0.067945f, -0.074174f, 0, 0.994928f, 0.100204f, 0.008802f, 0, 0.994928f, -0.079835f, 0.061194f, 0, 0.994928f, 0.017535f, -0.09905f, 0, 0.994928f, 0.053974f, 0.084883f, 0, 0.994928f, -0.097135f, -0.026135f, 0, 0.994928f]),
                    Key(0.146667f, 1, 0.594729f,
                        [0, 0, 0, 0.135505f, 0, 0, -0.095118f, 0.08713f, 0.041502f, 0.011608f, -0.132156f, -0.027598f, 0.081027f, 0.105709f, -0.024938f, -0.126743f, -0.022438f, 0.042359f, 0.114309f, -0.072685f, -0.003461f, -0.033603f, 0.124893f, -0.040426f],
                        [0, 0, 0, 1, 0, 0.069669f, 0, 0.99757f, -0.047059f, -0.051374f, 0, 0.99757f, 0.069402f, 0.006096f, 0, 0.99757f, -0.055294f, 0.042383f, 0, 0.99757f, 0.012145f, -0.068602f, 0, 0.99757f, 0.037383f, 0.058791f, 0, 0.99757f, -0.067277f, -0.018101f, 0, 0.99757f]),
                    Key(0.155833f, 1, 0.67379f,
                        [0, 0, 0, 0.132259f, 0, 0, -0.09284f, 0.085043f, 0.040508f, 0.01133f, -0.12899f, -0.026937f, 0.079086f, 0.103177f, -0.02434f, -0.123707f, -0.021901f, 0.041344f, 0.111571f, -0.070943f, -0.003378f, -0.032798f, 0.121901f, -0.039458f],
                        [0, 0, 0, 1, 0, 0.038304f, 0, 0.999266f, -0.025873f, -0.028245f, 0, 0.999266f, 0.038157f, 0.003352f, 0, 0.999266f, -0.030401f, 0.023302f, 0, 0.999266f, 0.006677f, -0.037717f, 0, 0.999266f, 0.020553f, 0.032323f, 0, 0.999266f, -0.036988f, -0.009952f, 0, 0.999266f]),
                    Key(0.165f, 1, 0.748641f,
                        [0, 0, 0, 0.129101f, 0, 0, -0.090623f, 0.083012f, 0.039541f, 0.011059f, -0.12591f, -0.026294f, 0.077197f, 0.100713f, -0.023759f, -0.120753f, -0.021378f, 0.040357f, 0.108907f, -0.069249f, -0.003298f, -0.032015f, 0.11899f, -0.038516f],
                        [0, 0, 0, 1, 0, 0.00775f, 0, 0.99997f, -0.005235f, -0.005714f, 0, 0.99997f, 0.00772f, 0.000678f, 0, 0.99997f, -0.006151f, 0.004714f, 0, 0.99997f, 0.001351f, -0.007631f, 0, 0.99997f, 0.004158f, 0.006539f, 0, 0.99997f, -0.007483f, -0.002013f, 0, 0.99997f]),
                    Key(0.174167f, 1, 0.817326f,
                        [0, 0, 0, 0.126158f, 0, 0, -0.088557f, 0.08112f, 0.03864f, 0.010807f, -0.12304f, -0.025695f, 0.075438f, 0.098417f, -0.023218f, -0.118001f, -0.020891f, 0.039437f, 0.106424f, -0.067671f, -0.003222f, -0.031285f, 0.116278f, -0.037638f],
                        [0, 0, 0, 1, 0, -0.020727f, 0, 0.999785f, 0.014f, 0.015284f, 0, 0.999785f, -0.020647f, -0.001814f, 0, 0.999785f, 0.01645f, -0.012609f, 0, 0.999785f, -0.003613f, 0.020409f, 0, 0.999785f, -0.011121f, -0.01749f, 0, 0.999785f, 0.020015f, 0.005385f, 0, 0.999785f]),
                    Key(0.183333f, 1, 0.877887f,
                        [0, 0, 0, 0.123559f, 0, 0, -0.086733f, 0.079448f, 0.037843f, 0.010585f, -0.120505f, -0.025165f, 0.073883f, 0.09639f, -0.022739f, -0.115569f, -0.02046f, 0.038624f, 0.104231f, -0.066277f, -0.003156f, -0.030641f, 0.113882f, -0.036862f],
                        [0, 0, 0, 1, 0, -0.045868f, 0, 0.998948f, 0.030982f, 0.033823f, 0, 0.998948f, -0.045692f, -0.004013f, 0, 0.998948f, 0.036404f, -0.027904f, 0, 0.998948f, -0.007996f, 0.045166f, 0, 0.998948f, -0.024612f, -0.038706f, 0, 0.998948f, 0.044293f, 0.011917f, 0, 0.998948f]),
                    Key(0.1925f, 1, 0.928388f,
                        [0, 0, 0, 0.121429f, 0, 0, -0.085238f, 0.078079f, 0.037191f, 0.010402f, -0.118428f, -0.024732f, 0.07261f, 0.094728f, -0.022347f, -0.113578f, -0.020108f, 0.037959f, 0.102435f, -0.065134f, -0.003102f, -0.030113f, 0.111919f, -0.036227f],
                        [0, 0, 0, 1, 0, -0.066441f, 0, 0.99779f, 0.044878f, 0.048993f, 0, 0.99779f, -0.066186f, -0.005814f, 0, 0.99779f, 0.052732f, -0.04042f, 0, 0.99779f, -0.011582f, 0.065424f, 0, 0.99779f, -0.03565f, -0.056067f, 0, 0.99779f, 0.064159f, 0.017263f, 0, 0.99779f]),
                    Key(0.201667f, 1, 0.966874f,
                        [0, 0, 0, 0.119898f, 0, 0, -0.084163f, 0.077095f, 0.036722f, 0.010271f, -0.116935f, -0.02442f, 0.071694f, 0.093534f, -0.022065f, -0.112145f, -0.019854f, 0.03748f, 0.101143f, -0.064313f, -0.003063f, -0.029733f, 0.110508f, -0.03577f],
                        [0, 0, 0, 1, 0, -0.08122f, 0, 0.996696f, 0.054861f, 0.059891f, 0, 0.996696f, -0.080909f, -0.007107f, 0, 0.996696f, 0.064462f, -0.04941f, 0, 0.996696f, -0.014159f, 0.079976f, 0, 0.996696f, -0.04358f, -0.068538f, 0, 0.996696f, 0.078431f, 0.021102f, 0, 0.996696f]),
                    Key(0.210833f, 1, 0.991393f,
                        [0, 0, 0, 0.119092f, 0, 0, -0.083597f, 0.076576f, 0.036475f, 0.010202f, -0.116149f, -0.024256f, 0.071212f, 0.092905f, -0.021917f, -0.111392f, -0.019721f, 0.037228f, 0.100464f, -0.063881f, -0.003042f, -0.029533f, 0.109765f, -0.03553f],
                        [0, 0, 0, 1, 0, -0.088991f, 0, 0.996032f, 0.06011f, 0.065621f, 0, 0.996032f, -0.088649f, -0.007787f, 0, 0.996032f, 0.070629f, -0.054138f, 0, 0.996032f, -0.015513f, 0.087628f, 0, 0.996032f, -0.04775f, -0.075095f, 0, 0.996032f, 0.085935f, 0.023121f, 0, 0.996032f]),
                    Key(0.22f, 1, 1,
                        [0, 0, 0, 0.119f, 0, 0, -0.083533f, 0.076517f, 0.036447f, 0.010194f, -0.116059f, -0.024237f, 0.071157f, 0.092833f, -0.0219f, -0.111305f, -0.019705f, 0.037199f, 0.100386f, -0.063831f, -0.00304f, -0.02951f, 0.10968f, -0.035502f],
                        [0, 0, 0, 1, 0, -0.089879f, 0, 0.995953f, 0.06071f, 0.066276f, 0, 0.995953f, -0.089534f, -0.007864f, 0, 0.995953f, 0.071334f, -0.054678f, 0, 0.995953f, -0.015668f, 0.088502f, 0, 0.995953f, -0.048226f, -0.075844f, 0, 0.995953f, 0.086792f, 0.023352f, 0, 0.995953f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WoodBurst() => new() {
        HideBelowGround = true,
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeImpactForms",
                Parameters = [new() { Id = "profile", Values = [0] }, new() { Id = "contactRadius", Values = [0.9f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "wood_burst",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "heart",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_0",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_1",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_2",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_3",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_4",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "impact.volume"],
                Id = "lobe_5",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.9f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.981194f, -1.08978f, -0.91f],
                Maximum = [0.91f, 0.91f, 0.91f]
            }
        ],
        Motions = [],
    };
}
