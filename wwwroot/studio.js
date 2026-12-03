'use strict';
const el = id => document.getElementById(id);
const key = location.hash.slice(1);
const library = [];
const cuts = [];
for(const kind of ['Midair','Kill','Capture']) el('kind').add(new Option(kind),1);
let demo, position = 0, playing = false, last = 0, recorder, pending = Promise.resolve(), exporting = false;
const video = el('video'), canvas = el('route'), ctx = canvas.getContext('2d');
function say(message, error = false) {
  el('status').textContent = message;
  el('status').classList.toggle('error', error);
}
function clock(t) {
  return Math.floor(t / 60) + ':' + (t % 60).toFixed(1).padStart(4, '0');
}
async function post(path, body) {
  const r = await fetch('/api/' + path, {method:'POST', headers:{'X-Studio-Key':key}, body});
  if (!r.ok) throw Error((await r.text()) || r.statusText);
  return r;
}
function button(parent, title, action, detail) {
  const b = document.createElement('button');
  if (detail) { const label = document.createElement('small'); label.textContent = detail; b.append(label); }
  b.append(document.createTextNode(title)); b.onclick = action; parent.append(b); return b;
}
function list() {
  const box = el('library'); box.replaceChildren();
  for (const item of library) button(box, item.file.name, () => select(item)).classList.toggle('sel', item === demo);
  events();
}
let shown = 120;
function events() {
  const box = el('events'), search = el('search').value.trim().toLowerCase(), kind = el('kind').value;
  box.replaceChildren(); let total = 0;
  for (const item of library) {
    for (const mark of item.marks) {
      if (kind !== 'All events' && kind !== mark.kind) continue;
      if (search && !(mark.text + ' ' + item.file.name).toLowerCase().includes(search)) continue;
      if (++total > shown) continue;
      button(box, mark.text, () => {
        if (recorder && demo !== item) return say('Stop the capture before you change recordings.', true);
        select(item); const t = mark.ms / 1000;
        item.start = Math.max(0,t-5); item.end = Math.min(item.duration/1000,t+3);
        el('from').value = item.start.toFixed(2); el('to').value = item.end.toFixed(2); seek(item.start);
      }, clock(mark.ms/1000) + ' · ' + mark.kind + ' · ' + item.file.name);
    }
  }
  if (total > shown) button(box, 'Show more (' + (total-shown) + ')', () => { shown += 120; events(); });
  if (!total && library.length) box.textContent = 'No matching events.';
}
function importFiles(files) {
  const recs = [...files].filter(f => /\.rec$/i.test(f.name));
  if (!recs.length) return say('Select one or more .rec files.',true);
  pending = pending.then(async () => {
    let failed = 0;
    for (const file of recs) {
      el('importStatus').textContent = 'Reading ' + file.name;
      try {
        const data = await (await post('index',file)).json();
        const item = {...data,file,offset:0,start:0,end:data.duration/1000,at:0};
        library.push(item);
        if (!demo) select(item);
      } catch (e) { ++failed; say(file.name + ': ' + e.message,true); }
    }
    list(); el('importStatus').textContent = library.length + ' loaded' + (failed ? ' · ' + failed + ' failed' : '');
  });
}
function pause() { playing = false; video.pause(); el('play').textContent = 'Play'; }
function select(item) {
  if (recorder && demo !== item) return say('Stop the capture before you change recordings.', true);
  if (demo === item) { pause(); return; }
  if (demo) { demo.at = position; demo.start = Number(el('from').value); demo.end = Number(el('to').value); demo.map=null; }
  pause(); demo = item; el('name').textContent = item.file.name;
  el('details').textContent = 'Format ' + item.version + ' · ' + clock(item.duration/1000) + ' · ' + item.decoded + '/' + item.packets + ' packets · ' + item.marks.length + ' events';
  for (const id of ['time','play','back','forward','native','attach','capture','markIn','markOut','keep']) el(id).disabled = false;
  el('time').max = item.duration/1000; el('from').value = item.start; el('to').value = item.end;
  el('offset').value = item.offset; mediaView(); seek(item.at); list();
  say(item.warning || (item.route.length ? 'Select an event to mark a clip.' : 'No player route is available. Use native playback for the game view.'), !!item.warning);
}
function mediaView() {
  const has = !!demo.url;
  video.hidden = !has; canvas.hidden = has;
  if (has) video.src = demo.url; else { video.removeAttribute('src'); video.load(); }
  el('view').textContent = has ? 'Video capture' : 'Player route';
  el('offset').disabled = !has; el('export').disabled = !has || exporting;
}
function draw() {
  const w=canvas.width,h=canvas.height; ctx.fillStyle='#101819'; ctx.fillRect(0,0,w,h);
  ctx.strokeStyle='#233032'; ctx.beginPath();
  for(let x=0;x<w;x+=40){ctx.moveTo(x,0);ctx.lineTo(x,h);}
  for(let y=0;y<h;y+=40){ctx.moveTo(0,y);ctx.lineTo(w,y);} ctx.stroke();
  if (!demo || !demo.route.length) {
    ctx.fillStyle='#94aaa4';ctx.font='19px Segoe UI';ctx.textAlign='center';ctx.fillText(demo?'No player positions in this recording':'Drop a .rec file to inspect its route',w/2,h/2);return;
  }
  const points=demo.route;
  if (!demo.map) {
    let x0=Infinity,y0=Infinity,x1=-Infinity,y1=-Infinity;
    for(const p of points){x0=Math.min(x0,p.x);x1=Math.max(x1,p.x);y0=Math.min(y0,p.y);y1=Math.max(y1,p.y);}
    const scale=Math.min((w-70)/Math.max(1,x1-x0),(h-70)/Math.max(1,y1-y0));
    const map=document.createElement('canvas');map.width=w;map.height=h;const m=map.getContext('2d');
    const xy=p=>[w/2+(p.x-(x0+x1)/2)*scale,h/2-(p.y-(y0+y1)/2)*scale];
    m.beginPath(); points.forEach((p,i)=>{const [x,y]=xy(p),prev=points[i-1];if(!prev || p.ms-prev.ms>1250 || prev.ghost!==p.ghost)m.moveTo(x,y);else m.lineTo(x,y);});
    m.strokeStyle='#406d62';m.lineWidth=2;m.stroke();demo.map={map,xy};
  }
  ctx.drawImage(demo.map.map,0,0);
  let lo=0,hi=points.length;while(lo<hi){let mid=(lo+hi)>>1;if(points[mid].ms<=position*1000)lo=mid+1;else hi=mid;}
  const p=points[lo-1]; if(!p || position*1000-p.ms>1250)return;
  const [x,y]=demo.map.xy(p);ctx.beginPath();ctx.arc(x,y,6,0,2*Math.PI);ctx.fillStyle='#adf3d9';ctx.fill();
}
function update(t){position=Math.max(0,Math.min(demo.duration/1000,t));el('clock').value=clock(position);el('time').value=position;if(!demo.url)draw();}
function seek(t){update(t);if(demo.url && video.readyState && Number.isFinite(video.duration))video.currentTime=Math.max(0,Math.min(video.duration,position+demo.offset));}
function frame(now){
  if(playing && demo){
    if(demo.url) update(video.currentTime-demo.offset);
    else update(position+(now-last)/1000*Number(el('speed').value));
    if(position>=demo.duration/1000 || (demo.url && video.ended))pause();
  }
  last=now;requestAnimationFrame(frame);
}
el('play').onclick=async()=>{if(playing)return pause();try{
  if(position>=demo.duration/1000)seek(0);
  if(demo.url){video.playbackRate=Number(el('speed').value);await video.play();}
  playing=true;el('play').textContent='Pause';last=performance.now();
}catch(e){say(e.message,true);}};
el('back').onclick=()=>seek(position-5);el('forward').onclick=()=>seek(position+5);
el('time').oninput=()=>seek(Number(el('time').value));el('speed').onchange=()=>video.playbackRate=Number(el('speed').value);
el('offset').onchange=()=>{demo.offset=Number(el('offset').value)||0;seek(position);};
el('markIn').onclick=()=>el('from').value=position.toFixed(2);
el('markOut').onclick=()=>el('to').value=position.toFixed(2);
el('add').onclick=()=>el('files').click();el('files').onchange=e=>{importFiles(e.target.files);e.target.value='';};
el('search').oninput=el('kind').onchange=()=>{shown=120;events();};
ondragover=e=>{e.preventDefault();document.body.classList.add('drag');};ondragleave=()=>document.body.classList.remove('drag');
ondrop=e=>{e.preventDefault();document.body.classList.remove('drag');importFiles(e.dataTransfer.files);};
function attach(blob,item){
  if(item.url)URL.revokeObjectURL(item.url);
  item.blob=blob;item.url=URL.createObjectURL(blob);item.offset=0;
  if(demo===item){pause();el('offset').value=0;mediaView();say('Set the time offset if the capture and the demo start at different times.');}
}
video.onloadedmetadata=()=>{if(demo?.url)seek(position);};
video.onerror=()=>{if(demo?.url)say('The browser cannot play this capture. Use an MP4 with H.264 video.',true);};
el('attach').onclick=()=>el('media').click();el('media').onchange=e=>{if(e.target.files[0])attach(e.target.files[0],demo);e.target.value='';};
el('native').onclick=async()=>{try{const at=position;await post('native?at='+at,demo.file);say(at>0?'Tribes is advancing to '+clock(at)+'.':'Native playback started. Close Tribes when you finish.');}catch(e){say(e.message,true);}};
function download(blob,name){const a=document.createElement('a');const url=URL.createObjectURL(blob);a.href=url;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(url),30000);}
function showCuts(){
  const box=el('clips');box.replaceChildren();el('saveList').disabled=!cuts.length;
  for(const cut of cuts){
    const row=document.createElement('div');row.className='strip';box.append(row);
    button(row,cut.name+' · '+clock(cut.start)+' – '+clock(cut.end),()=>{
      const item=library.find(d=>d.file.name===cut.name && d.file.size===cut.size && d.file.lastModified===cut.modified);
      if(!item)return say('Open the original recording: '+cut.name,true);
      if(recorder && item!==demo)return say('Stop the capture first.',true);
      select(item);el('from').value=cut.start;el('to').value=cut.end;seek(cut.start);
    });
    button(row,'Remove',()=>{cuts.splice(cuts.indexOf(cut),1);showCuts();});
  }
}
function keep(c){
  for(let i=cuts.length-1;i>=0;i--){
    const old=cuts[i];
    if(old.name===c.name && old.size===c.size && old.modified===c.modified && old.start<=c.end && old.end>=c.start){
      c.start=Math.min(c.start,old.start);c.end=Math.max(c.end,old.end);cuts.splice(i,1);
    }
  }
  cuts.push(c);cuts.sort((a,b)=>a.name.localeCompare(b.name)||a.start-b.start);
}
el('keep').onclick=()=>{
  const start=el('from').valueAsNumber,end=el('to').valueAsNumber;
  if(!Number.isFinite(start+end)||start<0||end<=start||end>demo.duration/1000+.001)return say('Select a range inside the demo.',true);
  keep({name:demo.file.name,size:demo.file.size,modified:demo.file.lastModified,start,end});showCuts();say('Clip added to the cut list.');
};
el('saveList').onclick=()=>download(new Blob([JSON.stringify({version:1,cuts},null,2)],{type:'application/json'}),'t1-cut-list.json');
el('openList').onclick=()=>el('cutFile').click();
el('cutFile').onchange=async e=>{try{
  const file=e.target.files[0];if(!file)return;
  if(file.size>2000000)throw Error('Cut list is too large.');
  const list=JSON.parse(await file.text());
  if(list.version!==1 || !Array.isArray(list.cuts) || list.cuts.length>5000 || !list.cuts.every(c=>c &&
    typeof c.name==='string' && Number.isSafeInteger(c.size) && Number.isSafeInteger(c.modified) &&
    Number.isFinite(c.start) && Number.isFinite(c.end) && c.start>=0 && c.end>c.start))throw Error('Invalid cut list.');
  list.cuts.forEach(keep);showCuts();say('Cut list loaded. Open its original recordings to review the clips.');
}catch(err){say(err.message,true);}finally{e.target.value='';}};
el('capture').onclick=async()=>{
  if(recorder){recorder.stop();return;}
  const item=demo; let stream;
  try{
    stream=await navigator.mediaDevices.getDisplayMedia({video:true,audio:true,systemAudio:'include'});
    const mime=['video/webm;codecs=vp9,opus','video/webm;codecs=vp8,opus','video/webm'].find(type=>MediaRecorder.isTypeSupported(type));
    if(!mime)throw Error('Use a browser with WebM capture support.');
    const chunks=[];const r=new MediaRecorder(stream,{mimeType:mime});recorder=r;el('capture').textContent='Stop capture';
    r.ondataavailable=e=>{if(e.data.size)chunks.push(e.data);};
    r.onstop=async()=>{stream.getTracks().forEach(t=>t.stop());el('capture').disabled=true;say('Preparing the capture for seeking…');
      let blob=new Blob(chunks,{type:r.mimeType});
      try{blob=await (await post('finalize',blob)).blob();attach(blob,item);}
      catch(e){say('Saved the raw capture. '+e.message,true);}
      finally{download(blob,item.file.name+'.webm');recorder=null;el('capture').textContent='Record window';el('capture').disabled=false;}};
    stream.getVideoTracks()[0].onended=()=>{if(r.state!=='inactive')r.stop();};
    r.start(1000);say(stream.getAudioTracks().length?'Recording video and shared audio.':'Recording video only. The selected source has no shared audio.',!stream.getAudioTracks().length);
  }catch(e){stream?.getTracks().forEach(t=>t.stop());recorder=null;el('capture').textContent='Record window';say(e.message,true);}
};
el('export').onclick=async()=>{
  const item=demo,format=el('format').value.toLowerCase(),a=el('from').valueAsNumber,b=el('to').valueAsNumber;
  if(!Number.isFinite(a+b)||a<0||b<=a||b>item.duration/1000+.001||a+item.offset<0||
      (Number.isFinite(video.duration)&&b+item.offset>video.duration+.001))return say('Select a range inside the recording and the capture.',true);
  exporting=true;el('export').disabled=true;say('Exporting clip…');
  try{const q=new URLSearchParams({format,start:a+item.offset,end:b+item.offset});const res=await post('export?'+q,item.blob);
    download(await res.blob(),item.file.name.replace(/\.rec$/i,'')+'-'+a.toFixed(2)+'-'+b.toFixed(2)+'.'+format);say('Clip exported.');
  }catch(e){say(e.message,true);}finally{exporting=false;el('export').disabled=!demo.blob;}
};
async function openLaunchFiles(){
  const headers={'X-Studio-Key':key};
  const response=await fetch('/api/opened',{headers});
  if(!response.ok)throw Error('Open the local address that the studio shows at startup.');
  for(const meta of await response.json()){
    const r=await fetch('/api/opened/'+meta.id,{headers});
    if(!r.ok)throw Error('Cannot read '+meta.name);
    importFiles([new File([await r.blob()],meta.name,{lastModified:meta.modified})]);
    await pending;
  }
}
draw();requestAnimationFrame(frame);openLaunchFiles().catch(e=>say(e.message,true));
