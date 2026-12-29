using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using HarmonyLib;
using IPA;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace LocalCutFX {
[Plugin(RuntimeOptions.SingleStartInit)]
public sealed class Plugin {
 readonly Harmony hooks=new Harmony("local.notes.splash");
 static Type controller;
 static FieldInfo active;
 static PropertyInfo noteColor;
 [ThreadStatic] static bool replacing;
 static Burst current;
 static bool warned;
 [OnStart] public void Start(){
  try{
   controller=AccessTools.TypeByName("CustomNotes.Components.CustomNoteController");
   noteColor=AccessTools.Property(controller,"Color");
   active=AccessTools.Field(controller,"activeNote");
   if(active==null)return;
   hooks.Patch(AccessTools.Method(typeof(NoteController),"SendNoteWasCutEvent"),
    prefix:new HarmonyMethod(typeof(Plugin),nameof(Before)),finalizer:new HarmonyMethod(typeof(Plugin),nameof(After)));
   hooks.Patch(AccessTools.Method(typeof(NoteDebrisSpawner),"SpawnDebris"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Stock)));
   hooks.Patch(AccessTools.Method(controller,"SetActiveThenColor"),postfix:new HarmonyMethod(typeof(Plugin),nameof(Spawned)));
   hooks.Patch(AccessTools.Method(controller,"SetColor",new[]{typeof(Color),typeof(bool)}),postfix:new HarmonyMethod(typeof(Plugin),nameof(Recolored)));
   Debug.Log("[LocalCutFX] Ready");
  }catch(Exception e){hooks.UnpatchSelf();Debug.LogWarning("[LocalCutFX] "+e);}
 }
 [OnExit] public void End(){hooks.UnpatchSelf();}
 // Do not cancel a hit, scoring, haptics or audio. Only the pair of stock halves is redundant.
 static bool Stock(){return !replacing;}
 static void After(bool __state){replacing=__state;}
 static void Spawned(GameObject __0,Color __1){
  if(!__0)return;
  try{
   var child=__0.transform.Find("LocalPorcelain");
   if(!child)return;
   var glaze=child.GetComponent<Glaze>();
   if(!glaze)glaze=child.gameObject.AddComponent<Glaze>();
   glaze.Paint(__1);
  }catch(Exception e){if(!warned){Debug.LogWarning("[LocalCutFX] Glaze "+e);warned=true;}}
 }
 static void Recolored(Color __0,GameObject ___activeNote){Spawned(___activeNote,__0);}
 static int pawScene=-1;
 static readonly MeshRenderer[] paws=new MeshRenderer[2];
 static bool IsPaw(NoteController note,int hand){
  if(hand<0 || hand>1)return false;
  var scene=note.gameObject.scene;
  if(scene.handle!=pawScene){
   pawScene=scene.handle;paws[0]=paws[1]=null;
   // Identify the equipped mesh on each live saber. Never use a cached menu choice.
   foreach(var saber in UnityEngine.Object.FindObjectsByType<Saber>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
    int h=(int)saber.saberType;
    if(h<0 || h>1)continue;
    foreach(var r in saber.GetComponentsInChildren<MeshRenderer>(true))
     if((r.name=="PawsLeft" || r.name=="PawsRight") && r.sharedMaterial && r.sharedMaterial.name.StartsWith("Paws Matte",StringComparison.Ordinal))paws[h]=r;
   }
  }
  return paws[hand] && paws[hand].gameObject.activeInHierarchy;
 }
 static void Before(NoteController __instance,ref NoteCutInfo __0,out bool __state){
  __state=replacing;replacing=false;
  try{
   if(!(__instance is GameNoteController) || (int)__0.noteData.colorType<0)return;
   bool stars=IsPaw(__instance,(int)__0.saberType);
   var custom=__instance.GetComponent(controller);
   var root=custom?active.GetValue(custom) as GameObject:null;
   bool live=root && root.activeInHierarchy;
   var t=live?root.transform:__instance.transform;
   bool pottery=live && t.Find("LocalPorcelain");
   bool water=live && t.Find("LocalSplash");
   if(!stars && !pottery && !water)return;
   if(!current){
    var obj=new GameObject("Local cut spray");obj.layer=live?root.layer:8;
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,__instance.gameObject.scene);
    current=obj.AddComponent<Burst>();
   }
   if(!current.enabled)return;
   var hit=__0.cutPoint;
   if(!((hit-t.position).sqrMagnitude<.23f))hit=t.position;
   var tint=water || pottery?(Color)noteColor.GetValue(custom,null):Color.white;
   current.Emit(hit,__0.worldRotation,__0.saberDir,__0.cutNormal,__0.saberSpeed,
    pottery,(int)__0.noteData.colorType==1,live?Mathf.Clamp(Mathf.Abs(t.lossyScale.x)*2.5f,.45f,1.5f):1f,water,stars,tint);
   replacing=pottery || water;
  }catch(Exception e){if(!warned){Debug.LogWarning("[LocalCutFX] "+e);warned=true;}}
 }
}
// Both passes share the jar's geometry. Tint only the first pass.
public sealed class Glaze:MonoBehaviour {
 MeshRenderer view;
 MaterialPropertyBlock properties;
 Color last;
 static readonly int colorID=Shader.PropertyToID("_Color");
 public void Paint(Color tint){
  if(properties==null){
   view=GetComponent<MeshRenderer>();
   if(!view || !view.sharedMaterial || view.sharedMaterial.shader.name!="Local/SakuraGlaze")return;
   properties=new MaterialPropertyBlock();
  }else if(last==tint)return;
  view.GetPropertyBlock(properties,0);
  Color c=tint.linear;c.a=1;
  properties.SetVector(colorID,c);
  view.SetPropertyBlock(properties,0);last=tint;
 }
}
public sealed class Burst:MonoBehaviour {
 struct Piece {
  public V p,v,axis,across;
  public Color color;
  public float start,life,size,spin,ratio;
  public int type,tint;
 }
 const int limit=180;
 readonly Piece[] pool=new Piece[limit];
 readonly List<V> vertices=new List<V>(15800);
 readonly List<Color> colors=new List<Color>(15800);
 readonly List<int> indices=new List<int>(60000);
 readonly List<int> foam=new List<int>(38000);
 readonly System.Random rng=new System.Random();
 int cursor;
 bool busy,first=true;
 Mesh mesh;Material material,liquid;MeshRenderer view;
 void Awake(){
  PrepareDrops();
  var shader=Shader.Find("Hidden/Internal-Colored");
  if(!shader || !shader.isSupported){enabled=false;Debug.LogWarning("[LocalCutFX] Missing vertex shader");return;}
  material=new Material(shader){name="Splash and glaze",renderQueue=2450};
  material.SetInt("_SrcBlend",1);material.SetInt("_DstBlend",0);material.SetInt("_Cull",0);
  material.SetInt("_ZWrite",1);material.SetInt("_ZTest",4);material.SetColor("_Color",Color.white);
  liquid=new Material(material){name="Wave",renderQueue=2990};
  liquid.SetInt("_SrcBlend",1);liquid.SetInt("_DstBlend",1);liquid.SetInt("_ZWrite",0);
  mesh=new Mesh{name="Liquid and porcelain"};mesh.MarkDynamic();
  gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
  view=gameObject.AddComponent<MeshRenderer>();view.sharedMaterials=new[]{material,liquid};
  view.shadowCastingMode=ShadowCastingMode.Off;view.receiveShadows=false;view.enabled=false;
 }
 void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);if(liquid)Destroy(liquid);}
 float R(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
 static V Ortho(V v)=>V.Cross(v,Mathf.Abs(v.y)>.85f?V.right:V.up).normalized;
 void Push(Piece p){pool[cursor]=p;cursor=(cursor+1)%limit;}
 public void Emit(V origin,Quaternion rotation,V direction,V normal,float speed,bool pottery,bool blue,float scale,bool water,bool stars,Color tint){
  if(first){Debug.Log("[LocalCutFX] water="+water+" stars="+stars+" vase="+pottery+" tint="+tint+" dir="+direction+" normal="+normal);first=false;}
  V forward=rotation*V.forward;
  V d=V.ProjectOnPlane(direction,forward).normalized;
  if(d.sqrMagnitude<.5f)d=V.Cross(forward,normal).normalized;
  if(d.sqrMagnitude<.5f)d=V.down;
  V n=V.Cross(forward,d).normalized;
  float force=Mathf.Clamp(speed*.085f,.75f,1.25f);
  float now=Time.time;
  if(stars){
   float phase=R(0,1.257f);
   for(int j=0;j<5;j++){
    float a=phase+1.256637f*j;
    V outDir=d*Mathf.Cos(a)+n*Mathf.Sin(a);
    Push(new Piece{type=3,p=origin+outDir*.08f-forward*.035f,v=outDir*R(1.12f,1.65f)+V.up*.85f+d*.32f-forward*R(.05f,.36f),
     axis=forward,across=rotation*V.right,life=R(.235f,.345f),size=scale*(j%2==0?R(.044f,.059f):.032f),
     spin=R(2.6f,5.7f)*(j%2==0?1:-1),ratio=R(-.43f,.43f),tint=j%2,start=now});
   }
  }
  if(water){
   // Preserve hue, including per-note colour overrides. Dim palettes get a brighter crest.
   float peak=Mathf.Max(.02f,tint.maxColorComponent);
   Color hue=(tint/Mathf.Max(.52f,peak)).linear;hue.a=1;
   float phase=R(0,6.283f);
   for(int s=-1;s<=1;s+=2){
    V outDir=n*s;
    Push(new Piece{type=1,p=origin,axis=forward,across=outDir,v=d,life=.325f,
     size=scale,spin=phase+s*.78f,ratio=force,color=hue,start=now});
    for(int j=0;j<6;j++){
     float along=R(-1.18f,1.36f);
     Push(new Piece{type=0,p=origin+d*along*.135f+outDir*R(.09f,.215f),
      v=(outDir*R(.7f,2.38f)+d*(along+.4f))*force+V.up*R(.32f,1.22f)+forward*R(-.25f,.22f),
      life=R(.22f,.39f),size=scale*R(.006f,.015f),color=hue,start=now});
    }
   }
  }
  if(pottery){
   Color glaze=tint.linear;
   for(int j=0;j<17;j++){
    float sign=(j&1)==0?1:-1,a=j*2.399963f+R(-.24f,.24f);
    V outward=(n*sign*R(.30f,1.1f)+forward*Mathf.Cos(a)*.56f+d*Mathf.Sin(a)).normalized;
    var velocity=outward*R(.72f,1.75f)*force+d*force*.61f+V.up*R(.48f,1.5f);
    velocity+=forward*Mathf.Max(0,-.62f-V.Dot(velocity,forward));
    Push(new Piece{type=2,p=origin+outward*scale*.115f,v=velocity,
     axis=new V(R(-1,1),R(-1,1),R(-1,1)).normalized,across=Ortho(outward),
     life=R(.34f,.54f),size=scale*R(.028f,.077f),spin=R(280,930)*sign,ratio=R(.55f,1.25f),start=now,color=glaze});
   }
  }
  busy=true;
 }
 int Add(V p,Color c){int i=vertices.Count;vertices.Add(p);c.a=0;colors.Add(c);return i;}
 void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
 void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
 static readonly V gravity=new V(0,-9.81f,0);
 static readonly Color ivory=new Color(1,.887f,.72f),gold=new Color(1,.59f,.071f);
 void Shard(Piece s,V pos,float age,float size){
  var q=Quaternion.AngleAxis(s.spin*age,s.axis);
  V a=q*s.across*size,b=q*Ortho(s.across)*size*s.ratio;
  V w=V.Cross(a,b).normalized*size*.09f;
  float light=.62f+.38f*Mathf.Abs(V.Dot(w.normalized,V.up));
  V p0=pos-a-b*.44f,p1=pos+a*.41f-b,p2=pos+a+b*.76f,p3=pos-a*.58f+b;
  int f=Add(p0,s.color*light);
  Add(p1,s.color*.61f);Add(p2,s.color*light);Add(p3,s.color);
  Add(p0-w,ivory*.77f);Add(p1-w,ivory*.85f);Add(p2-w,ivory);Add(p3-w,ivory*.82f);
  Quad(f,f+1,f+2,f+3);Quad(f+4,f+7,f+6,f+5);
  for(int j=0;j<4;j++){int u=f+j,v=f+(j+1)%4;Quad(u,v,v+4,u+4);}
  int k=Add(p2+w*.08f,gold);Add(p3+w*.08f,gold);Add(V.Lerp(p3,p0,.155f)+w*.08f,gold);Add(V.Lerp(p2,p1,.155f)+w*.08f,gold);Quad(k,k+1,k+2,k+3);
 }
 // Bake a small rounded droplet once. Keep the velocity-dependent stretch in 3D.
 static readonly V[] shape=new V[34];
 static readonly float[] light=new float[34],shine=new float[34];
 static int[] triangles;
 static void PrepareDrops(){
  if(triangles!=null)return;
  var faces=new List<int>();
  float[] z={.62f,.17f,-.27f,-.71f},r={.70f,1f,.82f,.40f};
  shape[0]=new V(0,0,.84f);shape[1]=new V(0,0,-1);
  for(int k=0;k<4;k++)for(int j=0;j<8;j++){
   int i=2+8*k+j,next=2+8*k+(j+1)%8;
   float a=j*Mathf.PI/4;
   shape[i]=new V(r[k]*Mathf.Cos(a),r[k]*Mathf.Sin(a),z[k]);
   if(k==0)faces.AddRange(new[]{0,i,next});
   else faces.AddRange(new[]{i-8,next-8,next,i-8,next,i});
   if(k==3)faces.AddRange(new[]{1,next,i});
  }
  for(int j=0;j<shape.Length;j++){
   V v=shape[j];light[j]=Mathf.Clamp01(.52f+v.y*.25f+v.z*.17f);
   shine[j]=(j==0 || j==4)?.98f:j==12?.83f:j==16?.76f:Mathf.Abs(v.z)*.37f;
  }
  triangles=faces.ToArray();
 }
 void Drop(Piece s,V pos,float t,float size){
  V v=s.v+gravity*t;float speed=Mathf.Max(.001f,v.magnitude);
  V u=v/speed;
  V a=Ortho(u)*size,b=V.Cross(u,a);
  V w=u*(size*(1.12f+Mathf.Min(1.28f,speed*.32f)));
  int start=vertices.Count;
  for(int j=0;j<shape.Length;j++){
   V p=shape[j];
   vertices.Add(new V(pos.x+a.x*p.x+b.x*p.y+w.x*p.z,
                      pos.y+a.y*p.x+b.y*p.y+w.y*p.z,
                      pos.z+a.z*p.x+b.z*p.y+w.z*p.z));
   Color c=Color.Lerp(s.color*light[j],Color.white,shine[j]);c.a=0;colors.Add(c);
  }
  for(int i=0;i<triangles.Length;i++)indices.Add(start+triangles[i]);
 }
 void Star(Piece s,V p,float age,float size){
  V x=s.across,y=V.Cross(s.axis,x);
  float angle=s.ratio+age*s.spin;
  float si=Mathf.Sin(angle),co=Mathf.Cos(angle);
  V up=(y*co+x*si)*size,right=(x*co-y*si)*size;
  bool spark=s.tint!=0;
  int count=spark?8:10;
  int center=Add(p-s.axis*(size*.25f),Color.white);
  for(int j=0;j<count;j++){
   float a=j*(2*Mathf.PI/count);
   float r=(j&1)==0?1:spark?.21f:.49f;
   V v=(up*Mathf.Cos(a)+right*Mathf.Sin(a))*r;
   Add(p+v*.78f-s.axis*(size*.08f),spark?Color.white:new Color(1,j%2==0?.94f:.74f,.14f));
   Add(p+v,spark?gold:new Color(1,.32f,.018f));
  }
  for(int j=0;j<count;j++){
   int a=center+1+j*2,b=center+1+(j+1)%count*2;
   Tri(center,a,b);Quad(a,a+1,b+1,b);
  }
 }
 void WaterVertex(V p,Color c,float alpha){
  // Beat Saber uses alpha as a bloom mask. Fade the additive colour directly.
  c*=alpha;c.a=0;vertices.Add(p);colors.Add(c);
 }
 // A pair of curved sheets either side of the cut. Each lip rolls back towards the seam.
 void Wave(Piece s,float age){
  float t=age/s.life,fade=Mathf.Clamp01((1-t)*2.7f);
  float size=s.size*(.72f+.36f*Mathf.Min(t*3,1));
  V basePoint=s.p+s.across*(.029f+age*s.ratio*1.04f)+s.v*(age*.43f)+V.up*(age*(.71f-age*3.5f));
  V along=s.v*size,outward=s.across*size,depth=s.axis*size;
  Color pale=Color.Lerp(s.color,Color.white,.23f),white=Color.Lerp(s.color,Color.white,.88f);
  int previous=vertices.Count;
  for(int i=0;i<=32;i++){
   float u=Mathf.Min(1,i/20f),arch=Mathf.Sin(u*Mathf.PI);
   float wobble=Mathf.Sin(13*u+s.spin-t*6);
   float y=.59f*u-.29f;
   float x=.058f+.166f*arch+.025f*u+.018f*wobble;
   float width=(.014f+.119f*arch+.04f*u+.014f*wobble)*(.73f+.3f*fade);
   float dx=1,dy=0;
   if(i>=20){
    float angle=(i-20)*.4f;
    float radius=.082f-.0044f*(i-20);
    dx=Mathf.Cos(angle);dy=Mathf.Sin(angle);
    x+=radius*dx-.082f;y+=radius*dy;
    width*=1-(i-20)*.079f;
   }
   V lip=basePoint+along*y+outward*x+depth*(arch*.054f+.042f*wobble);
   V w=(outward*dx+along*dy)*width;
   V bend=depth*(width*(.38f+.24f*wobble));
   float a=fade*Mathf.Min(1,i*.34f);
   float crest=Mathf.Sin(u*29+s.spin-t*4);
   float plume=arch*Mathf.Max(0,crest)*Mathf.Max(0,crest);
   V spray=outward*(.007f+.038f*plume)+along*(.03f*plume);
   int k=vertices.Count;
   WaterVertex(lip-w,s.color,.04f*a);
   WaterVertex(lip-w*(.78f+.07f*wobble)+bend*.37f,pale,.31f*a);
   WaterVertex(lip-w*.65f+bend*.58f,s.color,.12f*a);
   WaterVertex(lip-w*.32f+bend,s.color,.27f*a);
   WaterVertex(lip-w*.16f+bend*.84f,s.color,.74f*a);
   WaterVertex(lip-w*(.07f+.032f*wobble)+bend*.48f,pale,.46f*a);
   WaterVertex(lip,white,.97f*a);
   WaterVertex(lip+spray*.68f,pale,(.54f+.38f*crest)*a);
   WaterVertex(lip+spray,white,.13f*a);
   if(i==0)continue;
   // Beads share the vertex buffer, so keep the start of the preceding strip explicitly.
   for(int col=0;col<8;col++){
    int q=previous+col,v=k+col;
    foam.Add(q);foam.Add(v);foam.Add(v+1);
    foam.Add(q);foam.Add(v+1);foam.Add(q+1);
   }
   previous=k;
   // Small detached beads run ahead of the breaking edge.
   if(i>=20 || (i&1)==0)continue;
   float seed=Mathf.Sin(i*5.23f+s.spin);
   V tip=lip+spray+outward*(arch*(.028f+.025f*seed)*(.46f+1.9f*t))+along*(.027f*seed+t*.048f);
   float r=arch*(.0054f+.0039f*seed)*fade;
   V h=outward*r,b=along*r*.80f;
   int j=Add(tip,white);
   Add(tip-h,pale);Add(tip-b-h*.47f,white);Add(tip-b+h*.6f,white);
   Add(tip+h*1.54f,pale);Add(tip+b+h*.5f,s.color);Add(tip+b-h*.54f,pale);
   for(int f=0;f<6;f++)Tri(j,j+1+f,j+1+(f+1)%6);
  }
 }
 void LateUpdate(){
  if(!busy)return;
  vertices.Clear();colors.Clear();indices.Clear();foam.Clear();
  float now=Time.time;
  for(int i=0;i<limit;i++){
   var s=pool[i];float t=now-s.start;
   if(t<0 || t>=s.life)continue;
   float r=s.size*Mathf.Clamp01((1-t/s.life)*3.5f);
   V p=s.p+s.v*t+gravity*(.5f*t*t);
   if(s.type==2)Shard(s,p,t,r);
   else if(s.type==1)Wave(s,t);
   else if(s.type==3)Star(s,p,t,r);
   else Drop(s,p,t,r);
  }
  view.enabled=busy=vertices.Count!=0;
  if(!busy)return;
  mesh.Clear();mesh.subMeshCount=2;mesh.SetVertices(vertices);mesh.SetColors(colors);
  mesh.SetTriangles(indices,0,false);mesh.SetTriangles(foam,1,true);
 }
}
}
