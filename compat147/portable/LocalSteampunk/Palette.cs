using HarmonyLib;
using UnityEngine;
using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using U=UnityEngine.Object;

namespace LocalSteampunk {
public sealed partial class Blade {
 readonly List<Hand> hands=new List<Hand>(2);
 static readonly Type controllerType=AccessTools.TypeByName("CustomSabersLite.Components.LiteSaberModelController");
 sealed class Hand {
  public Component controller;
  public ColorManager manager;
  public Func<Color> overrideColor;
  public Saber saber;
  public Color previous;
  public readonly List<Material> emitters=new List<Material>();
  public Pigment pigment;
  public bool ready;
  float next;
  public void UpdateColor(){
   if(!controller || !saber || manager==null)return;
   Color c=overrideColor();
   // CSL stores only explicit SiraUtil overrides. Its default field is transparent black.
   if(c.a<=0)c=manager.ColorForSaberType(saber.saberType);
   c.a=1;
   if(ready && (previous==c || Time.unscaledTime<next))return;
   if(pigment!=null){
    pigment.Apply(c);
    // Limit uploads for animated colour events on the full patina atlas.
    if(pigment.map)next=Time.unscaledTime+.05f;
   }
   foreach(var m in emitters){
    if(!m)continue;
    if(m.shader.name=="Custom/SaberBlade")m.SetColor("_TintColor",c*.82f+Color.white*.18f);
    else{
     Color v=m.name.Contains(" shell ")?c*1.65f:m.name.Contains(" core ")?c*.75f+Color.white*.16f:c*.82f;
     v.a=1;m.SetColor("_Color",v);
    }
   }
   if(!ready)Log("Palette "+saber.saberType+" "+(pigment==null?"Steam":pigment.name)+" "+c+" lights="+emitters.Count);
   previous=c;ready=true;
  }
 }
 void Bind(MeshRenderer r,string name,bool steam){
  if(!steam){
   if(!name.EndsWith("Left",StringComparison.Ordinal) && !name.EndsWith("Right",StringComparison.Ordinal))return;
   string kind=name.Substring(0,name.Length-(name.EndsWith("Left",StringComparison.Ordinal)?4:5));
   if(kind!="Pry" && kind!="Iron" && kind!="Mix" && kind!="Paws" && kind!="Golf")return;
   if(!r.sharedMaterial || !r.sharedMaterial.name.StartsWith(kind+" Matte",StringComparison.Ordinal))return;
  }
  if(controllerType==null)return;
  var controller=r.GetComponentInParent(controllerType);
  var saber=r.GetComponentInParent<Saber>();
  if(!controller || !saber)return;
  foreach(var known in hands)if(known.controller==controller)return;
  var hand=new Hand{controller=controller,saber=saber,
    manager=(ColorManager)AccessTools.Field(controllerType,"colorManager").GetValue(controller),
    overrideColor=(Func<Color>)Delegate.CreateDelegate(typeof(Func<Color>),controller,AccessTools.PropertyGetter(controllerType,"Color"))};
  if(hand.manager==null)return;
  try{
   if(steam){
    foreach(var item in items){
     if(!item.r || !item.r.transform.IsChildOf(r.transform.parent))continue;
     foreach(var m in item.changed)
      if(m && (m.shader==glowShader || m.shader.name=="Custom/SaberBlade") && !hand.emitters.Contains(m))hand.emitters.Add(m);
    }
   }else{
    if (Array.FindIndex(typeof(Blade).Assembly.GetManifestResourceNames(),k=>k.StartsWith("LocalPaint."))<0) return;
    hand.pigment=new Pigment();
    hand.pigment.Load(r);
   }
   hand.UpdateColor();hands.Add(hand);
  }catch(Exception e){hand.pigment?.Dispose();Log("Palette unavailable "+name+" "+e);}
 }

 // The two reference bakes only differ in paint. Steel, rust, fur and trim stay intact.
 sealed class Pigment {
  public string name;
  public Texture2D map;
  MeshFilter filter;Mesh original,copy;
  MeshRenderer renderer;Material old,paint;
  Color32[] colors;
  byte[] pixels;
  struct Entry {public int index;public byte r,g,b,rr,gg,bb;}
  Entry[] entries;
  static readonly byte[] gamma=Gamma();
  static byte[] Gamma(){
   var t=new byte[256];for(int i=0;i<256;i++)t[i]=(byte)Mathf.RoundToInt(Mathf.Sqrt(i/255f)*255);return t;
  }
  public void Load(MeshRenderer r){
   name=r.name;filter=r.GetComponent<MeshFilter>();original=filter.sharedMesh;
   string key=name=="MixLeft"?"PryLeft":name=="MixRight"?"IronRight":name;
   int offset=name.EndsWith("Right",StringComparison.Ordinal)?128:0;
   using(var raw=typeof(Blade).Assembly.GetManifestResourceStream("LocalPaint."+key))
   using(var stream=new GZipStream(raw,CompressionMode.Decompress))
   using(var input=new BinaryReader(new BufferedStream(stream,32768))){
    int size=input.ReadInt32(),bytes=input.ReadInt32(),count=input.ReadInt32();
    if(bytes!=0){
     renderer=r;old=r.sharedMaterial;
     if(old.shader.name!="Local/Patina" || size!=128*1024 || bytes!=3*size)throw new InvalidDataException(name);
     pixels=new byte[256*1024*3];
     var data=input.ReadBytes(bytes);
     for(int y=0;y<1024;y++)Buffer.BlockCopy(data,y*384,pixels,y*768+offset*3,384);
     map=new Texture2D(256,1024,TextureFormat.RGB24,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
     paint=new Material(old);paint.SetTexture("_Tex",map);renderer.sharedMaterial=paint;
    }else{
     if(!original.isReadable || original.vertexCount!=size)throw new InvalidDataException(name);
     colors=original.colors32;
     copy=U.Instantiate(original);filter.sharedMesh=copy;
    }
    entries=new Entry[count];
    for(int j=0;j<count;j++){
     int i=input.ReadInt32();
     if(bytes!=0)i=3*(i/128*256+i%128+offset);
     entries[j]=new Entry{index=i,r=gamma[input.ReadByte()],g=gamma[input.ReadByte()],b=gamma[input.ReadByte()],
        rr=gamma[input.ReadByte()],gg=gamma[input.ReadByte()],bb=gamma[input.ReadByte()]};
    }
   }
  }
  static byte Channel(int lo,int hi,int c){
   int x=lo+(((hi-lo)*c+128)>>8);return (byte)((x*x+127)/255);
  }
  public void Apply(Color c){
   int r=(int)(Mathf.Clamp01(c.r)*256),g=(int)(Mathf.Clamp01(c.g)*256),b=(int)(Mathf.Clamp01(c.b)*256);
   foreach(var e in entries){
    byte x=Channel(e.r,e.rr,r),y=Channel(e.g,e.gg,g),z=Channel(e.b,e.bb,b);
    if(pixels!=null){pixels[e.index]=x;pixels[e.index+1]=y;pixels[e.index+2]=z;}
    else colors[e.index]=new Color32(x,y,z,0);
   }
   if(pixels!=null){map.LoadRawTextureData(pixels);map.Apply(false,false);}
   else copy.colors32=colors;
  }
  public void Dispose(){
   if(filter && copy && filter.sharedMesh==copy)filter.sharedMesh=original;
   if(renderer && paint && renderer.sharedMaterial==paint)renderer.sharedMaterial=old;
   if(copy)U.Destroy(copy);if(map)U.Destroy(map);if(paint)U.Destroy(paint);
  }
 }
}
}