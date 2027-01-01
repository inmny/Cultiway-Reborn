import subprocess,sys
s=subprocess.check_output([sys.executable,'Scripts/Experiments/atlas/angles.py',sys.argv[1],sys.argv[2],sys.argv[3]],text=True)
a=s.index('var keys=new[]{"earth_spike"')
b=s.index('try{',a)
s=s[:a]+'''var keys=new[]{"ally_portal","spirit_summon","dawn_chime","shadow_pounce","brush_step","flare_crack","foam_tide","spirit_blade"};
var gaps=new[]{7.2f,5f,2.35f,3.8f,2.15f,3.05f,3.3f,5f};
'''+s[b:]
s=s.replace('n==4||n==5?Student(n,tier):n==7?Student(2,tier):','').replace('n==1||n>=12?wolf:null','null').replace('Stay(wolf,n==3?origin+axis*5.3f:end);','Stay(wolf,n<2?end+Vector2.up*3:end);').replace('int k=0,frames=tier==4?66:n==4||n==5?63:51;', 'int k=0,frames=n==0?161:51;')
s=s.replace('var cast=Flying().Cast<object>().Single(x=>Read(x,"Caster")==a);','var cast=Flying().Cast<object>().First(x=>Read(x,"Caster")==a);')
print(s)
