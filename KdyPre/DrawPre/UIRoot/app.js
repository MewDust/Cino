import { burst } from './vendor/uimoe/uimoe.js';

const $ = id => document.getElementById(id);
const escape = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const numberFormat=new Intl.NumberFormat('zh-CN',{maximumFractionDigits:3});
const number = value => value == null || !Number.isFinite(Number(value)) ? '—' : numberFormat.format(Number(value));
const time = ms => ms == null || !Number.isFinite(Number(ms)) ? '—' : `${String(Math.floor(ms / 60000)).padStart(2,'0')}:${(ms / 1000 % 60).toFixed(3).padStart(6,'0')}`;
const hex = value => value == null ? '' : `0x${Number(value).toString(16).toUpperCase()}`;
const distinct = (values, fallback) => [...new Set(values?.length ? values : fallback == null ? [] : [fallback])].map(number).join(' / ') || '—';
const icon = path => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${path}</svg>`;
const icons = {
  overview:icon('<rect x="3" y="3" width="7" height="7" rx="2"/><rect x="14" y="3" width="7" height="7" rx="2"/><rect x="3" y="14" width="7" height="7" rx="2"/><path d="M14 17.5h7m-3.5-3.5v7"/>'),
  skills:icon('<path d="m12 3 2.5 6.5L21 12l-6.5 2.5L12 21l-2.5-6.5L3 12l6.5-2.5L12 3Z"/>'),
  helpers:icon('<circle cx="8" cy="8" r="4"/><circle cx="17" cy="16" r="4"/><path d="m10 12 4 2m-7 1-3 4m12-12 3-3"/>'),
  eobjs:icon('<path d="m12 3 8 5v8l-8 5-8-5V8l8-5Zm0 9 8-4m-8 4L4 8m8 4v9"/>'),
  mechanics:icon('<circle cx="7" cy="12" r="4"/><circle cx="17" cy="12" r="4"/><path d="M9 12h6m-3-8v2m0 12v2"/>'),
  events:icon('<path d="M7 4h10v17H7V4Zm3-2h4v4h-4V2Zm0 8h4m-4 4h4m-4 4h2"/>'),
  draft:icon('<path d="M12 4H5a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2h13a2 2 0 0 0 2-2v-7M16 3l5 5m-12 8 4-1L22 6a2 2 0 0 0-4-4l-9 9-1 5Z"/>'),
  settings:icon('<path d="M4 7h16M4 17h16"/><circle cx="9" cy="7" r="3" fill="var(--moe-surface)"/><circle cx="16" cy="17" r="3" fill="var(--moe-surface)"/>'),
  interfaces:icon('<path d="M8 3v5m8-5v5M6 8h12v4a6 6 0 0 1-12 0V8Zm6 10v4"/>'),
};
const pages = {
  overview:['记录概览','OVERVIEW','从回放中收集线索，把机制整理成可继续编辑的绘制草稿。'],
  skills:['技能范围','ACTION LIBRARY','数字 ID、中文名称和几何候选，一目了然。'],
  helpers:['Helper 作用','HELPER NOTES','把实体、连线与实际范围串在一起，保留每一项关联依据。'],
  eobjs:['EObj 范围','EVENT OBJECTS','查看物件状态、生命周期，以及对应的范围证据。'],
  mechanics:['机制线索','MECHANIC SIGNALS','点名、连线、状态与环境，都是机制的前置信号。'],
  events:['事件时间线','EVENT TIMELINE','按事件顺序，回看本场最近的 600 条采集线索。'],
  draft:['KDY 草稿','DRAFT STUDIO','用已记录的片段，生成带双重 ID 备注的绘制初稿。'],
  settings:['偏好设置','PREFERENCES','用顺手的节奏，保存每一场记录。'],
  interfaces:['采集接口','CAPTURE INTERFACES','查看采集能力和异常信息，定位数据缺失的原因。'],
};
const typeNames = {StartCasting:'技能读条',ActionEffect:'技能结算',TargetIcon:'头标点名',Tether:'建立连线',TetherRemove:'撤销连线',EnvControl:'环境信号',SessionStart:'开始记录',SessionStop:'停止记录',ReplayContext:'回放上下文',CastCancel:'取消读条',EntityUpdate:'实体变化',EntitySpawnObserved:'实体出现',EntityDespawnObserved:'实体消失',NpcSpawnPacket:'NPC 生成',EObjSpawnPacket:'EObj 生成',EObjSpawnObserved:'EObj 出现',EObjStateChanged:'EObj 状态变化',StatusAddObserved:'状态增加',StatusRemoveObserved:'状态移除',StatusRefreshObserved:'状态刷新'};
let page='overview', snapshot=null, rows=[], filtered=[], tablePage=0, detail=null, returnFocus=null, busy=false, initializedSettings=false, connected=false, stopped=false, toastTimer;
const pageSize=35;
const markupCache=new Map();
const setText=(id,value)=>{const el=$(id),text=String(value??'');if(el.textContent!==text)el.textContent=text;};
const setClass=(id,name,on)=>{const el=$(id);if(el.classList.contains(name)!==!!on)el.classList.toggle(name,!!on);};
const setDisabled=(id,on)=>{const el=$(id);if(el.disabled!==!!on)el.disabled=!!on;};
const setHidden=(id,on)=>{const el=$(id);if(el.hidden!==!!on)el.hidden=!!on;};
function setMarkup(id,markup){if(markupCache.get(id)!==markup){markupCache.set(id,markup);$(id).innerHTML=markup;}}
let scrollingUntil=0,scrollIdleTimer,pendingSnapshot=null,pollQueued=false,pollTimer=0,hostUnsubscribe,lastUiVisible=null;
let heroVisible=true,preparingUi=true;
const buttonBursts=new Set(),reducedMotion=window.matchMedia('(prefers-reduced-motion: reduce)');
let lastButtonBurst=-Infinity;
function clearButtonBursts(){
  if(!buttonBursts.size)return;
  for(const particle of document.querySelectorAll('.moe-burst__p')){
    for(const animation of particle.getAnimations())animation.cancel();
    particle.remove();
  }
}
// Capture enabled controls before their own handlers temporarily disable them.
// One delegated listener also covers detail/pagination buttons created later.
document.addEventListener('click',event=>{
  const button=event.target instanceof Element?event.target.closest('button'):null;
  if(!button||!button.closest('.app-shell,.detail-drawer')||button.matches(':disabled,[aria-disabled="true"]')||
    stopped||!uiVisible()||reducedMotion.matches||buttonBursts.size>=3)return;
  const now=performance.now();if(now-lastButtonBurst<80)return;lastButtonBurst=now;
  const effect=burst(event.detail===0?button:event,{shapes:['heart','star','sparkle'],count:10,spread:68,size:19,duration:650});
  buttonBursts.add(effect);effect.finally(()=>buttonBursts.delete(effect));
},true);
const setFlag=(el,name,on)=>{if(el.hasAttribute(name)!==!!on)el.toggleAttribute(name,!!on);};
function updateHeroCounter(force=false){
  if(page!=='overview'||(!force&&!heroVisible)||!snapshot)return;
  const counter=$('hero-event-counter'),value=String(snapshot.counts?.events??0);
  if(counter.getAttribute('value')!==value)counter.setAttribute('value',value);
}
if(typeof IntersectionObserver!=='undefined'){
  const motionObserver=new IntersectionObserver(entries=>{
    for(const entry of entries){
      setFlag(entry.target,'data-motion-paused',!entry.isIntersecting);
      if(entry.target.classList.contains('hero')){heroVisible=entry.isIntersecting;if(heroVisible)updateHeroCounter();}
    }
  });
  document.querySelectorAll('.hero,moe-neko').forEach(el=>motionObserver.observe(el));
}
const isScrolling=()=>performance.now()<scrollingUntil;
document.addEventListener('scroll',()=>{
  clearButtonBursts();
  scrollingUntil=performance.now()+180;
  setFlag(document.body,'data-scroll-busy',true);
  clearTimeout(pollTimer);pollTimer=0;
  clearTimeout(scrollIdleTimer);
  scrollIdleTimer=setTimeout(()=>{
    setFlag(document.body,'data-scroll-busy',false);
    if(pendingSnapshot){const data=pendingSnapshot;pendingSnapshot=null;applySnapshot(data);}
    schedulePoll(0);
  },200);
},{capture:true,passive:true});
function uiVisible(){
  const host=window.dalamud?.window?.getSnapshot?.();
  return !document.hidden&&(!host||(host.isOpen&&!host.isHidden&&host.isVisible!==false));
}
function schedulePoll(delay){
  clearTimeout(pollTimer);pollTimer=0;
  if(stopped||!uiVisible()||isScrolling())return;
  const interval=delay??(snapshot?.isRecording?1000:['draft','settings'].includes(page)?5000:3000);
  pollTimer=setTimeout(()=>{pollTimer=0;poll();},interval);
}
function wakeUi(){
  const visible=uiVisible();setFlag(document.body,'data-ui-hidden',!visible);
  if(!visible)clearButtonBursts();
  // The host also emits position/focus changes while moving a window. These
  // must not turn native window dragging into a stream of forced snapshots.
  if(visible===lastUiVisible)return;
  lastUiVisible=visible;
  if(visible&&!preparingUi)poll(true);else{clearTimeout(pollTimer);pollTimer=0;pendingSnapshot=null;}
}
function attachHostVisibility(){
  if(!hostUnsubscribe&&window.dalamud?.window?.subscribe)hostUnsubscribe=window.dalamud.window.subscribe(wakeUi);
}
document.addEventListener('visibilitychange',wakeUi);
window.addEventListener('dalamud:ready',()=>{attachHostVisibility();wakeUi();});
attachHostVisibility();
// Native Dalamud dragging already excludes buttons, inputs, selects and links.
// Labels/summary keep their default click actions; scrollbar drags must reach
// Chromium without reaching its document-level native window-drag listener.
document.querySelectorAll('label,summary').forEach(el=>el.setAttribute('data-dalamud-no-drag',''));
window.addEventListener('mousedown',event=>{
  if(event.button!==0)return;
  for(const el of event.composedPath()){
    if(!(el instanceof HTMLElement))continue;
    const style=getComputedStyle(el),r=el.getBoundingClientRect();
    const borderRight=parseFloat(style.borderRightWidth)||0,borderBottom=parseFloat(style.borderBottomWidth)||0;
    const vertical=/auto|scroll|overlay/.test(style.overflowY)&&el.scrollHeight>el.clientHeight&&
      event.clientX>=r.left+el.clientLeft+el.clientWidth&&event.clientX<r.right-borderRight;
    const horizontal=/auto|scroll|overlay/.test(style.overflowX)&&el.scrollWidth>el.clientWidth&&
      event.clientY>=r.top+el.clientTop+el.clientHeight&&event.clientY<r.bottom-borderBottom;
    if(vertical||horizontal){event.stopPropagation();return;}
  }
},true);

function navHtml() {
  return Object.entries(pages).map(([key, value]) => `${key==='draft'?'<div class="nav-group">创作空间</div>':key==='settings'?'<div class="nav-group">工作偏好</div>':''}<button type="button" class="nav-item${key===page?' active':''}" data-nav="${key}" aria-current="${key===page?'page':'false'}">${icons[key]}<span>${value[0]}</span></button>`).join('');
}
$('navigation').innerHTML=navHtml();

function navigate(next) {
  if (!pages[next]||next===page) return;
  page=next;tableRevision='';tableSignature='';pendingSnapshot=null;tablePage=0;$('search').value='';
  $('navigation').querySelectorAll('[data-nav]').forEach(button=>{
    const active=button.dataset.nav===page;
    if(button.classList.contains('active')!==active)button.classList.toggle('active',active);
    button.setAttribute('aria-current',active?'page':'false');
  });
  $('page-title').innerHTML=`${escape(pages[page][0])}<span>✧</span>`;
  $('page-kicker').textContent=`WORKSPACE / ${pages[page][1]}`;
  $('page-description').textContent=pages[page][2];
  document.querySelectorAll('.page').forEach(el=>{el.hidden=true;});
  const special=['overview','draft','settings'].includes(page);
  $(special?`page-${page}`:'page-data').hidden=false;
  $('event-filter').hidden=!['events','mechanics'].includes(page);
  $('event-filter').value='all';
  $('main').scrollTop=0;
  if(!special){rows=[];renderTable();}
  poll(true);
}
document.addEventListener('click',event=>{
  const nav=event.target.closest('[data-nav]');
  if(nav)navigate(nav.dataset.nav);
  const action=event.target.closest('[data-action]');
  if(action)run(action.dataset.action,{},action);
});

function toast(message,error=false) {
  clearTimeout(toastTimer);$('toast').textContent=message;$('toast').classList.toggle('error',error);$('toast').hidden=false;
  toastTimer=setTimeout(()=>{$('toast').hidden=true;},error?6500:3000);
}
async function invoke(command,payload={}) {
  if(!window.dalamud?.invoke)throw new Error('尚未连接卫月 WebView；请在游戏内通过 /drawpre 打开。');
  const result=await window.dalamud.invoke(`drawpre.${command}`,payload);
  if(result?.ok===false)throw new Error(result.error||'操作失败，请查看插件日志。');
  return result?.data??result;
}
async function run(command,payload,button) {
  if(busy)return;
  busy=true;if(button){button.disabled=true;button.classList.add('busy');}
  try {
    const result=await invoke(command,payload);
    if(command==='settings'){$('settings-result').textContent='♡ 设置已保存';toast('设置已保存');}
    else if(command==='draft'){toast('已提交草稿生成');$('draft-status').textContent=result.draftStatus??'正在生成…';}
    else if(command==='mark'){toast('标记已添加');$('mark-note').value='';}
    else if(command==='start')toast('开始收集本场线索');
    else if(command==='stop')toast('已停止，正在保存');
    else if(command==='clear'){
      pollEpoch++;pendingSnapshot=null;tableRevision=tableSignature='';rows=[];filtered=[];tablePage=0;
      closeDetail();detail=returnFocus=null;
      $('detail-json').textContent='';$('data-table').tBodies[0].replaceChildren();tableNodes.clear();
      if($('draft-source').value===snapshot?.lastDirectory){$('draft-source').value='';storeDraft();}
      snapshot=null;
      $('mark-note').value='';toast('当前记录已清空，已写入文件保留');
    }
    $('error-banner').hidden=true;
  } catch(error){toast(error.message,true);}
  finally {busy=false;if(button){button.disabled=false;button.classList.remove('busy');}await poll(true);}
}
let polling=false,pollEpoch=0;
let tableSignature='';
let tableRevision='';
function applySnapshot(data,force=false){
  if(data.page!==page)return;
  pendingSnapshot=null;
  snapshot=data;renderSnapshot(data);
  if(!['overview','draft','settings'].includes(page)&&!data.dataUnchanged){
    const signature=data.dataRevision||page+JSON.stringify(data.data);
    if(force||signature!==tableSignature){
      if(data.dataDelta){
        if(page!=='skills'||data.deltaBaseRevision!==tableRevision){tableRevision='';pollQueued=true;return;}
        const updates=new Map((data.data??[]).map(row=>[rowKey(row),row]));
        rows=rows.map(row=>{const key=rowKey(row),updated=updates.get(key);if(updated)updates.delete(key);return updated??row;});
        if(updates.size){rows.push(...updates.values());rows.sort((a,b)=>a.action.id-b.action.id);}
      }else rows=Array.isArray(data.data)?data.data:[];
      tableSignature=signature;renderTable();
    }
    tableRevision=data.dataRevision??'';
  }
}
async function poll(force=false) {
  if(preparingUi){if(force)pollQueued=true;return;}
  if(polling){if(force)pollQueued=true;return;}
  if(stopped||!uiVisible()||(!force&&isScrolling()))return;
  clearTimeout(pollTimer);pollTimer=0;
  if(!window.dalamud?.invoke){setMarkup('connection','<i></i>等待游戏连接');setClass('connection','offline',true);schedulePoll(5000);return;}
  polling=true;
  try {
    const requestedPage=page,requestedEpoch=pollEpoch;
    const data=await invoke('snapshot',{page:requestedPage,dataRevision:tableRevision,acceptDelta:true});
    connected=true;setMarkup('connection','<i></i>已连接');setClass('connection','offline',false);
    if(requestedPage===page&&requestedEpoch===pollEpoch&&uiVisible()){if(!force&&isScrolling())pendingSnapshot=data;else applySnapshot(data,force);}
    setHidden('error-banner',true);
  } catch(error){connected=false;setMarkup('connection','<i></i>连接中断');setClass('connection','offline',true);setText('error-banner',error.message);setHidden('error-banner',false);}
  finally{polling=false;if(pollQueued){pollQueued=false;queueMicrotask(()=>poll(true));}else schedulePoll();}
}
window.addEventListener('beforeunload',()=>{stopped=true;clearButtonBursts();clearTimeout(pollTimer);clearTimeout(scrollIdleTimer);hostUnsubscribe?.();});

function renderSnapshot(data) {
  const c=data.counts??{},p=data.playback??{};
  const label=$('session-label'),suggested=data.defaultTitle??'';
  if(suggested&&!data.isRecording&&(!label.value.trim()||label.value==='ARR'||label.value===label.dataset.defaultTitle))label.value=suggested;
  label.dataset.defaultTitle=suggested;
  $('draft-name').placeholder=data.sessionLabel||suggested||'自动使用副本名称';
  setText('version',`DrawPre ${data.version??''}`);
  setText('footer-status',data.status??'已连接');
  setClass('footer-dot','recording',data.isRecording);
  setText('playback-badge',p.inReplay?`${p.paused?'Ⅱ 暂停':'▷ 播放'} ${time(p.replayMs)} · ${number(p.speed)}×`:'等待 ARR 回放');
  setClass('playback-badge','playing',p.inReplay);
  if(page==='interfaces')setText('table-hint',`原生异常 ${number(c.nativeFailures??0)} · 本场异常 ${number(c.failures??0)}`);
  if(page==='overview'){
    updateHeroCounter();
    setText('capture-status',data.status);
    setText('recording-state',data.isRecording?'● 记录中':'准备就绪');setClass('recording-state','recording',data.isRecording);
    for(const id of ['record-toggle','hero-record-toggle']){setText(id,data.isRecording?'■ 停止并保存':'● 开始记录');setClass(id,'stop',data.isRecording);}
    setDisabled('add-mark',!data.isRecording);setDisabled('session-label',data.isRecording);
    setDisabled('clear-recording',busy||!data.canClear);
    setText('capture-health',c.dropped||c.failures?`丢失 ${number(c.dropped)} · 异常 ${number(c.failures)}`:'采集状态正常');
    setClass('capture-health','warning',!!(c.dropped||c.failures));
    setMarkup('stats',[
      ['事件线索','events','events','按顺序保存采集事件'],['非玩家技能','skills','skills','数字 ID 与中文名称'],
      ['场上实体','live','eobjs','累计 0 份实体记录'],['机制变体','mechanics','helpers','EObj 类型 0']
    ].map(([label,key,i,sub])=>`<div class="moe-card stat-card"><div class="stat-top"><span>${label}</span><span class="stat-symbol">${icons[i]}</span></div><div class="stat-number" id="stat-${key}">0</div><div class="stat-bottom" id="stat-note-${key}">${sub}</div></div>`).join(''));
    for(const key of ['events','skills','live','mechanics'])setText(`stat-${key}`,number(c[key]??0));
    setText('stat-note-live',`累计 ${number(c.entities)} 份实体记录`);setText('stat-note-mechanics',`EObj 类型 ${number(c.eobjs)}`);
    setMarkup('recent-events',data.recent?.length?data.recent.map(e=>`<div class="recent-row"><span class="recent-icon">${e.type==='StartCasting'?'✧':e.type==='ActionEffect'?'◇':'·'}</span><div class="recent-body"><strong>${escape(e.name||typeNames[e.type]||e.type)}</strong><small>${escape(typeNames[e.type]||e.type)}${e.id!=null?' · '+escape(e.id):''}</small></div><time>${time(e.replayMs)}</time></div>`).join(''):'<div class="recent-empty"><span>✧</span><div>新线索会出现在这里</div><small>先播放一场回放，再开始记录吧。</small></div>');
  }
  if(page==='draft')setText('draft-status',data.draftStatus);
  if(page==='settings'&&!initializedSettings&&data.settings){fillSettings(data.settings);initializedSettings=true;}
}
const cell=(title,sub='')=>`<div class="cell-title">${escape(title??'—')}</div>${sub?`<div class="cell-sub">${escape(sub)}</div>`:''}`;
const tag=(label,type='')=>`<span class="tag ${type}">${escape(label??'—')}</span>`;
function rowValues(row) {
  if(page==='skills'){
    const a=row.action??{},s=a.shape??{};
    return [`<span class="cell-id">${escape(a.id)}</span><div class="cell-sub">${hex(a.id)}</div>`,cell(a.nameZh||'（未命名）'),tag(s.shape,a.castType===3||a.castType===13?'fan':''),escape(distinct(row.lengthCandidates,s.length)),escape(distinct(row.widthCandidates,s.width)),escape(distinct(row.radiusCandidates,s.radius)),s.angleConflict?tag('冲突','error'):escape(number(s.angleDegrees)),`${number(row.casts)} / ${number(row.effectPackets)}`];
  }
  if(page==='helpers')return [`<span class="cell-id">${escape(row.dataId)}</span>`,cell(row.name||'Helper'),tag((row.roles??[]).join(' · '),'fan'),escape((row.actionIds??[]).join(', ')||'—'),cell((row.relatedRangeIds??[]).join(', ')||'—',`连线 ${(row.tetherIds??[]).map(hex).join(', ')||'—'}`),number(row.relationSamples)];
  if(page==='eobjs')return [`<span class="cell-id">${escape(row.object?.dataId)}</span>`,cell(row.object?.name||'（未命名物件）'),tag((row.states??[]).join(', ')),escape(row.object?.layoutId??'—'),cell((row.ranges??[]).map(r=>`${r.action?.id} ${r.action?.nameZh??''}`).join(' · ')||'待关联'),number(row.instances)];
  if(page==='interfaces')return [cell(row.name),tag(row.state,row.state?.includes('不可用')?'error':'effect')];
  const a=row.action,env=row.environment;
  return [cell(time(row.replayMs),`片段 ${row.segment}`),tag(typeNames[row.type]||row.type,row.type==='StartCasting'?'cast':row.type==='ActionEffect'?'effect':''),cell(a?.nameZh||row.note||'—',a?.id!=null?`${a.id} / ${hex(a.id)}`:row.id!=null?`${row.id} / ${hex(row.id)}`:env?`Index ${env.index}`:''),cell(row.entity?.name||row.source?.name||row.sourceId||'—',row.entity?.dataId?`DataId ${row.entity.dataId}`:''),cell(row.target?.name||row.targetId||'—')];
}
function headers() {
  return page==='skills'?['技能 ID','中文名称','形状候选','长度 / m','全宽 / m','半径 / m','全角 / °','读条 / 结算']:
    page==='helpers'?['DataId','名称','作用 / 候选','直接技能 ID','对应范围 / 连线','关联样本']:
    page==='eobjs'?['DataId','物件名称','状态','LayoutId','关联范围','实例数']:
    page==='interfaces'?['采集接口','能力状态']:['回放时间','事件类型','名称 / 数字 ID','来源 / 实体','目标'];
}
function matchesEvent(row) {
  const filter=$('event-filter').value;
  return filter==='all'||filter==='casts'&&['StartCasting','ActionEffect','CastCancel'].includes(row.type)||filter==='markers'&&(row.type==='TargetIcon'||row.type.startsWith('Tether'))||filter==='statuses'&&row.type.startsWith('Status')||filter==='entities'&&(row.entity||row.type==='EnvControl');
}
const searchTextCache=new WeakMap();
let tableHeaderPage='';
const tableNodes=new Map(),rowCells=new WeakMap(),rowObjects=new WeakMap();
const rowKey=row=>page==='skills'?`${page}:${row.action?.actionType}:${row.action?.id}`:
  page==='helpers'?`${page}:${row.dataId}`:page==='eobjs'?`${page}:${row.object?.dataId}`:
  page==='interfaces'?`${page}:${row.name}`:`${page}:${row.sequence}`;
function searchText(row){
  if(!searchTextCache.has(row))searchTextCache.set(row,(JSON.stringify(row)+' '+hex(row.action?.id??row.id??row.dataId??row.object?.dataId)).toLowerCase());
  return searchTextCache.get(row);
}
function renderTable() {
  const query=$('search').value.trim().toLowerCase();
  filtered=rows.filter(row=>(!['events','mechanics'].includes(page)||matchesEvent(row))&&(!query||searchText(row).includes(query)));
  const total=Math.max(1,Math.ceil(filtered.length/pageSize));tablePage=Math.min(tablePage,total-1);
  const shown=filtered.slice(tablePage*pageSize,(tablePage+1)*pageSize);
  setText('data-title',pages[page][0]);setText('row-count',`${number(filtered.length)} 项`);
  setText('table-hint',page==='helpers'?'作用来自本场关联证据；未知作用不根据名称或位置接近猜测。':page==='eobjs'?'范围来自关联技能；物件判定圈与模型缩放不等于 AOE 尺寸。':page==='skills'?'长、宽、半径均为米；扇形角度为全角。客户端几何属于候选，详情保留原始依据。':page==='interfaces'?`原生异常 ${number(snapshot?.counts?.nativeFailures??0)} · 本场异常 ${number(snapshot?.counts?.failures??0)}`:'仅显示本场最近 600 条。完整时间线保存在 events.jsonl。');
  if(tableHeaderPage!==page){tableHeaderPage=page;$('data-table').querySelector('thead').innerHTML=`<tr>${headers().map(h=>`<th scope="col">${h}</th>`).join('')}<th scope="col">详情</th></tr>`;}
  const tbody=$('data-table').tBodies[0],keep=new Set();
  shown.forEach((row,index)=>{
    const key=rowKey(row);keep.add(key);
    let tr=tableNodes.get(key);
    if(!tr){tr=document.createElement('tr');tableNodes.set(key,tr);}
    if(rowObjects.get(tr)!==row){
      const cells=rowValues(row),previous=rowCells.get(tr)??[];
      cells.forEach((markup,i)=>{
        const td=tr.cells[i]??tr.insertCell();
        if(previous[i]!==markup)td.innerHTML=markup;
      });
      rowCells.set(tr,cells);rowObjects.set(tr,row);
      if(tr.cells.length===cells.length){
        const button=document.createElement('button');button.className='text-button';button.textContent='查看 ↗';
        tr.insertCell().append(button);
      }
    }
    const button=tr.lastElementChild.firstElementChild,label=`查看第 ${tablePage*pageSize+index+1} 项详情`;
    if(button.dataset.detail!==String(index))button.dataset.detail=String(index);
    if(button.getAttribute('aria-label')!==label)button.setAttribute('aria-label',label);
    const current=tbody.children[index];if(current!==tr)tbody.insertBefore(tr,current??null);
  });
  for(const [key,tr] of tableNodes)if(!keep.has(key)){tr.remove();tableNodes.delete(key);}
  setHidden('table-empty',filtered.length>0);setHidden('data-table',filtered.length===0);
  setText('table-total',`${tablePage*pageSize+(filtered.length?1:0)}—${Math.min((tablePage+1)*pageSize,filtered.length)} / ${filtered.length}`);
  setText('pagination',`${tablePage+1} / ${total}`);setDisabled('previous-page',tablePage===0);setDisabled('next-page',tablePage>=total-1);
}
$('search').addEventListener('input',()=>{tablePage=0;renderTable();});
$('event-filter').addEventListener('change',()=>{tablePage=0;renderTable();});
$('previous-page').addEventListener('click',()=>{tablePage=Math.max(0,tablePage-1);renderTable();});
$('next-page').addEventListener('click',()=>{tablePage++;renderTable();});
$('data-table').addEventListener('click',event=>{const b=event.target.closest('[data-detail]');if(b)showDetail(filtered[tablePage*pageSize+Number(b.dataset.detail)],b);});
async function showDetail(value,button) {
  const requestedEpoch=pollEpoch;
  if(['events','mechanics','skills'].includes(page)){
    try{value=page==='skills'?await invoke('skillDetail',{actionId:value.action.id,actionType:value.action.actionType}):await invoke('detail',{sequence:value.sequence});}
    catch(error){toast(error.message,true);return;}
  }
  if(requestedEpoch!==pollEpoch)return;
  detail=value;returnFocus=button;$('detail-json').textContent=JSON.stringify(value,null,2);
  $('detail-title').textContent=value.action?.nameZh||value.name||value.object?.name||'线索详情';
  $('detail-backdrop').hidden=false;$('detail-drawer').hidden=false;$('close-detail').focus();
}
function closeDetail(){ $('detail-backdrop').hidden=true;$('detail-drawer').hidden=true;returnFocus?.focus(); }
$('close-detail').addEventListener('click',closeDetail);$('detail-backdrop').addEventListener('click',closeDetail);
document.addEventListener('keydown',event=>{
  if($('detail-drawer').hidden)return;
  if(event.key==='Escape'){event.preventDefault();event.stopPropagation();closeDetail();}
  if(event.key==='Tab'){const elements=[...$('detail-drawer').querySelectorAll('button,[tabindex="0"]')];const i=elements.indexOf(document.activeElement);if(event.shiftKey&&i<=0){event.preventDefault();elements.at(-1).focus();}else if(!event.shiftKey&&i===elements.length-1){event.preventDefault();elements[0].focus();}}
});
$('copy-detail').addEventListener('click',async()=>{
  const text=JSON.stringify(detail,null,2);
  try { await navigator.clipboard.writeText(text);toast('JSON 已复制'); }
  catch { const range=document.createRange();range.selectNodeContents($('detail-json'));const selection=window.getSelection();selection.removeAllRanges();selection.addRange(range);toast('已选中 JSON，可按 Ctrl+C 复制'); }
});

for(const id of ['record-toggle','hero-record-toggle'])$(id).addEventListener('click',()=>run(snapshot?.isRecording?'stop':'start',{text:$('session-label').value},$(id)));
$('add-mark').addEventListener('click',()=>run('mark',{text:$('mark-note').value},$('add-mark')));
$('close-window').addEventListener('click',()=>invoke('close').catch(error=>toast(error.message,true)));
$('clear-recording').addEventListener('click',()=>run('clear',{},$('clear-recording')));

function fillSettings(settings) {
  $('setting-auto').checked=settings.autoStartReplay;$('setting-positions').checked=settings.recordPositions;$('setting-statuses').checked=settings.recordStatuses;
  $('setting-interval').value=settings.positionIntervalMs;$('interval-output').textContent=`${settings.positionIntervalMs} ms`;$('setting-directory').value=settings.exportDirectory??'';
}
$('setting-interval').addEventListener('input',()=>{$('interval-output').textContent=`${$('setting-interval').value} ms`;});
$('settings-form').addEventListener('submit',event=>{
  event.preventDefault();run('settings',{settings:{autoStartReplay:$('setting-auto').checked,recordPositions:$('setting-positions').checked,
    recordStatuses:$('setting-statuses').checked,positionIntervalMs:Number($('setting-interval').value),exportDirectory:$('setting-directory').value}},event.submitter);
});
const draftFields=['draft-source','draft-name','draft-author','draft-filter','draft-territory','draft-radius','draft-raidwide','draft-rules','draft-sequential','draft-mechanics','draft-partial'];
function storeDraft(){try{localStorage.setItem('drawpre.draft',JSON.stringify(Object.fromEntries(draftFields.map(id=>[id,$(id).type==='checkbox'?$(id).checked:$(id).value]))));}catch{/* Storage may be disabled by the host. */}}
try{const saved=JSON.parse(localStorage.getItem('drawpre.draft')||'{}');for(const id of draftFields)if(Object.hasOwn(saved,id)){if($(id).type==='checkbox')$(id).checked=Boolean(saved[id]);else $(id).value=String(saved[id]);}}catch{/* Start with defaults after malformed preferences. */}
for(const id of draftFields)$(id).addEventListener('change',storeDraft);
$('draft-form').addEventListener('submit',event=>{
  event.preventDefault();storeDraft();run('draft',{source:$('draft-source').value,draft:{scriptName:$('draft-name').value,author:$('draft-author').value,
    skillFilter:$('draft-filter').value,territoryOverride:Number($('draft-territory').value)||0,raidwideRadiusThreshold:Number($('draft-radius').value),
    raidwideSkillFilter:$('draft-raidwide').value,geometryRulesPath:$('draft-rules').value,includeMechanicStubs:$('draft-mechanics').checked,
    markAsIncomplete:$('draft-partial').checked,sequentialRanges:$('draft-sequential').checked}},event.submitter);
});
$('use-recent').addEventListener('click',()=>{if(snapshot?.lastDirectory){$('draft-source').value=snapshot.lastDirectory;storeDraft();toast('已选择最近记录');}else toast('还没有可选择的记录',true);});
$('load-recordings').addEventListener('click',async()=>{
  try{const records=await invoke('recordings');const select=$('saved-recordings');select.replaceChildren(new Option('选择一场记录…',''));
    for(const row of records??[])select.add(new Option(`${row.saved?'✓':'◷'} ${row.name}`,row.path));select.hidden=false;
    if(!records?.length)toast('记录目录中还没有保存的场次');
  }catch(error){toast(error.message,true);}
});
$('saved-recordings').addEventListener('change',()=>{if($('saved-recordings').value){$('draft-source').value=$('saved-recordings').value;storeDraft();}});
const themes=new Set(['sakura','mint','sora','lemon','lavender','peach','yoru']);
function applyTheme(theme,save=false){
  if(!themes.has(theme))return;
  $('theme').value=theme;document.documentElement.dataset.moeTheme=theme;
  document.querySelectorAll('[data-theme]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.theme===theme)));
  if(save)try{localStorage.setItem('drawpre.stickerTheme',theme);}catch{/* Current theme remains active without storage. */}
}
let initialTheme='sakura';
try{const saved=localStorage.getItem('drawpre.stickerTheme');if(themes.has(saved))initialTheme=saved;}catch{/* Use the reference site's sakura theme. */}
applyTheme(initialTheme);
$('theme').addEventListener('change',()=>applyTheme($('theme').value,true));
document.querySelector('.theme-swatches').addEventListener('click',event=>{const b=event.target.closest('[data-theme]');if(b)applyTheme(b.dataset.theme,true);});
async function prepareUi(){
  setFlag(document.body,'data-ui-hidden',!uiVisible());
  try{
    const fonts=document.fonts?Promise.all([
      document.fonts.load('400 24px "Mochiy Pop One"','DrawPre0123456789'),
      document.fonts.load('400 14px "M PLUS Rounded 1c"','KDYHelperEObj0123456789'),
      document.fonts.load('700 14px "M PLUS Rounded 1c"','KDYHelperEObj0123456789')
    ]):Promise.resolve();
    // Exactly one hidden startup snapshot primes the overview before first open.
    // It is independent of the visible polling loop and never starts recording.
    const initial=window.dalamud?.invoke?invoke('snapshot',{page:'overview'}):Promise.resolve(null);
    const [,data]=await Promise.all([fonts,initial]);
    if(stopped)return;
    if(data&&page==='overview'){applySnapshot(data,true);updateHeroCounter(true);}
    await invoke('uiReady');
  }catch(error){
    if(uiVisible()){setText('error-banner',error.message);setHidden('error-banner',false);}
  }finally{
    preparingUi=false;
    if(!stopped){
      lastUiVisible=uiVisible();setFlag(document.body,'data-ui-hidden',!lastUiVisible);
      if(pollQueued||page!=='overview'){pollQueued=false;poll(true);}else schedulePoll();
    }
  }
}
prepareUi();

// Kept dependency-free and exported for deterministic formatting checks.
export { escape,number,time,hex,distinct };
