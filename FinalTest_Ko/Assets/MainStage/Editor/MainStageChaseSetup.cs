using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace MainStage.Editor
{
    public static class MainStageChaseSetup
    {
        [MenuItem("MainStage/Bake enemy navigation")]
        public static void Install()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainStage.unity" || scene.isDirty)
                throw new InvalidOperationException("Open saved MainStage before baking navigation.");
            var enemies = UnityEngine.Object.FindObjectsByType<MainStageBoxEnemy>();
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            var sources = new List<NavMeshBuildSource>();
            var ignored = new List<NavMeshBuildMarkup> {
                new NavMeshBuildMarkup { root = player.transform, ignoreFromBuild = true }
            };
            foreach (var enemy in enemies)
                ignored.Add(new NavMeshBuildMarkup { root = enemy.transform, ignoreFromBuild = true });
            NavMeshBuilder.CollectSources(null, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, ignored, sources);
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = .72f;
            settings.agentHeight = 2;
            settings.agentClimb = .3f;
            settings.agentSlope = 45;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .08f;
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources,
                new Bounds(Vector3.zero, new Vector3(200, 80, 200)), Vector3.zero, Quaternion.identity);
            if (!data) throw new Exception("Navigation bake failed.");
            const string path = "Assets/MainStage/MainStageNavigation.asset";
            var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (saved) { EditorUtility.CopySerialized(data, saved); UnityEngine.Object.DestroyImmediate(data); }
            else { AssetDatabase.CreateAsset(data, path); saved = data; }
            var navigation = UnityEngine.Object.FindAnyObjectByType<MainStageNavigation>();
            if (!navigation) navigation = new GameObject("Stage01 Navigation").AddComponent<MainStageNavigation>();
            navigation.data = saved;
            foreach (var enemy in enemies) ConfigureAgent(enemy, settings.agentTypeID);
            EditorUtility.SetDirty(navigation);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene save failed.");
        }

        static void ConfigureAgent(MainStageBoxEnemy enemy, int agentType)
        {
            var agent = enemy.GetComponent<NavMeshAgent>();
            if (!agent) agent = enemy.gameObject.AddComponent<NavMeshAgent>();
            agent.agentTypeID = agentType;
            agent.radius = .72f; agent.height = 2; agent.baseOffset = 1;
            agent.speed = 3; agent.acceleration = 12; agent.angularSpeed = 360;
            agent.stoppingDistance = .9f;
            agent.updateRotation = false;
            agent.autoRepath = true;
        }

        public static IEnumerator Check()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            var enemy = UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();
            var agent = enemy.GetComponent<NavMeshAgent>();
            var cc = player.GetComponent<CharacterController>();
            void Require(bool ok, string message)
            {
                if (ok) return;
                File.WriteAllText("Artifacts/Stage01-chase-check.txt", "FAIL: " + message);
                EditorApplication.isPlaying = false;
                throw new Exception(message);
            }
            void Place(Vector3 pos) { cc.enabled = false; player.transform.position = pos; cc.enabled = true; Physics.SyncTransforms(); }
            yield return null;
            Require(agent.isOnNavMesh, "Enemy is not on navigation mesh.");
            var start = enemy.transform.position;
            yield return new WaitForSeconds(.7f);
            Require(Vector3.Distance(start, enemy.transform.position) > .5f, "Enemy did not chase.");
            // Test destinations on both sides of the hall and behind its northern wall.
            foreach (var target in new[] { new Vector3(-26,.1f,0), new Vector3(26,.1f,0), new Vector3(0,.1f,20) })
            {
                Place(target);
                yield return new WaitForSeconds(.5f);
                Require(!agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathComplete,
                    "No complete route to " + target + ": " + agent.pathStatus);
                Require(Vector3.Distance(agent.destination, target) < 2, "Target did not update.");
                start = enemy.transform.position;
                yield return new WaitForSeconds(1);
                Require(Vector3.Distance(start, enemy.transform.position) > .5f, "Pursuit stalled.");
            }
            // Let the enemy actually arrive at the player, including contact damage.
            Place(new Vector3(0,.1f,-7));
            float deadline = Time.time + 35;
            while (player.Health == 5 && Time.time < deadline) yield return null;
            Require(player.Health == 4, "Enemy did not reach and damage player.");
            yield return new WaitForSeconds(.25f);
            Require(player.Health == 4, "Contact cooldown too short.");
            yield return new WaitForSeconds(.3f);
            Require(player.Health == 3, "Repeated contact damage missing.");
            for (int i=0; i<5; i++) enemy.Hit();
            Require(enemy.gameObject.activeSelf, "Enemy died before sixth hit.");
            enemy.Hit();
            Require(!agent.enabled, "Enemy survived sixth hit.");
            File.WriteAllText("Artifacts/Stage01-chase-check.txt",
                "PASS: chase movement; complete routes to west/east rooms and north alley; target updates; arrival and immediate damage; 0.5 s contact cooldown; sixth-hit death.");
            EditorApplication.isPlaying = false;
        }
    }
}
