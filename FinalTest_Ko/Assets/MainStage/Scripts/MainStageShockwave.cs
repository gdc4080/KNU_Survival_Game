using UnityEngine;
using UnityEngine.Rendering;

namespace MainStage
{
    public sealed class MainStageShockwave : MonoBehaviour
    {
        const int Segments = 160;
        internal const float Radius = 9f;
        float extent = Radius;
        const float Duration = .42f;
        readonly Vector3[] points = new Vector3[Segments * 4];
        readonly Vector3[] directions = new Vector3[Segments];
        readonly float[] limits = new float[Segments];
        Mesh wave;
        Material glow;
        float elapsed;

        internal static MainStageShockwave Warn(Vector3 floor, Transform owner, Transform player, float range = Radius)
        {
            var warning = new GameObject("Ground slam warning").AddComponent<MainStageShockwave>();
            warning.transform.position = floor;
            warning.enabled = false;
            warning.wave = new Mesh { name = "Slam warning area" };
            var vertices = new Vector3[Segments+1];
            var indices = new int[Segments*3];
            vertices[0] = Vector3.up*.075f;
            for (int i=0; i<Segments; i++)
            {
                var dir = Quaternion.Euler(0,360f*i/Segments,0)*Vector3.forward;
                vertices[i+1] = vertices[0]+dir*FreeDistance(floor,dir,owner,player,range);
                indices[i*3+1] = i+1;
                indices[i*3+2] = (i+1)%Segments+1;
            }
            return SetupWarning(warning, vertices, indices, range, 0);
        }

        internal static MainStageShockwave WarnLane(Vector3 floor, Vector3 direction, float distance, float halfWidth)
        {
            var warning = new GameObject("Pounce warning").AddComponent<MainStageShockwave>();
            warning.enabled = false;
            warning.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(direction));
            warning.wave = new Mesh { name = "Pounce lane" };
            var vertices = new Vector3[] {
                new(-halfWidth,.075f,0), new(halfWidth,.075f,0),
                new(-halfWidth,.075f,distance), new(halfWidth,.075f,distance)
            };
            return SetupWarning(warning, vertices, new[]{0,2,1,1,2,3}, distance, halfWidth);
        }

        static MainStageShockwave SetupWarning(MainStageShockwave warning, Vector3[] vertices, int[] indices,
            float range, float halfWidth)
        {
            warning.wave.vertices = vertices;
            warning.wave.triangles = indices;
            warning.gameObject.AddComponent<MeshFilter>().sharedMesh = warning.wave;
            var renderer = warning.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            warning.glow = new Material(Resources.Load<Shader>("SlamWarning"));
            renderer.sharedMaterial = warning.glow;
            warning.glow.SetFloat("_Radius",range);
            warning.glow.SetFloat("_HalfWidth",halfWidth);
            warning.SetCharge(0);
            return warning;
        }

        internal void SetCharge(float t) => glow.SetFloat("_Charge",Mathf.Clamp01(t));

        internal static void Emit(Vector3 floor, Transform owner, MainStagePlayer player, int damage, float range = Radius, MainStageShelter shelter = null, int? turretDamage = null)
        {
            var effect = new GameObject("Crawler ground shock").AddComponent<MainStageShockwave>();
            effect.transform.position = floor;
            effect.extent = range;
            effect.Build(owner, player.transform);
            bool Reaches(Vector3 position)
            {
                Vector3 offset = position - floor;
                if (Mathf.Abs(offset.y) >= 1.35f) return false;
                offset.y = 0;
                if (offset.sqrMagnitude > range * range) return false;
                return offset.sqrMagnitude < .000001f ||
                    FreeDistance(floor, offset.normalized, owner, player.transform, range) >= offset.magnitude;
            }

            foreach (var turret in MainStageTurret.Deployed)
            {
                if (!turret || turret.Broken || !Reaches(turret.transform.position)) continue;
                turret.TakeStrike(turretDamage ?? turret.Durability);
            }
            if (shelter && shelter.Revealed && Reaches(shelter.Face - Vector3.up * 1.1f))
                shelter.Damage(5);
            if (Reaches(player.transform.position))
                player.TakeShockwave(floor,damage);
        }

        static float FreeDistance(Vector3 floor,Vector3 direction,Transform owner,Transform player,float range)
        {
            float distance = range;
            foreach (var hit in Physics.RaycastAll(floor + Vector3.up*.52f,direction,range,
                         Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(owner) && !hit.transform.IsChildOf(player))
                    distance = Mathf.Min(distance, hit.distance);
            return distance;
        }

        void Build(Transform owner,Transform player)
        {
            var sound = gameObject.AddComponent<AudioSource>();
            sound.spatialBlend = 1;
            sound.minDistance = 3;
            sound.PlayOneShot(Resources.Load<AudioClip>("CrawlerSlam"), .82f);
            Destroy(gameObject,1.3f);
            wave = new Mesh { name = "Impact ripples" };
            wave.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = wave;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            glow.SetFloat("_Surface",1);
            glow.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glow.SetFloat("_DstBlend",(float)BlendMode.One);
            glow.SetFloat("_ZWrite",0);
            glow.SetFloat("_Cull",0);
            glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glow.renderQueue = (int)RenderQueue.Transparent;
            renderer.sharedMaterial = glow;
            var triangles = new int[Segments*12];
            for (int i=0;i<Segments;i++)
            {
                directions[i] = Quaternion.Euler(0,360f*i/Segments,0)*Vector3.forward;
                limits[i] = FreeDistance(transform.position,directions[i],owner,player,extent);
                for (int band=0;band<2;band++)
                {
                    int a=i*4+2*band, b=(i+1)%Segments*4+2*band, k=i*12+6*band;
                    triangles[k]=a; triangles[k+1]=b; triangles[k+2]=a+1;
                    triangles[k+3]=a+1; triangles[k+4]=b; triangles[k+5]=b+1;
                }
            }
            Draw(0);
            wave.triangles=triangles;
            ScatterDust();
        }

        Material dustMaterial;
        void ScatterDust()
        {
            var dust = gameObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.1f;
            main.maxParticles = Segments;
            main.gravityModifier = .14f;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.24f,.75f,1f));
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.53f,.49f,.44f),1)},
                new[]{new GradientAlphaKey(.55f,0),new GradientAlphaKey(.34f,.32f),new GradientAlphaKey(0,1)});
            fade.color = gradient;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            dustMaterial = new Material(Resources.Load<Shader>("SlamDust"));
            renderer.sharedMaterial = dustMaterial;
            dust.Play();
            for(int i=0;i<Segments;i++)
            {
                float life = Random.Range(.6f,1.16f);
                float start = Mathf.Min(.82f,limits[i]*.35f);
                float travel = Mathf.Min(Random.Range(1.2f,7f),limits[i]-start-.55f);
                if(travel<=0)continue;
                dust.Emit(new ParticleSystem.EmitParams {
                    position = transform.position + directions[i]*start + Vector3.up*.12f,
                    velocity = directions[i]*(travel/life) + Vector3.up*Random.Range(.8f,2.35f),
                    startSize = Random.Range(.45f,1.48f), startLifetime = life,
                    startColor = Color.Lerp(new Color(.42f,.32f,.22f),new Color(.87f,.75f,.58f),Random.value)
                },1);
            }
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            Draw(Mathf.Clamp01(elapsed/Duration));
            if (elapsed >= Duration) { GetComponent<MeshRenderer>().enabled=false; enabled=false; }
        }

        void Draw(float t)
        {
            float radius = Mathf.Lerp(.7f,extent,1-(1-t)*(1-t));
            glow.SetColor("_BaseColor",new Color(2.2f,1.05f,.36f,.9f*(1-t*t)));
            for (int i=0;i<Segments;i++)
            {
                var dir = directions[i];
                float edge = Mathf.Min(radius,limits[i]);
                var crest = dir*edge + Vector3.up*.085f;
                float width = .18f*(1-t)+.035f;
                int k=i*4;
                points[k]=crest;
                points[k+1]=crest-dir*Mathf.Min(width,edge)+Vector3.up*(1-t)*(.09f+.055f*Mathf.Sin(i*5.7f));
                points[k+2]=crest-dir*Mathf.Min(edge,.34f+.28f*t);
                points[k+3]=points[k+2]-dir*(width*.36f);
            }
            wave.vertices=points;
            wave.RecalculateBounds();
        }

        void OnDestroy() { if (dustMaterial) Destroy(dustMaterial); if (wave) Destroy(wave); if (glow) Destroy(glow); }
    }
}
