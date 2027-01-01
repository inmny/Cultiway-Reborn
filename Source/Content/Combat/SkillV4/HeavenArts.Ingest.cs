using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenArts
{
    /// <summary>只吞无人、无建筑的丘陵。地块确实降低才有一份山髓，洞天不得借用主图。</summary>
    internal static (BasicSpellDefinition,string,SpellRecipe) IngestHill() =>
        Work("eat_hill","eat_hill",M.Chaos,"entropy",ArtTiles.Crag,K.TileChanged,(cast,actor,p,key)=>
        {
            var tile=GroundCoverageV4.At(p);
            if (!Vacant(tile) || tile.main_type!=TileLibrary.hills || tile.top_type!=null) return default;
            MapAction.terraformMain(tile,TileLibrary.soil_high,TerraformLibrary.nothing);
            if (tile.main_type!=TileLibrary.soil_high) return default;
            ImmortalArts.Ingest(actor,ImmortalArts.Earth,6);
            return new(K.TileChanged,p,tile.tile_id,1,subject:SpellSubject.Tile,from:actor.current_position,
                tiles:[new(tile.tile_id,p,"lower",TileLibrary.hills.id,TileLibrary.soil_high.id)]);
        },gather:true);
}
