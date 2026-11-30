import fs from 'node:fs/promises';
import path from 'node:path';
import { createRequire } from 'node:module';
const require=createRequire('C:/Users/Administrator/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/package.json');
const sharp=require('sharp');
const base='C:/Users/Administrator/Desktop/游戏策划/音游设计-Vicana';
await fs.mkdir('Assets/Vicana/Library/Audio',{recursive:true});
await fs.mkdir('Assets/Vicana/Library/Backgrounds',{recursive:true});
for(let i=1;i<=6;i++){
 const audio=(await fs.readdir(base+'/music')).find(n=>n.startsWith(i+'-'));
 const art=(await fs.readdir(base+'/background')).find(n=>n.startsWith(String(i)));
 await fs.copyFile(path.join(base,'music',audio),`Assets/Vicana/Library/Audio/Song${i}.wav`);
 const meta=await sharp(path.join(base,'background',art)).metadata();
 await sharp(path.join(base,'background',art)).rotate().resize(1600,900,{fit:'cover',position:'centre'}).jpeg({quality:92}).toFile(`Assets/Vicana/Library/Backgrounds/Song${i}.jpg`);
 await sharp(`Assets/Vicana/Library/Backgrounds/Song${i}.jpg`).resize(480,270).jpeg({quality:88}).toFile(`Assets/Vicana/Library/Backgrounds/Thumb${i}.jpg`);
 console.log(i,audio,art,meta.width,meta.height);
}
