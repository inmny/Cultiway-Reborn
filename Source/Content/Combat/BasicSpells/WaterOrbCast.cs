using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把水团抛向锁定的地面点，触地时只结算一次水伤。</summary>
/// <param name="order">正式受理时带入的作用倍率和地块许可。</param>
/// <param name="appearance">水团与落点水冠的外观。</param>
/// <param name="radiusScale">本阵位的实际溅水半径倍率。</param>
/// <param name="targets">整阵对同一敌人至多结算一次时的共用记录。</param>
/// <param name="waveDirection">沿阵位轮廓向前压浪的朝向。</param>
internal static partial class WaterOrbCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterOrb", "element_root/water",
        5f, Range, Radius)
;

    /// <summary>登记和地块许可共用的编号。</summary>
    private const string AbilityId = "basic.water_orb";

    /// <summary>最大瞄准距离与落地伤害半径，单位为地块。</summary>
    internal const float Range = 8f, Radius = 1.65f;

    /// <summary>聚水、飞行和水花散去各自需要的世界秒数。</summary>
    internal const float GatherTime = .16f, FlightTime = .50f, SplashTime = .44f;

    /// <summary>挡面上的碎水比贴地水花更快散尽。</summary>
    internal const float BlockedTail = .16f;

    /// <summary>起手离脚高度、抛物线额外抬升量和溅水可触及的脚点高度。</summary>
    internal const float ThrowHeight = .78f, GroundReach = .28f;

    /// <summary>抛物线额外抬升量。</summary>
    private const float ArcLift = 3f;

    /// <summary>送入正常抗性与护盾结算的水伤。</summary>
    internal const float Damage = 20f;

    /// <summary>按落点在脚边求出水团的出手投影。</summary>
    /// <param name="feet">人物脚下的地面位置。</param>
    /// <param name="aim">锁定的地面点。</param>
    internal static Vector2 LaunchFoot(Vector2 feet, Vector2 aim) =>
        feet + Vector2.ClampMagnitude(aim - feet, .30f);

    /// <summary>水弹只把未冻结的浅水认作触水。</summary>
    /// <param name="tile">水团落下的地块。</param>
    internal static bool ReachesShallowWater(WorldTile tile) =>
        tile is { Type: { liquid: true } } && !tile.isTemporaryFrozen() &&
        (tile.main_type == TileLibrary.shallow_waters || tile.main_type == TileLibrary.pit_shallow_waters);
}
