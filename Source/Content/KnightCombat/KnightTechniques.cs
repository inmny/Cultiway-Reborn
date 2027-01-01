using Cultiway.Abstract;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;

namespace Cultiway.Content.KnightCombat;

/// <summary>登记实际兵器、掌握条件、动作和费用。</summary>
[Dependency(typeof(KnightStyles))]
public sealed partial class KnightTechniques : ExtendLibrary<KnightTechniqueAsset, KnightTechniques>
{
    public static KnightTechniqueAsset GuardStance { get; private set; }

    public static KnightTechniqueAsset Repulse { get; private set; }

    public static KnightTechniqueAsset GuardianBulwark { get; private set; }

    public static KnightTechniqueAsset ArmorPiercingThrust { get; private set; }

    public static KnightTechniqueAsset FormationCharge { get; private set; }

    public static KnightTechniqueAsset SkyfallStrike { get; private set; }

    public static KnightTechniqueAsset CommittedStrike { get; private set; }

    public static KnightTechniqueAsset CounterStance { get; private set; }

    public static KnightTechniqueAsset LegendaryFlurry { get; private set; }

    public static KnightTechniqueAsset SwordSideRiposte { get; private set; }
    /// <summary>侧穿人群的一次独立斩击。</summary>
    public static KnightTechniqueAsset SwordCrosscut { get; private set; }
    /// <summary>踏隙刺。</summary>
    public static KnightTechniqueAsset SwordGapThrust { get; private set; }
    /// <summary>低锋截步。</summary>
    public static KnightTechniqueAsset SwordLowCheck { get; private set; }
    /// <summary>回身削。</summary>
    public static KnightTechniqueAsset SwordTurnCut { get; private set; }
    /// <summary>掠锋撤步。</summary>
    public static KnightTechniqueAsset SwordWithdraw { get; private set; }
    /// <summary>折步双斩。</summary>
    public static KnightTechniqueAsset SwordDoubleCut { get; private set; }
    public static KnightTechniqueAsset SpearSweep { get; private set; }
    /// <summary>高阶枪骑借前进脚势一线贯敌。</summary>
    public static KnightTechniqueAsset SpearBreach { get; private set; }
    /// <summary>高阶枪骑的踏步旋身横扫。</summary>
    public static KnightTechniqueAsset SpearWheel { get; private set; }
    /// <summary>高阶枪骑上挑后跃起追刺原敌。</summary>
    public static KnightTechniqueAsset SpearPursuit { get; private set; }
    /// <summary>高阶枪骑在实际落点发动震枪。</summary>
    public static KnightTechniqueAsset SpearGroundbreak { get; private set; }
    /// <summary>高阶枪骑反身踏出的一枪。</summary>
    public static KnightTechniqueAsset SpearRidingReturn { get; private set; }
    /// <summary>拨开真实来招后准备反击。</summary>
    public static KnightTechniqueAsset SpearDeflect { get; private set; }
    /// <summary>侧后移步重新争取枪距。</summary>
    public static KnightTechniqueAsset SpearWithdraw { get; private set; }
    /// <summary>快慢错落的三拍枪尖连点。</summary>
    public static KnightTechniqueAsset SpearBlossom { get; private set; }
    /// <summary>沿地面扫过，打断近敌进势。</summary>
    public static KnightTechniqueAsset SpearTrip { get; private set; }
    /// <summary>定在原地迎住进入枪距的敌人。</summary>
    public static KnightTechniqueAsset SpearSet { get; private set; }
    public static KnightTechniqueAsset AxeCast { get; private set; }
    public static KnightTechniqueAsset ShieldCast { get; private set; }
    public static KnightTechniqueAsset ShieldButt { get; private set; }
    public static KnightTechniqueAsset ShieldLean { get; private set; }
    public static KnightTechniqueAsset AxeReturn { get; private set; }
    public static KnightTechniqueAsset AxeHook { get; private set; }
    public static KnightTechniqueAsset AxeCleave { get; private set; }
    public static KnightTechniqueAsset AxeChase { get; private set; }
    public static KnightTechniqueAsset AxeParry { get; private set; }
    public static KnightTechniqueAsset AxeRise { get; private set; }
    public static KnightTechniqueAsset AxeWithdraw { get; private set; }
    public static KnightTechniqueAsset AxeThreeSteps { get; private set; }
    /// <summary>向前走弧线，连续转身两圈的斧技。</summary>
    public static KnightTechniqueAsset AxeWhirl { get; private set; }
    public static KnightTechniqueAsset HammerShove { get; private set; }
    public static KnightTechniqueAsset HammerCrush { get; private set; }
    public static KnightTechniqueAsset HammerQuake { get; private set; }
    /// <summary>拖锤跑近以后再出手。</summary>
    public static KnightTechniqueAsset HammerChase { get; private set; }
    /// <summary>错步拨来势，锤头顺势上撩。</summary>
    public static KnightTechniqueAsset HammerIntercept { get; private set; }
    /// <summary>横跨时用低锤拨开围势。</summary>
    public static KnightTechniqueAsset HammerSweep { get; private set; }
    /// <summary>斜退时以柄尾截住追兵。</summary>
    public static KnightTechniqueAsset HammerWithdraw { get; private set; }
    /// <summary>左右换步，以两个锤面连打。</summary>
    public static KnightTechniqueAsset HammerDouble { get; private set; }
    /// <summary>沿地面弧线连续旋锤。</summary>
    public static KnightTechniqueAsset HammerWhirl { get; private set; }
    /// <summary>斜跃后向固定落点急坠。</summary>
    public static KnightTechniqueAsset HammerDive { get; private set; }
    public static KnightTechniqueAsset ShieldBrace { get; private set; }
    public static KnightTechniqueAsset ShieldCover { get; private set; }
    public static KnightTechniqueAsset ShieldRiposte { get; private set; }
    public static KnightTechniqueAsset ShieldAdvance { get; private set; }
    /// <summary>钉住一脚，沿半身扫过一整面。</summary>
    public static KnightTechniqueAsset ShieldSweep { get; private set; }
    /// <summary>保持盾面朝敌，沿原来方向后撤。</summary>
    public static KnightTechniqueAsset ShieldWithdraw { get; private set; }
    /// <summary>跃起后以真实盾面拍地。</summary>
    public static KnightTechniqueAsset ShieldDrop { get; private set; }
    public static KnightTechniqueAsset BowQuick { get; private set; }
    public static KnightTechniqueAsset BowCharged { get; private set; }
    public static KnightTechniqueAsset BowRetreat { get; private set; }
    public static KnightTechniqueAsset BowVolley { get; private set; }
    public static KnightTechniqueAsset BowSide { get; private set; }
    public static KnightTechniqueAsset BowPursuit { get; private set; }
    public static KnightTechniqueAsset BowThree { get; private set; }
    public static KnightTechniqueAsset BowPierce { get; private set; }
    public static KnightTechniqueAsset BowVault { get; private set; }
    public static KnightTechniqueAsset BowRain { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.KnightTechnique";

    protected override void OnInit()
    {
        Configure(GuardStance, KnightStyles.Guardian, 0, 5f, 4f,
            "guard_stance", KnightGuardianTechniques.CreateGuardStanceProfile(), 0f, 1, 0f, true);
        Configure(Repulse, KnightStyles.Guardian, 3, 45f, 6f,
            "repulse", KnightGuardianTechniques.CreateRepulseProfile(), 0.65f, 1);
        Configure(GuardianBulwark, KnightStyles.Guardian, 7, 360f, 12f,
            "guardian_bulwark", KnightGuardianTechniques.CreateGuardianBulwarkProfile(), 0f, 1, 0f, true);
        Configure(ArmorPiercingThrust, KnightStyles.Lancer, 0, 5f, 3f,
            "armor_piercing_thrust", KnightLancerTechniques.CreateArmorPiercingThrustProfile(), 1.2f, 1);
        Configure(FormationCharge, KnightStyles.Lancer, 3, 45f, 7f,
            "formation_charge", KnightLancerTechniques.CreateFormationChargeProfile(), 1.1f, 1);
        Configure(SkyfallStrike, KnightStyles.Lancer, 7, 360f, 10f,
            "skyfall_strike", KnightLancerTechniques.CreateSkyfallStrikeProfile(), 1.6f, 1, 0.45f);
        Weapon(CommittedStrike, KnightStyles.Duelist, "sword", 0, 9f, 3.1f, "committed_strike", 1.25f);
        Weapon(CounterStance, KnightStyles.Duelist, "sword", 3, 14f, 4.0f, "counter_stance", 0f);
        Weapon(LegendaryFlurry, KnightStyles.Duelist, "sword", 7, 30f, 5.6f, "legendary_flurry", .7f, 3);
        Weapon(SwordSideRiposte, KnightStyles.Duelist, "sword", 3, 22f, 3.2f, "counter_stance", 1.2f);
        Weapon(SwordCrosscut, KnightStyles.Duelist, "sword", 7, 29f, 4.5f, "legendary_flurry", 1.15f);
        Weapon(SwordGapThrust, KnightStyles.Duelist, "sword", 0, 8f, 2.8f, "armor_piercing_thrust", .9f);
        Weapon(SwordLowCheck, KnightStyles.Duelist, "sword", 3, 12f, 3.6f, "repulse", .68f);
        Weapon(SwordTurnCut, KnightStyles.Duelist, "sword", 3, 15f, 3.8f, "counter_stance", 1.1f);
        Weapon(SwordWithdraw, KnightStyles.Duelist, "sword", 3, 8f, 3.2f, "formation_charge", 0f);
        Weapon(SwordDoubleCut, KnightStyles.Duelist, "sword", 7, 25f, 4.9f, "legendary_flurry", .72f, 2);
        Weapon(SpearSweep, KnightStyles.Lancer, "spear", 3, 16f, 3.7f, "armor_piercing_thrust", .92f);
        Spear(SpearBreach, KnightSpearChain.Move.Breach, 32f, 6.4f, "formation_charge", 1.25f);
        Spear(SpearWheel, KnightSpearChain.Move.Wheel, 22f, 4.5f, "armor_piercing_thrust", 1.34f);
        Spear(SpearPursuit, KnightSpearChain.Move.Pursuit, 26f, 5.3f, "skyfall_strike", 1.72f);
        Spear(SpearGroundbreak, KnightSpearChain.Move.Groundbreak, 28f, 6.2f, "skyfall_strike", 1.29f);
        Spear(SpearRidingReturn, KnightSpearChain.Move.Return, 18f, 4.4f, "counter_stance", 1.52f);
        Weapon(SpearDeflect, KnightStyles.Lancer, "spear", 3, 12f, 3.8f, "guard_stance", 0f);
        Weapon(SpearWithdraw, KnightStyles.Lancer, "spear", 3, 9f, 3.4f, "formation_charge", 0f);
        Weapon(SpearBlossom, KnightStyles.Lancer, "spear", 7, 26f, 4.8f, "legendary_flurry", .38f, 3);
        Weapon(SpearTrip, KnightStyles.Lancer, "spear", 3, 14f, 3.9f, "repulse", .6f);
        Weapon(SpearSet, KnightStyles.Lancer, "spear", 7, 18f, 4.8f, "counter_stance", 1.05f);
        Weapon(AxeCast, KnightStyles.Guardian, "axe", 2, 17f, 5.1f, "repulse", 1.05f);
        Weapon(ShieldCast, KnightStyles.ShieldBearer, "shield", 5, 19f, 4.5f, "guardian_bulwark", .84f);
        Weapon(ShieldButt, KnightStyles.ShieldBearer, "shield", 0, 7f, 2.2f, "repulse", .83f);
        Weapon(ShieldLean, KnightStyles.ShieldBearer, "shield", 2, 10f, 3.1f, "guard_stance", .58f);
        Weapon(AxeReturn, KnightStyles.Guardian, "axe", 0, 7f, 2.7f, "repulse", 1.04f);
        Weapon(AxeHook, KnightStyles.Guardian, "axe", 3, 18f, 4f, "repulse", .72f);
        Weapon(AxeCleave, KnightStyles.Guardian, "axe", 7, 45f, 6.5f, "committed_strike", 1.6f);
        Weapon(AxeChase, KnightStyles.Guardian, "axe", 0, 12f, 3.25f, "formation_charge", 1.12f);
        Weapon(AxeParry, KnightStyles.Guardian, "axe", 3, 10f, 3.5f, "counter_stance", 0f);
        Weapon(AxeRise, KnightStyles.Guardian, "axe", 3, 16f, 3.9f, "armor_piercing_thrust", .92f);
        Weapon(AxeWithdraw, KnightStyles.Guardian, "axe", 3, 12f, 3.4f, "repulse", .62f);
        Weapon(AxeThreeSteps, KnightStyles.Guardian, "axe", 7, 28f, 5.1f, "legendary_flurry", .78f, 3);
        Weapon(AxeWhirl, KnightStyles.Guardian, "axe", 7, 34f, 6.0f, "repulse", .60f, 2);
        Weapon(HammerShove, KnightStyles.Guardian, "hammer", 0, 6f, 2.9f, "repulse", .84f);
        Weapon(HammerCrush, KnightStyles.Guardian, "hammer", 3, 20f, 5f, "committed_strike", 1.3f);
        Weapon(HammerQuake, KnightStyles.Guardian, "hammer", 7, 54f, 8f, "skyfall_strike", .86f);
        Weapon(HammerChase, KnightStyles.Guardian, "hammer", 0, 12f, 3.2f, "formation_charge", 1.08f);
        Weapon(HammerIntercept, KnightStyles.Guardian, "hammer", 3, 16f, 3.75f, "counter_stance", .85f);
        Weapon(HammerSweep, KnightStyles.Guardian, "hammer", 3, 18f, 4.4f, "repulse", .83f);
        Weapon(HammerWithdraw, KnightStyles.Guardian, "hammer", 3, 10f, 3.5f, "guard_stance", .57f);
        Weapon(HammerDouble, KnightStyles.Guardian, "hammer", 7, 31f, 5.1f, "legendary_flurry", .83f, 2);
        Weapon(HammerWhirl, KnightStyles.Guardian, "hammer", 7, 39f, 6.65f, "legendary_flurry", .68f, 2);
        Weapon(HammerDive, KnightStyles.Guardian, "hammer", 7, 42f, 7.5f, "skyfall_strike", 1.15f);
        Weapon(ShieldBrace, KnightStyles.ShieldBearer, "shield", 0, 7f, 3.45f, "guard_stance", 0f);
        Weapon(ShieldCover, KnightStyles.ShieldBearer, "shield", 3, 11f, 3.65f, "guardian_bulwark", 0f);
        Weapon(ShieldRiposte, KnightStyles.ShieldBearer, "shield", 3, 13f, 3.2f, "counter_stance", 1.1f);
        Weapon(ShieldAdvance, KnightStyles.ShieldBearer, "shield", 7, 20f, 4.1f, "repulse", 1.22f);
        Weapon(ShieldSweep, KnightStyles.ShieldBearer, "shield", 7, 19f, 4.0f, "repulse", .93f);
        Weapon(ShieldWithdraw, KnightStyles.ShieldBearer, "shield", 3, 9f, 3.1f, "guard_stance", 0f);
        Weapon(ShieldDrop, KnightStyles.ShieldBearer, "shield", 7, 25f, 5.25f, "skyfall_strike", .96f);
        Weapon(BowQuick, KnightStyles.Bowman, "bow", 0, 5f, 2.4f, "armor_piercing_thrust", .75f);
        Weapon(BowCharged, KnightStyles.Bowman, "bow", 3, 18f, 4.8f, "committed_strike", 1.55f);
        Weapon(BowRetreat, KnightStyles.Bowman, "bow", 3, 14f, 3.9f, "formation_charge", .87f);
        Weapon(BowVolley, KnightStyles.Bowman, "bow", 7, 40f, 7.4f, "legendary_flurry", .62f, 3);
        Weapon(BowSide, KnightStyles.Bowman, "bow", 3, 12f, 3.1f, "armor_piercing_thrust", 0.85f, 1);
        Weapon(BowPursuit, KnightStyles.Bowman, "bow", 3, 13f, 3.5f, "formation_charge", 1.10f, 1);
        Weapon(BowThree, KnightStyles.Bowman, "bow", 3, 21f, 4.6f, "legendary_flurry", 0.64f, 3);
        Weapon(BowPierce, KnightStyles.Bowman, "bow", 7, 27f, 5.7f, "committed_strike", 1.08f, 3);
        Weapon(BowVault, KnightStyles.Bowman, "bow", 7, 24f, 5.3f, "formation_charge", 1.10f, 1);
        Weapon(BowRain, KnightStyles.Bowman, "bow", 7, 33f, 6.8f, "legendary_flurry", 0.45f, 6);

        // 旧编号的身体接触继续沿用原资料，整身动作显式采用对应兵器的姿态。
        BodyActionCatalog.KnightArmorPiercingThrust.Body.ActorAction = "LongSpearThrust";
        ArrangeAccents();
    }

    /// <summary>这五门战技属于枪骑七级以上的正常学习目录，各自计算斗气和冷却。</summary>
    private static void Spear(KnightTechniqueAsset asset, KnightSpearChain.Move move, float vigor, float cooldown,
        string icon, float damage)
    {
        asset.WeaponGroup = "spear";
        Configure(asset, KnightStyles.Lancer, 7, vigor, cooldown, icon, KnightSpearChain.Create(move), damage, 1);
    }

    /// <summary>用同一组等级、斗气和冷却资料登记实际兵器动作。</summary>
    private static void Weapon(KnightTechniqueAsset asset, KnightStyleAsset style, string group, int level,
        float vigor, float cooldown, string icon, float damage, int segments = 1)
    {
        asset.WeaponGroup = group;
        Configure(asset, style, level, vigor, cooldown, icon,
            KnightWeaponTechniques.Create(asset, group), damage, segments);
    }

    private static void Configure(
        KnightTechniqueAsset technique,
        KnightStyleAsset style,
        int minimumLevel,
        float vigorCost,
        float cooldown,
        string iconName,
        KnightTechniqueActiveUseProfile activeUse,
        float aiDamageMultiplier,
        int aiAttackSegments,
        float aiSecondaryDamageMultiplier = 0f,
        bool aiIgnoreResourceReserveWhenCritical = false)
    {
        technique.Style = style;
        technique.NameKey = technique.id;
        technique.DescriptionKey = technique.id + ".Description";
        technique.IconPath = $"cultiway/icons/skills/knight/{iconName}";
        technique.MinimumKnightLevel = minimumLevel;
        technique.VigorCost = vigorCost;
        technique.Cooldown = cooldown;
        technique.AiDamageMultiplier = aiDamageMultiplier;
        technique.AiAttackSegments = aiAttackSegments;
        technique.AiSecondaryDamageMultiplier = aiSecondaryDamageMultiplier;
        technique.AiIgnoreResourceReserveWhenCritical = aiIgnoreResourceReserveWhenCritical;
        technique.ActiveUse = activeUse;
    }
}
