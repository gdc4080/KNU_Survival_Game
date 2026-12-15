using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace MainStage.Editor {
 public static class MainStagePistolUpgrade {
 public static void Install(){
  var scene=EditorSceneManager.GetActiveScene();if(scene.isDirty || scene.path!="Assets/Scenes/MainStage.unity")throw new Exception("Open saved MainStage.");
  var gun=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>().GetComponent<MainStageSidearm>();
  var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MainStage/Weapons/AsterP9.fbx");if(!asset)throw new Exception("Missing P9 model");
  foreach(Transform child in gun.weaponPose.Cast<Transform>().ToArray()){
   if(child.name=="PistolHands" || child==gun.muzzle || child.gameObject==gun.muzzleFlash || child==gun.tracer.transform || child.gameObject==gun.impactTemplate)continue;
   UnityEngine.Object.DestroyImmediate(child.gameObject);
  }
  var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,gun.weaponPose);model.name="Aster P9";
  gun.slide=model.GetComponentsInChildren<Transform>().First(t=>t.name=="SlideAssembly");
  foreach(var r in model.GetComponentsInChildren<Renderer>()){
   var key=r.sharedMaterial.name;string path="Assets/MainStage/Weapons/P9 "+key+".mat";
   var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));var color=r.sharedMaterial.color;mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",key=="Polymer"||key=="Recess"?0:.65f);mat.SetFloat("_Smoothness",key=="Polymer"?.25f:.42f);AssetDatabase.CreateAsset(mat,path);}
   mat.SetColor("_BaseColor",key=="Graphite"?new Color(.11f,.14f,.17f):key=="Polymer"?new Color(.055f,.065f,.065f):key=="Bronze"?new Color(.4f,.27f,.12f):key=="Edge"?new Color(.25f,.29f,.31f):key=="SightDot"?new Color(.65f,.87f,.68f):new Color(.016f,.02f,.023f));EditorUtility.SetDirty(mat);
   r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
  gun.muzzle.localPosition=new Vector3(0,.035f,.186f);
  gun.muzzleFlash.transform.localPosition=new Vector3(0,.035f,.231f);
  EditorUtility.SetDirty(gun);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
 }
 public static IEnumerator Check(MainStagePlayer player){
  player.enabled=false;var enemy=UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();if(enemy)enemy.gameObject.SetActive(false);
  foreach(var g in player.GetComponentsInChildren<MainStageSidearm>(true))g.Equip(!g.automatic);
  var gun=player.GetComponent<MainStageSidearm>();gun.SprintPose=0;
  yield return new WaitForEndOfFrame();Capture(player.viewCamera,"Artifacts/P9-holding.png");
  yield return new WaitForSeconds(.3f);
  var rest=gun.slide.localPosition;gun.TickWeapon(Time.time,true,false);
  yield return new WaitForEndOfFrame();
  bool fired=gun.Rounds==11 && Vector3.Distance(rest,gun.slide.localPosition)>.001f;
  gun.TickWeapon(Time.time,false,true);yield return new WaitForSeconds(gun.reloadSeconds+.1f);gun.TickWeapon(Time.time,false,false);
  bool reload=gun.Rounds==12;gun.SprintPose=1;
  yield return new WaitForEndOfFrame();Capture(player.viewCamera,"Artifacts/P9-sprinting.png");
  File.WriteAllText("Artifacts/Stage01-pistol-upgrade-check.txt",$"{(fired&&reload?"PASS":"FAIL")}: imported P9, firing and slide recoil={fired}, reload={reload}; holding/sprint renders captured.");EditorApplication.isPlaying=false;
 }
 public static void Capture(Camera camera,string path){var rt=new RenderTexture(1280,720,24);var previous=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=previous;UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
 }
}
