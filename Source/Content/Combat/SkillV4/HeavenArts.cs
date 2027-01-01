using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using E = Cultiway.Core.ElementComposition.Static;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using G = Cultiway.Core.Skills.Spells.SpellGesture;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>天地诸法中尚缺的形体与作用。飞行、挡面、落区、控制和施法源沿用现有入口。</summary>
internal static partial class HeavenArts
{
    /// <summary>先定义实际作用，再给同一种作用选择离手或落地的形态。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell, string Material, SpellRecipe Recipe)> Offerings()
    {
        var sun = new ElementComposition(pos:1);
        var voidPower = new ElementComposition(entropy:1);
        var lingering = new EffectRule(K.Damage, Poison, SpellRepeat.OncePerTarget, emits:K.StatusApplied);
        var clear = new EffectRule(K.Damage, Reveal, SpellRepeat.OncePerTarget, emits:K.StatusCleared);
        var stop = ArtFlight.Bind(() => StatusEffects.Stagger);
        var rise = ArtFlight.Move(2.35f);

        yield return Wall("wind_curtain", "WindCurtain", M.Wind, "wood", 5,
            IceScreenV4.Barrier(M.Wind, InkPatterns.GustWall, .08f, .88f, 9, ScaleChange.Store));
        yield return Wall("fire_curtain", "FireCurtain", M.Fire, "fire", 8,
            IceScreenV4.Barrier(M.Fire, InkPatterns.EmberWall, .47f, 2.48f, 17, ScaleChange.Grow));
        yield return Bolt("fire_serpent", "FireSerpent", M.Fire, "fire", G.Lash, CoilInk.Serpent,
            .58f, .38f, .96f, -1.23f, .21f, 6, 11, E.Fire,
            new EffectRule(K.Damage, Ignite, SpellRepeat.OncePerTarget, emits:K.StatusApplied), train:3.6f);
        yield return Bolt("thorn_pod", "ThornPod", M.Wood, "wood", G.Needle, MeridianInk.Pod,
            .51f, .43f, .94f, 1.15f, .75f, 6, 12, E.Wood, ArtFlight.Bind(() => StatusEffects.Bound));
        yield return Bolt("tide_arrow", "TideArrow", M.Water, "water", G.Lash, MeridianInk.Fish,
            .45f, .31f, .77f, -.78f, .16f, 5, 14, E.Water, ArtFlight.Move(1.22f));
        yield return Bolt("peak_seal", "PeakSeal", M.Earth, "earth", G.Press, StoneInk.Summit,
            .88f, .59f, 1.03f, 0, 2.55f, 8, 24, E.Earth, stop, StoneInk.Scatter, new Vector2(.81f, .56f));
        yield return Bolt("thunder_writ", "ThunderWrit", M.Lightning, "fire", G.Bolt, MeridianInk.Talisman,
            .49f, .48f, .51f, -.37f, .54f, 7, 15, E.Lightning, ArtFlight.Bind(() => StatusEffects.Silence));
        yield return Bolt("unseen_wind", "UnseenWind", M.Wind, "wood", G.Drift, MeridianInk.Pinwheel,
            .81f, .28f, .82f, 1.04f, .24f, 6, 12, E.Wind, rise);
        yield return Bolt("venom_moth", "VenomMoth", M.Poison, "wood", G.Drift, FlightInk.Moth,
            .57f, .36f, 1.18f, -1.22f, .63f, 6, 8, E.Poison, lingering, footprint:new Vector2(1.04f,.54f));
        yield return Bolt("moon_eclipse", "MoonEclipse", M.Yin, "neg", G.Vortex, SkyInk.Moon,
            .65f, .51f, .97f, 1.66f, .41f, 7, 15, E.Neg, ArtFlight.Bind(() => StatusEffects.Weaken));
        yield return Bolt("sun_crow", "SunCrow", M.Yang, "pos", G.Thunder, FlightInk.Crow,
            .67f, .46f, .79f, -.42f, 1.37f, 7, 19, sun, clear, footprint:new Vector2(1.16f,.62f));
        yield return Bolt("fold_space", "FoldSpace", M.Space, "entropy", G.Passage, GateInk.Fold,
            .62f, .42f, .73f, 0, .12f, 8, 13, voidPower, new EffectRule(K.Actor, Shift,
                SpellRepeat.OncePerTarget, emits:K.Arrived));
        yield return Bolt("turn_sand", "TurnSand", M.Time, "entropy", G.Stasis, MeridianInk.Hour,
            .60f, .48f, 1.09f, .74f, .64f, 7, 11, voidPower, ArtFlight.Bind(() => StatusEffects.Slow));
        yield return Bolt("return_origin", "ReturnOrigin", M.Chaos, "entropy", G.Orb, MeridianInk.Knot,
            .61f, .44f, .88f, .93f, .19f, 8, 16, voidPower, new EffectRule(K.Damage, Unravel,
                SpellRepeat.OncePerTarget, emits:K.StatusCleared));

        yield return Field("bramble_grove", "BrambleGrove", M.Wood, "wood", MeridianInk.Grove, 2.25f, 3,
            .52f, 1, 8, 6, E.Wood, ArtFlight.Bind(() => StatusEffects.Slow),6,15,4);
        yield return Field("sky_spiral", "SkySpiral", M.Wind, "wood", MeridianInk.Twister, 2.05f, 3,
            .44f, .83f, 7, 5, E.Wind, new EffectRule(K.Actor, Shift, emits:K.Arrived));
        yield return Field("well_prison", "WellPrison", M.Water, "water", MeridianInk.Whirlpool, 1.94f, 3,
            .42f, .7f, 7, 5, E.Water, ArtFlight.Bind(() => StatusEffects.Imprisoned),5,22,3);
        yield return Field("sky_fence", "SkyFence", M.Space, "entropy", MeridianInk.Enclosure, 2.16f, 3,
            .53f, 1, 9, 4, voidPower, ArtFlight.Bind(() => StatusEffects.Bound),6,24,3);
        yield return Field("rift", "Rift", M.Space, "entropy", MeridianInk.Breach, 1.46f, 2,
            .46f, 1, 6, 7, voidPower, new EffectRule(K.Actor, Shift, emits:K.Arrived));
        yield return Field("yesterday", "Yesterday", M.Time, "entropy", MeridianInk.River, 2.25f, 3,
            .62f, 1, 9, 4, voidPower, Recall());
        yield return Field("afterimage", "Afterimage", M.Time, "entropy", MeridianInk.Echoes, 1.35f, 2,
            .87f, .56f, 5, 8, voidPower, stop);
        yield return Field("day_break", "DayBreak", M.Yang, "pos", SkyInk.Dawn, 2.05f, 3,
            .38f, .86f, 8, 7, sun, clear);
        yield return Field("black_tide", "BlackTide", M.Yin, "neg", SkyInk.Night, 2.18f, 3,
            .51f, .62f, 8, 5, E.Neg, ArtFlight.Bind(() => StatusEffects.Daze));
        yield return Field("hungry_void", "HungryVoid", M.Chaos, "entropy", MeridianInk.Collapse, 2.1f, 4,
            .41f, .46f, 9, 6, voidPower, new EffectRule(K.Damage, Unravel, SpellRepeat.OncePerTarget, emits:K.StatusCleared));
        yield return Field("miasma_nest", "MiasmaNest", M.Poison, "wood", MeridianInk.Nest, 1.88f, 4,
            .49f, .8f, 7, 3, E.Poison, lingering);
    }

    /// <summary>与冰屏共用已有的合法干地判断，真实挡量由法体持有。</summary>
    internal static (BasicSpellDefinition, string, SpellRecipe) Wall(string id, string label, string material,
        string icon, int cost, SpellRecipe recipe) =>
        (new BasicSpellDefinition("v4." + id, "Cultiway.SkillV4." + label, "element_root/" + icon, cost,
            IceScreenCast.Range, 0, ActiveAbilityTargetMode.Point)
        {
            Role = BasicSpellRole.Guard,
            AimRule = IceScreenCast.Registration.AimRule
        }, material, recipe);

    /// <summary>单体轨迹可交给阵势改道。状态或位移随命中事件走，不绑画稿。</summary>
    private static (BasicSpellDefinition, string, SpellRecipe) Bolt(string id, string label, string material, string icon,
        G gesture, InkPattern paint, float width, float prepare, float duration, float side, float lift,
        int cost, int damage, ElementComposition element, EffectRule extra, InkPattern impact = null, Vector2 footprint = default, float train = 0)
    {
        var skin = new SpellSkin(SpellSkin.For(material).Color, paint, impact);
        var recipe = ArtFlight.Launch(gesture, skin, width, prepare, duration, 1, 0,
            ArtFlight.Bend(duration, side, lift), 1, true, false, footprint, train, WorldSpellEffects.Damage(damage, element, true), extra);
        return Entry(id, label, material, icon, cost, width, recipe);
    }

    /// <summary>每一拍重取当地受体。离开后不再吃到整片区域的后续伤害。</summary>
    private static (BasicSpellDefinition, string, SpellRecipe) Field(string id, string label, string material, string icon,
        InkPattern paint, float width, int count, float interval, float last, int cost, int damage,
        ElementComposition element, EffectRule extra, int staves=0, float guard=0, int losses=0)
    {
        var recipe = PlacedArt.Course(G.Field, paint, SpellSkin.For(material).Color, width, .38f, interval, count, last, 0,
            WorldSpellEffects.Damage(damage, element, repeat:SpellRepeat.EveryEvent), extra);
        if(staves>0)PlacedArt.Enclose(recipe,staves,guard,losses);
        return Entry(id, label, material, icon, cost, width, recipe);
    }

    /// <summary>单体与阵地都读取实际敌距和威胁。低境界仍能自己使用原术。</summary>
    private static (BasicSpellDefinition, string, SpellRecipe) Entry(string id, string label, string material,
        string icon, int cost, float radius, SpellRecipe recipe) =>
        (new BasicSpellDefinition("v4." + id, "Cultiway.SkillV4." + label, "element_root/" + icon, cost, 12, radius)
        {
            Channel = ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
            Relation = SkillUseTargetRelation.Hostile, Role = BasicSpellRole.Attack,
            AiWeight = (actor, target) => target == null ? 0 : recipe.PulseInterval > 0
                ? 11 + Mathf.Min(4, actor._aggression_targets.Count) * 4
                : 15 + ((actor.current_position - target.current_position).sqrMagnitude > 16 ? 5 : 0)
        }, material, recipe);

    /// <summary>火蛇伤人方能留下余火，穿行与受阻不附灼烧。</summary>
    internal static void Ignite(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        SpellOperations.Affect(effect, "burn", 2f, victim => CombatStatusEffects.ApplyTickingStatusResult(
            victim, StatusEffects.Burn, 2f, 3f, E.Fire, cast.PresentAuthor), 3f);
    }

    /// <summary>实伤之后按毒矢原有的持续伤害结算。</summary>
    internal static void Poison(SpellEffectContext effect) => TryPoison(effect);

    /// <summary>只在目标实际染毒后承认用药。</summary>
    internal static bool TryPoison(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        return SpellOperations.Affect(effect, "poison", 2.5f, victim =>
            VenomDartCast.ApplyPoison(victim, cast.PresentAuthor, cast.CasterPower, 2.5f, 3f), 3f);
    }

    /// <summary>消去隐匿时才交出解蔽结果。</summary>
    internal static void Reveal(SpellEffectContext effect) => Dispel(effect, "concealed", StatusEffects.Concealed);

    /// <summary>截断正在借用的加速。</summary>
    private static void Unravel(SpellEffectContext effect) => Dispel(effect, "haste", StatusEffects.HasteBlessing);

    /// <summary>本体和演武中的状态走同一条确认路径。</summary>
    private static void Dispel(SpellEffectContext effect, string key, Core.Libraries.StatusEffectAsset status) =>
        SpellOperations.Affect(effect, key, 0, target => CombatStatusEffects.RemoveStatusResult(target, status));


    /// <summary>沿入射线法向错位。两侧由阵位交错，遵守真实碰壁和抗性。</summary>
    internal static void Shift(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 normal = effect.Part.Frame.Side;
        if ((effect.Part.Step.Index & 1) != 0) normal = -normal;
        SpellOperations.Slide(effect, new SpellOperations.Recipient(cast, effect.Result.Target), normal,
            1.72f * effect.Part.Frame.DetailScale, .25f, .09f, .62f);
    }

    private const float FootDelay = .63f;

    /// <summary>只记本场首次脚印。规则持有的延迟动作只用目标编号、脚点和剩余时间。</summary>
    internal static EffectRule Recall() => new(K.Actor, Remember, SpellRepeat.OncePerTarget, emits:K.Pulled)
    {
        OnDue = PullBack,
        ResumeWarning = Footprint
    };

    private static void Remember(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var hit = effect.Result;
        var target = new SpellOperations.Recipient(cast, hit.Target);
        if (!target.Alive) return;
        // 一拍内可能已有人移步。保留首次触身给出的脚印，不把整片地面或临时人物带到下一拍。
        Vector2 mark = hit.RecipientFoot ?? (Vector2)target.Foot;
        var memory = effect.WithResult(new SpellEvent(hit.Kind, hit.Point, hit.Target, direction:hit.Direction,
            recipientFoot:mark));
        Footprint(memory, FootDelay);
        memory.Delay(FootDelay, PullBack);
    }

    private static void Footprint(SpellEffectContext effect, float remaining)
    {
        if (remaining <= 0 || effect.Result.RecipientFoot is not { } mark) return;
        var cast = (WorldSpellCast)effect.World;
        cast.Visuals.After(Brushwork.FootInTime, new InkPose(mark, effect.Part.Frame.Forward,
            effect.Part.Frame.Side, 0, 0, 1, effect.Part.Step.Index), SpellSkin.For(effect.Part.Recipe.Material).Color,
            FootDelay, 1.37f, Mathf.Max(0, FootDelay - remaining));
    }

    private static void PullBack(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (effect.Result.RecipientFoot is not { } mark || !cast.Allows(mark)) return;
        var target = new SpellOperations.Recipient(cast, effect.Result.Target);
        if (!target.Alive) return;
        Vector2 delta = mark - (Vector2)target.Foot;
        if (delta.sqrMagnitude < .04f || delta.sqrMagnitude > 64) return;
        SpellOperations.Slide(effect, target, delta.normalized, Mathf.Min(delta.magnitude, 3.5f),
            .36f, .12f, .74f, pull:true);
    }
}
