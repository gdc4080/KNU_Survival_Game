using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MainStage
{
    public sealed class MainStageRounds : MonoBehaviour
    {
        internal const int RoundCount = 5;
        const int PreparationSeconds = 60;
        internal static int RemainingSeconds(float deadline) =>
            Mathf.Clamp(Mathf.CeilToInt(deadline - Time.time), 0, PreparationSeconds);
        MainStageShelter shelter;

        internal static int RunnerQuota(int round, int index, int doors)
        {
            if (round < 3 || round == 5) return 0;
            return 5 / doors + ((index + round - 3) % doors < 5 % doors ? 1 : 0);
        }
        const int LaterRoundEnemiesPerDoor = 6;

        MainStagePlayer player;
        MainStageWindowWave[] doors;
        MainStageRollerDoor[] shutters;
        readonly List<MainStageBoxEnemy> enemies = new();
        Camera finaleCamera;
        int currentRound;
        MainStageTurretInventory inventory;
        MainStageTurretInventory.Checkpoint startingSupplies;
        static (int round, MainStageTurretInventory.Checkpoint supplies)? retry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRetry() => retry = null;

        internal void QueueRestart(bool current)
        {
            retry = null;
            if (current && currentRound > 0) retry = (currentRound, startingSupplies);
        }

        void BeginRound(int round)
        {
            shelter.SetRound(player, round, MainStageShelter.Maximum);
            currentRound = round;
            startingSupplies = inventory.CaptureCheckpoint();
        }

        IEnumerator Start()
        {
            player = FindAnyObjectByType<MainStagePlayer>();
            doors = FindObjectsByType<MainStageWindowWave>();
            shutters = FindObjectsByType<MainStageRollerDoor>(FindObjectsInactive.Include);
            inventory = player.GetComponent<MainStageTurretInventory>();
            shelter = FindAnyObjectByType<MainStageShelter>(FindObjectsInactive.Include);
            inventory.Shelter = shelter;
            shelter.SetRound(player, 1, MainStageShelter.Maximum);
            var saved = retry;
            retry = null;
            int first = 1;
            if (saved.HasValue)
            {
                first = saved.Value.round;
                shelter.SetRound(player, first, saved.Value.supplies.shelterHealth);
                inventory.RestoreCheckpoint(saved.Value.supplies);
                if (first > 3)
                    foreach (var shutter in shutters) shutter.SetRoundOpening(1f);
            }
            while (MainStageMenu.BlocksGameplay) yield return null;
            StartCoroutine(Run(first));
        }

        void Complete()
        {
            currentRound = 0;
            foreach (var door in doors) door.CompleteRounds();
            player.GetComponent<MainStageMenu>().ShowVictory();
        }

        IEnumerator VictoryShot(MainStageBoxEnemy enemy)
        {
            var view = player.viewCamera;
            var spine = enemy.transform.Find("Spine physics");
            var hips = enemy.transform.Find("Hips physics");
            var shot = new GameObject("Last crawler fall").AddComponent<Camera>();
            shot.CopyFrom(view);
            shot.nearClipPlane = .045f;
            float speed = Time.timeScale;
            float step = Time.fixedDeltaTime;
            Vector3 toward = Vector3.ProjectOnPlane(view.transform.position - enemy.transform.position, Vector3.up);
            if (toward.sqrMagnitude < .01f) toward = -enemy.transform.forward;
            toward.Normalize();
            player.InCutscene = true;
            view.gameObject.SetActive(false);
            shot.gameObject.AddComponent<AudioListener>();
            try
            {
                Time.timeScale = speed * .35f;
                Time.fixedDeltaTime = step * .35f;
                float elapsed = 0;
                while (elapsed < 3f || MainStageMenu.BlocksGameplay)
                {
                    if (!enemy || !player || player.Health <= 0) yield break;
                    float t = Mathf.SmoothStep(0, 1, elapsed / 3f);
                    Vector3 focus = spine && hips ? Vector3.Lerp(spine.position, hips.position, .35f) : enemy.transform.position;
                    Vector3 offset = Quaternion.AngleAxis(12 + 20*t, Vector3.up) * toward * (3.8f - .65f*t)
                        + Vector3.up * 1.35f;
                    float distance = offset.magnitude;
                    foreach (var hit in Physics.SphereCastAll(focus,.13f,offset.normalized,distance,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {
                        if (hit.transform.IsChildOf(enemy.transform) || hit.transform.IsChildOf(player.transform)) continue;
                        distance = Mathf.Min(distance, Mathf.Max(.1f,hit.distance-.05f));
                    }
                    shot.transform.position = focus + offset.normalized * distance;
                    shot.transform.LookAt(focus);
                    shot.fieldOfView = Mathf.Clamp(2*Mathf.Atan2(1.44f,distance)*Mathf.Rad2Deg,42,85);
                    yield return null;
                    if (!MainStageMenu.BlocksGameplay) elapsed += Time.unscaledDeltaTime;
                }
            }
            finally
            {
                Time.timeScale = speed;
                Time.fixedDeltaTime = step;
                if (shot) { shot.gameObject.SetActive(false); Destroy(shot.gameObject); }
                if (view) view.gameObject.SetActive(true);
                if (player) player.InCutscene = false;
            }
        }

        IEnumerator Run(int first)
        {
            var waves = new List<Coroutine>();
            for (int round = first; round <= RoundCount; round++)
            {
                BeginRound(round);
                if (round == 3)
                {
                    yield return shelter.Introduce();
                }
                var active = System.Array.FindAll(doors, door => door.firstRound <= round);
                if (round == 5)
                {
                    int a = Random.Range(0, active.Length);
                    int b = (a + Random.Range(1, active.Length)) % active.Length;
                    active = new[] { active[a], active[b] };
                }
                float start = Time.time;
                float deadline = start + PreparationSeconds;
                inventory.BeginPreparation(round, deadline);
                foreach (var door in doors) door.BeginPreparation(round, deadline);
                if (round == 5)
                    foreach (var door in doors) door.SetSignal(System.Array.IndexOf(active, door) >= 0);
                MainStageRouteHint.Show(active, player, round, deadline);
                while (inventory.Preparing)
                {
                    if (!player || player.Health <= 0)
                    {
                        foreach (var door in doors) door.EndPreparation();
                        yield break;
                    }
                    if (round == 3)
                        foreach (var shutter in shutters)
                            shutter.SetRoundOpening((Time.time - start) / .85f);
                    foreach (var door in round == 5 ? active : doors) door.PrepareFrame(player);
                    yield return null;
                }
                if (round == 3)
                    foreach (var shutter in shutters) shutter.SetRoundOpening(1);
                foreach (var door in doors) door.EndPreparation();

                inventory.EndPreparation();
                foreach (var hint in FindObjectsByType<MainStageRouteHint>())
                {
                    hint.gameObject.SetActive(false);
                    Destroy(hint.gameObject);
                }
                enemies.Clear();
                waves.Clear();
                if (round == 5)
                {
                    MainStageBoxEnemy last = null;
                    yield return MainStageCrawlerFinale.Play(active, player, enemies, shelter,
                        camera => finaleCamera = camera, enemy => last = enemy);
                    if (!player || player.Health <= 0 || (shelter && shelter.Health <= 0)) yield break;
                    MainStageTurret.RestoreAllTurrets();
                    if (last) yield return VictoryShot(last);
                    break;
                }
                for (int i = 0; i < active.Length; i++)
                {
                    int runners = RunnerQuota(round, i, active.Length);
                    int normal = round == 1 ? 8 : LaterRoundEnemiesPerDoor;
                    waves.Add(StartCoroutine(active[i].SpawnWave(normal + runners, enemies, runners, round == 4, round >= 3 ? shelter : null)));
                }
                foreach (var wave in waves) yield return wave;
                while (enemies.Exists(enemy => enemy && enemy.GetComponent<BoxCollider>().enabled))
                    yield return null;
                if (!player || player.Health <= 0 || (shelter && shelter.Health <= 0)) yield break;
                MainStageTurret.RestoreAllTurrets();
            }
            if (player && player.Health > 0) Complete();
        }
    }
}
