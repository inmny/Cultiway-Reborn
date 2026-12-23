using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals;
using Cultiway.Core.Components;
using UnityEngine;
using System;
using Cultiway.Core.Skills.Visuals;

namespace Cultiway.Content;

public partial class ArtifactAbilities
{
    private static void ConfigureVisuals()
    {
        ConfigureFlyingSwordVisuals();
        DingAlchemyAssist.Visualize(Theme(SkillVfxElements.Fire.AccentColor));
        ConfigureGuardianWardVisuals();
        ConfigureMirrorInsightVisuals();
        VitalityRenewal.Visualize(Theme(SkillVfxElements.Wood.AccentColor));
        SpiritReservoir.Visualize(Theme(SkillVfxElements.Pos.AccentColor));
        ConfigureShapeAbilityVisuals();
        ConfigureVehicleAbilityVisuals();
        ConfigureArtifactSpiritAbilityVisuals();
    }

    private static void ConfigureFlyingSwordVisuals()
    {
        FlyingSwordAttack.Visualize(new ArtifactAbilityVisualProfile
            {
                fallback_theme = ArtifactVisualTheme.FromPrimary(SkillVfxElements.Metal.AccentColor),
        });
    }

    private static void ConfigureGuardianWardVisuals()
    {
        ArtifactProjectionVisualCue ready = new()
        {
            anchor = ArtifactVisualAnchorKind.Artifact,
            offset = new Vector3(0f, 0f, .13f),
            start_scale = 1f,
            end_scale = 1f,
            alpha = .34f,
            fade_out = false,
            follow_artifact_rotation = true,
        };
        GuardianWard.Visualize(new ArtifactAbilityVisualProfile
            {
                fallback_theme = ArtifactVisualTheme.FromPrimary(SkillVfxElements.Metal.AccentColor),
            }
            .Loop(
                "guardian_ready",
                ready,
                context => ArtifactAbilityLifecycle.CanHandleEvent(GuardianWard,
                    new ArtifactAbilityExecutionContext(context.controller, context.artifact, context.control_state),
                    context.ability, context.runtime),
                "artifact.guardian.ready",
                ArtifactVisualStackPolicy.Strongest,
                context => context.ability.GetNumber(DamageReduction))
            );
    }

    private static void ConfigureMirrorInsightVisuals()
    {
        ArtifactProjectionVisualCue reflectedLight = new()
        {
            anchor = ArtifactVisualAnchorKind.Artifact,
            offset = new Vector3(0f, 0f, .16f),
            start_scale = .94f,
            end_scale = .94f,
            alpha = .57f,
            pulse_amplitude = .025f,
            pulse_speed = 2.4f,
            follow_artifact_rotation = true,
            fade_out = false,
        };
        MirrorInsight.Visualize(Theme(SkillVfxElements.Pos.AccentColor)
            .Loop(
                "insight_glint",
                reflectedLight,
                HasArtifactStatBonus,
                "artifact.insight.glint",
                ArtifactVisualStackPolicy.Strongest,
                context => context.ability.GetNumber(AccuracyBonus) * 0.04f +
                           context.ability.GetNumber(CriticalBonus)));
    }

    private static bool HasArtifactStatBonus(ArtifactAbilityVisualContext context) =>
        ArtifactAbilityLifecycle.MeetsState(context.control_state, context.asset.lifecycle.stats_minimum_state);

    private static ArtifactAbilityVisualProfile Theme(Color color)
    {
        return new ArtifactAbilityVisualProfile
        {
            fallback_theme = ArtifactVisualTheme.FromPrimary(color),
        };
    }

    private static bool IsActivityActive(ArtifactAbilityVisualContext context)
    {
        return context.runtime.activity_kind != ArtifactAbilityActivityKind.None;
    }
}
