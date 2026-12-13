using UnityEngine;

namespace ViceRebellion
{
    public class DestructibleVehicle : MonoBehaviour, IDamageable
    {
        public enum VehicleRole { ParkedCar, PoliceCruiser, SwatVan, HeroMuscle }

        public VehicleRole role = VehicleRole.ParkedCar;
        public float maxHp = 260f;
        public float explosionRadius = 11.5f;
        public float explosionDamage = 240f;

        // SWAT Van Early-Wipeout support
        public bool hasDisembarked = false;
        public int onboardSwatCount = 4;
        public System.Action<Vector3> onEarlySwatWipeoutSpawnRagdolls;

        public float CurrentHp { get; private set; }
        public bool IsExploded { get; private set; }

        private bool _smokeSpawned;
        private bool _fireSpawned;
        private bool _glassShattered;
        private Rigidbody _rb;

        private void Awake()
        {
            CurrentHp = maxHp;
            _rb = GetComponent<Rigidbody>();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (IsExploded) return;
            CurrentHp -= amount;

            ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(1f, 0.78f, 0.30f, 1f), 14);
            WantedDirector.Instance?.TriggerInstantAlert(transform.position);

            if (!_glassShattered && CurrentHp <= maxHp * 0.75f)
            {
                _glassShattered = true;
                ViceVfxFactory.SpawnGlassShatter(transform.position + Vector3.up * 1.15f, Vector3.up);
                ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.glassShatterV3 ?? ViceAudioManager.Instance.glassShatter, transform.position, 0.75f);
            }

            if (!_smokeSpawned && CurrentHp <= maxHp * 0.55f)
            {
                _smokeSpawned = true;
                ViceVfxFactory.SpawnVehicleSmokeAndFire(transform, false);
            }

            if (!_fireSpawned && CurrentHp <= maxHp * 0.28f)
            {
                _fireSpawned = true;
                ViceVfxFactory.SpawnVehicleSmokeAndFire(transform, true);
            }

            if (CurrentHp <= 0f)
            {
                Explode(source);
            }
        }

        public void Explode(string source = "minigun")
        {
            if (IsExploded) return;
            IsExploded = true;
            ViceTelemetry.VehiclesExploded++;

            Vector3 p = transform.position;
            ViceVfxFactory.SpawnMassiveExplosion(p, role == VehicleRole.SwatVan ? 1.35f : 1.05f);
            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.carExplosionHeavy ?? ViceAudioManager.Instance.explosionBoom, p, 0.96f, 0.92f, 1.03f, 95f);

            // Turn off vehicle sirens/headlights & char hull materials
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var au in GetComponentsInChildren<AudioSource>()) au.Stop();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("baseColorFactor"))
                        m.SetColor("baseColorFactor", m.GetColor("baseColorFactor") * 0.11f);
                    if (m.HasProperty("_BaseColor"))
                        m.SetColor("_BaseColor", m.GetColor("_BaseColor") * 0.14f);
                    if (m.HasProperty("_Color"))
                        m.SetColor("_Color", m.GetColor("_Color") * 0.14f);
                    if (m.HasProperty("emissiveFactor"))
                        m.SetColor("emissiveFactor", Color.black);
                    if (m.HasProperty("_EmissionColor"))
                        m.SetColor("_EmissionColor", Color.black);
                }
            }

            // Launch vehicle carcass moderately upward so it lands & burns on the asphalt!
            if (_rb == null) _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = role == VehicleRole.SwatVan ? 2400f : 1400f;
            _rb.linearDamping = 0.65f;
            _rb.angularDamping = 1.40f;
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.AddForce(Vector3.up * (_rb.mass * 1.35f) + Random.insideUnitSphere * (_rb.mass * 0.45f), ForceMode.Impulse);
            _rb.AddTorque(new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.4f, 0.4f), Random.Range(-0.9f, 0.9f)) * _rb.mass, ForceMode.Impulse);

            // Check Early SWAT Van Wipeout before disembark!!
            if (role == VehicleRole.SwatVan && !hasDisembarked)
            {
                ViceTelemetry.EarlySwatWipeouts++;
                onEarlySwatWipeoutSpawnRagdolls?.Invoke(p);
                ViceAudioManager.Instance?.PlayVoice(
                    ViceAudioManager.Instance.voTrevorWipeout,
                    "老崔：哈哈哈！门还没开就全送你们上天！", 4.2f, true);
                ViceHUD.Instance?.ShowBanner("端锅团灭！下车前全歼 SWAT！", new Color(1f, 0.35f, 0.10f), 4.0f);
                CrowdPanicManager.Instance?.NotifyCombatEvent("swat_van_early_wipeout", p);
                WantedDirector.Instance?.EscalateToMinimumStars(4);
            }
            else
            {
                CrowdPanicManager.Instance?.NotifyCombatEvent("car_explosion", p);
                WantedDirector.Instance?.RegisterDestructionCrime(35);
            }

            // Blast wave hits all nearby enemies, pedestrians, props & chain-reacts adjacent vehicles!
            var hits = Physics.OverlapSphere(p, explosionRadius);
            foreach (var col in hits)
            {
                if (col.transform.IsChildOf(transform)) continue;
                Vector3 dir = (col.bounds.center - p);
                float dist = Mathf.Max(0.8f, dir.magnitude);
                float falloff = Mathf.Clamp01(1f - dist / explosionRadius);
                Vector3 imp = (dir.normalized + Vector3.up * 0.75f) * (580f * falloff);

                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg != null && (object)dmg != this)
                {
                    if (dmg is DestructibleVehicle && dist > 9.5f) continue;
                    dmg.TakeDamage(explosionDamage * falloff, col.bounds.center, imp, "explosion");
                }
                else if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic)
                {
                    col.attachedRigidbody.AddForce(imp, ForceMode.Impulse);
                }
            }
        }
    }
}
