using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>世界保存的四代自创术，只记录已经选定的部件。</summary>
internal sealed class SpellV4Design
{
    /// <summary>决定词条参数和接续解释的版本。</summary>
    public int Rules = 1;
    /// <summary>主术始终引用基础术。</summary>
    public string Basis;
    /// <summary>按稳定顺序记录互不冲突的词条。</summary>
    public string[] Affixes = [];
    /// <summary>第二版成品存下的具体阵位和出手时点。</summary>
    public SpellArrangement Arrangement;
    /// <summary>第三版成品用来生成阵位的节拍和布局。</summary>
    public SpellV4Cadence? Cadence;
    /// <summary>可选的基础后招。</summary>
    public string Follow;
    /// <summary>前一招必须实际产生的结果。</summary>
    public SpellEventKind On;

    /// <summary>相同玩法结构共享编号，人物、名字及来源另存。</summary>
    internal string Identity()
    {
        using var hash = SHA256.Create();
        string structure = FormattableString.Invariant($"{Rules}|{Basis}|{string.Join(",", Affixes)}|{Follow}|{(int)On}");
        if (Arrangement is { } arrangement)
        {
            structure += FormattableString.Invariant($"|{(int)arrangement.Mode}|{arrangement.Preparation}|{arrangement.Independent}");
            foreach (var slot in arrangement.Slots)
                structure += FormattableString.Invariant($"|{slot.Forward},{slot.Side},{slot.Turn},{slot.Delay},{slot.Power}");
        }
        if (Cadence is { } cadence)
            structure += FormattableString.Invariant(
                $"|{(int)cadence.Layout}|{cadence.Interval}|{cadence.Duration}|{cadence.Extent}|{cadence.Together}");
        return "v4.created." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(structure)))
            .Replace("-", "").ToLowerInvariant();
    }

    /// <summary>读档和登记共用的边界检查，避免坏资料进入结构编号。</summary>
    internal void Validate()
    {
        bool composed = Arrangement != null || Cadence.HasValue;
        if (Rules is not (1 or 2 or 3) || Rules != 2 && Arrangement != null ||
            Rules != 3 && Cadence.HasValue || Arrangement is { Slots: null } ||
            !IsToken(Basis) || Affixes == null || Affixes.Length + (composed ? 1 : 0) > 2 ||
            Affixes.Any(id => !IsToken(id)) || !Affixes.SequenceEqual(Affixes.Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)) ||
            (Follow == null ? On != SpellEventKind.None || Affixes.Length == 0 && !composed : !IsToken(Follow)))
            throw new InvalidDataException("四代自创术的基础术、词条或接续资料无效");
    }

    /// <summary>固定编号只包含可安全用于结构比较的字符。</summary>
    private static bool IsToken(string id) => !string.IsNullOrEmpty(id) && id.Length <= 128 &&
        id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.');
}

/// <summary>已校验成品，供正式登记和施放共用。</summary>
internal sealed class CompiledSpellV4(SpellV4Design design, BasicSpellDefinition definition, SpellRecipe recipe)
{
    /// <summary>世界保存的部件。</summary>
    internal SpellV4Design Design { get; } = design;
    /// <summary>正式受理、结算代价和瞄准资料。</summary>
    internal BasicSpellDefinition Definition { get; } = definition;
    /// <summary>交给四代执行器的已装配规则。</summary>
    internal SpellRecipe Recipe { get; } = recipe;
}

/// <summary>同一术式可由多人独立创出，各自保存来源。</summary>
internal struct SpellV4Author : IComponent
{
    /// <summary>实际创作者的世界人物编号。</summary>
    public long ActorId;
    /// <summary>这次创法使用的原术编号。</summary>
    public string Source;
}
