using System;
using Cultiway.Content.Libraries;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>一件法器至多留下一道旧念。份数就是预付整招的次数，履约不需要远端人物在场。</summary>
public struct SpellPledge : IComponent
{
    /// <summary>立约者或被拘者、指定受益人、最近的持有人。</summary>
    public long Source, Beneficiary, Holder;
    /// <summary>当时姓名、来源书版、可借的原术。</summary>
    public string Name, Edition, Spell;
    /// <summary>立约方式。</summary>
    public PledgeRight Right;
    /// <summary>每次已经支付的灵气与压服所需的神识。</summary>
    public float Price, Resistance;
    /// <summary>尚可使用的整招、已发生的换手次数。</summary>
    public int Uses, Transfers;
    /// <summary>强拘未能镇住旧念时的终局。</summary>
    public bool Recoiled;

    /// <summary>自愿者只护指定的人。强取者换手后必须重新压服。</summary>
    internal readonly bool Allows(long id) => Uses > 0 && Holder == id &&
        (Right == PledgeRight.Capture || Beneficiary == id);

    /// <summary>恢复只检查已付事实，失传的书版不改变历史约定。</summary>
    internal readonly bool Valid() => Source > 0 && Beneficiary > 0 && Holder > 0 &&
        !string.IsNullOrEmpty(Edition) && !string.IsNullOrEmpty(Spell) &&
        Price > 0 && Resistance >= 0 && float.IsFinite(Price + Resistance) &&
        Transfers >= 0 && Uses >= 0 && (!Recoiled || Uses == 0) &&
        (Right == PledgeRight.Teach && Uses <= 1 && !Recoiled || Right == PledgeRight.Capture && Uses <= 2);
}
