using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using NeoModLoader.General;

namespace Cultiway.Content.Artifacts;

/// <summary>起手的供能和时机。后招另从实际作用取触点。</summary>
public enum ArtifactRelease { Command, Reserve, Stored, Circle, Hurt, Strike, Kill, Cast }

/// <summary>炼器时冻结的一项选择。保留模板或完整术式的稳定编号，运行状态留在原件。</summary>
public sealed class ArtifactPattern
{
    /// <summary>空值表示直接从器身释放整术。</summary>
    public string Template;
    /// <summary>未刻神通的旧成品只含模板和确定参数。新铭文单独校验格式。</summary>
    public int Version = 1;
    /// <summary>基础术或世界登记的不可变成品编号。</summary>
    public string Spell;
    /// <summary>指定法术的出手时机与供能方式。</summary>
    public ArtifactRelease Release;
    /// <summary>选择哪一类真实回执接续。</summary>
    public SpellEventKind On;
    /// <summary>完整后招，按实际排入的次数付费。</summary>
    public string Follow;
    /// <summary>是否让防御接触剩余的力量进入原件储备。</summary>
    public bool Capture;

    /// <summary>编辑草稿、蓝图与物件不共享可改动的资料。</summary>
    public ArtifactPattern Copy() => (ArtifactPattern)MemberwiseClone();

    internal bool Reactive => IsReaction(Release);
    private static bool IsReaction(ArtifactRelease release) => release is ArtifactRelease.Hurt or ArtifactRelease.Strike or ArtifactRelease.Kill or ArtifactRelease.Cast;

    internal static bool Accepts(SpellPort port, ArtifactRelease mode) => IsReaction(mode)
        ? StoredSpell.Accepts(port) && (mode is not (ArtifactRelease.Kill or ArtifactRelease.Cast) ||
            port.Recipe.SelfTarget || port.Recipe.WornProtection)
        : port.ArtifactOutlet;

    /// <summary>整份组合都要满足本地施放条件。</summary>
    internal bool InScene() => (Spell == null || SpellPort.InScene(Port(Spell).Recipe)) &&
        (Follow == null || SpellPort.InScene(Port(Follow).Recipe));

    internal string Describe()
    {
        var parts = new List<string>();
        if (Spell != null) parts.Add(LM.Get("Cultiway.Weave." + Release) + " " + (SkillReading.Spell(Spell)?.Name ?? Spell));
        if (Capture) parts.Add(LM.Get("Cultiway.Weave.Capture"));
        if (Follow != null) parts.Add(LM.Get("Cultiway.Weave." + On) + " " + (SkillReading.Spell(Follow)?.Name ?? Follow));
        return string.Join(" · ", parts);
    }

    /// <summary>先在游戏线程解析目录。除世界成品外，百宝阁可以直接使用已登记的基础术。</summary>
    internal static SpellPort Port(string id)
    {
        if (string.IsNullOrEmpty(id) || !SpellV4Catalog.TryGet(id, out var definition))
            throw new ArgumentException(LM.Get("Cultiway.Weave.Missing") + id);
        return SpellPort.For(definition);
    }

    /// <summary>以只读的供能快照求互异配位。多属性物件可以给只会一行的物件让位。可在工作线程计算。</summary>
    internal static int[] Match(int[] offers, int count)
    {
        if (offers.Length < count || count is <= 0 or > 31) return null;
        var owners = new int[offers.Length];
        var visits = new int[offers.Length];
        var selected = new int[count];
        for (int slot = 0; slot < count; slot++)
            if (!Place(slot, slot + 1)) return null;
        return selected;

        bool Place(int slot, int round)
        {
            for (int i = 0; i < offers.Length; i++)
            {
                if ((offers[i] & (1 << slot)) == 0 || visits[i] == round) continue;
                visits[i] = round;
                if (owners[i] > 0 && !Place(owners[i] - 1, round)) continue;
                selected[slot] = i;
                owners[i] = slot + 1;
                return true;
            }
            return false;
        }
    }

    /// <summary>从一次炼制所用的特性生成参数。注册过的能力全部共用此入口。</summary>
    internal ArtifactAbilityInstance Build(ArtifactAbilityAsset asset, ArtifactAbilityComposeContext context, int index,
        out float extra, bool derived = false)
    {
        if (Version != 1 || !Enum.IsDefined(typeof(ArtifactRelease), Release) || (Template == null) == (Spell == null) ||
            Template != null && Release != ArtifactRelease.Command || Reactive && (Capture || Follow != null))
            throw new ArgumentException(LM.Get("Cultiway.Weave.Invalid"));
        extra = Capture ? .35f : 0f;
        var value = asset.ComposeInstance(context);
        if (Spell != null)
        {
            var port = Port(Spell);
            if (!Accepts(port, Release))
                throw new ArgumentException(LM.Get("Cultiway.Weave.Invalid") + Spell);
            if (Capture && !port.Recipe.Reflects && port.Recipe.Contact.Barrier <= 0 && port.Recipe.ConstructedBarrier <= 0)
                throw new ArgumentException(LM.Get("Cultiway.Weave.MirrorOnly"));
            value.instance_id = asset.id + "." + index;
            extra += port.Spell.Cost * .025f;
        }
        if (Template != null && Capture) throw new ArgumentException(LM.Get("Cultiway.Weave.MirrorOnly"));
        if (Follow != null)
        {
            var next = Port(Follow);
            if (asset.active_use == null || On is not (SpellEventKind.Damage or SpellEventKind.StatusApplied or
                    SpellEventKind.Intercepted or SpellEventKind.Blocked or SpellEventKind.Healed or SpellEventKind.StatusCleared) ||
                !next.ArtifactOutlet || SpellV4Catalog.ResultFollow(Follow, On) == null ||
                Spell != null && (Port(Spell).Results & On) == 0)
                throw new ArgumentException(LM.Get("Cultiway.Weave.Invalid") + Follow);
            extra += .35f + next.Spell.Cost * .025f;
        }
        else if (On != SpellEventKind.None) throw new ArgumentException(LM.Get("Cultiway.Weave.Invalid"));
        // 自动推演只需原有模板编号，和旧物件共用同一省略表示。
        if (!derived) value.pattern = Copy();
        return value;
    }

    /// <summary>只有确有完整来源的所学术式才能随材料入炉。人工设计另走百宝阁。</summary>
    internal static void RequireKnown(ActorExtend artisan, ArtifactPattern[] choices)
    {
        if (artisan == null) throw new ArgumentException(LM.Get("Cultiway.Weave.Unlearned"));
        var known = LearnedSpellV4Abilities.ReadRecipes(artisan);
        foreach (var choice in choices)
            if (choice.Spell != null && !known.Contains(choice.Spell) ||
                choice.Follow != null && !known.Contains(choice.Follow))
                throw new ArgumentException(LM.Get("Cultiway.Weave.Unlearned"));
    }
}
