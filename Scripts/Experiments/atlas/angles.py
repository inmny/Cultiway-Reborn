import sys
from pathlib import Path
sys.path.insert(0,str(Path('Scripts/Experiments/omens').resolve()))
import verify
a=int(sys.argv[1]);i=int(sys.argv[2]);j=int(sys.argv[3])
body=Path('Scripts/Experiments/omens/horizon.script').read_text().strip()
base=verify.script("horizon").split(body)[0]
body=body[:body.index('var keys=')]+'''var keys=new[]{"earth_spike","iron_hammer","sand_jaws","wind_step","play_stone","brush_tiger","bramble_grove","rift","well_prison","tide_arrow","yesterday","frost_bank","homing_volley","water_lash"};
var gaps=new[]{5f,1.8f,2.75f,2.15f,5f,5f,5f,5f,5f,6.1f,5f,5f,6.1f,2.8f};
'''+body[body.index('try{'):]
body=body.replace('direction=0,first=0,limit=12',f'direction={a},first={i},limit={j}').replace('int tier=n>=10?4:2;', 'int tier=2;').replace('float gap=n==13?1.07f:n>=7&&n<=9?3.28f:6.1f;','float gap=gaps[n];').replace('n==11?Student(2,tier):','n==4||n==5?Student(n,tier):n==7?Student(2,tier):').replace('if(n==12){ReadBook','if(n==-1){ReadBook').replace('Stay(wolf,end);','Stay(wolf,n==3?origin+axis*5.3f:end);').replace('n==13?wolf:null','n==1||n>=12?wolf:null').replace('var tape=Cultiway.Content.Visuals.PixelFx.PixelFxExport.Begin(skill,20,10,dir,new{direction,tier,n});','var tape="";')
body=body[:body.index('  var eventsList=')]+'''  var marks=((System.Collections.IEnumerable)Read(cast,"Facts")).Cast<object>().Select(x=>(string)Read(x,"Phase")).ToArray();
'''+body[body.index('  bool ended='):]
print((base+'try{\n'+body+'\n}catch(Exception ex){return new{error=ex.ToString(),dir};}').replace('1280,720','768,432').replace('EncodeToPNG(shot)','EncodeToJPG(shot,95)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"'))
