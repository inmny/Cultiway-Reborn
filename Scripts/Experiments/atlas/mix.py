import subprocess,sys
s=subprocess.check_output([sys.executable,'Scripts/Experiments/atlas/angles.py','0',sys.argv[1],sys.argv[2]],text=True)
s=s.replace('int n=extra?12+shot%2:shot;','int n=shot==10?12:9;')
s=s.replace('int tier=2;', '''int tier=shot<5?shot:2;
  string[] extras=shot switch{
   5=>new[]{"gather_force_deep"},
   6=>new[]{"flank_flight","orbit_release_deep"},
   7=>new[]{"scale_growth","sky_fall"},
   8=>new[]{"arc","scale_divide"},
   9=>new[]{"dive_flight"},
   _=>null
  };
  if(extras!=null)skill=ComposeArt(new{Rules=3,Basis=skill,Affixes=extras});''')
s=s.replace('var row=new{n,shot=n,','var row=new{n,shot,extras,')
s=s.replace('while((frameNo-start<frames','while((frameNo-start<frames').replace('   if(map.getCurWorldTime()-began>=(frameNo-start)*.05)Collect();\n  }\n  Config.paused=true;Cultiway.','''   if(n==12&&frameNo-start==13)Ready(wolf,end+Vector2.up*1.6f);
   if(map.getCurWorldTime()-began>=(frameNo-start)*.05)Collect();
  }
  Config.paused=true;Cultiway.''')
print(s)
