using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stage01.Editor
{
    // Explicit local command file, used only during authoring. No scene changes on ordinary imports.
    [InitializeOnLoad]
    public static class Stage01Verification
    {
        static double start;
        static Stage01Verification() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            const string command="Artifacts/Stage01-command.txt";
            if(!File.Exists(command))return;
            string action=File.ReadAllText(command).Trim();
            try
            {
                if(action=="installFingerPoses" && !EditorApplication.isPlayingOrWillChangePlaymode) { File.Delete(command); Stage01HandsSetup.InstallFingerPoses(); File.WriteAllText(command,"testPistolReload"); }
                else if(action=="installZombie" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.Delete(command);Stage01ZombieSetup.Install(); }
                else if(action=="testShotgun" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.WriteAllText(command,"checkShotgun");EditorApplication.isPlaying=true; }
                else if(action=="checkShotgun" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player sgPlayer && sgPlayer.didStart)
                { File.Delete(command);sgPlayer.StartCoroutine(Stage01ShotgunCheck.Run(sgPlayer)); }
                else if(action=="installShotgun" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.Delete(command);Stage01ShotgunSetup.Install(); }
                else if(action=="testPistolReload" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.WriteAllText(command,"checkPistolReload"); EditorApplication.isPlaying=true; }
                else if(action=="checkPistolReload" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player prPlayer && prPlayer.didStart)
                { File.Delete(command);prPlayer.StartCoroutine(Stage01ReloadCheck.Run(prPlayer,true)); }
                else if(action=="upgradePistol" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.Delete(command); Stage01PistolUpgrade.Install(); File.WriteAllText(command,"checkPistolUpgrade");EditorApplication.isPlaying=true; }
                else if(action=="checkPistolUpgrade" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player upgradePlayer && upgradePlayer.didStart)
                { File.Delete(command);upgradePlayer.StartCoroutine(Stage01PistolUpgrade.Check(upgradePlayer)); }
                else if(action=="testPistolPose" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.WriteAllText(command,"checkPistolPose"); EditorApplication.isPlaying=true; }
                else if(action=="checkPistolPose" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player posePlayer && posePlayer.didStart)
                { File.Delete(command); posePlayer.StartCoroutine(Stage01PistolPoseCheck.Run(posePlayer)); }
                else if(action=="testReload" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.WriteAllText(command,"checkReload"); EditorApplication.isPlaying=true; }
                else if(action=="checkReload" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player reloadPlayer && reloadPlayer.didStart)
                { File.Delete(command); reloadPlayer.StartCoroutine(Stage01ReloadCheck.Run(reloadPlayer)); }
                else if(action=="testAim" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                { File.WriteAllText(command,"checkAim"); EditorApplication.isPlaying=true; }
                else if(action=="checkAim" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player aimPlayer && aimPlayer.didStart)
                { File.Delete(command); aimPlayer.StartCoroutine(Stage01AimCheck.Run(aimPlayer)); }
                else if(action=="installHands" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command); Stage01HandsSetup.Install();
                }
                else if(action=="installChase" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command); Stage01ChaseSetup.Install();
                    File.WriteAllText(command,"checkChase"); EditorApplication.isPlaying=true;
                }
                else if(action=="checkChase" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player chasingPlayer && chasingPlayer.didStart)
                {
                    File.Delete(command); chasingPlayer.StartCoroutine(Stage01ChaseSetup.Check());
                }
                else if(action=="installBoxEnemy" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);
                    Stage01EnemySetup.Install();
                    File.WriteAllText(command,"checkBoxEnemy");
                    EditorApplication.isPlaying=true;
                }
                else if(action=="checkBoxEnemy" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<Stage01Player>() is Stage01Player activePlayer && activePlayer.didStart)
                {
                    File.Delete(command);
                    activePlayer.StartCoroutine(Stage01EnemySetup.Check());
                }
                else if(action=="equipRifle" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);Stage01Rifle.Equip();File.WriteAllText(command,"testWeaponInput");
                }
                else if(action=="testWeaponInput" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    File.WriteAllText(command,"weaponInputRunning");EditorApplication.isPlaying=true;start=0;
                }
                else if(action=="weaponInputRunning" && EditorApplication.isPlaying)
                {
                    if(start==0)start=EditorApplication.timeSinceStartup;
                    if(EditorApplication.timeSinceStartup-start<2)return;
                    File.Delete(command);Stage01Armory.VerifyInput();
                }
                else if(action=="equipSidearm" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);
                    if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/Stage01.unity")
                        EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    Stage01Armory.Equip();File.WriteAllText(command,"test");
                }
                else if(action=="installBlenderFoundry" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);
                    if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/Stage01.unity")
                        EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    FoundryArtPass.Install();
                    File.WriteAllText(command,"test");
                }
                else if(action=="finishBlenderStreet" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);
                    FoundryArtPass.FinishInstalledStreet();
                    File.WriteAllText(command,"test");
                }
                else if(action=="build")
                {
                    File.Delete(command);Stage01Builder.Build();
                }
                else if(action=="repairShellV3" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    Stage01ShellRepair.Apply();File.WriteAllText(command,"test");
                }
                else if(action=="upgradeInteriorV2" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);
                    EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    Stage01InteriorUpgrade.Apply();
                    File.WriteAllText(command,"test");
                }
                else if(action=="refineInteriorV3" && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    File.Delete(command);EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    Stage01InteriorPolish.Apply();File.WriteAllText(command,"test");
                }
                else if((action=="test" || action=="finalcheck") && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/Stage01.unity");
                    Stage01Builder.Validate();File.WriteAllText(command,"running");EditorApplication.isPlaying=true;start=0;
                }
                else if(action=="running" && EditorApplication.isPlaying)
                {
                    if(start==0)start=EditorApplication.timeSinceStartup;
                    if(EditorApplication.timeSinceStartup-start<3)return;
                    File.Delete(command); Test(); EditorApplication.isPlaying=false;
                }
            }
            catch(Exception e)
            {
                File.Delete(command);File.WriteAllText("Artifacts/Stage01-error.txt",e.ToString());Debug.LogException(e);
                if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;
            }
        }
        static void Place(Stage01Player p,Vector3 position,float yaw=0)
        {var cc=p.GetComponent<CharacterController>();cc.enabled=false;p.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));cc.enabled=true;Physics.SyncTransforms();}
        static void Step(Stage01Player p,Vector2 input,int frames,bool run=false,bool jump=false)
        {for(int i=0;i<frames;i++)p.SimulateMovement(input,run,jump&&i==0,1f/60);}
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        static void Test()
        {
            var p=UnityEngine.Object.FindFirstObjectByType<Stage01Player>();p.enabled=false;
            Place(p,new Vector3(0,.12f,-7));Step(p,Vector2.zero,60);
            Require(Mathf.Abs(p.transform.position.y)<.2f,"Grounding failed");
            Vector3 a=p.transform.position;Step(p,Vector2.up,60);float walk=p.transform.position.z-a.z;
            Require(walk>4&&walk<4.6f,"Walk speed incorrect");
            Place(p,new Vector3(0,.1f,-7));Step(p,Vector2.zero,30);a=p.transform.position;Step(p,Vector2.up,60,true);float run=p.transform.position.z-a.z;
            Require(run>6.7f&&run<7.3f,"Sprint speed incorrect");
            Place(p,new Vector3(0,.1f,-7));Step(p,Vector2.zero,30);Step(p,Vector2.zero,15,false,true);
            Require(p.transform.position.y>.65f,"Jump failed");Step(p,Vector2.zero,100);Require(Mathf.Abs(p.transform.position.y)<.2f,"Landing failed");
            Place(p,new Vector3(0,.1f,-4));Step(p,Vector2.zero,30);Step(p,Vector2.right,240);
            Require(p.transform.position.x>15 && p.transform.position.x<15.5f,"Wall collision failed");
            Place(p,new Vector3(0,.1f,-11),180);Step(p,Vector2.zero,30);Step(p,Vector2.up,240);
            Require(p.transform.position.y< -2.3f && p.transform.position.z< -26,"Tunnel descent failed");
            p.transform.rotation=Quaternion.identity;Step(p,Vector2.up,240);Require(p.transform.position.y>-.2f,"Tunnel ascent failed");
            Place(p,new Vector3(-10,.1f,1));Step(p,Vector2.zero,30);Step(p,Vector2.up,90);Require(p.transform.position.y>2.2f,"Stairs failed");
            Place(p,new Vector3(0,.1f,-7));Capture(p.viewCamera,"Artifacts/Stage01-hall.png");
            if(GameObject.Find("Structural completion v3"))
            {
                Stage01ShellRepair.CheckRailings();
                Place(p,new Vector3(-10,2.6f,8),180);Capture(p.viewCamera,"Artifacts/Stage01-railings.png");
                Place(p,new Vector3(26,.1f,23),180);Capture(p.viewCamera,"Artifacts/Stage01-loading-court.png");
            }
            Place(p,new Vector3(-24,.1f,21),65);Capture(p.viewCamera,"Artifacts/Stage01-alley.png");
            Place(p,new Vector3(25,.1f,3),160);Capture(p.viewCamera,"Artifacts/Stage01-shop.png");
            if(GameObject.Find("Interior Detail v2"))
            {
                Place(p,new Vector3(-7,.1f,-5),-135);Capture(p.viewCamera,"Artifacts/Stage01-workbench.png");
                Place(p,new Vector3(8,.1f,5.7f),15);Capture(p.viewCamera,"Artifacts/Stage01-generator.png");
                Place(p,new Vector3(-26,.1f,-3),-135);Capture(p.viewCamera,"Artifacts/Stage01-storage.png");
                Place(p,new Vector3(27,.1f,-5),55);Capture(p.viewCamera,"Artifacts/Stage01-office.png");
            }
            Place(p,new Vector3(0,.1f,-7));
            if(p.GetComponent<Stage01Sidearm>())Stage01Armory.Verify(p);
            File.AppendAllText("Artifacts/Stage01-validation.txt","PLAY MODE PASS: grounding, walking ("+walk.ToString("F2")+"m/s), running ("+run.ToString("F2")+"m/s), jump/landing, wall collision, tunnel descent/ascent, stairs. Camera renders saved.\n");
            Debug.Log("STAGE01_PLAYMODE_PASS");
        }
        static void Capture(Camera camera,string path)
        {
            var rt=new RenderTexture(1280,720,24);var previous=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
            camera.targetTexture=null;RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}

