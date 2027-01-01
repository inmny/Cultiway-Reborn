using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.ContactWords;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.ExternalPotions;

/// <summary>选招、瞄准与实际施放共同使用的对象条件。</summary>
internal enum PotionAim { Enemy, Adult, Animal, Tame, Patient, Urgent, Rescue, Crop }

/// <summary>只存使用条件和已经编译的术式，不持有人物、身份资料或地图。</summary>
internal sealed class PotionArt(int code, string Key, BoundSpell Spell, PotionAim Aim, float Range,
    PotionEffects.Area Area, bool Spatial, string Absent, Func<Actor, Actor, bool> Requires,
    Func<Actor, string> Check)
{
    /// <summary>实物、授予和冷却共用原件编号，路径和阶位仅在登记时拆分。</summary>
    internal readonly int Code = code;
    /// <summary>本术来自哪条途径，吞噬者可以身兼多途径。</summary>
    internal readonly Pathway Origin = (Pathway)(code / 10);
    /// <summary>施放所需的序列。</summary>
    internal readonly int Rank = code % 10;

    /// <summary>居民沿用原阶位冷却，吞噬者分途径独立冷却。</summary>
    internal int Slot(Drinker owner) => owner.Wild ? Code : Rank;

    /// <summary>原版快捷栏和存档使用的名称。</summary>
    internal readonly string Key = Key;
    /// <summary>实际执行的配方。</summary>
    internal readonly BoundSpell Spell = Spell;
    /// <summary>受术者筛选规则。</summary>
    internal readonly PotionAim Aim = Aim;
    /// <summary>确认接触的最远距离。</summary>
    internal readonly float Range = Range;
    /// <summary>作用面与人数上限。</summary>
    internal readonly PotionEffects.Area Area = Area;
    /// <summary>是否能完整使用场内身体。</summary>
    internal readonly bool Spatial = Spatial;
    /// <summary>目标不能已有的状态。</summary>
    internal readonly string Absent = Absent;
    /// <summary>接触双方的额外要求。</summary>
    internal readonly Func<Actor, Actor, bool> Requires = Requires;
    /// <summary>需要安全施展的工作与救助。</summary>
    internal bool Friendly => Aim is PotionAim.Patient or PotionAim.Urgent or PotionAim.Rescue or PotionAim.Crop;
    /// <summary>取得本人当前受阻原因。</summary>
    /// <param name="actor">准备出手者。</param>
    internal string Blocked(Actor actor) => Check?.Invoke(actor);
}

/// <summary>特性只授予对应的原术。领悟、支付和消化继续由实际持有者负责。</summary>
internal static partial class PotionArts
{
    /// <summary>按原有快捷栏编号取术式。</summary>
    private static readonly Dictionary<string, PotionArt> arts = new(StringComparer.Ordinal);

    /// <summary>同一批术式按原件编号反查。登记完毕后只读。</summary>
    private static readonly PotionArt[] byCode = new PotionArt[Enum.GetValues(typeof(Pathway)).Length * 10];

    /// <summary>从已经核验的物品或已学特性取术式，避免逐人拼写快捷栏名称。</summary>
    internal static PotionArt FromCode(int code) => byCode[code];

    /// <summary>无效的旧指令不获得候选。</summary>
    /// <param name="key">途径与序列组成的原编号。</param>
    internal static PotionArt Find(string key) => key != null && arts.TryGetValue(key, out var art) ? art : null;

    /// <summary>同一批联系人只起一笔主体，次目标保留自己的接触碎光。</summary>
    private static void Add(string key, string material, ContactInk ink, SpellAffix[] words, SpellAffix perfected,
        PotionAim aim = PotionAim.Enemy, float reach = 6, PotionEffects.Area area = default, bool local = false,
        string absent = null, Func<Actor, Actor, bool> requires = null, Func<Actor, string> check = null)
    {
        int rank = key[key.Length - 1] - '0';
        if ((uint)rank > 9 || !Enum.TryParse(key.Substring(0, key.Length - 1), out Pathway origin) ||
            !Enum.IsDefined(typeof(Pathway), origin) || key != origin.ToString() + rank)
            throw new InvalidOperationException(key);
        int code = PotionLedger.Key(origin, rank);
        var contact = aim == PotionAim.Crop ? K.ObjectContact : K.Actor;
        var basis = ExternalSpellFollow.FromResults(contact, SkillCastResources.Spirituality?.id);
        basis.Material = material;
        var results = words.SelectMany(w => w.AddEffects).Aggregate(K.None, (mask, rule) => mask | rule.Emits);
        if (results == K.None) throw new InvalidOperationException(key);
        basis.Effects = ink.Responses(results, area.Radius);
        var spell = new BoundSpell("v4.potion." + key.ToLowerInvariant(), basis, words, [perfected]);
        SpellV4Catalog.Bind(spell);
        var art = new PotionArt(code, key, spell, aim, reach, area, local, absent, requires, check);
        arts.Add(key, art);
        byCode[code] = art;
    }

    /// <summary>同一击先算投入和增幅，再按本场真实扣血接出其他词条。</summary>
    private static SpellAffix Strike(ElementComposition element, int times = 1, int extra = 0,
        Func<SpellTouch, int> bonus = null) => Word("击伤", K.Actor, K.Damage | K.Blocked,
        t => t.Hurt(t.Amount * times + extra + (bonus?.Invoke(t) ?? 0), element));

    /// <summary>原版状态与本场状态使用相同的触发时点。</summary>
    private static SpellAffix Mark(string status, float seconds, K on = K.Actor, bool self = false) =>
        Word(self ? "self." + status : "target." + status, on, K.StatusApplied, t => t.Mark(status, seconds, self),
            self ? SpellRepeat.OncePerCast : SpellRepeat.OncePerTarget);

    /// <summary>一击得手才借势，不能用群体命中人数重复叠加。</summary>
    private static SpellAffix Gain(string status, float seconds, K on = K.Damage) => Mark(status, seconds, on, true);

    /// <summary>汲取先有实伤才恢复本人。</summary>
    private static SpellAffix Leech(int divisor) => Word("leech", K.Damage, K.Healed,
        t => t.Mend(Math.Max(1, t.Amount / divisor), true), SpellRepeat.OncePerCast);

    /// <summary>按受术者的真实状态决定能否再续护持。</summary>
    private static SpellAffix Heal(int scale) => Word("回生", K.Actor, K.Healed,
        t => t.Mend(t.First ? t.Amount * scale : t.Amount * 3 / 2));

    /// <summary>受力沿本次实际来向。</summary>
    private static SpellAffix Repel(float force, float lift = .6f, bool primary = false) =>
        Word("震退", K.Damage, K.None, t => { if (!primary || t.First) t.Push(force, lift); });

    /// <summary>一批出手只申请一次随从。</summary>
    private static SpellAffix Guard(string species, K on = K.Actor) => Word("招引", on, K.Arrived, t =>
    {
        if (t.Receiver.Alive && PotionEffects.Guard(t.Owner, t.Other, species))
        {
            t.Report(K.Arrived, 1, true);
        }
    }, SpellRepeat.OncePerCast);

    /// <summary>隐藏期限跟随本人时钟。</summary>
    private static SpellAffix Hide(int seconds) => Word("conceal", K.Damage, K.StatusApplied, t =>
    {
        if (PotionWorld.Get(t.Owner) is not { } p) return;
        p.HiddenUntil = t.Cast.Now + seconds;
        t.Report(K.StatusApplied, seconds, true);
    }, SpellRepeat.OncePerCast);

    /// <summary>护卫未离场时不能重新召唤。</summary>
    private static string NeedsGuard(Actor a) => PotionWorld.Book.Guards.ContainsKey(a.id) ? "HasGuard" : null;

    /// <summary>挑起敌对，目标没有变化时不虚报一次。</summary>
    private static void Provoke(SpellTouch t, Actor foe, float duration)
    {
        bool change = t.Other.attack_target != foe;
        t.Other.setAttackTarget(foe);
        if (change && t.Other.attack_target == foe) t.Report(K.StatusApplied);
        t.Mark("angry", duration);
    }

    /// <summary>从原有供给中取一份，无法恢复时保持原物。</summary>
    private static void Feast(SpellTouch t)
    {
        foreach (var food in new[] { "meat", "wheat", "berries" })
        {
            if (t.Owner.inventory.getResource(food) <= 0) continue;
            int before = t.Owner.getHealth();
            t.Mend(t.Amount * 2, true);
            if (t.Owner.getHealth() > before) t.Owner.takeFromInventory(food, 1);
            return;
        }
        t.Hurt(t.Amount, ElementComposition.Static.Neg);
    }

    /// <summary>猎魔只识实际持有的特性与血族，不按借来的面具判断。</summary>
    private static int Hunt(SpellTouch t)
    {
        var prey = PotionWorld.Get(t.Other);
        return prey != null && (prey.HasKey((int)Pathway.Beast * 10 + 5) || prey.HasKey((int)Pathway.Life * 10 + 4))
            || t.Other.asset == Actors.Bloodsucker || t.Other.asset == Actors.Bloodthirsty ? t.Amount * 2 : 0;
    }
}
