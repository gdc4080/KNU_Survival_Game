using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Stage01.Editor
{
    public static class Stage01InteriorUpgrade
    {
        const string Folder="Assets/Stage01/InteriorDetail";
        static Material iron,rust,wood,paint,paper,black,brick,plaster,green,amber,cardboard,stain;
        static Transform model;
        static Dictionary<string,GameObject> prefabs;
        static Mesh patch;
        [MenuItem("Tools/Stage01/Upgrade interior details")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Stage01.unity")throw new Exception("Open the saved Stage01 scene first.");
            if(GameObject.Find("Interior Detail v2"))throw new Exception("Interior detail already present; refusing duplicate placement.");
            Directory.CreateDirectory(Folder+"/Prefabs");Directory.CreateDirectory(Folder+"/Meshes");Directory.CreateDirectory(Folder+"/Materials");
            Directory.CreateDirectory("Assets/Stage01/Backups");
            if(!File.Exists("Assets/Stage01/Backups/Stage01_BeforeInteriorDetail.unity"))
                AssetDatabase.CopyAsset(scene.path,"Assets/Stage01/Backups/Stage01_BeforeInteriorDetail.unity");
            var player=GameObject.Find("Player");string playerBefore=EditorJsonUtility.ToJson(player.GetComponent<Stage01Player>());
            var playerPosition=player.transform.position;var camera=player.GetComponentInChildren<Camera>();string cameraBefore=EditorJsonUtility.ToJson(camera);
            var markers=UnityEngine.Object.FindObjectsByType<Stage01Marker>(FindObjectsSortMode.None).ToDictionary(m=>m.name,m=>m.transform.position);
            Random.InitState(23241);
            iron=Load("Dark iron");rust=Load("Oxidised steel");wood=Load("Old timber");paper=Load("Dust and paper");black=Load("Interior shadow");brick=Load("Exposed brick");plaster=Load("Weathered plaster");green=Load("Dusty sage vegetation");amber=Load("Amber lamp");
            paint=NewMat("Chipped machine enamel",new Color(.24f,.34f,.31f),.35f,.23f);
            cardboard=NewMat("Dusty cardboard",new Color(.47f,.36f,.22f),0,.12f);
            stain=NewMat("Water and oil residue",new Color(.105f,.13f,.105f),.1f,.42f);
            patch=PatchMesh();prefabs=new Dictionary<string,GameObject>();
            CreateModels();
            var root=new GameObject("Interior Detail v2").transform;root.SetParent(GameObject.Find("Stage01").transform);
            var hall=Group("01 Foundry - interrupted maintenance",root);
            var storage=Group("02 Warehouse - abandoned dispatch",root);
            var office=Group("05 Shop - last occupied refuge",root);
            var corridors=Group("04 Service - damp utilities",root);
            Hall(hall);Storage(storage);Office(office);Corridors(corridors);
            Physics.SyncTransforms();
            Stage01Builder.Validate();
            if(player.transform.position!=playerPosition || EditorJsonUtility.ToJson(player.GetComponent<Stage01Player>())!=playerBefore || EditorJsonUtility.ToJson(camera)!=cameraBefore)
                throw new Exception("Player or camera changed unexpectedly");
            foreach(var m in UnityEngine.Object.FindObjectsByType<Stage01Marker>(FindObjectsSortMode.None))
                if(markers[m.name]!=m.transform.position)throw new Exception("Marker moved: "+m.name);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Artifacts/Stage01-interior-report.txt","Interior upgrade saved.\nPlayer, camera, and all marker positions preserved.\n"+
                "Reusable prefabs: "+prefabs.Count+"\nNew renderers: "+root.GetComponentsInChildren<Renderer>().Length+"\nNew colliders: "+root.GetComponentsInChildren<Collider>().Length+"\nNew realtime lights: "+root.GetComponentsInChildren<Light>().Length+"\n");
            Debug.Log("STAGE01_INTERIOR_UPGRADE_SAVED");
        }
        static Material Load(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Stage01/Materials/"+name+".mat");
        static Material NewMat(string name,Color color,float metallic,float smooth)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.name=name;m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);
            AssetDatabase.CreateAsset(m,Folder+"/Materials/"+name+".mat");return m;
        }
        static Transform Group(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static GameObject P(PrimitiveType type,Vector3 pos,Vector3 scale,Material mat,Vector3 rotation=default)
        {
            var o=GameObject.CreatePrimitive(type);o.transform.SetParent(model,false);o.transform.localPosition=pos;o.transform.localScale=scale;o.transform.localEulerAngles=rotation;o.GetComponent<Renderer>().sharedMaterial=mat;
            UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());return o;
        }
        static void B(float x,float y,float z,float sx,float sy,float sz,Material mat,Vector3 rot=default)=>P(PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(sx,sy,sz),mat,rot);
        static void C(float x,float y,float z,float radius,float height,Material mat,Vector3 rot=default)=>P(PrimitiveType.Cylinder,new Vector3(x,y,z),new Vector3(radius*2,height/2,radius*2),mat,rot);
        static void Rod(Vector3 a,Vector3 b,float r,Material mat)
        {var o=P(PrimitiveType.Cylinder,(a+b)/2,new Vector3(r*2,Vector3.Distance(a,b)/2,r*2),mat);o.transform.up=(b-a).normalized;}
        static void Bounds(Vector3 center,Vector3 size){var c=model.gameObject.AddComponent<BoxCollider>();c.center=center;c.size=size;}
        static void Begin(string name){model=new GameObject(name).transform;}
        static void Save()
        {
            string name=model.name;
            var filters=model.GetComponentsInChildren<MeshFilter>();
            var groups=filters.GroupBy(f=>f.GetComponent<Renderer>().sharedMaterial).ToArray();
            int n=0;
            foreach(var group in groups)
            {
                var mesh=new Mesh {name=name+"_"+n,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.CombineMeshes(group.Select(f=>new CombineInstance {mesh=f.sharedMesh,transform=model.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray(),true,true);
                AssetDatabase.CreateAsset(mesh,Folder+"/Meshes/"+name+"_"+(n++)+".asset");
                var part=new GameObject(group.Key.name);part.transform.SetParent(model,false);part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=group.Key;part.isStatic=true;
            }
            foreach(var f in filters)UnityEngine.Object.DestroyImmediate(f.gameObject);
            model.gameObject.isStatic=true;
            var prefab=PrefabUtility.SaveAsPrefabAsset(model.gameObject,Folder+"/Prefabs/"+name+".prefab");prefabs.Add(name,prefab);UnityEngine.Object.DestroyImmediate(model.gameObject);
        }
        static GameObject Put(string name,Transform parent,Vector3 pos,Vector3 rotation=default)
        {
            var o=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[name],parent);o.transform.localPosition=pos;o.transform.localEulerAngles=rotation;return o;
        }
        static void CreateModels()
        {
            Begin("DieselGenerator");
            B(0,.18f,0,3.2f,.3f,1.45f,iron);B(.6f,.95f,0,1.5f,1.3f,1.15f,paint);C(-.8f,.8f,0,.48f,1.4f,rust,new Vector3(0,0,90));
            for(int i=0;i<8;i++)B(-1.4f+i*.17f,.8f,0,.065f,1,1,iron);
            for(int i=0;i<8;i++)B(.18f+i*.13f,.95f,-.59f,.055f,.65f,.035f,black);
            C(.8f,1.8f,.35f,.1f,.7f,rust);Rod(new Vector3(.8f,2.1f,.35f),new Vector3(1.4f,2.1f,.35f),.1f,rust);
            B(.65f,1.38f,-.65f,.65f,.28f,.15f,iron);C(.5f,1.4f,-.74f,.08f,.025f,paper,new Vector3(90,0,0));
            B(.82f,1.4f,-.74f,.1f,.08f,.02f,amber);Bounds(new Vector3(0,.8f,0),new Vector3(3.2f,1.6f,1.45f));Save();
            Begin("MaintenanceBench");
            B(0,1,0,2.8f,.15f,1.05f,wood);foreach(float x in new[]{-1.2f,1.2f})foreach(float z in new[]{-.38f,.38f})B(x,.48f,z,.09f,.96f,.09f,iron);
            B(0,.25f,0,2.5f,.08f,.8f,iron);B(.8f,.69f,0,.75f,.5f,.85f,paint);
            for(int i=0;i<3;i++){B(.8f,.53f+i*.16f,-.44f,.68f,.13f,.035f,iron);B(.8f,.53f+i*.16f,-.48f,.22f,.025f,.04f,rust);}
            B(-.9f,1.2f,-.25f,.35f,.3f,.32f,iron);Rod(new Vector3(-1.2f,1.18f,-.45f),new Vector3(-.6f,1.18f,-.45f),.025f,rust);
            B(.1f,1.12f,0,.6f,.08f,.3f,rust);B(.1f,1.25f,.12f,.6f,.2f,.04f,paint,new Vector3(-25,0,0));
            for(int i=0;i<3;i++)B(-.45f+i*.17f,1.09f,-.2f,.045f,.025f,.32f,iron,new Vector3(0,20+i*17,0));
            Bounds(new Vector3(0,.55f,0),new Vector3(2.8f,1.1f,1.05f));Save();
            Begin("ControlConsole");
            B(0,.75f,0,1.7f,1.5f,.75f,paint);B(0,1.6f,-.12f,1.8f,.18f,.95f,iron,new Vector3(15,0,0));
            for(int i=0;i<3;i++){B(-.55f+i*.55f,1.75f,.15f,.4f,.35f,.12f,black);C(-.55f+i*.55f,1.78f,.075f,.12f,.025f,paper,new Vector3(90,0,0));}
            for(int i=0;i<6;i++)C(-.65f+i*.26f,1.69f,-.4f,.04f,.025f,i==1?amber:rust);
            B(0,.75f,-.39f,1.55f,1.25f,.04f,iron);for(int i=0;i<5;i++)B(0,.45f+i*.12f,-.42f,1.2f,.035f,.025f,black);
            Bounds(new Vector3(0,.9f,0),new Vector3(1.8f,1.8f,1));Save();
            Begin("OfficeDesk");
            B(0,.8f,0,2,.12f,1,wood);foreach(float x in new[]{-.85f,.85f}){B(x,.4f,.35f,.07f,.8f,.07f,iron);B(x,.4f,-.35f,.07f,.8f,.07f,iron);}
            B(.6f,.45f,0,.5f,.6f,.8f,paint);for(int i=0;i<3;i++)B(.6f,.27f+i*.18f,-.42f,.18f,.025f,.04f,iron);
            B(-.3f,1.2f,.2f,.72f,.55f,.45f,iron,new Vector3(0,-12,0));B(-.26f,1.2f,-.045f,.56f,.4f,.035f,black,new Vector3(0,-12,0));
            Rod(new Vector3(-.48f,1.36f,-.09f),new Vector3(-.18f,1.14f,-.09f),.006f,paper);
            B(-.3f,.89f,-.29f,.65f,.035f,.22f,black,new Vector3(0,-8,0));for(int i=0;i<8;i++)B(-.55f+i*.07f,.912f,-.29f,.035f,.009f,.16f,paper);
            B(.5f,.9f,.1f,.38f,.08f,.52f,paper,new Vector3(0,12,0));C(.8f,.97f,-.28f,.065f,.18f,paper);
            Bounds(new Vector3(0,.5f,0),new Vector3(2,1,1));Save();
            Begin("Chair");B(0,.5f,0,.55f,.12f,.55f,wood);B(0,.88f,.25f,.55f,.6f,.09f,wood,new Vector3(-8,0,0));
            foreach(float x in new[]{-.23f,.23f})foreach(float z in new[]{-.23f,.23f})Rod(new Vector3(x,.48f,z),new Vector3(x*1.2f,0,z*1.2f),.025f,iron);
            Bounds(new Vector3(0,.55f,0),new Vector3(.65f,1.1f,.65f));Save();
            Begin("OpenLocker");
            B(0,1,0,.9f,2,.65f,paint);B(0,1,-.34f,.75f,1.8f,.035f,black);for(int i=0;i<4;i++)B(0,.3f+i*.45f,-.48f,.72f,.04f,.35f,iron);
            B(-.58f,1,-.6f,.08f,1.95f,.8f,paint,new Vector3(0,35,0));for(int i=0;i<3;i++)B(.1f,.33f+i*.45f,-.47f,.4f,.06f,.28f,paper);
            Bounds(new Vector3(-.15f,1,-.1f),new Vector3(1.3f,2,1));Save();
            Begin("LoadedPallet");
            for(int i=0;i<6;i++)B(-.6f+i*.24f,.18f,0,.18f,.08f,1.15f,wood);foreach(float x in new[]{-.5f,0,.5f})B(x,.08f,0,.14f,.14f,1.15f,wood);
            B(-.3f,.55f,0,.65f,.65f,.85f,cardboard);B(.4f,.48f,.15f,.65f,.5f,.65f,cardboard,new Vector3(0,8,0));B(-.25f,1.03f,.1f,.55f,.3f,.55f,cardboard,new Vector3(0,-12,0));
            B(-.3f,.89f,0,.08f,.01f,.85f,paper);B(.4f,.74f,.15f,.08f,.01f,.65f,paper,new Vector3(0,8,0));Bounds(new Vector3(0,.6f,0),new Vector3(1.5f,1.2f,1.2f));Save();
            Begin("ToppledRack");
            foreach(float x in new[]{-1.2f,1.2f})foreach(float z in new[]{-.4f,.4f})B(x,.8f,z,.065f,1.6f,.065f,iron);
            for(int i=0;i<4;i++)B(0,.15f+i*.45f,0,2.5f,.055f,.85f,wood);
            Bounds(new Vector3(0,.8f,0),new Vector3(2.5f,1.6f,.85f));Save();
            Begin("HandCart");B(0,.17f,0,1,.12f,1.5f,iron);foreach(float x in new[]{-.45f,.45f}){Rod(new Vector3(x,.2f,.65f),new Vector3(x,1.15f,.65f),.035f,rust);foreach(float z in new[]{-.55f,.55f})C(x,.12f,z,.12f,.08f,black,new Vector3(0,0,90));}Rod(new Vector3(-.45f,1.15f,.65f),new Vector3(.45f,1.15f,.65f),.04f,rust);Bounds(new Vector3(0,.5f,0),new Vector3(1.1f,1,1.6f));Save();
            Begin("Ladder");foreach(float x in new[]{-.32f,.32f})B(x,1.5f,0,.08f,3,.1f,wood);for(int i=0;i<9;i++)B(0,.2f+i*.32f,0,.65f,.055f,.09f,iron);Save();
            Begin("VentedPanel");B(0,0,0,1.3f,.85f,.1f,rust);B(0,0,-.06f,1.17f,.72f,.025f,black);for(int i=0;i<8;i++)B(0,-.3f+i*.085f,-.09f,1.1f,.035f,.065f,iron,new Vector3(-25,0,0));Save();
            Begin("FuseBox");B(0,0,0,.7f,1,.22f,paint);B(0,0,-.12f,.58f,.85f,.025f,black);for(int i=0;i<4;i++){B(-.13f,-.3f+i*.2f,-.15f,.12f,.12f,.08f,paper);B(.14f,-.3f+i*.2f,-.15f,.14f,.08f,.08f,rust);}B(-.43f,0,-.18f,.08f,1,.6f,iron,new Vector3(0,40,0));Save();
            Begin("BrokenPendant");Rod(new Vector3(0,0,0),new Vector3(.2f,-.9f,.1f),.018f,black);C(.2f,-1,.1f,.32f,.13f,iron,new Vector3(0,0,18));C(.2f,-1.09f,.1f,.22f,.02f,paper,new Vector3(0,0,18));Save();
            Begin("BottlesAndCans");for(int i=0;i<3;i++){float x=-.18f+i*.18f;C(x,.14f,0,.055f,.28f,i==1?iron:green);C(x,.3f,0,.022f,.09f,i==1?iron:green);}C(.2f,.06f,-.16f,.06f,.16f,rust,new Vector3(0,0,90));Save();
            Begin("Documents");for(int i=0;i<5;i++){B(-.35f+i*.16f,.006f+i*.004f,Mathf.Sin(i)*.16f,.25f,.005f,.34f,paper,new Vector3(0,i*28,0));for(int j=0;j<4;j++)B(-.35f+i*.16f,.01f+i*.004f,-.1f+j*.045f+Mathf.Sin(i)*.16f,.15f,.002f,.007f,black,new Vector3(0,i*28,0));}Save();
            Begin("RubbleCluster");for(int i=0;i<16;i++){float angle=i*2.4f;float radius=.15f+Random.value*.75f;B(Mathf.Cos(angle)*radius,Random.Range(.04f,.12f),Mathf.Sin(angle)*radius,.12f+Random.value*.28f,.08f+Random.value*.1f,.12f+Random.value*.25f,i%3==0?brick:plaster,new Vector3(Random.Range(-12,12),Random.Range(0,180),Random.Range(-10,10)));}B(.5f,.09f,0,.12f,.06f,1.5f,wood,new Vector3(0,28,0));Save();
            Begin("CableCoil");for(int i=0;i<28;i++){float a=i*Mathf.PI*2/28,b=(i+1)*Mathf.PI*2/28;Rod(new Vector3(Mathf.Cos(a)*.42f,.04f,Mathf.Sin(a)*.42f),new Vector3(Mathf.Cos(b)*.42f,.04f,Mathf.Sin(b)*.42f),.018f,black);}Rod(new Vector3(.42f,.04f,0),new Vector3(1.1f,.04f,-.4f),.018f,black);Save();
            Begin("EmergencyLamp");B(0,0,0,.6f,.24f,.2f,iron);B(0,0,-.12f,.46f,.14f,.08f,amber);for(int i=0;i<4;i++)B(-.24f+i*.16f,0,-.18f,.015f,.24f,.015f,iron);Save();
            Begin("TrashBin");C(0,.3f,0,.25f,.6f,iron);C(0,.61f,0,.23f,.015f,black);for(int i=0;i<3;i++)B(-.12f+i*.1f,.63f,0,.15f,.07f,.17f,paper,new Vector3(0,i*33,20));Bounds(new Vector3(0,.3f,0),new Vector3(.5f,.6f,.5f));Save();
        }
        static void Hall(Transform t)
        {
            Put("DieselGenerator",t,new Vector3(8.8f,0,9.8f),new Vector3(0,-18,0));Put("ControlConsole",t,new Vector3(13,0,4.6f),new Vector3(0,-35,0));
            Put("MaintenanceBench",t,new Vector3(-10.3f,0,-8.4f),new Vector3(0,180,0));Put("BottlesAndCans",t,new Vector3(-10,1.1f,-8.45f));
            Put("OpenLocker",t,new Vector3(-13.6f,0,-8.4f),new Vector3(0,135,0));Put("LoadedPallet",t,new Vector3(5.4f,0,9.5f),new Vector3(0,13,0));
            Put("CableCoil",t,new Vector3(8,.02f,6.7f));Put("Ladder",t,new Vector3(14.7f,0,8.2f),new Vector3(0,90,-12));
            Put("RubbleCluster",t,new Vector3(-13,.025f,-6.3f),new Vector3(0,14,0));Put("RubbleCluster",t,new Vector3(14,.025f,9.7f),new Vector3(0,105,0));
            Put("Documents",t,new Vector3(-8.7f,.025f,-7.6f),new Vector3(0,37,0));
            Put("FuseBox",t,new Vector3(-15.65f,2,-6),new Vector3(0,-90,0));Put("VentedPanel",t,new Vector3(15.65f,4.2f,6),new Vector3(0,90,0));
            Put("BrokenPendant",t,new Vector3(-8,7,-7));Put("BrokenPendant",t,new Vector3(9,7.2f,7));
            Cable(t,new[]{new Vector3(-15.55f,3,-6),new Vector3(-15.5f,4,-5),new Vector3(-15.5f,4.5f,-1),new Vector3(-15.5f,4,4)},.025f);
            Patch(t,new Vector3(10,.034f,8),new Vector3(2.5f,1,1.7f),false);Patch(t,new Vector3(-15.68f,1,-7),new Vector3(1,1,2),true,90);
            Poster(t,new Vector3(-7,2.5f,-11.67f),0,"SHIFT 03\nREPORT TO FOREMAN",paper);
            Poster(t,new Vector3(10.5f,2.7f,11.67f),180,"DANGER\nHIGH VOLTAGE",cardboard);
            Emergency(t,new Vector3(3,2.9f,-11.6f),0,false);
        }
        static void Storage(Transform t)
        {
            Put("LoadedPallet",t,new Vector3(-28.6f,0,-7.3f),new Vector3(0,12,0));Put("LoadedPallet",t,new Vector3(-24,0,-7.8f),new Vector3(0,-9,0));
            Put("LoadedPallet",t,new Vector3(-28.8f,0,8.5f),new Vector3(0,28,0));
            Put("ToppledRack",t,new Vector3(-21.4f,.48f,-5),new Vector3(72,18,0));
            Put("HandCart",t,new Vector3(-29,.55f,-3.3f),new Vector3(0,-23,105));
            Put("RubbleCluster",t,new Vector3(-20.7f,.03f,-7),new Vector3(0,34,0));Put("Documents",t,new Vector3(-28.8f,.025f,-4.7f));
            Put("BottlesAndCans",t,new Vector3(-28.5f,.03f,-5));Put("CableCoil",t,new Vector3(-22,.03f,8.5f));
            Put("Ladder",t,new Vector3(-33,0,-5),new Vector3(-13,90,0));
            Put("VentedPanel",t,new Vector3(-29,3.5f,-9.65f),new Vector3(0,180,0));Put("BrokenPendant",t,new Vector3(-27.5f,4.85f,-5));
            Patch(t,new Vector3(-29,.032f,-6),new Vector3(2,1,2),false);Patch(t,new Vector3(-31,1.5f,-9.65f),new Vector3(1.6f,1,1.1f),true,0);
            Poster(t,new Vector3(-25,2.6f,-9.65f),0,"DISPATCH\nNO COLLECTIONS",paper);
            Emergency(t,new Vector3(-23.5f,3.2f,11.6f),180,false);
        }
        static void Office(Transform t)
        {
            Put("OfficeDesk",t,new Vector3(30,0,-2.5f),new Vector3(0,90,0));Put("Chair",t,new Vector3(28.7f,.32f,-2.2f),new Vector3(0,12,83));
            Put("OpenLocker",t,new Vector3(32.8f,0,1),new Vector3(0,90,0));Put("TrashBin",t,new Vector3(31.5f,0,-4.2f));
            Put("Documents",t,new Vector3(29,.047f,-3.2f),new Vector3(0,54,0));Put("Documents",t,new Vector3(28.8f,.047f,-4),new Vector3(0,125,0));
            Put("BottlesAndCans",t,new Vector3(22,.59f,-3.8f));Put("Documents",t,new Vector3(21.7f,.59f,-3.8f),new Vector3(0,27,0));
            Put("LoadedPallet",t,new Vector3(31.5f,0,8.7f),new Vector3(0,-15,0));Put("TrashBin",t,new Vector3(19,0,-7));
            Put("RubbleCluster",t,new Vector3(29,.045f,-8),new Vector3(0,16,0));Put("RubbleCluster",t,new Vector3(20,.045f,-8.4f),new Vector3(0,104,0));
            Put("FuseBox",t,new Vector3(32,2.8f,-9.5f),new Vector3(0,180,0));Put("BrokenPendant",t,new Vector3(29,5,-4));
            Put("VentedPanel",t,new Vector3(30,4,-9.5f),new Vector3(0,180,0));
            Poster(t,new Vector3(27.9f,2.1f,-9.59f),0,"MISSING\nHAVE YOU SEEN THEM?",paper);
            Poster(t,new Vector3(19,2.3f,11.6f),180,"WATER RATION\nONE PER PERSON",cardboard);
            Patch(t,new Vector3(21,.047f,-6.5f),new Vector3(1.7f,1,1.3f),false);Patch(t,new Vector3(29,1,-9.55f),new Vector3(1.2f,1,1.4f),true,0);
            // A stopped clock above the improvised office.
            model=Group("Stopped clock",t);model.localPosition=new Vector3(30,3.2f,-9.5f);
            C(0,0,0,.35f,.09f,iron,new Vector3(90,0,0));C(0,0,.06f,.3f,.02f,paper,new Vector3(90,0,0));
            B(.09f,.03f,.08f,.2f,.022f,.015f,black,new Vector3(0,0,25));B(0,.12f,.08f,.02f,.23f,.015f,black,new Vector3(0,0,-12));
            Emergency(t,new Vector3(29,3.1f,11.55f),180,true);
        }
        static void Corridors(Transform t)
        {
            Put("FuseBox",t,new Vector3(3.6f,-.1f,-26),new Vector3(0,90,0));Put("VentedPanel",t,new Vector3(-3.6f,.2f,-28),new Vector3(0,-90,0));
            Put("RubbleCluster",t,new Vector3(2.8f,-2.59f,-29),new Vector3(0,64,0));Put("CableCoil",t,new Vector3(-2.7f,-2.59f,-26));
            Patch(t,new Vector3(2,-2.59f,-28),new Vector3(1.5f,1,2),false);
            Cable(t,new[]{new Vector3(3.5f,.8f,-22),new Vector3(3.5f,.6f,-25),new Vector3(3.4f,-.6f,-26),new Vector3(3.5f,.5f,-29)},.035f);
            Poster(t,new Vector3(2.8f,-.3f,-31.7f),0,"FLOOD RISK\nPUMP OFFLINE",cardboard);
            Emergency(t,new Vector3(0,1,-31.7f),0,true);
        }
        static void Cable(Transform t,Vector3[] points,float radius)
        {
            model=Group("Sagging exposed cable",t);for(int i=1;i<points.Length;i++)Rod(points[i-1],points[i],radius,black);
        }
        static Mesh PatchMesh()
        {
            var mesh=new Mesh();var vs=new Vector3[15];var tris=new int[42];
            for(int i=0;i<14;i++){float a=i*Mathf.PI*2/14;vs[i+1]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Random.Range(.7f,1);tris[i*3]=0;tris[i*3+1]=(i+1)%14+1;tris[i*3+2]=i+1;}
            mesh.vertices=vs;mesh.triangles=tris;mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,Folder+"/Meshes/Irregular residue.asset");return mesh;
        }
        static void Patch(Transform t,Vector3 p,Vector3 scale,bool wall,float yaw=0)
        {var g=Group("Localized damp and oil stain",t);g.localPosition=p;g.localScale=scale;g.localRotation=Quaternion.Euler(wall?90:0,yaw,0);g.gameObject.AddComponent<MeshFilter>().sharedMesh=patch;g.gameObject.AddComponent<MeshRenderer>().sharedMaterial=stain;g.gameObject.isStatic=true;}
        static void Poster(Transform t,Vector3 p,float yaw,string text,Material mat)
        {
            model=Group("Torn notice - "+text.Replace('\n',' '),t);model.localPosition=p;model.localEulerAngles=new Vector3(0,yaw,-3);
            B(0,0,0,.85f,1.05f,.012f,mat);B(-.32f,.49f,.015f,.18f,.08f,.015f,cardboard,new Vector3(0,0,8));
            var g=Group("Printed notice",model);g.localPosition=new Vector3(0,0,.018f);g.localEulerAngles=new Vector3(0,180,0);
            var tm=g.gameObject.AddComponent<TextMesh>();tm.text=text;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=48;tm.characterSize=.22f/text.Split('\n').Max(s=>s.Length);tm.color=new Color(.12f,.12f,.1f);g.GetComponent<MeshRenderer>().sharedMaterial=Load("World lettering");
        }
        static void Emergency(Transform t,Vector3 p,float yaw,bool powered)
        {
            var g=Put("EmergencyLamp",t,p,new Vector3(0,yaw+180,0));
            if(!powered)return;
            var l=Group("Local emergency spill",g.transform).gameObject.AddComponent<Light>();l.transform.localPosition=new Vector3(0,-.2f,-.3f);l.type=LightType.Point;l.color=new Color(1,.57f,.25f);l.range=5;l.intensity=1.8f;l.shadows=LightShadows.None;
        }
    }
}
