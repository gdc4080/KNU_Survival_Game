using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections;

namespace MainStage.Editor
{
    public static class MainStageArmory
    {
        const string Folder = "Assets/MainStage/Weapons";
        const string ScenePath = "Assets/Scenes/MainStage.unity";
        static Material steel, grip, trim, flash, mark;
        static Transform parent;

        public static void Equip()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty) throw new InvalidOperationException("Open the saved MainStage scene first.");
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            if (!player || player.GetComponent<MainStageSidearm>()) throw new InvalidOperationException("Expected an unequipped MainStage player.");
            Directory.CreateDirectory(Folder);
            steel = Surface("Parkerized steel", new Color(.22f,.25f,.26f), .52f);
            grip = Surface("Dark stippled grip", new Color(.12f,.135f,.12f), .03f);
            trim = Surface("Machined edges", new Color(.39f,.39f,.34f), .66f);
            flash = Surface("Tracer amber", new Color(1,.72f,.25f), 0);
            flash.EnableKeyword("_EMISSION");flash.SetColor("_EmissionColor",new Color(2.5f,1.3f,.35f));EditorUtility.SetDirty(flash);
            mark = Surface("Impact soot",new Color(.055f,.045f,.038f),0);
            var pose = new GameObject("MK12 | first-person sidearm").transform;
            pose.SetParent(player.viewCamera.transform,false);
            pose.localPosition = new Vector3(.145f,-.127f,.21f);
            pose.localRotation = Quaternion.Euler(-4,-13,0);
            pose.localScale = Vector3.one*1.25f;
            parent=pose;
            Box("Lower receiver",new Vector3(0,.006f,.075f),new Vector3(.044f,.035f,.195f),steel);
            var handle=Box("Slanted pistol grip",new Vector3(0,-.052f,-.015f),new Vector3(.042f,.11f,.052f),grip);
            handle.localRotation=Quaternion.Euler(13,0,0);
            var heel=Box("Magazine base",new Vector3(0,-.109f,-.027f),new Vector3(.05f,.012f,.058f),steel);
            heel.localRotation=handle.localRotation;
            Bar("Guard bow",new Vector3(0,-.008f,.076f),new Vector3(0,-.048f,.067f),.007f,steel);
            Bar("Guard return",new Vector3(0,-.048f,.067f),new Vector3(0,-.052f,.005f),.007f,steel);
            Bar("Trigger blade",new Vector3(0,-.005f,.045f),new Vector3(0,-.033f,.035f),.005f,trim);
            var slide=new GameObject("Reciprocating slide").transform;slide.SetParent(pose,false);parent=slide;
            Slide();
            foreach(float x in new[]{-.017f,.017f})
                Box("Notched rear sight",new Vector3(x,.067f,-.019f),new Vector3(.009f,.011f,.014f),steel);
            Box("Front sight",new Vector3(0,.067f,.182f),new Vector3(.006f,.010f,.012f),trim);
            foreach(float x in new[]{-.023f,.023f})
                for(int i=0;i<6;i++)Box("Slide serration",new Vector3(x,.044f,-.023f+i*.006f),new Vector3(.002f,.025f,.002f),grip);
            Box("Ejection port",new Vector3(.014f,.057f,.080f),new Vector3(.018f,.006f,.046f),grip);
            parent=pose;
            Axial("Steel barrel",new Vector3(0,.041f,.192f),.016f,.036f,trim);
            Axial("Muzzle bore",new Vector3(0,.041f,.211f),.009f,.003f,mark);
            var muzzle=new GameObject("Muzzle").transform;muzzle.SetParent(pose,false);muzzle.localPosition=new Vector3(0,.041f,.215f);
            var burst=Ball("Muzzle flash",new Vector3(0,.041f,.26f),new Vector3(.04f,.04f,.11f),flash);burst.gameObject.SetActive(false);
            var sleeve=Ball("Work jacket cuff",new Vector3(.019f,-.135f,-.106f),new Vector3(.09f,.085f,.205f),grip);
            sleeve.localRotation=Quaternion.Euler(-26,-8,0);
            Ball("Leather glove palm",new Vector3(.019f,-.068f,-.035f),new Vector3(.066f,.085f,.080f),grip);
            for(int i=0;i<3;i++)Ball("Gloved finger",new Vector3(-.006f,-.058f-i*.016f,.008f),new Vector3(.061f,.019f,.028f),grip);
            var tracer=new GameObject("Shot trace").AddComponent<LineRenderer>();tracer.transform.SetParent(pose,false);
            tracer.useWorldSpace=true;tracer.positionCount=2;tracer.startWidth=.009f;tracer.endWidth=.002f;
            tracer.sharedMaterial=flash;tracer.shadowCastingMode=ShadowCastingMode.Off;tracer.receiveShadows=false;tracer.enabled=false;
            var impact=Ball("Bullet impact template",Vector3.zero,new Vector3(.048f,.048f,.005f),mark);
            impact.gameObject.SetActive(false);
            var gun=player.gameObject.AddComponent<MainStageSidearm>();
            gun.aimCamera=player.viewCamera;gun.weaponPose=pose;gun.slide=slide;gun.muzzle=muzzle;
            gun.muzzleFlash=burst.gameObject;gun.tracer=tracer;gun.impactTemplate=impact.gameObject;
            gun.speaker=pose.gameObject.AddComponent<AudioSource>();gun.speaker.playOnAwake=false;gun.speaker.volume=.48f;
            gun.shotSound=CreateShotSound();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save equipped MainStage.");
        }

        static Material Surface(string name,Color color,float metal)
        {
            string path=Folder+"/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",.38f);
            EditorUtility.SetDirty(mat);return mat;
        }
        static Transform Shape(string name,PrimitiveType type,Vector3 p,Vector3 size,Material material)
        {
            var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localScale=size;
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            var r=g.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
            return g.transform;
        }
        static Transform Box(string n,Vector3 p,Vector3 s,Material m)=>Shape(n,PrimitiveType.Cube,p,s,m);
        static Transform Ball(string n,Vector3 p,Vector3 s,Material m)=>Shape(n,PrimitiveType.Sphere,p,s,m);
        static void Bar(string n,Vector3 a,Vector3 b,float size,Material m)
        {
            var t=Box(n,(a+b)/2,new Vector3(size*1.5f,(b-a).magnitude,size),m);
            t.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        }
        static void Axial(string n,Vector3 p,float r,float length,Material m)
        {
            var t=Shape(n,PrimitiveType.Cylinder,p,new Vector3(r*2,length/2,r*2),m);
            t.localRotation=Quaternion.Euler(90,0,0);
        }
        static void Slide()
        {
            // Bevelled slide section with a sloping nose and a separate reciprocating transform.
            Vector2[] section={new Vector2(-.023f,.025f),new Vector2(-.023f,.050f),new Vector2(-.015f,.061f),
                new Vector2(.015f,.061f),new Vector2(.023f,.050f),new Vector2(.023f,.025f)};
            var vertices=new Vector3[section.Length*2+2];var triangles=new System.Collections.Generic.List<int>();
            for(int i=0;i<6;i++)
            {
                vertices[i]=new Vector3(section[i].x,section[i].y,-.032f);
                vertices[i+6]=new Vector3(section[i].x*.91f,section[i].y,.194f);
                int j=(i+1)%6;triangles.AddRange(new[]{i,i+6,j+6,i,j+6,j,12,i,j,13,j+6,i+6});
            }
            vertices[12]=new Vector3(0,.04f,-.032f);vertices[13]=new Vector3(0,.04f,.194f);
            var mesh=new Mesh{name="MK12 machined slide"};mesh.vertices=vertices;mesh.triangles=triangles.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,Folder+"/MK12 Slide.asset");
            var g=new GameObject("Machined slide");g.transform.SetParent(parent,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=steel;r.shadowCastingMode=ShadowCastingMode.Off;
        }
        static AudioClip CreateShotSound()
        {
            const int hz=44100, samples=hz/3;
            string path=Folder+"/MK12 report.wav";
            using(var output=new BinaryWriter(File.Create(path)))
            {
                void Tag(string s)=>output.Write(System.Text.Encoding.ASCII.GetBytes(s));
                Tag("RIFF");output.Write(36+samples*2);Tag("WAVE");Tag("fmt ");output.Write(16);
                output.Write((short)1);output.Write((short)1);output.Write(hz);output.Write(hz*2);output.Write((short)2);output.Write((short)16);
                Tag("data");output.Write(samples*2);
                var rng=new System.Random(714);double low=0;
                for(int i=0;i<samples;i++)
                {
                    double t=(double)i/hz,n=rng.NextDouble()*2-1;low=low*.79+n*.21;
                    double wave=n*Math.Exp(-95*t)*.64+low*Math.Exp(-15*t)*.64+Math.Sin(2*Math.PI*(82*t+1.1*(1-Math.Exp(-30*t))))*Math.Exp(-25*t)*.48;
                    output.Write((short)(Math.Clamp(wave,-1,1)*30000));
                }
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        public static void Verify(MainStagePlayer player)
        {
            var gun=player.GetComponent<MainStageSidearm>();
            if(!gun || !gun.shotSound || gun.Rounds!=gun.magazineSize)throw new Exception("Sidearm loadout missing");
            float now=Time.time+1;
            gun.TickWeapon(now,true,false);
            if(gun.Rounds!=11 || !gun.LastHit || !gun.muzzleFlash.activeSelf || !gun.tracer.enabled)throw new Exception("Shot, hit, or feedback failed");
            gun.TickWeapon(now+.01f,true,false);
            if(gun.Rounds!=11)throw new Exception("Fire interval failed");
            for(int i=1;i<=11;i++)gun.TickWeapon(now+i*.23f,true,false);
            gun.TickWeapon(now+3,true,false);
            if(gun.Rounds!=0 || gun.tracer.enabled)throw new Exception("Empty magazine fired");
            gun.TickWeapon(now+4,false,true);
            gun.TickWeapon(now+4.2f,true,false);
            if(!gun.Reloading || gun.Rounds!=0)throw new Exception("Reload lock failed");
            gun.TickWeapon(now+6,false,false);
            if(gun.Reloading || gun.Rounds!=12)throw new Exception("Reload failed");
            File.WriteAllText("Artifacts/Stage01-sidearm-check.txt","PLAY MODE PASS: equipped MK12, shot sound, centre ray hit, flash and tracer, magazine decrement, cooldown, empty-magazine block, timed reload, 12-round refill.");
        }

        public static void VerifyInput()
        {
            var gun=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>().GetComponent<MainStageSidearm>();
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            gun.StartCoroutine(RunInputCheck(gun));
        }

        static IEnumerator RunInputCheck(MainStageSidearm gun)
        {
            var originalMouse=Mouse.current;
            var originalKeyboard=Keyboard.current;
            var mouse=InputSystem.AddDevice<Mouse>();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            bool passed=false;
            try
            {
                yield return null;
                var rifle=gun.GetComponentsInChildren<MainStageSidearm>().FirstOrDefault(g=>g.automatic);
                if(rifle)
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                    yield return new WaitForSeconds(.12f);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                    yield return new WaitForSeconds(.12f);
                    InputSystem.QueueStateEvent(mouse,new MouseState());
                    yield return new WaitForSeconds(.12f);
                    InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                    yield return new WaitForSeconds(.57f);
                    InputSystem.QueueStateEvent(mouse,new MouseState());
                    yield return new WaitForSeconds(.12f);
                    int remaining=rifle.Rounds;
                    yield return new WaitForSeconds(.25f);
                    if(remaining>28 || rifle.Rounds!=remaining)throw new Exception($"Automatic trigger or release failed: rounds={remaining}, after release={rifle.Rounds}, cursor={Cursor.lockState}");
                    yield return new WaitForEndOfFrame();
                    var view=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes("Artifacts/Stage01-rifle.png",view.EncodeToPNG());UnityEngine.Object.Destroy(view);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
                    yield return new WaitForSeconds(.12f);
                    if(!rifle.Reloading)throw new Exception("Rifle reload did not start.");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    yield return new WaitForSeconds(rifle.reloadSeconds+.1f);
                    if(rifle.Rounds!=30)throw new Exception("Rifle reload failed.");
                    File.WriteAllText("Artifacts/Stage01-rifle-check.txt","PASS: held trigger fired "+(30-remaining)+" rounds, release stopped fire, R refilled 30.");
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit1));
                yield return new WaitForSeconds(.1f);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                yield return new WaitForSeconds(.1f);
                bool released=Cursor.lockState==CursorLockMode.None;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForSeconds(.1f);
                bool resumed=Cursor.lockState==CursorLockMode.Locked && gun.Rounds==12;
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return new WaitForSeconds(.1f);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForSeconds(.3f);
                bool firedOnce=gun.Rounds==11 && gun.LastHit;
                yield return new WaitForEndOfFrame();
                var screenshot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes("Artifacts/Stage01-sidearm.png",screenshot.EncodeToPNG());
                UnityEngine.Object.Destroy(screenshot);
                InputSystem.QueueStateEvent(mouse,new MouseState());
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));
                yield return new WaitForSeconds(.12f);
                bool reloading=gun.Reloading;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return new WaitForSeconds(gun.reloadSeconds+.1f);
                passed=released && resumed && firedOnce && reloading && gun.Rounds==12;
                File.AppendAllText("Artifacts/Stage01-sidearm-check.txt","\nInput System Play Mode: ESC="+released+", resume click without firing="+resumed+", held left click fired once and hit="+firedOnce+", R started reload="+reloading+", final rounds="+gun.Rounds+".");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
                if(originalMouse!=null)originalMouse.MakeCurrent();
                if(originalKeyboard!=null)originalKeyboard.MakeCurrent();
                if(!passed)File.WriteAllText("Artifacts/Stage01-error.txt","Weapon input check failed; see Stage01-sidearm-check.txt.");
                EditorApplication.isPlaying=false;
            }
        }
    }
}
