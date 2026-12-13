using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class PedestrianPanicAI : MonoBehaviour, IDamageable
    {
        public int npcId;
        public bool initiallySeatedOrSunbathing = false;
        public float maxHp = 22f;

        public bool IsDead { get; private set; }
        public bool IsPanicking { get; private set; }

        private HumanoidAutoSkinner _skinner;
        private RagdollController _ragdoll;
        private SpeechBubbleUI _bubble;
        private NavMeshAgent _agent;
        private float _hp;
        private float _phase;
        private float _aiOverrideUntil;
        private string _aiAction = "";
        private Vector3 _homePos;
        private float _homeYaw;
        private float _nextRepathTime;
        private Vector3 _threatOrigin;

        public SpeechBubbleUI Bubble => _bubble;

        private void Awake()
        {
            _hp = maxHp;
            _homePos = transform.position;
            _homeYaw = transform.eulerAngles.y;
            _phase = npcId * 0.9f;

            _skinner = GetComponent<HumanoidAutoSkinner>() ?? gameObject.AddComponent<HumanoidAutoSkinner>();
            _skinner.BuildSkeletonAndSkin();

            _ragdoll = GetComponent<RagdollController>() ?? gameObject.AddComponent<RagdollController>();
            _bubble = GetComponent<SpeechBubbleUI>() ?? gameObject.AddComponent<SpeechBubbleUI>();

            if (GetComponent<Collider>() == null)
            {
                var cap = gameObject.AddComponent<CapsuleCollider>();
                Vector3 ccCenter = new Vector3(0f, 0.90f, 0f);
                var rs = GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    Vector3 lc = transform.InverseTransformPoint(b.center);
                    ccCenter = new Vector3(lc.x, 0.90f, lc.z);
                }
                cap.center = ccCenter;
                cap.radius = 0.46f;
                cap.height = 1.84f;
            }

            _agent = GetComponent<NavMeshAgent>() ?? gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = Random.Range(4.8f, 6.2f);
            _agent.angularSpeed = 540f;
            _agent.acceleration = 18f;
            _agent.radius = 0.32f;
            _agent.height = 1.72f;
            _agent.stoppingDistance = 0.4f;
            _agent.enabled = !initiallySeatedOrSunbathing;
        }

        public void TriggerImmediatePanic(Vector3 threatPos, string line = null, bool isAi = false)
        {
            if (IsDead) return;
            _threatOrigin = threatPos;
            bool wasPanicking = IsPanicking;
            IsPanicking = true;

            // Even seated cafe or sunbathing beach visitors immediately jump upright & flee on NavMesh!
            if (initiallySeatedOrSunbathing)
            {
                initiallySeatedOrSunbathing = false;
                transform.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    transform.position = hit.position;
            }
            if (_agent != null && !_agent.enabled)
                _agent.enabled = true;

            if (!string.IsNullOrEmpty(line))
                _bubble.Show(line, isAi, 5.2f);
            else if (!wasPanicking)
                _bubble.Show(npcId % 2 == 0 ? "啊！这个人疯了！" : "警察！快叫警察！", false, 4.6f);

            if (!wasPanicking || Time.time >= _nextRepathTime)
            {
                PickFleeGoal(threatPos);
            }
        }

        public void ApplyAiDecision(string action, string line, Vector3 threatPos, bool isAi = false)
        {
            if (IsDead) return;
            IsPanicking = true;
            _aiAction = action;
            _aiOverrideUntil = Time.time + 7.5f;
            _threatOrigin = threatPos;

            if (!string.IsNullOrEmpty(line))
                _bubble.Show(line, isAi, 6.0f);

            if (initiallySeatedOrSunbathing)
            {
                initiallySeatedOrSunbathing = false;
                transform.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
            }
            if (_agent != null && !_agent.enabled) _agent.enabled = true;

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                if (action == "crouch_cover" || action == "film_phone")
                {
                    _agent.ResetPath();
                }
                else if (action == "flee_beach")
                {
                    SetNavGoal(new Vector3(Random.Range(-15.5f, -9.5f), 0.1f, Mathf.Clamp(transform.position.z + Random.Range(-28f, 28f), -156f, 156f)));
                }
                else
                {
                    PickFleeGoal(threatPos);
                }
            }
        }

        private float _fleeDirZ = 0f;

        private void PickFleeGoal(Vector3 threatPos)
        {
            _nextRepathTime = Time.time + Random.Range(2.8f, 4.4f);
            if (Mathf.Abs(_fleeDirZ) < 0.1f)
                _fleeDirZ = (transform.position.z >= threatPos.z ? 1f : -1f) * (npcId % 3 == 0 ? -1f : 1f);
            if (Mathf.Abs(transform.position.z) > 132f)
                _fleeDirZ = -Mathf.Sign(transform.position.z);

            // Spread pedestrians along individual coastal lanes & boulevard stretches so they never clump/spin in one spot!
            float laneX = Mathf.Lerp(-14.5f, 9.2f, ((npcId * 37) % 16) / 15f);
            float zStep = Random.Range(24f, 46f) * _fleeDirZ;
            Vector3 candidate = new Vector3(
                Mathf.Clamp(laneX + Random.Range(-2.5f, 2.5f), -16f, 9.8f),
                0.1f,
                Mathf.Clamp(transform.position.z + zStep, -158f, 158f));
            if (Vector3.Distance(candidate, transform.position) < 16f)
            {
                _fleeDirZ = -_fleeDirZ;
                candidate.z = Mathf.Clamp(transform.position.z + 32f * _fleeDirZ, -158f, 158f);
            }
            SetNavGoal(candidate);
        }

        private void SetNavGoal(Vector3 target)
        {
            if (_agent == null || !_agent.enabled) return;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 6.0f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }

        private void Update()
        {
            if (IsDead) return;
            if (initiallySeatedOrSunbathing) return;

            if (IsPanicking)
            {
                if (Time.time < _aiOverrideUntil && _aiAction == "crouch_cover")
                {
                    _skinner.PoseCrouchPanic(Time.time + npcId);
                    return;
                }
                if (Time.time < _aiOverrideUntil && _aiAction == "film_phone")
                {
                    Vector3 toT = _threatOrigin - transform.position;
                    toT.y = 0f;
                    if (toT.sqrMagnitude > 0.1f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toT), Time.deltaTime * 6f);
                    _skinner.PoseIdle(Time.time);
                    return;
                }

                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    if (!_agent.pathPending && _agent.remainingDistance < 1.2f)
                        PickFleeGoal(_threatOrigin);
                }
                _phase += Time.deltaTime * 13.5f;
                _skinner.PosePanicRun(_phase);
            }
            else
            {
                // Relaxed coastal stroll before chaos starts
                _phase += Time.deltaTime * 3.2f;
                float sway = Mathf.Sin(Time.time * 0.45f + npcId);
                transform.rotation = Quaternion.Euler(0f, _homeYaw + sway * 14f, 0f);
                _skinner.PoseWalk(_phase, 0.35f);
            }
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (IsDead)
            {
                _ragdoll?.ApplyImpulse(hitPoint, impulse * 0.4f);
                return;
            }
            _hp -= amount;
            bool willDie = _hp <= 0f;
            ViceVfxFactory.SpawnBloodMist(hitPoint, impulse.sqrMagnitude > 0.01f ? impulse.normalized : Vector3.up, willDie);
            ViceHUD.Instance?.TriggerHitMarker(willDie);
            TriggerImmediatePanic(PlayerController.Instance != null ? PlayerController.Instance.transform.position : hitPoint, "救命啊中弹了！！", false);

            if (willDie)
            {
                IsDead = true;
                IsPanicking = false;
                _bubble.Hide();
                ViceTelemetry.TotalKills++;
                _ragdoll.ActivateRagdoll(hitPoint, impulse);
                WantedDirector.Instance?.RegisterDestructionCrime(30);
            }
        }
    }
}
