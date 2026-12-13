using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class EnemyCombatAI : MonoBehaviour, IDamageable
    {
        public enum EnemyKind { Cop, Swat, Drone }

        public EnemyKind kind = EnemyKind.Cop;
        public float maxHp = 75f;
        public float shootDamage = 8f;
        public float shootCooldown = 0.85f;
        public float preferredRange = 16f;

        public GameObject medkitPrefabTemplate;
        public GameObject armorPrefabTemplate;

        public bool IsDead { get; private set; }

        private float _hp;
        private float _nextShotTime;
        private float _phase;
        private float _nextRepositionTime;
        private float _pauseMoveUntil;
        private float _strafeSign = 1f;
        private HumanoidAutoSkinner _skinner;
        private RagdollController _ragdoll;
        private NavMeshAgent _agent;
        private Light _droneLight;

        private void Awake()
        {
            _hp = maxHp;
            _nextShotTime = Time.time + Random.Range(0.7f, 1.5f);
            _phase = Random.Range(0f, 6.28f);
            _strafeSign = Random.value < 0.5f ? 1f : -1f;
            _nextRepositionTime = Time.time + Random.Range(0.4f, 1.4f);

            if (kind != EnemyKind.Drone)
            {
                _skinner = GetComponent<HumanoidAutoSkinner>() ?? gameObject.AddComponent<HumanoidAutoSkinner>();
                _skinner.BuildSkeletonAndSkin();
                _ragdoll = GetComponent<RagdollController>() ?? gameObject.AddComponent<RagdollController>();

                if (GetComponent<Collider>() == null)
                {
                    var cap = gameObject.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 0.90f, 0f);
                    cap.radius = 0.30f;
                    cap.height = 1.78f;
                }

                _agent = GetComponent<NavMeshAgent>() ?? gameObject.AddComponent<NavMeshAgent>();
                _agent.speed = kind == EnemyKind.Swat ? 4.3f : 4.6f;
                _agent.angularSpeed = 480f;
                _agent.stoppingDistance = preferredRange * 0.72f;
                _agent.radius = 0.34f;
                _agent.height = 1.78f;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }
            else
            {
                if (GetComponent<Collider>() == null)
                {
                    var sc = gameObject.AddComponent<SphereCollider>();
                    sc.radius = 0.55f;
                }
                var lgo = new GameObject("DroneSpot");
                lgo.transform.SetParent(transform, false);
                lgo.transform.localPosition = new Vector3(0f, -0.25f, 0f);
                _droneLight = lgo.AddComponent<Light>();
                _droneLight.type = LightType.Point;
                _droneLight.color = new Color(1f, 0.18f, 0.25f);
                _droneLight.range = 10f;
                _droneLight.intensity = 5f;
            }
        }

        private void Update()
        {
            if (IsDead) return;
            var pc = PlayerController.Instance;
            if (pc == null || !pc.InCombatSandbox) return;
            var vitals = pc.GetComponent<PlayerVitals>();
            if (vitals != null && vitals.IsDead) return;

            Vector3 targetPos = pc.GetBodyCenter();
            Vector3 flatDelta = targetPos - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;

            if (kind == EnemyKind.Drone)
            {
                Vector3 orbitOffset = new Vector3(Mathf.Cos(Time.time * 0.9f + _phase) * 9f, 3.8f + Mathf.Sin(Time.time * 2.2f + _phase) * 0.55f, Mathf.Sin(Time.time * 0.9f + _phase) * 9f);
                Vector3 goal = new Vector3(targetPos.x, 0f, targetPos.z) + orbitOffset;
                transform.position = Vector3.Lerp(transform.position, goal, Time.deltaTime * 2.4f);
                if (flatDelta.sqrMagnitude > 0.1f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(targetPos - transform.position), Time.deltaTime * 6f);

                if (Time.time >= _nextShotTime && dist < 34f)
                {
                    _nextShotTime = Time.time + shootCooldown;
                    FireAtPlayer(targetPos, vitals, new Color(1f, 0.24f, 0.24f, 1f));
                }
                return;
            }

            // Face Trevor cleanly
            if (flatDelta.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDelta.normalized), Time.deltaTime * 8f);

            // Active tactical combat maneuvering (flank, strafe, advance & backpedal!)
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                Vector3 fwdFlat = flatDelta.sqrMagnitude > 0.01f ? flatDelta.normalized : Vector3.forward;
                Vector3 rightFlat = new Vector3(fwdFlat.z, 0f, -fwdFlat.x);
                _agent.speed = kind == EnemyKind.Swat ? (dist > 22f ? 5.2f : 4.2f) : (dist > 22f ? 5.5f : 4.6f);

                bool arrived = !_agent.pathPending && _agent.hasPath && _agent.remainingDistance < 1.3f;
                if (arrived && Time.time > _pauseMoveUntil)
                    _pauseMoveUntil = Time.time + 0.55f;

                if (Time.time >= _nextRepositionTime || (arrived && Time.time >= _pauseMoveUntil))
                {
                    if (Random.value < 0.65f) _strafeSign = -_strafeSign;
                    _nextRepositionTime = Time.time + Random.Range(1.8f, 3.2f);

                    Vector3 goal;
                    if (dist > 22f)
                        goal = targetPos + rightFlat * (_strafeSign * Random.Range(3.5f, 5.5f));
                    else if (dist < 7.5f)
                        goal = transform.position - fwdFlat * Random.Range(5.5f, 8.0f) + rightFlat * (_strafeSign * Random.Range(4.0f, 6.5f));
                    else
                        goal = targetPos - fwdFlat * Random.Range(9.5f, 15.5f) + rightFlat * (_strafeSign * Random.Range(5.0f, 9.5f));

                    goal.x = Mathf.Clamp(goal.x, -15.5f, 9.8f);
                    goal.z = Mathf.Clamp(goal.z, -162f, 162f);
                    if (NavMesh.SamplePosition(goal, out NavMeshHit navHit, 5.5f, NavMesh.AllAreas))
                        _agent.SetDestination(navHit.position);
                }
            }

            bool moving = _agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.18f;
            if (moving) _phase += Time.deltaTime * 10.5f;
            _skinner?.PoseCombatAim(Time.time, _phase, moving);

            if (Time.time >= _nextShotTime && dist < 38f)
            {
                _nextShotTime = Time.time + shootCooldown * Random.Range(0.85f, 1.25f);
                FireAtPlayer(targetPos, vitals, new Color(1f, 0.76f, 0.25f, 1f));
            }
        }

        private void FireAtPlayer(Vector3 targetPos, PlayerVitals vitals, Color tracerCol)
        {
            Vector3 muzzle = transform.position + (kind == EnemyKind.Drone ? Vector3.zero : Vector3.up * 1.38f + transform.forward * 0.35f);
            Vector3 aimPoint = targetPos + Random.insideUnitSphere * (kind == EnemyKind.Swat ? 0.65f : 0.95f);
            Vector3 dir = (aimPoint - muzzle).normalized;

            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.carbineShot, muzzle, 0.55f, 0.92f, 1.08f, 45f);
            if (Physics.Raycast(muzzle, dir, out RaycastHit hit, 45f))
            {
                ViceVfxFactory.SpawnTracer(muzzle, hit.point, tracerCol, 0.045f, 0.08f);
                if (hit.collider.GetComponentInParent<PlayerController>() != null && vitals != null)
                {
                    vitals.ApplyEnemyDamage(shootDamage, muzzle);
                    ViceVfxFactory.SpawnBloodMist(hit.point, -dir, false);
                }
                else
                {
                    ViceVfxFactory.SpawnImpactSparks(hit.point, hit.normal, tracerCol, 8);
                }
            }
            else
            {
                ViceVfxFactory.SpawnTracer(muzzle, muzzle + dir * 32f, tracerCol, 0.045f, 0.08f);
            }
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (IsDead)
            {
                _ragdoll?.ApplyImpulse(hitPoint, impulse * 0.45f);
                return;
            }
            _hp -= amount;
            bool willDie = _hp <= 0f;
            if (kind == EnemyKind.Drone)
                ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(0.4f, 0.85f, 1f), 16);
            else
                ViceVfxFactory.SpawnBloodMist(hitPoint, impulse.sqrMagnitude > 0.01f ? impulse.normalized : Vector3.up, willDie);

            ViceHUD.Instance?.TriggerHitMarker(willDie);
            if (willDie) Die(hitPoint, impulse);
        }

        public void Die(Vector3 hitPoint, Vector3 impulse)
        {
            if (IsDead) return;
            IsDead = true;
            ViceTelemetry.TotalKills++;

            if (kind == EnemyKind.Drone)
            {
                ViceTelemetry.DronesDestroyed++;
                ViceVfxFactory.SpawnMassiveExplosion(transform.position, 0.58f);
                ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.droneCrash, transform.position, 0.90f);
                Destroy(gameObject, 0.1f);
                WantedDirector.Instance?.OnUnitEliminated(kind);
                return;
            }

            if (kind == EnemyKind.Cop) ViceTelemetry.CopsKilled++;
            else if (kind == EnemyKind.Swat)
            {
                ViceTelemetry.SwatKilled++;
                ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.voSwatDown, transform.position, 0.78f);
            }

            _ragdoll?.ActivateRagdoll(hitPoint, impulse);
            MaybeDropPickup();
            WantedDirector.Instance?.OnUnitEliminated(kind);
        }

        private void MaybeDropPickup()
        {
            float chance = kind == EnemyKind.Swat ? 0.80f : 0.55f;
            if (Random.value > chance) return;
            bool spawnArmor = (kind == EnemyKind.Swat && armorPrefabTemplate != null && Random.value < 0.55f);
            GameObject tmpl = spawnArmor ? armorPrefabTemplate : medkitPrefabTemplate;
            if (tmpl == null) return;

            var drop = Instantiate(tmpl, new Vector3(transform.position.x, 0.16f, transform.position.z), Quaternion.identity);
            drop.transform.localScale = Vector3.one * 0.55f;
            drop.SetActive(true);
            var pi = drop.GetComponent<PickupItem>() ?? drop.AddComponent<PickupItem>();
            pi.kind = spawnArmor ? PickupItem.Kind.Armor : PickupItem.Kind.Medkit;
            pi.amount = spawnArmor ? 50f : 40f;
        }
    }
}
