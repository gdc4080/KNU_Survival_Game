using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace MainStage.Editor
{
    public static class MainStageInteriorPolish
    {
        const string Folder="Assets/MainStage/InteriorDetail";
        public static void Apply()
        {
            var root=GameObject.Find("Interior Detail v2").transform;
            if(root.Find("Localized damage and regrowth"))throw new System.Exception("Polish already applied");
            var hall=root.GetChild(0);
            hall.Find("DieselGenerator").localPosition=new Vector3(8.8f,0,9.8f);
            hall.Find("ControlConsole").localPosition=new Vector3(13,0,4.6f);
            hall.Find("LoadedPallet").localPosition=new Vector3(5.4f,0,9.5f);
            foreach(var text in root.GetComponentsInChildren<TextMesh>())text.characterSize=.22f/text.text.Split('\n').Max(s=>s.Length);
            // Replace only plaster surfaces in this scene. Backup materials and textures remain intact.
            var texture=new Texture2D(512,512,TextureFormat.RGB24,true);var pixels=new Color[512*512];
            for(int y=0;y<512;y++)for(int x=0;x<512;x++)
            {
                float broad=Mathf.PerlinNoise(x*.013f,y*.013f),grain=Mathf.PerlinNoise(x*.4f,y*.4f);
                float v=.64f+broad*.24f+grain*.12f;
                float drip=Mathf.PerlinNoise(x*.12f,7.4f)*Mathf.PerlinNoise(x*.018f,y*.004f);
                if(drip>.44f)v*=.72f;
                pixels[y*512+x]=new Color(v,v*.99f,v*.95f);
            }
            texture.SetPixels(pixels);texture.Apply();string path=Folder+"/Materials/AgedPlaster.png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path);
            var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Weathered plaster.mat");
            var mats=new Material[3];
            for(int i=0;i<3;i++){mats[i]=new Material(original);mats[i].name="Aged plaster "+i;mats[i].SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));mats[i].SetTextureScale("_BaseMap",new Vector2(i==0?3:i==1?1:5,i==0?2:i==1?2:5));AssetDatabase.CreateAsset(mats[i],Folder+"/Materials/Aged plaster "+i+".mat");}
            foreach(var r in GameObject.Find("Stage01").GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.sharedMaterial || !r.sharedMaterial.name.StartsWith("Weathered plaster"))continue;
                var s=r.transform.lossyScale;r.sharedMaterial=mats[s.y<.6f?2:(Mathf.Max(s.x,s.z)>5?0:1)];
            }
            var parent=new GameObject("Localized damage and regrowth").transform;parent.SetParent(root,false);
            var dark=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Interior shadow.mat");
            var moss=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Dusty sage vegetation.mat");
            // Branching cracks only at the damaged corner and the office wall.
            for(int n=0;n<2;n++)
            {
                Vector3 origin=n==0?new Vector3(15.68f,3.7f,7):new Vector3(28,3.3f,-9.64f);
                Vector3 horizontal=n==0?Vector3.forward:Vector3.right;
                Vector3 last=origin;
                for(int i=0;i<7;i++)
                {
                    Vector3 next=origin+Vector3.down*(i*.27f)+horizontal*(Mathf.Sin(i*2.1f)*.18f+i*.08f);
                    Line(parent,last,next,.012f,dark);if(i%2==1)Line(parent,next,next+horizontal*.35f+Vector3.down*.17f,.008f,dark);last=next;
                }
            }
            for(int n=0;n<3;n++)
            {
                var origin=new Vector3(19+n*.5f,.08f,-9.45f);
                for(int i=0;i<6;i++)
                {
                    var a=origin+new Vector3(Mathf.Sin(i)*.1f,i*.24f,0);var b=a+new Vector3(Mathf.Sin(i+1)*.1f,.25f,0);Line(parent,a,b,.018f,moss);
                    var leaf=GameObject.CreatePrimitive(PrimitiveType.Sphere);leaf.name="Regrowth through window cracks";leaf.transform.SetParent(parent);leaf.transform.position=a+new Vector3((i%2==0?1:-1)*.12f,.08f,.04f);leaf.transform.localScale=new Vector3(.22f,.06f,.13f);leaf.transform.rotation=Quaternion.Euler(40,0,i*28);leaf.GetComponent<Renderer>().sharedMaterial=moss;Object.DestroyImmediate(leaf.GetComponent<Collider>());leaf.isStatic=true;
                }
            }
            // Loose tiles clustered below the broken window, with no movement colliders.
            for(int i=0;i<8;i++)
            {
                var tile=GameObject.CreatePrimitive(PrimitiveType.Cube);tile.name="Lifted tile fragment";tile.transform.SetParent(parent);tile.transform.position=new Vector3(20+i*.25f,.07f,-8.8f+Mathf.Sin(i)*.3f);tile.transform.localScale=new Vector3(.22f,.025f,.28f);tile.transform.rotation=Quaternion.Euler(i*3,31*i,8);tile.GetComponent<Renderer>().sharedMaterial=mats[1];Object.DestroyImmediate(tile.GetComponent<Collider>());tile.isStatic=true;
            }
            MainStageBuilder.Validate();AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            File.AppendAllText("Artifacts/Stage01-interior-report.txt","Polish: equipment spacing, fitted notices, plaster without repeated sine cracks, localized branching cracks, window regrowth, broken tile clusters.\nFinal added renderers: "+root.GetComponentsInChildren<Renderer>().Length+"; colliders: "+root.GetComponentsInChildren<Collider>().Length+"; lights: "+root.GetComponentsInChildren<Light>().Length+".\n");
        }
        static void Line(Transform parent,Vector3 a,Vector3 b,float width,Material mat)
        {
            if(Vector3.Distance(a,b)<.001f)return;
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name="Localized crack or stem";g.transform.SetParent(parent);g.transform.position=(a+b)/2;g.transform.localScale=new Vector3(width,Vector3.Distance(a,b),width);g.transform.up=(b-a).normalized;g.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(g.GetComponent<Collider>());g.isStatic=true;
        }
    }
}
