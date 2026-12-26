var id="v4.spirit_blade";
if(!person.HasCultisys<Magic>())person.NewCultisys(Cultisyses.Magic);
person.GetCultisys<Magic>().level=4;
person.SetPowerLevel(4f);
person.MarkCultiwayStatsDirty();
person.Base.equipment.setItem(World.world.items.generateItem(AssetManager.items.get("spear_iron"),pActor:person.Base),person.Base);
Learn(person,id);
int home=ground.x,offset=ground.y;
