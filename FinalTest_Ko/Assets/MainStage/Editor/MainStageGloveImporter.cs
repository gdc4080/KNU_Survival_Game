using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MainStage.Editor
{
    // Bind the sculpted glove directly to the transforms already driven by the reload animation.
    public sealed class MainStageGloveImporter : AssetPostprocessor
    {
        void OnPostprocessModel(GameObject root)
        {
            if (assetPath != "Assets/MainStage/Weapons/PistolHands.fbx" &&
                assetPath != "Assets/MainStage/Weapons/RifleHands.fbx" &&
                assetPath != "Assets/MainStage/Resources/ShotgunHands.fbx") return;

            const string materialPath = "Assets/MainStage/Weapons/Hands Glove.mat";
            context.DependsOnSourceAsset(materialPath);
            foreach (string prefix in new[] { "Right", "Left support" })
            {
                var parts = root.GetComponentsInChildren<MeshFilter>(true);
                var surface = parts.First(p => p.name == "Glove surface " + prefix);
                var bones = parts.Where(p => p.name.StartsWith(prefix + " ", StringComparison.Ordinal)
                        && !p.name.Contains("forearm") && !p.name.Contains("cuff") && !p.name.Contains("pad"))
                    .OrderBy(p => p.name, StringComparer.Ordinal).Select(p => p.transform).ToArray();
                var mesh = surface.sharedMesh;
                var first = mesh.uv;
                var second = mesh.uv2;
                var third = mesh.uv3;
                var weights = new BoneWeight[mesh.vertexCount];
                for (int i = 0; i < weights.Length; i++)
                {
                    weights[i] = new BoneWeight {
                        boneIndex0 = Mathf.FloorToInt(first[i].x), weight0 = first[i].y,
                        boneIndex1 = Mathf.FloorToInt(second[i].x), weight1 = second[i].y,
                        boneIndex2 = Mathf.FloorToInt(third[i].x), weight2 = third[i].y
                    };
                }
                mesh.boneWeights = weights;
                mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * surface.transform.localToWorldMatrix).ToArray();
                var go = surface.gameObject;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                UnityEngine.Object.DestroyImmediate(surface);
                var skin = go.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.rootBone = root.transform;
                skin.updateWhenOffscreen = true;
                skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                skin.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var bone in bones) bone.GetComponent<MeshRenderer>().enabled = false;
                BindSleeve(root.transform, parts.First(p => p && p.name == prefix + " jacket forearm"),
                    parts.First(p => p && p.name == prefix + " cuff").transform);
            }
        }

        void BindSleeve(Transform root, MeshFilter sleeve, Transform cuff)
        {
            const string path = "Assets/MainStage/Weapons/Hands Sleeve.mat";
            context.DependsOnSourceAsset(path);
            var go = sleeve.gameObject;
            var mesh = sleeve.sharedMesh;
            var anchors = new[] { cuff, go.transform };
            mesh.bindposes = anchors.Select(b => b.worldToLocalMatrix * go.transform.localToWorldMatrix).ToArray();
            mesh.boneWeights = mesh.uv.Select(uv => new BoneWeight {
                boneIndex0 = uv.x >= .5f ? 0 : 1, weight0 = Mathf.Max(uv.x, 1-uv.x),
                boneIndex1 = uv.x >= .5f ? 1 : 0, weight1 = Mathf.Min(uv.x, 1-uv.x)
            }).ToArray();
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            UnityEngine.Object.DestroyImmediate(sleeve);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = anchors;
            skin.rootBone = root;
            skin.updateWhenOffscreen = true;
            skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
            skin.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
