using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>余力接替的显示读取已经接手的部位，不产生另一段作用。</summary>
public sealed partial class AbilityCast
{
    /// <summary>不同材料的实际交接在接手点合拢，保持原时钟和原定义。</summary>
    /// <param name="node">已显示的接手部位。</param>
    /// <param name="output">两个视角共用的形体列表。</param>
    private void AppendHandoffVisual(int node, List<FormVisualInstance> output)
    {
        if (Plan.Nodes[node].Activation is not { Trigger: ConstructionChangeTrigger.Handoff, KeepSourcePosition: true } activation)
            return;
        float progress = NodeAge(node) / .28f;
        if (progress < 0f || progress >= 1f) return;
        ref readonly NodeState incoming = ref nodes[node];
        AbilityMatter outgoing = nodes[activation.Source].Matter;
        if (incoming.InitialForce <= 0f || outgoing?.Id == incoming.Matter.Id) return;

        FormResource resource = FormResources.Load("material_handoff");
        float size = Mathf.Clamp(Mathf.Max(Plan.Nodes[node].Scale, Plan.Nodes[activation.Source].Scale) * .29f,
            .38f, 1.65f);
        Quaternion heading = Quaternion.Euler(0f, 0f, incoming.EventRotation.eulerAngles.z);
        Vector3 point = incoming.EventPosition + Vector3.forward * (size * .72f);
        float alpha = Mathf.SmoothStep(1f, 0f, progress);
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            Vector3 shift = heading * new Vector3(sign * .47f * (1f - progress), 0f, .17f * progress);
            var transform = Matrix4x4.TRS(point + size * shift,
                heading * Quaternion.Euler(sign * 17f * progress, 0f, sign * 24f * progress), Vector3.one * size);
            AbilityMatter material = side == 0 ? outgoing : incoming.Matter;
            string surface = material?.Id switch
            {
                "earth" => "five_silt",
                "wood" => "hanging_root_tips",
                "water" => "tidal_water",
                "fire" => "solar_gold",
                "iron" => "silver",
                _ => material?.EditedSurface
            };
            output.Add(new FormVisualInstance(resource.Part(side), transform, surface: surface,
                dye: new Color(1f, 1f, 1f, alpha), terrain: terrain));
        }
    }
}
