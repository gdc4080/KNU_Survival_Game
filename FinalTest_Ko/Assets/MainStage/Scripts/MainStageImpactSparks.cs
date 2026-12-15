using UnityEngine;
using UnityEngine.Rendering;

namespace MainStage
{
    public sealed class MainStageImpactSparks : MonoBehaviour
    {
        ParticleSystem sparks;
        Material material;
        ParticleSystem blood;
        Material bloodMaterial;
        Mesh droplet;

        void Awake()
        {
            // One reusable world-space emitter per weapon; no object allocation per hit.
            sparks = new GameObject("Bullet impact sparks").AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 384;
            main.gravityModifier = 1.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .28f);
            main.startSize = new ParticleSystem.MinMaxCurve(.012f, .024f);
            main.startSpeed = 0;
            var emission = sparks.emission; emission.enabled = false;
            var shape = sparks.shape; shape.enabled = false;
            var color = sparks.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] {
                new GradientColorKey(new Color(1, .95f, .65f), 0),
                new GradientColorKey(new Color(1, .48f, .08f), .45f),
                new GradientColorKey(new Color(1, .15f, .015f), 1)
            }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var size = sparks.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .15f));
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetColor("_BaseColor", new Color(2, 2, 2, 1));
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 2);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2;
            renderer.velocityScale = .06f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Burst(Vector3 point, Vector3 normal)
        {
            EmitSparks(point, normal, 7, 1f);
        }

        internal void AssemblyBurst(Vector3 point, Vector3 normal)
        {
            EmitSparks(point, normal, 3, .45f);
        }

        void EmitSparks(Vector3 point, Vector3 normal, int count, float speedScale)
        {
            if (!sparks.isPlaying) sparks.Play();
            Quaternion orientation = Quaternion.FromToRotation(Vector3.forward, normal);
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Random.insideUnitCircle;
                Vector3 direction = orientation * new Vector3(spread.x, spread.y, Random.Range(.35f, 1f)).normalized;
                sparks.Emit(new ParticleSystem.EmitParams {
                    position = point + normal * .018f,
                    velocity = direction * (Random.Range(1.4f, 4.2f) * speedScale),
                    startColor = Color.white
                }, 1);
            }
        }

        public void BloodBurst(Vector3 point, Vector3 normal)
        {
            if (!blood)
            {
                blood = Instantiate(sparks);
                blood.name = "Zombie blood droplets";
                blood.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = blood.main;
                main.gravityModifier = 1.6f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.19f, .38f);
                main.startSize = new ParticleSystem.MinMaxCurve(.025f, .065f);
                var tint = blood.colorOverLifetime;
                tint.enabled = false;
                droplet = new Mesh { name = "Faceted blood drop" };
                droplet.vertices = new[] { Vector3.up * .64f, Vector3.down * .5f, Vector3.left * .4f,
                    Vector3.forward * .4f, Vector3.right * .4f, Vector3.back * .4f };
                droplet.triangles = new[] {0,2,3, 0,3,4, 0,4,5, 0,5,2, 1,3,2, 1,4,3, 1,5,4, 1,2,5};
                droplet.RecalculateNormals();
                bloodMaterial = new Material(material);
                bloodMaterial.SetColor("_BaseColor", Color.white);
                bloodMaterial.SetFloat("_Blend", 0);
                bloodMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                var renderer = blood.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = droplet;
                renderer.sharedMaterial = bloodMaterial;
            }
            if (!blood.isPlaying) blood.Play();
            for (int i = 0; i < 10; i++)
            {
                Vector3 outward = (normal + Random.insideUnitSphere * .9f).normalized;
                blood.Emit(new ParticleSystem.EmitParams {
                    position = point + normal * .018f,
                    velocity = outward * Random.Range(.7f, 2.3f) + Vector3.up * Random.Range(.3f, 1.1f),
                    startColor = Color.Lerp(new Color(.12f,.38f,.04f), new Color(.48f,.78f,.12f), Random.value)
                }, 1);
            }
        }

        void OnDestroy()
        {
            if (sparks) Destroy(sparks.gameObject);
            if (material) Destroy(material);
            if (blood) Destroy(blood.gameObject);
            if (bloodMaterial) Destroy(bloodMaterial);
            if (droplet) Destroy(droplet);
        }
    }
}
