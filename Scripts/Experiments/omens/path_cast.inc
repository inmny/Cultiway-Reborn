// 实际生成表决定所有功法用途。魂道须从亲授取得尚有余招的实物寄念。
var routes=new[]{"血道","魂道","尸道","蛊道","煞道","吞天道","天魔道","劫运道"};
CultibookAsset[] Editions()=>new[]{Volume(CultivateMethods.KillAbsorb,0),null,Volume(CultivateMethods.KillAbsorb,1),
 Volume(CultivateMethods.KillAbsorb,2),Page(CultivateMethods.DesolateDevouring),Volume(CultivateMethods.KillAbsorb,3),
 Volume(CultivateMethods.Standard,1),Volume(CultivateMethods.Standard,2)};
var manuals=Editions();
Entity Dress(ActorExtend owner,int index){
 if(manuals[index]!=null){ReadBook(owner,manuals[index]);return default;}
 var a=owner.Base;var teacher=Human(World.world.GetTile(a.current_tile.x+2,a.current_tile.y),4,"寄念师父");Focus(teacher);Focus(owner);
 var item=Sword(owner);Wear(owner,item);Tuition(teacher,owner);
 Check(Promise(item).Uses==1&&Promise(item).Beneficiary==owner.Base.id,"无可用寄念");
 return item;
}
