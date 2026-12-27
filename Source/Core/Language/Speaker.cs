namespace Cultiway.Core.Language;

/// <summary>一段发言只读取发言时的身份。性格只影响措辞，不添加见闻或推断动机。</summary>
internal readonly struct Speaker(Referent who, string manner, string role)
{
    internal readonly Referent Who = who;
    internal readonly string Manner = manner;
    internal readonly string Role = role;

    /// <summary>按表达目的取词。没有专门语气时回到普通说法，姓名和题名不参与选句。</summary>
    internal Phrase Say(string key, params object[] args)
    {
        string stem = "Cultiway.Voice." + key;
        string variant = stem + "." + Manner;
        return Phrase.Term(!string.IsNullOrEmpty(Manner) && Words.Term(variant).Length > 0 ? variant : stem, args);
    }

    /// <summary>一句话可以依据多种领域资料，保留说话人和资料出处。</summary>
    internal void Tell(ContentPlan plan, Meaning kind, string source, string key, int priority, params object[] args) =>
        plan.Add(new Evidence(Who, kind, source), Say(key, args), priority);
}

/// <summary>记录参与者，按当前语言渲染每轮问答。对话本身不改变关系和学习结果。</summary>
internal sealed class Exchange
{
    private readonly ContentPlan turns = new();
    internal void Speak(Speaker who, string source, Phrase sentence, Meaning kind=Meaning.Relation)
    {
        var voice = sentence.Write(WritingStyle.Plain, false);
        if (string.IsNullOrWhiteSpace(voice)) return;
        turns.Add(new Evidence(who.Who, kind, source),
            Phrase.Term("Cultiway.Voice.Line", who.Who.Name, voice), 100, turns.Count);
    }

    internal LanguageResult Read() => turns.Write(WritingStyle.Plain);
}
