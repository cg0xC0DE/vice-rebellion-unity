using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class RagdollController : MonoBehaviour
    {
        public bool IsActivated { get; private set; }
        private HumanoidAutoSkinner _skinner;
        private readonly List<Rigidbody> _rbs = new List<Rigidbody>();
        private readonly List<Collider> _cols = new List<Collider>();
        private readonly List<CharacterJoint> _joints = new List<CharacterJoint>();
        private float[] _initialRelAngles;

        public void ActivateRagdoll(Vector3 hitPoint, Vector3 impulse)
        {
            if (IsActivated)
            {
                ApplyImpulse(hitPoint, impulse * 0.55f);
                return;
            }

            _skinner = GetComponent<HumanoidAutoSkinner>();
            if (_skinner == null) _skinner = gameObject.AddComponent<HumanoidAutoSkinner>();
            if (!_skinner.IsRigged) _skinner.BuildSkeletonAndSkin();
            if (!_skinner.IsRigged || _skinner.Bones == null) return;

            IsActivated = true;
            _skinner.IsRagdolled = true;
            ViceTelemetry.RagdollActivations++;

            // Turn off root collider & NavMeshAgent so physics ragdoll falls & tumbles freely over curbs/cars
            var agent = GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            var rootRb = GetComponent<Rigidbody>();
            if (rootRb != null) { rootRb.isKinematic = true; }

            Transform[] b = _skinner.Bones;
            float h = _skinner.CharacterHeight;

            Rigidbody AddBonePhysics(int idx, float radius, float length, float mass, int dirAxis = 1)
            {
                var t = b[idx];
                var col = t.gameObject.AddComponent<CapsuleCollider>();
                col.radius = radius;
                col.height = length;
                col.direction = dirAxis; // 1 = Y
                _cols.Add(col);

                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.linearDamping = 0.28f;
                rb.angularDamping = 0.65f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                _rbs.Add(rb);
                return rb;
            }

            // Build full 10-segment multi-joint ragdoll (~78 kg realistic mass)
            var rbPelvis = AddBonePhysics(0, 0.14f, h * 0.16f, 16f);
            var rbTorso  = AddBonePhysics(1, 0.15f, h * 0.25f, 22f);
            var rbHead   = AddBonePhysics(2, 0.105f, h * 0.13f, 6f);
            var rbUaL    = AddBonePhysics(3, 0.055f, h * 0.16f, 3.5f);
            var rbFaL    = AddBonePhysics(4, 0.045f, h * 0.15f, 2.5f);
            var rbUaR    = AddBonePhysics(5, 0.055f, h * 0.16f, 3.5f);
            var rbFaR    = AddBonePhysics(6, 0.045f, h * 0.15f, 2.5f);
            var rbThL    = AddBonePhysics(7, 0.075f, h * 0.22f, 6.5f);
            var rbShL    = AddBonePhysics(8, 0.058f, h * 0.22f, 4.5f);
            var rbThR    = AddBonePhysics(9, 0.075f, h * 0.22f, 6.5f);
            var rbShR    = AddBonePhysics(10, 0.058f, h * 0.22f, 4.5f);

            // Ignore self-collisions across ragdoll limbs so joints articulate cleanly without fighting
            for (int i = 0; i < _cols.Count; i++)
                for (int j = i + 1; j < _cols.Count; j++)
                    Physics.IgnoreCollision(_cols[i], _cols[j], true);

            void LinkJoint(Rigidbody child, Rigidbody parent, float swingLimit, float lowTwist, float highTwist)
            {
                var jnt = child.gameObject.AddComponent<CharacterJoint>();
                jnt.connectedBody = parent;
                jnt.enableProjection = true;
                jnt.projectionDistance = 0.05f;
                jnt.swing1Limit = new SoftJointLimit { limit = swingLimit };
                jnt.swing2Limit = new SoftJointLimit { limit = swingLimit * 0.7f };
                jnt.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
                jnt.highTwistLimit = new SoftJointLimit { limit = highTwist };
                _joints.Add(jnt);
            }

            LinkJoint(rbTorso, rbPelvis, 28f, -14f, 14f);
            LinkJoint(rbHead, rbTorso, 30f, -18f, 18f);
            LinkJoint(rbUaL, rbTorso, 36f, -18f, 18f);
            LinkJoint(rbFaL, rbUaL, 14f, -55f, 6f);
            LinkJoint(rbUaR, rbTorso, 36f, -18f, 18f);
            LinkJoint(rbFaR, rbUaR, 14f, -55f, 6f);
            LinkJoint(rbThL, rbPelvis, 48f, -18f, 45f);
            LinkJoint(rbShL, rbThL, 14f, -85f, 6f);
            LinkJoint(rbThR, rbPelvis, 48f, -18f, 45f);
            LinkJoint(rbShR, rbThR, 14f, -85f, 6f);

            _initialRelAngles = new float[_joints.Count];
            for (int i = 0; i < _joints.Count; i++)
                _initialRelAngles[i] = Quaternion.Angle(_joints[i].transform.rotation, _joints[i].connectedBody.transform.rotation);

            ApplyImpulse(hitPoint, impulse);
        }

        public void ApplyImpulse(Vector3 hitPoint, Vector3 impulse)
        {
            if (_rbs.Count == 0) return;
            Rigidbody closest = _rbs[0];
            float best = float.MaxValue;
            foreach (var rb in _rbs)
            {
                if (rb == null) continue;
                float d = (rb.worldCenterOfMass - hitPoint).sqrMagnitude;
                if (d < best) { best = d; closest = rb; }
            }
            Vector3 clamped = Vector3.ClampMagnitude(impulse, 720f);
            closest.AddForceAtPosition(clamped, hitPoint, ForceMode.Impulse);
            // Also nudge pelvis + torso slightly so whole body reacts immediately
            _rbs[0].AddForce(clamped * 0.45f + Vector3.up * 45f, ForceMode.Impulse);
            closest.AddTorque(UnityEngine.Random.onUnitSphere * 24f, ForceMode.Impulse);
        }

        private void FixedUpdate()
        {
            if (!IsActivated || _joints.Count == 0) return;
            float maxDefl = GetMaxJointDeflectionDeg();
            if (maxDefl > ViceTelemetry.MaxRagdollJointDeg)
                ViceTelemetry.MaxRagdollJointDeg = maxDefl;
        }

        public float GetMaxJointDeflectionDeg()
        {
            float maxDefl = 0f;
            for (int i = 0; i < _joints.Count; i++)
            {
                var j = _joints[i];
                if (j == null || j.connectedBody == null) continue;
                float angle = Quaternion.Angle(j.transform.rotation, j.connectedBody.transform.rotation);
                float delta = Mathf.Abs(angle - _initialRelAngles[i]);
                if (delta > maxDefl) maxDefl = delta;
            }
            return maxDefl;
        }
    }
}
