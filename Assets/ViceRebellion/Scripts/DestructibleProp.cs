using UnityEngine;

namespace ViceRebellion
{
    public class DestructibleProp : MonoBehaviour, IDamageable
    {
        public enum PropKind { General, Glass, Metal, Wood, VendingMachine, TV, Laundry }

        public PropKind kind = PropKind.General;
        public float maxHp = 45f;
        public bool wakePhysicsOnHit = true;
        public bool smashable = false;

        private float _hp;
        private Rigidbody _rb;
        private bool _smashed;

        private void Awake()
        {
            _hp = maxHp;
            _rb = GetComponent<Rigidbody>();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (_smashed) return;
            _hp -= amount;

            if (wakePhysicsOnHit && _rb != null)
            {
                if (_rb.isKinematic) _rb.isKinematic = false;
                _rb.AddForceAtPosition(Vector3.ClampMagnitude(impulse, 420f) + Vector3.up * 55f, hitPoint, ForceMode.Impulse);
                _rb.AddTorque(Random.onUnitSphere * 18f, ForceMode.Impulse);
            }

            if (kind == PropKind.Glass || kind == PropKind.TV)
                ViceVfxFactory.SpawnGlassShatter(hitPoint, Vector3.up);
            else if (kind == PropKind.VendingMachine || kind == PropKind.Metal)
                ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(0.55f, 0.9f, 1f, 1f), 22);
            else
                ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(1f, 0.72f, 0.28f, 1f), 10);

            if (kind == PropKind.VendingMachine && Random.value < 0.75f)
                SpawnPopSodaCan(hitPoint);

            if (_hp <= 0f)
            {
                _smashed = true;
                ViceTelemetry.PropsSmashed++;
                if (kind == PropKind.Glass || kind == PropKind.TV)
                {
                    ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.glassShatterV3 ?? ViceAudioManager.Instance.glassShatter, hitPoint, 0.8f);
                    ViceVfxFactory.SpawnGlassShatter(transform.position, Vector3.up);
                }
                else if (kind == PropKind.VendingMachine)
                {
                    ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.neonSparkZap, hitPoint, 0.75f);
                    for (int i = 0; i < 6; i++) SpawnPopSodaCan(transform.position + Vector3.up * 0.9f);
                }
                if (smashable) gameObject.SetActive(false);
            }
        }

        private void SpawnPopSodaCan(Vector3 pos)
        {
            var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            can.name = "VendingSodaCan";
            can.transform.position = pos + Vector3.up * 0.2f;
            can.transform.localScale = new Vector3(0.08f, 0.08f, 0.08f);
            var mr = can.GetComponent<Renderer>();
            var resLit = Resources.Load<Material>("ViceMaterials/Mat_URPLit");
            mr.material = resLit != null
                ? new Material(resLit)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default"));
            mr.material.color = Random.value < 0.5f ? new Color(0.1f, 0.85f, 1f) : new Color(1f, 0.25f, 0.55f);
            var rb = can.AddComponent<Rigidbody>();
            rb.mass = 0.35f;
            rb.AddForce((transform.forward * -1f + Random.insideUnitSphere * 0.6f + Vector3.up * 0.9f) * 5.2f, ForceMode.Impulse);
            Destroy(can, 8f);
        }
    }
}
