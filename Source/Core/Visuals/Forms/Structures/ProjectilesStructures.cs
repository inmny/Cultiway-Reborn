namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription IceShard() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "size", Values = [0.59f, 0.46f, 1.42f] }, new() { Id = "centre", Values = [0.0825f, 0, 0.23f] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "ice_shard",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "shard",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "ice_edge",
                Surface = "shared_ice_fracture",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, -0.12f], [0.05f, 0, 0.22f], 0.1f, "root", "root"),
            Strike("core_1", 0, [0.08f, 0, 0.25f], [0.13f, 0, 0.62f], 0.04f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.203843f, -0.233726f, -0.48f],
                Maximum = [0.357464f, 0.225486f, 0.94f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.01f, -0.005833f], [0, 0, 0.017082f, 0.999854f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.02f, -0.011667f], [0, 0, 0.03416f, 0.999416f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.03f, -0.0175f], [0, 0, 0.051228f, 0.998687f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.04f, -0.023333f], [0, 0, 0.06828f, 0.997666f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.05f, -0.029167f], [0, 0, 0.085313f, 0.996354f]),
                    Key(0.125f, 1, 0.5f, [0, 0.06f, -0.035f], [0, 0, 0.102321f, 0.994751f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.07f, -0.040833f], [0, 0, 0.119298f, 0.992858f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.08f, -0.046667f], [0, 0, 0.136242f, 0.990676f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.09f, -0.0525f], [0, 0, 0.153145f, 0.988204f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.1f, -0.058333f], [0, 0, 0.170003f, 0.985443f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.11f, -0.064167f], [0, 0, 0.186813f, 0.982396f]),
                    Key(0.25f, 1, 1, [0, 0.12f, -0.07f], [0, 0, 0.203567f, 0.979061f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription RockProjectile() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "radius", Values = [0.52f] }, new() { Id = "slabs", Values = [3] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "rock_projectile",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "boulder",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "shoulder",
                Surface = "stone_ridge",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "underside",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.08f], [0, 0, 0.08f], 0.34f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.543976f, -0.43368f, -0.54f],
                Maximum = [0.580655f, 0.50751f, 0.54f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.01f, -0.005833f], [0, 0, 0.017082f, 0.999854f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.02f, -0.011667f], [0, 0, 0.03416f, 0.999416f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.03f, -0.0175f], [0, 0, 0.051228f, 0.998687f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.04f, -0.023333f], [0, 0, 0.06828f, 0.997666f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.05f, -0.029167f], [0, 0, 0.085313f, 0.996354f]),
                    Key(0.125f, 1, 0.5f, [0, 0.06f, -0.035f], [0, 0, 0.102321f, 0.994751f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.07f, -0.040833f], [0, 0, 0.119298f, 0.992858f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.08f, -0.046667f], [0, 0, 0.136242f, 0.990676f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.09f, -0.0525f], [0, 0, 0.153145f, 0.988204f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.1f, -0.058333f], [0, 0, 0.170003f, 0.985443f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.11f, -0.064167f], [0, 0, 0.186813f, 0.982396f]),
                    Key(0.25f, 1, 1, [0, 0.12f, -0.07f], [0, 0, 0.203567f, 0.979061f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription SpiritBolt() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "radius", Values = [0.36f] }, new() { Id = "lobes", Values = [4] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "spirit_bolt",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "pearl",
                Surface = "spirit_core",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "lobe_0",
                Surface = "spirit_pearl",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "lobe_1",
                Surface = "spirit_pearl",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "lobe_2",
                Surface = "spirit_pearl",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "lobe_3",
                Surface = "spirit_pearl",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.31f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.4376f, -0.4376f, -0.523f],
                Maximum = [0.4376f, 0.4376f, 0.36f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription WindBullet() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "radius", Values = [0.405f] }, new() { Id = "rolls", Values = [1.12f] }]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "wind_bullet",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "heart",
                Surface = "wind_pressure",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "flow_0",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "flow_1",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.12f], [0, 0, 0.12f], 0.21f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.414114f, -0.399439f, -0.56f],
                Maximum = [0.414114f, 0.399439f, 0.436313f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, 0.01f, -0.005833f], [0, 0, 0.017082f, 0.999854f]),
                    Key(0.041667f, 1, 0.074075f, [0, 0.02f, -0.011667f], [0, 0, 0.03416f, 0.999416f]),
                    Key(0.0625f, 1, 0.15625f, [0, 0.03f, -0.0175f], [0, 0, 0.051228f, 0.998687f]),
                    Key(0.083333f, 1, 0.259257f, [0, 0.04f, -0.023333f], [0, 0, 0.06828f, 0.997666f]),
                    Key(0.104167f, 1, 0.376159f, [0, 0.05f, -0.029167f], [0, 0, 0.085313f, 0.996354f]),
                    Key(0.125f, 1, 0.5f, [0, 0.06f, -0.035f], [0, 0, 0.102321f, 0.994751f]),
                    Key(0.145833f, 1, 0.623841f, [0, 0.07f, -0.040833f], [0, 0, 0.119298f, 0.992858f]),
                    Key(0.166667f, 1, 0.740743f, [0, 0.08f, -0.046667f], [0, 0, 0.136242f, 0.990676f]),
                    Key(0.1875f, 1, 0.84375f, [0, 0.09f, -0.0525f], [0, 0, 0.153145f, 0.988204f]),
                    Key(0.208333f, 1, 0.925925f, [0, 0.1f, -0.058333f], [0, 0, 0.170003f, 0.985443f]),
                    Key(0.229167f, 1, 0.980325f, [0, 0.11f, -0.064167f], [0, 0, 0.186813f, 0.982396f]),
                    Key(0.25f, 1, 1, [0, 0.12f, -0.07f], [0, 0, 0.203567f, 0.979061f])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WindBullet1() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "radius", Values = [0.415f] }, new() { Id = "folds", Values = [3] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "wind_bullet_1",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "heart",
                Surface = "wind_pressure",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "fold_0",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "fold_1",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "fold_2",
                Surface = "wind_open",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, -0.12f], [0, 0, 0.15f], 0.27f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.381527f, -0.389433f, -0.447602f],
                Maximum = [0.4115f, 0.389433f, 0.447602f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription YangBolt() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "petals", Values = [6] }, new() { Id = "radius", Values = [0.56f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "yang_bolt",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "heart",
                Surface = "aegis_solar",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_0",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_1",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_2",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_3",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_4",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "petal_5",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.28f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.494161f, -0.32f, -0.5612f],
                Maximum = [0.494161f, 0.32f, 0.5612f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription YinBolt() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeProjectileForms",
                Parameters = [new() { Id = "radius", Values = [0.43f] }, new() { Id = "arc", Values = [4.555309f] }]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "yin_bolt",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "heart",
                Surface = "yin_depth",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "moon",
                Surface = "yin_moon",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "tip_-1",
                Surface = "yin_moon",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "projectile.core"],
                Id = "tip_1",
                Surface = "yin_moon",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" }],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("core_0", 0, [0, 0, 0], [0, 0, 0], 0.28f, "root", "root")],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.32f, -0.32f, -0.529853f],
                Maximum = [0.61f, 0.32f, 0.529853f]
            }
        ],
        Motions = [],
    };
}
