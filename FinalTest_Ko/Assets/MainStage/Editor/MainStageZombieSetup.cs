using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MainStage.Editor
{
    public static class MainStageZombieSetup
    {
        public static void Install()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.isDirty || scene.path != "Assets/Scenes/MainStage.unity") throw new Exception("Open saved MainStage before installing zombie.");
            const string path = "Assets/MainStage/Characters/Zombie.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            var enemies = UnityEngine.Object.FindObjectsByType<MainStageBoxEnemy>();
            foreach (var enemy in enemies)
            {
                if (enemy.GetComponent<MainStageZombieMotion>()) continue;
                var hull = enemy.GetComponent<BoxCollider>();
                Vector3 size = Vector3.Scale(hull.size, enemy.transform.localScale);
                Vector3 center = Vector3.Scale(hull.center, enemy.transform.localScale);
                enemy.transform.localScale = Vector3.one;
                hull.size = size; hull.center = center;
                var renderer = enemy.GetComponent<MeshRenderer>();
                var filter = enemy.GetComponent<MeshFilter>();
                if (renderer) UnityEngine.Object.DestroyImmediate(renderer);
                if (filter) UnityEngine.Object.DestroyImmediate(filter);
                enemy.name = "Enemy | low-poly zombie";
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, enemy.transform);
                model.name = "Zombie visual";
                model.transform.localPosition = new Vector3(0, -.99f, 0);
                var anim = model.GetComponent<Animation>();
                if (!anim) anim = model.AddComponent<Animation>();
                anim.AddClip(clip, clip.name); anim.clip = clip; anim.wrapMode = WrapMode.Loop; anim.playAutomatically = false;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterials = r.sharedMaterials.Select(source =>
                    {
                        string matPath = "Assets/MainStage/Characters/" + source.name + ".mat";
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (!mat)
                        {
                            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                            mat.name = source.name; mat.SetColor("_BaseColor", source.color); mat.SetFloat("_Smoothness", .12f);
                            AssetDatabase.CreateAsset(mat, matPath);
                        }
                        return mat;
                    }).ToArray();
                }
                var motion = enemy.gameObject.AddComponent<MainStageZombieMotion>();
                motion.visual = model.transform; motion.walk = anim;
                EditorUtility.SetDirty(enemy.gameObject);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Artifacts/Stage01-zombie-installed.txt", "Installed Blender zombie and looping walk on " + enemies.Length + " enemy(s). Combat and navigation retained. No Play tests run.");
        }
    }
}
