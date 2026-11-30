using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Cultiway.Core.Skills.Shared.Blueprints;

public static class SkillBlueprintSignature
{
    public static string Build(SkillBlueprint blueprint)
    {
        if (blueprint == null) return string.Empty;

        var canonical = BuildCanonical(blueprint);
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
        var result = new StringBuilder(hash.Length * 2);
        foreach (var value in hash)
        {
            result.Append(value.ToString("x2"));
        }
        return result.ToString();
    }

    internal static string BuildCanonical(SkillBlueprint blueprint)
    {
        var builder = new StringBuilder();
        Append(builder, blueprint.EntityAssetId);
        Append(builder, blueprint.AnimationIndex.ToString(CultureInfo.InvariantCulture));
        Append(builder, ((int)blueprint.CastResourceRequirement.Mode).ToString(CultureInfo.InvariantCulture));
        IEnumerable<string> resourceIds = blueprint.CastResourceRequirement.Mode ==
                                          SkillCastResourceRequirementMode.AllOf
            ? blueprint.CastResourceRequirement.ResourceAssetIds.OrderBy(id => id, StringComparer.Ordinal)
            : blueprint.CastResourceRequirement.ResourceAssetIds;
        foreach (var resourceId in resourceIds)
        {
            Append(builder, resourceId);
        }
        Append(builder, blueprint.TrajectoryAssetId);

        foreach (var modifier in blueprint.Modifiers
                     .OrderBy(item => item.AssetId, StringComparer.Ordinal))
        {
            Append(builder, modifier.AssetId);
            foreach (var parameter in modifier.Parameters.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                Append(builder, parameter.Key);
                Append(builder, parameter.Value);
            }
        }
        Append(builder, blueprint.NatureId);
        Append(builder, blueprint.AreaMultiplier.ToString("R", CultureInfo.InvariantCulture));
        Append(builder, blueprint.PowerMultiplier.ToString("R", CultureInfo.InvariantCulture));
        Append(builder, blueprint.Duration.ToString("R", CultureInfo.InvariantCulture));
        Append(builder, blueprint.ConductiveWater.ToString());
        Append(builder, blueprint.ContactEnabled.ToString());
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string value)
    {
        value ??= string.Empty;
        builder.Append(value.Length);
        builder.Append(':');
        builder.Append(value);
        builder.Append('|');
    }
}
