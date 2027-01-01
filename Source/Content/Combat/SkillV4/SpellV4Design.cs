using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Cultiway.Content.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.KnightCombat;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using Newtonsoft.Json;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>世界保存的四代自创术，只记录已经选定的部件。</summary>
internal sealed class SpellV4Design
{
    /// <summary>决定词条参数和接续解释的版本。</summary>
    public int Rules = 1;
    /// <summary>主术引用基础术，或在骑士资料版本中引用战技。</summary>
    public string Basis;
    /// <summary>骑士实际练习的武器组，决定要装配的动作。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string WeaponGroup;
    /// <summary>后招从真实触点发向来袭方向。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool DirectionalFollow;
    /// <summary>按实际结果与成品形体自动选择交接方式。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool AutoFollow;
    /// <summary>按稳定顺序记录互不冲突的词条。</summary>
    public string[] Affixes = [];
    /// <summary>第二版成品存下的具体阵位和出手时点。</summary>
    public SpellArrangement Arrangement;
    /// <summary>第三版成品用来生成阵位的节拍和布局。</summary>
    public SpellV4Cadence? Cadence;
    /// <summary>可选的基础术或已学成品。</summary>
    public string Follow;
    /// <summary>前一招必须实际产生的结果。</summary>
    public SpellEventKind On;

    /// <summary>由整个阵列共享的变阵和分波参数。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public SpellSwarm Swarm;

    /// <summary>主术后依次加入阵列的基础术，按顺序循环。未混编时沿用原编号。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string[] Companions;
    /// <summary>主术与各成员每轮分别占用的组数，省略时轮流各出一组。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int[] Weights;
    /// <summary>只给指定成员的词条，空字符串表示沿用共用设置。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string[] MemberTraits;

    /// <summary>可同时存在的后续阶段，各自引用一份登记好的成品。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public SpellStage[] Stages;

    /// <summary>实伤接续的进阶。缺省保持旧成品的编号和触发规则。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public SpellDamageFrequency DamageFrequency;
    /// <summary>只在实际施加状态后接寄印时保存。缺省不改变既有编号。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public ImprintTiming Imprint;

    /// <summary>编辑时按值修改节拍，整份替换阵形，词条数组与原成品隔离。</summary>
    internal SpellV4Design CopyForEdit()
    {
        var copy = (SpellV4Design)MemberwiseClone();
        copy.Swarm = Swarm?.Copy();
        copy.Companions = Companions?.ToArray();
        copy.Weights = Weights?.ToArray();
        copy.MemberTraits = MemberTraits?.ToArray();
        copy.Stages = Stages?.Select(stage => stage.Copy()).ToArray();
        copy.Affixes = Affixes.ToArray();
        return copy;
    }

    /// <summary>只换一处运劲或打法。沿用原有词条额度，显化和出手依托不可拆掉。
    /// 草稿须由原有编译和学习入口核定，不能在这里授术。</summary>
    internal SpellV4Design ChangeTerm(string word)
    {
        if (Rules != 3 || Affixes.Contains(word) ||
            !SpellV4Catalog.IsExertion(word) && !SpellV4Catalog.IsStroke(word)) return null;
        // 已有固定节拍时只剩一处。起手与弹道并列的特殊编排不得拆成普通改作。
        if (Cadence.HasValue && Affixes.Length > 1) return null;
        string retained = null;
        int priority = 0;
        foreach (string term in Affixes)
        {
            bool reserved = term == SpellV4Catalog.Manifest || SpellV4Catalog.IsSource(term);
            bool exertion = SpellV4Catalog.IsExertion(term);
            bool sameKind = exertion && SpellV4Catalog.IsExertion(word) &&
                (term is SpellV4Catalog.Quick or SpellV4Catalog.Wind) == (word is SpellV4Catalog.Quick or SpellV4Catalog.Wind);
            if (Cadence.HasValue || !SpellV4Catalog.FitsFlight(term, word) || sameKind)
            {
                if (reserved) return null;
                continue;
            }
            int weight = reserved ? 4 : exertion ? 1 : SpellV4Catalog.IsOpening(term) ? 3 : 2;
            if (reserved && priority == 4) return null;
            if (weight <= priority) continue;
            retained = term;
            priority = weight;
        }
        // 去掉了一对互斥的原词条才放得下新词条时，已不是只换一处。
        if (retained == null && Affixes.Length > 1) return null;
        var next = CopyForEdit();
        next.Affixes = retained == null ? [word] :
            string.CompareOrdinal(retained, word) < 0 ? [retained, word] : [word, retained];
        return next;
    }

    /// <summary>在已学的施加状态接寄印上，只推演放行条件。</summary>
    internal SpellV4Design ChangeImprint(ImprintTiming timing)
    {
        var next = (SpellV4Design)MemberwiseClone();
        next.Imprint = timing;
        return next;
    }

    internal SpellV4Design RefineDamage(int level)
    {
        if (Follow == null || On != SpellEventKind.Damage) return null;
        int second = IsKnight ? 4 : XianLevels.Yuanying;
        int third = IsKnight ? 7 : XianLevels.Huashen;
        var next = DamageFrequency switch
        {
            SpellDamageFrequency.Legacy when level >= 2 => SpellDamageFrequency.First,
            SpellDamageFrequency.First when level >= second => SpellDamageFrequency.FirstPerTarget,
            SpellDamageFrequency.FirstPerTarget when level >= third => SpellDamageFrequency.Every,
            _ => DamageFrequency,
        };
        if (next == DamageFrequency) return null;
        var refined = (SpellV4Design)MemberwiseClone();
        refined.DamageFrequency = next;
        return refined;
    }

    /// <summary>此成品由持械动作负责前半招。</summary>
    internal bool IsKnight => Rules == 4;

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
        if (Swarm is { } swarm)
        {
            structure += FormattableString.Invariant($"|swarm:{(int)swarm.From},{(int)swarm.To},{swarm.Beat},{swarm.Window},{swarm.Wave},{swarm.Spacing},{swarm.Shift},{swarm.Extent},{swarm.Distribute}");
            if (swarm.Returns != 0) structure += FormattableString.Invariant($"|return:{swarm.Returns}");
            if (swarm.Bond != SwarmBond.Independent) structure += $"|bond:{swarm.Bond}";
            foreach (var leg in swarm.Path ?? []) structure += FormattableString.Invariant($",{(int)leg}");
        }
        if (Weights != null) structure += "|weights:" + string.Join(",", Weights);
        if (MemberTraits != null) structure += "|traits:" + string.Join(",", MemberTraits);
        if (Companions != null) structure += "|members:" + string.Join(",", Companions);
        if (Stages != null)
            foreach (var branch in Stages)
                structure += FormattableString.Invariant($"|stage:{branch.Spell},{(int)branch.On},{(int)branch.Condition},{branch.Delay},{branch.Interval},{branch.Repeat},{branch.Limit},{branch.Gather}") + (branch.Member < 0 ? "" : "@" + branch.Member) +
                    (branch.Use==StageUse.Follow ? "" : "/" + (int)branch.Use);
        if (Imprint != ImprintTiming.Default) structure += $"|imprint:{(int)Imprint}";
        if (AutoFollow) structure += "|result";
        if (IsKnight) structure += $"|{WeaponGroup}|{DirectionalFollow}";
        if (DamageFrequency != SpellDamageFrequency.Legacy) structure += $"|damage:{(int)DamageFrequency}";
        return "v4.created." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(structure)))
            .Replace("-", "").ToLowerInvariant();
    }

    /// <summary>读档和登记共用的边界检查，避免坏资料进入结构编号。</summary>
    internal void Validate()
    {
        if (Imprint is < ImprintTiming.Default or > ImprintTiming.Purged ||
            Imprint != ImprintTiming.Default && (!AutoFollow || On != SpellEventKind.StatusApplied || Follow == null || IsKnight))
            throw new InvalidDataException("寄印时机需要先确认实际状态");
        if (DamageFrequency is < SpellDamageFrequency.Legacy or > SpellDamageFrequency.Every ||
            DamageFrequency != SpellDamageFrequency.Legacy && (Follow == null || On != SpellEventKind.Damage))
            throw new InvalidDataException("实伤接续等级需要实际伤害和明确的后招");
        if (AutoFollow && (Follow == null || DirectionalFollow))
            throw new InvalidDataException("按结果接续需要明确的后招");
        if (Swarm != null && (Swarm.Path == null || Arrangement != null || Cadence.HasValue))
            throw new InvalidDataException("变阵与固定编排不能同时占用同一批阵位");
        if (Companions != null && (Swarm == null || Companions.Length is 0 or > 7 ||
            Companions.Any(id => !IsToken(id) || id == Basis) || Companions.Distinct().Count() != Companions.Length))
            throw new InvalidDataException("异种编队需要不同的基础术和共同的阵位");
        if (Weights != null && (Weights.Length != Companions?.Length + 1 || Weights.Any(n => n is < 1 or > 96)) ||
            MemberTraits != null && (MemberTraits.Length != Companions?.Length + 1 || MemberTraits.Any(t =>
                t != "" && (!IsToken(t) || !SpellV4Catalog.IsMemberTrait(t)))))
            throw new InvalidDataException("成员份额和局部词条须逐组对应");
        if (Stages != null && (Stages.Length is 0 or > 6 || Stages.Any(stage => stage == null || !IsToken(stage.Spell))))
            throw new InvalidDataException("阶段需要有效的成品编号");
        bool composed = Arrangement != null || Cadence.HasValue;
        if (IsKnight)
        {
            if (Swarm != null || string.IsNullOrEmpty(Basis) || Basis.Length > 128 || !IsToken(WeaponGroup) ||
                Arrangement != null || Affixes == null || Affixes.Length > 1 ||
                Affixes.Any(id => id != SpellMaterialEffects.ConductionId) ||
                (Follow == null ? On != SpellEventKind.None || DirectionalFollow || !Cadence.HasValue && Affixes.Length == 0 && Stages == null : !IsToken(Follow)))
                throw new InvalidDataException("骑士创法缺少实际的战技、节拍或接续");
            return;
        }
        if (WeaponGroup != null || DirectionalFollow || Rules is not (1 or 2 or 3) || Rules != 2 && Arrangement != null ||
            Rules != 3 && Cadence.HasValue || Arrangement is { Slots: null } ||
            !IsToken(Basis) || Affixes == null || (Affixes.Length + (composed ? 1 : 0) > 2 &&
                !(Cadence.HasValue && Affixes.Length == 2 && Affixes.Any(SpellV4Catalog.IsOpening) &&
                  Affixes.Any(SpellV4Catalog.IsFlight))) ||
            Affixes.Any(id => !IsToken(id)) || !Affixes.SequenceEqual(Affixes.Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)) ||
            (Follow == null ? On != SpellEventKind.None || Affixes.Length == 0 && !composed && Stages == null && Swarm == null : !IsToken(Follow)))
            throw new InvalidDataException("四代自创术的基础术、词条或接续资料无效");
    }

    /// <summary>固定编号只包含可安全用于结构比较的字符。</summary>
    private static bool IsToken(string id) => !string.IsNullOrEmpty(id) && id.Length <= 128 &&
        id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.');
}

/// <summary>已校验成品，供正式登记和施放共用。</summary>
internal sealed class CompiledSpellV4(SpellV4Design design, BasicSpellDefinition definition, SpellRecipe recipe,
    KnightSpellV4 knight = null)
{
    /// <summary>世界保存的部件。</summary>
    internal SpellV4Design Design { get; } = design;
    /// <summary>正式受理、结算代价和瞄准资料。</summary>
    internal BasicSpellDefinition Definition { get; } = definition;
    /// <summary>交给四代执行器的已装配规则。</summary>
    internal SpellRecipe Recipe { get; } = recipe;
    /// <summary>骑士成品交由正式战技入口施展。</summary>
    internal KnightSpellV4 Knight { get; } = knight;
    /// <summary>结构未变的调息改作可沿用的卷内画稿。只随本世界登记留存，读回时重新推定。</summary>
    internal string FigureSource { get; set; }
    /// <summary>两种前招共用世界成品编号。</summary>
    internal string Id { get; } = definition?.Id ?? design.Identity();
}

/// <summary>同一术式可由多人独立创出，各自保存来源。</summary>
internal struct SpellV4Author : IComponent
{
    /// <summary>实际创作者的世界人物编号。</summary>
    public long ActorId;
    /// <summary>这次创法使用的原术编号。</summary>
    public string Source;
}
