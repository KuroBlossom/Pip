const phrase = require('node:crypto').randomBytes(16).toString('hex');
const http2=require('node:http2'),fs=require('node:fs'),{spawn}=require('node:child_process'),path=require('node:path'),assert=require('node:assert/strict');
const folder=fs.mkdtempSync(path.resolve(__dirname,'../artifacts/pairing-test-'));
let calls=0;
const h=http2.createServer();
h.on('stream',(s,headers)=>{
  ++calls;assert.ok(calls<=4);
  assert.equal(headers[':path'],'/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream');
  assert.equal(headers.authorization,'Bearer '+phrase);
  s.resume();s.on('end',()=>{
   const response={':status':200,'content-type':'application/grpc'};
   if(calls===3){s.respond({...response,'grpc-status':'16'},{endStream:true});return}
   s.respond(response,{waitForTrailers:true});
   s.on('wantTrailers',()=>s.sendTrailers({'grpc-status':'0'}));
   s.end(Buffer.from([0,0,0,0,6,10,2,8,1,50,0]));
  });
});
async function run(step){
 const child=spawn(path.resolve(__dirname,'../artifacts/testing/Pip.exe'),['--test-auto',step,folder,String(h.address().port)],{windowsHide:true, env:{...process.env,PIP_TEST_PHRASE:phrase}});
 const code=await new Promise((resolve,reject)=>{child.on('exit',resolve);child.on('error',reject)});
 if(code)throw new Error(fs.readFileSync(path.join(folder,'issue.txt'),'utf8'));
}
h.listen(0,'127.0.0.1',async()=>{
 try{
   await run('store');await run('restore');
   assert.equal(calls,4);
   console.log("Protected storage across restarts, profile separation, game detection, reconnection, stop on authentication failure, pause, one-time mode and forget passed.");
 }catch(e){console.error(e);process.exitCode=1}finally{h.close();}
});
