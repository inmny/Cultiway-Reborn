#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    public const string ArtifactVeil = "cultiway:artifact/veil", ArtifactWard = "cultiway:artifact/folded-guard",
        ArtifactWake = "cultiway:artifact/wind-wake", ArtifactRing = "cultiway:artifact/ring",
        ArtifactBeam = "cultiway:artifact/beam", ArtifactReservoir = "cultiway:artifact/reservoir";

    private void RegisterArtifactPainters(EffectRegistry registry)
    {
        registry.AddPainter(ArtifactVeil, (in EffectPose pose, List<PixelDraw> output) =>
            Sprite(Shape.Veil, 0, in pose, output, pose.Center, pose.Size.X, pose.Size.Z, pose.Tint));
        registry.AddPainter(ArtifactWard, (in EffectPose pose, List<PixelDraw> output) =>
            Sprite(Shape.FoldedWard, 0, in pose, output, pose.Center, pose.Size.X, pose.Size.Z, pose.Tint));
        registry.AddPainter(ArtifactWake, DrawWake);
        registry.AddPainter(ArtifactRing, DrawRing);
        registry.AddPainter(ArtifactBeam, DrawBeam);
        registry.AddPainter(ArtifactReservoir, (in EffectPose pose, List<PixelDraw> output) =>
            Sprite(Shape.Orbit, Frame(pose.Time), in pose, output, pose.Center, pose.Size.X, pose.Size.Z, pose.Tint));
    }

    private void DrawBeam(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 direction = Vector3.Normalize(pose.Forward);
        Vector3 reference = Math.Abs(direction.Z) > .94f ? Vector3.UnitY : Vector3.UnitZ;
        Vector3 across = Vector3.Normalize(Vector3.Cross(reference, direction));
        output.Add(new PixelDraw(Get(Shape.Beam, Frame(pose.Time)), pose.Center, direction * pose.Size.Y,
            across * pose.Size.X, PixelPlacement.Oriented, pose.Tint, light: true, relativeHeight: pose.RelativeHeight));
    }

    private void DrawWake(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 forward = FlatDirection(pose.Forward);
        Vector3 across = new(forward.Y, -forward.X, 0f);
        Vector3 direction = forward * pose.Size.Y + Vector3.UnitZ * pose.Size.Z;
        Panel(Shape.Wake, 0, in pose, output, pose.Center - direction * .5f,
            across * pose.Size.X, direction, pose.Tint);
    }

    private void DrawRing(in EffectPose pose, List<PixelDraw> output)
    {
        Vector3 normal = Vector3.Normalize(pose.Forward);
        Vector3 reference = Math.Abs(normal.Z) > .94f ? Vector3.UnitY : Vector3.UnitZ;
        Vector3 right = Vector3.Normalize(Vector3.Cross(reference, normal));
        Vector3 up = Vector3.Cross(normal, right);
        Panel(Shape.Ring, 0, in pose, output, pose.Center, right * pose.Size.X, up * pose.Size.Y, pose.Tint);
    }

    private static void PaintArtifactSilhouette(Shape shape, PixelSurface surface)
    {
        switch (shape)
        {
            case Shape.Veil:
                surface.Polygon(Gray(166, 111), new(0, 4), new(4, 22), new(17, 30), new(31, 31), new(42, 25),
                    new(48, 10), new(39, 2), new(29, 6), new(17, 4), new(7, 7));
                surface.Polygon(Gray(227, 187), new(1, 5), new(6, 22), new(16, 28), new(33, 30), new(42, 25),
                    new(30, 27), new(16, 25), new(10, 19), new(7, 7));
                surface.Polygon(Gray(208, 166), new(44, 20), new(48, 10), new(40, 2), new(34, 5), new(39, 5),
                    new(44, 13), new(42, 17));
                break;
            case Shape.FoldedWard:
                surface.Polygon(Gray(166, 139), new(0, 15), new(6, 23), new(15, 29), new(25, 32), new(39, 27),
                    new(48, 17), new(41, 6), new(26, 0), new(9, 6));
                surface.Polygon(Gray(230, 190), new(3, 15), new(9, 22), new(25, 30), new(19, 25), new(12, 19),
                    new(12, 11), new(18, 6), new(8, 8));
                surface.Polygon(Gray(206, 192), new(27, 30), new(39, 26), new(46, 17), new(41, 9), new(28, 2),
                    new(34, 8), new(40, 17), new(35, 25));
                surface.Polygon(Gray(230, 145), new(21, 25), new(26, 29), new(32, 23), new(33, 14), new(28, 5),
                    new(29, 14), new(27, 22));
                break;
            case Shape.Wake:
                surface.Polygon(Gray(157, 108), new(0, 1), new(10, 18), new(19, 30), new(24, 32), new(32, 29),
                    new(42, 14), new(48, 2), new(32, 9), new(23, 20), new(17, 16), new(10, 7));
                surface.Polygon(Gray(233, 182), new(1, 1), new(12, 18), new(21, 29), new(27, 30), new(23, 24),
                    new(19, 20), new(12, 9));
                surface.Polygon(Gray(201, 159), new(30, 27), new(34, 23), new(43, 12), new(47, 3), new(41, 9),
                    new(34, 17), new(27, 24));
                break;
        }
    }
}
#endif
