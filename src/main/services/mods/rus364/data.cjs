'use strict';
function codec(load) {
    const z=load('node:zlib');
    const hash=b=>load('node:crypto').createHash('sha256').update(b).digest('hex');
    function check(b,h,size,name) {
        if (b.length!==size || hash(b)!==h) throw Error('Не совпадает SHA-256 или размер — '+name);
        return b;
    }
    function patch(input,desc,expected) {
        check(input,desc.before,input.length,'исходная DLL');
        if (desc.after!==expected.hash) throw Error('Версия исправления не подходит');
        const inflate=s=>z.inflateSync(Buffer.from(s,'base64'),{maxOutputLength:expected.size});
        const diff=inflate(desc.mask), literal=inflate(desc.extra), out=Buffer.alloc(expected.size);
        let off=0,a=0,b=0,c=0;
        for(const [n,t,jump] of desc.steps) {
            if(n<0||t<0||c+n+t>out.length||a+n>diff.length||b+t>literal.length)throw Error('Повреждено исправление');
            for(let i=0;i<n;i++,off++)out[c++]=diff[a++]+(input[off]??0);
            literal.copy(out,c,b,b+t);c+=t;b+=t;off+=jump;
        }
        if(c!==out.length||a!==diff.length||b!==literal.length)throw Error('Неполное исправление');
        return check(out,expected.hash,expected.size,'исправленная DLL');
    }
    function decode(data,pack,edits,store) {
        check(data,pack.hash,pack.bytes,pack.file);
        for (const [name,m] of Object.entries(pack.files)) {
            const raw=data.subarray(m.offset,m.offset+m.compressed);
            const src=m.stored?raw:z.inflateRawSync(raw,{maxOutputLength:m.sourceSize??m.size});
            check(src,m.sourceHash??m.hash,m.sourceSize??m.size,name);
            const value=edits[name]?patch(src,edits[name],m):src;
            store(name,check(value,m.hash,m.size,name));
        }
    }
    return {hash,check,decode};
}
module.exports=codec;
