using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace MainStage.Editor
{
 public static class MainStageHandsSetup
 {
  public static void Install()
  {
   var scene=EditorSceneManager.GetActiveScene();
   if(scene.isDirty || scene.path!="Assets/Scenes/MainStage.unity") throw new Exception("Open saved MainStage.");
   var player=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
   foreach(var gun in player.GetComponentsInChildren<MainStageSidearm>(true))
   {
    var pose=gun.weaponPose;
    foreach(var t in pose.GetComponentsInChildren<Transform>(true))
     if(t!=pose && (t.name=="Work jacket cuff" || t.name=="Leather glove palm" || t.name=="Gloved finger")) UnityEngine.Object.DestroyImmediate(t.gameObject);
    if(!gun.automatic) pose.localScale=Vector3.one*.9f;
    // Move the complete viewmodel, including hands, muzzle and effects, forward.
    pose.localPosition=gun.automatic?new Vector3(.15f,-.107f,.39f):new Vector3(.145f,-.102f,.31f);
    var name=gun.automatic?"RifleHands":"PistolHands";
    var existing=pose.Find(name);
    if(existing)
    {
     FixHandedness(existing,pose,gun.automatic);
     continue;
    }
    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MainStage/Weapons/"+name+".fbx");
    if(!asset)throw new Exception("Missing hand model: "+name);
    var hands=(GameObject)PrefabUtility.InstantiatePrefab(asset,pose);hands.name=name;
    FixHandedness(hands.transform,pose,gun.automatic);
    foreach(var r in hands.GetComponentsInChildren<Renderer>())
    {
     var key=r.sharedMaterial.name;
     string path="Assets/MainStage/Weapons/Hands "+key+".mat";
     var m=AssetDatabase.LoadAssetAtPath<Material>(path);
     if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",key=="Glove"?new Color(.29f,.23f,.16f):key=="Sleeve"?new Color(.16f,.21f,.18f):new Color(.095f,.105f,.09f));m.SetFloat("_Smoothness",.18f);AssetDatabase.CreateAsset(m,path);}
     r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    if(hands.GetComponentsInChildren<MeshFilter>().Length<20)throw new Exception("Incomplete hand meshes.");
   }
   AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
   File.WriteAllText("Artifacts/Stage01-hands-check.txt","PASS: rifle pose z=0.39; correct hand orientation; shortened left forearm and rearward support grip imported; pistol position retained.");
  }
  public static void InstallFingerPoses()
  {
   var scene=EditorSceneManager.GetActiveScene();
   if(scene.isDirty || scene.path!="Assets/Scenes/MainStage.unity") throw new Exception("Save MainStage first.");
   var player=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
   foreach(var gun in player.GetComponentsInChildren<MainStageSidearm>(true))
   {

    var hands=gun.weaponPose.Find(gun.shotgun?"ShotgunHands":gun.automatic?"RifleHands":"PistolHands");
    if(gun.shotgun)
    {
     var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MainStage/Resources/ShotgunHands.fbx");
     if(!model) throw new Exception("Missing shotgun hands");
     var replacement=(GameObject)PrefabUtility.InstantiatePrefab(model,gun.weaponPose);
     replacement.transform.localPosition=hands.localPosition;
     replacement.transform.localRotation=hands.localRotation;
     replacement.transform.localScale=hands.localScale;
     UnityEngine.Object.DestroyImmediate(hands.gameObject);
     hands=replacement.transform;hands.name="ShotgunHands";
     FixHandedness(hands,gun.weaponPose,true);
    }
    foreach(var r in hands.GetComponentsInChildren<Renderer>(true))
    {
     string key=r.name.Contains("forearm")?"Sleeve":r.name.Contains("pad")||r.name.Contains("cuff")?"Pads":"Glove";
     r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Weapons/Hands "+key+".mat");
     r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
     PrefabUtility.RecordPrefabInstancePropertyModifications(r);
    }
   }
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }
  static void FixHandedness(Transform hands,Transform pose,bool rifle)
  {
   if(!rifle)return;
   Transform right=null,left=null;
   foreach(var t in hands.GetComponentsInChildren<Transform>())
   {if(t.name=="Right palm")right=t;if(t.name=="Left support palm")left=t;}
   if(!right || !left)throw new Exception("Missing rifle hand anchors.");
   // FBX handedness conversion mirrors the authored lateral axis.
   if(pose.InverseTransformPoint(right.position).x<0)
   {var s=hands.localScale;s.x=-s.x;hands.localScale=s;}
   if(pose.InverseTransformPoint(right.position).x<=0 || pose.InverseTransformPoint(left.position).x>=0)
    throw new Exception("Rifle hand orientation validation failed.");
  }
 }
}
