using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using Cultiway.Abstract;
using Cultiway.Content.Semantics;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Core.Semantics;
using Cultiway.Utils.Extension;
using UnityEngine;
using ElementSemantic = Cultiway.Core.Semantics.SkillSemantics.Element;
using EffectSemantic = Cultiway.Core.Semantics.SkillSemantics.Effect;
using ThemeSemantic = Cultiway.Core.Semantics.SkillSemantics.Theme;

namespace Cultiway.Content;

[Dependency(typeof(SemanticVisualColors))]
public class SkillVfxElements : ExtendLibrary<SkillVfxElementAsset, SkillVfxElements>
{
    public static SkillVfxElementAsset Metal { get; private set; }
    public static SkillVfxElementAsset Wood { get; private set; }
    public static SkillVfxElementAsset Water { get; private set; }
    public static SkillVfxElementAsset Ice { get; private set; }
    public static SkillVfxElementAsset Fire { get; private set; }
    public static SkillVfxElementAsset Earth { get; private set; }
    public static SkillVfxElementAsset Neg { get; private set; }
    public static SkillVfxElementAsset Pos { get; private set; }
    public static SkillVfxElementAsset Entropy { get; private set; }
    public static SkillVfxElementAsset Wind { get; private set; }
    public static SkillVfxElementAsset Lightning { get; private set; }
    public static SkillVfxElementAsset Poison { get; private set; }
    public static SkillVfxElementAsset Explosion { get; private set; }
    public static SkillVfxElementAsset Burnout { get; private set; }
    public static SkillVfxElementAsset Gravity { get; private set; }
    public static SkillVfxElementAsset Curse { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.SkillVfxElement";

    protected override void OnInit()
    {
        Metal.SetVisualSemantic(ElementSemantic.Iron, 0.45f, 0.78f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaMetal)
            .SetImpactSound("event:/SFX/HIT/HitSwordSword")
            .MatchAny(10, ElementSemantic.Iron, ThemeSemantic.Metal)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Metal));
        Wood.SetVisualSemantic(ElementSemantic.Wood, 0.42f, 0.78f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaWood)
            .SetImpactSound("event:/SFX/HIT/HitWood")
            .MatchAny(10, ElementSemantic.Wood)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Wood));
        Water.SetVisualSemantic(ElementSemantic.Water, 0.45f, 0.78f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaWater)
            .SetImpactSound("event:/SFX/DROPS/DropWaterBomb")
            .MatchAny(10, ElementSemantic.Water)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Water))
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Water));
        Ice.SetVisualSemantic(ElementSemantic.Ice, 0.55f, 0.82f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaIce)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponFreezeOrbLand")
            .MatchAny(80, ElementSemantic.Ice, EffectSemantic.Freeze)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Ice))
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Ice));
        Fire.SetVisualSemantic(ElementSemantic.Fire, 0.42f, 0.8f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaFire)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponFireballLand")
            .MatchAny(20, ElementSemantic.Fire, EffectSemantic.Burn)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Fire))
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Fire));
        Earth.SetVisualSemantic(ElementSemantic.Earth, 0.4f, 0.78f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaEarth)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponRockLand")
            .MatchAny(10, ElementSemantic.Earth)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Earth));
        Neg.SetVisualSemantic(ElementSemantic.Neg, 0.48f, 0.8f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaNeg)
            .MatchAny(10, ElementSemantic.Neg)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Yin));
        Pos.SetVisualSemantic(ElementSemantic.Pos, 0.45f, 0.8f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaPos)
            .MatchAny(10, ElementSemantic.Pos)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Yang));
        Entropy.SetVisualSemantic(ElementSemantic.Entropy, 0.5f, 0.82f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaEntropy)
            .MatchAny(68, ElementSemantic.Entropy, EffectSemantic.Random)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Chaos));
        Wind.SetVisualSemantic(ElementSemantic.Wind, 0.35f, 0.72f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaWind)
            .SetImpactSound("event:/SFX/HIT/HitGeneric")
            .MatchAny(30, ElementSemantic.Wind)
            .MatchAll(28, ElementSemantic.Water, ElementSemantic.Wood)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Wind))
            .SetGroundImpact((tile, rad, isArea, source) => ApplyWindImpact(tile, rad, isArea, source, false),
                (tile, rad, isArea, source) => ApplyWindImpact(tile, rad, isArea, source, true));
        Lightning.SetVisualSemantic(ElementSemantic.Lightning, 0.55f, 0.86f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaLightning)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponPlasmaBallLand")
            .MatchAny(30, ElementSemantic.Lightning)
            .MatchAll(28, ElementSemantic.Water, ElementSemantic.Fire)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Lightning));
        Poison.SetVisualSemantic(ElementSemantic.Poison, 0.52f, 0.82f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaPoison)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponGreenOrbLand")
            .MatchAny(70, ElementSemantic.Poison)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Poison))
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Poison));
        Explosion.SetVisualSemantic(EffectSemantic.Blast, 0.55f, 0.86f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaExplosion)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponFireballLand")
            .MatchAny(60, EffectSemantic.Blast)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Chaos));
        Burnout.SetVisualSemantic(EffectSemantic.Burn, 0.62f, 0.9f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaBurnout)
            .SetImpactSound("event:/SFX/WEAPONS/WeaponFireballLand")
            .MatchAll(75, EffectSemantic.Burn, EffectSemantic.Power)
            .SetGroundFlyOver(tile => Pass(tile, SpellV4Decorations.Fire))
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Fire));
        Gravity.SetVisualSemantic(EffectSemantic.Pull, 0.52f, 0.82f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaGravity)
            .MatchAny(65, EffectSemantic.Pull)
            .SetGroundImpact(ApplyGravityImpact);
        Curse.SetVisualSemantic(EffectSemantic.Curse, 0.58f, 0.84f)
            .SetGrantDrop(WorldboxGame.Drops.WanfaCurse)
            .SetImpactSound("event:/SFX/DROPS/DropCurse")
            .MatchAny(76, EffectSemantic.Curse, EffectSemantic.Execute)
            .SetGroundImpact((tile, radius, area, source) => Strike(tile, radius, area, source, SpellV4Decorations.Yin));

        // 性质采用稳定编号；复合性质的伤害组成和表现分别明确登记。
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["metal"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="metal", NameKey="Cultiway.SkillSettings.Nature.Metal", Element=Cultiway.Core.ElementComposition.Static.Iron, Visual=Metal, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["wood"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="wood", NameKey="Cultiway.SkillSettings.Nature.Wood", Element=Cultiway.Core.ElementComposition.Static.Wood, Visual=Wood, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["water"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="water", NameKey="Cultiway.SkillSettings.Nature.Water", Element=Cultiway.Core.ElementComposition.Static.Water, Visual=Water, CanConduct=true };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["fire"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="fire", NameKey="Cultiway.SkillSettings.Nature.Fire", Element=Cultiway.Core.ElementComposition.Static.Fire, Visual=Fire, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["earth"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="earth", NameKey="Cultiway.SkillSettings.Nature.Earth", Element=Cultiway.Core.ElementComposition.Static.Earth, Visual=Earth, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["yin"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="yin", NameKey="Cultiway.SkillSettings.Nature.Yin", Element=Cultiway.Core.ElementComposition.Static.Neg, Visual=Neg, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["yang"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="yang", NameKey="Cultiway.SkillSettings.Nature.Yang", Element=new Cultiway.Core.ElementComposition(pos:1), Visual=Pos, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["chaos"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="chaos", NameKey="Cultiway.SkillSettings.Nature.Chaos", Element=new Cultiway.Core.ElementComposition(entropy:1), Visual=Entropy, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["lightning"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="lightning", NameKey="Cultiway.SkillSettings.Nature.Lightning", Element=Cultiway.Core.ElementComposition.Static.Lightning, Visual=Lightning, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["ice"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="ice", NameKey="Cultiway.SkillSettings.Nature.Ice", Element=Cultiway.Core.ElementComposition.Static.Ice, Visual=Ice, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["wind"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="wind", NameKey="Cultiway.SkillSettings.Nature.Wind", Element=Cultiway.Core.ElementComposition.Static.Wind, Visual=Wind, CanConduct=false };
        Cultiway.Core.Skills.Settings.SkillNatureCatalog.Natures["poison"] = new Cultiway.Core.Skills.Settings.SkillNatureDefinition { Id="poison", NameKey="Cultiway.SkillSettings.Nature.Poison", Element=Cultiway.Core.ElementComposition.Static.Poison, Visual=Poison, CanConduct=false };
    }

    /// <summary>既有作用仍按原接触位置进入地表规则。人物风力和引力由各自原有入口执行。</summary>
    private static void Strike(WorldTile tile, int radius, bool area, BaseSimObject source, string material)
    {
        float width = area ? Mathf.Max(.1f, radius) : .1f;
        var footprint = SpellGroundFootprint.Circle(GroundCoverageV4.Centre(tile), width, Vector2.right);
        WorldInfluence.Apply(footprint, material, Mathf.Sqrt(Mathf.Max(1, width)), source as Actor);
    }

    private static void Pass(WorldTile tile, string material) =>
        WorldInfluence.Apply(SpellGroundFootprint.Circle(GroundCoverageV4.Centre(tile), .1f, Vector2.right), material, .32f, null);

    private static void ApplyWindImpact(WorldTile tile, int rad, bool isArea, BaseSimObject sourceObj, bool groundMotion)
    {
        int radius = isArea && rad > 0 ? rad : 2;
        ApplyWindForce(tile, radius, 2f, sourceObj, groundMotion);
        Strike(tile, radius, true, sourceObj, SpellV4Decorations.Wind);
    }

    private static void ApplyGravityImpact(WorldTile tile, int rad, bool isArea, BaseSimObject sourceObj)
    {
        int radius = isArea && rad > 0 ? rad : 3;
        World.world.applyForceOnTile(tile, radius, 3f, pForceOut: false);
        Strike(tile, radius, true, sourceObj, SpellV4Decorations.Space);
    }

    private static void ApplyWindForce(WorldTile tile, int radius, float strength, BaseSimObject sourceObj, bool groundMotion)
    {
        var sqrRadius = radius * radius;
        foreach (var actor in Finder.getUnitsFromChunk(tile, 1))
        {
            if (sourceObj != null && !sourceObj.isRekt() && sourceObj.isActor() && actor == sourceObj.a) continue;
            if (Toolbox.SquaredDistTile(actor.current_tile, tile) > sqrRadius) continue;

            var dx = (float)(actor.current_tile.x - tile.x);
            var dy = (float)(actor.current_tile.y - tile.y);
            var length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f)
            {
                var angle = Randy.randomFloat(0f, Mathf.PI * 2f);
                dx = Mathf.Cos(angle);
                dy = Mathf.Sin(angle);
                length = 1f;
            }

            var distanceFactor = Mathf.Clamp01(1f - length / radius);
            var force = strength * (0.55f + distanceFactor * 0.45f);
            float x = dx / length * force, y = dy / length * force;
            if (groundMotion) ConstructedAbilityService.ApplyLegacyGroundSlide(actor, sourceObj, x, y);
            else actor.GetExtend().GetForce(sourceObj, x, y, 0f);
        }
    }

}
