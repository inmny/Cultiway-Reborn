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
    /// <summary>恶魔逐步从咒印、吸取转为破甲与领地压制。</summary>
    private static void Abyss()
    {
        Add("Demon9", Yin, new(Coil, I.MoonMask, Moon, 3), [Strike(E.Neg), Mark("cursed", 5, K.Damage)],
            Gain("dodge", 2, K.StatusApplied), local: true);
        Add("Demon8", Yin, new(Dive, I.VeinWing, Blood, 2),
            [Strike(E.Neg, bonus: t => t.Has("cursed") ? t.Amount : 5), Leap(1)], Leech(4), local: true);
        Add("Demon7", Yin, new(Gaze, I.DreamPetal, Moon, 5), [Mark("stunned", 3)],
            Mark("cursed", 4, K.StatusApplied), local: true, absent: "stunned");
        Add("Demon6", Yin, new(Jaws, I.VoidTooth, Blood, 5),
            [Word("吞食", K.Actor, K.Healed | K.Damage | K.Blocked, Feast), Leech(2)],
            Gain("rage", 3, K.Healed), check: a => a.getHealth() >= a.getMaxHealth() ? "FullHealth" : null);
        Add("Demon5", Yin, new(Return, I.BloodPetal, Blood, 6),
            [Strike(E.Neg, bonus: t => (t.Cast.LocalCaster?.Has("rage", t.Cast.Now) ?? t.Owner.hasStatus("rage")) ? t.Amount : 0),
             Leech(1), Gain("rage", 15)], Mark("cursed", 4, K.Damage), local: true);
        Add("Demon4", Poison, new(Mist, I.OilBead, Venom, 5),
            [Strike(E.Poison), Mark("poisoned", 5)], Leech(5), area: new(3), local: true);
        Add("Demon3", Metal, new(Shear, I.Serration, Venom, 3), [
            Word("蚀盾", K.Actor, K.StatusCleared, t => t.Clear("shield")), Strike(E.Iron)],
            Mark("cursed", 4, K.StatusCleared));
        Add("Demon2", Ice, new(Palisade, I.ShardViolet, Glass, 7), [Strike(E.Ice), Mark("frozen", 5)],
            Mark("cursed", 3, K.Damage), area: new(4), local: true);
        Add("Demon1", Fire, new(Rift, I.AsuraMask, Flame, 8),
            [Strike(E.Fire), Mark("burning", 5)], Leech(3), area: new(5), local: true);
        Add("Demon0", Yin, new(Return, I.Masque, Moon, 9),
            [Guard("demon"), Strike(E.Neg, 2), Leech(1)], Gain("shield", 4, K.Healed));
    }

    /// <summary>混沌由爆裂、寄生、借壳发展到禁法与遮蔽。</summary>
    private static void Ruins()
    {
        Add("Chaos9", Fire, new(Scatter, I.Cinder, Flame, 8), [Strike(E.Fire, extra: 5)],
            Mark("burning", 2, K.Damage), area: new(2.5f, 3, Burst: true), local: true);
        Add("Chaos8", Metal, new(Fan, I.RivetHelm, Steel, 5), [Strike(E.Iron), Repel(4, 1, true)],
            Mark("slowness", 2, K.Damage), area: new(2.5f, 5, .8f, true), local: true);
        Add("Chaos7", Yin, new(Jaws, I.Jaw, Venom, 3), [Strike(E.Neg, extra: 8), Guard("zombie", K.Damage), Leech(2)],
            Gain("rage", 3), reach: 3);
        Add("Chaos6", Yin, new(Cover, I.Marrow, Moon, 5), [Gain("invincible", 3, K.Actor)],
            Gain("caffeinated", 4, K.StatusApplied), check: a => a.hasStatus("invincible") ? "Invincible" : null);
        Add("Chaos5", Wood, new(Sprout, I.SeedPod, Flame, 4),
            [Guard("lil_pumpkin")], Gain("dodge", 3, K.Arrived), check: NeedsGuard);
        Add("Chaos4", Metal, new(Crown, I.MaskGear, Steel, 6),
            [Guard("assimilator")], Gain("shield", 3, K.Arrived), check: NeedsGuard);
        Add("Chaos3", Chaos, new(Weave, I.Carapace, Blood, 5),
            [Strike(E.Neg), Gain("shield", 6)], Leech(3), local: true);
        Add("Chaos2", Chaos, new(Gaze, I.Iris, Arc, 7),
            [Strike(E.Neg), Mark("spell_silence", 5)], Mark("slowness", 2, K.Damage), area: new(3), local: true);
        Add("Chaos1", Yin, new(Mist, I.Shade, Moon, 11),
            [Strike(E.Wind), Mark("slowness", 5), Hide(6)], Gain("dodge", 3), area: new(5), local: true);
        Add("Chaos0", Chaos, new(Coil, I.RiftPanel, Arc, 8),
            [Strike(E.Neg, 2), Mark("spell_silence", 5), Repel(4)],
            Mark("slowness", 3, K.Damage), area: new(6, 14), local: true);
    }

    /// <summary>奇迹识别真实年龄、身份、攻击者和被救援者。</summary>
    private static void Fate()
    {
        Add("Miracle9", Yang, new(Pact, I.FawnFace, Spirit, 3), [
            Word("安抚", K.Actor, K.StatusApplied, t =>
            {
                if (t.Other.attack_target == t.Owner) t.Other.clearAttackTarget();
                t.Mark("stunned", 5);
            })], Gain("dodge", 3, K.StatusApplied), PotionAim.Animal, absent: "stunned");
        Add("Miracle8", Time, new(Return, I.TimeSand, Bronze, 2), [
            Word("窃年", K.Actor, K.ResourceDrained, t =>
            {
                t.Owner.data.age_overgrowth--;
                t.Other.data.age_overgrowth++;
                t.Owner.setStatsDirty();
                t.Other.setStatsDirty();
                t.Report(K.ResourceDrained);
            })], Gain("caffeinated", 4, K.ResourceDrained), PotionAim.Adult,
            requires: (a, b) => a.getAge() > Math.Max(18, a.subspecies?.age_adult ?? 0) &&
                a.data.age_overgrowth > int.MinValue && b.getAge() < int.MaxValue &&
                b.data.age_overgrowth < int.MaxValue && !b.isBaby());
        Add("Miracle7", Space, new(Weave, I.PaperMan, Jade, 4),
            [Word("挪移", K.Actor, K.Arrived, t =>
            {
                if (Skills.ActionSimulation.RescueAlly(t.Owner, t.Other)) t.Report(K.Arrived);
            })], Mark("shield", 2, K.Arrived), PotionAim.Rescue);
        Add("Miracle6", Yin, new(Dive, I.EchoRobe, Moon, 3),
            [Word("藏影", K.Actor, K.StatusApplied, t =>
            {
                if (t.Other.attack_target == t.Owner) t.Other.clearAttackTarget();
                var p = PotionWorld.Get(t.Owner);
                p.HiddenUntil = t.Cast.Now + 6;
                PotionForms.Wear(p, "ghost", 6);
                t.Report(K.StatusApplied, 6, true);
            })], Gain("dodge", 3, K.StatusApplied), check: a => PotionWorld.Get(a).HiddenUntil > PotionWorld.Now ? "Hidden" : null);
        Add("Miracle5", Space, new(Toss, I.SunMask, Moon, 2),
            [Word("易容", K.Actor, K.StatusApplied, t =>
            {
                var p = PotionWorld.Get(t.Owner);
                PotionForms.Wear(p, t.Other.asset.id, 10, t.Other.id);
                p.HiddenUntil = t.Cast.Now + 3;
                t.Report(K.StatusApplied, 10, true);
            })], Gain("caffeinated", 3, K.StatusApplied),
            requires: (a, b) => PotionWorld.Get(a).Mask != b.id || PotionWorld.Get(a).FormUntil <= PotionWorld.Now);
        Add("Miracle4", Yang, new(Claw, I.SunVane, Bronze, 4), [Strike(E.Iron, bonus: Hunt)],
            Mark("stunned", 1, K.Damage));
        Add("Miracle3", Yin, new(Shear, I.Writ, Steel, 2),
            [Strike(E.Neg, bonus: t => PotionWorld.Has(t.Other) || Cultisyses.HasAnyCultisys(t.Other.GetExtend()) ? 2 * t.Amount : 0)],
            Mark("spell_silence", 2, K.Damage));
        Add("Miracle2", Space, new(Weave, I.SilkEye, Arc, 6),
            [Word("牵线", K.Actor, K.StatusApplied, t =>
            {
                var foe = CombatTargeting.EnemiesAround(t.Other.current_position, 4,
                    new CombatTargeting.CastEnemies(t.Owner.id, t.Owner.kingdom)).FirstOrDefault(u => u != t.Other && PotionWorld.Present(u));
                if (foe == null) t.Mark("stunned", 4);
                else Provoke(t, foe, 5);
            })], Gain("dodge", 3, K.StatusApplied));
        Add("Miracle1", Time, new(Coil, I.Sundial, Bronze, 6),
            [Strike(E.Wind), Mark("slowness", 5), Gain("caffeinated", 8)],
            Gain("dodge", 4), area: new(5), local: true);
        Add("Miracle0", Yang, new(Sprout, I.Flower, Spirit, 7),
            [Heal(4), Mark("invincible", 8, K.Healed)], Word("cleanse", K.Healed, K.StatusCleared, t => t.Clear("poisoned")),
            PotionAim.Patient);
    }
}
