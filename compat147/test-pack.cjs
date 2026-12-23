const {queuePack}=require('../src/main/services/mods/pack147.ts');
const {BsmZipExtractor}=require('../src/main/models/bsm-zip-extractor.class.ts');
const fs=require('node:fs/promises'),path=require('node:path'),os=require('node:os'),assert=require('node:assert/strict');
(async()=>{
 const zip=path.resolve(process.argv[2]), root=await fs.mkdtemp(path.join(os.tmpdir(),'bs147-test-'));
 try {
  await assert.rejects(queuePack(root,'1.40.8',zip),/Requires/);
  await assert.rejects(queuePack(root,'1.47.0',__filename),/SHA-256/);
  await assert.rejects(queuePack(root,'1.47.0',zip),/Missing/);
  const deps={Plugins:'BSML SiraUtil SongCore CustomJSONData AssetBundleLoadingTools BS_Utils CameraUtils Camera2',Libs:'BeatSaberPlaylistsLib BeatSaverSharp SongDetailsCache Unity.XR.Hands OpenVR protobuf-net 0Harmony'};
  for(const [folder,names] of Object.entries(deps)){
    await fs.mkdir(path.join(root,folder));
    for(const name of names.split(' '))await fs.writeFile(path.join(root,folder,name+'.dll'),'original');
  }
  const dir=path.join(root,'IPA/Pending/Plugins'), conflict=path.join(dir,'Tweaks55.dll');
  await fs.mkdir(dir,{recursive:true});await fs.writeFile(conflict,'pending');
  await assert.rejects(queuePack(root,'1.47.0',zip),/conflict/);
  assert.deepEqual(await fs.readdir(dir),['Tweaks55.dll']);
  await fs.unlink(conflict);
  const files=await queuePack(root,'1.47.0',zip);
  assert.equal(files.length,19);
  assert.deepEqual(await queuePack(root,'1.47.0',zip),files);
  const backups=(await fs.readdir(root)).filter(x=>x.startsWith('BS147-backup-'));
  assert.equal(backups.length,1);
  assert.equal(await fs.readFile(path.join(root,backups[0],'Camera2.dll'),'utf8'),'original');
  const src=await BsmZipExtractor.fromPath(zip);
  try{
    assert.ok(await src.findEntry(e=>e.fileName.endsWith('.dll')));
    assert.ok(await src.findEntry(e=>e.fileName.startsWith('Plugins/')));
    await src.extract(path.join(root,'native'));
    for(const file of files)assert.deepEqual(await fs.readFile(path.join(root,'native',file)),await fs.readFile(path.join(root,'IPA/Pending',file)));
  }finally{src.close()}
  console.log('PASS: version, checksum, requirements, conflicts, backup, repeat, 19 files match native ZIP import');
 }finally{await fs.rm(root,{recursive:true,force:true})}
})().catch(e=>{console.error(e);process.exitCode=1})
