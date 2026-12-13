using System.Collections.Generic;
using UnityEngine;

namespace ViceRebellion
{
    public class HumanoidAutoSkinner : MonoBehaviour
    {
        // Bone indices: 0=Pelvis, 1=Torso, 2=Head, 3=UpperArmL, 4=ForearmL, 5=UpperArmR, 6=ForearmR, 7=ThighL, 8=ShinL, 9=ThighR, 10=ShinR
        public Transform[] Bones { get; private set; }
        public Vector3[] RestLocalPos { get; private set; }
        public Quaternion[] RestLocalRot { get; private set; }
        public float CharacterHeight { get; private set; } = 1.72f;
        public bool IsRigged { get; private set; }
        public bool IsRagdolled { get; set; }

        public IReadOnlyList<SkinnedMeshRenderer> SkinnedMeshes => _skinnedMeshes;
        private readonly List<SkinnedMeshRenderer> _skinnedMeshes = new List<SkinnedMeshRenderer>();

        private static readonly string[] BoneNames =
        {
            "Bone_Pelvis", "Bone_Torso", "Bone_Head",
            "Bone_UpperArmL", "Bone_ForearmL", "Bone_UpperArmR", "Bone_ForearmR",
            "Bone_ThighL", "Bone_ShinL", "Bone_ThighR", "Bone_ShinR"
        };

        public void BuildSkeletonAndSkin()
        {
            if (IsRigged) return;

            // Detect pre-rigged Blender Armature (hero_trevor.glb) before procedural auto-skinning!
            var existing = new Transform[11];
            int foundCount = 0;
            foreach (var tf in GetComponentsInChildren<Transform>(true))
            {
                for (int b = 0; b < BoneNames.Length; b++)
                {
                    if (existing[b] == null && tf.name == BoneNames[b])
                    {
                        existing[b] = tf;
                        foundCount++;
                    }
                }
            }
            if (foundCount == 11)
            {
                Bones = existing;
                RestLocalPos = new Vector3[11];
                RestLocalRot = new Quaternion[11];
                for (int i = 0; i < 11; i++)
                {
                    RestLocalPos[i] = Bones[i].localPosition;
                    RestLocalRot[i] = Bones[i].localRotation;
                }
                Bounds totalB = new Bounds();
                bool gotB = false;
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    _skinnedMeshes.Add(smr);
                    if (!gotB) { totalB = smr.bounds; gotB = true; }
                    else totalB.Encapsulate(smr.bounds);
                }
                CharacterHeight = gotB ? Mathf.Max(1.55f, totalB.size.y) : 1.76f;
                IsRigged = true;
                return;
            }

            var mfs = GetComponentsInChildren<MeshFilter>(true);
            if (mfs.Length == 0) return;

            Bounds localBounds = new Bounds();
            bool hasBounds = false;
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                var verts = mf.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i += 4)
                {
                    Vector3 wp = mf.transform.TransformPoint(verts[i]);
                    Vector3 lp = transform.InverseTransformPoint(wp);
                    if (!hasBounds) { localBounds = new Bounds(lp, Vector3.zero); hasBounds = true; }
                    else localBounds.Encapsulate(lp);
                }
            }
            if (!hasBounds) return;

            float minY = localBounds.min.y;
            float h = Mathf.Max(1.1f, localBounds.size.y);
            CharacterHeight = h;
            float torsoHalfW = Mathf.Clamp(localBounds.extents.x * 0.52f, 0.16f, 0.21f);
            float shoulderX = torsoHalfW + 0.045f;
            float hipX = torsoHalfW * 0.52f;

            Bones = new Transform[11];
            RestLocalPos = new Vector3[11];
            RestLocalRot = new Quaternion[11];

            Transform MakeBone(int idx, string bname, Transform parent, Vector3 rootLocalPos)
            {
                var go = new GameObject(bname);
                go.transform.SetParent(parent, false);
                Vector3 pLocal = parent == transform ? rootLocalPos : (rootLocalPos - GetRootLocal(parent));
                go.transform.localPosition = pLocal;
                go.transform.localRotation = Quaternion.identity;
                Bones[idx] = go.transform;
                RestLocalPos[idx] = pLocal;
                RestLocalRot[idx] = Quaternion.identity;
                return go.transform;
            }

            Vector3 GetRootLocal(Transform t)
            {
                Vector3 acc = Vector3.zero;
                Transform cur = t;
                while (cur != null && cur != transform)
                {
                    acc += cur.localPosition;
                    cur = cur.parent;
                }
                return acc;
            }

            // Anatomical 11-bone hierarchy (10 articulated joints)
            var pelvis = MakeBone(0, "Bone_Pelvis", transform, new Vector3(0, minY + h * 0.51f, 0));
            var torso = MakeBone(1, "Bone_Torso", pelvis, new Vector3(0, minY + h * 0.67f, 0));
            MakeBone(2, "Bone_Head", torso, new Vector3(0, minY + h * 0.88f, 0));

            var uArmL = MakeBone(3, "Bone_UpperArmL", torso, new Vector3(-shoulderX, minY + h * 0.80f, 0));
            MakeBone(4, "Bone_ForearmL", uArmL, new Vector3(-shoulderX - 0.04f, minY + h * 0.64f, 0));

            var uArmR = MakeBone(5, "Bone_UpperArmR", torso, new Vector3(shoulderX, minY + h * 0.80f, 0));
            MakeBone(6, "Bone_ForearmR", uArmR, new Vector3(shoulderX + 0.04f, minY + h * 0.64f, 0));

            var thighL = MakeBone(7, "Bone_ThighL", pelvis, new Vector3(-hipX, minY + h * 0.47f, 0));
            MakeBone(8, "Bone_ShinL", thighL, new Vector3(-hipX, minY + h * 0.25f, 0));

            var thighR = MakeBone(9, "Bone_ThighR", pelvis, new Vector3(hipX, minY + h * 0.47f, 0));
            MakeBone(10, "Bone_ShinR", thighR, new Vector3(hipX, minY + h * 0.25f, 0));

            // Skin each mesh part onto our 11-bone skeleton
            foreach (var mf in mfs)
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                // Skip props/bubbles
                if (mf.gameObject.name.Contains("Bubble") || mf.gameObject.name.Contains("Minigun")) continue;

                Mesh src = mf.sharedMesh;
                Mesh meshCopy = Instantiate(src);
                Vector3[] verts = meshCopy.vertices;
                BoneWeight[] weights = new BoneWeight[verts.Length];

                string partName = mf.gameObject.name;
                int forcedBone = -1;
                if (partName.Contains("Cap") || partName.Contains("Lens") || partName.Contains("Shade") || partName.Contains("eyebrow") || partName.Contains("short") || partName.Contains("ponytail") || partName.Contains("high-poly") || partName.Contains("Earring") || partName.Contains("Stud"))
                    forcedBone = 2; // Head equipment & hair stay crisp
                else if (partName.Contains("Clipboard") || partName.Contains("Ledger") || partName.Contains("MODEL") || partName.Contains("CHORE") || partName.Contains("FOLD") || partName.Contains("Clip") || partName.Contains("0 / 10") || partName.Contains("Badge") || partName.Contains("chain") || partName.Contains("Memorial"))
                    forcedBone = 1; // Torso badges/clipboard never tear
                else if (partName.Contains("Belt") || partName.Contains("Pouch"))
                    forcedBone = 0; // Pelvis utility belt stays on waist

                float safeArmCut = Mathf.Max(0.205f, localBounds.extents.x * 0.78f);

                for (int i = 0; i < verts.Length; i++)
                {
                    if (forcedBone >= 0)
                    {
                        weights[i] = new BoneWeight { boneIndex0 = forcedBone, weight0 = 1f };
                        continue;
                    }

                    Vector3 wp = mf.transform.TransformPoint(verts[i]);
                    Vector3 lp = transform.InverseTransformPoint(wp);
                    float yn = (lp.y - minY) / h;
                    float ax = Mathf.Abs(lp.x);

                    BoneWeight bw = new BoneWeight();
                    if (yn >= 0.84f)
                    {
                        float t = Mathf.Clamp01((yn - 0.84f) / 0.035f);
                        float w0 = 0.30f + 0.70f * t;
                        bw.boneIndex0 = 2; bw.weight0 = w0;
                        bw.boneIndex1 = 1; bw.weight1 = 1f - w0;
                    }
                    else if ((yn >= 0.67f && ax > safeArmCut) || (yn >= 0.60f && lp.z > 0.24f && ax > 0.14f))
                    {
                        bool right = lp.x >= 0f;
                        int uIdx = right ? 5 : 3;
                        int fIdx = right ? 6 : 4;
                        if (lp.z > 0.24f && ax > 0.14f)
                        {
                            // Reaching forearms holding items cleanly bound to forearms
                            bw.boneIndex0 = fIdx; bw.weight0 = 0.78f;
                            bw.boneIndex1 = uIdx; bw.weight1 = 0.22f;
                        }
                        else
                        {
                            float shoulderBlend = Mathf.Clamp01((ax - safeArmCut) / 0.055f);
                            float w0 = 0.55f + 0.45f * shoulderBlend;
                            bw.boneIndex0 = uIdx; bw.weight0 = w0;
                            bw.boneIndex1 = 1; bw.weight1 = 1f - w0;
                        }
                    }
                    else if (yn >= 0.53f)
                    {
                        float t = Mathf.Clamp01((yn - 0.53f) / 0.07f);
                        float w0 = 0.45f + 0.55f * t;
                        bw.boneIndex0 = 1; bw.weight0 = w0;
                        bw.boneIndex1 = 0; bw.weight1 = 1f - w0;
                    }
                    else if (yn >= 0.455f)
                    {
                        bw.boneIndex0 = 0; bw.weight0 = 1f;
                    }
                    else
                    {
                        bool right = lp.x >= 0f;
                        int tIdx = right ? 9 : 7;
                        int sIdx = right ? 10 : 8;
                        if (yn >= 0.26f)
                        {
                            float hipBlend = Mathf.Clamp01((0.455f - yn) / 0.04f);
                            bw.boneIndex0 = tIdx; bw.weight0 = 0.65f + 0.35f * hipBlend;
                            bw.boneIndex1 = 0; bw.weight1 = 1f - bw.weight0;
                        }
                        else
                        {
                            float knee = Mathf.Clamp01((0.26f - yn) / 0.04f);
                            float w0 = 0.5f + 0.5f * knee;
                            bw.boneIndex0 = sIdx; bw.weight0 = w0;
                            bw.boneIndex1 = tIdx; bw.weight1 = 1f - w0;
                        }
                    }
                    // Guarantee exact unity weight normalization
                    float sum = bw.weight0 + bw.weight1;
                    if (sum > 0.0001f) { bw.weight0 /= sum; bw.weight1 /= sum; }
                    else { bw.boneIndex0 = 1; bw.weight0 = 1f; }
                    weights[i] = bw;
                }

                Matrix4x4[] bindPoses = new Matrix4x4[11];
                for (int b = 0; b < 11; b++)
                    bindPoses[b] = Bones[b].worldToLocalMatrix * mf.transform.localToWorldMatrix;

                meshCopy.boneWeights = weights;
                meshCopy.bindposes = bindPoses;

                var mats = mr.sharedMaterials;
                Destroy(mr);
                Destroy(mf);

                var smr = mf.gameObject.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = meshCopy;
                smr.sharedMaterials = mats;
                smr.bones = Bones;
                smr.rootBone = Bones[0];
                smr.updateWhenOffscreen = true;
                smr.quality = SkinQuality.Bone2;
                _skinnedMeshes.Add(smr);
            }

            IsRigged = true;
        }

        private void SetRot(int idx, Vector3 eulerDeg, float lerpSpeed = 12f)
        {
            if (Bones == null || idx < 0 || idx >= Bones.Length || Bones[idx] == null) return;
            Quaternion rest = (RestLocalRot != null && idx < RestLocalRot.Length) ? RestLocalRot[idx] : Quaternion.identity;
            Quaternion target = rest * Quaternion.Euler(eulerDeg);
            Bones[idx].localRotation = lerpSpeed >= 99f
                ? target
                : Quaternion.Slerp(Bones[idx].localRotation, target, Mathf.Clamp01(Time.deltaTime * lerpSpeed));
        }

        public void PoseIntroScratchHead(float t, float scratchWeight)
        {
            if (!IsRigged || IsRagdolled || Bones == null || Bones.Length < 11) return;
            float sw = Mathf.Clamp01(scratchWeight);
            Bones[0].localPosition = RestLocalPos[0];
            SetRot(0, Vector3.zero, 99f);
            SetRot(1, new Vector3(Mathf.Sin(t * 2f) * 1.1f, -2f * sw, 0f), 14f);
            SetRot(2, new Vector3(3f, -6f * sw, 4f * sw), 14f);
            SetRot(3, new Vector3(Mathf.Sin(t * 1.8f) * 1.5f, 0f, -2f), 14f);
            SetRot(4, new Vector3(-4f, 0f, 0f), 14f);

            // Analytic FromToRotation placing right hand squarely on right temple with gentle scratching oscillation
            Vector3 restUpperDir = Bones[6].localPosition.sqrMagnitude > 0.0001f ? Bones[6].localPosition.normalized : Vector3.down;
            Vector3 goalUpperDir = new Vector3(0.84f, 0.48f, 0.30f).normalized;
            Quaternion qUA = Quaternion.FromToRotation(restUpperDir, goalUpperDir);

            Vector3 actualElbow = Bones[5].localPosition + qUA * Bones[6].localPosition;
            Vector3 templeTarget = Bones[2].localPosition + new Vector3(0.11f, 0.085f + Mathf.Sin(t * 11f) * 0.025f, 0.015f + Mathf.Cos(t * 11f) * 0.015f);
            Vector3 restForeDir = new Vector3(0.05f, -0.98f, 0.16f).normalized;
            Vector3 curForeDir = qUA * restForeDir;
            Quaternion qFA_world = Quaternion.FromToRotation(curForeDir, (templeTarget - actualElbow).normalized);
            Quaternion qFA_local = Quaternion.Inverse(qUA) * qFA_world * qUA;

            Quaternion r5 = (RestLocalRot != null && 5 < RestLocalRot.Length) ? RestLocalRot[5] : Quaternion.identity;
            Quaternion r6 = (RestLocalRot != null && 6 < RestLocalRot.Length) ? RestLocalRot[6] : Quaternion.identity;
            Bones[5].localRotation = Quaternion.Slerp(Bones[5].localRotation, Quaternion.Slerp(r5, qUA * r5, sw), Mathf.Clamp01(Time.deltaTime * 14f));
            Bones[6].localRotation = Quaternion.Slerp(Bones[6].localRotation, Quaternion.Slerp(r6, qFA_local * r6, sw), Mathf.Clamp01(Time.deltaTime * 16f));

            for (int i = 7; i <= 10; i++) SetRot(i, Vector3.zero, 99f);
        }

        public void PoseIdle(float t)
        {
            if (!IsRigged || IsRagdolled) return;
            float sway = Mathf.Sin(t * 2.0f);
            SetRot(0, new Vector3(0, sway * 2f, 0));
            SetRot(1, new Vector3(sway * 1.5f, 0, 0));
            SetRot(2, new Vector3(Mathf.Sin(t * 1.1f) * 3f, Mathf.Sin(t * 0.8f) * 8f, 0));
            SetRot(3, new Vector3(0, 0, -4f));
            SetRot(4, new Vector3(-10f, 0, 0));
            SetRot(5, new Vector3(0, 0, 4f));
            SetRot(6, new Vector3(-10f, 0, 0));
            SetRot(7, Vector3.zero);
            SetRot(8, Vector3.zero);
            SetRot(9, Vector3.zero);
            SetRot(10, Vector3.zero);
        }

        public void PoseWalk(float phase, float strideScale = 1f)
        {
            if (!IsRigged || IsRagdolled) return;
            float s = Mathf.Sin(phase) * strideScale;
            SetRot(0, new Vector3(0, s * 4f, 0));
            SetRot(1, new Vector3(4f, -s * 4f, 0));
            SetRot(2, new Vector3(0, s * 3f, 0));
            SetRot(3, new Vector3(s * 24f, 0, -5f));
            SetRot(4, new Vector3(-14f - Mathf.Max(0f, -s) * 12f, 0, 0));
            SetRot(5, new Vector3(-s * 24f, 0, 5f));
            SetRot(6, new Vector3(-14f - Mathf.Max(0f, s) * 12f, 0, 0));
            SetRot(7, new Vector3(-s * 26f, 0, 0));
            SetRot(8, new Vector3(Mathf.Max(0f, -s) * 32f, 0, 0));
            SetRot(9, new Vector3(s * 26f, 0, 0));
            SetRot(10, new Vector3(Mathf.Max(0f, s) * 32f, 0, 0));
        }

        public void PosePanicRun(float phase)
        {
            if (!IsRigged || IsRagdolled) return;
            float s = Mathf.Sin(phase);
            SetRot(0, new Vector3(8f, s * 6f, 0), 20f);
            SetRot(1, new Vector3(14f, -s * 8f, 0), 20f);
            SetRot(2, new Vector3(-8f, Mathf.Sin(phase * 0.5f) * 14f, 0), 20f);
            // Natural frantic sprint pump (moderate angles preserve smooth shoulder skinning)
            SetRot(3, new Vector3(-28f + s * 22f, 0, -8f), 20f);
            SetRot(4, new Vector3(-22f, 0, 0), 20f);
            SetRot(5, new Vector3(-28f - s * 22f, 0, 8f), 20f);
            SetRot(6, new Vector3(-22f, 0, 0), 20f);
            SetRot(7, new Vector3(-s * 34f, 0, 0), 20f);
            SetRot(8, new Vector3(Mathf.Max(0f, -s) * 44f + 8f, 0, 0), 20f);
            SetRot(9, new Vector3(s * 34f, 0, 0), 20f);
            SetRot(10, new Vector3(Mathf.Max(0f, s) * 44f + 8f, 0, 0), 20f);
        }

        public void PoseCrouchPanic(float t)
        {
            if (!IsRigged || IsRagdolled) return;
            Bones[0].localPosition = Vector3.Lerp(Bones[0].localPosition, RestLocalPos[0] - new Vector3(0, 0.28f, 0), Time.deltaTime * 10f);
            SetRot(1, new Vector3(20f, Mathf.Sin(t * 5f) * 4f, 0));
            SetRot(2, new Vector3(14f, Mathf.Sin(t * 2f) * 10f, 0));
            SetRot(3, new Vector3(-26f, 8f, -8f));
            SetRot(4, new Vector3(-28f, 0, 0));
            SetRot(5, new Vector3(-26f, -8f, 8f));
            SetRot(6, new Vector3(-28f, 0, 0));
            SetRot(7, new Vector3(-58f, 0, 0));
            SetRot(8, new Vector3(72f, 0, 0));
            SetRot(9, new Vector3(-58f, 0, 0));
            SetRot(10, new Vector3(72f, 0, 0));
        }

        public void PoseWifeNagOr911(float t, bool calling911)
        {
            if (!IsRigged || IsRagdolled) return;
            SetRot(0, new Vector3(0, Mathf.Sin(t * 2.2f) * 4f, 0));
            SetRot(1, new Vector3(calling911 ? -5f : 3f, Mathf.Sin(t * 2.5f) * 6f, 0));
            SetRot(2, new Vector3(0, Mathf.Sin(t * 3.1f) * 10f, 0));
            if (calling911)
            {
                SetRot(3, new Vector3(-8f + Mathf.Sin(t * 5f) * 6f, 0, -6f));
                SetRot(4, new Vector3(-18f, 0, 0));
                SetRot(5, new Vector3(-24f, -8f, 6f));
                SetRot(6, new Vector3(-28f, 0, 0));
            }
            else
            {
                SetRot(3, new Vector3(-10f, 0, -6f));
                SetRot(4, new Vector3(-15f, 0, 0));
                SetRot(5, new Vector3(-16f + Mathf.Sin(t * 4f) * 10f, 0, 6f));
                SetRot(6, new Vector3(-15f, 0, 0));
            }
            SetRot(7, Vector3.zero); SetRot(8, Vector3.zero);
            SetRot(9, Vector3.zero); SetRot(10, Vector3.zero);
        }

        public void PoseCombatAim(float t, float stridePhase = 0f, bool moving = false)
        {
            if (!IsRigged || IsRagdolled) return;
            float s = moving ? Mathf.Sin(stridePhase) : 0f;
            SetRot(0, Vector3.zero);
            SetRot(1, new Vector3(5f, -6f, 0));
            SetRot(2, new Vector3(-3f, 6f, 0));
            SetRot(3, new Vector3(-22f, 6f, -4f));
            SetRot(4, new Vector3(-18f, 0, 0));
            SetRot(5, new Vector3(-24f, -6f, 4f));
            SetRot(6, new Vector3(-16f, 0, 0));
            SetRot(7, new Vector3(-s * 26f, 0, 0));
            SetRot(8, new Vector3(Mathf.Max(0f, -s) * 30f, 0, 0));
            SetRot(9, new Vector3(s * 26f, 0, 0));
            SetRot(10, new Vector3(Mathf.Max(0f, s) * 30f, 0, 0));
        }

        public void PoseCuffOverPlayer(float t)
        {
            if (!IsRigged || IsRagdolled) return;
            float breath = Mathf.Sin(t * 4f) * 2.0f;
            SetRot(0, new Vector3(10f, 0f, 0f), 99f);
            SetRot(1, new Vector3(18f + breath, -5f, 0f), 99f);
            SetRot(2, new Vector3(24f, 5f, 0f), 99f);
            SetRot(3, new Vector3(-14f, 4f, -5f), 99f);
            SetRot(4, new Vector3(-16f, 0f, 0f), 99f);
            SetRot(5, new Vector3(-18f, -4f, 5f), 99f);
            SetRot(6, new Vector3(-18f, 0f, 0f), 99f);
            SetRot(7, new Vector3(-10f, 0f, 0f), 99f);
            SetRot(8, new Vector3(12f, 0f, 0f), 99f);
            SetRot(9, new Vector3(8f, 0f, 0f), 99f);
            SetRot(10, new Vector3(4f, 0f, 0f), 99f);
        }

        public void PoseDriveSeat()
        {
            if (!IsRigged || IsRagdolled) return;
            Bones[0].localPosition = RestLocalPos[0] - new Vector3(0f, 0.34f, 0f);
            SetRot(0, Vector3.zero, 99f);
            SetRot(1, new Vector3(-4f, 0f, 0f), 99f);
            SetRot(2, new Vector3(-2f, 0f, 0f), 99f);
            SetRot(3, new Vector3(-36f, 8f, -8f), 99f);
            SetRot(4, new Vector3(-28f, 0f, 0f), 99f);
            SetRot(5, new Vector3(-36f, -8f, 8f), 99f);
            SetRot(6, new Vector3(-28f, 0f, 0f), 99f);
            SetRot(7, new Vector3(-68f, 0f, 0f), 99f);
            SetRot(8, new Vector3(76f, 0f, 0f), 99f);
            SetRot(9, new Vector3(-68f, 0f, 0f), 99f);
            SetRot(10, new Vector3(76f, 0f, 0f), 99f);
        }

        public void PoseNaturalStroll(float phase, float speed01, float headYawDeg, float headPitchDeg)
        {
            if (!IsRigged || IsRagdolled || Bones == null || Bones.Length < 11) return;
            float s = Mathf.Sin(phase) * Mathf.Clamp01(speed01);
            float c = Mathf.Cos(phase) * Mathf.Clamp01(speed01);
            Bones[0].localPosition = RestLocalPos[0] + new Vector3(c * 0.012f, Mathf.Abs(s) * 0.018f, 0f);
            SetRot(0, new Vector3(0f, s * 4.5f, c * 2.0f), 12f);
            SetRot(1, new Vector3(2.5f, -s * 5.0f, -c * 1.6f), 12f);
            SetRot(2, new Vector3(Mathf.Clamp(headPitchDeg, -22f, 22f), Mathf.Clamp(headYawDeg, -42f, 42f), 0f), 10f);
            SetRot(3, new Vector3(s * 16f, 0f, -4f), 12f);
            SetRot(4, new Vector3(-12f - Mathf.Max(0f, -s) * 10f, 0f, 0f), 12f);
            SetRot(5, new Vector3(-s * 16f, 0f, 4f), 12f);
            SetRot(6, new Vector3(-12f - Mathf.Max(0f, s) * 10f, 0f, 0f), 12f);
            SetRot(7, new Vector3(-s * 22f, 0f, 0f), 14f);
            SetRot(8, new Vector3(Mathf.Max(0f, -s) * 28f, 0f, 0f), 14f);
            SetRot(9, new Vector3(s * 22f, 0f, 0f), 14f);
            SetRot(10, new Vector3(Mathf.Max(0f, s) * 28f, 0f, 0f), 14f);
        }

        public void PoseFriendlyConverse(float t, float talkWeight, float headYawDeg, float headPitchDeg)
        {
            if (!IsRigged || IsRagdolled || Bones == null || Bones.Length < 11) return;
            float breath = Mathf.Sin(t * 1.7f);
            float g = Mathf.Clamp01(talkWeight);
            Bones[0].localPosition = Vector3.Lerp(Bones[0].localPosition, RestLocalPos[0], Time.deltaTime * 8f);
            SetRot(0, new Vector3(0f, breath * 2.0f, breath * 1.4f), 8f);
            SetRot(1, new Vector3(breath * 1.2f, -breath * 2.2f + g * Mathf.Sin(t * 2.8f) * 3f, 0f), 8f);
            float nod = g * Mathf.Sin(t * 4.4f) * 3.5f;
            SetRot(2, new Vector3(Mathf.Clamp(headPitchDeg + nod, -25f, 25f), Mathf.Clamp(headYawDeg, -46f, 46f), Mathf.Sin(t * 1.2f) * 2.5f), 10f);
            SetRot(3, new Vector3(-8f - g * 18f + g * Mathf.Sin(t * 3.6f) * 6f, 8f * g, -5f), 10f);
            SetRot(4, new Vector3(-14f - g * (28f + Mathf.Cos(t * 4.2f) * 10f), 0f, 0f), 10f);
            SetRot(5, new Vector3(-8f - g * 20f - g * Mathf.Cos(t * 3.1f) * 7f, -8f * g, 5f), 10f);
            SetRot(6, new Vector3(-14f - g * (30f + Mathf.Sin(t * 3.8f) * 12f), 0f, 0f), 10f);
            SetRot(7, new Vector3(-2f, 0f, -1.5f), 8f);
            SetRot(8, new Vector3(4f, 0f, 0f), 8f);
            SetRot(9, new Vector3(2f, 0f, 1.5f), 8f);
            SetRot(10, new Vector3(2f, 0f, 0f), 8f);
        }

        public void PoseWaveGreeting(float t, float waveWeight)
        {
            if (!IsRigged || IsRagdolled || Bones == null || Bones.Length < 11) return;
            float w = Mathf.Clamp01(waveWeight);
            PoseFriendlyConverse(t, 0.35f, 0f, -2f);
            SetRot(5, new Vector3(Mathf.Lerp(-8f, -112f, w), -10f * w, 14f * w), 14f);
            SetRot(6, new Vector3(Mathf.Lerp(-14f, -34f + Mathf.Sin(t * 9.5f) * 16f, w), 0f, 0f), 16f);
        }

        public void ResetToStanding()
        {
            if (!IsRigged || Bones == null) return;
            IsRagdolled = false;
            for (int i = 0; i < Bones.Length; i++)
            {
                if (Bones[i] != null)
                {
                    Bones[i].localPosition = RestLocalPos[i];
                    Bones[i].localRotation = (RestLocalRot != null && i < RestLocalRot.Length) ? RestLocalRot[i] : Quaternion.identity;
                }
            }
        }
    }
}
