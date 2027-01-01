// ReSharper disable InconsistentNaming

namespace Cultiway.Content.Const;

/// <summary>
/// 城市(City)级别的数据键，对应 <c>city.data</c>（CityData / MetaObjectData）。
/// </summary>
public static class ContentCityDataKeys
{
    /// <summary>城市城墙阶段：0=无墙，1=仅内墙(木)，2=内墙(石,宽2)+外墙(木)，3=内墙(石,宽2)+外墙(石,宽2)。</summary>
    public const string CityWallStage_int = "cw.content.city.wall_stage";

    /// <summary>东方人族城墙调度的「下次可发起年份」(世界年)。默认 0=立即可发起。
    /// 每成功发起一次修筑城墙谋划后 +<c>WALL_SCHEDULE_INTERVAL_YEARS</c>。满 3 阶(FORTRESS)后调度停止。</summary>
    public const string CityWallScheduleYear_int = "cw.content.city.wall_schedule_year";

    /// <summary>内墙矩形 bounds（中心 cx/cy + 半宽 hx/hy），木墙阶段记录后固定。与 CityWallStage_int 配套。</summary>
    public const string CityWallInnerCX_int = "cw.content.city.wall_inner_cx";
    public const string CityWallInnerCY_int = "cw.content.city.wall_inner_cy";
    public const string CityWallInnerHX_int = "cw.content.city.wall_inner_hx";
    public const string CityWallInnerHY_int = "cw.content.city.wall_inner_hy";

    /// <summary>外墙矩形 bounds（动态，每次修外墙时更新）。用于拆除上一轮旧外墙。</summary>
    public const string CityWallOuterCX_int = "cw.content.city.wall_outer_cx";
    public const string CityWallOuterCY_int = "cw.content.city.wall_outer_cy";
    public const string CityWallOuterHX_int = "cw.content.city.wall_outer_hx";
    public const string CityWallOuterHY_int = "cw.content.city.wall_outer_hy";

    /// <summary>建成时的墙线格号，预留的城门不在其中。</summary>
    public const string CityWallFootprint_string = "cw.content.city.wall_footprint";

    /// <summary>城市当前是否有由本模组生成的护城河。</summary>
    public const string CityMoatActive_int = "cw.content.city.moat_active";

    /// <summary>本轮实际挖成护城河的地格，逐格保存横坐标、纵坐标和开挖前的地形。</summary>
    public const string CityMoatFootprint_string = "cw.content.city.moat_footprint";

    /// <summary>独立护城河已处理的大厅完工等级，用于让每次升级只触发一次，并随城市存档。</summary>
    public const string CityMoatHallLevel_int = "cw.content.city.moat_hall_level";

    /// <summary>独立护城河围绕主要建筑生成时的中心横坐标。</summary>
    public const string CityMoatCX_int = "cw.content.city.moat_cx";

    /// <summary>独立护城河围绕主要建筑生成时的中心纵坐标。</summary>
    public const string CityMoatCY_int = "cw.content.city.moat_cy";

    /// <summary>独立护城河围绕主要建筑生成时的半宽。</summary>
    public const string CityMoatHX_int = "cw.content.city.moat_hx";

    /// <summary>独立护城河围绕主要建筑生成时的半高。</summary>
    public const string CityMoatHY_int = "cw.content.city.moat_hy";

    /// <summary>篝火丢失标记：篝火被摧毁时置 1，重建后用于触发城墙重置（回 stage 0）。</summary>
    public const string CityWallBonfireLost_int = "cw.content.city.wall_bonfire_lost";
}
