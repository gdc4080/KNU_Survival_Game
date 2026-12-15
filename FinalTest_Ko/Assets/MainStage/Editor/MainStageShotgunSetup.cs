using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace MainStage.Editor {
 public static class MainStageShotgunSetup {
 public static void Install(){
  var scene=EditorSceneManager.GetActiveScene();if(scene.isDirty || scene.path!="Assets/Scenes/MainStage.unity")throw new Exception("Open saved MainStage.");
  var player=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
  if(player.GetComponentsInChildren<MainStageSidearm>().Any(g=>g.shotgun))return;
  var pistol=player.GetComponent<MainStageSidearm>();var rifle=player.GetComponentsInChildren<MainStageSidearm>().First(g=>g.automatic);
  var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MainStage/Weapons/S8Shotgun.fbx");if(!asset)throw new Exception("Missing shotgun FBX.");
  var holder=new GameObject("S-8 | shotgun loadout");holder.transform.SetParent(player.transform,false);
  var gun=holder.AddComponent<MainStageSidearm>();gun.shotgun=true;gun.pellets=10;gun.spreadAngle=6.23f;gun.magazineSize=8;gun.shotInterval=.512823f;gun.reloadSeconds=2.2f;gun.range=50;gun.aimCamera=pistol.aimCamera;
  var pose=new GameObject("S-8 | shotgun").transform;pose.SetParent(player.viewCamera.transform,false);pose.localPosition=new Vector3(.15f,-.13f,.32f);pose.localRotation=Quaternion.Euler(-4,-11,0);gun.weaponPose=pose;
  var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,pose);
  foreach(var r in model.GetComponentsInChildren<Renderer>()){
   string key=r.sharedMaterial.name;string mat=key=="Steel"?"Parkerized steel":key=="Sight"?"Machined edges":key=="Recess"?"Impact soot":"Dark stippled grip";
   r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Weapons/"+mat+".mat");r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
  var hands=rifle.weaponPose.Find("RifleHands");if(hands)UnityEngine.Object.Instantiate(hands,pose,false).name="ShotgunHands";
  gun.muzzle=new GameObject("Muzzle").transform;gun.muzzle.SetParent(pose,false);gun.muzzle.localPosition=new Vector3(0,.028f,.588f);
  gun.muzzleFlash=UnityEngine.Object.Instantiate(pistol.muzzleFlash,gun.muzzle);gun.muzzleFlash.transform.localPosition=Vector3.forward*.05f;gun.muzzleFlash.transform.localScale*=1.5f;
  gun.tracer=UnityEngine.Object.Instantiate(pistol.tracer,pose);gun.tracer.startWidth=.004f;gun.tracer.endWidth=.001f;
  gun.impactTemplate=pistol.impactTemplate;gun.shotSound=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/MainStage/Weapons/S8 blast.wav");gun.speaker=pose.gameObject.AddComponent<AudioSource>();gun.speaker.playOnAwake=false;gun.speaker.pitch=1f;gun.speaker.volume=.65f;
  pose.gameObject.SetActive(false);EditorSceneManager.SaveScene(scene);
  File.WriteAllText("Artifacts/Stage01-shotgun-installed.txt","Installed S-8: slot 3, 8 shells, 10 pellets/shot, 6.23 degree half-angle spread, 2.2 second simple reload. No play tests run.");
 }
 }
}
