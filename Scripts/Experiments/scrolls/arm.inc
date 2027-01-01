    int realRank=owner.GetCultisys<Knight>().level;
    Check(realRank==tier,"骑士修为改动 "+realRank);
    string[] words=changes.Length==0?Array.Empty<string>():changes.Split(',');
    float view=tall?5.78f:5.32f;
    float rise=tall?1.61f:.92f;
    if(prepared||slot.StartsWith("form")){
      if(firstLevel>=7||slot.StartsWith("form")){view=10.91f;rise=2.14f;}
      else {view=7.71f;rise=1.17f;}
    }
    if(slot.StartsWith("form")){
       (view,rise)=school switch{
         "knshield"=>(13.67f,.87f),"knmaul"=>(6.39f,1.01f),"knpike"=>(7.32f,1.37f),
         "knaxe"=>(7.98f,1.39f),"knbow"=>(8.11f,1.79f),_=>(9.77f,1.32f)};
    }
    // 后招可能向两翼放满。原式、重制及各段位保持同一个机位，站位仍依实际首触距离。
    if(school=="knpike" && (!prepared || basis=="v4.pike_ranks")){view=10.73f;rise=.68f;}
    if(basis=="v4.edge_light" || (school=="knblade"&&slot.StartsWith("form"))){view=10.89f;rise=.64f;}
    if(school=="knmaul"&&(!prepared&&sample is 0 or 7 or 8 || slot.StartsWith("form"))){view=9.94f;rise=1.19f;}
    if(school=="knaxe"&&!prepared&&sample is 2 or 8){view=8.31f;rise=1.77f;}
    if(school=="knshield"&&sample is 5 or 6){view=8.67f;rise=1.62f;}
    lookAt=center+Vector2.up*rise;lens=view;Lock(camera);
    if(tier<firstLevel){
      var handles=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(owner,handles);
      Check(!handles.Any(h=>h.EntryId==key),"段位未到已有招式 "+title);
      var reserved=owner.GetCultisys<Knight>().vigor;
      Hold(target,spot);Ready(actor,home);actor.makeWait(12f);actor.attack_timer=999;
      await Frames(3);
      int from=frameNo;double begin=map.getCurWorldTime();
      Config.paused=false;
      while(frameNo-from<28&&map.getCurWorldTime()-begin<1.39){
          await Game.NextFrame();
          if(map.getCurWorldTime()-begin>=(frameNo-from)*.05)Collect();
      }
      Config.paused=true;
      var charge=reserved-owner.GetCultisys<Knight>().vigor;
      Check(charge<=.001f,"未授之术消耗斗气");
      films.Add(new{school,slot,tier,practiced=realRank,id,basis,title,kind,x,y,sample,words,camera=lens,rise,firstLevel,
       paid=0f,net=charge,accepted=false,blocked="段位未到",gate="Unlearned",start=from,frameNo,elapsed=map.getCurWorldTime()-begin,ended=true,marks=Array.Empty<object>()});
      FileOf("proof",films);
      Park(actor,false);Park(target,true);
      continue;
    }
    if(!string.IsNullOrEmpty(design)){
      if(prepared){
        var arrangement=Newtonsoft.Json.Linq.JObject.Parse(design).ToObject(T(V4+"SpellV4Design"));
        Static(V4+"SpellV4Creations","Restore",arrangement);
        id=(string)Call(arrangement,"Identity");Learn(owner,id);
      }
      else id=Weave(owner,design);
    }
