namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription FoxBreath() => new() {
        Structure = new() {
            Kind = "volume",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeFoxBreath",
                Parameters = [
                    new() {
                        Id = "envelope",
                        Values = [0, 0.003f, 0.15f, 0.105f, 0.54f, 0.22f, 1.06f, 0.35f, 1.64f, 0.5f, 2.28f, 0.65f, 2.94f, 0.76f, 3.4f, 0.74f, 3.74f, 0.52f, 4.02f, 0.29f, 4.2f, 0.003f]
                    },
                    new() {
                        Id = "inner",
                        Values = [0, 0.00141f, 0.141f, 0.04935f, 0.5076f, 0.1034f, 0.9964f, 0.1645f, 1.5416f, 0.235f, 2.1432f, 0.3055f, 2.7636f, 0.3572f, 3.196f, 0.3478f, 3.5156f, 0.004f]
                    }
                ]
            },
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "fox_breath",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["breath.body", "breath.contact"], Id = "envelope", Surface = "flame_body", Pivot = [0, 0, 0] },
            new() { Roles = ["breath.heat"], Id = "core", Surface = "meteor_crown", Pivot = [0, 0, 0] }
        ],
        Anchors = [Socket("mouth", 0, [0, 0, 0], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("breath_0", 0, [0, 0.0049139815f, 0.28f], [0, 0.021000313f, 0.59f], 0.16f),
            Strike("breath_1", 0, [0, 0.028203214f, 0.69f], [0, 0.068349026f, 1.14f], 0.27f),
            Strike("breath_2", 0, [0, 0.08003648f, 1.26f], [0, 0.12355704f, 1.75f], 0.4f),
            Strike("breath_3", 0, [0, 0.1354873f, 1.93f], [0, 0.14998251f, 2.4f], 0.53f),
            Strike("breath_4", 0, [0, 0.14932357f, 2.52f], [0, 0.120769516f, 3.12f], 0.64f),
            Strike("breath_5", 0, [0, 0.11268108f, 3.22f], [0, 0.07742875f, 3.6f], 0.63f),
            Strike("breath_6", 0, [0, 0.070606686f, 3.67f], [0, 0.04692964f, 3.92f], 0.25f)
        ],
        Controls = [],
        Motions = [],
    };
}
