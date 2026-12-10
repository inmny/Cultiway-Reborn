using Cultiway.Core.Skills.Spells;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>根据原术的作用选择阵位生成方式。</summary>
internal enum SpellV4Layout { Tempo, Fan, Line, Column, BentLine, Pulse, Route, GroundEven, GroundScatter, GroundHits, Ring }

/// <summary>新编排只保存规律，由登记时的排程生成实际阵位。</summary>
internal struct SpellV4Cadence
{
    /// <summary>决定阵位如何展开。</summary>
    public SpellV4Layout Layout;
    /// <summary>拍间隔，单位为毫秒。</summary>
    public int Interval;
    /// <summary>第一拍之后允许继续展开的窗口，单位为毫秒。</summary>
    public int Duration;
    /// <summary>扇面为角度，地面为四分之一格，蓄势为省下的毫秒。</summary>
    public int Extent;
    /// <summary>把编排算出的各份放在第一拍一起释放。</summary>
    public bool Together;

    /// <summary>首拍位于零点，后续每逢一拍安排一份。</summary>
    internal readonly int Count => Interval == 0 ? 1 : 1 + Duration / Interval;

    /// <summary>独立地面阵位在借落区时采用的排法。</summary>
    internal readonly SpellGroundPattern GroundPattern => Layout switch
    {
        SpellV4Layout.GroundEven => SpellGroundPattern.Even,
        SpellV4Layout.GroundScatter => SpellGroundPattern.Scatter,
        SpellV4Layout.GroundHits => SpellGroundPattern.HitSites,
        _ => SpellGroundPattern.Native,
    };

    /// <summary>对应共用执行器的实际施放方式。</summary>
    internal readonly SpellArrangementMode Mode => Layout switch
    {
        SpellV4Layout.Tempo => SpellArrangementMode.Tempo,
        SpellV4Layout.Pulse => SpellArrangementMode.Pulse,
        SpellV4Layout.Route => SpellArrangementMode.Route,
        SpellV4Layout.Ring => SpellArrangementMode.Ring,
        _ => SpellArrangementMode.Spread,
    };
}
