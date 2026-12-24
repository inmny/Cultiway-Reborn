namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription SignalSightTablet() => new() {
        Structure = new() {
            Kind = "articulated",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeObservedSignal",
                Parameters = [
                    new() {
                        Id = "outline",
                        Values = [-0.62f, -0.37f, -0.3f, -0.58f, 0.28f, -0.58f, 0.62f, -0.36f, 0.62f, 0.44f, 0.39f, 0.63f, -0.39f, 0.63f, -0.62f, 0.44f]
                    },
                    new() {
                        Id = "compass",
                        Values = [0, 0.49f, 0.41f, -0.09f, 0.15f, -0.1f, 0.08f, -0.41f, -0.08f, -0.41f, -0.15f, -0.1f, -0.41f, -0.09f]
                    }
                ]
            },
            Connections = [
                new() { Id = "ceramic/arrow", Parent = "ceramic", Child = "arrow", Position = [0, 0, 0.17f], Detachable = false }
            ],
            Changes = ["transform"]
        },
        ConformToGround = false,
        Id = "signal_sight_tablet",
        Forward = [0, 1, 0],
        Up = [0, 0, 1],
        Parts = [
            new() { Roles = ["signal.record"], Id = "ceramic", Surface = "signal_ceramic", Pivot = [0, 0, 0] },
            new() { Roles = ["signal.bearing"], Id = "arrow", Surface = "signal_gold", Pivot = [0, 0, 0] }
        ],
        Anchors = [Socket("bearing", 0, [0, 0, 0], [0, 1, 0])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [],
        Controls = [],
        Motions = [],
    };
}
