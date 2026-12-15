using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace MainStage.Editor
{
    public static class MainStageFinish
    {
        public static void Apply(bool saveScene = true)
        {
            var root=GameObject.Find("Stage01").transform;
            // Asset materials (not runtime property blocks) retain the tiling in the saved scene.
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if(renderer.GetComponent<TextMesh>() || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("_BaseMap")) continue;
                if(!renderer.sharedMaterial.GetTexture("_BaseMap")) continue;
                Vector3 s=renderer.transform.localScale;
                float u=s.y<.7f ? s.x/2 : Mathf.Max(s.x,s.z)/2;
                float v=s.y<.7f ? s.z/2 : s.y/2;
                u=Mathf.Max(.5f,Mathf.Round(u*2)/2); v=Mathf.Max(.5f,Mathf.Round(v*2)/2);
                var source=renderer.sharedMaterial;
                string path="Assets/MainStage/Materials/"+source.name+"_UV_"+u.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"_"+v.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(source);mat.SetTextureScale("_BaseMap",new Vector2(u,v));AssetDatabase.CreateAsset(mat,path);}
                renderer.sharedMaterial=mat;
            }
            Material font=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/World lettering.mat");
            foreach(var text in root.GetComponentsInChildren<TextMesh>())
            {
                if(!font) {font=new Material(Shader.Find("Stage01/WorldSign"));font.mainTexture=text.font.material.mainTexture;AssetDatabase.CreateAsset(font,"Assets/MainStage/Materials/World lettering.mat");}
                text.GetComponent<MeshRenderer>().sharedMaterial=font;
                // Text faces the interior side of the board, with depth testing enabled.
                text.transform.localPosition=new Vector3(0,0,.055f);
            }
            var parent=new GameObject("Crumbling wall details").transform;parent.SetParent(root.Find("Environment/Buildings"));
            var plaster=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Weathered plaster.mat");
            var brick=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Exposed brick.mat");
            var metal=AssetDatabase.LoadAssetAtPath<Material>("Assets/MainStage/Materials/Oxidised steel.mat");
            Random.InitState(430);
            foreach(float x in new[]{-15.7f,15.7f})
                for(int z=-9;z<=9;z+=3)
                {
                    if(Mathf.Abs(z)<3)continue;
                    Make("Exposed masonry beneath plaster",new Vector3(x,1.25f,z),new Vector3(.06f,Random.Range(1.1f,2.4f),2.3f),brick,parent);
                    for(int i=0;i<4;i++)
                    {
                        var g=Make("Broken plaster edge",new Vector3(x+(x<0?.04f:-.04f),Random.Range(1.9f,2.7f),z-1+i*.6f),new Vector3(.06f,Random.Range(.15f,.7f),.65f),plaster,parent);
                        g.transform.Rotate(Random.Range(-15,15),0,0);
                    }
                }
            // Broken masonry teeth, hanging rebar and fallen beams break the clean factory silhouette.
            for(int i=0;i<18;i++)
            {
                float x=Random.Range(-15f,15f); if(Mathf.Abs(x)<3)continue;
                Make("Missing upper wall courses",new Vector3(x,7.3f,12),new Vector3(Random.Range(.4f,1.4f),Random.Range(.3f,1.2f),.55f),brick,parent);
                var rebar=Make("Exposed bent reinforcement",new Vector3(x,7.9f,12),new Vector3(.035f,1.4f,.035f),metal,parent);rebar.transform.Rotate(15,0,Random.Range(-30,30));
            }
            // Partial collapsed divider in the north-east utility yard, clear of the navigation loop.
            for(int i=0;i<7;i++)
            {
                float height=Random.Range(.4f,2.4f);
                Make("Collapsed brick wall",new Vector3(20+i*.5f,height/2,18),new Vector3(.45f,height,.5f),brick,parent);
            }
            AssetDatabase.SaveAssets();if(saveScene)EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
        static GameObject Make(string name,Vector3 position,Vector3 size,Material mat,Transform parent)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent);g.transform.position=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;g.isStatic=true;return g;
        }
    }
}
