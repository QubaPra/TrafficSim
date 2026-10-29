/* Pure prototype state. No Unity map format or traffic simulation. */
(function (root) {
  'use strict';
  const clone = value => JSON.parse(JSON.stringify(value));
  const templates = [
    ...[['one','1',1,0],['two-way','1 + 1',1,1],['two','2',2,0],['three','2 + 1',2,1],['four','2 + 2',2,2],['merge-in','1 → 2',2,0],['merge-out','2 → 1',2,0]].map(([id,label,forward,backward]) => ({id, label, type:'road', category:'roads', sub:'roads',forward,backward, description:id==='merge-in'?'Dołączenie pasa':id==='merge-out'?'Zwężenie':backward?'Dwukierunkowa':'Jednokierunkowa'})),
    ...[['t-11','1+1 × 3T',1,3,false],['x-11','1+1 × 4T',1,4,false],['x-22','2+2 × 4T',2,4,false],['r-11','1+1 × 4R',1,4,true],['r-22','2+2 × 4R',2,4,true]].map(([id,label,lanes,arms,round]) => ({id,label,type:'junction',category:'roads',sub:'junctions',lanes,arms,round,description:round?'Rondo':'Skrzyżowanie'})),
    ...[['vehicle-signal','Zwykłe','vehicle'],['pedestrian-signal','Dla pieszych','pedestrian']].map(([id,label,kind])=>({id,label,type:'signal',category:'elements',sub:'signals',kind,description:'Sygnalizator'})),
    ...[['built-up','Teren zabudowany'],['expressway','Droga ekspresowa'],['motorway','Autostrada'],['speed','Prędkość'],['priority','Pierwszeństwo'],['yield','Ustąp'],['stop','STOP']].map(([id,label])=>({id,label,type:'sign',category:'elements',sub:'signs',description:id==='yield'?'A-7':id==='stop'?'B-20':'Znak drogowy'})),
    {id:'crossing',label:'Zwykłe',type:'crossing',category:'elements',sub:'crossings',description:'Przejście dla pieszych'},
    {id:'spawn',label:'Punkt ruchu',type:'spawn',category:'elements',sub:'spawns',description:'Źródło lub cel na końcu pasa'}
  ];
  function draft(template) {
    const t = typeof template==='string' ? templates.find(t=>t.id===template) : template;
    if(!t) throw new Error('Nieznany szablon.');
    const base={type:t.type,template:t.id,name:t.label};
    if(t.type==='road') return {...base,forward:t.forward,backward:t.backward,width:3.5,leftEdge:'shoulder',rightEdge:'shoulder',divider:'double',markings:Array.from({length:t.forward+t.backward-1},()=> 'dashed'),height:0,ramp:'smooth',taper:t.id==='merge-in'?'in':t.id==='merge-out'?'out':'none',laneAccess:Array.from({length:t.forward+t.backward},()=>['car','truck','bus','emergency'])};
    if(t.type==='junction') return {...base,arms:t.arms,lanes:t.lanes,round:t.round,diameter:20,radius:8,ringLanes:t.lanes,paths:Array.from({length:t.arms},(_,i)=>({from:i,to:(i+1)%t.arms,enabled:true})),height:0};
    if(t.type==='signal') return {...base,kind:t.kind,color:'red',rightArrow:false,arrowOn:false,group:'',height:0};
    if(t.type==='sign') return {...base,kind:t.id,end:false,speed:50,showNumber:true,height:0};
    if(t.type==='crossing') return {...base,width:4,barWidth:.5,withSignal:t.id==='crossing-signal',height:0};
    return {...base,weight:1,lane:0,end:'end',height:0};
  }
  root.PrototypeModel={templates,draft,clone};
})(typeof window==='undefined'?globalThis:window);
