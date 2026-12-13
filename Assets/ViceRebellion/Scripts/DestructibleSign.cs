using UnityEngine;

namespace ViceRebellion
{
    public class DestructibleSign : MonoBehaviour, IDamageable
    {
        public float maxHp = 65f;
        public bool isStreetLamp = false;
        private float _hp;
        private bool _fallen;

        private void Awake() => _hp = maxHp;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (_fallen) return;
            _hp -= amount;
            ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(0.35f, 0.92f, 1f, 1f), 24);
            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.neonSparkZap, hitPoint, 0.78f);

            if (_hp <= 0f)
            {
                _fallen = true;
                ViceTelemetry.SignsFallen++;
                ViceVfxFactory.SpawnGlassShatter(transform.position, Vector3.down);
                ViceVfxFactory.SpawnImpactSparks(transform.position, Vector3.down, new Color(1f, 0.4f, 0.85f, 1f), 36);
                ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.glassShatterV3 ?? ViceAudioManager.Instance.neonSparkZap, transform.position, 0.85f);

                // Kill emissive lights on fallen neon/lamp
                foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    foreach (var mat in r.materials)
                    {
                        if (mat.HasProperty("_EmissionColor"))
                            mat.SetColor("_EmissionColor", Color.black);
                    }
                }

                // Detach from any mounting parent and drop with heavy rigidbody physics!
                transform.SetParent(null, true);
                var rb = GetComponent<Rigidbody>();
                if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
                rb.mass = isStreetLamp ? 85f : 55f;
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.AddForceAtPosition(Vector3.ClampMagnitude(impulse, 380f) + Vector3.up * 90f, hitPoint, ForceMode.Impulse);
                rb.AddTorque(new Vector3(Random.Range(-6f, 6f), Random.Range(-4f, 4f), Random.Range(-6f, 6f)), ForceMode.Impulse);

                CrowdPanicManager.Instance?.NotifyCombatEvent("neon_sign_fall", transform.position);
                WantedDirector.Instance?.RegisterDestructionCrime(isStreetLamp ? 20 : 25);
            }
        }
    }
}
