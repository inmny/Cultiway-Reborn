// 两次试演复用同一批境界、主修和寄念。按顺序返回录像用的八位人物。
ActorExtend[] MotionCast(){
 Randy.resetSeed(88104);
 var blood=Prepare(Cultisyses.Xian,1);Dress(blood,0);
 var sword=Prepare(Cultisyses.Xian,1);
 var root=sword.GetComponent<XianBase>();
 root.formation.atoms=new[]{new CoreFormationAtomState{atom_id=CoreFormationAtoms.PathSword.id,weight=1}};
 sword.GetComponent<XianBase>()=root;
 var spirit=Prepare(Cultisyses.Xian,1);Dress(spirit,1);
 var swarm=Prepare(Cultisyses.Xian,1);Dress(swarm,3);
 var wing=Prepare(Cultisyses.Knight,7);
 var sage=Prepare(Cultisyses.Xian,4);
 var general=Prepare(Cultisyses.Knight,9);
 var moth=Prepare(Cultisyses.Xian,4);Dress(moth,3);
 Step(60-World.world.getCurWorldTime());
 return new[]{blood,sword,spirit,swarm,wing,sage,general,moth};
}
