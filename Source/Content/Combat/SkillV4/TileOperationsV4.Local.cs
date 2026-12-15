using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>地块操作在局部地图中的前提与写入。按操作布置地块，同类术共用。</summary>
internal sealed partial class TileOperationV4
{
    internal void Prepare(SubWorldCombat local, int index)
    {
        var type = this == Loam || this == Restore ? TileLibrary.sand : this == Level ? TileLibrary.mountains :
            this == Dry ? TileLibrary.shallow_waters : this == CoolLava ? TileLibrary.lava1 : TileLibrary.soil_low;
        local.Grid.SetTile(index, new SubWorldTile(type.id));
        if (this == Thaw) local.Frozen.Add(index);
        if (this == Clean || this == Extinguish) local.Scorched.Add(index);
        if (this == Extinguish) local.Burning.Add(index);
    }

    internal bool AcceptsLocal(SubWorldCombat local, int index)
    {
        var main = local.Grid.GetMainType(index);
        if (this == Level) return main == TileLibrary.mountains;
        if (this == Loam || this == Restore) return main == TileLibrary.sand;
        if (this == Dry) return main == TileLibrary.shallow_waters;
        if (this == CoolLava) return main.lava;
        if (this == Extinguish) return local.Burning.Contains(index);
        if (this == Clean) return local.Scorched.Contains(index) && !local.Burning.Contains(index);
        if (this == Thaw) return local.Frozen.Contains(index);
        if (!main.soil || local.Burning.Contains(index) || local.Frozen.Contains(index)) return false;
        return this == Frost || this == Ignite || this == Grass && main == TileLibrary.soil_low && local.Grid.GetTopType(index) == null;
    }

    internal bool TryApply(SubWorldCombat local, SpellEvent contact, out SpellTileChange change)
    {
        change = default;
        if (!local.Contains(contact.Point)) return false;
        int index = local.Site(contact.Point);
        if (index != contact.Target || !AcceptsLocal(local, index)) return false;
        string before = State();
        if (this == Clean) local.Scorched.Remove(index);
        else if (this == Ignite) local.Burning.Add(index);
        else if (this == Extinguish) local.Burning.Remove(index);
        else if (this == Frost) local.Frozen.Add(index);
        else if (this == Thaw) local.Frozen.Remove(index);
        else
        {
            TileType main = local.Grid.GetMainType(index);
            var type = this == Dry ? TileLibrary.sand : this == Level ? TileLibrary.hills :
                this == CoolLava ? string.IsNullOrEmpty(main.lava_decrease) ? main.increase_to : AssetManager.tiles.get(main.lava_decrease) : TileLibrary.soil_low;
            if (type == null) return false;
            local.Grid.SetTile(index, new SubWorldTile(type.id, this == Grass ? TopTileLibrary.grass_low.id : null));
        }
        string after = State();
        if (before == after) return false;
        local.Changes++;
        change = new SpellTileChange(index, contact.Point, Name, before, after);
        return true;

        string State() => $"{local.Grid.GetMainType(index).id}/{local.Grid.GetTopType(index)?.id}/{local.Frozen.Contains(index)}/{local.Burning.Contains(index)}/{local.Scorched.Contains(index)}";
    }
}
