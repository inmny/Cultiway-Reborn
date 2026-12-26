using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.Nature;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>本炉投入已随成品冻结。结构从这份记录重建，分丸不会增加药性或另抽配伍。</summary>
internal sealed class ElixirInterior
{
    internal readonly struct Core(MedicineKind kind, float fraction, Color32[] color)
    {
        internal readonly MedicineKind Kind = kind;
        internal readonly float Fraction = fraction;
        internal readonly Color32[] Color = color;
    }

    internal readonly Core[] Cores;
    internal readonly ElixirProfile Dose;
    internal readonly float Conduction;
    internal readonly MaterialLot[] Inputs;

    internal static ElixirInterior Read(Entity item) => item.HasComponent<Elixir>() &&
        item.TryGetComponent(out CraftIngredients batch) && batch.Inputs is { Length: > 0 }
            ? new ElixirInterior(new ElixirProfile(item), batch.Inputs) : null;

    internal ElixirInterior(ElixirProfile profile, MaterialLot[] inputs)
    {
        Inputs = inputs;
        Dose = profile;
        var groups = inputs.GroupBy(lot => ElixirProfile.Property(lot, out _))
            .Select(group => new
            {
                Kind = group.Key,
                Value = group.Sum(input => { ElixirProfile.Property(input, out float value); return value; }),
                Color = group.OrderByDescending(lot => lot.Units).Select(NaturalModel.MaterialRamp).FirstOrDefault(ramp => ramp != null)
            }).OrderByDescending(group => group.Value).ThenBy(group => group.Kind).ToArray();
        float total = groups.Sum(group => group.Value);
        Cores = groups.Where(group => group.Value > 0).Select(group => new Core(group.Kind, group.Value / total, group.Color)).ToArray();
        Conduction = inputs.Sum(input => input.Units * input.Conduction) / Mathf.Max(1, inputs.Sum(input => input.Units));
    }
}
