using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stage01
{
    public sealed class Stage01Rounds : MonoBehaviour
    {
        static readonly float[] PreparationSeconds = { 15f, 20f, 25f };
        const int LaterRoundEnemiesPerDoor = 6;

        Stage01Player player;
        Stage01WindowWave[] doors;
        Stage01RollerDoor[] shutters;
        readonly List<Stage01BoxEnemy> enemies = new();
        Camera finaleCamera;
        int currentRound;
        Stage01TurretInventory inventory;
        Stage01TurretInventory.Checkpoint startingSupplies;
        static (int round, Stage01TurretInventory.Checkpoint supplies)? retry;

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
            player.SetRoundWeapons(round);
        }

        IEnumerator Start()
        {
            player = FindAnyObjectByType<Stage01Player>();
            doors = FindObjectsByType<Stage01WindowWave>();
            shutters = FindObjectsByType<Stage01RollerDoor>(FindObjectsInactive.Include);
            inventory = player.GetComponent<Stage01TurretInventory>();
            var saved = retry;
            retry = null;
            int first = 1;
            if (saved.HasValue)
            {
                first = saved.Value.round;
                inventory.RestoreCheckpoint(saved.Value.supplies);
                if (first == 4)
                    foreach (var shutter in shutters) shutter.SetRoundOpening(1f);
            }
            while (Stage01Menu.BlocksGameplay) yield return null;
            StartCoroutine(Run(first, false));
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (Stage01Menu.BlocksGameplay || keys == null || !player || player.Health <= 0) return;
            int jump = keys.digit8Key.wasPressedThisFrame || keys.numpad8Key.wasPressedThisFrame ? 1 :
                keys.digit9Key.wasPressedThisFrame || keys.numpad9Key.wasPressedThisFrame ? 2 :
                keys.digit0Key.wasPressedThisFrame || keys.numpad0Key.wasPressedThisFrame ? 3 :
                keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame ? 4 : 0;
            bool clear = keys.pKey.wasPressedThisFrame && currentRound != 0;
            if (jump == 0 && !clear) return;

            StopAllCoroutines();
            foreach (var door in doors) door.ResetForRoundJump();
            foreach (var hint in FindObjectsByType<Stage01RouteHint>()) Destroy(hint.gameObject);
            if (finaleCamera) { finaleCamera.gameObject.SetActive(false); Destroy(finaleCamera.gameObject); }
            player.viewCamera.gameObject.SetActive(true);
            player.InCutscene = false;
            foreach (var enemy in enemies)
                if (enemy) enemy.ApplyDamage(int.MaxValue, Vector3.zero);
            enemies.Clear();
            int next = jump != 0 ? jump : currentRound + 1;
            foreach (var shutter in shutters) shutter.SetRoundOpening(next >= 3 ? 1f : 0f);
            if (next <= 4) StartCoroutine(Run(next, jump != 0));
            else Complete();
        }

        void Complete()
        {
            currentRound = 0;
            foreach (var door in doors) door.CompleteRounds();
            player.GetComponent<Stage01Menu>().ShowVictory();
        }

        IEnumerator Run(int first, bool skipPreparation)
        {
            var waves = new List<Coroutine>();
            for (int round = first; round <= PreparationSeconds.Length; round++)
            {
                BeginRound(round);
                float start = Time.time;
                float deadline = start + (skipPreparation ? 0f : PreparationSeconds[round - 1]);
                foreach (var door in doors) door.BeginPreparation(round, deadline);
                if (!skipPreparation) Stage01RouteHint.Show(doors, player, round, deadline);
                while (Time.time < deadline)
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

                skipPreparation = false;
                enemies.Clear();
                waves.Clear();
                foreach (var door in doors)
                    if (door.firstRound <= round)
                        waves.Add(StartCoroutine(door.SpawnWave(round == 1 ? 8 : LaterRoundEnemiesPerDoor, enemies)));
                foreach (var wave in waves) yield return wave;
                while (enemies.Exists(enemy => enemy && enemy.GetComponent<BoxCollider>().enabled))
                    yield return null;
                if (!player || player.Health <= 0) yield break;
            }
            if (!player || player.Health <= 0) yield break;
            BeginRound(4);
            enemies.Clear();
            yield return Stage01CrawlerFinale.Play(doors, player, enemies, camera => finaleCamera = camera);
            if (player && player.Health > 0) Complete();
        }
    }
}
