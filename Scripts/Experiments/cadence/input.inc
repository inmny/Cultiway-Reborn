  // 各格距离在同门内固定。压制靶子的主动追击，守法另有一名预置射手。
  var near=basis=="v4.ridge_fist";
  var block=basis=="v4.eat_spell";
  if(near){Stay(a,center-Vector2.right*.88f);point=center+Vector2.right*.73f;Stay(b,point);}
  if(basis=="v4.play_stone") {point=center+Vector2.right*1.17f;Stay(b,point);}
  if(block) {Stay(a,center-Vector2.right*1.9f);point=center+Vector2.right*1.13f;Stay(b,point);}
  ActorExtend archer=null;
  bool shot=false;
  if(block || basis=="v4.flying_blade"){
   archer=Human(GroundAt(4),2,"问锋");Grant(archer,-1,-1);Focus(archer);
   archer.Base.setKingdom(b.kingdom);
   Stay(archer.Base,center+(block?new Vector2(4.25f,1.64f):new Vector2(-8.15f,1.02f)));archer.Base.addAggro(a);a.addAggro(archer.Base);
   archer.GetCultisys<Xian>().wakan=5000;
   Learn(archer,"v4.spirit_blade");
  }
