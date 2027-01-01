using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat;
using Cultiway.Core.Libraries;
using Cultiway.Core.Components;
using strings;
using UnityEngine;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

public class StatusEffects : ExtendLibrary<StatusEffectAsset, StatusEffects>
{
    public static StatusEffectAsset Enlighten { get; private set; }
    /// <summary>短时提高主动吐纳的吸收速度；无可用地块资源时没有收益。</summary>
    public static StatusEffectAsset CultivationFocus { get; private set; }
    /// <summary>真身大小参与距离、承力和步速。临时变化由原状态服务到时退回。</summary>
    public static StatusEffectAsset Towering { get; private set; }
    public static StatusEffectAsset Dwindled { get; private set; }
    public static StatusEffectAsset QuillHide { get; private set; }
    public static StatusEffectAsset Slow { get; private set; }
    public static StatusEffectAsset Burn { get; private set; }
    public static StatusEffectAsset Poison { get; private set; }
    public static StatusEffectAsset Freeze { get; private set; }
    public static StatusEffectAsset Weaken { get; private set; }
    public static StatusEffectAsset ArmorBreak { get; private set; }
    public static StatusEffectAsset Daze { get; private set; }

    /// <summary>真实受击停顿，禁止自身行动但允许承受外部受力。</summary>
    public static StatusEffectAsset Stagger { get; private set; }

    /// <summary>接触扭劲造成的攻击能力损耗，不附加状态烟团。</summary>
    public static StatusEffectAsset BodyStrain { get; private set; }

    /// <summary>实际穿刺破甲后的护甲损耗，不附加状态烟团。</summary>
    public static StatusEffectAsset BodyExposure { get; private set; }

    /// <summary>真实收件人已收到的短时告警。</summary>
    public static StatusEffectAsset SignalWarning { get; private set; }

    /// <summary>真实收件人已收到的短时集结讯号。</summary>
    public static StatusEffectAsset SignalRally { get; private set; }

    /// <summary>完整束缚状态，行动限制与空间显示共用一个持续时间。</summary>
    public static StatusEffectAsset Bound { get; private set; }

    /// <summary>涅槃期间由过程本身维持的行动限制。</summary>
    internal static StatusEffectAsset NirvanaStillness { get; private set; }

    public static StatusEffectAsset Silence { get; private set; }
    public static StatusEffectAsset Concealed { get; private set; }
    public static StatusEffectAsset Imprisoned { get; private set; }
    public static StatusEffectAsset LayeredWard { get; private set; }
    public static StatusEffectAsset DeathSentence { get; private set; }
    public static StatusEffectAsset EternalCurse { get; private set; }
    public static StatusEffectAsset Rejuvenating { get; private set; }
    public static StatusEffectAsset BattleBlessing { get; private set; }
    public static StatusEffectAsset GuardBlessing { get; private set; }
    public static StatusEffectAsset HasteBlessing { get; private set; }
    public static StatusEffectAsset YuanyingEscape { get; private set; }
    public static StatusEffectAsset BodyDisharmony { get; private set; }
    public static StatusEffectAsset BodyReconstructionWeakness { get; private set; }
    public static StatusEffectAsset SoulTrauma { get; private set; }
    /// <summary>四种原持续状态共用的周期长度。</summary>
    private const float TickInterval = 1f;
    protected override bool AutoRegisterAssets() => false;

    protected override void OnInit()
    {
        Enlighten = StatusEffectAsset.StartBuild(nameof(Enlighten))
            .SetDispellable(30)
            .SetIconPath("cultiway/icons/iconWakan")
            .SetDuration(60)
            .SetSpatialVisual(StatusSpatialForm.Recovery, new Color(1f, .83f, .37f, .66f))
            .Build();
        Towering = StatusEffectAsset.StartBuild(nameof(Towering)).SetIconPath("cultiway/icons/element_root/earth")
            .SetDuration(5).SetStats(new BaseStats { [S.scale] = .79f, [S.size] = .63f, [S.multiplier_speed] = -.19f,
                [S.multiplier_damage] = .45f, [S.armor] = 9 }).Build();
        Dwindled = StatusEffectAsset.StartBuild(nameof(Dwindled)).SetNegative().SetIconPath("cultiway/icons/element_root/neg")
            .SetDuration(3).SetStats(new BaseStats { [S.scale] = -.39f, [S.size] = -.27f, [S.multiplier_speed] = .27f,
                [S.multiplier_damage] = -.43f }).Build();
        QuillHide = StatusEffectAsset.StartBuild(nameof(QuillHide)).SetIconPath("cultiway/icons/element_root/wood")
            .SetDuration(4).SetStats(new BaseStats { [S.armor] = 33, [S.multiplier_speed] = -.45f,
                [S.multiplier_damage] = -.24f, [S.size] = .26f, [S.scale] = .21f }).Build();
        Slow = StatusEffectAsset.StartBuild(nameof(Slow))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/water")
            .SetDuration(3f)
            .SetStats(new BaseStats
            {
                [S.multiplier_speed] = -1f
            })
            .SetSpatialVisual(StatusSpatialForm.Slow, new Color(.49f, .72f, .95f, .72f))
            .Build();
        Burn = StatusEffectAsset.StartBuild(nameof(Burn))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/fire")
            .SetDuration(4f)
            .SetSpatialVisual(new StatusSpatialSettings
                { Form = StatusSpatialForm.Burn, Color = new Color(1f, 1f, 1f, .9f), RadiusRatio = .46f })
            .EnableTick(TickInterval, CombatStatusEffects.DamageTick(AttackType.Fire))
            .Build();
        Poison = StatusEffectAsset.StartBuild(nameof(Poison))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/wood")
            .SetDuration(5f)
            .SetSpatialVisual(new StatusSpatialSettings
                { Form = StatusSpatialForm.Poison, Color = new Color(.49f, .64f, .13f, .89f), RadiusRatio = .48f })
            .EnableTick(TickInterval, CombatStatusEffects.DamageTick(AttackType.Poison))
            .Build();
        Freeze = StatusEffectAsset.StartBuild(nameof(Freeze))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/water")
            .SetDuration(3f)
            .SetStats(CreateFreezeStats())
            .SetSpatialVisual(new StatusSpatialSettings
                { Form = StatusSpatialForm.Freeze, Color = new Color(1f, 1f, 1f, .86f), RadiusRatio = .49f })
            .Build();
        Weaken = StatusEffectAsset.StartBuild(nameof(Weaken))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/neg")
            .SetDuration(6f)
            .SetStats(new BaseStats
            {
                [S.damage] = -0.2f
            })
            .SetSpatialVisual(StatusSpatialForm.Weaken, new Color(.68f, .66f, .73f, .67f))
            .Build();
        ArmorBreak = StatusEffectAsset.StartBuild(nameof(ArmorBreak))
            .SetNegative()
            .SetIconPath("cultiway/icons/stats/IronArmor")
            .SetDuration(4f)
            .SetStats(new BaseStats
            {
                [S.armor] = -0.2f
            })
            .SetSpatialVisual(StatusSpatialForm.Fracture, new Color(1f, .76f, .35f, .78f))
            .Build();
        Daze = StatusEffectAsset.StartBuild(nameof(Daze))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/pos")
            .SetDuration(1f)
            .SetStats(CreateFreezeStats())
            .SetSpatialVisual(StatusSpatialForm.Daze, new Color(1f, .92f, .49f, .83f), .39f)
            .Build();
        Stagger = StatusEffectAsset.StartBuild(nameof(Stagger))
            .SetNegative().SetIconPath("cultiway/icons/element_root/pos")
            .SetDuration(.2f).SetStats(CreateReactionStats(false))
            // 受击动作已给出短硬直反馈。
            .SetSpatialVisual(StatusSpatialForm.None)
            .Build();
        BodyStrain = StatusEffectAsset.StartBuild(nameof(BodyStrain))
            .SetNegative().SetIconPath("cultiway/icons/element_root/neg")
            .SetDuration(2f).SetStats(new BaseStats { [S.damage] = -.3f })
            .SetSpatialVisual(StatusSpatialForm.Weaken, new Color(.79f, .52f, .43f, .55f))
            .Build();
        BodyExposure = StatusEffectAsset.StartBuild(nameof(BodyExposure))
            .SetNegative().SetIconPath("cultiway/icons/stats/IronArmor")
            .SetDuration(3f).SetStats(new BaseStats { [S.armor] = -.2f })
            .SetSpatialVisual(StatusSpatialForm.Fracture, new Color(.98f, .71f, .43f, .56f))
            .Build();
        CultivationFocus = StatusEffectAsset.StartBuild(nameof(CultivationFocus))
            .SetDuration(4f).SetIconPath("cultiway/icons/iconCultivation")
            .AddComponent(new StatusPotency())
            .AddComponent(new StatusOverwriteStats { stats = new BaseStats() })
            .SetSpatialVisual(StatusSpatialForm.Recovery, new Color(.60f, .83f, .95f, .53f))
            .Build();
        SignalWarning = StatusEffectAsset.StartBuild(nameof(SignalWarning))
            .SetDuration(3f).SetIconPath("cultiway/icons/element_root/neg")
            .SetSpatialVisual(StatusSpatialForm.Warning, new Color(1f, .61f, .32f, .88f), .36f)
            .Build();
        SignalRally = StatusEffectAsset.StartBuild(nameof(SignalRally))
            .SetDuration(3f).SetIconPath("cultiway/icons/element_root/pos")
            .SetSpatialVisual(StatusSpatialForm.Rally, new Color(.50f, .84f, 1f, .83f), .36f)
            .Build();
        Bound = StatusEffectAsset.StartBuild(nameof(Bound))
            .SetNegative().SetIconPath("cultiway/icons/element_root/entropy")
            .SetDuration(1f).SetStats(CreateReactionStats(true))
            .SetSpatialVisual(new StatusSpatialSettings
                { Form = StatusSpatialForm.Bind, Color = new Color(1f, 1f, 1f, .91f), RadiusRatio = .43f })
            .Build();
        NirvanaStillness = StatusEffectAsset.StartBuild(nameof(NirvanaStillness))
            .SetIconPath("cultiway/icons/iconCultivation")
            .SetDuration(YaoBeasts.YaoNirvanaService.StillnessDuration)
            .SetStats(CreateReactionStats(true))
            .SetSpatialVisual(new StatusSpatialSettings
            {
                Form = StatusSpatialForm.Nirvana, Color = new Color(1f, 1f, 1f, .99f),
                RadiusRatio = .96f, ResultDuration = 1.05f,
            })
            .Build();
        Silence = StatusEffectAsset.StartBuild(nameof(Silence))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/neg")
            .SetDuration(4f)
            .SetStats(CreateSilenceStats())
            .SetSpatialVisual(StatusSpatialForm.Silence, new Color(.79f, .61f, .95f, .81f), .38f)
            .Build();
        Concealed = StatusEffectAsset.StartBuild(nameof(Concealed))
            .SetIconPath("cultiway/icons/element_root/entropy")
            .SetDuration(4f)
            .SetStats(CreateConcealmentStats())
            // 藏影和烟丸各自负责画面。
            .SetSpatialVisual(StatusSpatialForm.None)
            .Build();
        Imprisoned = StatusEffectAsset.StartBuild(nameof(Imprisoned))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/entropy")
            .SetDuration(2f)
            .SetStats(CreateFreezeStats())
            .SetSpatialVisual(new StatusSpatialSettings
                { Form = StatusSpatialForm.Bind, Color = new Color(1f, 1f, 1f, .91f), RadiusRatio = .48f })
            .Build();
        LayeredWard = StatusEffectAsset.StartBuild(nameof(LayeredWard))
            .SetDispellable(70)
            .SetIconPath("cultiway/icons/element_root/earth")
            .SetDuration(2f)
            .SetSpatialVisual(StatusSpatialForm.Guard, new Color(.93f, .75f, .36f, .64f))
            .Build();
        DeathSentence = StatusEffectAsset.StartBuild(nameof(DeathSentence))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/entropy")
            .SetDuration(3f)
            .SetSpatialVisual(StatusSpatialForm.Curse, new Color(.97f, .27f, .31f, .87f), .51f)
            .Build();
        EternalCurse = StatusEffectAsset.StartBuild(nameof(EternalCurse))
            .SetNegative()
            .SetIconPath("cultiway/icons/element_root/neg")
            .SetDuration(8f)
            .SetSpatialVisual(StatusSpatialForm.Curse, new Color(.73f, .39f, .88f, .76f))
            .EnableTick(TickInterval, CombatStatusEffects.DamageTick(AttackType.Other))
            .Build();
        Rejuvenating = StatusEffectAsset.StartBuild(nameof(Rejuvenating))
            .SetDispellable(60)
            .SetIconPath("cultiway/icons/skills/rejuvenation_field")
            .SetDuration(1.25f)
            .SetSpatialVisual(StatusSpatialForm.Recovery, new Color(.46f, .93f, .59f, .66f))
            .EnableTick(TickInterval, CombatStatusEffects.RestorationTick)
            .AddComponent(new StatusPotency())
            .Build();
        BattleBlessing = StatusEffectAsset.StartBuild("BattleBlessingStatus")
            .SetDispellable(50)
            .SetIconPath("cultiway/icons/skills/battle_blessing")
            .SetDuration(8f)
            .SetSpatialVisual(StatusSpatialForm.Battle, new Color(1f, .48f, .36f, .70f))
            .AddComponent(new StatusPotency())
            .AddComponent(new StatusOverwriteStats { stats = new BaseStats() })
            .Build();
        GuardBlessing = StatusEffectAsset.StartBuild("GuardBlessingStatus")
            .SetDispellable(60)
            .SetIconPath("cultiway/icons/skills/guard_blessing")
            .SetDuration(8f)
            .SetSpatialVisual(StatusSpatialForm.Guard, new Color(.48f, .78f, 1f, .66f))
            .AddComponent(new StatusPotency())
            .AddComponent(new StatusOverwriteStats { stats = new BaseStats() })
            .Build();
        HasteBlessing = StatusEffectAsset.StartBuild("HasteBlessingStatus")
            .SetDispellable(40)
            .SetIconPath("cultiway/icons/skills/haste_blessing")
            .SetDuration(8f)
            .SetSpatialVisual(StatusSpatialForm.Haste, new Color(1f, .87f, .38f, .76f))
            .AddComponent(new StatusPotency())
            .AddComponent(new StatusOverwriteStats { stats = new BaseStats() })
            .Build();
        YuanyingEscape = StatusEffectAsset.StartBuild(nameof(YuanyingEscape))
            .SetIconPath("cultiway/icons/achievements/nascent_soul_formed")
            .SetDuration(YuanyingPossessionRules.SoulLifetime)
            .SetSpatialVisual(StatusSpatialForm.Reserve, new Color(.59f, .91f, 1f, .56f))
            .Build();
        BodyDisharmony = StatusEffectAsset.StartBuild(nameof(BodyDisharmony))
            .SetNegative()
            .SetIconPath("cultiway/icons/achievements/nascent_soul_formed")
            .SetDuration(YuanyingPossessionRules.BodyDisharmonyDuration)
            .SetStats(CreateBodyDisharmonyStats())
            .SetSpatialVisual(StatusSpatialForm.Weaken, new Color(.72f, .54f, .86f, .52f))
            .Build();
        BodyReconstructionWeakness = StatusEffectAsset.StartBuild(nameof(BodyReconstructionWeakness))
            .SetNegative()
            .SetIconPath("cultiway/icons/artifact_atoms/spirit_gathering_pattern")
            .SetDuration(Cultiway.Const.TimeScales.SecPerYear)
            .SetStats(new BaseStats
            {
                [S.multiplier_speed] = -0.35f,
                [S.multiplier_damage] = -0.35f,
                [WorldboxGame.BaseStats.StatsToModStats[WorldboxGame.BaseStats.MaxSoul.id]] = -0.2f
            })
            .SetSpatialVisual(StatusSpatialForm.Weaken, new Color(.56f, .77f, .74f, .48f))
            .Build();
        SoulTrauma = StatusEffectAsset.StartBuild(nameof(SoulTrauma))
            .SetNegative()
            .SetIconPath("cultiway/icons/artifact_atoms/soul_crystal")
            .SetDuration(YuanyingPossessionRules.SoulTraumaDuration)
            .SetStats(CreateSoulTraumaStats())
            .SetSpatialVisual(StatusSpatialForm.Weaken, new Color(.75f, .47f, .88f, .55f))
            .Build();
    }

    private static BaseStats CreateBodyDisharmonyStats()
    {
        return new BaseStats
        {
            [S.multiplier_speed] = -0.25f,
            [S.multiplier_damage] = -0.25f,
            [WorldboxGame.BaseStats.StatsToModStats[WorldboxGame.BaseStats.DivineSense.id]] = -0.25f
        };
    }

    private static BaseStats CreateSoulTraumaStats()
    {
        return new BaseStats
        {
            [WorldboxGame.BaseStats.StatsToModStats[WorldboxGame.BaseStats.MaxSoul.id]] = -0.25f,
            [WorldboxGame.BaseStats.StatsToModStats[WorldboxGame.BaseStats.DivineSense.id]] = -0.25f
        };
    }

    // 创建冰冻状态的BaseStats，包含三个tag
    /// <summary>两类受击状态共用行动限制，只有束缚阻止外部水平移动。</summary>
    /// <param name="bound">是否需要真正束缚。</param>
    private static BaseStats CreateReactionStats(bool bound)
    {
        var stats = new BaseStats();
        stats.addTag("frozen_ai");
        stats.addTag("stop_idle_animation");
        stats.addTag(ActorControlTags.Silenced);
        stats.addTag(bound ? "immovable" : ActorControlTags.Staggered);
        return stats;
    }

    private static BaseStats CreateFreezeStats()
    {
        var stats = new BaseStats();
        stats.addTag(ActorControlTags.Disabled);
        stats.addTag("frozen_ai");
        stats.addTag("immovable");
        stats.addTag("stop_idle_animation");
        return stats;
    }

    private static BaseStats CreateSilenceStats()
    {
        var stats = new BaseStats();
        stats.addTag(ActorControlTags.Silenced);
        return stats;
    }

    private static BaseStats CreateConcealmentStats()
    {
        var stats = new BaseStats();
        stats.addTag(ActorControlTags.Concealed);
        return stats;
    }

}
