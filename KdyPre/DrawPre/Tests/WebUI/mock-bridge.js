// Synthetic browser fixture only. Not included in the plugin package.
(() => {
  const calls=[];
  const skills=Array.from({length:80},(_,i)=>({action:{id:900001+i,actionType:1,nameZh:['流光回旋','花雨散落','星屑涟漪','薄暮之环','月色回响','以太波动'][i%6]+(i>5?` · ${i+1}`:''),
    castType:[13,2,12,10][i%4],effectRangeRaw:35,xAxisModifierRaw:10,shape:{shape:['扇形','圆形','矩形','月环'][i%4],length:i%4===2?40:null,width:i%4===2?10:null,radius:i%4===2?null:20,innerRadius:i%4===3?5:null,angleDegrees:i%4===0?90:null,basis:'合成界面测试数据'}},casts:3+i%4,effectPackets:3+i%4,lengthCandidates:i%4===2?[40]:[],widthCandidates:i%4===2?[10]:[],radiusCandidates:i%4===2?[]:[20]}));
  const events=Array.from({length:80},(_,i)=>({sequence:2468-i,segment:1,replayMs:163500-i*700,
    type:['ActionEffect','StartCasting','Tether','TargetIcon','EnvControl','StatusAddObserved'][i%6],
    action:i%6<2?skills[i%skills.length].action:null,id:i%6===2?207:i%6===3?101:null,sourceId:'NPC_TEST',targetId:i%6===2?'NPC_TEST_2':'Player_01',
    note:i%6===4?'合成盘面激活信号':'合成机制线索',environment:i%6===4?{index:2,eventId:900301,state:1,timelineIndex:2}:null}));
  const data={version:'0.1.0.12',status:'就绪 · 界面预览使用合成数据',draftStatus:'可使用当前记录或选择保存的记录生成草稿。',isRecording:false,lastDirectory:'C:/DrawPre/SyntheticRecording',
    playback:{inReplay:true,replayMs:163500,paused:false,speed:1,title:'合成回放 · 界面预览'},
    counts:{events:2468,skills:80,entities:46,live:12,dropped:0,failures:0,nativeFailures:0,draftSkills:80,eobjs:3,mechanics:18},
    settings:{autoStartReplay:false,recordPositions:true,recordStatuses:true,positionIntervalMs:200,exportDirectory:''}};
  const helpers=[{dataId:900201,name:'星屑 Helper',roles:['技能/范围结算来源'],actionIds:[900001,900002],relatedRangeIds:[900001,900002],tetherIds:[],relationSamples:6,evidence:'合成：直接来源与危险范围关联。'},
    {dataId:900202,name:'交换 Helper',roles:['环境危险区交换/连线前置信号'],actionIds:[],relatedRangeIds:[900003],tetherIds:[207],relationSamples:2,evidence:'合成：双方DataId、位置与连线共同对应后续危险格。'}];
  const eobjs=[{object:{dataId:900301,name:'以太结晶',layoutId:70001,eventState:2},states:[1,2],instances:4,ranges:[{action:{id:900005,nameZh:'月色回响'},association:'来源实体直接关联',directAssociation:true}]}];
  window.__drawpreCalls=calls;window.__drawpreMock=data;
  window.dalamud={invoke:async(command,payload={})=>{
    calls.push({command,payload});
    const name=command.replace('drawpre.','');
    if(name==='snapshot')return {ok:true,data:{...data,page:payload.page,recent:events.slice(0,6).map(e=>({...e,name:e.action?.nameZh??e.note})),data:
      payload.page==='skills'?skills:payload.page==='events'||payload.page==='mechanics'?events:payload.page==='helpers'?helpers:payload.page==='eobjs'?eobjs:payload.page==='interfaces'?[{name:'StartCasting',state:'已启用'},{name:'Helper即时快照',state:'已启用：原生事件即时位置'}]:null}};
    if(name==='start'){data.isRecording=true;data.status=`记录中：${payload.text}`;}
    if(name==='stop'){data.isRecording=false;data.status='已保存：C:/DrawPre/SyntheticRecording';}
    if(name==='mark'){data.counts.events++;data.status='合成标记已添加';}
    if(name==='draft')data.draftStatus='已生成 80 个技能入口，其中 9 个有基础绘制候选：C:/DrawPre/SyntheticRecording/KdyDrafts/Example.cs';
    if(name==='settings')data.settings={...payload.settings};
    if(name==='recordings')return {ok:true,data:[{name:'合成记录 · 仅供UI检查',path:'C:/DrawPre/SyntheticRecording',saved:true}]};
    if(name==='detail')return {ok:true,data:{...events.find(e=>e.sequence===payload.sequence),rawParameters:{synthetic:true,note:'仅在点击详情时读取完整事件'}}};
    return {ok:true,data:{accepted:true,status:data.status,draftStatus:data.draftStatus}};
  }};
  document.addEventListener('DOMContentLoaded',()=>{
    document.querySelector('.brand-caption').textContent='界面预览 · 合成数据';
  });
})();
