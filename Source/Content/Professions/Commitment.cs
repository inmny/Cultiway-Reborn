using System;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>誓言只认定能核实的行为。战败、易主、强制移动和丧失行动能力都不会直接构成背誓。</summary>
public struct Commitment
{
    [Flags] public enum Duty { None = 0, Loyalty = 1, Protect = 2, Courage = 4, Avenge = 8, Conquer = 16 }
    public Duty Promise;
    public long Realm, Adversary;
    public int Resolve, Reparation;
    public bool Broken;

    /// <summary>从服役对象、受击和个人打法形成承诺。破誓后至少再完成六次训练。</summary>
    internal void Train(ActorExtend owner, in Knight knight)
    {
        if (knight.level < 4 || owner.Base.kingdom is not { } nation) return;
        if (Broken && ++Reparation < 6 || !Broken && Promise != Duty.None) return;
        Realm = nation.id;
        Promise = Duty.Loyalty | (knight.breath.Guard >= .4f ? Duty.Protect : Duty.Courage);
        if (Adversary > 0) Promise |= Duty.Avenge;
        if (knight.breath.Tempo >= .65f) Promise |= Duty.Conquer;
        Broken = false;
        Resolve = Reparation = 0;
    }

    internal void Witness(Duty deed)
    {
        if (!Broken && (Promise & deed) != 0) Resolve = Math.Min(12, Resolve + 1);
    }

    internal void Strike(Actor source, Actor victim)
    {
        if (Broken || Promise == Duty.None || source.hasTrait("madness") ||
            source.is_unconscious || CombatControl.Incapacitated(source) ||
            source.attack_target != victim || !source.has_attack_target) return;
        if (victim.kingdom?.id == Realm && source.kingdom?.id != Realm &&
            source.kingdom?.isEnemy(victim.kingdom) == true)
        {
            Broken = true;
            Resolve = 0;
        }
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
