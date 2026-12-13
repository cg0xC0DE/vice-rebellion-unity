using UnityEngine;

namespace ViceRebellion
{
    public class AttackChopperAI : MonoBehaviour, IDamageable
    {
        public float maxHp = 520f;
        public float autocannonDamage = 6.5f;
        public float CurrentHp { get; private set; }
        public bool IsCrashing { get; private set; }
        public bool IsDestroyed { get; private set; }

        private Transform _mainRotor;
        private Transform _tailRotor;
        private Transform _searchPivot;
        private Transform _cannonL;
        private Transform _cannonR;
        private GameObject _beamCone;
        private Light _searchLight;
        private AudioSource _rotorAudio;

        private float _orbitAngle;
        private float _nextSalvoTime;
        private bool _smokeActive;
        private Vector3 _crashVelocity;
        private float _crashSpinY = 260f;

        private void Awake()
        {
            CurrentHp = maxHp;
            _mainRotor = transform.Find("MainRotor");
            _tailRotor = transform.Find("TailRotor");
            _searchPivot = transform.Find("SearchlightPivot");
            _cannonL = transform.Find("AutocannonL");
            _cannonR = transform.Find("AutocannonR");

            if (GetComponent<Collider>() == null)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(3.4f, 2.8f, 8.6f);
            }

            // Volumetric searchlight cone + intense SpotLight
            var sOrigin = _searchPivot != null ? _searchPivot : transform;
            var spotGo = new GameObject("ChopperSearchSpot");
            spotGo.transform.SetParent(sOrigin, false);
            _searchLight = spotGo.AddComponent<Light>();
            _searchLight.type = LightType.Spot;
            _searchLight.color = new Color(0.84f, 0.94f, 1f);
            _searchLight.range = 65f;
            _searchLight.spotAngle = 38f;
            _searchLight.intensity = 180f;

            BuildSearchlightCone(spotGo.transform);

            if (ViceAudioManager.Instance != null && ViceAudioManager.Instance.heliRotorLoop != null)
            {
                _rotorAudio = gameObject.AddComponent<AudioSource>();
                _rotorAudio.clip = ViceAudioManager.Instance.heliRotorLoop;
                _rotorAudio.loop = true;
                _rotorAudio.spatialBlend = 0.85f;
                _rotorAudio.maxDistance = 120f;
                _rotorAudio.volume = 0.55f;
                if (!ViceAudioManager.Instance.IsMutedForQA) _rotorAudio.Play();
            }

            _nextSalvoTime = Time.time + 3.5f;
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voPoliceChopperRadio,
                "空中一号：已锁定目标，高能机炮开火许可！", 4.2f, true);
            CrowdPanicManager.Instance?.NotifyCombatEvent("chopper_inbound", transform.position);
        }

        private void BuildSearchlightCone(Transform parent)
        {
            _beamCone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _beamCone.name = "VolumetricSearchCone";
            Destroy(_beamCone.GetComponent<Collider>());
            _beamCone.transform.SetParent(parent, false);
            _beamCone.transform.localPosition = new Vector3(0f, -0.4f, 12.5f);
            _beamCone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _beamCone.transform.localScale = new Vector3(2.8f, 11.5f, 2.8f);
            var resBeam = Resources.Load<Material>("ViceMaterials/Mat_VolumetricBeam");
            var mat = resBeam != null
                ? new Material(resBeam)
                : new Material(Shader.Find("ViceRebellion/VolumetricBeam") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            mat.SetColor("_BeamColor", new Color(0.75f, 0.90f, 1f, 0.14f));
            _beamCone.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void Update()
        {
            if (IsDestroyed) return;

            if (_mainRotor != null) _mainRotor.Rotate(0f, 1450f * Time.deltaTime, 0f, Space.Self);
            if (_tailRotor != null && !IsCrashing) _tailRotor.Rotate(2400f * Time.deltaTime, 0f, 0f, Space.Self);

            if (IsCrashing)
            {
                _crashVelocity += Physics.gravity * 0.72f * Time.deltaTime;
                transform.position += _crashVelocity * Time.deltaTime;
                transform.Rotate(18f * Time.deltaTime, _crashSpinY * Time.deltaTime, 32f * Time.deltaTime, Space.Self);
                if (transform.position.y <= 0.8f)
                    FinalImpactExplosion();
                return;
            }

            var pc = PlayerController.Instance;
            Vector3 focus = pc != null ? pc.GetBodyCenter() : new Vector3(0f, 1f, 8f);

            _orbitAngle += Time.deltaTime * 0.42f;
            Vector3 desired = new Vector3(
                Mathf.Clamp(focus.x + Mathf.Cos(_orbitAngle) * 20f, -24f, 18f),
                15.2f + Mathf.Sin(_orbitAngle * 2f) * 1.4f,
                Mathf.Clamp(focus.z + Mathf.Sin(_orbitAngle) * 24f, -45f, 45f));

            Vector3 prevPos = transform.position;
            transform.position = Vector3.Lerp(transform.position, desired, Time.deltaTime * 1.4f);

            Vector3 lookDir = focus - transform.position;
            lookDir.y *= 0.25f;
            if (lookDir.sqrMagnitude > 0.1f)
            {
                Quaternion lookRot = Quaternion.LookRotation(lookDir.normalized);
                Vector3 vel = (transform.position - prevPos) / Mathf.Max(0.001f, Time.deltaTime);
                float bank = Mathf.Clamp(-Vector3.Dot(vel, transform.right) * 1.4f, -18f, 18f);
                Quaternion banked = lookRot * Quaternion.Euler(10f, 0f, bank);
                transform.rotation = Quaternion.Slerp(transform.rotation, banked, Time.deltaTime * 3.0f);
            }

            if (_searchLight != null)
            {
                _searchLight.transform.LookAt(focus);
            }

            if (pc != null && pc.InCombatSandbox && Time.time >= _nextSalvoTime)
            {
                _nextSalvoTime = Time.time + 5.5f;
                StartCoroutine(FireAutocannonSalvo(focus));
            }
        }

        private System.Collections.IEnumerator FireAutocannonSalvo(Vector3 targetBase)
        {
            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.heliAutocannonBurst, transform.position, 0.88f, 0.95f, 1.05f, 120f);
            var vitals = PlayerController.Instance != null ? PlayerController.Instance.GetComponent<PlayerVitals>() : null;

            for (int i = 0; i < 6; i++)
            {
                if (IsCrashing || IsDestroyed) yield break;
                Transform gun = (i % 2 == 0) ? (_cannonL ?? transform) : (_cannonR ?? transform);
                Vector3 start = gun.position + transform.forward * 1.2f;
                Vector3 liveTarget = PlayerController.Instance != null ? PlayerController.Instance.GetBodyCenter() : targetBase;
                Vector3 impactAim = liveTarget + new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f));
                Vector3 dir = (impactAim - start).normalized;

                Vector3 hitPos = impactAim;
                if (Physics.Raycast(start, dir, out RaycastHit hit, 95f))
                    hitPos = hit.point;

                // Explosive High-Energy Autocannon tracer & ground splash!
                ViceVfxFactory.SpawnTracer(start, hitPos, new Color(1f, 0.35f, 0.08f, 1f), 0.14f, 0.16f);
                ViceVfxFactory.SpawnImpactSparks(hitPos, Vector3.up, new Color(1f, 0.45f, 0.08f, 1f), 26);

                if (vitals != null && !vitals.IsDead && Vector3.Distance(hitPos, PlayerController.Instance.GetBodyCenter()) < 3.6f)
                {
                    vitals.ApplyEnemyDamage(autocannonDamage, start);
                }
                yield return new WaitForSeconds(0.11f);
            }
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 impulse, string source = "minigun")
        {
            if (IsDestroyed || IsCrashing) return;

            bool tailHit = _tailRotor != null && Vector3.Distance(hitPoint, _tailRotor.position) < 2.2f;
            float dmg = tailHit ? amount * 2.1f : amount;
            CurrentHp -= dmg;
            ViceVfxFactory.SpawnImpactSparks(hitPoint, Vector3.up, new Color(1f, 0.82f, 0.35f, 1f), 20);

            if (!_smokeActive && CurrentHp <= maxHp * 0.48f)
            {
                _smokeActive = true;
                ViceVfxFactory.SpawnVehicleSmokeAndFire(transform, false);
            }

            if (CurrentHp <= 0f)
                BeginCrashSpiral();
        }

        public void BeginCrashSpiral()
        {
            if (IsCrashing || IsDestroyed) return;
            IsCrashing = true;
            if (_tailRotor != null) _tailRotor.gameObject.SetActive(false);
            if (_beamCone != null) _beamCone.SetActive(false);
            if (_searchLight != null) _searchLight.enabled = false;
            ViceVfxFactory.SpawnVehicleSmokeAndFire(transform, true);
            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.heliCrashAlarm, transform.position, 0.94f, 1f, 1f, 120f);
            ViceHUD.Instance?.ShowBanner("尾桨击爆！武装直升机失控坠毁中！", new Color(1f, 0.55f, 0.12f), 3.6f);
            _crashVelocity = transform.forward * 7f + Vector3.down * 2.5f;
        }

        private void FinalImpactExplosion()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            ViceTelemetry.ChoppersDestroyed++;
            ViceTelemetry.TotalKills += 2;
            if (_rotorAudio != null) _rotorAudio.Stop();

            Vector3 p = new Vector3(transform.position.x, 0.45f, transform.position.z);
            transform.position = p;
            transform.rotation = Quaternion.Euler(14f, transform.eulerAngles.y, -18f);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (_beamCone != null && r.gameObject == _beamCone) continue;
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", m.GetColor("baseColorFactor") * 0.16f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * 0.22f);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * 0.22f);
                    if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black);
                }
            }
            ViceVfxFactory.SpawnMassiveExplosion(p, 1.35f);
            ViceVfxFactory.SpawnVehicleSmokeAndFire(transform, true);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.heliCrashAlarm, "空中一号：尾桨爆裂！警用武装直升机在海洋大道坠毁！", 4.2f, true);
            ViceHUD.Instance?.ShowBanner("击落警用武装直升机！+5000 赏金", new Color(1f, 0.78f, 0.18f), 4.0f);
            WantedDirector.Instance?.OnChopperDestroyed();
            Destroy(gameObject, 12f);
        }
    }
}
