const phrase = require('node:crypto').randomBytes(16).toString('hex');
const h2 = require('node:http2'), {spawn}=require("node:child_process"), path=require('node:path'), fs=require('node:fs'),assert=require("node:assert/strict");
const bin=path.join(__dirname,"../artifacts/testing/Pip.exe");
const cat=(...parts)=>Buffer.concat(parts);
const byte=(...a)=>Buffer.from(a);
const field=(n,v)=>byte(n*8,v);
const real=(n,v)=>{const b=Buffer.alloc(5);b[0]=n*8+5;b.writeFloatLE(v,1);return b};
const nested=(n,...args)=>{let b=cat(...args);assert(b.length<128);return cat(byte(n*8+2,b.length),b)};
function frame(n,{landed=0,shields=.9,qt=1,missile=1,vertical=0,oxygen=99,event=0}={}){
 const b=cat(nested(1,field(1,n)),nested(3,nested(2,nested(7,field(10,missile)),nested(8,nested(1,field(1,landed)),nested(3,real(8,vertical))),nested(10,...(shields===0?[]:[real(1,shields)])),nested(13,field(1,qt)))),nested(6,nested(1,nested(2,real(1,oxygen),real(2,100)))),nested(5,nested(1,field(1,event))),nested(12,field(1,25)));
 const size=Buffer.alloc(5);size.writeUInt32BE(b.length,1);return cat(size,b)
}

const vnum=n=>n<128?byte(n):cat(byte(128|(n&127)),vnum(Math.floor(n/128)));
const varfield=(k,n)=>cat(byte(k*8),vnum(n));
const txt=(k,t)=>nested(k,Buffer.from(t));
function extra(n,delta={}){
 const v={power:.45,h:.5,q:.3,hp:99,g:1,alt:210,speed:55,gear:1,hit:1,food:80,water:70,tipsy:0,cash:100000,cs:0,sys:'Stanton',...delta};
 const inst=nested(3,real(1,v.speed),real(2,v.h),real(3,v.q),nested(4,real(1,v.g)),real(7,v.alt));
 const ship=nested(3,nested(2,nested(7,field(9,v.hit)),nested(8,nested(1,field(2,v.gear)),inst),real(11,v.power)));
 const gauge=(k,val)=>nested(k,real(1,val),real(2,100));
 const player=nested(6,nested(1,gauge(1,v.hp),gauge(3,v.food),gauge(4,v.water),field(10,v.tipsy)),
    nested(2,varfield(4,v.cash),nested(6,nested(1,txt(2,v.sys))),field(8,v.cs)));
 const blob=cat(nested(1,field(1,n)),ship,player);
 const h=Buffer.alloc(5);h.writeUInt32BE(blob.length,1);return cat(h,blob);
}
let props={};
const changes=[{},{hit:5},{hit:1},{hit:6},{hit:1},{power:.15},{power:.55},{q:.46},{g:8},{alt:25,speed:132},{gear:3},{h:.11},{sys:"Pyro"},{cs:2},{cash:180000},{cash:80000},{food:10},{water:10},{tipsy:1},{hp:28}];
const extras=cat(...changes.map((patch,i)=>extra(i+1,Object.assign(props,patch))));
const precise=(n,v)=>{const b=Buffer.alloc(9);b[0]=n*8+1;b.writeDoubleLE(v,1);return b};
function voyage(n,state,eta,distance,cal=.3) {
 const nav=nested(13,field(1,state),real(2,1),real(3,cal),nested(4,txt(2,'ArcCorp')),
   ...(eta==null?[]:[real(5,eta)]),...(distance==null?[]:[precise(6,distance)]));
 const ship=nested(3,nested(2,txt(1,'Test craft'),nested(8,nested(1),nested(3,nested(5,real(2,.5)))),nav));
 const pod=(type,count)=>nested(5,field(1,type),field(2,count));
 const weapons=nested(4,pod(1,n>=9?2:6),pod(2,2));
 const contract=nested(7,field(1,n>=12?2:1),...(n==1||n==12?[nested(2,txt(1,'XYZ'),txt(2,'Local haul'),nested(4,txt(1,n===12?'Deliver 3/5 boxes to Area18':'Collect cargo')),field(5,n===12?2:1),field(6,4),varfield(7,1000000))]:[]));
 const actor=nested(6,nested(2,field(1,n>=10?2:3),contract),nested(3,field(3,n>=11?0:1)));
 const b=cat(nested(1,field(1,n),varfield(2,n===13?700000:n*1000)),ship,weapons,actor);
 const size=Buffer.alloc(5);size.writeUInt32BE(b.length,1);return cat(size,b);
}
const quantum=cat(voyage(1,2),voyage(2,3),voyage(3,3,null,null,1),voyage(4,4,83.9,18765432123),
  voyage(5,4,29,5800000000),voyage(6,4),voyage(7,4,9.6,1887000),voyage(8,5),
  voyage(9,2),voyage(10,2),voyage(11,2),voyage(12,2),voyage(13,2));
// Full wire-level power + weapon fixtures. An empty power message means all buses off.
function ship(n,delta={}){
 const v={thr:1,qt:2,on:true,gun:true,shield:true,ready:true,mode:3,master:2,spool:true,wpn:1,shld:1,level:.9,hit:1,pwr:1,landed:false,pods:8,...delta};
 const power=nested(9,...(v.on?[field(1,1),field(2,1),field(4,1),field(7,1),
   ...(v.gun?[field(3,1)]:[]),...(v.shield?[field(8,1),field(9,1)]:[])]:[]));
 const warnings=nested(7,field(1,v.pwr),field(2,v.wpn),field(3,v.thr),field(4,v.shld),field(9,v.hit));
 const state=nested(2,txt(1,'Test ship'),warnings,nested(8,nested(1,field(1,+v.landed))),power,
  nested(10,...(v.level?[real(1,v.level)]:[])),nested(12,field(1,v.master),field(2,+v.spool)),nested(13,field(1,v.qt)));
 const weapons=nested(4,nested(4,field(2,+v.gun),field(3,+v.ready),field(4,1)),nested(5,field(1,1),field(2,v.pods)));
 const body=cat(nested(1,varfield(1,n)),nested(3,state),weapons,nested(6,nested(2,field(1,3),field(5,v.mode))));
 const size=Buffer.alloc(5);size.writeUInt32BE(body.length,1);return cat(size,body);
}
const off={on:false,mode:1,gun:false,ready:false,level:0,wpn:6,shld:6,pwr:2,pods:0};
const starting={level:0,wpn:6,shld:6,ready:false};
const stow={gun:false,ready:false,mode:2,wpn:6,pods:0};
const quiet=cat(ship(1),ship(20,{level:0,wpn:5,shld:5}),ship(23,off),ship(53,off),
 ship(55,starting),ship(91,starting),ship(102),ship(130,stow),ship(160,stow),ship(180,{wpn:6}),
 ship(210),ship(250,{shield:false,level:0,shld:6}),ship(278,{shield:false,level:0,shld:6}),
 ship(310),ship(350,{master:1,spool:false,wpn:6,shld:6,level:0}),ship(400,{master:1,wpn:6,level:0}),
 ship(480),ship(530,{wpn:6}),ship(570,{wpn:6}),ship(610));
const drive=cat(ship(1),ship(20,{thr:5}),ship(29,{thr:6,qt:3}),ship(60,{thr:6,qt:3}),
 ship(63,{qt:4}),ship(106,{qt:4,thr:6}),ship(158,{qt:5,thr:6}),ship(192,{qt:5,thr:6}),
 ship(212),ship(222,{thr:5}),ship(311,{thr:6}),ship(338),ship(365,{thr:5}),ship(387,{thr:6}));
const battle=cat(ship(1),ship(50,{level:0,hit:5,shld:6}),ship(58,{level:0,shld:6}),
 ship(90,{level:.26}),ship(111,{hit:5,wpn:5}),ship(125,{wpn:6}),ship(140,{wpn:6}),ship(155),ship(177,{pods:3}));
let mode="valid";
const streamData=cat(frame(1,{landed:1}),frame(2),frame(3,{qt:4}),frame(4,{shields:0}),frame(5,{shields:0}),frame(6,{missile:5}),frame(7,{missile:6}),frame(8,{oxygen:60}),frame(9,{vertical:-5.5}),frame(10,{landed:1}),frame(11,{landed:1}),frame(27),frame(37,{vertical:-1.2}),frame(38,{landed:1}),frame(39,{event:6}),frame(40,{event:2}),frame(41,{event:5}));
const server=h2.createServer();
let visited=0;
server.on('stream',(s,h)=>{
 visited++;
 assert.equal(h[':path'],"/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream");
 assert.equal(h.authorization,'Bearer '+phrase);
 assert.equal(h['content-type'],"application/grpc");assert.equal(h.te,"trailers");
 let data=Buffer.alloc(0);s.on("data",c=>data=cat(data,c));s.on("end",()=>{
  assert.deepEqual(data,Buffer.alloc(5));
  const headers={":status":200,"content-type":"application/grpc"};
  if(mode==='denied'){s.respond({...headers,'grpc-status':'16'},{endStream:true});return}
  if(mode==='bad'){s.respond(headers);s.end(byte(0,255,255,255,255));return}
  s.respond(headers,{waitForTrailers:true});s.on('wantTrailers',()=>s.sendTrailers({'grpc-status':'0'}));
  if(mode==='drive'){s.end(drive);return}
  if(mode==='quiet'){s.end(quiet);return}
  if(mode==='battle'){s.end(battle);return}
  if(mode==='quantum'){s.end(quantum);return}
  if(mode==='extra'){s.end(extras);return}
  s.write(streamData.subarray(0,2));setTimeout(()=>{s.write(streamData.subarray(2,15));s.end(streamData.subarray(15))},5);
 });
});
async function test(type,expected){
 mode=type;
 const log=path.join(__dirname,'../artifacts/feed-'+type+'.txt');
 const child=spawn(bin,['--test-feed',String(server.address().port),log],{windowsHide:true, env:{...process.env,PIP_TEST_PHRASE:phrase}});
 const code=await new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',resolve)});
 const result=fs.readFileSync(log,'utf8');
 console.log(type,code,result||'(silent)');
 if(type==='denied'||type==='bad'){assert.equal(code,2);assert(result.startsWith(expected));}
 else {assert.equal(code,0);assert.equal(result,expected);}
}
server.listen(0,'127.0.0.1',async()=>{
 try{
  await test('valid','Launch,Jump,Drop,Missile,Danger,Bump,Launch,Land,Down,Lost,Safe');
  await test('denied','SessionError Check the telemetry passphrase');
  await test('bad','InvalidDataException');
  await test('extra','Hit,Barrage,Critical,Repair,Refill,Strain,Low,Approach,LowFuel,Pyro,Crime,Gain,Spend,Hungry,Thirsty,Tipsy,Health');
  await test('quantum','Tracking,Aligned,Jump,Near,Final,Drop,Flares,Eva,Air,Objective,Deadline');
  await test('quiet','');
  await test('battle','Shields,Restored,Hit,SystemFault,Flares');
  await test('drive','Jump,Drop,SystemFault');
  assert.equal(visited,8);
 }catch(ex){console.error(ex);process.exitCode=1}finally{server.close();}
});
