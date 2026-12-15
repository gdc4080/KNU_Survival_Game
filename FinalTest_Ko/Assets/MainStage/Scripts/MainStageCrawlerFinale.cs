using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace MainStage
{
    internal static class MainStageCrawlerFinale
    {
        internal static IEnumerator Play(MainStageWindowWave[] doors, MainStagePlayer player,
            System.Collections.Generic.List<MainStageBoxEnemy> spawned, MainStageShelter shelter, System.Action<Camera> registerCamera,
            System.Action<MainStageBoxEnemy> recordDeath)
        {
            foreach (var door in doors)
                yield return Enter(door, player, spawned, registerCamera);

            // Keep both actors dormant until the last camera has released the player.
            foreach (var actor in spawned)
            {
                if (!actor) continue;
                actor.AvailableShelter = shelter;
                actor.OnCrawlerDeath = recordDeath;
                actor.GetComponent<BoxCollider>().enabled = true;
                actor.GetComponent<NavMeshAgent>().enabled = true;
            }
            while (player && player.Health > 0 && spawned.Exists(enemy => enemy && enemy.GetComponent<BoxCollider>().enabled))
                yield return null;
        }

        static IEnumerator Enter(MainStageWindowWave door, MainStagePlayer player,
            System.Collections.Generic.List<MainStageBoxEnemy> spawned, System.Action<Camera> registerCamera)
        {
            var prefab = Resources.Load<GameObject>("FinaleCrawler").GetComponent<MainStageBoxEnemy>();
            MainStageBoxEnemy actor;
            float centerHeight = prefab.GetComponent<NavMeshAgent>().baseOffset;
            Camera shot = null;
            var view = player.viewCamera;
            if (registerCamera != null)
            {
                shot = new GameObject("Crawler entrance camera").AddComponent<Camera>();
                registerCamera(shot);
                shot.CopyFrom(view);
                shot.fieldOfView = 53f;
                shot.nearClipPlane = .06f;
                player.InCutscene = true;
                view.gameObject.SetActive(false);
                shot.gameObject.AddComponent<AudioListener>();
            }
            try
            {
                var forward = door.transform.forward;
                var floor = door.sill.position - Vector3.up * .82f;
                actor = Object.Instantiate(prefab, floor - forward * 2.15f + Vector3.up * centerHeight, door.transform.rotation);
                spawned.Add(actor);
                var motion = actor.GetComponent<MainStageZombieMotion>();
                var visual = motion.visual;
                var rest = visual.localRotation;
                var scale = visual.localScale;
                motion.SetPassageWalking(true);
                Vector3 focus = door.sill.position + Vector3.up * .42f;
                if (shot)
                {
                    Vector3 offset = forward * 3.9f + door.transform.right * .95f + Vector3.up * .50f;
                    Vector3 cameraPosition = focus + offset;
                    // Keep the camera on the room side, clear of nearby pillars and shelving.
                    Vector3 from = focus + forward * .55f;
                    Vector3 direction = cameraPosition - from;
                    if (Physics.SphereCast(from,.10f,direction,out var obstruction,direction.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        cameraPosition = from + direction.normalized * Mathf.Max(.15f,obstruction.distance-.08f);
                    shot.transform.position = cameraPosition;
                }
                const float duration = 4.8f;
                Vector3 landing = floor + forward * 2.25f;
                if (NavMesh.SamplePosition(landing, out var sample, 1.5f, NavMesh.AllAreas))
                    landing = sample.position;
                bool cleared = false;
                for (float elapsed = 0; ; elapsed += Time.deltaTime)
                {
                    float t = Mathf.Clamp01(elapsed / duration);
                    float gather = MainStageZombieMotion.Phase(t,0,.24f);
                    float pull = MainStageZombieMotion.Phase(t,.33f,.76f);
                    float drop = MainStageZombieMotion.Phase(t,.76f,1);
                    if (!cleared && t >= .27f)
                    {
                        door.BreakRemainingBoards();
                        cleared = true;
                    }
                    float z = -2.15f + 1.17f*gather + 2.50f*pull;
                    Vector3 feet = floor + forward*z + Vector3.up*(.12f*gather + .97f*MainStageZombieMotion.Phase(t,.37f,.49f));
                    float tipOver = MainStageZombieMotion.Phase(t,.50f,.67f);
                    float settle = MainStageZombieMotion.Phase(t,.65f,.78f);
                    feet.y -= .48f*tipOver + .61f*settle;
                    feet = Vector3.Lerp(feet,landing,drop);
                    actor.transform.position = feet + Vector3.up*centerHeight;
                    float tuck = gather*(1-drop);
                    visual.localScale = Vector3.Scale(scale,new Vector3(1-.30f*(1-drop),1-.12f*tuck,1));
                    visual.localRotation = Quaternion.AngleAxis(-12*gather*(1-pull)+36*tipOver*(1-MainStageZombieMotion.Phase(t,.68f,.83f)),Vector3.right)*rest;
                    motion.SetCrawlerClimb(t, door.sill, landing);
                    if (shot) shot.transform.LookAt(Vector3.Lerp(focus,feet+Vector3.up*.67f,.45f));
                    if (t >= 1) break;
                    yield return null;
                }
                motion.SetCrawlerClimb(-1f, null);
                visual.localRotation = rest;
                visual.localScale = scale;
                motion.SetPassageWalking(false);
            }
            finally
            {
                if (shot)
                {
                    shot.gameObject.SetActive(false);
                    Object.Destroy(shot.gameObject);
                    view.gameObject.SetActive(true);
                    player.InCutscene = false;
                }
            }
        }
    }
}
