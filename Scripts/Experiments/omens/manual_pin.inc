var frozen=new BaseStats();frozen.addTag("frozen_ai");
var hold=Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.CarrierFilm") ??
    Cultiway.Core.Libraries.StatusEffectAsset.StartBuild("Cultiway.CarrierFilm").SetStats(frozen).SetDuration(10000).Build();
void Pin(Actor person,int dx,int dy){
    Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(person,hold,10000f,person);
    person.cancelAllBeh();person.attack_timer=999;person.stopMovement();person.stopForce();
    person.updateStats();
    var tile=World.world.GetTile(home+dx,offset+dy);
    person.current_position=new Vector2(tile.x+.5f,tile.y+.5f);
    person.setCurrentTile(tile);person.updatePos();person.data.health=person.getMaxHealth();
}
