using UnityEngine;

namespace ViceRebellion
{
    public class PickupItem : MonoBehaviour
    {
        public enum Kind { Medkit, Armor }
        public Kind kind = Kind.Medkit;
        public float amount = 45f;
        private Vector3 _basePos;

        private void Start()
        {
            _basePos = transform.position;
        }

        private void Update()
        {
            transform.Rotate(0f, 95f * Time.deltaTime, 0f, Space.World);
            transform.position = _basePos + Vector3.up * (0.14f + Mathf.Sin(Time.time * 3.2f) * 0.08f);

            var pc = PlayerController.Instance;
            if (pc == null) return;
            var vitals = pc.GetComponent<PlayerVitals>();
            if (vitals == null || vitals.IsDead) return;

            if (Vector3.Distance(transform.position, pc.GetBodyCenter()) < 2.1f)
            {
                bool used = kind == Kind.Medkit ? vitals.Heal(amount) : vitals.AddArmor(amount);
                if (used)
                {
                    ViceAudioManager.Instance?.Play2D(ViceAudioManager.Instance.pickupMedkitArmor, 0.85f);
                    ViceHUD.Instance?.ShowToast(kind == Kind.Medkit ? $"+{(int)amount} 生命急救包" : $"+{(int)amount} SWAT 战术护甲",
                        kind == Kind.Medkit ? new Color(0.25f, 1f, 0.45f) : new Color(0.25f, 0.78f, 1f));
                    Destroy(gameObject);
                }
            }
        }
    }
}
