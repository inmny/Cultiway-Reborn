namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription EnergyRay() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeRay",
                Parameters = [new() { Id = "span.length", Values = [1] }, new() { Id = "span.radius", Values = [0.12f] }]
            },
            Changes = ["transform", "span", "material"]
        },
        ConformToGround = false,
        Id = "energy_ray",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel",
                Surface = "metal",
                Pivot = [0, 0, 0],
                Skin = true,
                UseMatterSurface = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 1], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("channel", 0, [0, 0, 0.12f], [0, 0, 0.88f], 0.12f, "origin", "extent")],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.12f, -0.12f, 0],
                Maximum = [0.12f, 0.12f, 0.12f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.12f, -0.12f, 0.88f],
                Maximum = [0.12f, 0.12f, 1]
            }
        ],
        Motions = [],
    };

    internal static FormDescription SolarRay() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeSourceRays",
                Parameters = [new() { Id = "span.length", Values = [2] }, new() { Id = "span.radius", Values = [0.25f] }]
            },
            Changes = ["transform", "span"]
        },
        ConformToGround = false,
        Id = "solar_ray",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel0",
                Surface = "solar_light",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel1",
                Surface = "solar_gold",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel2",
                Surface = "solar_gold",
                Pivot = [0, 0, 0],
                Skin = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 2], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("channel0", 0, [0, 0, 0.25f], [0, 0, 1.75f], 0.25f, "origin", "extent"),
            Strike("channel1", 1, [-0.2f, 0, 0.25f], [-0.2f, 0, 1.75f], 0.25f, "origin", "extent"),
            Strike("channel2", 2, [0.2f, 0, 0.25f], [0.2f, 0, 1.75f], 0.25f, "origin", "extent")
        ],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.45f, -0.25f, 0],
                Maximum = [0.45f, 0.25f, 0.25f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.45f, -0.25f, 1.75f],
                Maximum = [0.45f, 0.25f, 2]
            }
        ],
        Motions = [],
    };

    internal static FormDescription SolarRayLuminous() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeLuminousRays",
                Parameters = [new() { Id = "span.length", Values = [2] }, new() { Id = "span.radius", Values = [0.15f] }]
            },
            Changes = ["transform", "span"]
        },
        ConformToGround = false,
        Id = "solar_ray_luminous",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel0",
                Surface = "solar_beam_edge",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel1",
                Surface = "solar_beam_flank",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel2",
                Surface = "solar_beam_flank",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "luminous_core",
                Surface = "solar_beam_core",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body"],
                Id = "solar_seed",
                Surface = "solar_kernel",
                Pivot = [0, 0, 0],
                Control = "origin"
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 2], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("channel0", 0, [0, 0, 0.15f], [0, 0, 1.85f], 0.15f, "origin", "extent"),
            Strike("channel1", 1, [-0.12f, 0, 0.15f], [-0.12f, 0, 1.85f], 0.15f, "origin", "extent"),
            Strike("channel2", 2, [0.12f, 0, 0.15f], [0.12f, 0, 1.85f], 0.15f, "origin", "extent")
        ],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.27f, -0.15f, 0],
                Maximum = [0.27f, 0.15f, 0.293164f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.27f, -0.15f, 1.85f],
                Maximum = [0.27f, 0.15f, 2]
            }
        ],
        Motions = [],
    };

    internal static FormDescription SpiritRay() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeSourceRays",
                Parameters = [new() { Id = "span.length", Values = [2] }, new() { Id = "span.radius", Values = [0.6f] }]
            },
            Changes = ["transform", "span"]
        },
        ConformToGround = false,
        Id = "spirit_ray",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel0",
                Surface = "spirit_pearl",
                Pivot = [0, 0, 0],
                Skin = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 2], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("channel0", 0, [0, 0, 0.6f], [0, 0, 1.4f], 0.6f, "origin", "extent")],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.6f, -0.6f, 0],
                Maximum = [0.6f, 0.6f, 0.6f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.6f, -0.6f, 1.4f],
                Maximum = [0.6f, 0.6f, 2]
            }
        ],
        Motions = [],
    };

    internal static FormDescription SpiritRayLuminous() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeLuminousRays",
                Parameters = [new() { Id = "span.length", Values = [2] }, new() { Id = "span.radius", Values = [0.3f] }]
            },
            Changes = ["transform", "span"]
        },
        ConformToGround = false,
        Id = "spirit_ray_luminous",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "channel0",
                Surface = "spirit_beam_edge",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "luminous_core",
                Surface = "spirit_beam_core",
                Pivot = [0, 0, 0],
                Skin = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 2], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("channel0", 0, [0, 0, 0.3f], [0, 0, 1.7f], 0.3f, "origin", "extent")],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.3f, -0.3f, 0],
                Maximum = [0.3f, 0.3f, 0.3f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.3f, -0.3f, 1.7f],
                Maximum = [0.3f, 0.3f, 2]
            }
        ],
        Motions = [],
    };

    internal static FormDescription ThunderChannel() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeThunderChannel",
                Parameters = [new() { Id = "span.length", Values = [2] }, new() { Id = "span.radius", Values = [0.12f] }]
            },
            Changes = ["transform", "span"]
        },
        ConformToGround = false,
        Id = "thunder_channel",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "body",
                Surface = "thunder_corona",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "core",
                Surface = "thunder_arc",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "fork_left",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Skin = true
            },
            new() {
                Roles = ["channel.body", "channel.surface"],
                Id = "fork_right",
                Surface = "thunder_arc_fork",
                Pivot = [0, 0, 0],
                Skin = true
            }
        ],
        Anchors = [
            new() { BuildAt = 0, Id = "start", Part = 0, Position = [0, 0, 0], Direction = [0, 0, -1], Control = "origin" },
            new() { BuildAt = 0, Id = "end", Part = 0, Position = [0, 0, 2], Direction = [0, 0, 1], Control = "extent" }
        ],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [Strike("channel", 0, [0, 0, 0.12f], [0, 0, 1.88f], 0.12f, "origin", "extent")],
        Controls = [
            new() {
                Id = "origin",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.12f, -0.12f, 0],
                Maximum = [0.12f, 0.12f, 1.77f]
            },
            new() {
                Id = "extent",
                Parent = "",
                Position = [0, 0, 0],
                Rotation = [0, 0, 0, 1],
                Minimum = [-0.12f, -0.12f, 0.29f],
                Maximum = [0.12f, 0.12f, 2]
            }
        ],
        Motions = [],
    };
}
