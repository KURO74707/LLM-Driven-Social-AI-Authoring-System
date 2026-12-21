using UnityEngine;

namespace MotelSandbox
{
    /// <summary>A few flies (tiny dark specks) circling the crate lid. A hint, never spelled out.</summary>
    public sealed class MotelCrateFlies : MonoBehaviour
    {
        [Min(1)] public int count = 7;
        public float radius = .55f, height = 1.05f;
        public Material material;

        private Transform[] flies;
        private float[] seeds;

        private void Start()
        {
            flies = new Transform[count];
            seeds = new float[count];
            for (int i = 0; i < count; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                f.name = "Fly";
                Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(transform, false);
                f.transform.localScale = Vector3.one * .035f;
                if (material) f.GetComponent<Renderer>().sharedMaterial = material;
                flies[i] = f.transform;
                seeds[i] = Random.Range(0f, 100f);
            }
        }

        private void Update()
        {
            if (flies == null) return;
            float t = Time.time;
            for (int i = 0; i < flies.Length; i++)
            {
                float s = seeds[i];
                float a = t * (1.6f + (s % 1.3f)) + s;
                float r = radius * (.6f + .4f * Mathf.PerlinNoise(s, t * .7f));
                float y = height + .25f * (Mathf.PerlinNoise(t * 1.3f, s) - .5f);
                flies[i].localPosition = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a * 1.13f) * r);
            }
        }
    }
}
