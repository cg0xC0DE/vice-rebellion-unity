using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class WantedDirector : MonoBehaviour
    {
        public static WantedDirector Instance { get; private set; }

        [Header("Prefabs / Templates (Built by ViceSceneBuilder)")]
        public GameObject copPrefab;
        public GameObject swatPrefab;
        public GameObject dronePrefab;
        public GameObject cruiserPrefab;
        public GameObject swatVanPrefab;
        public GameObject heliPrefab;
        public GameObject medkitPrefab;
        public GameObject armorPrefab;

        public readonly List<EnemyCombatAI> ActiveEnemies = new List<EnemyCombatAI>();
        public readonly List<DestructibleVehicle> ActivePoliceVehicles = new List<DestructibleVehicle>();
        public AttackChopperAI ActiveChopper { get; private set; }
        public float EscapeTimer { get; private set; }
        public bool IsEscaping { get; private set; }
        public bool pauseAutoWaves = false;

        private int _crimeScore = 0;
        private float _nextWaveTime = 999f;
        private float _nextChopperAllowedTime = 0f;
        private int _waveIndex = 0;

        private void Awake() => Instance = this;

        public void BeginChase(int initialStars = 2)
        {
            ViceTelemetry.WantedStars = Mathf.Max(ViceTelemetry.WantedStars, initialStars);
            ViceTelemetry.PeakWantedStars = Mathf.Max(ViceTelemetry.PeakWantedStars, ViceTelemetry.WantedStars);
            _nextWaveTime = Time.time + 3.2f;
        }

        public void TriggerInstantAlert(Vector3 where)
        {
            if (ViceTelemetry.WantedStars < 1) ViceTelemetry.WantedStars = 1;
            ViceTelemetry.PeakWantedStars = Mathf.Max(ViceTelemetry.PeakWantedStars, ViceTelemetry.WantedStars);
            if (_nextWaveTime > Time.time + 7.5f) _nextWaveTime = Time.time + 5.5f;
            CrowdPanicManager.Instance?.TriggerGlobalPanic(where, "panic");
        }

        public void ResetForPlayerRespawn()
        {
            StopAllCoroutines();
            ViceTelemetry.WantedStars = 0;
            _nextWaveTime = Time.time + 8.0f;
            for (int i = ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var ai = ActiveEnemies[i];
                if (ai != null) Destroy(ai.gameObject);
            }
            ActiveEnemies.Clear();
            foreach (var ai in FindObjectsByType<EnemyCombatAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ai != null) Destroy(ai.gameObject);
            }
            for (int i = ActivePoliceVehicles.Count - 1; i >= 0; i--)
            {
                var pv = ActivePoliceVehicles[i];
                if (pv != null) Destroy(pv.gameObject);
            }
            ActivePoliceVehicles.Clear();
            foreach (var pv in FindObjectsByType<DestructibleVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pv == null) continue;
                if (pv.role == DestructibleVehicle.VehicleRole.PoliceCruiser || pv.role == DestructibleVehicle.VehicleRole.SwatVan || pv.GetComponent<PoliceSirenFlasher>() != null)
                    Destroy(pv.gameObject);
            }
            foreach (var fl in FindObjectsByType<PoliceSirenFlasher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (fl != null) Destroy(fl.gameObject);
            }
            if (ActiveChopper != null)
            {
                Destroy(ActiveChopper.gameObject);
                ActiveChopper = null;
            }
        }

        public void RegisterDestructionCrime(int pts)
        {
            _crimeScore += pts;
            int targetStars = ViceTelemetry.WantedStars;
            if (_crimeScore >= 240) targetStars = 5;
            else if (_crimeScore >= 130) targetStars = Mathf.Max(targetStars, 4);
            else if (_crimeScore >= 60) targetStars = Mathf.Max(targetStars, 3);
            else if (_crimeScore >= 20) targetStars = Mathf.Max(targetStars, 2);
            else targetStars = Mathf.Max(targetStars, 1);

            if (targetStars > ViceTelemetry.WantedStars)
                SetStars(targetStars);
        }

        public void EscalateToMinimumStars(int stars)
        {
            if (stars > ViceTelemetry.WantedStars) SetStars(stars);
            if (_crimeScore < stars * 45) _crimeScore = stars * 45;
        }

        public void OnUnitEliminated(EnemyCombatAI.EnemyKind kind)
        {
            _crimeScore += kind == EnemyCombatAI.EnemyKind.Swat ? 30 : 20;
            RegisterDestructionCrime(0);
        }

        public void OnChopperDestroyed()
        {
            ActiveChopper = null;
            _nextChopperAllowedTime = Time.time + 20f;
        }

        public void SetStars(int stars)
        {
            int prev = ViceTelemetry.WantedStars;
            ViceTelemetry.WantedStars = Mathf.Clamp(stars, 0, 5);
            ViceTelemetry.PeakWantedStars = Mathf.Max(ViceTelemetry.PeakWantedStars, ViceTelemetry.WantedStars);
            if (ViceTelemetry.WantedStars > prev)
            {
                if (ViceTelemetry.WantedStars == 3)
                {
                    ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorSwat, "三星通缉！SWAT 特警装甲车出动！", 3.8f, false);
                    SpawnSwatVanWave(new Vector3(1.8f, 0.05f, -34f));
                }
                else if (ViceTelemetry.WantedStars == 5 && ActiveChopper == null && Time.time >= _nextChopperAllowedTime)
                {
                    SpawnChopper();
                }
            }
        }

        private void Update()
        {
            ActiveEnemies.RemoveAll(e => e == null || e.IsDead);
            ActivePoliceVehicles.RemoveAll(v => v == null || v.IsExploded);

            if (PlayerController.Instance == null || !PlayerController.Instance.InCombatSandbox) return;
            var vitals = PlayerController.Instance.GetComponent<PlayerVitals>();
            if (vitals != null && vitals.IsDead) return;

            if (pauseAutoWaves) return;

            if (ViceTelemetry.WantedStars >= 5 && ActiveChopper == null && Time.time >= _nextChopperAllowedTime)
                SpawnChopper();

            // Escape Cooldown: outrun all police >75m without taking hits for 8s to lose Wanted Stars!
            if (ViceTelemetry.WantedStars > 0)
            {
                Vector3 pPos = PlayerController.Instance.transform.position;
                float closestDist = float.MaxValue;
                foreach (var en in ActiveEnemies)
                {
                    if (en != null && !en.IsDead)
                        closestDist = Mathf.Min(closestDist, Vector3.Distance(pPos, en.transform.position));
                }
                if (ActiveChopper != null)
                    closestDist = Mathf.Min(closestDist, Vector3.Distance(pPos, ActiveChopper.transform.position));

                bool safeDistance = closestDist > 75f && (Time.time - vitals.LastDamageFlashTime > 4.0f);
                if (safeDistance)
                {
                    IsEscaping = true;
                    EscapeTimer += Time.deltaTime;
                    if (EscapeTimer >= 8.0f)
                    {
                        ViceTelemetry.WantedStars = 0;
                        EscapeTimer = 0f;
                        IsEscaping = false;
                        for (int i = ActiveEnemies.Count - 1; i >= 0; i--)
                            if (ActiveEnemies[i] != null) Destroy(ActiveEnemies[i].gameObject);
                        ActiveEnemies.Clear();
                        if (ActiveChopper != null) { Destroy(ActiveChopper.gameObject); ActiveChopper = null; }
                        ViceHUD.Instance?.ShowBanner("ESCAPED! 成功甩掉迈阿密警方追捕！", new Color(0.25f, 0.95f, 0.55f), 4.0f);
                    }
                }
                else
                {
                    IsEscaping = false;
                    EscapeTimer = Mathf.Max(0f, EscapeTimer - Time.deltaTime * 2f);
                }
            }
            else
            {
                IsEscaping = false;
                EscapeTimer = 0f;
            }

            if (ViceTelemetry.WantedStars >= 2 && Time.time >= _nextWaveTime)
            {
                _nextWaveTime = Time.time + Mathf.Lerp(26f, 16f, (ViceTelemetry.WantedStars - 1) / 4f);
                int desiredEnemies = Mathf.Min(7, 2 + ViceTelemetry.WantedStars);
                if (ActiveEnemies.Count < desiredEnemies)
                    SpawnEscalatingWave();
            }
        }

        public DestructibleVehicle SpawnCruiserWave(Vector3 startPos)
        {
            if (cruiserPrefab == null) return null;
            _waveIndex++;
            var go = Instantiate(cruiserPrefab, startPos, Quaternion.LookRotation(Vector3.forward));
            go.SetActive(true);
            go.name = $"PoliceCruiser_W{_waveIndex}";

            var dv = go.GetComponent<DestructibleVehicle>() ?? go.AddComponent<DestructibleVehicle>();
            dv.role = DestructibleVehicle.VehicleRole.PoliceCruiser;
            dv.maxHp = 320f;
            ActivePoliceVehicles.Add(dv);
            AttachPoliceFlashers(go, 1.55f);

            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : new Vector3(0f, 0f, 6f);
            Vector3 stopPos = new Vector3(Random.Range(-3.2f, 3.2f), 0.02f, Mathf.Clamp(pPos.z + (startPos.z > pPos.z ? 16f : -16f), -158f, 158f));
            StartCoroutine(DriveAndDeployCruiser(go, dv, stopPos));
            return dv;
        }

        private IEnumerator DriveAndDeployCruiser(GameObject car, DestructibleVehicle dv, Vector3 stopPos)
        {
            float t = 0f;
            Vector3 start = car.transform.position;
            bool chaseMode = PlayerController.Instance != null && PlayerController.Instance.IsDriving;
            float maxDrive = chaseMode ? 5.5f : 3.4f;

            while (car != null && !dv.IsExploded && t < maxDrive)
            {
                t += Time.deltaTime;
                var pc = PlayerController.Instance;
                if (pc != null && pc.IsDriving)
                {
                    Vector3 goal = pc.transform.position;
                    goal.y = car.transform.position.y;
                    Vector3 d = goal - car.transform.position;
                    float rem = d.magnitude;
                    if (rem < 13.5f) break;
                    if (d.sqrMagnitude > 0.1f) car.transform.rotation = Quaternion.Slerp(car.transform.rotation, Quaternion.LookRotation(d.normalized), Time.deltaTime * 5f);
                    car.transform.position = Vector3.MoveTowards(car.transform.position, goal, 24f * Time.deltaTime);
                }
                else
                {
                    Vector3 dir = (stopPos - start);
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.1f) car.transform.rotation = Quaternion.LookRotation(dir.normalized);
                    car.transform.position = Vector3.Lerp(start, stopPos, Mathf.SmoothStep(0f, 1f, t / 3.4f));
                }
                foreach (var wn in new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR" })
                {
                    var wt = car.transform.Find(wn);
                    if (wt != null) wt.Rotate(720f * Time.deltaTime, 0f, 0f, Space.Self);
                }
                yield return null;
            }
            if (car == null || dv.IsExploded) yield break;
            dv.hasDisembarked = true;
            SpawnUnit(EnemyCombatAI.EnemyKind.Cop, car.transform.position + car.transform.right * 1.9f);
            SpawnUnit(EnemyCombatAI.EnemyKind.Cop, car.transform.position - car.transform.right * 1.9f);
        }

        public DestructibleVehicle SpawnSwatVanWave(Vector3 startPos, float driveWaitBeforeDisembark = 3.6f)
        {
            if (swatVanPrefab == null) return null;
            _waveIndex++;
            var go = Instantiate(swatVanPrefab, startPos, Quaternion.LookRotation(Vector3.forward));
            go.SetActive(true);
            go.name = $"SwatVan_W{_waveIndex}";

            var dv = go.GetComponent<DestructibleVehicle>() ?? go.AddComponent<DestructibleVehicle>();
            dv.role = DestructibleVehicle.VehicleRole.SwatVan;
            dv.maxHp = 400f;
            dv.hasDisembarked = false;
            dv.onEarlySwatWipeoutSpawnRagdolls = (vanPos) =>
            {
                // Spawn 4 SWAT directly into flying 10-bone Ragdolls when exploded BEFORE exit!
                for (int i = 0; i < 4; i++)
                {
                    Vector3 offset = new Vector3(Random.Range(-1.4f, 1.4f), 1.3f, Random.Range(-1.6f, 1.6f));
                    var sw = SpawnUnit(EnemyCombatAI.EnemyKind.Swat, vanPos + offset);
                    if (sw != null)
                    {
                        Vector3 launch = (offset.normalized + Vector3.up * 1.15f) * 320f;
                        sw.Die(vanPos + offset, launch);
                    }
                }
            };
            ActivePoliceVehicles.Add(dv);
            AttachPoliceFlashers(go, 2.75f);

            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : new Vector3(0f, 0f, 6f);
            Vector3 stopPos = new Vector3(Random.Range(-2.5f, 3.0f), 0.02f, Mathf.Clamp(pPos.z + (startPos.z > pPos.z ? 18f : -18f), -158f, 158f));
            StartCoroutine(DriveAndDeploySwat(go, dv, stopPos, driveWaitBeforeDisembark));
            return dv;
        }

        private IEnumerator DriveAndDeploySwat(GameObject van, DestructibleVehicle dv, Vector3 stopPos, float driveTime)
        {
            Vector3 start = van.transform.position;
            Vector3 dir = stopPos - start;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.1f) van.transform.rotation = Quaternion.LookRotation(dir.normalized);

            float elapsed = 0f;
            while (van != null && !dv.IsExploded && elapsed < driveTime)
            {
                elapsed += Time.deltaTime;
                van.transform.position = Vector3.Lerp(start, stopPos, Mathf.SmoothStep(0f, 1f, elapsed / driveTime));
                yield return null;
            }
            if (van == null || dv.IsExploded) yield break;

            // Open rear SWAT doors and deploy 4 armored SWAT operators + 1 drone!
            dv.hasDisembarked = true;
            var dl = van.transform.Find("RearDoorL");
            var dr = van.transform.Find("RearDoorR");
            if (dl != null) dl.localRotation = Quaternion.Euler(0f, -110f, 0f);
            if (dr != null) dr.localRotation = Quaternion.Euler(0f, 110f, 0f);

            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.voSwatDeploy, van.transform.position, 0.85f);
            Vector3 rear = van.transform.position - van.transform.forward * 3.1f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp = rear + van.transform.right * ((i - 1.5f) * 1.15f);
                SpawnUnit(EnemyCombatAI.EnemyKind.Swat, sp);
            }
            SpawnUnit(EnemyCombatAI.EnemyKind.Drone, van.transform.position + Vector3.up * 4.2f);
        }

        public EnemyCombatAI SpawnUnit(EnemyCombatAI.EnemyKind kind, Vector3 pos)
        {
            GameObject tmpl = kind == EnemyCombatAI.EnemyKind.Swat ? swatPrefab : (kind == EnemyCombatAI.EnemyKind.Drone ? dronePrefab : copPrefab);
            if (tmpl == null) return null;

            var go = Instantiate(tmpl, pos, Quaternion.identity);
            go.SetActive(true);
            var ai = go.GetComponent<EnemyCombatAI>() ?? go.AddComponent<EnemyCombatAI>();
            ai.kind = kind;
            ai.maxHp = kind == EnemyCombatAI.EnemyKind.Swat ? 115f : (kind == EnemyCombatAI.EnemyKind.Drone ? 55f : 65f);
            ai.shootDamage = kind == EnemyCombatAI.EnemyKind.Swat ? 5.0f : (kind == EnemyCombatAI.EnemyKind.Drone ? 4.0f : 3.5f);
            ai.shootCooldown = kind == EnemyCombatAI.EnemyKind.Swat ? 1.35f : (kind == EnemyCombatAI.EnemyKind.Drone ? 1.55f : 1.65f);
            ai.medkitPrefabTemplate = medkitPrefab;
            ai.armorPrefabTemplate = armorPrefab;
            ActiveEnemies.Add(ai);
            return ai;
        }

        public AttackChopperAI SpawnChopper()
        {
            if (ActiveChopper != null || heliPrefab == null) return ActiveChopper;
            ViceTelemetry.WantedStars = 5;
            ViceTelemetry.PeakWantedStars = 5;
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            var go = Instantiate(heliPrefab, new Vector3(-22f, 22f, pPos.z - 38f), Quaternion.identity);
            go.SetActive(true);
            go.name = "MiamiAirOne_Chopper";
            ActiveChopper = go.GetComponent<AttackChopperAI>() ?? go.AddComponent<AttackChopperAI>();
            ViceHUD.Instance?.ShowBanner("★★★★★ 五星通缉：空中一号武装直升机压境！", new Color(0.95f, 0.25f, 0.95f), 4.5f);
            return ActiveChopper;
        }

        private void SpawnEscalatingWave()
        {
            Vector3 pPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
            float offset = Random.value < 0.5f ? 42f : -42f;
            float z = Mathf.Clamp(pPos.z + offset, -162f, 162f);
            if (ViceTelemetry.WantedStars >= 3 && Random.value < 0.55f)
                SpawnSwatVanWave(new Vector3(Random.Range(-1f, 2.5f), 0.02f, z), 3.4f);
            else
                SpawnCruiserWave(new Vector3(Random.Range(-2f, 2.5f), 0.02f, z));
        }

        private void AttachPoliceFlashers(GameObject car, float h)
        {
            var rGo = new GameObject("RedFlash"); rGo.transform.SetParent(car.transform, false); rGo.transform.localPosition = new Vector3(-0.45f, h, 0f);
            var rl = rGo.AddComponent<Light>(); rl.type = LightType.Point; rl.color = Color.red; rl.range = 10f; rl.intensity = 10f;
            var bGo = new GameObject("BlueFlash"); bGo.transform.SetParent(car.transform, false); bGo.transform.localPosition = new Vector3(0.45f, h, 0f);
            var bl = bGo.AddComponent<Light>(); bl.type = LightType.Point; bl.color = new Color(0.1f, 0.45f, 1f); bl.range = 10f; bl.intensity = 10f;
            var fl = car.AddComponent<PoliceSirenFlasher>();
            fl.redLight = rl; fl.blueLight = bl;
        }
    }

    public class PoliceSirenFlasher : MonoBehaviour
    {
        public Light redLight;
        public Light blueLight;
        private void Update()
        {
            bool ping = Mathf.FloorToInt(Time.time * 7f) % 2 == 0;
            if (redLight != null) redLight.intensity = ping ? 14f : 0.8f;
            if (blueLight != null) blueLight.intensity = ping ? 0.8f : 14f;
        }
    }
}
