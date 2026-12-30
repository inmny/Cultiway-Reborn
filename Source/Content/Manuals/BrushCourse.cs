using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>本人已练过的笔势和最近一幅写生。实物、供养与归属另随场地保存。</summary>
public sealed class BrushStudy
{
    /// <summary>所习法门。</summary>
    public string Method;
    /// <summary>实际练习日数和吸纳量。</summary>
    public double Days, Received;
    /// <summary>已用笔势只增不退，不能拿回同一笔再写。</summary>
    public int Used, Subjects, Sketch, Changes;
    /// <summary>最后一次接印或落笔的原件。</summary>
    public long LastWork;
    /// <summary>满九日未用掉的笔势。</summary>
    internal int Ready => Math.Max(0, (int)(Days / 9) - Used);
    /// <summary>入册时独立保留原有笔势。</summary>
    internal BrushStudy Copy() => (BrushStudy)MemberwiseClone();
}

/// <summary>法门声明实物承载、材料与作用。进阶仍使用原仙路的资格和费用。</summary>
[Flags]
internal enum BrushPower { Shelter = 1, Passage = 2, Interior = 4 }

/// <summary>共用行功、留物与收笔时机。</summary>
internal sealed class BrushCourse(string key, PracticeLine line, Func<ActorTrait> trait,
    Func<BuildingAsset> anchor, MaterialStructure medium, BrushPower power)
    : PracticeCourse(key, line, PracticeEvent.Reflect, trait)
{
    /// <summary>原件的建筑载体。</summary>
    internal readonly Func<BuildingAsset> Anchor = anchor;
    /// <summary>实物需要的材料结构。</summary>
    internal readonly MaterialStructure Medium = medium;
    /// <summary>封笔后能发挥的作用。</summary>
    internal readonly BrushPower Power = power;
    internal override bool Independent => true;
    internal override bool Proven(in CultivationPracticeState state) =>
        state.brush is { Days: >= 9, Subjects: > 0 } study && study.Method==Key;
    /// <summary>未练笔时不创建额外记录。</summary>
    internal static BrushStudy Read(ActorExtend owner) =>
        owner.TryGetComponent(out CultivationPracticeState history) ? history.brush : null;

    /// <summary>九日一笔。书由轻入重再收锋，写生先审势再落色，整笔都按九日均值。</summary>
    internal static float Flow(double first, double days, bool observe) =>
        Cycle(first, days, observe ? -.45 : .35);

    /// <summary>从上次收笔处接续。</summary>
    internal override float Window(ActorExtend owner, string method, float days)
    {
        var record = Read(owner);
        if(record?.Method!=method && owner.TryGetComponent(out CultivationPracticeState state) && state.OtherBrushes!=null)
            state.OtherBrushes.TryGetValue(method,out record);
        return Flow(record?.Method == method ? record.Days : 0, days, (Power & BrushPower.Interior) != 0);
    }

    /// <summary>有实际收获才写入笔记，整笔完成时按现场取景。</summary>
    internal override void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        if (!(days > 0) || !(gain > 0) || !OpportunityWorld.Station(owner.Base, out var land, out int tile)) return;
        ref var state=ref owner.GetOrAddComponent<CultivationPracticeState>();
        ref var note = ref state.brush;
        if (note?.Method != method.id)
        {
            if(note!=null)(state.OtherBrushes??=new())[note.Method]=note;
            note=state.OtherBrushes!=null && state.OtherBrushes.TryGetValue(method.id,out var old)?old:new BrushStudy { Method = method.id };
            state.OtherBrushes?.Remove(method.id);
        }
        int before = note.Ready;
        bool first = note.Days == 0;
        note.Days += days;
        note.Received += gain;
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
        if (!first && before == note.Ready) return;
        int picture = land.Sketch(tile, out int subjects);
        if (!first && note.Sketch != picture) note.Changes++;
        note.Sketch = picture;
        note.Subjects |= subjects;
        ResultArt.Show((Power & BrushPower.Interior) != 0 ? PracticeArt.View : PracticeArt.Script, owner.Base);
        // 只有明确愿意耗材的人在收功时自行落笔。一次回执最多推进一段。
        if (note.Ready > 0 && owner.GetCultisys<Xian>().CurrLevel >= 2 &&
            owner.Base.hasTrait(ActorTraits.Publisher.id) && owner.GetMainCultibook()!=null && CultivateMethods.Active(owner) == method)
            OpportunityWorld.Current.Inscribe(owner, true, true);
    }
}
