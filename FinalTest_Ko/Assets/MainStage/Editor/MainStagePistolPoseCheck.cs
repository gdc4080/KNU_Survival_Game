using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace MainStage.Editor {
public static class MainStagePistolPoseCheck {
 public static IEnumerator Run(MainStagePlayer player) {
  player.enabled=false;
  foreach(var g in player.GetComponentsInChildren<MainStageSidearm>(true))g.Equip(!g.automatic);
  var gun=player.GetComponent<MainStageSidearm>();gun.SprintPose=1;
  var enemy=Object.FindAnyObjectByType<MainStageBoxEnemy>();if(enemy)enemy.gameObject.SetActive(false);
  yield return new WaitForEndOfFrame();
  var sleeves=gun.weaponPose.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.EndsWith("jacket forearm")).ToArray();
  var basis=Quaternion.Euler(-4,-13,0);
  float best=99999;Vector3 choice=Vector3.zero;int bestVisible=999;
  for(int pitch=-10;pitch<=20;pitch+=5)for(int yaw=-35;yaw<=0;yaw+=5)for(int roll=5;roll<=35;roll+=5){
   int visible=0;
   foreach(float sway in new[]{-1f,0f,1f}){
    gun.weaponPose.localPosition=new Vector3(.145f-.145f+.042f*sway,-.102f-.045f,.31f);
    gun.weaponPose.localRotation=basis*Quaternion.Euler(pitch,yaw+5*sway,roll+4*sway);
    foreach(var sleeve in sleeves){
     // Blender cone's +Z end is the unfinished elbow; Unity FBX maps its axis to Y.
     var bounds=sleeve.sharedMesh.bounds;
     foreach(float x in new[]{bounds.min.x,bounds.max.x})foreach(float z in new[]{bounds.min.z,bounds.max.z}){
      var v=player.viewCamera.WorldToViewportPoint(sleeve.transform.TransformPoint(new Vector3(x,bounds.max.y,z)));
      if(v.z>player.viewCamera.nearClipPlane && v.x>-.03f&&v.x<1.03f&&v.y>-.03f&&v.y<1.03f)visible++;
     }
    }
   }
   float score=visible*10000+Mathf.Abs(pitch-10)+Mathf.Abs(yaw+20)+Mathf.Abs(roll-20);
   if(score<best){best=score;choice=new Vector3(pitch,yaw,roll);bestVisible=visible;}
  }
  gun.enabled=false;
  gun.weaponPose.localPosition=new Vector3(0,-.147f,.31f);
  gun.weaponPose.localRotation=basis*Quaternion.Euler(choice);
  yield return new WaitForEndOfFrame();
  var rt=new RenderTexture(1280,720,24);player.viewCamera.targetTexture=rt;player.viewCamera.Render();
  var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
  File.WriteAllBytes("Artifacts/Stage01-pistol-sprint.png",image.EncodeToPNG());player.viewCamera.targetTexture=null;RenderTexture.active=previous;Object.Destroy(rt);Object.Destroy(image);
  File.WriteAllText("Artifacts/Stage01-pistol-pose-check.txt",$"Angles pitch/yaw/roll={choice}; visible elbow samples={bestVisible}; sleeves={sleeves.Length}");
  EditorApplication.isPlaying=false;
 }
}}
