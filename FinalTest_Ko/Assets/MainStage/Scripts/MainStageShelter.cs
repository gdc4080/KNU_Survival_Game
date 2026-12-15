using System.Collections;
using UnityEngine;

namespace MainStage
{
    public sealed class MainStageShelter : MonoBehaviour
    {
        public const int Maximum = 50;
        public int Health { get; private set; } = Maximum;
        public bool Revealed { get; private set; }
        public Vector3 Face => transform.position + Vector3.back * .28f + Vector3.up * 1.1f;
        MainStagePlayer player;
        float lastHit = -10;
        public float Flash => Mathf.Clamp01(1 - (Time.time-lastHit)*3);

        internal void SetRound(MainStagePlayer owner, int round, int health)
        {
            player = owner;
            Revealed = round >= 3;
            Health = Revealed ? health : Maximum;
            gameObject.SetActive(Revealed);
        }

        internal void Damage(int amount)
        {
            if (!Revealed || Health <= 0 || !player || player.Health <= 0 || MainStageMenu.BlocksGameplay) return;
            Health = Mathf.Max(0,Health-amount);
            lastHit = Time.time;
            if (Health == 0) player.GetComponent<MainStageMenu>().ShelterLost(this);
        }

        internal IEnumerator Introduce()
        {
            var view = player.viewCamera;
            var shot = new GameObject("Shelter reveal").AddComponent<Camera>();
            shot.CopyFrom(view);
            shot.nearClipPlane = .06f;
            shot.fieldOfView = 52;
            player.InCutscene = true;
            view.gameObject.SetActive(false);
            shot.gameObject.AddComponent<AudioListener>();
            var menu = player.GetComponent<MainStageMenu>();
            try
            {
                for (float elapsed=0; elapsed<3 || MainStageMenu.BlocksGameplay; elapsed+=Time.deltaTime)
                {
                    float t = Mathf.SmoothStep(0,1,elapsed/3);
                    shot.transform.position = transform.position + Vector3.Lerp(
                        new Vector3(-1.25f,5.15f,-7.6f),new Vector3(0,1.72f,-5.1f),t);
                    shot.transform.LookAt(transform.position + Vector3.up * Mathf.Lerp(3.55f, 1.65f, t));
                    yield return null;
                }
            }
            finally
            {
                shot.gameObject.SetActive(false);
                Destroy(shot.gameObject);
                view.gameObject.SetActive(true);
                player.InCutscene = false;
            }
            // Let the restored first-person camera render before freezing for the briefing.
            yield return new WaitForSeconds(.3f);
            while (MainStageMenu.BlocksGameplay) yield return null;
            menu.ShowShelter();
            while (MainStageMenu.BlocksGameplay) yield return null;
        }
    }
}
