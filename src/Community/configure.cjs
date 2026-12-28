'use strict';
// Local-only helper. Never contacts the host or prints the secret.
const fs = require('node:fs');
const path = require('node:path');
const { randomBytes } = require('node:crypto');
const { createInterface } = require('node:readline/promises');
function prepare(address, destination) {
  const url = new URL(address);
  if (url.protocol!=='https:' || url.username || url.password || url.pathname!=='/' || url.search || url.hash ||
      !url.hostname.endsWith('.apps.bot-hosting.cloud') || url.port)
    throw Error('Use the canonical HTTPS address from Domains on apps.bot-hosting.cloud.');
  const privateDir=path.join(destination,'Private upload');
  const client=path.join(destination,'CommunityServer.txt');
  if(fs.existsSync(client)||fs.existsSync(privateDir))
    throw Error('Setup files already exist. Keep them safe. Move them before generating a different code.');
  fs.mkdirSync(privateDir,{mode:0o700});
  for(const file of ['index.js','places.txt'])fs.copyFileSync(path.join(__dirname,file),path.join(privateDir,file),fs.constants.COPYFILE_EXCL);
  const code=randomBytes(32).toString('hex');
  fs.writeFileSync(path.join(privateDir,'access-code.txt'),code+'\n',{flag:'wx',mode:0o600});
  fs.writeFileSync(client,url.origin+'\n'+code+'\n',{flag:'wx',mode:0o600});
}
async function main(){
  const prompt=createInterface({input:process.stdin,output:process.stdout});
  try {
    const address=(await prompt.question('Paste your Bot-Hosting HTTPS address from Domains, or press Enter to cancel.\n> ')).trim();
    if(!address)return;
    prepare(address,path.dirname(__dirname));
    console.log('Upload the THREE FILES inside Private upload to the root of your separate Node 24 application. Start it, then run Pip.exe and turn on Community. Keep CommunityServer.txt and access-code.txt private.');
  } catch(error) {
    console.error(error instanceof TypeError?'Invalid address. Use the HTTPS address in Domains.':error.message);
    process.exitCode=1;
  } finally {prompt.close();}
}
if (require.main === module) main();
module.exports={prepare};
