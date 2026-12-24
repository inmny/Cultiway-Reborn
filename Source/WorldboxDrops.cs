using System.Collections.Generic;
using Cultiway.Abstract;
using strings;
using Cultiway.Content;

namespace Cultiway;

public partial class WorldboxGame
{
    public class Drops : ExtendLibrary<DropAsset, Drops>
    {
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaMetal { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaWood { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaWater { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaIce { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaFire { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaEarth { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaNeg { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaPos { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaEntropy { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaWind { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaLightning { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaPoison { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaExplosion { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaBurnout { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaGravity { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset WanfaCurse { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset UpgradeRain { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset ElementRootRain { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset YaoAwakeningRain { get; private set; }

        [CloneSource(S_Drop.dust_white)] public static DropAsset SkyWater { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset SkyDew { get; private set; }
        [CloneSource(S_Drop.dust_white)] public static DropAsset SkyIce { get; private set; }

        /// <summary>共用落体位置的效果由像素画层显示，回池时统一恢复原版外观。</summary>
        internal static bool DrawInWorld(DropAsset asset) => asset != null &&
            (asset == ElementRootRain || asset == SkyWater || asset == SkyDew || asset == SkyIce);

        internal static DropAsset WeatherDrop(OpportunityWorld.Matter material) => material switch
        {
            OpportunityWorld.Matter.Water => SkyWater,
            OpportunityWorld.Matter.Nectar => SkyDew,
            OpportunityWorld.Matter.Ice => SkyIce,
            _ => throw new System.ArgumentOutOfRangeException(nameof(material))
        };

        public static IEnumerable<DropAsset> WanfaDrops
        {
            get
            {
                yield return WanfaMetal;
                yield return WanfaWood;
                yield return WanfaWater;
                yield return WanfaIce;
                yield return WanfaFire;
                yield return WanfaEarth;
                yield return WanfaNeg;
                yield return WanfaPos;
                yield return WanfaEntropy;
                yield return WanfaWind;
                yield return WanfaLightning;
                yield return WanfaPoison;
                yield return WanfaExplosion;
                yield return WanfaBurnout;
                yield return WanfaGravity;
                yield return WanfaCurse;
            }
        }

        protected override bool AutoRegisterAssets() => true;

        protected override void OnInit()
        {
            SetupRainDrop(WanfaMetal, "drops/drop_metal");
            SetupRainDrop(WanfaWood, "drops/drop_life_seed", randomFrame: true);
            SetupRainDrop(WanfaWater, "drops/drop_rain", randomFrame: true);
            SetupRainDrop(WanfaIce, "drops/drop_snow", randomFrame: true);
            SetupRainDrop(WanfaFire, "drops/drop_fire", animated: true, randomFrame: true);
            SetupRainDrop(WanfaEarth, "drops/drop_stone");
            SetupRainDrop(WanfaNeg, "drops/drop_curse", randomFrame: true);
            SetupRainDrop(WanfaPos, "drops/drop_blessing", animated: true);
            SetupRainDrop(WanfaEntropy, "drops/drop_madness", randomFrame: true);
            SetupRainDrop(WanfaWind, "drops/drop_magic_rain", randomFrame: true);
            SetupRainDrop(WanfaLightning, "drops/drop_gamma_rain", randomFrame: true);
            SetupRainDrop(WanfaPoison, "drops/drop_acid", randomFrame: true);
            SetupRainDrop(WanfaExplosion, "drops/drop_fireworks");
            SetupRainDrop(WanfaBurnout, "drops/drop_lava", animated: true);
            SetupRainDrop(WanfaGravity, "drops/drop_antimatterbomb");
            SetupRainDrop(WanfaCurse, "drops/drop_curse", randomFrame: true);
            Weather(SkyWater, WanfaWater, 3.2f);
            Weather(SkyDew, WanfaPos, 1.1f);
            Weather(SkyIce, WanfaIce, 2.3f);
            SetupRainDrop(UpgradeRain, "drops/drop_blessing", animated: true);
            SetupRainDrop(ElementRootRain, "drops/drop_delta_rain", randomFrame: true);
            SetupRainDrop(YaoAwakeningRain, "drops/drop_rain", randomFrame: true);
        }

        /// <summary>共用原版雨滴池和帧资源，避免把祝福、惊吓或自然雨的地块操作带进天气。</summary>
        private static void Weather(DropAsset asset, DropAsset basis, float speed)
        {
            SetupRainDrop(asset, basis.path_texture);
            asset.action_launch = null;
            asset.sound_launch = string.Empty;
            asset.falling_random_x_move = false;
            asset.surprises_units = false;
            asset.random_flip = false;
            asset.animation_rotation = false;
            asset.falling_speed = speed;
            asset.action_landed_drop = OpportunityWorld.Land;
        }

        private static void SetupRainDrop(DropAsset drop, string texturePath, bool animated = false,
            bool randomFrame = false)
        {
            drop.path_texture = texturePath;
            drop.cached_sprites = null;
            drop.animated = animated;
            drop.random_frame = randomFrame;
            drop.falling_speed = 5f;
            drop.falling_speed_random = 0f;
            drop.default_scale = 0.12f;
            drop.sound_drop = string.Empty;
            drop.action_landed = null;
            drop.action_landed_drop = null;
        }
    }
}
