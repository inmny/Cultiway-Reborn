namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    internal static FormDescription HornThunder() => new() {
        Structure = new() {
            Kind = "rigid",
            UnitInTiles = 1,
            Generation = new() {
                Source = nameof(ActionStructures),
                Entry = "makeHorn",
                Parameters = [
                    new() { Id = "length", Values = [1] },
                    new() { Id = "radii", Values = [0.16f, 0.085f, 0.065f] },
                    new() { Id = "rows", Values = [28, 18, 16] },
                    new() { Id = "sides", Values = [16, 12, 12] }
                ]
            },
            Connections = [
                new() {
                    Id = "crown/fork_left",
                    Parent = "crown",
                    Child = "fork_left",
                    Position = [0.035f, -0.025f, 0.38f],
                    Detachable = true
                },
                new() {
                    Id = "crown/fork_right",
                    Parent = "crown",
                    Child = "fork_right",
                    Position = [0.03f, -0.035f, 0.56f],
                    Detachable = true
                }
            ],
            Changes = ["transform", "material", "separate"]
        },
        ConformToGround = false,
        Id = "horn_thunder",
        Forward = [0, 0, 1],
        Up = [0, 1, 0],
        Parts = [
            new() { Roles = ["organ.horn"], Id = "crown", Surface = "horn", Pivot = [0, 0, 0], UseMatterSurface = true },
            new() {
                Roles = ["organ.horn.branch"],
                Id = "fork_left",
                Surface = "horn",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            },
            new() {
                Roles = ["organ.horn.branch"],
                Id = "fork_right",
                Surface = "horn",
                Pivot = [0, 0, 0],
                UseMatterSurface = true
            }
        ],
        Anchors = [Socket("mount", 0, [0, 0, 0], [0, 0, 1]), Socket("cast", 0, [0, 0, 1], [0, 0, 1])],
        Held = new() { Groups = [], Scale = 0 },
        Contacts = [
            Strike("crown.0", 0, [0, 0, 0], [0.024047f, -0.006667f, 0.070007f], 0.167203f),
            Strike("crown.1", 0, [0.024047f, -0.006667f, 0.070007f], [0.049834f, -0.013385f, 0.139403f], 0.15345f),
            Strike("crown.2", 0, [0.049834f, -0.013385f, 0.139403f], [0.071035f, -0.019961f, 0.210307f], 0.1403f),
            Strike("crown.3", 0, [0.071035f, -0.019961f, 0.210307f], [0.080576f, -0.026109f, 0.283636f], 0.138272f),
            Strike("crown.4", 0, [0.080576f, -0.026109f, 0.283636f], [0.076238f, -0.032624f, 0.357491f], 0.129102f),
            Strike("crown.5", 0, [0.076238f, -0.032624f, 0.357491f], [0.063441f, -0.038846f, 0.430433f], 0.116334f),
            Strike("crown.6", 0, [0.063441f, -0.038846f, 0.430433f], [0.046469f, -0.043463f, 0.502656f], 0.10587f),
            Strike("crown.7", 0, [0.046469f, -0.043463f, 0.502656f], [0.028842f, -0.044962f, 0.574844f], 0.101509f),
            Strike("crown.8", 0, [0.028842f, -0.044962f, 0.574844f], [0.006169f, -0.042228f, 0.645534f], 0.086063f),
            Strike("crown.9", 0, [0.006169f, -0.042228f, 0.645534f], [-0.020283f, -0.036473f, 0.714763f], 0.073149f),
            Strike("crown.10", 0, [-0.020283f, -0.036473f, 0.714763f], [-0.041145f, -0.028839f, 0.78562f], 0.066746f),
            Strike("crown.11", 0, [-0.041145f, -0.028839f, 0.78562f], [-0.042166f, -0.020318f, 0.85905f], 0.054259f),
            Strike("crown.12", 0, [-0.042166f, -0.020318f, 0.85905f], [-0.022572f, -0.010271f, 0.929951f], 0.037818f),
            Strike("crown.13", 0, [-0.022572f, -0.010271f, 0.929951f], [0, 0, 1], 0.023691f),
            Strike("fork_left.0", 1, [0.035f, -0.025f, 0.38f], [-0.021815f, -0.022604f, 0.404785f], 0.088828f),
            Strike("fork_left.1", 1, [-0.021815f, -0.022604f, 0.404785f], [-0.079188f, -0.020379f, 0.428297f], 0.080783f),
            Strike("fork_left.2", 1, [-0.079188f, -0.020379f, 0.428297f], [-0.134714f, -0.017622f, 0.455755f], 0.071488f),
            Strike("fork_left.3", 1, [-0.134714f, -0.017622f, 0.455755f], [-0.184408f, -0.013579f, 0.492462f], 0.062054f),
            Strike("fork_left.4", 1, [-0.184408f, -0.013579f, 0.492462f], [-0.227057f, -0.008204f, 0.537144f], 0.054077f),
            Strike("fork_left.5", 1, [-0.227057f, -0.008204f, 0.537144f], [-0.26418f, -0.002199f, 0.586455f], 0.045406f),
            Strike("fork_left.6", 1, [-0.26418f, -0.002199f, 0.586455f], [-0.295239f, 0.003923f, 0.639764f], 0.037673f),
            Strike("fork_left.7", 1, [-0.295239f, 0.003923f, 0.639764f], [-0.313008f, 0.00961f, 0.698605f], 0.029009f),
            Strike("fork_left.8", 1, [-0.313008f, 0.00961f, 0.698605f], [-0.32f, 0.015f, 0.76f], 0.018078f),
            Strike("fork_right.0", 2, [0.03f, -0.035f, 0.56f], [0.084967f, -0.029313f, 0.585056f], 0.067928f),
            Strike("fork_right.1", 2, [0.084967f, -0.029313f, 0.585056f], [0.140313f, -0.02377f, 0.609328f], 0.059044f),
            Strike("fork_right.2", 2, [0.140313f, -0.02377f, 0.609328f], [0.191096f, -0.016777f, 0.6415f], 0.051563f),
            Strike("fork_right.3", 2, [0.191096f, -0.016777f, 0.6415f], [0.229164f, -0.007283f, 0.687572f], 0.046342f),
            Strike("fork_right.4", 2, [0.229164f, -0.007283f, 0.687572f], [0.256208f, 0.003418f, 0.740737f], 0.041239f),
            Strike("fork_right.5", 2, [0.256208f, 0.003418f, 0.740737f], [0.269927f, 0.01472f, 0.798536f], 0.032081f),
            Strike("fork_right.6", 2, [0.269927f, 0.01472f, 0.798536f], [0.255651f, 0.025293f, 0.85589f], 0.022881f),
            Strike("fork_right.7", 2, [0.255651f, 0.025293f, 0.85589f], [0.23f, 0.035f, 0.91f], 0.014547f)
        ],
        Controls = [],
        Motions = [],
    };
}
