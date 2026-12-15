using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace MainStage.Editor
{
    public static class MainStageBuilder
    {
        const string Root = "Assets/MainStage";
        static Transform env, buildings, industrial, props, debris, furniture, lights;
        static Material concrete, brick, steel, rust, wood, asphalt, moss, dark, glass, yellow, paper, glow;
        static int meshId;
        [MenuItem("Tools/MainStage/Create MainStage (preserve existing)")]
        public static void Build()
        {
            if (File.Exists("Assets/Scenes/MainStage.unity")) { Debug.Log("MainStage already exists; preserved."); return; }
            Random.InitState(71031);
            Directory.CreateDirectory(Root + "/Materials"); Directory.CreateDirectory(Root + "/Meshes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Stage01").transform;
            env = Group("Environment", root); Group("Ground", env); buildings = Group("Buildings", env);
            Group("Walls", env); industrial = Group("IndustrialStructures", env); Group("Roads", env);
            var interior = Group("Interior", root); Group("MainArea", interior); Group("StorageRoom", interior); Group("Office", interior);
            props = Group("Props", root); furniture = Group("Furniture", props); debris = Group("Debris", props);
            Group("Barrels", props); Group("Vehicles", props); lights = Group("Lighting", root);
            Materials(); Ground(); Hall(); Storage(); Shop(); Alley(); Tunnel(); Dressing();
            var entries = Group("ZombieEntries", root);
            Marker("ZombieEntry_01", new Vector3(-32,0,3), 90, "Broken loading window / storage", entries);
            Marker("ZombieEntry_02", new Vector3(0,0,30), 180, "Destroyed north gate", entries);
            Marker("ZombieEntry_03", new Vector3(31,0,23), -90, "Collapsed alley wall", entries);
            Marker("ZombieEntry_04", new Vector3(0,-2.6f,-30), 0, "Service tunnel", entries);
            Marker("ZombieEntry_05", new Vector3(32,0,-3), -90, "Shattered shop entrance", entries);
            var spawns = Group("SpawnPoints", root);
            Marker("PlayerSpawn", new Vector3(0,.12f,-7), 0, "Safe central start", spawns, MainStageMarker.Kind.PlayerSpawn);
            Marker("FutureUpgradeSpace", new Vector3(11,0,-8), 0, "Reserved 3m equipment bay", spawns, MainStageMarker.Kind.UpgradeSpace);
            Player(root); Lighting();
            MainStageFinish.Apply(false);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainStage.unity");
            AssetDatabase.SaveAssets();
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == scene.path)) { list.Add(new EditorBuildSettingsScene(scene.path, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Validate();
            Debug.Log("STAGE01_BUILD_SUCCESS: Saved populated scene.");
        }
        static Transform Group(string name, Transform parent) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        static GameObject Box(string name, Vector3 p, Vector3 s, Material m, Transform parent = null, bool collision = true)
        { return Primitive(PrimitiveType.Cube, name, p, s, m, parent, collision); }
        static GameObject Primitive(PrimitiveType type, string name, Vector3 p, Vector3 s, Material m, Transform parent, bool collision = true)
        {
            var o = GameObject.CreatePrimitive(type); o.name = name; o.transform.SetParent(parent ? parent : props);
            o.transform.position = p; o.transform.localScale = s; o.GetComponent<Renderer>().sharedMaterial = m;
            if (!collision) UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
            o.isStatic = true; return o;
        }
        static void Beam(string name, Vector3 a, Vector3 b, float width, Material m, Transform parent = null)
        {
            var o = Box(name, (a+b)/2, new Vector3(width, Vector3.Distance(a,b), width), m, parent);
            o.transform.up = (b-a).normalized;
        }
        static void Pipe(Vector3 a, Vector3 b, float r)
        {
            var o = Primitive(PrimitiveType.Cylinder,"Rusted pipe",(a+b)/2,new Vector3(r*2, Vector3.Distance(a,b)/2,r*2),rust,industrial);
            o.transform.up = (b-a).normalized;
            for(float t=0;t<=1;t+=.2f) { var ring = Primitive(PrimitiveType.Cylinder,"Pipe collar",Vector3.Lerp(a,b,t),new Vector3(r*2.4f,.07f,r*2.4f),steel,industrial); ring.transform.up=(b-a).normalized; }
        }
        static Material Mat(string name, Color color, int pattern = 0, float metal = 0)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.name=name;
            m.SetColor("_BaseColor",color); m.SetFloat("_Metallic",metal); m.SetFloat("_Smoothness",metal>0?.3f:.13f);
            if(pattern>0)
            {
                const int n=256; var texture=new Texture2D(n,n,TextureFormat.RGB24,true); texture.name=name+" weathering";
                var pixels=new Color[n*n];
                for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                {
                    float noise=Mathf.PerlinNoise(x*.065f,y*.065f)*.33f+Mathf.PerlinNoise(x*.28f,y*.28f)*.15f+Random.value*.13f;
                    float v=.5f+noise;
                    if(pattern==2 && (y%32<3 || (x+((y/32)%2)*32)%64<3)) v=.35f;
                    if(pattern==3 && (x%32<2)) v=.38f;
                    if(pattern==1 && Mathf.Abs(Mathf.Sin(x*.026f+Mathf.Sin(y*.035f)*1.4f))<.025f) v*=.4f;
                    pixels[y*n+x]=new Color(v,v,v);
                }
                texture.SetPixels(pixels); texture.Apply();
                var path=Root+"/Materials/"+name+".png"; File.WriteAllBytes(path,texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path); var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path); m.SetTexture("_BaseMap",tex);
                m.SetTextureScale("_BaseMap",new Vector2(2,2));
            }
            AssetDatabase.CreateAsset(m,Root+"/Materials/"+name+".mat"); return m;
        }
        static void Materials()
        {
            concrete=Mat("Weathered plaster",new Color(.5f,.48f,.4f),1);
            brick=Mat("Exposed brick",new Color(.46f,.24f,.15f),2);
            steel=Mat("Dark iron",new Color(.17f,.21f,.2f),3,.65f);
            rust=Mat("Oxidised steel",new Color(.39f,.21f,.11f),1,.45f);
            wood=Mat("Old timber",new Color(.33f,.25f,.14f),3);
            asphalt=Mat("Cracked concrete",new Color(.22f,.25f,.23f),1);
            moss=Mat("Dusty sage vegetation",new Color(.19f,.27f,.17f));
            dark=Mat("Interior shadow",new Color(.06f,.085f,.08f));
            glass=Mat("Remaining glass",new Color(.32f,.48f,.46f),0,.7f);
            yellow=Mat("Faded safety ochre",new Color(.68f,.48f,.12f),1);
            paper=Mat("Dust and paper",new Color(.61f,.57f,.43f),1);
            glow=Mat("Amber lamp",new Color(1,.61f,.24f)); glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor",new Color(1,.47f,.12f)*2);
        }
        static void Ground()
        {
            Box("Main foundation",new Vector3(0,-.3f,3),new Vector3(70,.6f,34),asphalt,env.Find("Ground"));
            Box("Alley foundation",new Vector3(0,-.3f,25),new Vector3(70,.6f,10),asphalt,env.Find("Ground"));
            Box("South west foundation",new Vector3(-20,-.3f,-24),new Vector3(30,.6f,20),asphalt,env.Find("Ground"));
            Box("South east foundation",new Vector3(20,-.3f,-24),new Vector3(30,.6f,20),asphalt,env.Find("Ground"));
            for(int x=-34;x<=34;x+=4) for(int z=-12;z<=28;z+=4)
                Box("Uneven paving joint",new Vector3(x,.008f,z),new Vector3(.025f,.012f,3.85f),dark,env.Find("Roads"),false);
            for(int i=0;i<4;i++)
            {
                Vector3 p=i<2?new Vector3(i==0?-35:35,3,0):new Vector3(0,3,i==2?32:-35);
                Box("Perimeter retaining wall",p,i<2?new Vector3(1,6,70):new Vector3(70,6,1),concrete,env.Find("Walls"));
            }
        }
        // Wall frontage with a generous 4m passage and a supported lintel.
        static void DoorWall(Vector3 center, float width, float height, bool alongZ, Material m, Transform parent)
        {
            Vector3 axis=alongZ?Vector3.forward:Vector3.right;
            Vector3 size=alongZ?new Vector3(.5f,height,(width-4)/2):new Vector3((width-4)/2,height,.5f);
            Box("Wall beside opening",center+axis*(width/4+1)+Vector3.up*height/2,size,m,parent);
            Box("Wall beside opening",center-axis*(width/4+1)+Vector3.up*height/2,size,m,parent);
            Box("Exposed lintel",center+Vector3.up*(height-.45f),alongZ?new Vector3(.6f,.9f,4):new Vector3(4,.9f,.6f),steel,parent);
        }
        static void Hall()
        {
            var h=Group("01 Assembly hall",buildings);
            DoorWall(new Vector3(0,0,12),32,7,false,brick,h); DoorWall(new Vector3(0,0,-12),32,7,false,concrete,h);
            DoorWall(new Vector3(-16,0,0),24,7,true,concrete,h); DoorWall(new Vector3(16,0,0),24,7,true,concrete,h);
            for(int z=-10;z<=10;z+=5)
            {
                foreach(int x in new[]{-14,14})
                {
                    if(z==0)continue; // Keep east/west door approaches unobstructed.
                    Box("Column footing",new Vector3(x,.3f,z),new Vector3(1,.6f,1),concrete,h);
                    Box("Iron column",new Vector3(x,3.8f,z),new Vector3(.3f,7.6f,.35f),rust,industrial);
                    Box("Column flange",new Vector3(x,3.8f,z+.18f),new Vector3(.7f,7.6f,.08f),steel,industrial);
                }
                Beam("Roof truss tie",new Vector3(-14,7.3f,z),new Vector3(14,7.3f,z),.18f,steel,industrial);
                Beam("Roof truss left",new Vector3(-14,7.3f,z),new Vector3(0,9,z),.22f,rust,industrial);
                Beam("Roof truss right",new Vector3(14,7.3f,z),new Vector3(0,9,z),.22f,rust,industrial);
                for(int x=-12;x<13;x+=4) Beam("Truss diagonal",new Vector3(x,7.3f,z),new Vector3(x+2,8.7f-Mathf.Abs(x)*.09f,z),.09f,steel,industrial);
            }
            for(int z=-9;z<12;z+=4) for(int x=-12;x<=12;x+=8)
            {
                if((z>0&&x==0)||(z==3&&x==8))continue;
                var roof=Box("Torn corrugated roof",new Vector3(x,8.65f-Mathf.Abs(x)*.11f,z),new Vector3(7.7f,.12f,3.6f),steel,h);
                roof.transform.rotation=Quaternion.Euler(0,0,x<0?7:-7);
                for(int r=-3;r<=3;r++) Box("Roof seam",new Vector3(x+r,8.8f-Mathf.Abs(x+r)*.11f,z),new Vector3(.05f,.09f,3.6f),rust,h,false);
            }
            Pipe(new Vector3(-13,5,-10),new Vector3(-13,5,26),.27f);
            Pipe(new Vector3(13,5,-10),new Vector3(13,5,12),.19f);
            Pipe(new Vector3(-13,5,8),new Vector3(13,5,8),.23f);
            for(int x=-11;x<=11;x+=22) for(int z=-7;z<=7;z+=14) Crate(new Vector3(x,0,z));
            Box("Raised maintenance deck",new Vector3(-10,2.35f,8),new Vector3(8,.3f,4),steel,industrial);
            for(int i=0;i<12;i++) Box("Stair tread",new Vector3(-10,.1f+i*.2f,2.1f+i*.35f),new Vector3(2,.2f,.4f),rust,industrial);
            foreach(float x in new[]{-11.1f,-8.9f})
            { Beam("Stair handrail",new Vector3(x,1.1f,1.9f),new Vector3(x,3.5f,6.2f),.07f,steel,industrial); }
            for(int x=-14;x<=-6;x+=2) { Beam("Deck baluster",new Vector3(x,2.5f,10),new Vector3(x,3.5f,10),.07f,steel,industrial); }
            Beam("Deck railing",new Vector3(-14,3.5f,10),new Vector3(-6,3.5f,10),.08f,steel,industrial);
            Beam("Deck end railing",new Vector3(-6,3.5f,6),new Vector3(-6,3.5f,10),.08f,steel,industrial);
            for(int x=-12;x<=12;x+=8) { Box("Deck support",new Vector3(x== -12?-12:-7,1.1f,9),new Vector3(.2f,2.2f,.2f),steel,industrial); }
            Sign("ASSEMBLY / 01",new Vector3(0,4.8f,11.68f),180,2.8f);
            Sign("STORAGE  <",new Vector3(-15.65f,3,0),90,1.3f);
            Sign(">  MARKET",new Vector3(15.65f,3,0),-90,1.3f);
            Sign("SERVICE TUNNEL",new Vector3(0,3.5f,-11.65f),0,1.5f);
            for(int x=-7;x<=7;x+=14)
            {
                Box("Machine base",new Vector3(x,.45f,4),new Vector3(2.5f,.9f,2.3f),concrete,industrial);
                Primitive(PrimitiveType.Cylinder,"Abandoned pressure vessel",new Vector3(x,1.9f,4),new Vector3(1.5f,1.1f,1.5f),steel,industrial);
                Pipe(new Vector3(x,2.1f,4),new Vector3(x,2.1f,6),.16f);
            }
            for(int x=-6;x<=6;x+=6) Lamp(new Vector3(x,6.2f,-4),true);
        }
        static void Storage()
        {
            var t=Group("02 Storage",buildings);
            DoorWall(new Vector3(-26,0,12),16,5,false,brick,t);
            DoorWall(new Vector3(-34,0,3),18,5,true,brick,t);
            Box("Store south wall",new Vector3(-26,2.5f,-10),new Vector3(16,5,.5f),concrete,t);
            Box("Store roof",new Vector3(-26,5.1f,0),new Vector3(16,.2f,20),steel,t);
            for(int x=-31;x<=-21;x+=10)
            {
                for(int z=-7;z<=7;z+=7)
                {
                    if(x==-21 && z==0)continue;
                    for(int y=1;y<=3;y++) Box("Storage shelf",new Vector3(x,y,z),new Vector3(2.2f,.12f,3),wood,furniture);
                    foreach(float dx in new[]{-1.1f,1.1f}) foreach(float dz in new[]{-1.5f,1.5f}) Box("Shelf upright",new Vector3(x+dx,1.6f,z+dz),new Vector3(.09f,3.2f,.09f),steel,furniture);
                    Crate(new Vector3(x,1.05f,z)); Barrel(new Vector3(x,0,z+2.3f));
                }
            }
            Lamp(new Vector3(-26,4,1),true); Sign("02 / STORES",new Vector3(-26,3.7f,11.6f),180,1.3f);
        }
        static void Shop()
        {
            var t=Group("05 Abandoned shop",buildings);
            DoorWall(new Vector3(26,0,12),16,5,false,concrete,t);
            DoorWall(new Vector3(34,0,-3),18,5,true,concrete,t);
            Box("Shop south wall",new Vector3(26,2.5f,-10),new Vector3(16,5,.5f),brick,t);
            Box("Broken shop roof",new Vector3(28,5.2f,-3),new Vector3(12,.2f,14),concrete,t);
            for(int x=20;x<=32;x+=4) Window(new Vector3(x,2.1f,-9.65f),t);
            Box("Faded green dado",new Vector3(26,.7f,-9.68f),new Vector3(16,1.4f,.08f),moss,t);
            for(int x=19;x<33;x+=2) for(int z=-9;z<11;z+=2) Box("Worn floor tile",new Vector3(x,.014f,z),new Vector3(1.94f,.025f,1.94f),(x+z)%4==0?concrete:asphalt,t,false);
            Box("Shop counter",new Vector3(29,.55f,5),new Vector3(5,1.1f,1.3f),wood,furniture);
            Box("Counter top",new Vector3(29,1.15f,5),new Vector3(5.2f,.12f,1.5f),concrete,furniture);
            Box("Sofa seat",new Vector3(22,.55f,-6),new Vector3(3,.65f,1.2f),moss,furniture);
            Box("Sofa back",new Vector3(22,1,-6.6f),new Vector3(3,1,.3f),moss,furniture);
            foreach(float x in new[]{20.5f,23.5f}) Box("Sofa arm",new Vector3(x,.8f,-6),new Vector3(.35f,.8f,1.4f),wood,furniture);
            Box("Coffee table",new Vector3(22,.5f,-3.8f),new Vector3(2,.12f,1),wood,furniture);
            foreach(float x in new[]{21.2f,22.8f}) Box("Table leg",new Vector3(x,.25f,-3.8f),new Vector3(.12f,.5f,.65f),steel,furniture);
            for(int i=0;i<3;i++)
            {
                Box("Open electrical cabinet",new Vector3(31+i*.8f,1.3f,-8.9f),new Vector3(.7f,2.6f,.6f),steel,furniture);
                Box("Cabinet dark recess",new Vector3(31+i*.8f,1.4f,-8.55f),new Vector3(.55f,2.1f,.07f),dark,furniture,false);
                for(int j=0;j<5;j++) Box("Exposed switch",new Vector3(31+i*.8f,.6f+j*.35f,-8.48f),new Vector3(.3f,.12f,.12f),rust,furniture,false);
            }
            Lamp(new Vector3(27,4.3f,-1),true); Sign("LAST STOP / MARKET",new Vector3(26,4.1f,11.65f),180,1.2f);
        }
        static void Window(Vector3 p, Transform t)
        {
            Box("Blackened window recess",p,new Vector3(2.5f,2.8f,.06f),dark,t,false);
            foreach(float dx in new[]{-1.3f,0,1.3f}) Box("Broken window mullion",p+new Vector3(dx,0,.06f),new Vector3(.09f,3,.12f),wood,t);
            foreach(float dy in new[]{-1.5f,0,1.5f}) Box("Window cross rail",p+new Vector3(0,dy,.06f),new Vector3(2.7f,.09f,.12f),wood,t);
            for(int i=0;i<3;i++) Shard(p+new Vector3(Random.Range(-1f,1f),Random.Range(-1f,1f),.13f),glass,t,.5f);
        }
        static void Alley()
        {
            var t=Group("03 Ruined street",buildings);
            // Multiple broken facades leave the east-west loop open at ground level.
            for(int x=-29;x<=29;x+=10)
            {
                float height=Random.Range(8f,14f);
                Box("Brick tenement shell",new Vector3(x,height/2,30.5f),new Vector3(8,height,1),brick,t);
                for(int y=2;y<height-1;y+=3) for(int dx=-2;dx<=2;dx+=4) Window(new Vector3(x+dx,y,29.9f),t);
                for(int i=0;i<5;i++)
                {
                    var patch=Box("Flaking plaster",new Vector3(x+Random.Range(-3f,3f),Random.Range(1,height-1),29.93f),new Vector3(Random.Range(.6f,2),Random.Range(.4f,2),.07f),concrete,t,false);
                    patch.transform.rotation=Quaternion.Euler(0,0,Random.Range(-12,12));
                }
                for(int i=0;i<4;i++) Box("Jagged parapet",new Vector3(x-3+i*2,height+Random.Range(.1f,.8f),30.5f),new Vector3(1.7f,Random.Range(.4f,1.8f),1),brick,t);
            }
            // An actual breached wall, with uneven masonry on either side.
            DoorWall(new Vector3(0,0,29),8,4,false,rust,t);
            Sign("QUARANTINE / KEEP OUT",new Vector3(0,3.2f,28.6f),180,1.1f);
            for(int x=-12;x<=12;x+=24)
            {
                Primitive(PrimitiveType.Cylinder,"Oxidised storage silo",new Vector3(x,6,17),new Vector3(4,6,4),rust,industrial);
                for(int y=1;y<12;y+=3) Primitive(PrimitiveType.Cylinder,"Silo band",new Vector3(x,y,17),new Vector3(4.15f,.08f,4.15f),steel,industrial);
            }
            Pipe(new Vector3(-30,6,20),new Vector3(30,6,20),.45f);
            for(int x=-28;x<=28;x+=14) { if(x!=0)Beam("Pipe bridge support",new Vector3(x,0,20),new Vector3(x,6,20),.2f,steel,industrial); }
            Car(new Vector3(7,0,26)); Car(new Vector3(-18,0,26));
            // Distant skyline inside the closed boundary; never part of the playable floor.
            for(int x=-30;x<=30;x+=6) Box("Distant chimney",new Vector3(x,9,33),new Vector3(2,Random.Range(12,21),2),steel,t);
        }
        static void Tunnel()
        {
            var t=Group("04 Service tunnel",buildings);
            // A continuous walkable descent from y=0 to y=-2.6 over 8 metres.
            var ramp=Box("Tunnel access ramp",new Vector3(0,-1.46f,-18),new Vector3(4,.3f,8.42f),concrete,t);
            ramp.transform.rotation=Quaternion.Euler(-18,0,0);
            Box("Tunnel threshold",new Vector3(0,-.17f,-13),new Vector3(4,.34f,2),concrete,t);
            Box("Underground floor",new Vector3(0,-2.85f,-27),new Vector3(8,.5f,10),asphalt,t);
            foreach(int x in new[]{-4,4}) Box("Tunnel retaining wall",new Vector3(x,-.1f,-25),new Vector3(.6f,5.5f,16),concrete,t);
            foreach(float x in new[]{-2.3f,2.3f}) Box("Access side wall",new Vector3(x,.2f,-17),new Vector3(.5f,3.6f,6),concrete,t);
            Box("Tunnel ceiling",new Vector3(0,2,-26),new Vector3(8,.5f,12),concrete,t);
            Box("Tunnel end bulkhead",new Vector3(0,-.3f,-32),new Vector3(8,5,.4f),steel,t);
            for(int z=-23;z>=-30;z-=3) { Pipe(new Vector3(-3,1,z),new Vector3(3,1,z),.12f); Lamp(new Vector3(0,1.5f,z),false); }
            Sign("04 / LOWER SERVICE",new Vector3(0,.1f,-31.7f),0,1.1f);
        }
        static void Crate(Vector3 p)
        {
            Box("Supply crate",p+Vector3.up*.65f,new Vector3(1.3f,1.3f,1.3f),wood);
            foreach(float x in new[]{-.5f,.5f}) Box("Crate strap",p+new Vector3(x,.65f,0),new Vector3(.09f,1.34f,1.34f),rust);
            Beam("Crate diagonal",p+new Vector3(-.55f,.1f,-.67f),p+new Vector3(.55f,1.2f,-.67f),.09f,wood);
        }
        static void Barrel(Vector3 p)
        {
            var t=props.Find("Barrels"); Primitive(PrimitiveType.Cylinder,"Abandoned drum",p+Vector3.up*.6f,new Vector3(.85f,.6f,.85f),rust,t);
            foreach(float y in new[]{.15f,.95f}) Primitive(PrimitiveType.Cylinder,"Drum hoop",p+Vector3.up*y,new Vector3(.89f,.04f,.89f),steel,t);
        }
        static void Car(Vector3 p)
        {
            var t=Group("Burnt out sedan",props.Find("Vehicles"));
            Box("Car chassis",p+Vector3.up*.6f,new Vector3(2,.65f,4.3f),rust,t);
            Box("Engine bonnet",p+new Vector3(0,1,1.35f),new Vector3(1.9f,.3f,1.5f),steel,t);
            Box("Empty cabin",p+new Vector3(0,1.3f,-.3f),new Vector3(1.7f,1.2f,1.8f),dark,t);
            Box("Dented roof",p+new Vector3(0,1.95f,-.3f),new Vector3(1.9f,.12f,2),steel,t);
            foreach(float x in new[]{-.9f,.9f}) foreach(float z in new[]{-1.3f,1.3f})
            { var tire=Primitive(PrimitiveType.Cylinder,"Flat tire",p+new Vector3(x,.45f,z),new Vector3(.8f,.16f,.8f),dark,t); tire.transform.rotation=Quaternion.Euler(0,0,90); }
            foreach(float x in new[]{-.85f,.85f}) foreach(float z in new[]{-1.2f,.6f}) Beam("Exposed cabin pillar",p+new Vector3(x,.9f,z),p+new Vector3(x,1.95f,z),.08f,rust,t);
        }
        static void Shard(Vector3 p, Material m, Transform parent, float size)
        {
            var mesh=new Mesh(); mesh.name="Fractured fragment";
            mesh.vertices=new[]{new Vector3(-size,0,0),new Vector3(size*.4f,.12f,0),new Vector3(size*.2f,size*1.4f,.04f),new Vector3(0,size*.4f,.18f)};
            mesh.triangles=new[]{0,2,1,0,1,3,1,2,3,2,0,3}; mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh,Root+"/Meshes/Fragment"+(meshId++)+".asset");
            var go=new GameObject("Fractured masonry / glass"); go.transform.SetParent(parent); go.transform.position=p;
            go.AddComponent<MeshFilter>().sharedMesh=mesh; go.AddComponent<MeshRenderer>().sharedMaterial=m; go.isStatic=true;
        }
        static void Dressing()
        {
            for(int i=0;i<160;i++)
            {
                // Debris stays along walls, leaving the four main approaches clear.
                float x=Random.Range(-33f,33f),z=Random.value>.5f?Random.Range(26.5f,28.5f):Random.Range(-9.2f,-8f);
                if(Mathf.Abs(x)<3)continue;
                var o=Box("Broken masonry",new Vector3(x,.1f,z),new Vector3(Random.Range(.12f,.65f),Random.Range(.1f,.35f),Random.Range(.15f,.6f)),i%3==0?brick:concrete,debris,false);
                o.transform.rotation=Quaternion.Euler(Random.Range(-20,20),Random.Range(0,360),Random.Range(-15,15));
                if(i%8==0) Shard(new Vector3(x,.05f,z),brick,debris,.4f);
            }
            for(int i=0;i<95;i++)
            {
                float x=Random.Range(-33f,33f),z=Random.Range(14f,29f);
                if(Mathf.Abs(x)<3||Mathf.Abs(z-23)<2)continue;
                for(int j=0;j<3;j++)
                {
                    var o=Box("Wild grass",new Vector3(x+j*.11f,.22f,z),new Vector3(.045f,Random.Range(.25f,.65f),.1f),moss,debris,false);
                    o.transform.rotation=Quaternion.Euler(Random.Range(-25,25),Random.Range(0,180),Random.Range(-25,25));
                }
            }
            for(int i=0;i<18;i++)
            {
                var o=Box("Scattered paper",new Vector3(Random.Range(19f,32f),.04f,Random.Range(-8f,9f)),new Vector3(.3f,.008f,.42f),paper,debris,false);
                o.transform.rotation=Quaternion.Euler(0,Random.Range(0,180),0);
            }
            foreach(var p in new[]{new Vector3(12,0,-6),new Vector3(12,0,-7.2f),new Vector3(-20,0,16),new Vector3(29,0,16)})Barrel(p);
            for(int i=0;i<6;i++)
            {
                var b=Box("Collapsed structural beam",new Vector3(19+i*.7f,.5f,17),new Vector3(.3f,.3f,4),rust,debris);
                b.transform.rotation=Quaternion.Euler(0,25+i*9,12);
            }
            for(int z=-7;z<=7;z+=2) foreach(int x in new[]{-3,3}) Box("Worn route marking",new Vector3(x,.025f,z),new Vector3(.1f,.015f,.8f),yellow,env.Find("Roads"),false);
        }
        static void Sign(string text, Vector3 p, float yaw, float scale)
        {
            var t=Group("Sign: "+text,props); t.position=p; t.rotation=Quaternion.Euler(0,yaw,0);
            var b=Box("Enamel sign backing",p,new Vector3(scale*2.8f,.7f,.07f),steel,t,false); b.transform.localRotation=Quaternion.identity;
            var g=new GameObject("Lettering"); g.transform.SetParent(t,false); g.transform.localPosition=new Vector3(0,0,-.05f); g.transform.localRotation=Quaternion.Euler(0,180,0);
            var tm=g.AddComponent<TextMesh>(); tm.text=text; tm.anchor=TextAnchor.MiddleCenter; tm.alignment=TextAlignment.Center;
            tm.fontSize=64; tm.characterSize=.055f*scale; tm.color=new Color(.85f,.77f,.52f);
        }
        static void Lamp(Vector3 p, bool warm)
        {
            Primitive(PrimitiveType.Cylinder,"Hanging lamp shade",p,new Vector3(.65f,.15f,.65f),steel,lights,false);
            Primitive(PrimitiveType.Sphere,"Lamp bulb",p-Vector3.up*.17f,new Vector3(.22f,.12f,.22f),glow,lights,false);
            var o=new GameObject("Practical light"); o.transform.SetParent(lights); o.transform.position=p-Vector3.up*.35f;
            var l=o.AddComponent<Light>(); l.type=LightType.Point; l.color=warm?new Color(1,.72f,.4f):new Color(.45f,.68f,.65f); l.intensity=warm?3:2; l.range=warm?10:6; l.shadows=LightShadows.None;
        }
        static void Player(Transform root)
        {
            var go=new GameObject("Player"); go.transform.SetParent(root); go.transform.position=new Vector3(0,.12f,-7);
            var cc=go.AddComponent<CharacterController>(); cc.height=1.8f;cc.radius=.32f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.3f;cc.slopeLimit=48;cc.skinWidth=.04f;
            var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.SetParent(go.transform,false);cam.transform.localPosition=new Vector3(0,1.65f,0);
            var c=cam.AddComponent<Camera>();c.fieldOfView=76;c.nearClipPlane=.06f;c.farClipPlane=220;c.backgroundColor=new Color(.36f,.43f,.43f);c.clearFlags=CameraClearFlags.Skybox;
            cam.AddComponent<AudioListener>();cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            go.AddComponent<MainStagePlayer>().viewCamera=c;
            var torch=new GameObject("Flashlight (F)");torch.transform.SetParent(cam.transform,false);var l=torch.AddComponent<Light>();l.type=LightType.Spot;l.range=22;l.spotAngle=65;l.intensity=4;l.color=new Color(.9f,.91f,.78f);l.shadows=LightShadows.Soft;
        }
        static void Marker(string name, Vector3 p,float yaw,string description,Transform parent,MainStageMarker.Kind kind=MainStageMarker.Kind.ZombieEntry)
        {
            var t=Group(name,parent);t.position=p;t.rotation=Quaternion.Euler(0,yaw,0);var m=t.gameObject.AddComponent<MainStageMarker>();m.description=description;m.kind=kind;
        }
        static void Lighting()
        {
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.012f;RenderSettings.fogColor=new Color(.25f,.29f,.3f);
            RenderSettings.reflectionIntensity=.7f;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.35f,.41f,.44f);RenderSettings.ambientEquatorColor=new Color(.2f,.23f,.23f);RenderSettings.ambientGroundColor=new Color(.1f,.11f,.1f);
            var sun=new GameObject("Cloud-filtered late daylight");sun.transform.SetParent(lights);sun.transform.rotation=Quaternion.Euler(38,-32,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.intensity=.76f;light.color=new Color(.85f,.89f,.91f);light.shadows=LightShadows.Soft;RenderSettings.sun=light;
            var sky=new Material(Shader.Find("Skybox/Procedural"));sky.SetFloat("_Exposure",.82f);sky.SetFloat("_SunSize",.015f);sky.SetFloat("_AtmosphereThickness",1.5f);sky.SetColor("_SkyTint",new Color(.43f,.5f,.53f));sky.SetColor("_GroundColor",new Color(.22f,.25f,.22f));AssetDatabase.CreateAsset(sky,Root+"/Materials/Overcast sky.mat");RenderSettings.skybox=sky;
            var v=new GameObject("Subtle atmosphere");v.transform.SetParent(lights);var volume=v.AddComponent<Volume>();volume.isGlobal=true;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>(); var color=profile.Add<ColorAdjustments>();color.saturation.Override(-16);color.contrast.Override(7);
            var vignette=profile.Add<Vignette>();vignette.intensity.Override(.17f);vignette.smoothness.Override(.45f);
            var tone=profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.ACES);
            AssetDatabase.CreateAsset(profile,Root+"/Materials/Atmosphere.asset");volume.sharedProfile=profile;
        }
        [MenuItem("Tools/MainStage/Validate saved scene")]
        public static void Validate()
        {
            Physics.SyncTransforms();
            var player=UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            if(!player || !player.viewCamera || !player.GetComponent<CharacterController>())throw new Exception("Player configuration missing");
            if(UnityEngine.Object.FindObjectsByType<MainStageMarker>().Count(m=>m.kind==MainStageMarker.Kind.ZombieEntry)<5)throw new Exception("Entry markers missing");
            // Sample every metre along both loops and the tunnel. Check support and full standing clearance.
            var route=new[]{new Vector3(0,0,-7),Vector3.zero,new Vector3(-26,0,0),new Vector3(-26,0,23),new Vector3(26,0,23),new Vector3(26,0,0),Vector3.zero,new Vector3(0,0,23),Vector3.zero,new Vector3(0,0,-13),new Vector3(0,-2.6f,-23),new Vector3(0,-2.6f,-30)};
            int samples=0;
            for(int i=1;i<route.Length;i++)
            {
                int steps=Mathf.CeilToInt(Vector3.Distance(route[i-1],route[i]));
                for(int j=0;j<=steps;j++)
                {
                    Vector3 p=Vector3.Lerp(route[i-1],route[i],j/(float)steps);
                    var hits=Physics.RaycastAll(p+Vector3.up*3,Vector3.down,8).Where(h=>!(h.collider is CharacterController)).OrderBy(h=>h.distance).ToArray();
                    if(hits.Length==0)throw new Exception("Missing floor at "+p);
                    var hit=hits[0];
                    if(Mathf.Abs(hit.point.y-p.y)>.5f)throw new Exception("Route floor elevation mismatch at "+p+": "+hit.collider.name);
                    // Ignore player during clearance test.
                    var overlaps=Physics.OverlapCapsule(hit.point+Vector3.up*.38f,hit.point+Vector3.up*1.48f,.29f);
                    if(overlaps.Any(c=>!(c is CharacterController)))throw new Exception("Route obstruction at "+p+": "+string.Join(",",overlaps.Select(c=>c.name)));
                    samples++;
                }
            }
            Directory.CreateDirectory("Artifacts");File.WriteAllText("Artifacts/Stage01-validation.txt","PASS: player/camera/controller; 5 entry markers; "+samples+" route clearance and ground samples.\n");
            Debug.Log("STAGE01_VALIDATION_PASS: "+samples+" samples");
        }
    }
}
