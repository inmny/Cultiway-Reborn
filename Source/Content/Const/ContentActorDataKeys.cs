// ReSharper disable InconsistentNaming

namespace Cultiway.Content.Const;

public static class ContentActorDataKeys
{
    /// <summary>
    /// 普通与环境闭关共用的剩余天数
    /// </summary>
    public const string CultivateDays = "cw.content.cultivate_days";
    /// <summary>
    /// 魔法冥想单轮闭关剩余天数，零表示未开始
    /// </summary>
    public const string MagicMeditateDays = "cw.content.magic_meditate_days";
    /// <summary>
    /// 野外闭关修炼结束的世界时间
    /// </summary>
    public const string OutdoorCultivationEndTime_float = "cw.content.outdoor_cultivation_end_time";
    /// <summary>
    /// 下一次允许显示野外闭关修炼特效的世界时间
    /// </summary>
    public const string NextOutdoorCultivationEffectTime_float = "cw.content.next_outdoor_cultivation_effect_time";
    /// <summary>远行中断时可返回的安全格，停飞即移除。</summary>
    public const string FlightLanding = "cw.content.flight_landing";
    public const string IsFlying_flag = "cw.content.is_flying";
    public const string ManualControlledFlight_flag = "cw.content.manual_controlled_flight";
    /// <summary>
    /// 地缚灵的行为
    /// </summary>
    public const string ConstraintSpiritJob_string = "cw.content.constraint_spirit_job";
    public const string ConstraintSpiritCitizenJob_string = "cw.content.constraint_spirit_citizen_job";
    /// <summary>
    /// 丹药数据增益叠加计数前缀
    /// </summary>
    public const string ElixirDataGainStackPrefix = "cw.content.datagain.stack.";
}
