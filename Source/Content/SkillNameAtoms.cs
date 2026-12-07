using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Core.AIGCLib;
using Cultiway.Core.Skills;
using Cultiway.Core.Semantics;
using ElementSemantic = Cultiway.Core.Semantics.SkillSemantics.Element;
using FormSemantic = Cultiway.Core.Semantics.SkillSemantics.Form;
using MotionSemantic = Cultiway.Core.Semantics.SkillSemantics.Motion;
using ThemeSemantic = Cultiway.Core.Semantics.SkillSemantics.Theme;

namespace Cultiway.Content;

internal class SkillNameAtoms : ExtendLibrary<SkillNameAtomAsset, SkillNameAtoms>
{
    public static SkillNameAtomAsset ElementIron { get; private set; }
    public static SkillNameAtomAsset ElementWood { get; private set; }
    public static SkillNameAtomAsset ElementWater { get; private set; }
    public static SkillNameAtomAsset ElementIce { get; private set; }
    public static SkillNameAtomAsset ElementPoison { get; private set; }
    public static SkillNameAtomAsset ElementFire { get; private set; }
    public static SkillNameAtomAsset ElementEarth { get; private set; }
    public static SkillNameAtomAsset ElementNeg { get; private set; }
    public static SkillNameAtomAsset ElementPos { get; private set; }
    public static SkillNameAtomAsset ElementEntropy { get; private set; }
    public static SkillNameAtomAsset ElementWind { get; private set; }
    public static SkillNameAtomAsset ElementLightning { get; private set; }
    public static SkillNameAtomAsset ElementGeneric { get; private set; }

    public static SkillNameAtomAsset FormSlash { get; private set; }
    public static SkillNameAtomAsset FormPierce { get; private set; }
    public static SkillNameAtomAsset FormBall { get; private set; }
    public static SkillNameAtomAsset FormAoe { get; private set; }
    public static SkillNameAtomAsset FormFalling { get; private set; }
    public static SkillNameAtomAsset FormSustain { get; private set; }
    public static SkillNameAtomAsset FormSpell { get; private set; }
    public static SkillNameAtomAsset FormSword { get; private set; }
    public static SkillNameAtomAsset FormNeedle { get; private set; }
    public static SkillNameAtomAsset FormSpear { get; private set; }
    public static SkillNameAtomAsset FormSpike { get; private set; }
    public static SkillNameAtomAsset FormWave { get; private set; }
    public static SkillNameAtomAsset FormBeam { get; private set; }
    public static SkillNameAtomAsset FormWall { get; private set; }
    public static SkillNameAtomAsset FormShield { get; private set; }
    public static SkillNameAtomAsset FormMist { get; private set; }
    public static SkillNameAtomAsset FormPool { get; private set; }
    public static SkillNameAtomAsset FormRift { get; private set; }

    public static SkillNameAtomAsset MotionFalling { get; private set; }
    public static SkillNameAtomAsset MotionGround { get; private set; }
    public static SkillNameAtomAsset MotionSnap { get; private set; }
    public static SkillNameAtomAsset MotionVortex { get; private set; }
    public static SkillNameAtomAsset MotionRain { get; private set; }
    public static SkillNameAtomAsset MotionReturn { get; private set; }
    public static SkillNameAtomAsset MotionZigzag { get; private set; }
    public static SkillNameAtomAsset MotionWave { get; private set; }
    public static SkillNameAtomAsset MotionGroundManifest { get; private set; }
    public static SkillNameAtomAsset MotionChain { get; private set; }

    public static SkillNameAtomAsset ModifierSalvoCount { get; private set; }
    public static SkillNameAtomAsset ModifierBurstCount { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.SkillNameAtom";

    protected override void OnInit()
    {
        SetElement(ElementIron, ElementSemantic.Iron, ["金", "庚金", "锋"],
            [ElementSemantic.Iron, ThemeSemantic.Metal], ElementIndex.Iron);
        SetElement(ElementWood, ElementSemantic.Wood, ["木", "青木", "苍"], [ElementSemantic.Wood], ElementIndex.Wood);
        SetElement(ElementWater, ElementSemantic.Water, ["水", "寒", "玄水"], [ElementSemantic.Water], ElementIndex.Water);
        SetElement(ElementIce, ElementSemantic.Ice, ["冰", "霜", "玄冰"], [ElementSemantic.Ice]);
        SetElement(ElementPoison, ElementSemantic.Poison, ["毒", "瘴", "蚀"], [ElementSemantic.Poison]);
        SetElement(ElementFire, ElementSemantic.Fire, ["火", "炎", "赤"], [ElementSemantic.Fire], ElementIndex.Fire);
        SetElement(ElementEarth, ElementSemantic.Earth, ["土", "岩", "岳"], [ElementSemantic.Earth], ElementIndex.Earth);
        SetElement(ElementNeg, ElementSemantic.Neg, ["阴", "幽", "玄"], [ElementSemantic.Neg], ElementIndex.Neg);
        SetElement(ElementPos, ElementSemantic.Pos, ["阳", "曜", "明"], [ElementSemantic.Pos], ElementIndex.Pos);
        SetElement(ElementEntropy, ElementSemantic.Entropy, ["混", "浊", "墟"], [ElementSemantic.Entropy], ElementIndex.Entropy);
        SetElement(ElementWind, ElementSemantic.Wind, ["风", "岚", "罡"], [ElementSemantic.Wind]);
        SetElement(ElementLightning, ElementSemantic.Lightning, ["雷", "霆", "电"], [ElementSemantic.Lightning]);
        SetElement(ElementGeneric, ElementSemantic.Generic, ["灵", "玄", "元"], []);

        SetForm(FormSlash, FormSemantic.Slash, ["刃", "斩", "锋"], [FormSemantic.Slash],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["斩", "刃", "锋"]);
        SetForm(FormPierce, FormSemantic.Pierce, ["刺", "矢", "锥"], [FormSemantic.Pierce],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["刺", "矢", "锥"]);
        SetForm(FormBall, FormSemantic.Ball, ["丸", "弹", "珠"], [FormSemantic.Ball],
            ["{element}{form}", "{element}{motion}", "{base}"], ["丸", "弹", "珠"]);
        SetForm(FormAoe, FormSemantic.Aoe, ["涡", "域", "阵"], [FormSemantic.Aoe],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["阵", "域", "界"]);
        SetForm(FormFalling, FormSemantic.Falling, ["陨", "落"], [FormSemantic.Falling],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["陨", "落"]);
        SetForm(FormSustain, FormSemantic.Sustain, ["流", "轮", "幕"], [FormSemantic.Sustain],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["幕", "轮", "流"]);
        SetForm(FormSpell, FormSemantic.Spell, ["术", "法", "咒"], [],
            ["{element}{form}", "{element}{ending}", "{motion}{form}", "{base}"], ["术", "法", "诀", "咒"]);
        SetForm(FormSword, FormSemantic.Sword, ["剑", "锋", "光"], [FormSemantic.Sword],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["剑", "诀", "式"], 130);
        SetForm(FormNeedle, FormSemantic.Needle, ["针", "芒", "毫"], [FormSemantic.Needle],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["针", "芒", "诀"], 130);
        SetForm(FormSpear, FormSemantic.Spear, ["枪", "矛", "槊"], [FormSemantic.Spear],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["枪", "矛", "式"], 130);
        SetForm(FormSpike, FormSemantic.Spike, ["刺", "锥", "棱"], [FormSemantic.Spike],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["刺", "锥", "术"], 130);
        SetForm(FormWave, FormSemantic.Wave, ["潮", "浪", "波"], [FormSemantic.Wave],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["潮", "浪", "诀"], 130);
        SetForm(FormBeam, FormSemantic.Beam, ["光", "虹", "束"], [FormSemantic.Beam],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["光", "虹", "术"], 130);
        SetForm(FormWall, FormSemantic.Wall, ["壁", "垣", "墙"], [FormSemantic.Wall],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["壁", "垣", "阵"], 130);
        SetForm(FormShield, FormSemantic.Shield, ["盾", "护", "罩"], [FormSemantic.Shield],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["盾", "罩", "印"], 130);
        SetForm(FormMist, FormSemantic.Mist, ["雾", "烟", "瘴"], [FormSemantic.Mist],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["雾", "瘴", "域"], 130);
        SetForm(FormPool, FormSemantic.Pool, ["池", "潭", "泽"], [FormSemantic.Pool],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["池", "潭", "域"], 130);
        SetForm(FormRift, FormSemantic.Rift, ["裂", "隙", "墟"], [FormSemantic.Rift],
            ["{element}{form}", "{motion}{form}", "{element}{motion}", "{base}"], ["隙", "裂", "界"], 130);

        SetMotion(MotionFalling, MotionSemantic.Falling, ["落", "坠", "陨"],
            ["{element}{motion}", "{motion}{form}"], [MotionSemantic.Falling], ["FallingStrike"]);
        SetMotion(MotionGround, MotionSemantic.Ground, ["地", "岩"],
            ["{motion}{form}", "{element}{motion}"], [], ["GroundCrawl"]);
        SetMotion(MotionSnap, MotionSemantic.Snap, ["闪", "掣"],
            ["{element}{motion}", "{motion}{form}"], [], ["LightningSnap", "AppearAtTarget"]);
        SetMotion(MotionVortex, MotionSemantic.Vortex, ["旋", "涡"],
            ["{element}{form}", "{motion}{form}", "{element}{motion}"], [], ["SlowVortex", "SpiralHoming"]);
        SetMotion(MotionRain, MotionSemantic.Rain, ["雨", "霖"],
            ["{element}{motion}", "{motion}{form}"], [], ["RainFall"]);
        SetMotion(MotionReturn, MotionSemantic.Return, ["回", "返"],
            ["{motion}{form}", "{element}{motion}"], [], ["Boomerang"]);
        SetMotion(MotionZigzag, MotionSemantic.Zigzag, ["折", "掠"],
            ["{motion}{form}", "{element}{motion}"], [], ["Zigzag"]);
        SetMotion(MotionWave, MotionSemantic.Wave, ["波", "澜"],
            ["{element}{motion}", "{motion}{form}"], [], ["SineWave"]);
        SetMotion(MotionGroundManifest, MotionSemantic.GroundManifest, ["涌", "突", "生"],
            ["{element}{motion}", "{motion}{form}"], [MotionSemantic.GroundManifest],
            ["GroundEruptAtTarget"], 130);
        SetMotion(MotionChain, MotionSemantic.Chain, ["链", "跃", "连"],
            ["{element}{motion}", "{motion}{form}"], [MotionSemantic.Chain], ["ChainTargets"], 130);

        SetModifier(ModifierSalvoCount, SkillModifierLibrary.SalvoCount.id, ["连", "复", "重"], 22,
            ["{modifier}{core}", "{modifier}{form}", "{element}{modifier}"],
            ["{modifier}{secondary}{core}", "{secondary}{modifier}{form}"], ["式", "诀"],
            SkillModifierRarity.Common);
        SetModifier(ModifierBurstCount, SkillModifierLibrary.BurstCount.id, ["散", "迸", "裂"], 20,
            ["{modifier}{core}", "{modifier}{form}", "{element}{modifier}"],
            ["{modifier}{secondary}{core}", "{secondary}{modifier}{form}"], ["式", "术"],
            SkillModifierRarity.Common);
    }

    private static void SetElement(SkillNameAtomAsset atom, SemanticAsset semantic, string[] stems,
        SemanticAsset[] matchSemantics,
        int elementIndex = -1)
    {
        atom.semantic = semantic;
        atom.category = SkillNameAtomCategory.Element;
        atom.name_stems = stems;
        atom.match_semantics = matchSemantics;
        atom.element_index = elementIndex;
        atom.priority = 100;
        atom.ScoreContext = context => context.ElementSemantic == semantic ? 10f : 0f;
    }

    private static void SetForm(SkillNameAtomAsset atom, SemanticAsset semantic, string[] stems,
        SemanticAsset[] matchSemantics,
        string[] corePatterns, string[] endingStems, int priority = 100)
    {
        atom.semantic = semantic;
        atom.category = SkillNameAtomCategory.Form;
        atom.name_stems = stems;
        atom.match_semantics = matchSemantics;
        atom.core_patterns = corePatterns;
        atom.ending_stems = endingStems;
        atom.priority = priority;
        atom.ScoreContext = context => context.FormSemantic == semantic ? 10f : 0f;
    }

    private static void SetMotion(SkillNameAtomAsset atom, SemanticAsset semantic, string[] stems,
        string[] corePatterns, SemanticAsset[] matchSemantics, string[] trajectorySuffixes, int priority = 100)
    {
        atom.semantic = semantic;
        atom.category = SkillNameAtomCategory.Motion;
        atom.name_stems = stems;
        atom.match_semantics = matchSemantics;
        atom.trajectory_suffixes = trajectorySuffixes;
        atom.core_pattern = corePatterns[0];
        atom.core_patterns = corePatterns;
        atom.priority = priority;
        atom.ScoreContext = context => context.MotionSemantic == semantic ? 10f : 0f;
    }

    private static void SetModifier(SkillNameAtomAsset atom, string kind, string[] stems, int priority,
        string[] patterns, string[] secondaryPatterns, string[] endingStems, SkillModifierRarity rarity,
        bool allowSecondary = false)
    {
        atom.modifier_asset_ids = [kind];
        atom.category = SkillNameAtomCategory.Modifier;
        atom.name_stems = stems;
        atom.pattern = patterns[0];
        atom.modifier_patterns = patterns;
        atom.secondary_patterns = secondaryPatterns;
        atom.ending_stems = endingStems;
        atom.priority = priority;
        atom.allow_secondary = allowSecondary;
        atom.min_rarity = rarity;
        atom.ScoreModifier = modifier =>
        {
            if (modifier.Id != kind) return 0f;
            return priority + (int)modifier.Rarity * 10 + modifier.ValueTier;
        };
    }

}
