'use strict';
// Use BSManager's normal Steam flow. A cancelled login can resolve the download promise.
const version='1.47.0',manifest='3468794264916059705';
function eligible(v){
    return v?.BSVersion===version && !v.oculus && (!v.metadata?.store||v.metadata.store==='steam');
}
let active=false;
async function oneClick({downloader,versions,mods,target,busy,refresh,ui=window}) {
    if(active||downloader?.downloadingVersion)return;
    active=true;
    busy(true);
    try{
        const choose=list=>{
            const matches=list.filter(eligible);
            if(matches.length>1)throw Error('Найдено несколько копий 1.47.0. Выберите нужную версию и нажмите rus364 в разделе Mods.');
            return matches[0];
        };
        let v=target||choose(await versions.askInstalledVersions());
        if(v&&!eligible(v))throw Error('Нужна Steam 1.47.0 для Windows.');
        const prompt=v?'Установить rus364 в «'+(v.name||v.BSVersion)+'» (Steam 1.47.0)?':
            'Скачать Beat Saber 1.47.0 через Steam и установить rus364?\nНужна купленная игра. BSManager может запросить вход в Steam.';
        if(!ui.confirm(prompt+'\n\nЗакройте игру. BSIPA, 46 плагинов, библиотеки и 27 наборов настроек из GitHub и BeatMods займут около 98 МиБ трафика. BeatLeader будет хранить последнее успешное прохождение каждой сложности и режима. Значения из комплекта заменят соответствующие настройки. Песни, модели и профили сохранятся.'))return;
        if(!v){
            const find=arr=>arr?.find(x=>x.BSVersion===version&&String(x.BSManifest)===manifest);
            const available=find(versions.availableVersions$?.value)||find(await versions.refreshAvailableVersions());
            if(!available)throw Error('В каталоге BSManager нет нужной Steam 1.47.0. Обновите список версий и повторите попытку.');
            await downloader.downloadVersion(available,'steam');
            v=choose(await versions.askInstalledVersions());
            if(!v){ui.alert('Установка игры отменена или не завершена. Моды не установлены.');return}
        }
        await mods.importMods(['bsm:rus364'],v);
        if(refresh)await refresh();
    } catch(err) {
        ui.alert('rus364 — '+err.message);
    } finally {
        active=false;
        busy(false);
    }
}
module.exports={eligible,oneClick};
