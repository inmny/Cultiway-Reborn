using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>在点选地面升起短时水幕，从共同屏障读取实际挡下的弹丸触点。</summary>
    /// <param name="barrierCastId">共同屏障本次施放的编号。</param>
    /// <param name="centre">锁定的幕心。</param>
    /// <param name="normal">垂直于水幕的水平出手方向。</param>
    /// <param name="stance">当前阵位的起幕方式。</param>
    /// <param name="appearance">巨相的尺寸和生长时长。</param>
    internal static class WaterVeilCast    {

        /// <summary>正式点选、实录和内部屏障各用的编号。</summary>
        internal const string AbilityId = "basic.water_veil", BarrierId = "basic.water_veil.barrier";

        /// <summary>只接受原版弹丸入口里可格挡且没有爆炸或地块回调的普通弹丸，御器另走原规则。</summary>
        /// <param name="projectile">本步正在飞行的原版弹丸。</param>
        internal static bool AcceptsProjectile(Projectile projectile) =>
            projectile.asset is { can_be_blocked: true, trigger_on_collision: false } asset &&
            string.IsNullOrEmpty(asset.terraform_option) &&
            !WeaponControl.WeaponControlProjectileProxyLibrary.IsProxy(asset.id);
    }

    /// <summary>水帘特有的力道用途。普通挡一箭，轻提抢时机，合浪留余力。</summary>
    /// <param name="rise">真实成幕秒数。</param>
    /// <param name="lifetime">最晚退幕秒数。</param>
    /// <param name="capacity">能消化的来弹力度。</param>
    internal sealed class WaterVeilStance(float rise, float lifetime, float capacity)
    {
    }
}

namespace Cultiway.Content.Skills
{
    public sealed partial class ConstructedAbilityService
    {
    }
}
