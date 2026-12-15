using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MainStage.Editor
{
    public static class MainStageRifle
    {
        public static void Equip()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/MainStage.unity" || scene.isDirty) throw new Exception("Open the saved MainStage scene.");
            var pistol=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>().GetComponent<MainStageSidearm>();
            if(pistol.GetComponentsInChildren<MainStageSidearm>().Any(g=>g.automatic))throw new Exception("Already equipped.");
            var holder=new GameObject("F-30 | rifle loadout");holder.transform.SetParent(pistol.transform,false);
            var rifle=holder.AddComponent<MainStageSidearm>();
            rifle.automatic=true;rifle.magazineSize=30;rifle.shotInterval=.10f;rifle.reloadSeconds=1.6f;
            rifle.aimCamera=pistol.aimCamera;
            var pose=new GameObject("F-30 | automatic rifle").transform;
            pose.SetParent(rifle.aimCamera.transform,false);pose.localPosition=new Vector3(.15f,-.132f,.34f);
            pose.localRotation=Quaternion.Euler(-4,-11,0);rifle.weaponPose=pose;
            const string folder="Assets/MainStage/Weapons/";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"F30.fbx");
            var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,pose);
            var parts=model.GetComponentsInChildren<Transform>();
            var bore=parts.First(t=>t.name=="Bore");var butt=parts.First(t=>t.name=="Butt pad");
            if(pose.InverseTransformPoint(bore.position).z<pose.InverseTransformPoint(butt.position).z)
                model.transform.localRotation=Quaternion.Euler(0,180,0);
            if(Mathf.Abs(Vector3.Distance(bore.position,butt.position)-.81f)>.04f)throw new Exception("FBX size mismatch.");
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var name=r.sharedMaterial.name;
                var material=name=="Steel"?"Parkerized steel":name=="Sight"?"Machined edges":name=="Recess"?"Impact soot":"Dark stippled grip";
                if (r.name.StartsWith("Accessory rail", StringComparison.Ordinal) || r.name == "Rail base" ||
                    r.name == "Front sight" || r.name == "Front sight base" || r.name == "Rear sight base" ||
                    r.name.StartsWith("Rear aperture", StringComparison.Ordinal))
                    material = "Rifle upper gunmetal";
                r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(folder+material+".mat");
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            rifle.muzzle=new GameObject("Muzzle").transform;rifle.muzzle.SetParent(pose,false);
            rifle.muzzle.position=bore.position+pose.forward*.002f;
            rifle.muzzleFlash=UnityEngine.Object.Instantiate(pistol.muzzleFlash,rifle.muzzle);
            rifle.muzzleFlash.transform.localPosition=Vector3.forward*.05f;
            rifle.tracer=UnityEngine.Object.Instantiate(pistol.tracer,pose);
            rifle.speaker=pose.gameObject.AddComponent<AudioSource>();rifle.speaker.playOnAwake=false;rifle.speaker.volume=.42f;rifle.speaker.pitch=.83f;
            rifle.shotSound=pistol.shotSound;rifle.impactTemplate=pistol.impactTemplate;
            pistol.weaponPose.gameObject.SetActive(false);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Scene save failed.");
        }
    }
}
