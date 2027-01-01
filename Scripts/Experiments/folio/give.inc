Entity Give(ActorExtend owner, ItemShapeAsset shape, string name, string organ = null)
{
    var lot = (MaterialLot)T("Semantics.MaterialFacts").GetMethod("Harvest", F).Invoke(null, new object[] { shape, "样例", organ });
    var item = SpecialItemUtils.StartBuild(shape, World.world.getCurWorldTime(), owner.Base.getName()).AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(21)).AddComponent(new Friflo.Engine.ECS.EntityName(name)).Build();
    owner.AddSpecialItem(item);
    return item;
}
