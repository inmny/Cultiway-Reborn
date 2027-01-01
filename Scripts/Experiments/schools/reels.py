"""从实机领到的原术清单生成逐格输入。每组同一施法源、镜头、依托与受体，分别变化修为和词条。"""
import json
from pathlib import Path
from films import overview,read

def variants(r):
    options=r['traits']
    a=next((x for x in ['cross_strokes','return_front','hold_ground','sweep_arc','flank_flight','scale_store','scale_growth'] if x in options),'swift_hand')
    b=next((x for x in ['extend_front','answer_beats','pierce_on_damage','scale_intake','gather_force'] if x in options),'gather_force')
    return [sorted(set([a,'swift_hand'])),sorted(set([b,'full_breath']))]

def reel(tag,lib,folder):
    _,k,j,*more=tag.split('-')
    stage=overview()[k][0]
    records=read(folder/'catalog/all.json')
    source=lib(f'b{stage}-tier-{k}')
    sequence=[]
    for i in [int(j),*map(int,more)]:
        basis=records['volumes'][k]['lessons'][i]
        r=records['originals'][basis]
        zoom=4.15 if r['range']<=3 or r['kind']=='Strike' else 5.95
        if r['body']=='BeatShape' and r['kind']=='Surface':zoom=7.3
        if basis in ('v4.flying_blade','v4.sword_prison','v4.settle_board','v4.play_stone','v4.giant_stride'):zoom=6.88
        for n in range(7):
            spec=[] if n<5 else variants(r)[n-5]
            sequence.append(f"{k}/{basis}/{n if n<5 else 2}/{n}/{zoom}/"+','.join(spec))
    a=source.index(' foreach(var item in new string[]{',source.index('if(capture){lens='))
    b=source.index('  string[] fields=',a)
    source=source[:a]+' foreach(var item in new string[]{'+','.join(map(json.dumps,sequence))+'}){\n'+source[b:]
    source=source.replace('  var definition=members[basis];','''  var definition=members[basis];
  int sample=int.Parse(fields[3]);
  string[] words=fields[5].Length==0?Array.Empty<string>():fields[5].Split(',');
  float scale=float.Parse(fields[4],System.Globalization.CultureInfo.InvariantCulture);
  origin=center-Vector2.right*(scale<5?.95f:3.6f);
  aim=center+Vector2.right*(scale<5?.74f:2.5f);
  if(scale!=lens){lens=scale;Lock(camera);}
''')
    a=source.index('  if(slot=="tier")Initiate(person')
    b=source.index('  var handle=ResolveMove(person,id);',a)
    source=source[:a]+'''  Learn(person,basis);
  if(words.Length>0){
    id=ComposeArt(new{Rules=3,Basis=basis,Affixes=words});
    Learn(person,id);
  }
  Check(Learned(person).Contains(id),"未学得 "+basis+" "+sample);
'''+source[b:]
    source=source.replace('school,slot,tier,id,basis,','sample,words,school,slot,tier,id,basis,').replace('duration=4.85','duration=1.45')
    return prepare(source)

def prepare(source):
    # 往后各卷复拍也需要相同的剑、来箭、阵位和借力条件。
    source=source.replace('if(block || basis=="v4.flying_blade")','if(block || basis=="v4.sword_guard")')
    source=source.replace('if(block) {Stay','if(block || basis=="v4.sword_guard") {Stay')
    source=source.replace('new Vector2(-8.15f,1.02f)','new Vector2(-6.45f,.28f)')
    source=source.replace('if(basis=="v4.play_stone")', 'if(basis=="v4.play_stone"||basis=="v4.settle_board")')
    source=source.replace('  int start=frameNo,','''  if(basis=="v4.refine_meal") person.GetCultisys<Xian>().wakan=30;
  int start=frameNo,''')
    source=source.replace('   FileOf("proof",films);','''   FileOf("proof",films);
   if(basis=="v4.eat_hill")GroundAt(2).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);''')
    source=source.replace('if(block || basis=="v4.sword_guard") {Stay','if(block) {Stay')
    source=source.replace('  ActorExtend archer=null;',"""
  if(basis=="v4.sword_guard"){ Stay(a,center-Vector2.right*1.25f);point=center+Vector2.right*.79f;Stay(b,point); }
  if(basis=="v4.sunder_heart")person.SetArtifactLocked(person.GetOperatingArtifacts().Single(),false);
  if(basis=="v4.back_blade"){point=origin+Vector2.right*1.33f;Stay(b,origin-Vector2.right*1.02f);}
  if(basis=="v4.rock_palm"){point=origin+Vector2.right*2.35f;Stay(b,point);}
  ActorExtend archer=null;""")
    # 阵边随实际供力放大，弃子须点真实的子。远近镜头和其他人的位置不变。
    source=source.replace('point=aim+new Vector2(1.49f,1.49f);',"""
          var active=Flying().Cast<object>().First(x=>(string)Read(x,"Definition")=="v4.settle_board"&&Read(x,"Caster")==a);
          var unitPart=((IEnumerable)Read(Read(active,"runner"),"Parts")).Cast<object>().First();
          var deployed=Read(Read(unitPart,"Recipe"),"Shape");
          var side=deployed.GetType().GetMethod("Edge",F).GetParameters().Length==2?
             Call(deployed,"Edge",unitPart,0):
             Call(deployed,"Edge",unitPart,0,Read(Call(active,"ReadPulse",0),"Count"));
          point=(Vector3)Read(side,"Centre");""")
    source=source.replace('  if(near){','  if(basis=="v4.close_road")point=origin+Vector2.up*2.15f+Vector2.right*.73f;\n  if(near){')
    source=source.replace('if(block || basis=="v4.sword_guard"){','if(block || basis=="v4.sword_guard"||basis=="v4.close_road"){')
    source=source.replace('center+(block?', 'center+(basis=="v4.close_road"?new Vector2(-2.04f,4.59f):block?')
    source=source.replace('>(block?.35:.19)', '>(basis=="v4.close_road"?.65:block?.35:.19)')
    source=source.replace('a.current_position+(block?', 'a.current_position+(block||basis=="v4.close_road"?')
    return source
