using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// The heavy crate. It slides in a straight line from <see cref="start"/> to the pit as people push it
    /// (the game sets <see cref="Speed"/> from the rules: two pushers move it, one can't). At the pit it drops in.
    /// When it splits open, the lid comes off and Otto's body (a grey capsule) shows.
    /// </summary>
    public sealed class MotelCrate : MonoBehaviour
    {
        public Vector3 start;
        public Vector3 pit;
        [Tooltip("How deep the crate sinks when it drops into the pit.")]
        public float dropDepth = 1f;
        public Transform lid;
        public GameObject body;
        [Tooltip("Push spots are kept south of this z so helpers can reach them from the walkway (room block wall behind).")]
        public float maxPushZ = 7.35f;
        [Tooltip("Dark drip left on the ground as the crate moves.")]
        public Material stainMaterial;
        [Min(.1f)] public float stainEvery = .6f;

        private Vector3 lastStain;
        private bool stained;

        /// <summary>Metres per second along the path (negative = pushed back toward room 4).</summary>
        public float Speed { get; set; }
        /// <summary>Progress the crate can't rock back below (keeps room 3 clear once it is). 0 = no floor.</summary>
        public float RockingFloor { get; set; }
        public float Progress { get; private set; }
        public bool InPit { get; private set; }
        public Vector3 Direction => (pit - start).normalized;
        public float Length => Vector3.Distance(start, pit);

        /// <summary>Where a helper stands to push: behind the crate, in one of three slots.</summary>
        public Vector3 PushSpot(int slot)
        {
            var side = Vector3.Cross(Vector3.up, Direction);
            var p = transform.position - Direction * 1.1f + side * ((slot % 3) - 1) * .6f;
            p.z = Mathf.Min(p.z, maxPushZ);
            return p;
        }

        /// <summary>Metres the crate has moved from where it started (along the ground).</summary>
        public float Moved => Vector3.Distance(new Vector3(transform.position.x, 0, transform.position.z), new Vector3(start.x, 0, start.z));

        /// <summary>Where a saboteur stands: the pit side, pushing back.</summary>
        public Vector3 SabotageSpot => transform.position + Direction * 1.2f;

        public void SetProgress(float p)
        {
            Progress = Mathf.Clamp01(p);
            var flat = Vector3.Lerp(start, pit, Progress);
            transform.position = new Vector3(flat.x, start.y, flat.z);
        }

        private void Update()
        {
            if (InPit) return;
            if (Mathf.Abs(Speed) > .0001f && Length > .01f) SetProgress(Mathf.Max(RockingFloor, Progress + Speed * Time.deltaTime / Length));
            Drip();
        }

        /// <summary>A small dark stain under the crate, and a trail of them as it moves.</summary>
        private void Drip()
        {
            // Leave the rim clear of floating stains, including their random offset and size.
            if (!stainMaterial || Mathf.Max(Mathf.Abs(transform.position.x - pit.x), Mathf.Abs(transform.position.z - pit.z)) < 1.7f) return;
            var here = new Vector3(transform.position.x, .012f, transform.position.z);
            if (stained && Vector3.Distance(here, lastStain) < stainEvery) return;
            stained = true;
            lastStain = here;
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "Drip stain";
            Destroy(s.GetComponent<Collider>());
            s.transform.SetPositionAndRotation(here + new Vector3(Random.Range(-.25f, .25f), 0, Random.Range(-.25f, .25f)), Quaternion.Euler(0, Random.Range(0f, 90f), 0));
            s.transform.localScale = new Vector3(Random.Range(.18f, .34f), .004f, Random.Range(.14f, .3f));
            s.GetComponent<Renderer>().sharedMaterial = stainMaterial;
        }

        public void DropIntoPit()
        {
            if (InPit) return;
            InPit = true;
            SetProgress(1);
            transform.position = new Vector3(pit.x, start.y - dropDepth, pit.z);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        public void SplitOpen()
        {
            if (lid) lid.gameObject.SetActive(false);
            if (body) body.SetActive(true);
        }
    }
}
