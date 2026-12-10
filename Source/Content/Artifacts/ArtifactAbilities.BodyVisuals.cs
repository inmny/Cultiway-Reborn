using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Components;
using UnityEngine;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    /// <summary>按实际部件指定随身原件的姿态，远处画面继续读对应能力的结果。</summary>
    private static void ConfigureFollowingBodies()
    {
        var core = ArtifactBodyAnchorRef.Appearance("core", "focus");
        var collar = ArtifactBodyAnchorRef.Appearance("collar", "throat");
        var rightSleeve = ArtifactBodyAnchorRef.Appearance("sleeves", "right_cuff");
        var leftSleeve = ArtifactBodyAnchorRef.Appearance("sleeves", "left_cuff");
        var mirror = ArtifactBodyAnchorRef.Appearance("surface", "center");
        CelestialPearlGuard.area_look = LinkedPearlResonance.area_look = ArtifactAreaLook.Pearl;
        CloudRobeShield.area_look = DamageDiversion.area_look = ArtifactAreaLook.Veil;
        FivePhasePearlStrike.area_body = new(5.2f, 4.5f, default, core, fill: .28f,
            motion: new(new(new Vector3(-18f, -52f, -20f), 1.46f), new(new Vector3(10f, 0f, 19f), .90f),
                new(new Vector3(0f, -12f, 6f), 1.12f), readyTime: .085f, pulseDrop: .29f));
        CelestialPearlGuard.area_body = new(3.8f, 2.6f, default, core, fill: .26f,
            motion: new(new(new Vector3(-12f, -23f, -24f), .46f), new(new Vector3(8f, 12f, 21f), .31f),
                new(new Vector3(0f, 0f, 7f), .45f), readyTime: .065f));
        LinkedPearlResonance.area_body = new(3.5f, 2.45f, default, core, fill: .27f,
            motion: new(new(new Vector3(6f, -42f, -22f), .66f), new(new Vector3(11f, 12f, 15f), .64f),
                new(new Vector3(6f, 0f, 2f), .62f), readyTime: .065f));
        CloudRobeShield.area_body = new(4.2f, 3.1f, default, rightSleeve, fill: .23f, pivot: collar,
            reverseOutlet: leftSleeve, motion: new(new(new Vector3(-6f, 0f, -20f), .19f),
                new(new Vector3(16f, -9f, 18f), .25f), new(new Vector3(6f, 0f, 6f), .20f), readyTime: .065f));
        HeavenlyConcealment.area_body = new(4.35f, 3.2f, default, collar, fill: .18f,
            motion: new(new(new Vector3(-14f, 8f, -26f), .38f), new(new Vector3(12f, 16f, 8f), .15f),
                new(new Vector3(12f, 0f, 0f), .12f), readyTime: .12f));
        DamageDiversion.area_body = new(4.45f, 3.35f, default, rightSleeve, fill: .22f, pivot: collar,
            reverseOutlet: leftSleeve, motion: new(new(new Vector3(12f, -20f, -27f), .32f),
                new(new Vector3(-10f, 20f, 28f), .42f), new(new Vector3(6f, 0f, 5f), .34f), readyTime: .065f));
        SoulCapturingStasis.area_body = new(4.75f, 4.1f, default, mirror, fill: .17f,
            motion: new(new(new Vector3(-10f, -62f, -23f), .77f), new(new Vector3(14f, 4f, 15f), .88f),
                new(new Vector3(7f, -12f, 4f), .72f), readyTime: .065f));
        SpellReflection.area_body = new(4.6f, 3.8f, default, mirror, fill: .17f,
            motion: new(new(new Vector3(4f, -30f, -29f), .92f), new(new Vector3(7f, 21f, 18f), .68f),
                new(new Vector3(6f, -8f, 4f), .76f), readyTime: .06f));
        MeridianSealing.area_body = new(4.7f, 3.85f, default, ArtifactBodyAnchorRef.Appearance("face", "focus"), fill: .22f,
            motion: new(new(new Vector3(-10f, -11f, -27f), 1.45f), new(new Vector3(22f, 0f, 15f), .68f),
                new(new Vector3(12f, 0f, 4f), .78f), readyTime: .065f));
        TowerShadowProjection.area_body = new(5.2f, 4.35f, default, ArtifactBodyAnchorRef.Appearance("base", "center"),
            fill: .18f, motion: new(new(new Vector3(-16f, 0f, -31f), .66f), new(new Vector3(16f, 4f, 10f), .93f),
                new(new Vector3(8f, -8f, 2f), .74f), readyTime: .16f));
        SpiritHostManifestation.area_body = new(5.5f, 4.5f, default, ArtifactBodyAnchorRef.Appearance("cloth", "focus"),
            fill: .22f, pivot: ArtifactBodyAnchorRef.Appearance("pole", "base"),
            motion: new(new(new Vector3(2f, -22f, -40f), .49f), new(new Vector3(8f, 22f, 28f), .66f),
                new(new Vector3(9f, 0f, 3f), .55f), readyTime: .09f));
    }
}
