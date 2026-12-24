using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>依据已结算的材料和交锋结果选择声音与局部节奏。</summary>
internal static class CombatContactFeedback
{
    internal const string Wood = "event:/SFX/HIT/HitWood";
    internal const string Metal = "event:/SFX/HIT/HitMetal";
    internal const string MetalClash = "event:/SFX/HIT/HitSwordSword";
    internal const string Physical = "event:/SFX/HIT/HitGeneric";
    internal const string Stone = "event:/SFX/WEAPONS/WeaponRockLand";
    internal const string Water = "event:/SFX/DROPS/DropWaterBomb";
    internal const string Ice = "event:/SFX/WEAPONS/WeaponFreezeOrbLand";
    internal const string Fire = "event:/SFX/WEAPONS/WeaponFireballLand";
    internal const string Lightning = "event:/SFX/WEAPONS/WeaponPlasmaBallLand";

    /// <summary>依据实际物态，未配合适声音的材料留空。</summary>
    internal static string SoundFor(AbilityMatter matter) => matter?.DamageKind switch
    {
        "wood" => Wood,
        "iron" => Metal,
        "earth" => Stone,
        "water" => Water,
        "ice" => Ice,
        "fire" or "molten_iron" => Fire,
        "lightning" => Lightning,
        "physical" => Physical,
        _ => null,
    };

    /// <summary>用真正接住攻击的材料发声，身体按实际接触材质选择音效。</summary>
    internal static string ClashSound(Vector3 point, AbilityMatter surface)
    {
        string sound = SoundFor(surface);
        SpatialCombatFeedback.Sound(sound == Metal ? MetalClash : sound, point);
        return sound;
    }

    /// <summary>只用实际消耗的抗力与存量判断是否强调一次交锋。</summary>
    internal static void Clash(Vector3 point, Vector3 normal, AbilityMatter surface, float spent, float remaining)
    {
        if (spent <= 0f) return;
        ClashSound(point, surface);
        if (remaining <= 0f && spent >= 4f) SpatialCombatFeedback.Shake(point, .14f);
    }
}
