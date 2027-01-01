using System;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using static Cultiway.Content.Combat.SkillV4.ContactWords;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using static Cultiway.Content.Visuals.PixelFx.ContactStroke;
using static Cultiway.Content.Visuals.PixelFx.ContactInk;
using static Cultiway.Content.Visuals.PixelFx.Pigment;
using E = Cultiway.Core.ElementComposition.Static;
using I = Cultiway.Content.Visuals.PixelFx.ArtTiles;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.ExternalPotions;

internal static partial class PotionArts
{
    /// <summary>逐项指定动作、接触时作用、融会后接续和允许的场地。缺一个序列即拒绝登记。</summary>
    internal static void Register()
    {
        Grove();
        HuntPack();
        Storm();
        Abyss();
        Ruins();
        Fate();
        foreach (Pathway path in Enum.GetValues(typeof(Pathway)))
            for (int i = 0; i < 10; i++)
                if (FromCode(PotionLedger.Key(path, i)) == null) throw new InvalidOperationException(path.ToString() + i);
    }

    /// <summary>生命由培苗、救疾转入根系与荫护。</summary>
    private static void Grove()
    {
        Add("Life9", Wood, new(Sprout, I.Bud, WildBough, 3),
            [Word("催发", K.ObjectContact, K.Grown, t =>
            {
                var crop = PotionEffects.Tile(t.Result.Point)?.building;
                if (crop?.id == t.Result.Target && PotionEffects.CanGrow(t.Owner, crop.current_tile) &&
                    PotionEffects.Grow(crop)) t.Report(K.Grown);
            })], Gain("caffeinated", 3, K.Grown), PotionAim.Crop);
        Add("Life8", Wood, new(Weave, I.Herb, Jade, 3), [Heal(2)], Mark("dodge", 2, K.Healed), PotionAim.Patient);
        Add("Life7", Water, new(Scatter, I.MedicineFlask, Spirit, 6),
            [Word("拔疫", K.Actor, K.StatusCleared | K.Healed, t =>
            {
                if (!t.Clear("poisoned") && !t.Clear("burning")) t.Mend(3 * t.Amount);
            })], Word("aftercare", K.StatusCleared, K.Healed, t => t.Mend(8)), PotionAim.Urgent);
        Add("Life6", Wood, new(Pact, I.Paw, Bronze, 2),
            [Word("安兽", K.Actor, K.StatusApplied | K.Arrived, t =>
            {
                if (t.Other.isAnimal()) t.Mark("stunned", 6);
                else if (PotionEffects.Guard(t.Owner, t.Other, "wolf")) t.Report(K.Arrived, 1, true);
            })], Gain("dodge", 3, K.Arrived | K.StatusApplied), PotionAim.Tame);
        Add("Life5", Metal, new(Shear, I.KitchenKnife, Bronze, 1), [
            Strike(E.Iron, bonus: t => t.Other.getHealth() * 2L < t.Other.getMaxHealth() ? t.Amount : 0),
            Word("取肉", K.Damage, K.ResourceRestored, t =>
            {
                if (t.Other == null || !t.Other.isAnimal() || t.Receiver.Alive && t.Other.getHealth() > 0) return;
                int before = t.Owner.inventory.getResource("meat");
                t.Owner.addToInventory("meat", 1);
                if (t.Owner.inventory.getResource("meat") > before) t.Report(K.ResourceRestored, 1, true);
            })], Mark("slowness", 2, K.Damage));
        Add("Life4", Yin, new(Return, I.RedPearl, Blood, 3), [Strike(E.Neg), Leech(1)], Gain("dodge", 2, K.Healed), local: true);
        Add("Life3", Wood, new(Root, I.Briar, WildBough, 5),
            [Heal(1), Gain("slowness", 4, K.Healed)], Mark("caffeinated", 2, K.Healed),
            PotionAim.Patient, area: new(5, 10));
        Add("Life2", Wood, new(Palisade, I.Barb, WildBough, 9),
            [Strike(E.Wood), Mark("slowness", 5), Repel(3)], Mark("poisoned", 2, K.Damage), area: new(4), local: true);
        Add("Life1", Wood, new(Cover, I.FleckLeaf, WildBough, 7),
            [Heal(4), Mark("shield", 5)], Mark("dodge", 2, K.Healed), PotionAim.Patient, area: new(5, 10));
        Add("Life0", Wood, new(Sprout, I.JadeKnot, Jade, 9),
            [Heal(4), Mark("shield", 12), Word("解毒", K.Actor, K.StatusCleared, t => t.Clear("poisoned"))],
            Word("extinguish", K.Healed, K.StatusCleared, t => t.Clear("burning")), PotionAim.Patient, area: new(5, 10));
    }

    /// <summary>兽性从盗食、下毒、扑杀，转为借同伴、地势和伤势发力。</summary>
    private static void HuntPack()
    {
        Add("Beast9", Metal, new(Dash, I.Coin, Bronze, 2), [
            Word("偷取", K.Actor, K.ResourceDrained, t =>
            {
                if (!PotionForms.Steal(t.Owner, t.Other)) return;
                PotionWorld.Get(t.Owner).HiddenUntil = t.Cast.Now + 2;
                t.Report(K.ResourceDrained);
            }), Strike(E.Iron), Gain("caffeinated", 4, K.Damage | K.ResourceDrained)],
            Gain("dodge", 2, K.ResourceDrained), reach: 3);
        Add("Beast8", Poison, new(Coil, I.Viper, Venom, 2), [Mark("poisoned", 6)],
            Mark("slowness", 2, K.StatusApplied), local: true, absent: "poisoned");
        Add("Beast7", Wind, new(Claw, I.PawBack, Steel, 3),
            [Strike(E.Wind, bonus: t => t.Has("poisoned") ? t.Amount : 0), Gain("dodge", 2)],
            Hide(2), reach: 3, local: true);
        Add("Beast6", Wind, new(Toss, I.Fruit, Bronze, 2),
            [Word("引怒", K.Actor, K.StatusApplied, t => Provoke(t, t.Owner, 4)), Gain("dodge", 3, K.StatusApplied)],
            Gain("caffeinated", 2, K.StatusApplied), requires: (a, t) => t.attack_target != a || !t.hasStatus("angry"));
        Add("Beast5", Wind, new(Pact, I.HuntSide, Moon, 4),
            [Strike(E.Iron, bonus: t => 10 * CombatTargeting.CandidateChunks(t.Owner.current_position, 4).Where(u =>
                u != t.Owner && PotionWorld.Present(u) && u.kingdom == t.Owner.kingdom &&
                (u.current_position - t.Owner.current_position).sqrMagnitude < 16).Take(4).Count())],
            Mark("slowness", 3, K.Damage));
        Add("Beast4", Water, new(Dive, I.ScaleMail, Rain, 4),
            [Strike(E.Water, bonus: t => t.Owner.current_tile.IsOceanAround() ? t.Amount : 0),
             Word("潜行", K.Damage, K.StatusApplied, t =>
             {
                 int span = t.Owner.current_tile.IsOceanAround() ? 5 : 2;
                 PotionWorld.Get(t.Owner).HiddenUntil = t.Cast.Now + span;
                 t.Report(K.StatusApplied, span, true);
             })], Gain("dodge", 2));
        Add("Beast3", Earth, new(Crush, I.Paw, Rock, 4),
            [Strike(E.Earth, bonus: t =>
            {
                var body = t.Cast.LocalCaster;
                int wounds = body == null ? t.Owner.getMaxHealth() - t.Owner.getHealth() : body.Maximum - body.Health;
                return Math.Min(t.Amount, Math.Max(0, wounds));
            })], Gain("rage", 4), local: true);
        Add("Beast2", Earth, new(Dash, I.MineralBrow, Rock, 6), [Strike(E.Earth), Mark("stunned", 5), Repel(7)],
            Gain("shield", 2), area: new(3), local: true);
        Add("Beast1", Fire, new(Breath, I.DragonMask, Flame, 7),
            [Strike(E.Fire), Mark("burning", 5), Leap(1.8f)], Mark("slowness", 2, K.Damage), area: new(4), local: true);
        Add("Beast0", Earth, new(Crown, I.AzureCrown, Bronze, 8),
            [Guard("bear"), Strike(E.Earth), Mark("stunned", 5), Repel(5)], Gain("rage", 5), area: new(5));
    }

    /// <summary>以命中为凭，整批只借一次腾空。</summary>
    private static SpellAffix Leap(float lift) => Word("腾身", K.Damage, K.None, t =>
    {
        if (t.Cast.LocalCaster is { } body) body.Push(t.Cast.Now, UnityEngine.Vector2.zero, lift, .35f);
        else t.Owner.addForce(0, 0, lift);
    }, SpellRepeat.OncePerCast);

    /// <summary>火借风势，随后按实际作用区分化出天灾。</summary>
    private static void Storm()
    {
        Add("Calamity9", Fire, new(Flare, I.Fire, Flame, 3), [Strike(E.Fire), Mark("burning", 4)],
            Mark("slowness", 2, K.Damage), local: true);
        Add("Calamity8", Wind, new(Breath, I.Breeze, Rain, 3),
            [Strike(E.Wind), Word("借火", K.Actor, K.StatusApplied, t =>
            {
                if (t.First) t.Mark("slowness", 3);
                else if (t.Primary.Body?.Has("burning", t.Cast.Now) ?? t.Primary.Person?.hasStatus("burning") == true) t.Mark("burning", 3);
            }), Repel(4, 2, true)], Gain("caffeinated", 3), area: new(2.5f, 3, Burst: true), local: true);
        Add("Calamity7", Ice, new(Crown, I.Ivory, Glass, 5), [Strike(E.Ice), Mark("frozen", 4)],
            Mark("slowness", 4, K.Damage), local: true);
        Add("Calamity6", Lightning, new(Fork, I.Cinder, Arc, 4), [Strike(E.Lightning, 2), Mark("stunned", 5)],
            Mark("burning", 2, K.Damage), area: new(2), local: true);
        Add("Calamity5", Poison, new(Shower, I.Drop, Venom, 13), [Strike(E.Poison), Mark("poisoned", 5)],
            Mark("slowness", 2, K.Damage), area: new(4), local: true);
        Add("Calamity4", Earth, new(Rift, I.Shale, Rock, 6), [Strike(E.Earth), Mark("stunned", 5), Repel(6)],
            Gain("shield", 3), area: new(4), local: true);
        Add("Calamity3", Earth, new(Crush, I.Crag, Flame, 8), [Strike(E.FireEarth, 2), Repel(4)],
            Mark("burning", 3, K.Damage), area: new(4), local: true);
        Add("Calamity2", Fire, new(Flare, I.HotSteel, Flame, 8), [Strike(E.Fire), Mark("burning", 5), Repel(4)],
            Mark("stunned", 1, K.Damage), area: new(5), local: true);
        Add("Calamity1", Poison, new(Mist, I.Skull, Venom, 7),
            [Word("染疫", K.Actor, K.StatusApplied, t =>
            {
                if (t.First && !t.Other.hasTrait("plague") && t.Other.addTrait("plague")) t.Report(K.StatusApplied);
            }), Strike(E.Poison), Mark("poisoned", 5)], Mark("slowness", 2, K.Damage), area: new(4));
        Add("Calamity0", Lightning, new(Fork, I.GoldenEaves, Flame, 9),
            [Strike(E.Lightning, 3), Mark("burning", 5), Repel(8)], Mark("stunned", 2, K.Damage),
            area: new(6, 14), local: true);
    }
}
