using IPA;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.Collections.Generic;
using U=UnityEngine.Object;

namespace LocalSteampunk {
[Plugin(RuntimeOptions.SingleStartInit)]
public sealed class Plugin {
 GameObject go;
 [OnStart] public void Start(){
   go=new GameObject("Local Steampunk URP"); U.DontDestroyOnLoad(go);go.AddComponent<Blade>();
 }
 [OnExit] public void Exit(){if(go) U.Destroy(go);}
}
[DefaultExecutionOrder(9200)]
public sealed partial class Blade:MonoBehaviour {
 sealed class Strip {
  public MeshFilter filter;
  public Color32[] white;
  public void Neutral(){
   if(!filter)return;
   var mesh=filter.sharedMesh;
   if(!mesh || !mesh.isReadable || mesh.vertexCount==0)return;
   if(white==null || white.Length!=mesh.vertexCount){
    white=new Color32[mesh.vertexCount];
    for(int i=0;i<white.Length;i++)white[i]=new Color32(255,255,255,255);
   }
   mesh.SetColors(white);
  }
 }
 readonly List<Strip> strips=new List<Strip>();
 sealed class Item {public MeshRenderer r;public Material[] orig,changed;public MaterialPropertyBlock block;}
 readonly List<Item> items=new List<Item>();
 readonly Dictionary<string,Material> cache=new Dictionary<string,Material>();
 int handle=-1, step;
 double start;
 static readonly double[] checks={.10,.42,1.1,2.6,5.0};
 static void Log(string msg){Debug.Log("[LocalSteampunk] "+msg);}
 void OnDestroy(){hooks.UnpatchSelf();preview=null;Clear();foreach(var t in atlas)if(t)U.Destroy(t);}
 void Clear(){
   foreach(var h in hands)h.pigment?.Dispose();hands.Clear();
   foreach(var x in items){
     if(!x.r)continue;
     var mats=x.r.sharedMaterials;
     if(mats.Length!=x.orig.Length)continue;
     if(x.block!=null && mats[0]==x.changed[0])x.r.SetPropertyBlock(x.block,0);
     for(int i=0;i<mats.Length;i++)if(mats[i]==x.changed[i])mats[i]=x.orig[i];
     x.r.sharedMaterials=mats;
   }
   foreach(var m in cache.Values)if(m)U.Destroy(m);
   items.Clear();cache.Clear();tip=null;strips.Clear();
 }
 // CSL creates new instances each time a choice is previewed, even minutes after menu load.
 readonly Harmony hooks=new Harmony("local.steampunk.staticpreview");
 static GameObject preview;
 static void PreviewChanged(GameObject ___parent){preview=___parent;}
 void Start(){
  try{
   var target=AccessTools.Method("CustomSabersLite.Menu.StaticPreviewManager:SetActive");
   if(target!=null)hooks.Patch(target,postfix:new HarmonyMethod(typeof(Blade),nameof(PreviewChanged)));
   else Log("No CSL static preview hook");
  }catch(Exception e){Log("Menu hook: "+e);}
 }
 void UpdatePreview(GameObject root){
   // Old preview renders are disposable. Drop references and restore the reusable trail.
   Clear();models=trailCount=0;
   if(!root || !root.activeInHierarchy)return;
   var renderers=root.GetComponentsInChildren<MeshRenderer>(false);
   foreach(var r in renderers){
    if(r.name!="Cylinder.038" || !r.transform.parent || r.transform.parent.name!="SteamPunkImprovedV2")continue;
    if(models==0 && !LoadTemplates()){Log("Missing preview templates");return;}
    ConvertModel(r.transform.parent);
   }
   if(models==0)return;
   foreach(var r in renderers)if(r && r.enabled && r.sharedMaterial)ConvertTrail(r);
   Log("Preview models="+models+" trails="+trailCount);
 }
 void LateUpdate(){
  try{
   var sc=SceneManager.GetActiveScene();
   if(sc.handle!=handle){
    Clear();handle=sc.handle;models=0;trailCount=0;
    step=sc.name=="GameCore"?0:checks.Length;
    start=Time.realtimeSinceStartupAsDouble;
   }
   if(preview && sc.name=="MainMenu"){
    var root=preview;preview=null;
    try{UpdatePreview(root);}catch(Exception e){Log("Preview: "+e);}
   }
   foreach(var h in hands)h.UpdateColor();
   if(tip)Animate(Time.unscaledTime);
   if(step>=checks.Length || Time.realtimeSinceStartupAsDouble-start<checks[step])return;
   step++;
   var renderers=U.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
   foreach(var r in renderers){
    string name=r.name;
    if(name!="Cylinder.038"){Bind(r,name,false);continue;}
    if(!r.transform.parent || r.transform.parent.name!="SteamPunkImprovedV2")continue;
    if(!items.Any(x=>x.r==r)){
     if(!LoadTemplates()){if(step==checks.Length)Log("Missing material templates");return;}
     ConvertModel(r.transform.parent);
    }
    Bind(r,name,true);
   }
   if(models==0 && hands.Count>=2)step=checks.Length;
   if(models>0){
     if(!trailTemplate)LoadTemplates();
     if(trailTemplate)foreach(var r in renderers)if(r && r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name=="iSF/TrailFixed")ConvertTrail(r);
   }
   if(models>=2 && trailCount>=2)step=checks.Length;
   if(step==checks.Length && models>0)Log("Converted models="+models+" trails="+trailCount);
  }catch(Exception e){Log(e.ToString());enabled=false;}
 }
 void ConvertModel(Transform parent){
   var shell=parent.Find("Cylinder.038");var center=parent.Find("Cylinder.037");
   if(!shell || !center)return;
   var source=shell.GetComponent<MeshRenderer>().sharedMaterial;
   if(!source || !source.name.StartsWith("BasicOkaGlow",StringComparison.Ordinal))return;
   bool blue=source.name.Contains("Blue");
   Color col=source.HasProperty("_Color")?source.GetColor("_Color"):Color.black;
   if(col.maxColorComponent<.05f || col.maxColorComponent-Mathf.Min(col.r,col.g,col.b)<.04f)
    col=blue?new Color(.015f,.32f,1):new Color(1,.035f,.045f);
   col*=1f/col.maxColorComponent;col.a=1;
   int n0=items.Count;
   foreach(var r in parent.GetComponentsInChildren<MeshRenderer>(true)){
    var orig=r.sharedMaterials; var changed=(Material[])orig.Clone();
    for(int i=0;i<changed.Length;i++){
     var old=orig[i]; if(!old)continue;
     string role=r.transform==shell?"shell":r.transform==center?"core":"handle";
     string key=role+" "+(blue?"R":"L")+old.name;
     if(!cache.TryGetValue(key,out var m)){
       m=Make(old,role,col);if(!m)continue;
       m.name="SteampunkURP "+key;cache[key]=m;
     }
     changed[i]=m;
    }
    items.Add(new Item{r=r,orig=orig,changed=changed});r.sharedMaterials=changed;
   }
   models++;Log((blue?"Right":"Left")+" V2 renderers="+(items.Count-n0)+" materials="+cache.Count+" color="+col);
 }
 Material handleTemplate,bladeTemplate,trailTemplate;
 Shader glowShader;
 int trailCount,models;
 bool LoadTemplates(){
   if(glowShader && handleTemplate && bladeTemplate && trailTemplate)return true;
   var all=Resources.FindObjectsOfTypeAll<Material>();
   handleTemplate=all.FirstOrDefault(m=>m && m.name=="Handle" && m.shader.name=="Custom/SimpleLit");
   bladeTemplate=all.FirstOrDefault(m=>m && m.name=="SaberBlade" && m.shader.name=="Custom/SaberBlade");
   trailTemplate=all.FirstOrDefault(m=>m && m.name=="SlashTrail" && m.shader.name=="Custom/CustomParticles");
   if(!glowShader)glowShader=Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s=>s && s.name=="Custom/Glowing" && s.isSupported);
   if(!handleTemplate)handleTemplate=all.FirstOrDefault(m=>m && m.name=="DarkEnvironmentSimple" && m.shader.name=="Custom/SimpleLit");
   return glowShader && handleTemplate;
 }
 void ConvertTrail(MeshRenderer r){
   if(!trailTemplate || !r || !r.sharedMaterial)return;
   var old=r.sharedMaterial;
   if(!old.name.StartsWith("BRAINBOWTRAILISF 4",StringComparison.Ordinal)||old.shader.name!="iSF/TrailFixed")return;
   if(!cache.TryGetValue("tip trail",out var mat)){
    if(!Build(old))return;
    mat=new Material(trailTemplate);mat.name="SteampunkURP BRAINBOW";
    mat.SetColor("_Color",Color.white);mat.SetFloat("_Intensity",1.0f);
    mat.SetTexture("_MainTex",Texture2D.blackTexture);
    cache["tip trail"]=tip=mat;Animate(Time.unscaledTime);
   }
   var orig=r.sharedMaterials;
   var changed=(Material[])orig.Clone();changed[0]=mat;
   var previous=new MaterialPropertyBlock();r.GetPropertyBlock(previous,0);
   items.Add(new Item{r=r,orig=orig,changed=changed,block=previous});r.sharedMaterials=changed;
   strips.Add(new Strip{filter=r.GetComponent<MeshFilter>()});
   var props=new MaterialPropertyBlock();props.SetColor("_Color",Color.white);r.SetPropertyBlock(props,0);
   trailCount++;Log("Tip trail "+trailCount+" "+old.shader.name+" -> "+mat.shader.name);
 }
 // Use the game's own stereo-compatible particle shader. The old 2019
 // shader does not draw in the 1.47 URP pass. Sample the player's bundle
 // on the main thread once, prepare a short repeating animation off-thread.
 const int edge=256, width=192, height=128, count=96;
 readonly Texture2D[] atlas=new Texture2D[count];
 Material tip;
 System.Threading.Tasks.Task<byte[][]> bake;
 int loaded;
 float speed;
 static Color32[] ReadMap(Texture tex){
    var prev=RenderTexture.active;
    var rt=RenderTexture.GetTemporary(edge,edge,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
    Texture2D cpu=null;
    try{
     Graphics.Blit(tex,rt);RenderTexture.active=rt;
     cpu=new Texture2D(edge,edge,TextureFormat.RGBA32,false,true);
     cpu.ReadPixels(new Rect(0,0,edge,edge),0,0,false);
     return cpu.GetPixels32();
    }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);if(cpu)U.Destroy(cpu);}
 }
 static float sat(float x){return x<0?0:x>1?1:x;}
 static float map(Color32[] src,float u,float v){
    return src[(int)(sat(v)*255)*edge+(int)(sat(u)*255)].r*(1f/255f);
 }
 static float wrap(float x){return x-(float)Math.Floor(x);}
 static byte channel(float x){return (byte)(255*sat(x)+.5f);}
 static byte[][] Paint(Color32[][] tex,float spread,float amp,float motion,float mask2,float mask3){
   var seq=new byte[count][];
   for(int f=0;f<count;f++){
    var dst=seq[f]=new byte[width*height*4];
    float phase=f/(float)count;
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){
     // U starts at the outermost edge of the saber. V is the age in the swing.
     float u=x/(float)(width-1),v=y/(float)(height-1);
     float n=map(tex[2],u,wrap(v+motion*phase));
     float offset=amp*(n-.45f)*(.13f+v*.60f);
     float w=u+offset;
     float a=map(tex[0],w*spread,v);
     float fade=map(tex[3],u,v);
     float rim=map(tex[5],u+mask3,v);
     float weight=(.33f+.67f*map(tex[4],u,mask2))*(.32f+.68f*rim);
     float body=sat((a*.88f+.12f)*(.11f+.89f*fade)*weight*1.7f);
     float light=body*sat((1-v)*2.8f)*sat((1-u)*12)*sat(u*95);
     var c=tex[1][128*edge+(int)(255*wrap(phase+w*1.14f+v*.38f))];
     int i=(y*width+x)*4;
     dst[i]=channel(light*(.08f+c.r/255f));
     dst[i+1]=channel(light*(.08f+c.g/255f));
     dst[i+2]=channel(light*(.08f+c.b/255f));
     dst[i+3]=channel(light);
    }
   }
   return seq;
 }
 bool Build(Material old){
   if(bake!=null || loaded==count)return true;
   string[] names={"_AlphaTexture","_ColourMask","_DisplacementTexture","_FadeMask1","_FadeMask2","_FadeMask3cuzwhynot"};
   if(names.Any(k=>!old.HasProperty(k)||!old.GetTexture(k))){Log("Trail texture missing");return false;}
   var maps=names.Select(k=>ReadMap(old.GetTexture(k))).ToArray();
   var spread=old.GetTextureScale(names[0]).x;var amp=old.GetFloat("_DistortionIntensity");
   speed=Mathf.Max(.01f,Mathf.Abs(old.GetVector("_ColourMaskSpeed").x));
   float motion=Mathf.Round(old.GetVector("_DistortionSpeed").y/speed);
   float mask2=old.GetTextureOffset(names[4]).y,mask3=old.GetTextureOffset(names[5]).x;
   Log("BRAINBOW "+old.GetTexture(names[1]).name+" cycle="+speed+" masks="+maps.Length);
   bake=System.Threading.Tasks.Task.Run(()=>Paint(maps,spread,amp,motion,mask2,mask3));return true;
 }
 void Animate(float seconds){
   foreach(var s in strips)s.Neutral();
   if(bake!=null && bake.IsCompleted){
    if(bake.IsFaulted){Log(bake.Exception.ToString());bake=null;return;}
    for(int j=0;j<4 && loaded<count;j++){
     var tex=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
     tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
     tex.hideFlags=HideFlags.HideAndDontSave;
     tex.LoadRawTextureData(bake.Result[loaded]);tex.Apply(false,true);
     atlas[loaded++]=tex;
    }
    if(loaded==count){bake=null;Log("BRAINBOW ready "+count);}
   }
   if(loaded>0 && tip)tip.SetTexture("_MainTex",atlas[loaded==count?(int)(wrap(seconds*speed)*count):0]);
 }
 Material Make(Material old,string role,Color tint){
   string n=old.name;
   bool copper=n.StartsWith("Copper")||n.StartsWith("RedMatCap 3")||n.StartsWith("Gold");
   bool dark=n.StartsWith("Bla")||n.StartsWith("iSFMatcapBlue 9")||n.StartsWith("GreyMatCap 5");
   bool silver=n.StartsWith("GreyMatCap 1")||n.StartsWith("GreyMatCap 2");
   if(role=="core"){
    if(bladeTemplate){
      Material core=new Material(bladeTemplate);
      core.DisableKeyword("_ENABLE_INSTANCED_COLOR");core.SetFloat("_EnableInstancedColor",0);
      core.SetColor("_TintColor",tint*.82f+new Color(.18f,.18f,.18f,.18f));
      core.SetFloat("_LightRimScale",.23f);core.SetFloat("_LightRimOffset",.02f);core.SetFloat("_Brightness",.33f);core.SetFloat("_CullMode",0);
      var tex=old.HasProperty("_ScreenspaceTexture")?old.GetTexture("_ScreenspaceTexture"):null;
      if(tex){core.SetTexture("_MainTex",tex);core.SetVector("_MainTexSpeed",new Vector4(.06f,.12f,0,0));Log("Core "+tex.name);}
      return core;
    }
   }
   if(role!="handle" || !(copper||dark||silver)){
    var glow=new Material(glowShader);
    Color c=tint*(role=="shell"?1.65f:role=="core"?.75f:.82f);
    if(role=="core")c+=Color.white*.16f;
    c.a=1;
    glow.SetColor("_Color",c);
    
    return glow;
   }
   var mat=new Material(handleTemplate);
   mat.DisableKeyword("_COLOR_INSTANCING");mat.DisableKeyword("ENABLE_INSTANCED_COLOR");mat.DisableKeyword("_ENABLE_INSTANCED_COLOR");
   var color=copper?new Color(.78f,.285f,.068f):dark?new Color(.065f,.062f,.072f):new Color(.48f,.53f,.58f);
   if(copper && (n.Contains(" 1")||n.Contains("Gold")))color=new Color(.90f,.48f,.16f);
   if(silver && n.Contains(" 2"))color=new Color(.28f,.32f,.39f);
   if(n.Contains("CopperWhiter"))color=new Color(.92f,.62f,.31f);
   if(n.StartsWith("BlackUber"))color=new Color(.15f,.10f,.07f);
   mat.SetColor("_Color",color);
      mat.SetColor("_RimLightColor",Color.Lerp(color,Color.white,.27f));
   mat.SetFloat("_RimLightEdgeStart",.13f);mat.SetFloat("_RimLightIntensity",.87f);mat.SetFloat("_RimScale",1.3f);
   mat.SetFloat("_ReflectionTexIntensity",1.4f);
   mat.SetFloat("_Metallic",.65f);mat.SetFloat("_Smoothness",.69f);
   mat.SetFloat("_AmbientMinimalValue",.31f);
   mat.SetFloat("_EnableDiffuse",1);mat.SetFloat("_EnableSpecular",1);
   mat.SetFloat("_SpecularIntensity",.9f);
   mat.SetFloat("_Cull",0);
   return mat;
 }
}
}
