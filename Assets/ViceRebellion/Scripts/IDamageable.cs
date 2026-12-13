using UnityEngine;

namespace ViceRebellion
{
    public interface IDamageable
    {
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun");
    }
}
