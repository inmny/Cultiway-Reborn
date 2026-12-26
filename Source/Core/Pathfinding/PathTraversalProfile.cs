namespace Cultiway.Core.Pathfinding;

/// <summary>worker 使用的完整移动能力快照。</summary>
public readonly struct PathTraversalProfile
{
    public PathTraversalProfile(
        bool ignoresBlocks,
        bool diesOnBlocks,
        bool isBoat,
        bool isWaterCreature,
        bool isFlying,
        bool isFireImmune,
        bool isDamagedByOcean,
        bool hasFastSwimming,
        bool isLavaDamaging,
        float currentStamina,
        float maxStamina,
        float currentHealth,
        float maxHealth,
        float baseSpeed,
        float waterDamagePerSecond,
        float staminaRegenPerSecond,
        float powerLevel,
        bool hasXianCultisys,
        bool usesRoads = true)
    {
        IgnoresBlocks = ignoresBlocks;
        DiesOnBlocks = diesOnBlocks;
        IsBoat = isBoat;
        IsWaterCreature = isWaterCreature;
        IsFlying = isFlying;
        IsFireImmune = isFireImmune;
        IsDamagedByOcean = isDamagedByOcean;
        HasFastSwimming = hasFastSwimming;
        IsLavaDamaging = isLavaDamaging;
        CurrentStamina = currentStamina;
        MaxStamina = maxStamina;
        CurrentHealth = currentHealth;
        MaxHealth = maxHealth;
        BaseSpeed = baseSpeed;
        WaterDamagePerSecond = waterDamagePerSecond;
        StaminaRegenPerSecond = staminaRegenPerSecond;
        PowerLevel = powerLevel;
        HasXianCultisys = hasXianCultisys;
        UsesRoads = usesRoads;
    }

    /// <summary>同一人物再次提交时，移动能力和耗费依据也可能改变。</summary>
    internal bool SameCosts(PathTraversalProfile other)
    {
        return UsesRoads == other.UsesRoads && IgnoresBlocks == other.IgnoresBlocks && DiesOnBlocks == other.DiesOnBlocks &&
               IsBoat == other.IsBoat && IsWaterCreature == other.IsWaterCreature &&
               IsFlying == other.IsFlying && IsFireImmune == other.IsFireImmune &&
               IsDamagedByOcean == other.IsDamagedByOcean && HasFastSwimming == other.HasFastSwimming &&
               IsLavaDamaging == other.IsLavaDamaging && BaseSpeed == other.BaseSpeed &&
               CurrentStamina == other.CurrentStamina && MaxStamina == other.MaxStamina &&
               CurrentHealth == other.CurrentHealth && MaxHealth == other.MaxHealth &&
               WaterDamagePerSecond == other.WaterDamagePerSecond && StaminaRegenPerSecond == other.StaminaRegenPerSecond &&
               PowerLevel == other.PowerLevel && HasXianCultisys == other.HasXianCultisys;
    }

    internal static PathTraversalProfile StandardGround(float baseSpeed, bool flying = false)
    {
        return new PathTraversalProfile(
            ignoresBlocks: false,
            diesOnBlocks: false,
            isBoat: false,
            isWaterCreature: false,
            isFlying: flying,
            isFireImmune: false,
            isDamagedByOcean: false,
            hasFastSwimming: false,
            isLavaDamaging: false,
            currentStamina: 1f,
            maxStamina: 1f,
            currentHealth: 1f,
            maxHealth: 1f,
            baseSpeed: baseSpeed,
            waterDamagePerSecond: 0f,
            staminaRegenPerSecond: 0f,
            powerLevel: 0f,
            hasXianCultisys: false);
    }

    public bool IgnoresBlocks { get; }
    public bool DiesOnBlocks { get; }
    public bool IsBoat { get; }
    public bool IsWaterCreature { get; }
    public bool IsFlying { get; }
    public bool IsFireImmune { get; }
    public bool IsDamagedByOcean { get; }
    public bool HasFastSwimming { get; }
    public bool IsLavaDamaging { get; }
    public float CurrentStamina { get; }
    public float MaxStamina { get; }
    public float CurrentHealth { get; }
    public float MaxHealth { get; }
    public float BaseSpeed { get; }
    public float WaterDamagePerSecond { get; }
    public float StaminaRegenPerSecond { get; }
    public float PowerLevel { get; }
    public bool HasXianCultisys { get; }
    /// <summary>这次行走可以使用道路倍率。</summary>
    internal bool UsesRoads { get; }
}
