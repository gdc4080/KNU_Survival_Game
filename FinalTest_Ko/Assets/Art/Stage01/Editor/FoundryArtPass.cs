using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Stage01.Editor
{
    public static class FoundryArtPass
    {
        const string Art = "Assets/Art/Stage01";
        const string ScenePath = "Assets/Scenes/Stage01.unity";
        const string RootName = "Foundry | Blender environment";
        [Serializable] class Inventory { public ModelRecord[] models; }
        [Serializable] class ModelRecord { public string name; public int triangles; public float[] sizeMetres; }

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        static int instances;
        static float facing;
        static Transform assembly, storage, shop, yard, service;
        static Scene scene;

        [MenuItem("Tools/Stage01/Install Blender foundry kit")]
        public static void Install()
        {
            scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Stage01 scene before installing the kit.");
            if (GameObject.Find(RootName)) throw new InvalidOperationException("The Blender kit is already installed.");
            var player = GameObject.Find("Player");
            Vector3 spawn = player.transform.position;
            var markerPositions = UnityEngine.Object.FindObjectsByType<Stage01Marker>(FindObjectsSortMode.None)
                .ToDictionary(marker => marker.name, marker => marker.transform.position);
            var cameras = player.GetComponentsInChildren<Camera>();
            var backup = "Assets/Stage01/Backups/Stage01_BeforeBlenderArt.unity";
            if (!File.Exists(backup) && !AssetDatabase.CopyAsset(ScenePath, backup)) throw new IOException("Scene backup failed.");

            try
            {
                Materials.Clear(); Prefabs.Clear(); instances = 0;
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                CreateMaterials();
                var inventory = JsonUtility.FromJson<Inventory>(File.ReadAllText("ArtSource/Stage01/mesh_inventory.json"));
                foreach (var record in inventory.models) PreparePrefab(record);
                var root = new GameObject(RootName).transform;
                root.SetParent(GameObject.Find("Stage01").transform, false);
                assembly = Group("Assembly hall and high windows", root); storage = Group("Dispatch warehouse", root);
                shop = Group("Market and clerk's room", root); yard = Group("Tank yard and loading courts", root);
                service = Group("Lower service gallery", root);
                ConvertFacades();
                ReplaceEquipment();
                DressLoadingCourts();
                ReplaceGroundMaterial();
                FinishStreet(root);
                Stage01Builder.Validate();
                Stage01ShellRepair.CheckRailings();
                foreach (var marker in UnityEngine.Object.FindObjectsByType<Stage01Marker>(FindObjectsSortMode.None))
                    if (markerPositions[marker.name] != marker.transform.position) throw new Exception("Moved marker: " + marker.name);
                if (spawn != player.transform.position || cameras.Length != 1 || player.GetComponent<Stage01Player>().viewCamera != cameras[0])
                    throw new Exception("Player configuration changed.");
                foreach (var renderer in SceneRenderers().Where(r => r.enabled))
                    if (renderer.sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                        throw new Exception("Missing scene material at " + renderer.name);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Stage01.");
                File.WriteAllText("Artifacts/Stage01-blender-report.txt",
                    "Unity imported " + inventory.models.Length + " FBX assets and checked XYZ dimensions against the Blender mesh inventory.\n" +
                    instances + " Blender prefab instances installed. Source kit triangles: " + inventory.models.Sum(m => m.triangles) +
                    " (one of each model). Shared URP surfaces: " + Materials.Count +
                    ".\nEvery enabled scene renderer has a valid material. Player camera, spawn and marker positions checked.\n");
            }
            catch
            {
                // Unsaved partial scene edits must never leak into the user's map on retry.
                EditorSceneManager.OpenScene(ScenePath);
                throw;
            }
        }

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform; group.SetParent(parent, false); return group;
        }
        static IEnumerable<Renderer> SceneRenderers() => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(true));
        static void CreateMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) throw new Exception("URP Lit is unavailable.");
            foreach (var file in Directory.GetFiles(Art + "/Textures", "*_Color.png"))
            {
                string name = Path.GetFileNameWithoutExtension(file).Replace("_Color", "");
                string path = Art + "/Materials/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                var normal = ImportTexture(name, "Normal", true);
                var mask = ImportTexture(name, "Mask", false);
                m.SetTexture("_BaseMap", ImportTexture(name, "Color", false)); m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", .65f); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", mask); m.SetFloat("_Metallic", 1); m.SetFloat("_Smoothness", 1);
                m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.enableInstancing = true;
                EditorUtility.SetDirty(m); Materials.Add(name, m);
            }
        }
        static Texture2D ImportTexture(string name, string suffix, bool normal)
        {
            string path = Art + "/Textures/" + name + "_" + suffix + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool srgb = suffix == "Color";
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != srgb)
            { importer.textureType = type; importer.sRGBTexture = srgb; importer.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void PreparePrefab(ModelRecord record)
        {
            string path = Art + "/Models/" + record.name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.bakeAxisConversion = true; importer.addCollider = false;
            importer.isReadable = record.name == "GratedStair";
            importer.SaveAndReimport();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var wrapper = new GameObject(record.name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.transform);
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    r.sharedMaterials = r.sharedMaterials.Select(m =>
                    {
                        if (!m || !Materials.TryGetValue(m.name, out var surface)) throw new Exception("Unknown FBX surface: " + record.name + " / " + (m ? m.name : "<missing>"));
                        return surface;
                    }).ToArray();
                    r.gameObject.isStatic = true;
                }
                var expected = new Vector3(record.sizeMetres[0], record.sizeMetres[2], record.sizeMetres[1]);
                if ((bounds.size - expected).magnitude > .045f) throw new Exception(record.name + " axis/scale mismatch " + bounds.size + " expected " + expected);
                if (record.name == "GratedStair")
                {
                    var filter = model.GetComponentInChildren<MeshFilter>();
                    var highest = filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v)).OrderByDescending(v => v.y).First();
                    facing = highest.z < 0 ? 180 : 0;
                }
                if (record.name == "ShutterPortal")
                    PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Prefabs/RollerAssembly.prefab"), wrapper.transform);
                Prefabs.Add(record.name, PrefabUtility.SaveAsPrefabAsset(wrapper, Art + "/Prefabs/" + record.name + ".prefab"));
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }
        static GameObject Put(string name, Transform group, Vector3 position, float yaw = 0)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs[name], group);
            g.transform.position = position; g.transform.rotation = Quaternion.Euler(0, yaw + facing, 0);
            instances++; return g;
        }
        static void BoxProxy(GameObject g, Vector3 center, Vector3 size)
        { var collider = g.AddComponent<BoxCollider>(); collider.center = center; collider.size = size; }

        static void Fill(float x0,float x1,float y0,float y1,Transform group)
        {
            if (x1-x0 < .01f || y1-y0 < .01f) return;
            var g = Put("MasonryLeaf",group,new Vector3((x1+x0)/2,y0,12));
            g.transform.localScale = new Vector3(x1-x0,y1-y0,.50f);
            BoxProxy(g,new Vector3(0,.5f,0),Vector3.one);
        }
        static void ConvertFacades()
        {
            var walls=SceneRenderers().Where(r=>r.name=="Wall beside opening" && Mathf.Abs(r.transform.position.z-12)<.01f && r.transform.localScale.x>4).ToArray();
            if(walls.Length!=6) throw new Exception("Expected six north facade wall sections, found "+walls.Length);
            foreach(var r in walls)
            {
                float cx=r.transform.position.x, width=r.transform.localScale.x, height=r.transform.localScale.y;
                float left=cx-width/2, right=cx+width/2, baseY=height>6?.98f:0;
                var group=cx < -16?storage:cx>16?shop:assembly;
                var centers=height>6?new[]{cx-3.3f,cx+3.3f}:new[]{cx};
                foreach(float x in centers)
                {
                    Fill(left,x-1.96f,0,height,group);
                    Fill(x-1.96f,x+1.96f,0,baseY,group);
                    Fill(x-1.96f,x+1.96f,baseY+4.98f,height,group);
                    var bay=Put("FoundryArch",group,new Vector3(x,baseY,12));
                    BoxProxy(bay,new Vector3(0,.48f,0),new Vector3(3.9f,.96f,.4f));
                    foreach(float side in new[]{-1.76f,1.76f}) BoxProxy(bay,new Vector3(side,1.6f,0),new Vector3(.43f,3.2f,.42f));
                    // Prevent stepping through the retained glazing, while leaving sight and daylight open.
                    BoxProxy(bay,new Vector3(0,2.56f,0),new Vector3(3.1f,3.2f,.06f));
                    left=x+1.96f;
                }
                Fill(left,right,0,height,group);
                r.gameObject.SetActive(false);
            }
            foreach(float x in new[]{-26f,0f,26f})
            {
                var g=x<0?storage:x>0?shop:assembly;
                Put("ShutterPortal",g,new Vector3(x,0,11.69f));
                Put("LoadingCanopy",yard,new Vector3(x,3.35f,12.34f),180);
            }
            foreach(float x in new[]{-14.9f,14.9f})
                foreach(float z in new[]{-6.1f,6.1f}) Put("RivetedColumn",assembly,new Vector3(x,0,z)).transform.localScale=new Vector3(1,1.43f,1);
        }
        static void Swap(string legacy,string model)
        {
            var targets=GameObject.Find("Interior Detail v2").GetComponentsInChildren<Transform>().Where(t=>t.name==legacy).ToArray();
            if(targets.Length==0)throw new Exception("Missing existing prop: "+legacy);
            foreach(var t in targets)
            {
                foreach(var r in t.GetComponentsInChildren<Renderer>())r.enabled=false;
                var g=Put(model,t,t.position);
                g.transform.localRotation=Quaternion.Euler(0,facing,0);
            }
        }
        static void ReplaceEquipment()
        {
            Swap("DieselGenerator","DieselSet");Swap("MaintenanceBench","FittersBench");Swap("ControlConsole","Switchboard");
            Swap("OfficeDesk","ClerkDesk");Swap("Chair","PlywoodChair");Swap("HandCart","SackTruck");Swap("ToppledRack","DispatchRack");
            Swap("OpenLocker","OpenCabinet");Swap("LoadedPallet","FreightPallet");Swap("RubbleCluster","DemolitionPile");
            foreach(var r in SceneRenderers().Where(r=>r.name=="Stair tread" || r.name=="Raised maintenance deck" || r.name.StartsWith("Sofa ")).ToArray()) r.enabled=false;
            Put("GratedStair",assembly,new Vector3(-10,0,2.1f));Put("GratingDeck",assembly,new Vector3(-10,2.5f,8));
            Put("TornSettee",shop,new Vector3(22,0,-6),180);
            foreach(float x in new[]{-12f,12f})
            {
                foreach(var r in SceneRenderers().Where(r=>(r.name=="Oxidised storage silo" || r.name=="Silo band") && Mathf.Abs(r.transform.position.x-x)<.01f).ToArray())r.enabled=false;
                Put("YardSilo",yard,new Vector3(x,0,17));
            }
            // New pump replaces the eastern placeholder and its attached short outlet.
            foreach(var r in SceneRenderers().Where(r=>Mathf.Abs(r.transform.position.x-7)<.05f && r.transform.position.z>=3.9f && r.transform.position.z<=6.1f &&
                new[]{"Machine base","Abandoned pressure vessel","Rusted pipe","Pipe collar"}.Contains(r.name)).ToArray())
                r.gameObject.SetActive(false);
            var pump=Put("CentrifugalPump",assembly,new Vector3(7,0,4));
            BoxProxy(pump,new Vector3(0,.7f,0),new Vector3(2.8f,1.4f,1.25f));
            var receiver=Put("PressureReceiver",yard,new Vector3(-20.7f,0,16.8f));
            BoxProxy(receiver,new Vector3(0,1.95f,0),new Vector3(2.48f,3.9f,2.48f));
            Put("ValveHeader",service,new Vector3(-3.3f,-2.6f,-27),-90);
            Put("ValveHeader",assembly,new Vector3(10.65f,0,4));
            Put("ExtractorFan",shop,new Vector3(30,2.2f,-9.4f),180);
            Put("ExtractorFan",assembly,new Vector3(-7,2.6f,-11.4f),180);
            foreach(float x in new[]{-6f,0f,6f})
            {
                var p=new Vector3(x,6.2f,-4);
                foreach(var r in SceneRenderers().Where(r=>Vector3.Distance(r.transform.position,p)<.3f && (r.name=="Hanging lamp shade" || r.name=="Lamp bulb")).ToArray())r.enabled=false;
                Put("PendantLamp",assembly,p);
            }
        }
        static void DressLoadingCourts()
        {
            foreach(float x in new[]{-26f,26f})
            {
                var broken=Put("SpalledWall",yard,new Vector3(x-5.3f,0,18.7f));
                foreach(var r in SceneRenderers().Where(r=>Mathf.Abs(r.transform.position.z-19)<.02f && Mathf.Abs(r.transform.position.x-(x-5.2f))<2.4f &&
                    (r.name=="Broken loading yard screen" || r.name=="Uneven surviving wall course")).ToArray())r.gameObject.SetActive(false);
                BoxProxy(broken,new Vector3(0,.6f,0),new Vector3(3.7f,1.2f,.44f));
                Put("DemolitionPile",yard,new Vector3(x-5.2f,.035f,18));
                var drum=Put("OilDrum",yard,new Vector3(x+4.5f,0,14),32);
                BoxProxy(drum,new Vector3(0,.45f,0),new Vector3(.6f,.9f,.6f));
            }
        }
        static void ReplaceGroundMaterial()
        {
            foreach(var r in SceneRenderers().Where(r=>r.name.EndsWith("foundation")).ToArray())
            {
                string path=Art+"/Materials/"+r.name+".mat";
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m){ m=new Material(Materials["Slab"]);AssetDatabase.CreateAsset(m,path); }
                m.SetTextureScale("_BaseMap",new Vector2(r.transform.localScale.x/3,r.transform.localScale.z/3));
                r.sharedMaterial=m;EditorUtility.SetDirty(m);
            }
        }

        public static void FinishInstalledStreet()
        {
            scene=SceneManager.GetActiveScene();
            var root=GameObject.Find(RootName);
            if(scene.path!=ScenePath || scene.isDirty || !root || root.transform.Find("Iron Street shells"))
                throw new InvalidOperationException("Expected the saved first Blender pass.");
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Materials.Clear(); Prefabs.Clear(); CreateMaterials();
                var inventory=JsonUtility.FromJson<Inventory>(File.ReadAllText("ArtSource/Stage01/mesh_inventory.json"));
                foreach(var record in inventory.models) PreparePrefab(record);
                FinishStreet(root.transform);
                Stage01Builder.Validate(); Stage01ShellRepair.CheckRailings();
                foreach(var renderer in SceneRenderers().Where(r=>r.enabled))
                    if(renderer.sharedMaterials.Any(m=>!m || !m.shader || m.shader.name.Contains("Error")))
                        throw new Exception("Missing material on "+renderer.name);
                // Nested FBX model instances can be nearer than their authored prefab wrapper.
                int placed=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                    .Count(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                         PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject).StartsWith(Art+"/Prefabs/"));
                AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Street pass failed to save.");
                File.AppendAllText("Artifacts/Stage01-blender-report.txt","Final kit: "+inventory.models.Length+" editable Blender models, FBX imports and prefabs; "+placed+
                    " placed instances. Each XYZ extent verified; one-of-each triangle count "+inventory.models.Sum(m=>m.triangles)+".\n"+
                    "Iron Street facade openings, damaged carriage bodies, discharge connection and overhead riser fitted; scaled masonry UVs corrected.\n");
            }
            catch { EditorSceneManager.OpenScene(ScenePath);throw; }
        }
        static void FinishStreet(Transform root)
        {
            var street=Group("Iron Street shells",root);
            var oldStreet=GameObject.Find("03 Ruined street").transform;
            foreach(var shell in oldStreet.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Brick tenement shell").ToArray())
            {
                float x=shell.transform.position.x;
                if(Mathf.Abs(x)<4)continue; // Retain the north gate and its approach.
                float height=shell.transform.localScale.y;
                foreach(var old in oldStreet.GetComponentsInChildren<MeshRenderer>())
                    if(Mathf.Abs(old.transform.position.x-x)<4.15f && old.transform.position.z>29.4f && old.transform.position.z<31.3f)
                        old.enabled=false;
                var facade=Put("RuinedTenement",street,new Vector3(x,0,29.7f));
                facade.transform.localScale=new Vector3(1,Mathf.Clamp(height/9.32f,.83f,1.35f),1);
            }
            // The old vehicle roots use world-space children and have offset pivots.
            foreach(var old in GameObject.Find("Vehicles").GetComponentsInChildren<Transform>().Where(t=>t.name=="Burnt out sedan").ToArray())
            {
                var chassis=old.Find("Car chassis");
                var p=chassis.position;
                foreach(var renderer in old.GetComponentsInChildren<Renderer>())renderer.enabled=false;
                Put("BurntSaloon",street,new Vector3(p.x,0,p.z),old.eulerAngles.y);
            }
            var header=root.GetComponentsInChildren<Transform>().First(t=>t.name=="ValveHeader" && t.position.x>0);
            var site=header.position; var parent=header.parent;
            UnityEngine.Object.DestroyImmediate(header.gameObject);
            Put("TransferRiser",parent,site);
            foreach(var leaf in root.GetComponentsInChildren<Transform>().Where(t=>t.name=="MasonryLeaf" && t.GetComponent<BoxCollider>()))
            {
                var scale=leaf.localScale;
                string path=Art+"/Materials/BrickBay_"+Mathf.RoundToInt(scale.x*100)+"_"+Mathf.RoundToInt(scale.y*100)+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(Materials["Brick"]);mat.SetTextureScale("_BaseMap",new Vector2(scale.x,scale.y));AssetDatabase.CreateAsset(mat,path);}
                foreach(var renderer in leaf.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=mat;
            }
            foreach(float x in new[]{-26,26})
            {
                var practical=Put("PendantLamp",street,new Vector3(x+2.8f,3.5f,14.8f));
                var bulb=new GameObject("Loading court practical").AddComponent<Light>();
                bulb.transform.SetParent(practical.transform,false);bulb.transform.localPosition=Vector3.down*.16f;
                bulb.type=LightType.Point;bulb.range=6;bulb.intensity=2.6f;bulb.color=new Color(1,.76f,.49f);bulb.shadows=LightShadows.None;
            }
        }
    }
}
