// Synthetic browser fixture only. Not included in the plugin package.
(() => {
  const calls=[];
  const query=new URLSearchParams(location.search),rowCount=query.has('perf')?600:80;
  let snapshotPolls=0,fullTables=0,mutations=0,hiddenOverviewMutations=0,resetAt=performance.now(),removedRows=0,wireBytes=0,deltaTables=0,uiReadyCount=0;
  let skillRevision=0,lastSkillRevision='';
  const skillVersions=new Map();
  const hostState={isOpen:true,isHidden:query.has('warm'),isVisible:!query.has('warm')},hostListeners=new Set();
  const skills=Array.from({length:rowCount},(_,i)=>({action:{id:900001+i,actionType:1,nameZh:['流光回旋','花雨散落','星屑涟漪','薄暮之环','月色回响','以太波动'][i%6]+(i>5?` · ${i+1}`:''),
    castType:[13,2,12,10][i%4],effectRangeRaw:35,xAxisModifierRaw:10,shape:{shape:['扇形','圆形','矩形','月环'][i%4],length:i%4===2?40:null,width:i%4===2?10:null,radius:i%4===2?null:20,innerRadius:i%4===3?5:null,angleDegrees:i%4===0?90:null,basis:'合成界面测试数据'}},casts:3+i%4,effectPackets:3+i%4,lengthCandidates:i%4===2?[40]:[],widthCandidates:i%4===2?[10]:[],radiusCandidates:i%4===2?[]:[20]}));
  const events=Array.from({length:rowCount},(_,i)=>({sequence:2468-i,segment:1,replayMs:163500-i*700,
    type:['ActionEffect','StartCasting','Tether','TargetIcon','EnvControl','StatusAddObserved'][i%6],
    action:i%6<2?skills[i%skills.length].action:null,id:i%6===2?207:i%6===3?101:null,sourceId:'NPC_TEST',targetId:i%6===2?'NPC_TEST_2':'Player_01',
    note:i%6===4?'合成盘面激活信号':'合成机制线索',environment:i%6===4?{index:2,eventId:900301,state:1,timelineIndex:2}:null}));
  const data={version:'0.1.0.21',status:'就绪 · 界面预览使用合成数据',draftStatus:'可使用当前记录或选择保存的记录生成草稿。',defaultTitle:'合成副本',sessionLabel:'合成副本',isRecording:false,canClear:true,lastDirectory:'C:/DrawPre/SyntheticRecording',
    playback:{inReplay:true,replayMs:163500,paused:false,speed:1,title:'合成回放 · 界面预览'},
    counts:{events:2468,skills:rowCount,entities:46,live:12,dropped:0,failures:0,nativeFailures:0,draftSkills:rowCount,eobjs:3,mechanics:18},
    settings:{autoStartReplay:false,recordPositions:true,recordStatuses:true,positionIntervalMs:200,exportDirectory:''}};
  if(query.has('active'))data.isRecording=true;
  const helpers=[{dataId:900201,name:'星屑 Helper',roles:['技能/范围结算来源'],actionIds:[900001,900002],relatedRangeIds:[900001,900002],tetherIds:[],relationSamples:6,evidence:'合成：直接来源与危险范围关联。'},
    {dataId:900202,name:'交换 Helper',roles:['环境危险区交换/连线前置信号'],actionIds:[],relatedRangeIds:[900003],tetherIds:[207],relationSamples:2,evidence:'合成：双方DataId、位置与连线共同对应后续危险格。'}];
  const eobjs=[{object:{dataId:900301,name:'以太结晶',layoutId:70001,eventState:2},states:[1,2],instances:4,ranges:[{action:{id:900005,nameZh:'月色回响'},association:'来源实体直接关联',directAssociation:true}]}];
  window.__drawpreCalls=calls;window.__drawpreMock=data;
  window.dalamud={window:{getSnapshot:()=>({...hostState}),subscribe:fn=>{hostListeners.add(fn);return()=>hostListeners.delete(fn);}},invoke:async(command,payload={})=>{
    calls.push({command,payload});
    const name=command.replace('drawpre.','');
    if(name==='uiReady'){uiReadyCount++;return {ok:true,data:{ready:true}};}
    if(name==='close'){
      hostState.isHidden=true;hostState.isVisible=false;
      for(const fn of hostListeners)fn({...hostState});
      return {ok:true,data:null};
    }
    if(name==='snapshot'){
      snapshotPolls++;
      if(query.has('active')&&data.isRecording){
        skills[0].effectPackets++;skillRevision++;data.counts.events++;data.playback.replayMs+=1000;
      }
      const conditional=['skills','events','mechanics','helpers','eobjs'].includes(payload.page);
      const dataRevision=conditional?`${payload.page}:synthetic:${payload.page==='skills'?skillRevision:data.counts.events}`:'';
      const dataUnchanged=conditional&&payload.dataRevision===dataRevision;
      let dataDelta=false,table=dataUnchanged?null:payload.page==='skills'?skills:payload.page==='events'||payload.page==='mechanics'?events:payload.page==='helpers'?helpers:payload.page==='eobjs'?eobjs:payload.page==='interfaces'?[{name:'StartCasting',state:'已启用'},{name:'Helper即时快照',state:'已启用：原生事件即时位置'}]:null;
      if(payload.page==='skills'&&!dataUnchanged){
        dataDelta=!!payload.acceptDelta&&!!payload.dataRevision&&payload.dataRevision===lastSkillRevision;
        if(!dataDelta)skillVersions.clear();
        table=skills.filter(s=>!dataDelta||skillVersions.get(s.action.id)!==s.casts+s.effectPackets);
        for(const s of skills)skillVersions.set(s.action.id,s.casts+s.effectPackets);
        lastSkillRevision=dataRevision;
      }
      if(conditional&&!dataUnchanged){if(dataDelta)deltaTables++;else fullTables++;}
      const response={ok:true,data:{...data,page:payload.page,dataRevision,dataUnchanged,dataDelta,deltaBaseRevision:dataDelta?payload.dataRevision:null,
        recent:payload.page==='overview'?events.slice(0,6).map(e=>({...e,name:e.action?.nameZh??e.note})):null,data:table}};
      const json=JSON.stringify(response);wireBytes+=new TextEncoder().encode(json).byteLength;
      return JSON.parse(json);
    }
    if(name==='start'){data.isRecording=true;data.canClear=true;data.lastDirectory='C:/DrawPre/SyntheticRecording';data.status=`记录中：${payload.text}`;}
    if(name==='stop'){data.isRecording=false;data.status='已保存：C:/DrawPre/SyntheticRecording';}
    if(name==='clear'){
      data.isRecording=false;data.canClear=false;data.lastDirectory='';
      data.status='当前记录已清空；已写入文件保留，可重新开始记录';data.draftStatus='当前记录已清空，可重新记录或选择历史文件生成草稿';
      for(const key of Object.keys(data.counts))data.counts[key]=0;
      skills.length=events.length=helpers.length=eobjs.length=0;skillRevision++;lastSkillRevision='';skillVersions.clear();
    }
    if(name==='mark'){data.counts.events++;data.status='合成标记已添加';}
    if(name==='draft')data.draftStatus='已生成 80 个技能入口，其中 9 个有基础绘制候选：C:/DrawPre/SyntheticRecording/KdyDrafts/Example.cs';
    if(name==='settings')data.settings={...payload.settings};
    if(name==='recordings')return {ok:true,data:[{name:'合成记录 · 仅供UI检查',path:'C:/DrawPre/SyntheticRecording',saved:true}]};
    if(name==='detail')return {ok:true,data:{...events.find(e=>e.sequence===payload.sequence),rawParameters:{synthetic:true,note:'仅在点击详情时读取完整事件'}}};
    if(name==='skillDetail')return {ok:true,data:skills.find(s=>s.action.id===payload.actionId&&s.action.actionType===payload.actionType)};
    return {ok:true,data:{accepted:true,status:data.status,draftStatus:data.draftStatus}};
  }};
  document.addEventListener('DOMContentLoaded',()=>{
    document.querySelector('.brand-caption').textContent='界面预览 · 合成数据';
    if(query.has('perf')){
      const panel=document.createElement('div');panel.id='perf-panel';panel.setAttribute('data-dalamud-no-drag','');
      panel.style.cssText='position:fixed;bottom:36px;left:205px;z-index:1000;background:#fff9df;color:#342738;border:2px solid #5b3a5e;border-radius:8px;padding:7px 10px;font:11px monospace';
      panel.innerHTML='<output id="perf-output"></output> <button id="perf-reset" type="button">重置统计</button> <button id="perf-hide" type="button">隐藏窗口（合成）</button> <button id="perf-move" type="button">模拟窗口位置通知</button>';
      document.body.append(panel);
      const observer=new MutationObserver(records=>{
        mutations+=records.length;
        for(const r of records)for(const node of r.removedNodes){
          if(node.nodeType===1)removedRows+=(node.tagName==='TR'?1:0)+(node.querySelectorAll?.('tr').length??0);
        }
        hiddenOverviewMutations+=records.filter(r=>document.querySelector('#page-overview').hidden&&r.target instanceof Element&&r.target.closest('#page-overview')).length;
      });
      observer.observe(document.querySelector('.app-shell'),{subtree:true,childList:true,characterData:true,attributes:true});
      panel.querySelector('#perf-reset').addEventListener('click',()=>{snapshotPolls=fullTables=mutations=hiddenOverviewMutations=removedRows=wireBytes=deltaTables=0;resetAt=performance.now();});
      panel.querySelector('#perf-hide').addEventListener('click',event=>{
        hostState.isHidden=!hostState.isHidden;hostState.isVisible=!hostState.isHidden;
        event.target.textContent=hostState.isHidden?'显示窗口（合成）':'隐藏窗口（合成）';
        for(const fn of hostListeners)fn({...hostState});
      });
      panel.querySelector('#perf-move').addEventListener('click',()=>{
        for(let i=0;i<100;i++)for(const fn of hostListeners)fn({...hostState,position:{x:i,y:i}});
      });
      const syncHiddenButton=()=>{panel.querySelector('#perf-hide').textContent=hostState.isHidden?'显示窗口（合成）':'隐藏窗口（合成）';};
      hostListeners.add(syncHiddenButton);syncHiddenButton();
      setInterval(()=>{
        const filters=[...document.querySelectorAll('.app-shell,.titlebar,.sidebar,.moe-card,.app-footer,.detail-backdrop,.detail-drawer')].filter(el=>getComputedStyle(el).backdropFilter!=='none').length;
        const animations=document.getAnimations().filter(a=>a.playState==='running'&&a.effect?.getTiming().iterations===Infinity).length;
        const nativeRegions=document.querySelectorAll('[data-dalamud-material],[data-dalamud-blur]').length;
        panel.querySelector('output').textContent=`${((performance.now()-resetAt)/1000).toFixed(1)}秒 | 预热完成 ${uiReadyCount} | 快照 ${snapshotPolls} | 全表 ${fullTables}/增量 ${deltaTables} | 传输 ${(wireBytes/1024).toFixed(1)}KB | 移除行 ${removedRows} | DOM ${mutations} | CSS模糊 ${filters} | 原生模糊 ${nativeRegions} | 动画 ${animations}`;
      },500);
    }
  });
})();
