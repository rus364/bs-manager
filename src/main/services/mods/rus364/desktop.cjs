'use strict';
const spec=require('./lock.json'), install=require('./install.cjs'), codec=require('./data.cjs');
let active=false;
async function installPack(root,version,progress,load,dialog) {
    if(active)throw Error('Идёт другая установка rus364.');
    active=true;
    try{
        progress(0,100,'rus364 · Проверка игры');
        const result=await install(root,version,spec,load,codec,{
            fetch:globalThis.fetch,
            progress:(n,total,fraction,name)=>progress(Math.round(95*fraction),100,
                n===total?'rus364 · Проверка и установка':'rus364 · '+n+'/'+total+' · '+name),
            confirm:async names=>(await dialog.showMessageBox({
                type:'question',title:'rus364',message:'Заменить отличающиеся файлы модов ('+names.length+')?',
                detail:names.slice(0,12).join('\n')+(names.length>12?'\n…':''),
                buttons:['Отмена','Заменить'],defaultId:0,cancelId:0
            })).response===1
        });
        const count=prefix=>result.files.filter(n=>n.startsWith(prefix)&&n.endsWith('.dll')).length;
        await dialog.showMessageBox({type:'info',title:'rus364 · Steam 1.47.0',
            message:result.changed?'Комплект установлен':'Все файлы комплекта уже установлены',
            detail:'BSIPA 4.3.8 · Плагинов '+count('Plugins/')+' · Библиотек '+count('Libs/')+
                '\nНастроек '+result.files.filter(n=>n.startsWith('UserData/')).length+' · Изменено файлов '+result.changed+
                '\n'+root+(result.unavailable.length?'\n\nЛичные модели отсутствуют, их выбор сохранён без изменений. Чтобы использовать '+result.unavailable.join(' и ')+', перенесите модели и снова нажмите rus364.':''),
            buttons:['OK']});
        return result.files;
    }finally{active=false}
}
module.exports=installPack;
