using UnityEngine;
using UnityEditor;
using System.IO;
using Spine.Unity;
using System.Linq;
public static class CoverRender {
 static Camera cam;
 static string destination;
 public static void Run(){
  destination=Path.GetFullPath(Application.dataPath+"/../../Poses/");
  cam=new GameObject().AddComponent<Camera>(); cam.orthographic=true;
  cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=Color.clear;
  cam.cullingMask=1<<10; cam.nearClipPlane=.01f; cam.farClipPlane=100f;
  string[] ids=File.ReadAllLines(Path.Combine(destination,"roster.txt"));
  if(ids.Length!=8)throw new System.ArgumentException("Expected 8 units");
  for(int i=0;i<ids.Length;i++){
   string nm=ids[i];
   var dat=AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>("Assets/"+nm+"/"+nm+"_SkeletonData.asset");
   var go=new GameObject(nm); go.layer=10; var unit=SkeletonAnimation.AddToGameObject(go,dat);unit.Initialize(true);
   bool left=i<4;
   bool boss=i%4==3;
   if(!left)go.transform.localScale=new Vector3(-1,1,1);
   var rend=go.GetComponent<MeshRenderer>();
   Debug.Log("Cover: "+nm+" "+string.Join(",",unit.Skeleton.Data.Animations.Select(a=>a.Name)));
   foreach(var anim in unit.Skeleton.Data.Animations){
    string s=anim.Name.ToLowerInvariant();
    if(!s.Contains("idle")&&!s.Contains("attack")&&!s.Contains("skill")&&!s.Contains("move")&&!s.Contains("combat")&&!s.Contains("melee"))continue;
    int n=s.Contains("idle")?1:s.Contains("move")?2:boss?8:3;
    for(int k=0;k<n;k++){
     unit.AnimationState.ClearTracks();unit.Skeleton.SetToSetupPose();
     unit.AnimationState.SetAnimation(0,anim,false);unit.Update(anim.Duration*(k+.35f)/n);unit.LateUpdate();
     var b=rend.bounds;
     int dim=boss?1350:720;
     if(b.size.sqrMagnitude<.00001f)continue;
     var rt=RenderTexture.GetTemporary(dim,dim,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
     cam.orthographicSize=1.02f*Mathf.Max(b.extents.y,b.extents.x);cam.transform.position=b.center-Vector3.forward*20;
     cam.targetTexture=rt;cam.Render(); RenderTexture.active=rt;
     var tex=new Texture2D(dim,dim,TextureFormat.RGBA32,false);
     tex.ReadPixels(new Rect(0,0,dim,dim),0,0);
     var col=tex.GetPixels32();int x0=dim,x1=0,y0=dim,y1=0;
     for(int j=0;j<col.Length;j++){var p=col[j];if(p.a<3)continue;
      if(p.a<255){p.r=(byte)Mathf.Min(255,p.r*255/p.a);p.g=(byte)Mathf.Min(255,p.g*255/p.a);p.b=(byte)Mathf.Min(255,p.b*255/p.a);col[j]=p;}
      int x=j%dim,y=j/dim;x0=Mathf.Min(x,x0);x1=Mathf.Max(x,x1);y0=Mathf.Min(y,y0);y1=Mathf.Max(y,y1);}
     if(x1>x0){
      tex.SetPixels32(col);
      var crop=new Texture2D(x1-x0+1,y1-y0+1,TextureFormat.RGBA32,false);
      crop.SetPixels(tex.GetPixels(x0,y0,crop.width,crop.height));
      File.WriteAllBytes(Path.Combine(destination,(left?"L":"R")+(i%4+1)+"-"+System.Text.RegularExpressions.Regex.Replace(anim.Name,@"[^\w.-]","_")+"-"+k+".png"),crop.EncodeToPNG());
      Object.DestroyImmediate(crop);
     }
     Object.DestroyImmediate(tex);cam.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);
    }
   }
   Object.DestroyImmediate(go);
  }
  Debug.Log("Cover: DONE");
 }
}
