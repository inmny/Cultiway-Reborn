using Cultiway.Content.Extensions;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using strings;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>从刀锋两侧分别退开。原地重合者按阵位分向，隔墙仍由场地阻挡。</summary>
    private static readonly EffectRule SplitBank = new(K.Actor, effect =>
    {
        Vector2 side = effect.Part.Frame.Side;
        float distance = Vector2.Dot(effect.Result.Point-effect.Part.Step.Origin,side);
        if (distance < 0 || distance == 0 && (effect.Part.Step.Index & 1) != 0) side = -side;
        SpellOperations.Slide(effect,new((WorldSpellCast)effect.World,effect.Result.Target),
            side,2.13f*effect.Part.Frame.DetailScale,.39f,.12f,.62f);
    }, SpellRepeat.OncePerTarget, emits:K.Arrived);

    /// <summary>一座阵只抽一次。不从无灵力者身上虚报得手，替身只扣场内余量。</summary>
    private static readonly EffectRule Drain = new(K.Actor,effect =>
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive) return;
        float actual=0;
        bool Spend()
        {
            if (target.Person != null) actual=CombatResourceEffects.DrainWakan(target.Person,7);
            else
            {
                actual=Mathf.Clamp(target.Body.Resource,0,7);
                target.Body.Resource-=actual;
            }
            return actual>0;
        }
        if (cast.ConfirmEffect(effect.Part,Spend)) effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,actual));
    },SpellRepeat.OncePerFormationTarget,emits:K.ResourceDrained);

    /// <summary>以触及目标那一刻的当地时辰为准。日间只受星火本身，夜间再受引力。</summary>
    internal static bool IsNight(double now) => WorldCalendar.Hour(now) is >= 9 or < 3;
    private static readonly EffectRule AtNight = new(K.Actor,effect =>
    {
        var cast=(WorldSpellCast)effect.World;
        if (!IsNight(cast.Now)) return;
        Vector2 delta=effect.Part.Step.Origin-effect.Result.Point;
        SpellOperations.Slide(effect,new(cast,effect.Result.Target),delta.normalized,
            Mathf.Min(1.72f,delta.magnitude),.3f,.1f,.36f,pull:true);
    },SpellRepeat.OncePerTarget,emits:K.Pulled);

    /// <summary>借锋必须真正得到增益。若有已经醒灵的剑器，只温养其中一柄。</summary>
    private static void Temper(SpellEffectContext effect)
    {
        if (!SpellOperations.Affect(effect,"might",ThunderMightCast.Duration,
            actor=>ThunderMightCast.GiveMight(actor,actor,.32f))) return;
        var actor=((WorldSpellCast)effect.World).PresentAuthor;
        if (actor == null || !actor.TryGetExtend(out var owner) || !owner.HasComponent<ArtifactLoadoutState>()) return;
        foreach (var item in owner.GetOperatingArtifacts())
        {
            if (!item.TryGetComponent(out ItemShape shape) || shape.Type != ItemShapes.Sword ||
                !item.TryGetComponent(out ArtifactSpiritState spirit) || !spirit.awakened) continue;
            ArtifactSpiritService.AddExperience(item,.75f,.025f);
            break;
        }
    }

    private static void Brace(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"guard",3.6f,actor=>CombatStatusEffects.ApplyStrongestStats(
            actor,StatusEffects.GuardBlessing,3.6f,16,actor,
            new BaseStats { [S.armor]=16,[S.size]=.32f,[S.multiplier_damage]=.17f }));

    private static void Purge(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"daze",0,actor=>CombatStatusEffects.CleanseResult(actor,2));

    private static void Rally(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"might",ThunderMightCast.Duration,
            actor=>ThunderMightCast.GiveMight(((WorldSpellCast)effect.World).PresentAuthor,actor,.4f));

    private static void Fortify(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"guard",3,actor=>BarkShelterCast.ApplyGuard(
            ((WorldSpellCast)effect.World).PresentAuthor,actor,22));
}
