"""只预置演示的真实前提，不代替技能判定或改写受理回执。"""
short=set("draw_cut grave_hand prune close_pulse split_weapon knife_work drunk_fist cut_thread rear_guard tear_hide grasp_claw back_rake bite_deep throat_lock engulf jaw_crush wing_talon quill reverse_scale tail_sweep constrict twine_tail tail_sting gore_screen lift_horn horn_hook gold_claw spark_punch flag_thrust full_attack break_sigil".split())
guards=set("sabre mind vow astral causes".split())
def adjust(k,src):
    src=src.replace('if(!own && (float)Read(definition,','if(scale!=4.69f && !own && (float)Read(definition,')
    src=src.replace('var point=own?origin:aim;','if(scale==4.69f){origin=center-Vector2.right*.94f;aim=center+Vector2.right*.77f;Stay(a,origin);Stay(b,aim);}var point=own?origin:aim;')
    if k in ('mandate','altar','rebirth','causes','vow'):
        # 真实城市和国籍仍在。首轮出招期间不安排新楼遮住演武空地。
        src=src.replace(' unit.joinKingdom(homeland.kingdom);unit.joinCity(homeland);',
            ' unit.joinKingdom(homeland.kingdom);unit.joinCity(homeland);Put(homeland,"timer_build",600f);')
    if k=='altar':
        # 让神庙在西侧的同城地格受供。两版都由原版建城和立庙，再调用真实供奉与授权。
        src=src.replace('var centre=World.world.GetTile(field.x-4,field.y);',
                        'var centre=World.world.GetTile(field.x-10,field.y);')
        src=src.replace('var plotAt=GroundAt(-6);','var plotAt=GroundAt(-10);')
        src=src.replace('if(plotAt.zone.city!=home)plotAt=GroundAt(-4);',
                        'Check(plotAt.zone.city==home,"庙址不在本城");')
        src=src.replace('practiced,setup=new[]{feet.x,',
             'practiced,altarFoot=new[]{hostTemple.current_position.x-center.x,hostTemple.current_position.y-center.y},setup=new[]{feet.x,')
    if k in ("spectre","brood","ossuary"):
        # 寄魂、起骨、出蛊都是成契时的真实回执。等契成再起手，勿把来历当成这一招。
        src=src.replace("if(forming)Source(person);var a=person.Base;", """if(forming)Source(person);var a=person.Base;
  if(!forming){
    Ready(a,origin);
    await RunFor(1.98f);
    Ready(a,origin);Focus(person);person.GetCultisys<Xian>().wakan=5000;
  }""")
    if k in ('brood','ossuary'):
        # 护持、反哺用同样的前侧契兽距离。原来贴后肩的近身遮挡另验。
        src=src.replace('aim-Vector2.right*.78f:origin+new Vector2(-.81f,.67f)',
                        'aim-Vector2.right*.78f:basis=="v4.stitch_dead"||basis=="v4.life_gu"||basis=="v4.gu_vest"||basis=="v4.bone_vest"?origin+new Vector2(2.48f,.67f):origin+new Vector2(-.81f,.67f)')
    # 走水的两招完结后复原同一块草场，不能让下一名对手隔着前一场的封路线。
    if k=='arcana':
        # 教师的第一道术可能被闪避、抗性或已有课业挡掉。只能再实放，不往学生身上写见闻。
        a=src.index('          Learn(mage,"v4.ember_arrow");')
        b=src.index('          Check(Static(V4+"ImmortalArts","Pattern",a)',a)
        src=src[:a]+'''          foreach(var shown in new[]{"v4.ember_arrow","v4.mana_bullet","v4.glacier_pike","v4.keeper_mark","v4.whisper"}){
            Stay(a,origin);Stay(guest,aim);guest.addAggro(a);a.addAggro(guest);
            Learn(mage,shown);
            if(!Learned(mage).Contains(shown))continue;
            var teacherMove=ResolveMove(mage,shown);
            if(!ActiveAbilityService.TryUse(mage,teacherMove,new ActiveAbilityTarget(null,origin,attackKingdom:guest.kingdom),ActiveAbilityUseOrigin.Script))continue;
            await RunFor(2.41f);
            if(Static(V4+"ImmortalArts","Pattern",a)!=null)break;
          }
          // 示范与考核分开。只在开拍前补足学徒本来的魔力上限，保留本人实际记住的术。
          a.setMana(a.getMaxMana());
          Stay(a,origin);
          guest.clearAttackTarget();guest.makeWait(12f);guest.attack_timer=999f;
'''+src[b:]
    if k=='summoning':
        # 传送门持续七秒，在原处重叠的新门本应失败。保存旧门完全熄灭的经过，并核实友军确实过门。
        src=src.replace('if(basis=="v4.translocate")point=origin+Vector2.right*7.45f;', '''if(basis=="v4.translocate"){
            a.clearAttackTarget();Ready(b,center+Vector2.right*43);
            b=Human(GroundAt(1),1,"试门同道").Base;b.setKingdom(a.kingdom);
            Stay(b,origin+Vector2.right*1.8f);b.clearAttackTarget();point=origin+Vector2.right*7.45f;
        }''')
        src=src.replace('duration=slot=="tier"', 'duration=basis=="v4.translocate"?9.21:slot=="tier"')
        src=src.replace('var row=new{allyUse=','''if(basis=="v4.translocate")Check(Vector2.Distance(b.current_position,point)<1.39f,"同道未过门 "+id);
   var row=new{recipientEnd=b==null?0f:b.current_position.x-center.x,allyUse=''')
    if k=='astral':
        # 点选的落脚处是空心刃带的圆心。沿用自主施法本身的足点换算，给出刃口内的真实对象。
        src=src.replace('  var handle=ResolveMove(person,id);','''  var handle=ResolveMove(person,id);
  if(basis=="v4.moon_crescent"){
    var recipeOf=Static("Combat.SkillV4.SpellV4Catalog","RecipeFor",id);
    var opening=Static("Combat.BattleSpellScale","Capacity",person);
    var moonAt=origin+Vector2.right*4.31f;
    object[] offsetArgs={recipeOf,(Vector2)origin,opening,(Vector3)moonAt};
    // 满蓄会加大中空半径。镜头不跟随，先试原位，再把受试者退到真正的刃带上。
    for(int m=0;m<48;m++){
      if((bool)Static("Combat.SkillV4.SpellActorActions","AimAtFoot",offsetArgs))break;
      moonAt+=Vector2.right*.37f;offsetArgs[3]=(Vector3)moonAt;
    }
    point=(Vector3)offsetArgs[3];Stay(b,moonAt);
    // 各境主片锁在本次金丹原片的刃心。另录同一站位随实际刃带回收圆心的整组。
    point=center-Vector2.right*1.65586f;
  }''')
    if k=='rebirth':
        src=src.replace('        if(basis=="v4.new_life"){','''        long restoreId=0;
        int beforeYear=0,giftYear=0;
        if(basis=="v4.new_life"){''').replace('long taken=friend.Base.id;', '''long taken=friend.Base.id;
          restoreId=taken;giftYear=friend.Base.data.age_overgrowth;''').replace(
           'Game.WaitUntil(()=>map.units.get(taken)==null,1400);','''Game.WaitUntil(()=>map.units.get(taken)==null &&
             Pending()[taken]!=null && (bool)Read(Pending()[taken],"Released"),1400);
          beforeYear=a.data.age_overgrowth;''').replace('   var row=new{sample,','''
   int traded=0;
   if(restoreId!=0){
     var returned=map.units.get(restoreId);
     traded=a.data.age_overgrowth-beforeYear;
     Check(returned!=null&&returned.isAlive()&&traded==12&&giftYear-returned.data.age_overgrowth==traded&&
       Pending()[restoreId]==null&&marks.Any(m=>m.action.Contains("Arrived")&&m.target==restoreId),
       "未按原人换岁 "+restoreId+" / "+traded);
   }
   var row=new{restoreId,traded,sample,''')
        src=src.replace("          point=(Vector3)Read(Pending()[taken],","          Stay(a,origin);Focus(person);person.GetCultisys<Xian>().wakan=5000;\n          point=(Vector3)Read(Pending()[taken],")
    if k=='footpath':
        src=src.replace('  if(basis=="v4.shift_view"){GroundAt(-4,1).setTileTypes(TileLibrary.soil_low', '  if(basis=="v4.cross_sea"||basis=="v4.water_step")for(int dy=-3;dy<=3;dy++) GroundAt(-1,dy).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);\n  if(basis=="v4.shift_view"){GroundAt(-4,1).setTileTypes(TileLibrary.soil_low')
    if k=='landscape':
        src=src.replace('   bool ended=(bool)Read(spell,"Ended");','''   bool ended=(bool)Read(spell,"Ended");
   int bridgeTiles=0;
   if (basis=="v4.paint_bridge"){
     var painting=((IEnumerable)Read(events,"Works")).Cast<object>().First(work=>(long)Read(work,"Holder")==a.id);
     var bridge=(int[])Read(painting,"Path");
     bridgeTiles=bridge.Count(cell=>map.GetTile(cell%MapBox.width,cell/MapBox.width).top_type==TopTileTypes.SpiritCauseway);
     Check(bridgeTiles>0&&bridgeTiles==bridge.Length,"未在浅水上落出实桥 "+Read(painting,"Site")+" / "+Read(painting,"Stage")+" / "+bridgeTiles);
   }''').replace("   var row=new{sample,words,","   var row=new{bridgeTiles,sample,words,")
        # 画作须由元婴画修开境。低境人物作为访客，入口仍以作品实物为准。
        a=src.index('        if(basis=="v4.in_picture"){')
        b=src.index('  if(slot=="tier")Initiate',a)
        src=src[:a]+'''
        if(basis=="v4.in_picture"){
          Ready(b,center+Vector2.right*43);
          var painter=Adept(i,3);
          Give(painter,ItemShapes.Silk,"画绢");Stay(painter.Base,origin);
          for(int n=0;n<3;n++){
            Check((bool)Call(events,"Inscribe",painter,true,false),"展开缺第 "+n+" 笔");
            map.buildings.checkContainer();
          }
          Call(events,"ReconcileWorks",manager);
          var hanging=((IList)Read(events,"Works")).Cast<object>().Single(w=>(long)Read(w,"Holder")==painter.Base.id);
          var entrance=map.buildings.get((long)Read(hanging,"Building"));
          Check((long)Read(hanging,"Chamber")>0,"未展开实物入口 "+Read(hanging,"Realm"));
          Ready(painter.Base,center-Vector2.right*42);
          Stay(a,entrance.current_position+Vector2.left);point=a.current_position;
        }
'''+src[b:]
    if k in ('market','convoy','pledge'):
        src=src.replace('var end=origin+Vector2.right*2.81f;', '''var end=origin+Vector2.right*1.83f;
           Ready(b,center+Vector2.right*42);a.clearAttackTarget();''')
        src=src.replace('await RunFor(.18f);Stay(guest.Base,end);a.clearAttackTarget();point=end;', '''await RunFor(.336f);Stay(guest.Base,end);Stay(a,origin);a.clearAttackTarget();point=end;
           Focus(person);person.GetCultisys<Xian>().wakan=5000;''')
        src=src.replace('Check(Perform(person)&&NotesOf(person).House?.Client==guest.Base.id,"未受雇 "+basis);','''bool agreed=Perform(person);
             Check(agreed&&NotesOf(person).House?.Client==guest.Base.id,"未受雇 "+basis+" "+agreed+" "+guest.Base.id+"/"+NotesOf(person).House?.Client+" acts "+guest.Base.isFighting()+" "+guest.Base.money+" "+guest.Base.kingdom?.id+" "+a.kingdom?.id+" "+guest.GetItems().Count());''')
    if k=='doll':
        src=src.replace('          Check(body!=null,"傀身未现");',"""          Check(body!=null,"傀身未现");
          if(basis=="v4.combine_dolls"){
            object GearKind(string type,string name)=>Enum.Parse(T("Crafting."+type),name);
            bool AttachArm(string port,string tool){
              var piece=Ore(person);
              return (bool)Static("Crafting.InscribedDevices","Fit",person,ToolOf(person),
                (int)Read(Device(person),"Revision"),GearKind("DeviceSlot",port),piece,GearKind("DeviceTool",tool));
            }
            Check(AttachArm("Left","Clamp")&&AttachArm("Right","Grip"),"两臂未装成");
          }""")
    if k in guards:
        src=src.replace('  var handle=ResolveMove(person,id);','''  ActorExtend shooter=null;
  bool incoming=false;
  if(basis=="v4.sheath_guard"||basis=="v4.inner_wall"||basis=="v4.monk_beads"||basis=="v4.pale_orbit"||basis=="v4.mirror_law"){
    shooter=Human(GroundAt(3),2,"试锋");Focus(shooter);shooter.Base.setKingdom(b.kingdom);
    shooter.GetCultisys<Xian>().wakan=800;Learn(shooter,"v4.spirit_blade");
    Stay(shooter.Base,aim+Vector2.right*.54f);
  }
  if(basis=="v4.open_eyes"||basis=="v4.inner_wall"){
    if(!b.GetExtend().HasCultisys<Xian>())b.GetExtend().NewCultisys(Cultisyses.Xian);
    b.GetExtend().GetCultisys<Xian>().wakan=78;
  }
  var handle=ResolveMove(person,id);''')
        src=src.replace('    if(capture&&map.','''    if(shooter!=null&&!incoming&&map.getCurWorldTime()-began>.085)
     incoming=ActiveAbilityService.TryUse(shooter,ResolveMove(shooter,"v4.spirit_blade"),
       new ActiveAbilityTarget(null,origin,attackKingdom:b.kingdom),ActiveAbilityUseOrigin.Script);
    if(capture&&map.''').replace('  if(!(bool)Call(manager','  if(shooter!=null)Ready(shooter.Base,center+Vector2.right*46);\n  if(!(bool)Call(manager')
    if k in ('market','convoy','pledge'):
        # 签约会留下 1.55 秒的真实落契场景。收势后再试下一招，保留原来双方和原货。
        src=src.replace('true,-2),"未担保");','''true,-2),"未担保");
             await RunFor(1.65f);
             Stay(guest.Base,end);Stay(a,origin);a.clearAttackTarget();
             Focus(person);person.GetCultisys<Xian>().wakan=5000;''')
    if k=='pledge':
        src=src.replace('  var feet=a.current_position-center;', '''
  bool underwritten=basis=="v4.reclaim_gold"||basis=="v4.seal_bond";
  var pact=underwritten?NotesOf(person).House:null;
  var receipts=new List<object>();
  string pending=null;
  void RecordTransfer(double time){
    if(!underwritten)return;
    int ownPay=a.money,theirPay=guest.Base.money;
    string state=ownPay+"/"+theirPay+"/"+pact.Front+"/"+pact.Certified;
    if(state==pending)return;
    receipts.Add(new{time,ownPay,theirPay,due=pact.Front,pact.Certified});pending=state;
  }
  RecordTransfer(0);
  var feet=a.current_position-center;''').replace('if(capture&&map.getCurWorldTime()-began>=','RecordTransfer(map.getCurWorldTime()-began);if(capture&&map.getCurWorldTime()-began>=').replace('var row=new{sample,','var row=new{receipts,sample,')
    return src

def thresholds(src):
    """师父交印和按境界止步均经正式入口核对。拒绝录像不记作施放。"""
    src=src.replace('          bool river=basis=="v4.paint_bridge";','''          bool river=basis=="v4.paint_bridge";
          // 相邻地块落笔，桥头在画作旁一格，两岸之间须有一至三格浅水。
          if(river){
            origin=center-Vector2.right*2.8f;
            Stay(a,origin);
            for(int dx=-3;dx<=0;dx++)for(int dy=-2;dy<=2;dy++){
                var bank=GroundAt(dx,dy);
                if(!bank.hasBuilding())bank.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
            }
          }
          var writer=person;
          if(tier<2){
            writer=Adept(i,2);
            Give(writer,i==2?ItemShapes.Stone:ItemShapes.Silk,"师父藏料");
            Stay(writer.Base,origin);
          }''')
    src=src.replace('if(river)for(int dy=-4;dy<=4;dy++)GroundAt(-1,dy).setTileTypes(TileLibrary.shallow_waters,null);','''
          if(river){
            int streamWidth=3;
            bool downstream=true;
            Ready(b,center+Vector2.right*43);
            for(int dy=-5;dy<=17;dy++){
               int bend=dy>3?(int)Math.Round(Math.Sin((dy-3)*.41)*1.2):dy< -2?(dy+2)/2:0;
               int width=streamWidth+(Math.Abs(dy)<3?0:(dy*dy)%3);
               for(int dx=0;dx<width;dx++){
                 var bed=downstream?GroundAt(-1+dx+bend,dy):GroundAt(dy,-1+dx+bend);
                 if(bed.hasBuilding())bed.building.removeBuildingFinal();
                 bed.setTileTypes(TileLibrary.shallow_waters,null,true);
               }
            }
            map.buildings.checkContainer();
          }''')
    src=src.replace('Call(events,"Inscribe",person,true,false),"未能预写','Call(events,"Inscribe",writer,true,false),"未能预写')
    src=src.replace('            map.buildings.checkContainer();\n          }\n          point=origin;', '''            map.buildings.checkContainer();
          }
          if(writer!=person){
            Check((bool)Call(events,"Title",writer,false,true)&&(bool)Call(events,"Title",person,true,true),"未能传印");
            Ready(writer.Base,center-Vector2.right*43);Stay(a,origin);
          }
          point=origin;''')
    if '  if(!ok||spell==null)failed.Add' not in src:return src
    return src.replace('  if(!ok||spell==null)failed.Add','''  if(!ok&&spell==null&&tier<2&&(basis=="v4.finish_word"||basis=="v4.paint_bridge"||basis=="v4.split_hive"||basis=="v4.lamp_vow")){
    var gate=ActiveAbilityService.ResolveControlState(person,handle).BlockReason.ToString();
    Check(paid==0,"拒绝后扣费 "+basis);
    double waited=map.getCurWorldTime();Config.paused=false;
    while(map.getCurWorldTime()-waited<1.47&&frameNo-start<31){
      await Game.NextFrame();
      if(capture&&map.getCurWorldTime()-waited>=(frameNo-start)*.05)Collect();
    }
    Config.paused=true;
    films.Add(new{sample,words,scale,school,slot,tier,id,basis,practiced,gate,blocked="金丹起",title=Heading(id),weight,paid,net=paid,loss=0,self=0,start,frameNo,elapsed=map.getCurWorldTime()-waited,ended=true,marks=Array.Empty<object>()});
    FileOf("proof",films);
  }
  else if(!ok||spell==null)failed.Add''')

def meeting(k,src):
    """任务脚本保留直接的接洽、活物和送到同席者的条件，等双方确实能碰面再出手。"""
    if k not in ['garden','beasts','hive','kitchen','tea','wine','loom']:return src
    src=src.replace('Static("Farmstead","Pair",person,book,first,false)', '''Static("Farmstead","Pair",
              T("Farmstead").GetMethods(F).Any(m=>m.Name=="Pair"&&m.GetParameters().Length==5)
               ? new object[]{person,book,first,false,null}:new object[]{person,book,first,false})''')
    src=src.replace('a.clearAttackTarget();point=origin;\n          for(int h=0;h<3;h++){','''Ready(b,center+Vector2.right*43);a.clearAttackTarget();point=origin;
          for(int h=0;h<3;h++){''')
    src=src.replace('if(i==3||i==4)foreach(var diner in household){diner.setHealth(', '''if(basis=="v4.share_tea"||basis=="v4.split_meal"||basis=="v4.feast"||basis=="v4.pollinate"){
    a.clearAttackTarget();Ready(b,center+Vector2.right*43);
    await RunFor(.31f);a.clearAttackTarget();Stay(a,origin);Focus(person);
    if(i==2)Stay(ResidentOf(person),origin+new Vector2(1.12f,.81f));
  }
  if(i==3||i==4)foreach(var diner in household){diner.clearAttackTarget();diner.setNutrition(11);diner.setHealth(''')
    return src

def admission(n,kind,src):
    from pathlib import Path
    if kind!='ranks' or n not in (11,12):return src
    stage='person.GetCultisys<Magic>().level' if n==11 else 'person.GetCultisys<Knight>().level'
    material=(Path(__file__).parent/'admission.inc').read_text().replace('__LEVEL__',stage)
    if n==11:
        test='''
  string supporting=basis=="v4.pact"||basis=="v4.banish"?"v4.conjure":
    basis=="v4.mend_spirit"||basis=="v4.direct_dead"?"v4.raise_bones":null;
  foreach(var entry in new[]{basis,supporting}){
    if(entry==null)continue;
    Learn(person,entry);
    if(Learned(person).Contains(entry))continue;
    subject=entry;
    var specimen=(Entity)Static(V4+"LearnedSpellV4Abilities","CreateMagicRecipe",entry,a);
    int ringNeed;
    try{ringNeed=MagicSpellProfile.Evaluate(specimen).Ring;}
    finally{Cultiway.Core.Skills.Blueprints.SkillBlueprintCompiler.Recycle(specimen);}
    var ringMax=Cultisyses.GetMaxSpellRing(actualTier);
    var roomLimit=Cultisyses.GetKnownSpellCapacity(actualTier);
    if(ringNeed>ringMax)deny=(entry==basis?"需":"召唤需")+ringNeed+"环";
    else if(Learned(person).Count()>=roomLimit)deny="知识容量已满";
    else throw new Exception("授课失败 "+entry+" 环位 "+ringNeed+"/"+ringMax+" 容量 "+roomLimit);
    break;
  }'''
    else:
        test='''
  Learn(person,basis);
  if(!Learned(person).Contains(basis)){
    var admissionRoot=Static(V4+"ArtRoot","For",Recipe(basis));
    var knows=Call(admissionRoot,"Knows",person,Enum.ToObject(T("PracticeLine"),0));
    Check(!(bool)knows,"符合条件却没学会 "+basis);
    deny="段位未到";
  }'''
    anchor='  if(basis=="v4.clear_mind")'
    assert anchor in src
    return src.replace(anchor,material.replace('__TRAIN__',test)+anchor)
def quiet(k,src):
    """备物到岸外，开拍时带回原物。由这招真正引发的造物异象则随这招录完。"""
    if k in ('elixir','healer','forge','seal','array','doll'):
        src=src.replace('if(index==0||index==2)','if(index!=1)')
        if k=='array':
            src=src.replace('var mode=Read(definition,','''// 初制和初次布阵在岸外，课目用本人的同一副阵旗移回。
  Check((bool)Static("Crafting.InscribedDevices","Transpose",person,ToolOf(person),true),"阵位迁移失败");
  var mode=Read(definition,''')
            src=src.replace('if(visitor!=null)Ready(visitor,center+', '''Static("Crafting.InscribedDevices","Recall",ToolOf(person));
  if(visitor!=null)Ready(visitor,center+''')
    elif k in ('tea','kitchen','wine','loom'):
        src=src.replace('var method=trades[index];var a=person.Base;','''var method=trades[index];var a=person.Base;
 var outside=GroundAt(-42);outside.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 Ready(a,center-Vector2.right*42);''')
    else:return src
    return src.replace('Config.paused=false;int frames=0;', '''double productUntil=began;
   void FollowProduct(){
    object book=T("OpportunityWorld").GetProperty("Current",F).GetValue(null);
    foreach(var sign in (IEnumerable)Read(book,"Signs")){
      var at=Read(sign,"Source");
      if(Convert.ToInt64(Read(at,"Owner"))!=a.id||Read(at,"Reason").ToString()!="Create"||
         Math.Abs(Convert.ToDouble(Read(at,"X"))-center.x)>16)continue;
      productUntil=Math.Max(productUntil,Convert.ToDouble(Read(sign,"Start"))+Convert.ToDouble(Read(sign,"Duration")));
    }
   }
   Config.paused=false;int frames=0;''').replace(
        '||!(bool)Read(spell,"Ended"))&&frames++<420){',
        '||map.getCurWorldTime()<productUntil||!(bool)Read(spell,"Ended"))&&frames++<540){\n    if(frames%3==1)FollowProduct();').replace(
        'var row=new{sample,words,scale,','var row=new{product=productUntil-began,sample,words,scale,')


def company(k,src):
    if k not in ('summoning','necromancy'):return src
    # 旧试场先放敌人，刚唤出的生灵会在招式发动前先扑出去，有时已把敌人推离原位。
    # 在场外等召唤结束，待双方按同一站位入镜后交还控制。敌人的血量和施法者的消耗保持真实值。
    src=src.replace('Actor guest=null;', 'Actor guest=null,boundBody=null;')
    src=src.replace('bool raised=ActiveAbilityService.TryUse(person,pact,', '''
          Lay(b,center+Vector2.right*34);
          bool raised=ActiveAbilityService.TryUse(person,pact,''')
    src=src.replace('guest=map.units.get((long)Read(soul,"ActorId"));','''guest=map.units.get((long)Read(soul,"ActorId"));
          Check(guest!=null&&guest.isAlive(),"唤灵未还");
          boundBody=guest;''')
    src=src.replace('  var feet=a.current_position-center;', '''
  float[] guestStart=null;
  if(boundBody!=null){
     Lay(b,aim);
     var home=origin+Vector2.right*2.48f;
     boundBody.stopForce();boundBody.stopMovement();
     boundBody.setCurrentTilePosition(map.GetTile(Mathf.FloorToInt(home.x),Mathf.FloorToInt(home.y)));
     boundBody.current_position=home;
     boundBody.setCurrentTile(map.GetTile(Mathf.FloorToInt(home.x),Mathf.FloorToInt(home.y)));
     boundBody.updatePos();
     var startOf=boundBody.current_position-center;
     guestStart=new[]{startOf.x,startOf.y};
  }
  var feet=a.current_position-center;''')
    return src.replace('practiced,setup=new[]{feet.x,feet.y,targetFeet.x,targetFeet.y,directed.x,directed.y}', 'practiced,guestStart,setup=new[]{feet.x,feet.y,targetFeet.x,targetFeet.y,directed.x,directed.y}')
