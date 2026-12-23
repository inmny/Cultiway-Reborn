/** 独立灵臂的动作、掌指挂点和接触权重。 */
import * as T from 'three';
import {part,write,motion,structure} from './form_export.mjs';
import {controlsFromPoints,blendWeights,rotation,phaseValue,implicitParts,influences} from './form_skeleton.mjs';

/** 连续体积的制作输入，部位归属只用于切分语义，不改变共同表面。 */
const volume=(Group,Center,Radius)=>({Group,Center,Radius});
const smooth=(value,a,b)=>T.MathUtils.smoothstep(value,a,b);
/** 根据控制点高度在同一躯干内连续混合，不随部件名称更换权重算法。 */
function heightWeights(z,indices,heights) {
  if(z<=heights[0])return [[indices[0],1]];
  for(let i=0;i<heights.length-1;i++)if(z<=heights[i+1]) {
    const t=(z-heights[i])/(heights[i+1]-heights[i]);return [[indices[i],1-t],[indices[i+1],t]];
  }
  return [[indices.at(-1),1]];
}

/** 有独立指节的连续灵臂，掌、指尖挂点和作用端点都用相同表面权重。 */
function makeArm() {
  const fingers=[['little',-.135,.28,.031],['ring',-.045,.35,.034],['middle',.045,.40,.035],['index',.135,.34,.033],['thumb',.26,.23,.052]];
  const entries=[['upper',null,[0,0,2.05]],['lower','upper',[0,0,1.1]],['wrist','lower',[0,0,.26]]];
  const components=[volume(0,[0,0,1.66],[.18,.20,.56]),volume(1,[0,0,.69],[.135,.14,.52]),volume(2,[0,0,.11],[.205,.09,.19])];
  const segments=[];
  fingers.forEach(([id,x,length,radius],i)=> {
    const a=[x,0,id==='thumb'?.04:-.015],b=[x,0,-length*.5],c=[x,0,-length];
    if(id==='thumb'){b[0]+=.025;c[0]+=.05;}
    entries.push([id+'_base','wrist',a],[id+'_tip',id+'_base',b]);segments.push([a,b,c]);
    components.push(volume(3+i,[(a[0]+c[0])*.5,0,(a[2]+c[2])*.5],[radius,id==='thumb'?.06:.043,(a[2]-c[2])*.5+radius]));
    if(id==='thumb')components.push(volume(3+i,[a[0]-.03,0,a[2]],[.085,.065,.115]));
  });
  const controls=controlsFromPoints(entries);
  function weights(p) {
    if(p.z>.12&&Math.abs(p.x)<.205) return blendWeights(heightWeights(p.z,[2,1,0],[.26,1.1,2.05]));
    let nearest=0,distance=Infinity;
    segments.forEach(([a,,c],i)=>{const d=Math.abs(p.x-(a[0]+c[0])*.5);if(d<distance){distance=d;nearest=i;}});
    const [a,b]=segments[nearest],finger=nearest===4?smooth(p.x,.15,.245):1-smooth(p.z,-.015,.14);
    const second=1-smooth(p.z,b[2]-.05,b[2]+.05);
    return blendWeights([[2,1-finger],[3+nearest*2,finger*(1-second)],[4+nearest*2,finger*second]]);
  }
  const groups=['upper_arm','forearm','palm',...fingers.map(f=>'finger_'+f[0])].map(Id=>({Id}));
  const parts=implicitParts(components,groups,[-.5,-.34,-.55],[.65,.34,2.5],80,weights,.028);
  const bind=p=>influences(p,weights,controls),anchors=[{Id:'shoulder',Part:0,Position:[0,0,2.05],Direction:[0,0,1],Control:'upper'},
    {Id:'wrist',Part:2,Position:[0,0,.26],Direction:[0,0,1],Control:'wrist'},
    {Id:'palm',Part:2,Position:[0,-.09,.11],Direction:[0,-1,0],Influences:bind([0,-.09,.11])},
    {Id:'grip',Part:2,Position:[0,-.12,-.07],Direction:[1,0,0],Control:'wrist'}];
  const contacts=[];
  function contact(Id,Part,A,B,Radius){contacts.push({Id,Part,A,B,Radius,AInfluences:bind(A),BInfluences:bind(B)});}
  contact('upper',0,[0,0,2.05],[0,0,1.1],.16);contact('lower',1,[0,0,1.1],[0,0,.26],.12);contact('palm',2,[0,0,.20],[0,0,0],.13);
  fingers.forEach(([id,,,radius],i)=> {
    const [a,b,c]=segments[i];contact(id+'_base',3+i,a,b,radius);contact(id+'_tip',3+i,b,c,radius);
    anchors.push({Id:'tip.'+id,Part:3+i,Position:c,Direction:[0,0,-1],Influences:bind(c)});
  });
  const grasp=motion('grasp',2,false,controls,60,(i,p,c)=> {
    const [curl]=phaseValue(p,[[0,[0]],[.35,[72]],[.65,[72]],[1,[0]]]);
    return {rotation:c.Id.endsWith('_base')?rotation(-curl*.85,0,c.Id.startsWith('thumb')?curl*.4:0):c.Id.endsWith('_tip')?rotation(-curl,0,0):[0,0,0,1]};
  },[{Id:'open',At:0},{Id:'closed',At:.7},{Id:'release',At:1.3},{Id:'ready',At:2}]);
  const press=motion('palm_press',1.8,false,controls,60,(i,p,c)=> {
    const [upper,lower]=phaseValue(p,[[0,[0,0]],[.25,[-35,-95]],[.56,[-90,12]],[.65,[-90,12]],[1,[0,0]]]);
    return {rotation:c.Id==='upper'?rotation(upper):c.Id==='lower'?rotation(lower):[0,0,0,1]};
  },[{Id:'gather',At:0},{Id:'contact',At:1.008},{Id:'recover',At:1.17},{Id:'ready',At:1.8}]);
  const roles={upper_arm:['body.upper_arm'],forearm:['body.forearm'],palm:['body.palm']};
  const connections=[['upper_arm','forearm',[0,0,1.1],false],['forearm','palm',[0,0,.26],false]];
  fingers.forEach(([id],i)=>{roles['finger_'+id]=['body.finger','body.finger.'+id];connections.push(['palm','finger_'+id,segments[i][0],false]);});
  write('spirit_arm',parts,anchors,contacts,controls,[grasp,press],false,{Forward:[0,-1,0],Up:[0,0,1]},
    structure('skinned','forms_bodies.mjs','makeArm',{resolution:80,smooth:.028,fingers:fingers.map(f=>f.slice(1))},roles,connections),[],[
      {Id:'grasp',Motion:'grasp',Scale:[.5,3],Rate:[.5,2],Turn:[-60,60],Supports:[],Contacts:[
        {Id:'weapon',Anchor:'grip',PartnerRole:'weapon.grip',From:'closed',Until:'release',Gap:.04,Angle:12,Opposed:false},
        {Id:'handle',Anchor:'grip',PartnerRole:'vessel.handle',From:'closed',Until:'release',Gap:.04,Angle:12,Opposed:false}]},
      {Id:'palm_press',Motion:'palm_press',Scale:[.5,3],Rate:[.5,2],Turn:[-60,60],Supports:[],Contacts:[
        {Id:'palm',Anchor:'palm',PartnerRole:'body.palm',From:'contact',Until:'recover',Gap:.06,Angle:20,Opposed:true}]}]);
}

export function makeBodyForms(){makeArm();}
