using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MainStage.Editor
{
    [InitializeOnLoad]
    public static class MainStageMovingTracerCheck
    {
        const string Pending = "Stage01.MovingTracerCheck";
        const string Report = "Artifacts/Stage01-moving-tracers.txt";

        static MainStageMovingTracerCheck() { EditorApplication.update += StartWhenReady; }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainStage.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        static void StartWhenReady()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying) return;
            var player = UnityEngine.Object.FindAnyObjectByType<MainStagePlayer>();
            if (!player || !player.didStart) return;
            SessionState.SetBool(Pending, false);
            player.StartCoroutine(Check(player));
        }

        static IEnumerator Check(MainStagePlayer player)
        {
            var guns = player.GetComponentsInChildren<MainStageSidearm>(true);
            bool passed = guns.Length == 3;
            var report = new System.Text.StringBuilder();
            player.enabled = false;
            Time.captureFramerate = 120;
            foreach (var gun in guns)
            {
                foreach (var other in guns) other.Equip(other == gun);
                gun.SprintPose = 0;
                // Keep a clear view for the full spread while translating and turning.
                player.transform.SetPositionAndRotation(new Vector3(0, 80, 0), Quaternion.identity);
                gun.aimCamera.transform.localRotation = Quaternion.identity;
                yield return null;
                var lines = gun.weaponPose.GetComponentsInChildren<LineRenderer>(true)
                    .Where(l => l == gun.tracer || l.name == gun.tracer.name + "(Clone)").ToArray();
                var bore = gun.weaponPose.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Bore");
                var count = gun.Rounds;
                Vector3 firingOrigin = gun.muzzle.position;
                Vector3 initialStrafe = player.StrafeTravel;
                Vector3 firingBore = bore.bounds.center;
                gun.TickWeapon(Time.time, true, false);
                var hits = lines.Select(l => l.GetPosition(1)).ToArray();
                float maxGap = 0, maxDrift = 0, maxBoreGap = 0;
                bool visible = true;
                for (int i = 0; i < 4; i++)
                {
                    player.SimulateMovement(Vector2.right, false, false, Time.deltaTime);
                    player.transform.Rotate(0, 1.5f, 0);
                    yield return null;
                    if (gun.automatic && i == 0)
                    {
                        firingOrigin = gun.muzzle.position;
                        firingBore = bore.bounds.center;
                        initialStrafe = player.StrafeTravel;
                    }
                    for (int j = 0; j < lines.Length; j++)
                    {
                        // A world-locked rifle trace expires early if turning would detach it.
                        if (gun.automatic && i > 0 && !lines[j].enabled) continue;
                        visible &= lines[j].enabled;
                        maxGap = Mathf.Max(maxGap, Vector3.Distance(lines[j].GetPosition(0), gun.automatic ? firingOrigin + (player.StrafeTravel - initialStrafe) : gun.muzzle.position));
                        maxBoreGap = Mathf.Max(maxBoreGap, Vector3.Distance(lines[j].GetPosition(0), gun.automatic ? firingBore + (player.StrafeTravel - initialStrafe) : bore.bounds.center));
                        maxDrift = Mathf.Max(maxDrift, Vector3.Distance(lines[j].GetPosition(1), hits[j]));
                    }
                }
                bool ok = visible && gun.Rounds == count - 1 && lines.Length == gun.pellets &&
                    maxGap < .0001f && maxBoreGap < .005f && maxDrift < .0001f;
                passed &= ok;
                report.AppendLine($"{gun.weaponPose.name}: {ok}, traces={lines.Length}, muzzle={maxGap:F6}, bore={maxBoreGap:F6}, target drift={maxDrift:F6}");
            }
            Time.captureFramerate = 0;
            System.IO.File.WriteAllText(Report, (passed ? "PASS" : "FAIL") + "\n" + report);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }
    }
}
