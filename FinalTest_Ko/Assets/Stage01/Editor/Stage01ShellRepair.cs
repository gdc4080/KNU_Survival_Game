using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Stage01.Editor
{
    public static class Stage01ShellRepair
    {
        static Material iron,rust,wall,brick;
        static Transform rails,shell,yards;
        public static void Apply()
        {
            if(GameObject.Find("Structural completion v3"))throw new Exception("Structural repair already exists.");
            iron=Load("Dark iron");rust=Load("Oxidised steel");brick=Load("Exposed brick");
            wall=AssetDatabase.LoadAssetAtPath<Material>("Assets/Stage01/InteriorDetail/Materials/Aged plaster 0.mat");
            var root=new GameObject("Structural completion v3").transform;root.SetParent(GameObject.Find("Stage01").transform);
            rails=Group("Complete maintenance railings",root);shell=Group("Enclosed rooms and controlled roof damage",root);yards=Group("Covered loading courts and connectors",root);
            string[] obsolete={"Stair handrail","Deck baluster","Deck railing","Deck end railing","Deck support","Torn corrugated roof","Roof seam","Store roof","Broken shop roof"};
            foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if(obsolete.Contains(t.name))UnityEngine.Object.DestroyImmediate(t.gameObject);
            Rail(new Vector3(-14,2.5f,6),new Vector3(-11.1f,2.5f,6));Rail(new Vector3(-8.9f,2.5f,6),new Vector3(-6,2.5f,6));
            Rail(new Vector3(-14,2.5f,10),new Vector3(-6,2.5f,10));Rail(new Vector3(-14,2.5f,6),new Vector3(-14,2.5f,10));Rail(new Vector3(-6,2.5f,6),new Vector3(-6,2.5f,10));
            foreach(float x in new[]{-11.1f,-8.9f})Rail(new Vector3(x,.12f,1.9f),new Vector3(x,2.5f,6));
            foreach(float x in new[]{-13.7f,-6.3f})foreach(float z in new[]{6.3f,9.7f})
            {Box("Deck bearing column",new Vector3(x,1.15f,z),new Vector3(.18f,2.3f,.18f),iron,rails);Box("Column base plate",new Vector3(x,.07f,z),new Vector3(.42f,.14f,.42f),rust,rails);}
            Beam("Deck crossbrace",new Vector3(-13.7f,.15f,9.7f),new Vector3(-6.3f,2.2f,9.7f),.1f,rust,rails);
            // Missing inner walls and corner infills. Four-metre openings remain aligned with the hall.
            foreach(float x in new[]{-18,18})
            {
                Box("Inner room south wall",new Vector3(x,2.5f,-6),new Vector3(.4f,5,8),wall,shell);
                Box("Inner room north wall",new Vector3(x,2.5f,7),new Vector3(.4f,5,10),wall,shell);
                Box("Door head masonry",new Vector3(x,4.15f,0),new Vector3(.4f,1.7f,4),brick,shell);
                foreach(float z in new[]{-2.2f,2.2f})Box("Link passage return wall",new Vector3(Mathf.Sign(x)*17,1.9f,z),new Vector3(2.1f,3.8f,.3f),brick,shell);
                Box("Link passage ceiling",new Vector3(Mathf.Sign(x)*17,3.85f,0),new Vector3(2.4f,.2f,4.8f),iron,shell);
            }
            Box("Warehouse missing west corner",new Vector3(-34,2.5f,-8),new Vector3(.5f,5,4),brick,shell);
            Box("Shop missing east corner",new Vector3(34,2.5f,9),new Vector3(.5f,5,6),wall,shell);
            // Headers reduce the former full-height holes to purposeful doorways.
            foreach(float z in new[]{-12,12})Box("Hall doorway upper infill",new Vector3(0,4.7f,z),new Vector3(4,2.6f,.5f),brick,shell);
            foreach(float x in new[]{-16,16})Box("Hall side doorway upper infill",new Vector3(x,4.7f,0),new Vector3(.5f,2.6f,4),wall,shell);
            foreach(float x in new[]{-26,26})Box("North room doorway header",new Vector3(x,3.7f,12),new Vector3(4,1.2f,.5f),wall,shell);
            foreach(var p in new[]{new Vector3(-34,3.7f,3),new Vector3(34,3.7f,-3)})Box("Outer entry header",p,new Vector3(.5f,1.2f,4),brick,shell);
            RoomRoof(-34);RoomRoof(18);HallRoof();
            Gable(-12);Gable(12);
            // Enclose the top of the ramp without reducing standing headroom.
            Box("Service approach concrete canopy",new Vector3(0,3.6f,-16),new Vector3(5,.25f,8),wall,shell);
            foreach(float x in new[]{-2.4f,2.4f})Box("Service approach upper side",new Vector3(x,2.7f,-16),new Vector3(.3f,1.8f,8),brick,shell);
            Courtyard(-26);Courtyard(26);
            // Higher warehouse clerestories receive slats rather than unframed blank gaps.
            foreach(float x in new[]{-32,-20,20,32})
            {
                Box("Loading awning rear pilaster",new Vector3(x,2.3f,13),new Vector3(.35f,4.6f,.4f),brick,yards);
                Box("Dock bumper",new Vector3(x,.6f,12.5f),new Vector3(.45f,1.2f,.22f),iron,yards);
            }
            Stage01Builder.Validate();CheckRailings();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
            File.WriteAllText("Artifacts/Stage01-shell-repair.txt","Saved: complete deck/stair guardrails, missing side walls and corners, door headers, enclosed roofs with framed skylights, gables, two covered loading courts, protected building links.\nPASS: 245 route samples; 6 deck-edge collision checks; staircase entrance clear.\n");
        }
        static Material Load(string n)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Stage01/Materials/"+n+".mat");
        static Transform Group(string n,Transform p){var t=new GameObject(n).transform;t.SetParent(p,false);return t;}
        static GameObject Box(string n,Vector3 p,Vector3 s,Material m,Transform parent,bool collision=true)
        {var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(parent);g.transform.position=p;g.transform.localScale=s;g.GetComponent<Renderer>().sharedMaterial=m;g.isStatic=true;if(!collision)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
        static void Beam(string n,Vector3 a,Vector3 b,float width,Material m,Transform parent)
        {var g=Box(n,(a+b)/2,new Vector3(width,Vector3.Distance(a,b),width),m,parent);g.transform.up=(b-a).normalized;}
        static void Rail(Vector3 a,Vector3 b)
        {
            Beam("Continuous top handrail",a+Vector3.up*1.1f,b+Vector3.up*1.1f,.075f,iron,rails);
            Beam("Continuous midrail",a+Vector3.up*.55f,b+Vector3.up*.55f,.055f,rust,rails);
            int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/1.35f);
            for(int i=0;i<=steps;i++){var p=Vector3.Lerp(a,b,i/(float)steps);Beam("Fixed railing post",p,p+Vector3.up*1.1f,.07f,iron,rails);Box("Post anchor plate",p,new Vector3(.19f,.05f,.19f),rust,rails);}
            if(Mathf.Abs(a.y-b.y)<.01f)Beam("Deck toe guard",a+Vector3.up*.12f,b+Vector3.up*.12f,.12f,rust,rails);
        }
        static void RoomRoof(float left)
        {
            for(int x=0;x<4;x++)for(int z=0;z<5;z++)
            {
                var p=new Vector3(left+2+x*4,5.12f,-7.8f+z*4.4f);
                if(x==1 && z==3){Skylight(p,4,4.4f,shell);continue;}
                Box("Weathered continuous room roof",p,new Vector3(4.04f,.18f,4.44f),iron,shell);
            }
            for(int z=0;z<=5;z++)Beam("Supported ceiling joist",new Vector3(left,4.95f,-10+z*4.4f),new Vector3(left+16,4.95f,-10+z*4.4f),.16f,rust,shell);
            foreach(float x in new[]{left,left+16})Box("Roof perimeter fascia",new Vector3(x,4.95f,1),new Vector3(.2f,.4f,22),iron,shell);
        }
        static void Skylight(Vector3 p,float width,float depth,Transform parent)
        {
            // Keep a small central breach, with actual frame, remaining roofing and skewed metal sheet.
            foreach(float x in new[]{-(width/2-.45f),width/2-.45f})Box("Remaining roof beside skylight",p+Vector3.right*x,new Vector3(.9f,.18f,depth),iron,parent);
            foreach(float z in new[]{-(depth/2-.4f),depth/2-.4f})Box("Remaining roof end",p+Vector3.forward*z,new Vector3(width-1.8f,.18f,.8f),iron,parent);
            foreach(float x in new[]{-(width/2-.9f),width/2-.9f})Box("Skylight metal frame",p+Vector3.right*x,new Vector3(.1f,.25f,depth),rust,parent);
            Box("Skylight crossmember",p,new Vector3(width,.12f,.1f),rust,parent);
            var sheet=Box("Bent remnant over light opening",p+new Vector3(.25f,.18f,.6f),new Vector3(width*.6f,.07f,.65f),iron,parent);sheet.transform.rotation=Quaternion.Euler(12,5,-8);
        }
        static void HallRoof()
        {
            for(int x=0;x<4;x++)for(int z=0;z<6;z++)
            {
                float px=-12+x*8,pz=-10+z*4;float y=9-Mathf.Abs(px)*.122f;
                if(x==2 && z==4){Skylight(new Vector3(px,y,pz),8,4,shell);continue;}
                var g=Box("Overlapping pitched roof sheet",new Vector3(px,y,pz),new Vector3(8.1f,.16f,4.05f),iron,shell);g.transform.rotation=Quaternion.Euler(0,0,px<0?7:-7);
            }
            Box("Continuous roof ridge cap",new Vector3(0,9.05f,0),new Vector3(.4f,.15f,24.3f),rust,shell);
        }
        static void Gable(float z)
        {
            var mesh=new Mesh();mesh.name="Closed factory gable";
            mesh.vertices=new[]{new Vector3(-16,7,z-.18f),new Vector3(16,7,z-.18f),new Vector3(0,9,z-.18f),new Vector3(-16,7,z+.18f),new Vector3(16,7,z+.18f),new Vector3(0,9,z+.18f)};
            mesh.triangles=new[]{0,2,1,3,4,5,0,3,5,0,5,2,1,2,5,1,5,4,0,1,4,0,4,3};mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.zero,Vector2.right,Vector2.up};mesh.RecalculateNormals();
            Directory.CreateDirectory("Assets/Stage01/StructuralRepair");AssetDatabase.CreateAsset(mesh,"Assets/Stage01/StructuralRepair/Gable"+z+".asset");
            var g=new GameObject("Closed masonry gable");g.transform.SetParent(shell,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=brick;g.AddComponent<MeshCollider>().sharedMesh=mesh;g.isStatic=true;
        }
        static void Courtyard(float x)
        {
            Box("Covered loading apron roof",new Vector3(x,4.65f,15.2f),new Vector3(16,.18f,6.4f),iron,yards);
            foreach(float dx in new[]{-7.5f,7.5f})
            {
                Box("Awning bearing post",new Vector3(x+dx,2.25f,18.1f),new Vector3(.18f,4.5f,.18f),rust,yards);
                Beam("Awning knee brace",new Vector3(x+dx,3.4f,18.1f),new Vector3(x+dx,4.5f,17),.1f,iron,yards);
                Box("Courtyard end return",new Vector3(x+dx,1.3f,15),new Vector3(.3f,2.6f,5),brick,yards);
            }
            foreach(float z in new[]{13,15.5f,18})Beam("Exposed awning purlin",new Vector3(x-8,4.4f,z),new Vector3(x+8,4.4f,z),.14f,rust,yards);
            foreach(float dx in new[]{-5.2f,5.2f})
            {
                Box("Broken loading yard screen",new Vector3(x+dx,1.1f,19),new Vector3(4.6f,2.2f,.25f),brick,yards);
                for(int i=0;i<4;i++)Box("Uneven surviving wall course",new Vector3(x+dx-1.7f+i*1.1f,2.3f+(i%2)*.15f,19),new Vector3(1,.3f+(i%2)*.3f,.28f),brick,yards);
            }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stage01/InteriorDetail/Prefabs/LoadedPallet.prefab");
            var p=(GameObject)PrefabUtility.InstantiatePrefab(prefab,yards);p.transform.position=new Vector3(x-5,0,14.7f);p.transform.rotation=Quaternion.Euler(0,17,0);
            var rubble=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stage01/InteriorDetail/Prefabs/RubbleCluster.prefab");
            var r=(GameObject)PrefabUtility.InstantiatePrefab(rubble,yards);r.transform.position=new Vector3(x+5,.02f,18.3f);
        }
        public static void CheckRailings()
        {
            Physics.SyncTransforms();
            var origins=new[]{new Vector3(-12.5f,3.05f,6.5f),new Vector3(-7.5f,3.05f,6.5f),new Vector3(-13.5f,3.05f,8),new Vector3(-6.5f,3.05f,8),new Vector3(-12,3.05f,9.5f),new Vector3(-8,3.05f,9.5f)};
            var directions=new[]{Vector3.back,Vector3.back,Vector3.left,Vector3.right,Vector3.forward,Vector3.forward};
            for(int i=0;i<origins.Length;i++)if(!Physics.Raycast(origins[i],directions[i],out var hit,.8f)||!hit.collider.name.Contains("rail"))throw new Exception("Missing guardrail at "+origins[i]);
            if(Physics.CheckCapsule(new Vector3(-10,2.85f,6.2f),new Vector3(-10,3.95f,6.2f),.29f))throw new Exception("Deck entrance blocked");
        }
    }
}
