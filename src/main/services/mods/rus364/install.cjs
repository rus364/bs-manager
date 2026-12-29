'use strict';
// Shared by the desktop main process and the isolated smoke test.
async function install(root,version,spec,load,codec,ui) {
    const fs=load('node:fs'), path=load('node:path'), os=load('node:os');
    const {execFile}=load('node:child_process'), run=load('node:util').promisify(execFile);
    const {hash,check,decode}=codec(load);
    const abort=new AbortController();
    if(version!==spec.version||process.platform!=='win32')throw Error('Требуется Beat Saber 1.47.0 для Windows.');
    root=fs.realpathSync(root);
    const exists=p=>fs.lstatSync(p,{throwIfNoEntry:false});
    const exe='Beat Saber.exe',core='Beat Saber_Data/Managed/UnityEngine.CoreModule.dll';
    function safe(base,name) {
        const parts=name.split('/');
        if(parts.some(p=>!p||p==='.'||p==='..'||/[\\:*?"<>|]/.test(p)))throw Error('Недопустимый путь '+name);
        let f=base;
        for(const [i,n] of parts.entries()){
            f=path.join(f,n);
            const st=exists(f);
            if(st && (st.isSymbolicLink() || (i<parts.length-1?!st.isDirectory():!st.isFile())))
                throw Error('Проверьте ссылку или тип пути — '+f);
        }
        return f;
    }
    const current=(f)=>exists(f)?fs.readFileSync(f):null;
    const gameHash=n=>hash(fs.readFileSync(safe(root,n)));
    function checkGame() {
        if(gameHash(exe)!==spec.exe || gameHash('Beat Saber_Data/globalgamemanagers')!==spec.data)
            throw Error('Другая сборка игры. Нужна Steam 1.47.0 (38915). Файлы игры не заменялись.');
        const pending=path.join(root,'IPA','Pending');
        if(exists(pending)){
            if(exists(pending).isSymbolicLink() || fs.readdirSync(pending,{recursive:true,withFileTypes:true}).some(s=>!s.isDirectory()))
                throw Error('Есть изменения IPA/Pending. Сначала примените их запуском игры и закройте её.');
        }
    }
    async function idle() {
        const {stdout}=await run(path.join(process.env.SystemRoot,'System32','tasklist.exe'),
            ['/FO','CSV','/NH','/FI','IMAGENAME eq Beat Saber.exe'],{windowsHide:true,timeout:15000});
        if(/"Beat Saber\.exe"/i.test(stdout))throw Error('Закройте Beat Saber и повторите установку.');
    }
    checkGame(); await idle();
    const stage=fs.mkdtempSync(path.join(os.tmpdir(),'rus364-'));
    const touched=[],plan=[],dirs=[],created=new Map();
    const store=(n,data)=>{
        if(created.has(n.toLowerCase()))throw Error('Дубликат '+n);
        const f=safe(stage,n);
        fs.mkdirSync(path.dirname(f),{recursive:true});
        fs.writeFileSync(f,data,{flag:'wx'});
        created.set(n.toLowerCase(),n);
    };
    const sources=[...spec.patches,...spec.packages];
    const tally=sources.reduce((s,x)=>s+x.bytes,0);
    let received=0,workers=[],complete=0;
    async function get(entry) {
        for(let retry=0;retry<3;retry++){
            if(abort.signal.aborted)throw Error('Загрузка остановлена.');
            try{
                const res=await ui.fetch(entry.url,{signal:AbortSignal.any([abort.signal,AbortSignal.timeout(120000)]),credentials:'omit',cache:'no-store'});
                if(!res.ok)throw Error('HTTP '+res.status);
                if(Number(res.headers.get('content-length'))>entry.bytes)throw Error('Неожиданный размер');
                const chunks=[];let len=0;
                for await(const part of res.body){
                    len+=part.length;
                    if(len>entry.bytes)throw Error('Превышен размер');
                    chunks.push(part);
                }
                const b=check(Buffer.concat(chunks),entry.hash,entry.bytes,entry.file);
                received+=len;
                ui.progress(++complete,sources.length,received/tally,entry.file);
                return b;
            }catch(e){
                if(retry===2)throw Error(entry.file+' — '+e.message);
                await new Promise(resolve=>setTimeout(resolve,(retry+1)*900));
            }
        }
    }
    async function prepareIPA() {
        if(exists(safe(root,'winhttp.dll'))){
            for(const n of ['winhttp.dll','Beat Saber_Data/Managed/IPA.Loader.dll','Beat Saber_Data/Managed/IPA.Injector.dll']){
                if(!exists(safe(root,n)) || gameHash(n)!==spec.derived[n].hash)throw Error('Установлена другая версия загрузчика. Нужен BSIPA 4.3.8 или чистая игра.');
            }
            return false;
        }
        if(exists(safe(root,'Beat Saber_Data/Managed/IPA.Loader.dll')))throw Error('Обнаружен неполный BSIPA. Исправьте загрузчик перед установкой.');
        for(const n of [exe,'Beat Saber_Data/app.info',core]){
            const f=safe(stage,n);
            fs.mkdirSync(path.dirname(f),{recursive:true});
            fs.copyFileSync(safe(root,n),f,fs.constants.COPYFILE_EXCL);
        }
        await run(safe(stage,'IPA.exe'),[safe(stage,exe),'-n'],{cwd:stage,windowsHide:true,timeout:60000});
        if(hash(fs.readFileSync(safe(stage,core)))!==gameHash(core)) throw Error('Неожиданное изменение игрового модуля. Установка отменена.');
        for(const [n,d] of Object.entries(spec.derived)) {
            if(!d.source.startsWith('IPA/'))continue;
            if(hash(fs.readFileSync(safe(stage,n)))!==d.hash)throw Error('BSIPA не подготовил '+n);
        }
        return true;
    }
    function merge(dst,src){
        if(!src||typeof src!=='object'||Array.isArray(src))return src;
        const result=Object.assign(Object.create(null),dst&&typeof dst==='object'&&!Array.isArray(dst)?dst:{});
        for(const [k,v] of Object.entries(src)){
            if(['__proto__','constructor','prototype'].includes(k))throw Error('Ошибка параметра конфигурации');
            result[k]=merge(result[k],v);
        }
        return result;
    }
    const unavailable=[];
    function settings(name,data,old){
        const parse=b=>JSON.parse(b.toString('utf8').replace(/^\uFEFF/,''));
        const patch=parse(data);
        if(name==='UserData/CustomSabersLite.json'&&!fs.existsSync(path.join(root,'CustomSabers','Crowbar L + Iron R.saber'))){
            delete patch.CurrentlySelectedSaber;unavailable.push('Crowbar L + Iron R');
        }
        if(name==='UserData/CustomNotes.json'&&!fs.existsSync(path.join(root,'CustomNotes',patch.LastNote))){
            delete patch.LastNote;unavailable.push('Headcrab Notes');
        }
        const obj=old?parse(old):{};
        const newValue=merge(obj,patch);
        if(old&&JSON.stringify(newValue)===JSON.stringify(obj))return old;
        return Buffer.from(JSON.stringify(newValue,null,2)+'\n','utf8');
    }
    function planFile(name) {
        const dest=safe(root,name),old=current(dest),isCfg=name.startsWith('UserData/');
        let data=fs.readFileSync(safe(stage,name));
        if(isCfg)data=settings(name,data,old);
        if(old?.equals(data))return;
        // Preserve the reviewed full builds with private model masks or audio.
        if(old && spec.retain?.[name]===hash(old))return;
        plan.push({name,dest,isCfg,data,old});
    }
    function put(f,data) {
        const temp=f+'.rus364-'+load('node:crypto').randomUUID()+'.tmp';
        fs.writeFileSync(temp,data,{flag:'wx'});
        try{fs.renameSync(temp,f)}finally{if(exists(temp))fs.unlinkSync(temp)}
    }
    try{
        const delta=Object.create(null);
        for(const patch of spec.patches){
            const changes=JSON.parse((await get(patch)).toString('utf8'));
            if(Object.keys(changes).length!==1 || !Object.hasOwn(changes,patch.target) || delta[patch.target])
                throw Error('Неверная поправка для '+patch.target);
            delta[patch.target]=changes[patch.target];
        }
        const jobs=[...spec.packages];
        async function fetchPack(){
            while(jobs.length&&!abort.signal.aborted){
                const p=jobs.shift();
                decode(await get(p),p,delta,store);
            }
        }
        workers=Array.from({length:4},fetchPack);
        await Promise.all(workers);
        const newIPA=await prepareIPA();
        for(const [name,d] of Object.entries(spec.derived)){
            const source=fs.readFileSync(safe(stage,d.source));
            const value=d.size?source.subarray(d.offset,d.offset+d.size):source;
            if(hash(value)!==d.hash)throw Error('Контрольная сумма '+name);
            if(!exists(safe(stage,name)))store(name,value);
            else created.set(name.toLowerCase(),name);
        }
        if(created.size!==spec.count)throw Error('Пакет неполон');
        // Keep only the loader's own required uninstall information, never game binaries in the distribution.
        if(newIPA){
            const backups=path.join(stage,'IPA','Backups');
            for(const sub of fs.readdirSync(backups,{recursive:true,withFileTypes:true})){
                if(!sub.isFile())continue;
                const n=path.relative(stage,path.join(sub.parentPath,sub.name)).split(path.sep).join('/');
                if(!n.startsWith('IPA/Backups/'))throw Error('Неверный путь BSIPA');
                created.set(n.toLowerCase(),n);
            }
        }
        for(const n of created.values())planFile(n);
        const replaced=plan.filter(x=>x.old&&!x.isCfg);
        if(replaced.length && !await ui.confirm(replaced.map(x=>x.name)))throw Error('Отмена без изменения игры.');
        await idle();checkGame();
        for(const entry of plan){
            const {name,dest,old,data}=entry;
            safe(root,name);
            const actual=current(dest);
            if(old?!actual?.equals(old):actual!==null)throw Error('Файл изменился во время установки — '+name);
            let dir=path.dirname(dest);
            while(!exists(dir)){dirs.push(dir);dir=path.dirname(dir)}
            fs.mkdirSync(path.dirname(dest),{recursive:true});
            put(dest,data);touched.push(entry);
            if(!fs.readFileSync(dest).equals(data))throw Error('Не удалось проверить '+name);
        }
        return {files:[...created.values()],changed:plan.length,newIPA,unavailable};
    }catch(err){
        abort.abort();await Promise.allSettled(workers);
        const broken=[];
        for(const {name,dest,old,data} of touched.reverse()){
            try{
                if(!fs.readFileSync(dest).equals(data))throw Error('changed');
                if(old)put(dest,old);else fs.unlinkSync(dest);
            }catch{broken.push(name)}
        }
        for(const dir of dirs){try{fs.rmdirSync(dir)}catch{}}
        if(broken.length)throw Error(err.message+' Проверить вручную — '+broken.join(', '));
        throw err;
    }finally{
        if(path.dirname(stage)===os.tmpdir()&&path.basename(stage).startsWith('rus364-'))
            fs.rmSync(stage,{recursive:true,force:true,maxRetries:3});
    }
}
module.exports=install;
