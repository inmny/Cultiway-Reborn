using System;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>誓言只认定能核实的行为。战败、易主、强制移动和丧失行动能力都不会直接构成背誓。</summary>
public struct Commitment
{
    [Flags] public enum Duty { None = 0, Loyalty = 1, Protect = 2, Courage = 4, Avenge = 8, Conquer = 16, Honor = 32, Justice = 64 }
    public Duty Promise;
    public long Realm, Adversary;
    public int Resolve, Reparation;
    public bool Broken;
    /// <summary>最后一次导致背誓的条款。旧记录为空时仍按原先重修次数处理。</summary>
    public Duty Breach;
    /// <summary>上次公正裁决的对象。同一对象连击只记一次。</summary>
    public long Judged;


    /// <summary>从服役对象、受击和个人打法形成承诺。破誓后至少再完成六次训练。</summary>
    internal void Train(ActorExtend owner, in Knight knight)
    {
        if (knight.level < 4 || owner.Base.kingdom is not { } nation) return;
        if (Broken && ++Reparation < 6 || !Broken && Promise != Duty.None) return;
        Realm = nation.id;
        Promise = Duty.Loyalty | Duty.Honor | Duty.Justice | (knight.breath.Guard >= .4f ? Duty.Protect : Duty.Courage);
        if (Adversary > 0) Promise |= Duty.Avenge;
        if (knight.breath.Tempo >= .65f) Promise |= Duty.Conquer;
        Broken = false;
        Breach = Duty.None;
        Judged = 0;
        Resolve = Reparation = 0;
    }

    internal void Witness(Duty deed)
    {
        if (!Broken && (Promise & deed) != 0) Resolve = Math.Min(12, Resolve + 1);
    }

    /// <summary>只认有明确目标的主动出击。两界分别从实际交战关系取目标，不使用访客停放位置。</summary>
    private static bool Directed(Actor attacker, Actor victim)
    {
        if (attacker.hasTrait("madness") || attacker.is_unconscious || CombatControl.Incapacitated(attacker)) return false;
        var worlds = ModClass.I.SubWorldManager;
        if (worlds.Locate(attacker, out var space, out _))
            return space.Combat?.Scene?.FindPerson(attacker.id)?.Opponent?.Person == victim;
        return !worlds.IsAway(attacker) && !worlds.IsAway(victim) && attacker.has_attack_target && attacker.attack_target == victim;
    }

    /// <summary>先给袭击未参战平民的行为留下有时限的证据。再按本人的承诺判责。</summary>
    internal static void Record(ActorExtend source, ActorExtend target)
    {
        var attacker = source.Base;
        var victim = target.Base;
        if (attacker?.data == null || victim?.data == null || !Directed(attacker, victim)) return;
        bool helpless = victim.is_unconscious || CombatControl.Incapacitated(victim);
        bool opposed = Directed(victim, attacker);
        bool innocent = !opposed && victim.isSapient() && !victim.isWarrior() && !victim.hasWeapon() &&
            !victim.has_attack_target && !ModClass.I.SubWorldManager.IsAway(victim);
        double now = WorldCalendar.Today;
        if (innocent && victim.kingdom is { } country)
        {
            attacker.data.set("cw.harmed.realm", country.id);
            attacker.data.set("cw.harmed.through", (long)now + 30);
        }
        if (!source.HasCultisys<Knight>()) return;
        ref var oath = ref source.GetCultisys<Knight>().oath;
        if (oath.Broken || oath.Promise == Duty.None) return;
        victim.data.get("cw.harmed.realm", out long realm, 0);
        victim.data.get("cw.harmed.through", out long through, -1);
        bool liable = realm == oath.Realm && through >= now;
        Duty violated = Duty.None;
        if (victim.kingdom?.id == oath.Realm && attacker.kingdom?.id != oath.Realm &&
            attacker.kingdom?.isEnemy(victim.kingdom) == true) violated |= Duty.Loyalty;
        if (helpless) violated |= Duty.Honor;
        if (!liable && innocent) violated |= Duty.Justice;
        if ((oath.Promise & violated) != 0)
        {
            oath.Breach = oath.Promise & violated;
            oath.Broken = true;
            oath.Resolve = 0;
            return;
        }
        if (oath.Judged == victim.id) return;
        Duty confirmed = liable ? Duty.Justice : Duty.None;
        if (opposed && !helpless && target.GetPowerLevel() >= source.GetPowerLevel()) confirmed |= Duty.Honor;
        if ((oath.Promise & confirmed) == 0) return;
        oath.Witness(confirmed);
        oath.Judged = victim.id;
        if (liable) victim.data.set("cw.harmed.through", -1L);
    }

    internal readonly float Strength => Broken ? .85f : 1 + Resolve * .015f;
}

/// <summary>核心取自真实见效的模型和反复奏效的兵器招式。替换模型后仍沿用同族研究。</summary>
internal static class PersonalCore
{
    internal static void Observe(ActorExtend actor, Entity skill, long effective)
    {
        ref var mage = ref actor.GetCultisys<Magic>();
        if (mage.level < 5 || effective < 3 || effective <= mage.mastery) return;
        var profile = MagicSpellProfile.ResolveReadOnly(skill);
        if (profile?.FamilySignature == null) return;
        mage.core = profile.FamilySignature;
        mage.mastery = effective;
    }

    internal static bool Applies(Magic mage, MagicSpellProfile profile) => mage.level >= 5 &&
        !string.IsNullOrEmpty(mage.core) && profile?.FamilySignature == mage.core;

    internal static float Tempo(Knight knight, Libraries.KnightTechniqueAsset technique) =>
        knight.level >= 5 && Experience.Familiar(knight, technique) ?
            1f - .14f * knight.oath.Strength : 1;
}
