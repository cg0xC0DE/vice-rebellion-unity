using UnityEngine;

namespace ViceRebellion
{
    public class FireHydrantProp : MonoBehaviour, IDamageable
    {
        public float maxHp = 40f;
        private float _hp;
        private bool _burst;
        private GameObject _geyserFx;

        private void Awake() => _hp = maxHp;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (_burst) return;
            _hp -= amount;
            ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(1f, 0.85f, 0.4f, 1f), 14);
            if (_hp > 0f) return;

            _burst = true;
            ViceTelemetry.HydrantsBurst++;
            Vector3 jetOrigin = transform.position + Vector3.up * 0.72f;
            _geyserFx = ViceVfxFactory.SpawnHydrantWaterGeyser(jetOrigin);
            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.hydrantWaterGeyser, jetOrigin, 0.90f, 0.96f, 1.04f, 65f);
            ViceAudioManager.Instance?.PlayVoice(null, "消防栓炸裂！街头冲天水柱！", 3.2f, false);

            // Launch any nearby loose rigidbodies upward in water column
            var cols = Physics.OverlapSphere(jetOrigin, 2.2f);
            foreach (var c in cols)
            {
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                    rb.AddForce(Vector3.up * 280f + Random.insideUnitSphere * 60f, ForceMode.Impulse);
            }

            CrowdPanicManager.Instance?.NotifyCombatEvent("hydrant_geyser", jetOrigin);
            WantedDirector.Instance?.RegisterDestructionCrime(18);
        }

        private void FixedUpdate()
        {
            if (!_burst) return;
            // Continuous upward geyser lift near hydrant
            var cols = Physics.OverlapCapsule(transform.position, transform.position + Vector3.up * 6.5f, 0.95f);
            foreach (var c in cols)
            {
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic && rb.mass < 250f)
                    rb.AddForce(Vector3.up * 16f, ForceMode.Acceleration);
            }
        }
    }
}
