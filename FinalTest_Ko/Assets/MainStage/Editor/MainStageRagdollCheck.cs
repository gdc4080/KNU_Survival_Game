using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MainStage.Editor
{
    [InitializeOnLoad]
    public static class MainStageRagdollCheck
    {
        const string Key = "Stage01.RagdollCheck";
        static MainStageRagdollCheck() { EditorApplication.update += Begin; }
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainStage.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }
        static void Begin()
        {
            const string request = "Artifacts/RagdollPlay.request";
            if (System.IO.File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
            {
                System.IO.File.Delete(request);
                SessionState.SetBool(Key, true);
                EditorApplication.isPlaying = true;
                return;
            }
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            var enemy = Object.FindAnyObjectByType<MainStageBoxEnemy>();
            if (!enemy) return;
            SessionState.SetBool(Key, false);
            enemy.StartCoroutine(Check(enemy));
        }
        static IEnumerator Check(MainStageBoxEnemy enemy)
        {
            yield return null;
            var player = Object.FindAnyObjectByType<MainStagePlayer>();
            player.StartCoroutine(Observe(enemy));
        }
        static IEnumerator Observe(MainStageBoxEnemy enemy)
        {
            for (int i=0;i<6;i++) enemy.Hit();
            var bodies = enemy.GetComponentsInChildren<Rigidbody>();
            var head = System.Array.Find(bodies,b => b.name == "Head physics");
            float start = head ? head.position.y : 0;
            var skin = enemy.GetComponentInChildren<SkinnedMeshRenderer>();
            float began = Time.time, fadeStart = -1, minAlpha = 1, maxDrop = 0;
            bool middle = false, monotonic = true, background = Application.runInBackground;
            Application.runInBackground = true;
            while (enemy && Time.time - began < 11f)
            {
                if (head) maxDrop = Mathf.Max(maxDrop, start - head.position.y);
                var materials = skin.sharedMaterials;
                float alpha = materials[0].GetColor("_BaseColor").a;
                foreach (var mat in materials)
                    monotonic &= Mathf.Abs(mat.GetColor("_BaseColor").a - alpha) < .002f;
                if (materials[0].renderQueue >= 3000 && fadeStart < 0) fadeStart = Time.time - began;
                middle |= alpha > .2f && alpha < .8f;
                monotonic &= alpha <= minAlpha + .001f;
                minAlpha = Mathf.Min(alpha, minAlpha);
                yield return null;
            }
            float end = Time.time - began;
            bool removed = !enemy && !skin && System.Array.TrueForAll(bodies, body => !body);
            bool pass = removed && bodies.Length == 11 && maxDrop > .65f && fadeStart >= 5f &&
                middle && monotonic && minAlpha < .1f && Mathf.Abs(end - fadeStart - 1.5f) < .4f;
            Application.runInBackground = background;
            System.IO.File.WriteAllText("Artifacts/RagdollPlay.result",
                $"pass={pass} fadeStart={fadeStart:F2} end={end:F2} minAlpha={minAlpha:F3} middle={middle} monotonic={monotonic} removed={removed} drop={maxDrop:F2}");
            if (Application.isBatchMode) EditorApplication.Exit(pass ? 0 : 1); else EditorApplication.isPlaying = false;
        }
    }
}

