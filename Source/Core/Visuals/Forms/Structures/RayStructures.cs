namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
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
}
