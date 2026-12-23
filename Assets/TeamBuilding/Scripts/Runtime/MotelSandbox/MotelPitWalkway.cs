using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// Something in Mae's pit that must be out before the crate drops (Dec 23): the plank walkway and the ladder.
    /// Just before the crate gets there Mae drags it to <see cref="asidePosition"/> / <see cref="asideEuler"/>
    /// (world space) over <see cref="slideSeconds"/>.
    /// </summary>
    public sealed class MotelPitWalkway : MonoBehaviour
    {
        public Vector3 asidePosition;
        public Vector3 asideEuler;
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
            // Lift the ladder clear of the rim before sliding it across the ground.
            var position = Vector3.Lerp(fromPos, asidePosition, e);
            float arc = Mathf.Sin(t * Mathf.PI);
            if (fromPos.y < 0)
            {
                position.y = Mathf.SmoothStep(fromPos.y, asidePosition.y, t * 3f);
                position.z -= .28f * arc; // Swing south of the approaching crate.
            }
            position.y += .08f * arc;
            transform.SetPositionAndRotation(position,
                Quaternion.Slerp(fromRot, Quaternion.Euler(asideEuler), e));
            if (t >= 1f) startedAt = -1;
        }
    }
}
