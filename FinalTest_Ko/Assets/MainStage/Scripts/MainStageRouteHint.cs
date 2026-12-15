using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace MainStage
{
    public sealed class MainStageRouteHint : MonoBehaviour
    {
        const float Spacing = 1.15f;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> distances = new();
        readonly List<int> triangles = new();
        sealed class Arrow
        {
            public Vector3 position, heading, target, targetHeading;
            public float opacity, distance;
            public bool wanted;
        }

        readonly Dictionary<(MainStageWindowWave, int), Arrow> current = new();
        readonly List<Arrow> visible = new();
        static readonly int[] ChevronIndices = { 0,1,4, 0,4,5, 1,2,3, 1,3,4 };
        NavMeshPath path;
        MainStageWindowWave[] doors;
        MainStagePlayer player;
        int round;
        float started, deadline, nextRefresh;
        Mesh mesh;
        Material material;

        void OnEnable()
        {
            path ??= new NavMeshPath();
        }

        public static void Show(MainStageWindowWave[] doors, MainStagePlayer player, int round, float deadline)
        {
            var hint = new GameObject("Incoming zombie routes").AddComponent<MainStageRouteHint>();
            hint.doors = doors;
            hint.player = player;
            hint.round = round;
            hint.started = Time.time;
            hint.deadline = deadline;
            hint.mesh = new Mesh { name = "Ground chevrons" };
            hint.mesh.MarkDynamic();
            hint.material = new Material(Resources.Load<Shader>("Stage01RouteHint"));
            hint.gameObject.AddComponent<MeshFilter>().sharedMesh = hint.mesh;
            var renderer = hint.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = hint.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void Update()
        {
            var routeRenderer = GetComponent<MeshRenderer>();
            routeRenderer.enabled = !MainStageMenu.BlocksGameplay;
            float age = Time.time - started;
            if (!player || player.Health <= 0 || Time.time >= deadline)
            {
                Destroy(gameObject);
                return;
            }
            material.SetFloat("_Age", age);
            material.SetFloat("_Fade", 1f);
            if (Time.time >= nextRefresh)
            {
                nextRefresh = Time.time + .08f;
                foreach (var arrow in visible) arrow.wanted = false;
                if (NavMesh.SamplePosition(player.transform.position, out var target, 2f, NavMesh.AllAreas))
                    foreach (var door in doors)
                        if (door.firstRound <= round) AddRoute(door, target.position);
            }
            vertices.Clear();
            triangles.Clear();
            distances.Clear();
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            for (int i = visible.Count - 1; i >= 0; i--)
            {
                var arrow = visible[i];
                arrow.opacity = Mathf.MoveTowards(arrow.opacity, arrow.wanted ? 1 : 0, 5f * Time.deltaTime);
                if (!arrow.wanted && arrow.opacity == 0)
                {
                    visible.RemoveAt(i);
                    continue;
                }
                arrow.position = Vector3.Lerp(arrow.position, arrow.target, blend);
                arrow.heading = Vector3.RotateTowards(arrow.heading, arrow.targetHeading, 9f * Time.deltaTime, 0);
                AddChevron(arrow.position + Vector3.up * .07f, arrow.heading, arrow.distance, arrow.opacity);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, distances);
            mesh.SetTriangles(triangles, 0);
        }

        void AddRoute(MainStageWindowWave door, Vector3 target)
        {
            Vector3 floor = door.sill.position - Vector3.up * .82f;
            Vector3 landing = floor + door.transform.forward * 1.65f;
            if (!NavMesh.SamplePosition(landing, out var start, 1.5f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position, target, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) return;

            Vector3 previous = floor + door.transform.forward * .48f;
            float walked = 0, next = 0;
            foreach (var corner in path.corners)
            {
                Vector3 segment = corner - previous;
                float length = segment.magnitude;
                if (length < .01f) continue;
                Vector3 forward = segment / length;
                while (next < walked + length)
                {
                    Vector3 point = previous + forward * (next - walked);
                    if (Vector3.Distance(point, target) > .65f &&
                        NavMesh.SamplePosition(point, out var ground, .65f, NavMesh.AllAreas))
                        TrackArrow(door, ground.position, forward, next);
                    next += Spacing;
                }
                walked += length;
                previous = corner;
            }
        }

        void TrackArrow(MainStageWindowWave door, Vector3 point, Vector3 heading, float distance)
        {
            var key = (door, Mathf.RoundToInt(distance / Spacing));
            if (!current.TryGetValue(key, out var arrow) || arrow.opacity == 0 ||
                (point - arrow.position).sqrMagnitude > 1f ||
                NavMesh.Raycast(arrow.position, point, out _, NavMesh.AllAreas))
            {
                // Switch disconnected paths by fading in place instead of cutting across a wall.
                arrow = new Arrow { position = point, heading = heading, distance = distance };
                current[key] = arrow;
                visible.Add(arrow);
            }
            arrow.target = point;
            arrow.targetHeading = heading;
            arrow.wanted = true;
        }

        void AddChevron(Vector3 p, Vector3 f, float distance, float opacity)
        {
            Vector3 right = Vector3.Cross(Vector3.up, f).normalized * .28f;
            int i = vertices.Count;
            vertices.Add(p - right - f * .15f);
            vertices.Add(p + f * .16f);
            vertices.Add(p + right - f * .15f);
            vertices.Add(p + right - f * .29f);
            vertices.Add(p + f * .02f);
            vertices.Add(p - right - f * .29f);
            for (int j = 0; j < 6; j++) distances.Add(new Vector2(distance, opacity));
            foreach (int index in ChevronIndices) triangles.Add(i + index);
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }
    }
}
