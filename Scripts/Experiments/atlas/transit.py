"""脚本把施术者带到门边，只观察正式的通行与关门。"""
import subprocess,sys
s=subprocess.check_output([sys.executable,'Scripts/Experiments/atlas/follow.py','0','0','1'],text=True)
s=s.replace('int k=0,frames=', 'bool entered=false;float closest=100;int k=0,frames=')
s=s.replace('   if(map.getCurWorldTime()-began>=(frameNo-start)*.05)Collect();\n  }\n  Config.paused=true;Cultiway.', '''   if(!entered && frameNo-start>=33){
    Ready(a,origin+axis*1.8f);
    entered=true;
   }
   if(entered)closest=Mathf.Min(closest,Vector2.Distance(end,a.current_position));
   if(map.getCurWorldTime()-began>=(frameNo-start)*.05)Collect();
  }
  Config.paused=true;Cultiway.''')
s=s.replace('var row=new{n,shot=n,','var row=new{n,shot=n,entered,closest,')
s=s.replace('Check(ended,"未收势','Check(ended&&entered&&closest<.8f,"未抵达或未收势')
print(s)
