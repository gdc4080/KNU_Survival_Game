using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MainStage.Editor
{
    [InitializeOnLoad]
    static class MainStageAttackCheck
    {
        const string Key = "Stage01.AttackCheck";
        static MainStageAttackCheck() { EditorApplication.update += StartRequested; }

        static void StartRequested()
        {
            const string request = "Artifacts/AttackPlay.request";
            if (File.Exists(request) && (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode) && !EditorApplication.isCompiling)
            {
                File.Delete(request);
                SessionState.SetBool(Key, true);
                if (EditorApplication.isPlaying) { SessionState.SetBool(Key,false); EditorApplication.isPlaying=false; File.WriteAllText(request,"restart"); } else EditorApplication.isPlaying = true;
                return;
            }
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            var enemy = Object.FindAnyObjectByType<MainStageBoxEnemy>();
            if (!enemy) return;
            SessionState.SetBool(Key, false);
            enemy.StartCoroutine(Measure(enemy));
        }

        static IEnumerator Measure(MainStageBoxEnemy enemy)
        {
            yield return null;
            var player = Object.FindAnyObjectByType<MainStagePlayer>();
            var visual = enemy.GetComponent<MainStageZombieMotion>().visual;
            var arm = visual.GetComponentsInChildren<Transform>().First(t => t.name == "RForearm");
            // Track a point on the forearm at the modeled fingertip offset (metres).
            Vector3 finger = arm.InverseTransformPoint(arm.position + visual.forward * .24f - Vector3.up * .29f);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            Vector3 position = enemy.transform.position + visual.forward * 1.4f;
            position.y = player.transform.position.y;
            player.transform.position = position;
            controller.enabled = true;
            Physics.SyncTransforms();
            int previousCaptureRate = Time.captureFramerate;
            Time.captureFramerate = 90;
            float began = Time.time, hitAt = -1, peak = 0, travel = 0;
            int hp = player.Health;
            Vector3 last = arm.TransformPoint(finger);
            while (Time.time - began < .9f)
            {
                yield return new WaitForEndOfFrame();
                Vector3 hand = arm.TransformPoint(finger);
                float distance = Vector3.Distance(last, hand);
                if (Time.deltaTime > .0001f) peak = Mathf.Max(peak, distance / Time.deltaTime);
                if (Time.time - began >= .29f && Time.time - began <= .46f) travel += distance;
                last = hand;
                if (hitAt < 0 && player.Health < hp) hitAt = Time.time - began;
            }
            Time.captureFramerate = previousCaptureRate;
            bool pass = hp - player.Health == 1 && hitAt > .35f && hitAt < .55f && peak > 3 && travel > .4f && travel < 3f;
            File.WriteAllText("Artifacts/AttackPlay.result", $"pass={pass} hit={hitAt:F3} hpLoss={hp-player.Health} peak={peak:F2} sweepTravel={travel:F2}");
            EditorApplication.isPlaying = false;
        }
    }
}
