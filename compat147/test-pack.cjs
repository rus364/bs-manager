'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const version={BSVersion:'1.47.0',metadata:{store:'steam'}};
const available={BSVersion:'1.47.0',BSManifest:'3468794264916059705'};
const old={BSVersion:'1.40.8'};
async function test({oneClick,eligible}){
    assert(eligible(version));assert(!eligible(old));assert(!eligible({...version,oculus:true}));
    async function check(initial,options={}){
        const trace=[],busy=[],alerts=[];
        let installed=initial;
        const call=()=>oneClick({
            target:options.target,
            versions:{askInstalledVersions:async()=>installed,
                availableVersions$:{value:options.unlisted?[]:[old,available]},
                refreshAvailableVersions:async()=>[old]},
            downloader:{downloadVersion:async(v,store)=>{
                assert.equal(v,available);assert.equal(store,'steam');
                trace.push('Steam');
                if(!options.cancel)installed=[...installed,version];
            }},
            mods:{importMods:async(paths,v)=>{
                assert.equal(v,version);assert.equal(paths.join(''),'bsm:rus364');trace.push('Install');
            }},
            ui:{confirm:()=>!options.decline,alert:message=>alerts.push(message)},
            busy:x=>busy.push(x),refresh:()=>trace.push('Refresh')
        });
        if(options.target&&options.error)await call();else await Promise.all([call(),call()]);
        assert.deepEqual(busy,[true,false]);
        if(options.error)assert.match(alerts[0],options.error);
        else assert.equal(alerts.length,0,alerts.join(' '));
        return trace.join(',');
    }
    assert.equal(await check([old,version]),'Install,Refresh');
    assert.equal(await check([old]),'Steam,Install,Refresh');
    assert.equal(await check([old],{decline:true}),'');
    assert.equal(await check([],{cancel:true,error:/отменена/}),'Steam');
    assert.equal(await check([],{unlisted:true,error:/каталоге/}),'');
    assert.equal(await check([version,version],{error:/несколько/}),'');
    assert.equal(await check([version,version],{target:version}),'Install,Refresh');
    assert.equal(await check([],{target:old,error:/Steam/}),'');
    console.log('8 flows OK including concurrent clicks');
}
async function main(){
    await test(require('../src/renderer/services/rus364.cjs'));
    const catalog=process.argv.includes('--built')?'release/build/win-unpacked/resources/assets/jsons/bs-versions.json':'assets/jsons/bs-versions.json';
    assert(JSON.parse(fs.readFileSync(catalog)).some(v=>v.BSVersion===available.BSVersion&&v.BSManifest===available.BSManifest),'Missing Steam build in catalog');
    const spec=require('../src/main/services/mods/rus364/lock.json');
    const codec=require('../src/main/services/mods/rus364/data.cjs')(require);
    const files=new Set();
    async function read(source){
        const u=new URL(source.url);
        assert.equal(u.protocol,'https:');assert(['github.com','beatmods.com'].includes(u.host));
        for(let i=0;i<3;i++){
            try{
                const r=await fetch(source.url,{signal:AbortSignal.timeout(90000)});
                if(!r.ok)throw Error(source.file+' HTTP '+r.status);
                return codec.check(Buffer.from(await r.arrayBuffer()),source.hash,source.bytes,source.file);
            }catch(e){if(i===2)throw e;await new Promise(res=>setTimeout(res,2000))}
        }
    }
    if(process.argv.includes('--online')){
        const edits=Object.create(null);
        for(const p of spec.patches){
            const obj=JSON.parse(await read(p));
            assert.deepEqual(Object.keys(obj),[p.target]);
            assert(!edits[p.target]);
            edits[p.target]=obj[p.target];
        }
        for(const p of spec.packages){
            codec.decode(await read(p),p,edits,n=>{assert(!files.has(n));files.add(n)});
        }
        for(const name of Object.keys(spec.derived))files.add(name);
        assert.equal(files.size,spec.count);
        assert.equal([...files].filter(n=>n.startsWith('Plugins/')&&n.endsWith('.dll')).length,46);
        assert.equal([...files].filter(n=>n.startsWith('UserData/')).length,27);
        console.log('Checked',spec.packages.length+spec.patches.length,'remote sources and',files.size,'files');
    }
    if(process.argv.includes('--built')){
        const a=require('@electron/asar'),file=path.resolve('release/build/win-unpacked/resources/app.asar');
        const members=a.listPackage(file);
        for(const dll of ['resvgjs','query-process','regedit-rs']){
            const suffix=dll+'.win32-x64-msvc.node';
            assert(members.some(n=>n.endsWith(suffix)&&fs.existsSync(path.join(file+'.unpacked',n))),suffix);
        }
        for(const name of ['main','renderer']){
            const js=a.extractFile(file,path.normalize('dist/'+name+'/'+name+'.js')).toString();
            assert(js.includes('bsm:rus364')&&!js.includes('BS147-Mods.zip')&&!js.includes('previewUrl'));
        }
    }
}
main().catch(err=>{console.error(err);process.exitCode=1});
