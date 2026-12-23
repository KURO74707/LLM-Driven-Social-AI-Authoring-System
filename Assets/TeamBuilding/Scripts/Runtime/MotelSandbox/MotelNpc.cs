using System.Collections.Generic;
using TeamBuilding.Social.Sandbox;
using UnityEngine;
using UnityEngine.AI;

namespace MotelSandbox
{
    /// <summary>
    /// One motel NPC body: a plain coloured capsule on a NavMeshAgent. It walks its routine, or carries out the
    /// intent <see cref="MotelSandboxGame"/> picked from <see cref="SandboxRules.Decide"/>. No decisions here.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class MotelNpc : MonoBehaviour
    {
        public string npcId;
        [Tooltip("Places this NPC drifts between when nothing else is going on.")]
        public List<Transform> routine = new();
        [Min(0f)] public float routinePause = 6f;
        public float walkSpeed = 1.6f, hurrySpeed = 3f;

        public Intent Intent { get; private set; } = new(IntentKind.Routine);
        public string Doing { get; private set; } = "going about their evening";
        public bool AtCrate { get; private set; }
        public bool Busy => talkUntil > Time.time;
        public NavMeshAgent Agent => agent;
        public Vector3 Head => transform.position + Vector3.up * 2.15f;

        private NavMeshAgent agent;
        private int routineIndex;
        private float pauseUntil, talkUntil, actionUntil;
        private Transform faceTarget;
        private Vector3 knock;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.speed = walkSpeed;
            // Stop close enough even when the moving target is just under the 0.2 m repath threshold.
            agent.stoppingDistance = .15f;
        }

        /// <summary>Stop and face someone for a while (being talked to).</summary>
        public void HoldFor(Transform who, float seconds)
        {
            faceTarget = who;
            talkUntil = Mathf.Max(talkUntil, Time.time + seconds);
            if (agent.isOnNavMesh) agent.isStopped = true;
        }

        public void Knock(Vector3 push) => knock += push;

        /// <summary>End a hold early (a scripted beat is over).</summary>
        public void Release()
        {
            talkUntil = 0;
            faceTarget = null;
        }

        /// <summary>Walk up to someone on their own initiative (overrides the routine until reached or cleared).</summary>
        public Transform ApproachTarget { get; private set; }
        public void Approach(Transform who) => ApproachTarget = who;
        public void ClearApproach() => ApproachTarget = null;

        public void SetIntent(Intent intent, string doing)
        {
            if (!intent.Equals(Intent)) actionUntil = 0;
            Intent = intent;
            Doing = doing;
        }

        /// <summary>Called every frame by the game with the places it needs.</summary>
        public void Tick(Vector3 pushSpot, Vector3 sabotageSpot, Transform target)
        {
            if (!agent.isOnNavMesh) return;
            if (knock.sqrMagnitude > .001f)
            {
                agent.Move(knock * 6f * Time.deltaTime);
                knock = Vector3.MoveTowards(knock, Vector3.zero, 6f * Time.deltaTime * Mathf.Max(1f, knock.magnitude));
            }
            if (Busy)
            {
                agent.isStopped = true;
                if (faceTarget) Face(faceTarget.position);
                AtCrate = false;
                return;
            }
            agent.isStopped = false;
            faceTarget = null;

            if (ApproachTarget)
            {
                AtCrate = false;
                agent.speed = walkSpeed * 1.5f;
                Go(ApproachTarget.position, 1.5f);
                Face(ApproachTarget.position);
                return;
            }

            switch (Intent.Kind)
            {
                case IntentKind.Help:
                    agent.speed = walkSpeed * 1.2f;
                    // Keep following inside the interaction radius so the count stays stable as the crate moves.
                    // At the pit lip the slot can be over the hole: walk to and test the nearest reachable point (Codex playtest).
                    const float pushRange = .55f;
                    if (!NavMesh.SamplePosition(pushSpot, out _, agent.stoppingDistance, agent.areaMask))
                    {
                        // Sample from this helper's side to avoid switching edges at a pit corner.
                        var probe = Vector3.MoveTowards(pushSpot, transform.position, agent.radius);
                        if (NavMesh.SamplePosition(probe, out var edge, 2f * pushRange, agent.areaMask)) pushSpot = edge.position;
                    }
                    Go(pushSpot, .22f);
                    AtCrate = Near(pushSpot, pushRange);
                    break;
                case IntentKind.Sabotage:
                    agent.speed = hurrySpeed;
                    AtCrate = Go(sabotageSpot, .5f);
                    break;
                case IntentKind.Argue:
                case IntentKind.Shove:
                    AtCrate = false;
                    agent.speed = Intent.Kind == IntentKind.Shove ? hurrySpeed : walkSpeed * 1.3f;
                    if (target) Go(target.position, 1.3f);
                    break;
                default:
                    AtCrate = false;
                    agent.speed = walkSpeed;
                    Routine();
                    break;
            }
        }

        /// <summary>True once within <paramref name="within"/> metres of a target the NPC is walking to.</summary>
        public bool Near(Vector3 p, float within) => Flat(transform.position - p).magnitude <= within;

        private bool Go(Vector3 p, float within)
        {
            if (Near(p, within))
            {
                agent.isStopped = true;
                return true;
            }
            if ((agent.destination - p).sqrMagnitude > .04f) agent.SetDestination(p);
            return false;
        }

        private void Routine()
        {
            if (routine.Count == 0) return;
            var p = routine[routineIndex % routine.Count];
            if (!p) return;
            if (Go(p.position, .4f))
            {
                if (pauseUntil <= 0) pauseUntil = Time.time + routinePause * Random.Range(.6f, 1.4f);
                Face(p.position + p.forward);
                if (Time.time >= pauseUntil)
                {
                    pauseUntil = 0;
                    routineIndex = (routineIndex + 1) % routine.Count;
                }
            }
        }

        public void Face(Vector3 p)
        {
            var d = Flat(p - transform.position);
            if (d.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        /// <summary>Use a timed action once (shove, kick). Returns true when it is ready again.</summary>
        public bool ReadyForAction(float cooldown)
        {
            if (Time.time < actionUntil) return false;
            actionUntil = Time.time + cooldown;
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
