namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription GoldenNeedle() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() {
                        Id = "golden",
                        Values = [-0.04f, 0.005f, 0.1f, 0.075f, 0.32f, 0.09f, 1.45f, 0.07f, 1.88f, 0.025f, 2.12f, 0.002f]
                    },
                    new() { Id = "weight", Values = [-0.32f, 0.006f, -0.28f, 0.062f, -0.17f, 0.11f, -0.06f, 0.087f, 0.14f, 0.068f] },
                    new() { Id = "sides", Values = [10] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "golden_needle",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "metal_needle",
                Surface = "gold",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "counterweight",
                Surface = "gold",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "collar",
                Surface = "gold",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 2.12f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.15f], [0, 0, 1.4f], 0.055f, "root", "root"),
            Strike("core_1", 0, [0, 0, 1.4f], [0, 0, 1.83f], 0.025f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.11f, -0.11f, -0.32f],
                Maximum = [0.11f, 0.11f, 2.12f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription IceLance() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() { Id = "ice", Values = [-0.03f, 0.08f, 0.2f, 0.15f, 1.3f, 0.18f, 1.68f, 0.27f, 1.98f, 0.23f, 2.6f, 0.002f] },
                    new() { Id = "sides", Values = [6] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "ice_lance",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "prismatic_lance",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "white_ridge",
                Surface = "shared_ice_fracture",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "ice_ridge",
                Surface = "shared_clear_ice",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 2.6f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.18f], [0, 0, 1.3f], 0.1f, "root", "root"),
            Strike("core_1", 0, [0, 0, 1.35f], [0, 0, 1.88f], 0.14f, "root", "root"),
            Strike("core_2", 0, [0, 0, 1.9f], [0, 0, 2.32f], 0.045f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.27f, -0.187061f, -0.03f],
                Maximum = [0.27f, 0.187061f, 2.6f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription LightningSpear() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() {
                        Id = "lightning",
                        Values = [-0.04f, 0.045f, 0.18f, 0.15f, 0.9f, 0.13f, 1.15f, 0.3f, 1.42f, 0.18f, 1.65f, 0.36f, 1.98f, 0.23f, 2.46f, 0.003f]
                    },
                    new() {
                        Id = "lightningSpine",
                        Values = [-0.11f, 0.012f, 0.11f, 0.11f, 0.42f, 0.14f, 0.93f, 0.12f, 1.24f, 0.145f, 1.71f, 0.19f, 2.24f, 0.025f]
                    },
                    new() { Id = "sides", Values = [8] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "lightning_spear",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "charged_lance",
                Surface = "thunder_body",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "bright_spine",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "return_spine",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 2.46f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.16f], [0, 0, 0.85f], 0.09f, "root", "root"),
            Strike("core_1", 0, [0, 0, 0.85f], [0, 0, 1.3f], 0.1f, "root", "root"),
            Strike("core_2", 0, [0, 0, 1.35f], [0, 0, 1.95f], 0.13f, "root", "root"),
            Strike("core_3", 0, [0, 0, 1.98f], [0, 0, 2.25f], 0.045f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.36f, -0.306f, -0.11f],
                Maximum = [0.36f, 0.306f, 2.46f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription PoisonNeedle() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() {
                        Id = "poison",
                        Values = [-0.04f, 0.012f, 0.18f, 0.08f, 0.48f, 0.17f, 0.82f, 0.18f, 1.2f, 0.11f, 1.67f, 0.045f, 1.94f, 0.002f]
                    },
                    new() { Id = "sides", Values = [16] }
                ]
            },
            Changes = ["transform", "material"]
        },
        ConformToGround = false,
        Id = "poison_needle",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "venom_spindle",
                Surface = "poison_liquid",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 1.94f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.22f], [0, 0, 0.4f], 0.055f, "root", "root"),
            Strike("core_1", 0, [0, 0, 0.45f], [0, 0, 0.9f], 0.12f, "root", "root"),
            Strike("core_2", 0, [0, 0, 0.9f], [0, 0, 1.35f], 0.065f, "root", "root"),
            Strike("core_3", 0, [0, 0, 1.35f], [0, 0, 1.72f], 0.025f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.18f, -0.18f, -0.04f],
                Maximum = [0.18f, 0.18f, 1.94f]
            }
        ],
        Motions = [],
    };

    internal static FormDescription PoisonNeedle0() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() {
                        Id = "poison",
                        Values = [-0.04f, 0.012f, 0.18f, 0.08f, 0.48f, 0.17f, 0.82f, 0.18f, 1.2f, 0.11f, 1.67f, 0.045f, 1.94f, 0.002f]
                    },
                    new() { Id = "sides", Values = [16] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "poison_needle_0",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "venom_spindle",
                Surface = "poison_liquid",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "reservoir",
                Surface = "poison_glaze",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "sharp_point",
                Surface = "poison_glaze",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "rear_collar",
                Surface = "poison_liquid",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 1.94f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.22f], [0, 0, 0.4f], 0.055f, "root", "root"),
            Strike("core_1", 0, [0, 0, 0.45f], [0, 0, 0.9f], 0.12f, "root", "root"),
            Strike("core_2", 0, [0, 0, 0.9f], [0, 0, 1.35f], 0.065f, "root", "root"),
            Strike("core_3", 0, [0, 0, 1.35f], [0, 0, 1.72f], 0.025f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.183034f, -0.18f, -0.04f],
                Maximum = [0.182938f, 0.18f, 1.94f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription StoneCone() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() {
                        Id = "stone",
                        Values = [-0.06f, 0.37f, 0.16f, 0.48f, 0.58f, 0.43f, 1.1f, 0.3f, 1.52f, 0.15f, 1.96f, 0.008f]
                    },
                    new() { Id = "sides", Values = [7] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "stone_cone",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "rock_core",
                Surface = "stone_strata",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "shoulder",
                Surface = "stone",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "split",
                Surface = "stone_ridge",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 0, Position = [0, 0, 1.96f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.2f], [0, 0, 0.52f], 0.3f, "root", "root"),
            Strike("core_1", 0, [0, 0, 0.52f], [0, 0, 0.96f], 0.24f, "root", "root"),
            Strike("core_2", 0, [0, 0, 0.96f], [0, 0, 1.3f], 0.14f, "root", "root"),
            Strike("core_3", 0, [0, 0, 1.3f], [0, 0, 1.68f], 0.055f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.469938f, -0.4153f, -0.06f],
                Maximum = [0.517107f, 0.413522f, 1.96f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };

    internal static FormDescription WoodSpear() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makePiercingForms",
                Parameters = [
                    new() { Id = "shaft", Values = [-0.04f, 0.1f, 0.12f, 0.14f, 1.5f, 0.115f, 1.82f, 0.1f] },
                    new() { Id = "head", Values = [1.4f, 0.08f, 1.65f, 0.31f, 1.96f, 0.22f, 2.44f, 0.002f] },
                    new() { Id = "sides", Values = [12] }
                ]
            },
            Changes = ["transform", "material", "motion"]
        },
        ConformToGround = false,
        Id = "wood_spear",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "wood_shaft",
                Surface = "wood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "leaf_point",
                Surface = "wood_heartwood",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "growth_collar",
                Surface = "wood_bark",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            },
            new() {
                Roles = ["projectile.body", "piercing.core"],
                Id = "fresh_leaf",
                Surface = "wood_leaf",
                Pivot = [0, 0, 0],
                Control = "root",
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "root", Part = 0, Position = [0, 0, 0], Direction = [0, 0, 1], Control = "root" },
            new() { BuildAt = 0, Id = "tip", Part = 1, Position = [0, 0, 2.44f], Direction = [0, 0, 1], Control = "root" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("core_0", 0, [0, 0, 0.13f], [0, 0, 1.45f], 0.08f, "root", "root"),
            Strike("core_1", 1, [0, 0, 1.58f], [0, 0, 1.92f], 0.075f, "root", "root"),
            Strike("core_2", 1, [0, 0, 1.96f], [0, 0, 2.26f], 0.025f, "root", "root")
        ],
        Controls = [
            new() {
                Id = "root",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.31f, -0.14537f, -0.04f],
                Maximum = [0.328818f, 0.144549f, 2.44f]
            }
        ],
        Motions = [
            new() {
                Id = "dissolve",
                Duration = 0.25f,
                Loop = false,
                Keys = [
                    Key(0, 1, 0, [0, 0, 0], [0, 0, 0, 1]),
                    Key(0.020833f, 1, 0.019675f, [0, -0.010833f, -0.004167f], [0, 0, 0, 1]),
                    Key(0.041667f, 1, 0.074075f, [0, -0.021667f, -0.008333f], [0, 0, 0, 1]),
                    Key(0.0625f, 1, 0.15625f, [0, -0.0325f, -0.0125f], [0, 0, 0, 1]),
                    Key(0.083333f, 1, 0.259257f, [0, -0.043333f, -0.016667f], [0, 0, 0, 1]),
                    Key(0.104167f, 1, 0.376159f, [0, -0.054167f, -0.020833f], [0, 0, 0, 1]),
                    Key(0.125f, 1, 0.5f, [0, -0.065f, -0.025f], [0, 0, 0, 1]),
                    Key(0.145833f, 1, 0.623841f, [0, -0.075833f, -0.029167f], [0, 0, 0, 1]),
                    Key(0.166667f, 1, 0.740743f, [0, -0.086667f, -0.033333f], [0, 0, 0, 1]),
                    Key(0.1875f, 1, 0.84375f, [0, -0.0975f, -0.0375f], [0, 0, 0, 1]),
                    Key(0.208333f, 1, 0.925925f, [0, -0.108333f, -0.041667f], [0, 0, 0, 1]),
                    Key(0.229167f, 1, 0.980325f, [0, -0.119167f, -0.045833f], [0, 0, 0, 1]),
                    Key(0.25f, 1, 1, [0, -0.13f, -0.05f], [0, 0, 0, 1])
                ],
                Markers = []
            }
        ],
    };
}
