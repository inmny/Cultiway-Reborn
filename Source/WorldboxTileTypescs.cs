using Cultiway.Abstract;

namespace Cultiway;

public partial class WorldboxGame
{
    public class TileTypes : ExtendLibrary<TileType, TileTypes>
    {
        [GetOnly("pit_deep_ocean")]
        public static TileType PitDeepOcean { get; private set; }
        /// <summary>临时水上支撑独占的底层。表面受损后仍能与后来填的普通土地区分。</summary>
        [CloneSource("soil_low")]
        public static TileType CrossingBase { get; private set; }
        protected override bool AutoRegisterAssets() => true;
        protected override void OnInit()
        {
            var bed = CrossingBase;
            bed.used_in_generator = bed.can_be_biome = bed.can_be_farm = bed.can_build_on = false;
            bed.soil = bed.can_errode_to_sand = bed.can_be_frozen = bed.can_be_set_on_fire = false;
            bed.can_be_autotested = bed.allowed_to_be_finger_copied = bed.biome_build_check = false;
            bed.sprites = TileLibrary.shallow_waters.sprites;
            bed.color_hex = TileLibrary.shallow_waters.color_hex;
            bed.color = TileLibrary.shallow_waters.color;
        }
    }
}