var bf=F;
var workshop=T("Crafting.MaterialWorkshop");
var facts=T("Semantics.MaterialFacts");
Entity Give(ActorExtend owner, ItemShapeAsset shape, string name, string organ = null)
{
    var lot = (MaterialLot)facts.GetMethod("Harvest", bf).Invoke(null, new object[] { shape, "样例", organ });
    var item = SpecialItemUtils.StartBuild(shape, World.world.getCurWorldTime(), owner.Base.getName()).AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(21)).AddComponent(new Friflo.Engine.ECS.EntityName(name)).Build();
    owner.AddSpecialItem(item);
    return item;
}

Entity Process(Actor actor,Entity input, string form, bool expected = true)
{
    object[] args =
    {
        actor,
        input,
        form,
        null
    };
    bool result = (bool)workshop.GetMethod("TryProcess", bf).Invoke(null, args);
    Check(result == expected, form + "受理结果异常");
    return (Entity)args[3];
}
Entity Deploy(ActorExtend owner,IList signs)
{
    var actor=owner.Base;
    if(!owner.HasCultisys<Magic>())owner.NewCultisys(Cultisyses.Magic);
    owner.GetCultisys<Magic>().level=4;
    Learn(owner,"v4.fireball");
    new BehCraftTalisman().execute(actor);
    var scroll=owner.GetItems().First(x=>x.HasComponent<Talisman>());
    var ingot=Process(actor,Process(actor,Give(owner,ItemShapes.Crystal,"导灵晶"),"Ingot"),"Tempered");
    signs.Clear();
    Check((bool)T("Crafting.InscribedDevices").GetMethod("Place",F).Invoke(null,new object[]{owner,scroll,ingot,false}),"布阵");
    Check(Read(Read(signs[0],"Source"),"Nodes")!=null,"阵眼");
    return scroll;
}
