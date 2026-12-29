using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>按已完成的功课留下个人记录。标志依次表示清弦、林风和寺钟。</summary>
public sealed class RhythmStudy
{
    /// <summary>记录属于哪一种运转方式。</summary>
    public string Method;
    /// <summary>已实收的行功日与所得，不含入道前、途中和休息。</summary>
    public double Days, Received;
    /// <summary>上次听到的来源和亲自应过的不同声音。</summary>
    public int Last, Heard;
    /// <summary>这门功课的一轮长度。</summary>
    public int Period;

    /// <summary>恢复期间照计实际在岗日，但原谱停在受惊的那一拍。</summary>
    public double Recovery, Retuning;
    /// <summary>余韵的可用次数，合奏意愿（默认同门、正数自愿、负数独修）。</summary>
    public int Reserve, Choice;
    /// <summary>只记累计回执，不保存搭档或场地引用。</summary>
    public int Shocks, Resumed, Helped;
    /// <summary>替人承担与受人分担的实际伤额。</summary>
    public double Borne, Relieved;
    /// <summary>扣除复拍后的实际奏曲日。</summary>
    internal double Played => Math.Max(0, Days - Retuning);

    /// <summary>在两种外应下都亲自行过应和段。</summary>
    internal bool Blended => (Heard & 6) == 6;

    /// <summary>一轮中当前所处的段落。</summary>
    [Newtonsoft.Json.JsonIgnore]
    public int Section
    {
        get
        {
            if (Period <= 0) return 0;
            if (Recovery > 0) return 3;
            double part = Played % Period / Period;
            return part < 1d / 3 ? 0 : part < 5d / 6 ? 1 : 2;
        }
    }

    /// <summary>转交人物副本时保留各自的进度。</summary>
    internal RhythmStudy Copy() => (RhythmStudy)MemberwiseClone();
}

/// <summary>有起承收三段的功课。声明入门资质、周期、外应和形体，结算仍由原修炼途径承担。</summary>
internal sealed class PracticeRhythm
{
    /// <summary>无主篇时允许试练的天性。</summary>
    private readonly Func<ActorTrait> aptitude;
    /// <summary>一轮所需的实际行功日。</summary>
    internal readonly int Period;
    /// <summary>入门篇及说明所用的本地化前缀。</summary>
    internal readonly string Key;
    /// <summary>本地可感知的地貌。</summary>
    internal readonly SiteAspect Landscape;
    /// <summary>本功课的常驻形体。</summary>
    internal readonly PracticeLine Line;

    /// <summary>合练从哪一境开始、作用距离与承担比例。</summary>
    internal readonly PracticeResponse Response;

    /// <summary>同一资料供择地、行功与入门定稿使用。</summary>
    internal PracticeRhythm(Func<ActorTrait> trait, int period, string key, SiteAspect landscape, PracticeLine line,
        PracticeResponse response)
    {
        aptitude = trait;
        Period = period;
        Key = key;
        Landscape = landscape;
        Line = line;
        Response = response;
    }

    /// <summary>有天性且尚无主修者可以直接尝试。只查已登记的入门途径。</summary>
    internal static CultivateMethodAsset First(ActorExtend owner)
    {
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base?.asset?.civ != true || !owner.HasCultisys<Xian>()) return null;
        foreach (var method in CultivateMethods.Openings)
            if (owner.Base.hasTrait(method.Rhythm.aptitude().id)) return method;
        return null;
    }

    /// <summary>附近仍在使用的寺院提供钟声，不能用废墟或异界的建筑。</summary>
    internal float Overtone(ActorExtend owner, WorldTile tile)
    {
        static bool Sounds(WorldTile at) => at.building is { } hall && hall.isUsable() && !hall.isUnderConstruction() &&
            YuanshenAnchorNetworkService.IsTemple(hall);
        if (Sounds(tile)) return 1;
        foreach (var other in tile.neighboursAll)
            if (Sounds(other)) return 1;
        return 0;
    }

    /// <summary>仅在已实际收气后记下所在地的应声。</summary>
    internal int Source(WorldTile tile) => Overtone(null, tile) > 0 ? 4 :
        CultivationField.Quality(tile, Landscape) > 0 ? 2 : 1;

    /// <summary>外应强则更易入息。筑基后能守住自己的调，不再过分依赖外声。</summary>
    internal float Rate(ActorExtend owner, float quality)
    {
        float floor = owner.HasCultisys<Xian>() && owner.GetCultisys<Xian>().CurrLevel > 0 ? 1.05f : .72f;
        if (owner.TryGetComponent(out CultivationPracticeState state) && state.rhythm?.Blended == true)
            floor += .12f;
        return floor + (1.65f - floor) * Math.Clamp(quality, 0, 1);
    }

    /// <summary>计算一段在岗时间的收气比率。积分跨过整轮仍按相同次序，每轮均值为一。</summary>
    internal static float Pulse(double start, double length, int period)
    {
        if (!(length > 0) || period <= 0) return 0;
        // 前三分之一听声，接着半轮应和，最后六分之一收韵。
        static double Sum(double cycles)
        {
            double part = cycles - Math.Floor(cycles);
            return Math.Floor(cycles) + .6 * part + .6 * Math.Max(0, part - 1d / 3) +
                .4 * Math.Max(0, part - 5d / 6);
        }
        double phase = start % period / period;
        return (float)((Sum(phase + length / period) - Sum(phase)) * period / length);
    }

    /// <summary>恢复期间只以三成收气，余下时间再续原谱。可在数值工作线程分段核算。</summary>
    internal static float Measure(double played, double rest, double days, int period)
    {
        if (days <= 0) return 0;
        double settle = Math.Min(rest, days);
        double actual = days - settle;
        return (float)((settle * .3 + actual * Pulse(played, actual, period)) / days);
    }

    /// <summary>按本人的上次收功处继续，不依赖渲染帧和全局时钟。</summary>
    internal float Window(ActorExtend owner, string method, float days)
    {
        var study = owner.TryGetComponent(out CultivationPracticeState state) ? state.rhythm : null;
        return study?.Method == method ? Measure(study.Played, study.Recovery, days, Period) : Pulse(0, days, Period);
    }

    /// <summary>原入口确认收入之后再提交。听声尚未应弦时不记应和经历。</summary>
    internal void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        if (!(days > 0) || !(gain > 0)) return;
        ref var record = ref owner.GetOrAddComponent<CultivationPracticeState>().rhythm;
        if (record?.Method != method.id) record = new RhythmStudy { Method = method.id };
        record.Period = Period;
        double before = record.Played;
        double from = before % Period;
        record.Last = source;
        record.Days += days;
        record.Received += gain;
        if (record.Recovery > 0)
        {
            double rest = Math.Min(record.Recovery, days);
            record.Recovery -= rest;
            record.Retuning += rest;
            days -= rest;
            if (record.Recovery > .000001) Response.Assist(owner, record);
            if (record.Recovery < .000001)
            {
                record.Recovery = 0;
                record.Resumed++;
                ResultArt.Show(PracticeArt.Retune, owner.Base);
            }
        }
        if (days <= 0) return;
        int level = owner.GetCultisys<Xian>().CurrLevel;
        int complete = (int)(Math.Floor(record.Played / Period) - Math.Floor(before / Period));
        if (complete > 0 && owner.GetMainCultibook()?.GetCultivateMethod() == method)
            record.Reserve = Math.Min(Response.Capacity(level), record.Reserve + complete);
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
        if (from < Period * 5d / 6 && from + days > Period / 3d || from + days > Period * 4d / 3)
            record.Heard |= source;
    }
}
