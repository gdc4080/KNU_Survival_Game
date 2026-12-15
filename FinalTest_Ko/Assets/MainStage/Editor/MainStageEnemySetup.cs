using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MainStage.Editor
{
    public static class MainStageEnemySetup
    {
        public static void Install()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainStage.unity" || scene.isDirty)
                throw new InvalidOperationException("Open the saved MainStage scene first.");
            var existing=UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();
            if (existing)
            {
                foreach(var collider in existing.GetComponents<BoxCollider>())
                    if(collider.isTrigger)UnityEngine.Object.DestroyImmediate(collider);
                if(existing.TryGetComponent<Rigidbody>(out var body))UnityEngine.Object.DestroyImmediate(body);
                EditorSceneManager.SaveScene(scene);
                return;
            }
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Enemy | contact cube";
            cube.transform.SetParent(player.transform.parent);
            var location = player.transform.position + player.transform.forward * 5 + player.transform.right * 1.4f;
            cube.transform.position = new Vector3(location.x, 1, location.z);
            cube.transform.localScale = new Vector3(1.35f, 2, 1.35f);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/MainStage/Materials/Ochre.mat");
            cube.GetComponent<Renderer>().sharedMaterial = material;
            cube.AddComponent<MainStageBoxEnemy>();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Enemy scene save failed.");
        }

        public static IEnumerator Check()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            var cube = UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();
            var cc = player.GetComponent<CharacterController>();
            var front = new Vector3(cube.transform.position.x, .05f, cube.transform.position.z - 2);
            void Place(Vector3 position)
            {
                cc.enabled=false;player.transform.position=position;cc.enabled=true;Physics.SyncTransforms();
            }
            void Require(bool ok,string message)
            {
                if(ok)return;
                File.WriteAllText("Artifacts/Stage01-enemy-check.txt","FAIL: "+message);
                EditorApplication.isPlaying=false;
                throw new Exception(message);
            }
            Require(player.Health==5,"initial HP");
            Place(front);
            cc.Move(Vector3.forward*1.8f);
            yield return new WaitForSeconds(.12f);
            Require(player.Health==4,$"immediate contact hp={player.Health} pos={player.transform.position} enemy={cube.transform.position}");
            yield return new WaitForSeconds(.25f);
            Require(player.Health==4,"contact cooldown");
            yield return new WaitForSeconds(.24f);
            Require(player.Health==3,"sustained contact");
            Place(front);
            yield return new WaitForSeconds(.6f);
            Require(player.Health==3,"damage after separation");
            player.transform.rotation=Quaternion.identity;
            var weapons=player.GetComponentsInChildren<MainStageSidearm>();
            for(int i=0;i<5;i++)
            {
                var gun=weapons[i%weapons.Length];
                gun.Equip(true);
                gun.TickWeapon(Time.time+1+i,true,false);
                Require(gun.LastHit && gun.LastHit.gameObject==cube.gameObject,"ray missed");
                Require(cube.gameObject.activeSelf==(i<4),"five-hit lifetime");
            }
            File.WriteAllText("Artifacts/Stage01-enemy-check.txt","PASS: HP 5 -> 4 on contact, 0.5 s cooldown, HP 3 on sustained contact, no damage after separation; cube survived four mixed weapon hits and died on fifth.");
            EditorApplication.isPlaying=false;
        }
    }
}
