using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// The plank walkway across Mae's pit (Dec 23). It lies where the crate drops in, so just before the crate gets
    /// there Mae drags it aside to <see cref="asidePosition"/> (world space). Slides over <see cref="slideSeconds"/>.
    /// </summary>
    public sealed class MotelPitWalkway : MonoBehaviour
    {
        public Vector3 asidePosition;
        public float asideYaw;
        [Min(.1f)] public float slideSeconds = 1.4f;

        public bool Cleared { get; private set; }
        private Vector3 fromPos;
        private Quaternion fromRot;
        private float startedAt = -1;

        public void Clear()
        {
            if (Cleared) return;
            Cleared = true;
            fromPos = transform.position;
            fromRot = transform.rotation;
            startedAt = Time.time;
        }

        private void Update()
        {
            if (startedAt < 0) return;
            float t = Mathf.Clamp01((Time.time - startedAt) / slideSeconds);
            float e = t * t * (3f - 2f * t);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, asidePosition, e),
                Quaternion.Slerp(fromRot, Quaternion.Euler(0, asideYaw, 0), e));
            if (t >= 1f) startedAt = -1;
        }
    }
}
