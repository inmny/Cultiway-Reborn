  // 入门门槛先走游戏自己的授课。拒绝入册后不向空白句柄发出出招指令。
  int actualTier=__LEVEL__;
  Check(actualTier==tier,"试招身份 "+a.id+" 等级 "+actualTier+" 应为 "+tier);
  string deny=null;
  string subject=basis;
  float originalEnergy=Energy(person,i);
  __TRAIN__
  if(deny!=null){
    var lossOfEnergy=originalEnergy-Energy(person,i);
    Check(Mathf.Abs(lossOfEnergy)<.001f,"未入门已经扣费 "+id);
    var atFrame=frameNo;double rejectedTime=map.getCurWorldTime();
    Config.paused=false;
    while(map.getCurWorldTime()-rejectedTime<1.49&&frameNo-atFrame<30){
      await Game.NextFrame();
      if(capture&&map.getCurWorldTime()-rejectedTime>=(frameNo-atFrame)*.05)Collect();
    }
    Config.paused=true;
    films.Add(new{sample,words,scale,school,slot,tier,id,basis,practiced=actualTier,gate="Unlearned",blocked=deny,subject,title=Heading(id),weight=0,paid=lossOfEnergy,net=lossOfEnergy,loss=0,self=0,start=atFrame,frameNo,elapsed=map.getCurWorldTime()-rejectedTime,ended=true,marks=Array.Empty<object>()});
    FileOf("proof",films);
    Ready(a,center-Vector2.right*46);Ready(b,center+Vector2.right*45);
    continue;
  }
