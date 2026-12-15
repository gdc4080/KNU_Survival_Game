using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MainStage
{
    public sealed class MainStageRounds : MonoBehaviour
    {
        internal const int RoundCount = 5;
        const int PreparationSeconds = 60;
        internal static int RemainingSeconds(float deadline) =>
            Mathf.Clamp(Mathf.CeilToInt(deadline - Time.time), 0, PreparationSeconds);
        const int Finale = RoundCount + 1;

        internal static int RunnerQuota(int round, int index, int doors)
        {
            if (round < 3) return 0;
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
            currentRound = round;
            startingSupplies = inventory.CaptureCheckpoint();
        }

        IEnumerator Start()
        {
            player = FindAnyObjectByType<MainStagePlayer>();
            doors = FindObjectsByType<MainStageWindowWave>();
            shutters = FindObjectsByType<MainStageRollerDoor>(FindObjectsInactive.Include);
            inventory = player.GetComponent<MainStageTurretInventory>();
            var saved = retry;
            retry = null;
            int first = 1;
            if (saved.HasValue)
            {
                first = saved.Value.round;
                inventory.RestoreCheckpoint(saved.Value.supplies);
                if (first > 3)
                    foreach (var shutter in shutters) shutter.SetRoundOpening(1f);
            }
            while (MainStageMenu.BlocksGameplay) yield return null;
            StartCoroutine(Run(first, false));
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (MainStageMenu.BlocksGameplay || keys == null || !player || player.Health <= 0) return;
            int jump = keys.digit8Key.wasPressedThisFrame || keys.numpad8Key.wasPressedThisFrame ? 1 :
                keys.digit9Key.wasPressedThisFrame || keys.numpad9Key.wasPressedThisFrame ? 2 :
                keys.digit0Key.wasPressedThisFrame || keys.numpad0Key.wasPressedThisFrame ? 3 :
                keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame ? Finale : 0;
            bool clear = keys.pKey.wasPressedThisFrame && currentRound != 0;
            if (jump == 0 && !clear) return;
            inventory.UnlockAllWeaponsForRoundSkip();

            inventory.EndPreparation();
            StopAllCoroutines();
            foreach (var door in doors) door.ResetForRoundJump();
            foreach (var hint in FindObjectsByType<MainStageRouteHint>()) Destroy(hint.gameObject);
            if (finaleCamera) { finaleCamera.gameObject.SetActive(false); Destroy(finaleCamera.gameObject); }
            player.viewCamera.gameObject.SetActive(true);
            player.InCutscene = false;
            foreach (var enemy in enemies)
                if (enemy) enemy.ApplyDamage(int.MaxValue, Vector3.zero);
            enemies.Clear();
            int next = jump != 0 ? jump : currentRound + 1;
            foreach (var shutter in shutters) shutter.SetRoundOpening(next >= 3 ? 1f : 0f);
            if (next <= Finale) StartCoroutine(Run(next, jump != 0));
            else Complete();
        }

        void Complete()
        {
            currentRound = 0;
            foreach (var door in doors) door.CompleteRounds();
            player.GetComponent<MainStageMenu>().ShowVictory();
        }

        IEnumerator Run(int first, bool skipPreparation)
        {
            var waves = new List<Coroutine>();
            for (int round = first; round <= RoundCount; round++)
            {
                BeginRound(round);
                float start = Time.time;
                float deadline = start + (skipPreparation ? 0f : PreparationSeconds);
                inventory.BeginPreparation(round, deadline);
                foreach (var door in doors) door.BeginPreparation(round, deadline);
                if (!skipPreparation) MainStageRouteHint.Show(doors, player, round, deadline);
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
                    foreach (var door in doors) door.PrepareFrame(player);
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
                skipPreparation = false;
                enemies.Clear();
                waves.Clear();
                var active = System.Array.FindAll(doors, door => door.firstRound <= round);
                for (int i = 0; i < active.Length; i++)
                {
                    int runners = RunnerQuota(round, i, active.Length);
                    int normal = round == 1 ? 8 : LaterRoundEnemiesPerDoor;
                    waves.Add(StartCoroutine(active[i].SpawnWave(normal + runners, enemies, runners)));
                }
                foreach (var wave in waves) yield return wave;
                while (enemies.Exists(enemy => enemy && enemy.GetComponent<BoxCollider>().enabled))
                    yield return null;
                if (!player || player.Health <= 0) yield break;
            }
            if (!player || player.Health <= 0) yield break;
            BeginRound(Finale);
            enemies.Clear();
            yield return MainStageCrawlerFinale.Play(doors, player, enemies, camera => finaleCamera = camera);
            if (player && player.Health > 0) Complete();
        }
    }
}
