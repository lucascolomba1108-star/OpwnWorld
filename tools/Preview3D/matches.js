// Packed clips come directly from the skinned meshes in SceneExport.
window.showMatch=async function({pack,sceneName,data,U,state,placeCamera,draw,stage,loader}){
  const style=document.createElement('style');
  style.textContent=`
  .match{position:fixed;z-index:6;left:50%;transform:translateX(-50%);width:min(94vw,570px);color:white;background:#0d1c2dee;border-radius:14px;box-shadow:0 4px 16px #0003;font:600 14px system-ui;text-align:center;box-sizing:border-box;padding:10px}
  .match div{display:flex;gap:6px;align-items:center;justify-content:center}
  .match button,.match select{background:#28415d;color:white;border:0;border-radius:8px;font:inherit;padding:10px 8px;flex:1;min-width:0}
  .match button:first-child{background:#adfdba;color:#092a26}
  .match strong{font-size:18px;font-variant-numeric:tabular-nums}
  .match span{flex:1;font-size:13px;color:#bce3ff}
  .match span:last-child{color:#ffbab6}
  .match input{width:100%;accent-color:#adfdba;margin:8px 0}
  @media(max-width:480px){.match,.match span{font-size:11px}.match strong{font-size:14px}.match button,.match select{padding:10px 3px}}
  `;
  document.head.append(style);
  const panel=(where,html)=>{
    const el=document.createElement('section');
    el.className='match';el.style[where]='10px';el.innerHTML=html;document.body.append(el);return el;
  };
  const top=panel('top','<div><span></span><strong>Preparando partida…</strong><span></span></div>');
  top.querySelectorAll('span').forEach((el,i)=>el.textContent=data.teams[i]);
  const bar=panel('bottom','<output></output><input type="range" aria-label="Tempo" step=".001" min="0"><div><button>Pausar</button><button>1×</button><button>Câmera</button><select aria-label="Esporte"><option value="futebol">Futebol</option><option value="basquete">Basquete</option><option value="volei">Vôlei</option></select></div>');
  const [pause,rate,mode]=bar.querySelectorAll('button'),seek=bar.querySelector('input'),sport=bar.querySelector('select');
  sport.value=sceneName;
  sport.onchange=()=>{location.hash=sport.value;location.reload()};
  let time=0,prev=0,paused=false,speed=1,wide=false;
  const end=seek.max=data.tape.length;
  pause.onclick=()=>{
    if(time>=end){time=0;paused=true}
    paused=!paused;pause.textContent=paused?'Seguir':'Pausar';
  };
  rate.onclick=()=>{speed=speed===1?4:speed===4?12:1;rate.textContent=speed+'×'};
  mode.onclick=()=>{wide=!wide;render()};
  seek.oninput=()=>{time=+seek.value;render()};
  const players=[];
  for(const name of ['Azul0','Coral0']){
    const {bytes,data:clip}=pack[name];
    const raw=await new Response(new Blob([Uint8Array.from(atob(bytes),c=>c.charCodeAt(0))]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer();
    const atlas=await loader.loadAsync(clip.textures[clip.materials[clip.batches.find(b=>b.cast).material].tex].file);
    atlas.colorSpace=THREE.SRGBColorSpace;atlas.magFilter=atlas.minFilter=THREE.NearestFilter;
    const mat=new THREE.MeshStandardMaterial({map:atlas});
    const frames=clip.frames.map(frame=>frame.map((batch,i)=>{
      if(!batch||clip.materials[clip.batches[i].material].transparent)return null;
      const [pos,nrm,uv,idx]=batch,g=new THREE.BufferGeometry();
      g.setAttribute('position',new THREE.BufferAttribute(Float32Array.from(new Int16Array(raw,...pos),x=>x*.001),3));
      g.setAttribute('normal',new THREE.BufferAttribute(new Int8Array(raw,...nrm),3,true));
      g.setAttribute('uv',new THREE.BufferAttribute(new Float32Array(raw,...uv),2));
      g.setIndex(new THREE.BufferAttribute(new Uint32Array(raw,...idx),1));return g;
    }));
    for(let i=0;i<data.count;i++){
      const actor=new THREE.Group();U.add(actor);
      const meshes=frames[0].map(g=>{
        if(!g)return null;
        const mesh=new THREE.Mesh(g.clone(),mat);mesh.frustumCulled=false;mesh.castShadow=true;actor.add(mesh);return mesh;
      });
      players.push({actor,meshes,frames});
    }
  }
  const ball=new THREE.Mesh(new THREE.SphereGeometry(.18,18,12),new THREE.MeshStandardMaterial({color:sceneName==='basquete'?0xff7117:0xffffff}));
  ball.castShadow=true;U.add(ball);
  const shadow=new THREE.Mesh(new THREE.CircleGeometry(.2,16),new THREE.MeshBasicMaterial({color:0x132b3b}));
  shadow.rotation.x=-Math.PI/2;U.add(shadow);
  state.yaw=0;state.pitch=43;
  function render(){
    const i=Math.min(end-1,Math.floor(time)),play=data.tape[i],t=(time-i)*40,k=Math.floor(t);
    const a=play.frames[k],b=play.frames[Math.min(k+1,40)],v=j=>(a[j]+(b[j]-a[j])*(t-k))*.01;
    ball.position.set(v(0),v(1),v(2));shadow.position.set(v(0),.05,v(2));
    players.forEach(({actor,meshes,frames},n)=>{
      const o=n*4+3;
      actor.position.set(v(o),0,v(o+1));
      const angle=a[o+3]*.01, delta=b[o+3]*.01-angle;
      actor.rotation.y=angle+Math.atan2(Math.sin(delta),Math.cos(delta))*(t-k);
      const kind=data.poses[a[o+2]], hit=kind==="Dive"?.84:kind==="Shot" && t<10?.04:.64;
      const contact=["Dive","Block","Strike","Shot","Spike"].includes(kind);
      let phase=time*data.duration/(kind==='Ready'?Math.PI*.5:1.6)+n*.37;
      if(kind==='Run'){
        let distance=0;
        for(let h=0;h<=k;h++){
          const row=play.frames[h],next=play.frames[Math.min(40,h+1)];
          distance+=Math.hypot(next[o]-row[o],next[o+1]-row[o+1])*(h===k?t-k:1);
        }
        phase=n*.37+distance/280;
      }
      const sample=contact?Math.max(0,Math.min(31,(t-hit*40)*2+16)):32*(phase%1);
      const offset=32*a[o+2], index=Math.floor(sample);
      const first=frames[offset+index],second=frames[offset+(index+1)%32];
      meshes.forEach((m,j)=>{
        if(!m)return;
        const g=first[j],next=second[j];
        if(!g){m.visible=false;return}
        m.visible=true;
        if(m.geometry.attributes.position.count!==g.attributes.position.count){
          m.geometry.dispose();m.geometry=g.clone();
        }
        const out=m.geometry;
        out.setIndex(g.index);out.setAttribute('uv',g.attributes.uv);
        const mix=next && next.attributes.position.count===g.attributes.position.count?sample-index:0;
        for(const attr of ['position','normal']){
          const dst=out.attributes[attr],src=g.attributes[attr].array;
          if(!mix)dst.array.set(src);
          else {
            const to=next.attributes[attr].array;
            for(let h=0;h<src.length;h++)dst.array[h]=src[h]+mix*(to[h]-src[h]);
          }
          dst.needsUpdate=true;
        }
      });
    });
    const ar=stage.clientWidth/stage.clientHeight;
    state.fx=wide?0:v(0)*.86;state.fz=wide?0:v(2)*.77;state.fy=wide?0:1;
    state.zoom=wide?Math.max((data.half+2)/ar,data.width+4):Math.max(5,Math.min(13,8/ar));
    top.querySelector('strong').textContent=play.scores[k];
    bar.querySelector('output').textContent=time>=end?'Fim de jogo':(k>=34?play.label:'Lance '+(i+1)+' / '+end);
    if(time>=end){paused=true;pause.textContent='Rever'}
    else if(paused)pause.textContent='Seguir';
    seek.value=time;
    placeCamera();draw();
  }
  function tick(now){
    if(!paused){
      time=Math.min(end,time+Math.min(.15,(now-prev)*.001)*speed/data.duration);
      render();
    }
    prev=now;requestAnimationFrame(tick);
  }
  render();requestAnimationFrame(tick);
};
