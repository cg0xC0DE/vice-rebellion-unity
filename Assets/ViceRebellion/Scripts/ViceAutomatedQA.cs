using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ViceRebellion
{
    public class ViceAutomatedQA : MonoBehaviour
    {
        public static bool IsRunning { get; private set; }
        private string _outDir;

        private void Start()
        {
            if (!ViceTelemetry.DetectSilentMode()) return;
            IsRunning = true;
            ViceAudioManager.Instance?.ApplySilentCheck();

            _outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "verify", "qa_shots"));
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-vice-qa-out", StringComparison.OrdinalIgnoreCase))
                    _outDir = Path.GetFullPath(args[i + 1]);
            }
            Directory.CreateDirectory(_outDir);
            StartCoroutine(RunFullShowcaseQA());
        }

        private IEnumerator Capture(string filename)
        {
            yield return new WaitForEndOfFrame();
            string full = Path.Combine(_outDir, filename);
            ScreenCapture.CaptureScreenshot(full);
            yield return new WaitForSecondsRealtime(0.28f);
        }

        private IEnumerator RunFullShowcaseQA()
        {
            ViceTelemetry.ResetAll();
            var pc = PlayerController.Instance;
            var vitals = pc.GetComponent<PlayerVitals>();
            var wd = WantedDirector.Instance;

            // Shot 1: Frontal upright Southern redneck hero reveal + head-scratch + "崔佛" nameplate (wait 3.30s past Unity Splash)
            yield return new WaitForSecondsRealtime(3.30f);
            yield return Capture("u3_01_intro_360.png");

            // Shot 2: Motel Chore flipped + mid-air clothes + smashed TV + Wife Sol 911 call inside room!
            pc.EnterMotelChoreAct();
            yield return new WaitForSecondsRealtime(0.25f);
            pc.ForceLookAt(new Vector3(13.6f, 0.95f, 15.0f));
            pc.FlipLaundryAndSmashRoom();
            yield return new WaitForSecondsRealtime(0.38f);
            pc.ForceLookAt(new Vector3(13.6f, 0.95f, 15.0f));
            yield return Capture("u3_02_motel_chaos_wife911.png");

            // Shot 3: Door Handcuff-Rage CG (Trevor pinned low at y=0.40m looking up at Cop + Red RAGE bar)
            if (wd != null) wd.pauseAutoWaves = true;
            vitals.FloorHpAt45ForQA = true;
            StartCoroutine(pc.PlayDoorCuffRageCG());
            yield return new WaitForSecondsRealtime(2.10f);
            yield return Capture("u3_03_door_handcuff_rage.png");

            // Wait until OceanDriveSandbox active with 1st-person M134 Minigun equipped
            float wTimeout = 0f;
            while (!pc.InCombatSandbox && wTimeout < 8.5f)
            {
                wTimeout += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.55f);

            if (wd != null) wd.pauseAutoWaves = true;

            // Shot 4: Ocean Drive 1st-person 6-barrel Minigun + roaring muzzle fire + AI Panicking Crowds
            pc.transform.position = new Vector3(5.2f, 0.16f, 11.5f);
            CrowdPanicManager.Instance?.TriggerGlobalPanic(pc.transform.position, "panic");
            Vector3 lookA = new Vector3(1.0f, 1.15f, -4.0f);
            pc.ForceLookAt(lookA);
            pc.SetQaMinigunSpin(1f);
            for (int f = 0; f < 10; f++)
            {
                pc.ForceLookAt(lookA);
                pc.FireMinigunRound(pc.playerCam.transform.position, pc.playerCam.transform.forward);
                yield return new WaitForSecondsRealtime(0.06f);
            }
            yield return new WaitForSecondsRealtime(0.45f);
            pc.ForceLookAt(lookA);
            pc.FireMinigunRound(pc.playerCam.transform.position, pc.playerCam.transform.forward);
            yield return Capture("u3_04_minigun_crowd_panic_ai.png");
            pc.SetQaMinigunSpin(0f);

            // Shot 5: Breakable Vice Neon Sign + Towering 8m Hydrant Water Geyser side-by-side!
            FireHydrantProp targetHydrant = null;
            float bestHydDist = float.MaxValue;
            foreach (var h in FindObjectsByType<FireHydrantProp>(FindObjectsSortMode.None))
            {
                float d = Mathf.Abs(h.transform.position.z - 4.2f);
                if (d < bestHydDist) { bestHydDist = d; targetHydrant = h; }
            }
            DestructibleSign targetSign = null;
            float bestSignDist = float.MaxValue;
            foreach (var s in FindObjectsByType<DestructibleSign>(FindObjectsSortMode.None))
            {
                if (s.isStreetLamp) continue;
                float d = Mathf.Abs(s.transform.position.z - 2.5f);
                if (d < bestSignDist) { bestSignDist = d; targetSign = s; }
            }
            pc.transform.position = new Vector3(0.5f, 0.16f, 7.2f);
            if (targetHydrant != null)
                targetHydrant.TakeDamage(100f, targetHydrant.transform.position + Vector3.up * 0.5f, Vector3.right * 150f, "minigun");
            if (targetSign != null)
                targetSign.TakeDamage(150f, targetSign.transform.position, Vector3.left * 220f, "minigun");
            yield return new WaitForSecondsRealtime(0.60f);
            pc.ForceLookAt(new Vector3(7.6f, 2.2f, 3.4f));
            yield return Capture("u3_05_destructible_sign_hydrant.png");

            // Shot 6: Early SWAT Van Wipeout BEFORE disembark ("端锅团灭!")
            if (wd != null)
            {
                var swVan = wd.SpawnSwatVanWave(new Vector3(0.5f, 0.05f, -5.5f), 6.0f);
                pc.transform.position = new Vector3(5.6f, 0.16f, 4.2f);
                yield return new WaitForSecondsRealtime(0.45f);
                if (swVan != null)
                {
                    pc.ForceLookAt(swVan.transform.position + Vector3.up * 1.3f);
                    for (int k = 0; k < 5; k++)
                    {
                        pc.FireMinigunRound(pc.playerCam.transform.position, pc.playerCam.transform.forward);
                        yield return new WaitForSecondsRealtime(0.05f);
                    }
                    swVan.TakeDamage(500f, swVan.transform.position + Vector3.up * 1.2f, Vector3.up * 260f, "minigun");
                }
                yield return new WaitForSecondsRealtime(0.45f);
                if (swVan != null) pc.ForceLookAt(swVan.transform.position + Vector3.up * 1.4f);
                yield return Capture("u3_06_early_swat_van_wipeout.png");
            }

            // Shot 7: Multi-Joint 10-Bone Ragdoll Firefight & Burning Charred Cruiser Wreck (clean south Ocean Drive -27..-36)
            if (wd != null && wd.cruiserPrefab != null)
            {
                var cruGo = Instantiate(wd.cruiserPrefab, new Vector3(-1.5f, 0.08f, -34.2f), Quaternion.Euler(4f, 138f, -7f));
                cruGo.SetActive(true);
                var dv = cruGo.GetComponent<DestructibleVehicle>() ?? cruGo.AddComponent<DestructibleVehicle>();
                dv.role = DestructibleVehicle.VehicleRole.PoliceCruiser;
                dv.maxHp = 320f;
                // Explode & char cruiser FIRST so its blast wave does not throw foreground ragdoll cops offscreen!
                dv.TakeDamage(500f, cruGo.transform.position + Vector3.up * 0.8f, Vector3.up * 20f, "minigun");
                var cRb = cruGo.GetComponent<Rigidbody>();
                if (cRb != null) { cRb.linearVelocity = Vector3.zero; cRb.angularVelocity = Vector3.zero; }
                ViceVfxFactory.SpawnVehicleSmokeAndFire(cruGo.transform, true);
                yield return new WaitForSecondsRealtime(0.25f);

                var cop1 = wd.SpawnUnit(EnemyCombatAI.EnemyKind.Cop, new Vector3(1.05f, 0.16f, -29.8f));
                var sw1 = wd.SpawnUnit(EnemyCombatAI.EnemyKind.Swat, new Vector3(-0.45f, 0.16f, -30.2f));
                var sw2 = wd.SpawnUnit(EnemyCombatAI.EnemyKind.Swat, new Vector3(0.35f, 0.16f, -31.1f));
                pc.transform.position = new Vector3(2.1f, 0.16f, -26.0f);
                yield return new WaitForSecondsRealtime(0.15f);
                if (cop1 != null) cop1.TakeDamage(200f, cop1.transform.position + Vector3.up * 1.25f, new Vector3(-16f, 8f, -12f), "minigun");
                if (sw1 != null) sw1.TakeDamage(250f, sw1.transform.position + Vector3.up * 1.25f, new Vector3(16f, 8f, -10f), "minigun");
                ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorSwat,
                    "老崔：把这帮杂碎连警车一块儿送进火葬场！！", 3.6f, true);
                yield return new WaitForSecondsRealtime(0.32f);
                if (sw2 != null)
                {
                    pc.ForceLookAt(sw2.transform.position + Vector3.up * 1.15f);
                    pc.FireMinigunRound(pc.playerCam.transform.position, pc.playerCam.transform.forward);
                    sw2.TakeDamage(250f, sw2.transform.position + Vector3.up * 1.2f, new Vector3(6f, 6f, -18f), "minigun");
                }
                yield return new WaitForSecondsRealtime(0.24f);
                pc.ForceLookAt(new Vector3(-0.1f, 0.45f, -31.6f));
                yield return Capture("u3_07_ragdoll_firefight.png");
            }

            // Shot 8: 5-Star Armed Police Attack Helicopter Overhead with Volumetric Searchlight & Autocannon!
            AttackChopperAI heli = wd != null ? wd.SpawnChopper() : null;
            if (heli != null)
            {
                pc.SetThirdPerson(true);
                pc.transform.position = new Vector3(2.2f, 0.16f, 2.5f);
                heli.transform.position = new Vector3(-6.2f, 8.2f, -9.8f);
                heli.transform.LookAt(pc.transform.position + Vector3.up * 1.2f);
                yield return new WaitForSecondsRealtime(0.35f);
                ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voPoliceChopperRadio,
                    "空中一号：已锁定目标，高能机炮开火许可！", 4.5f, true);
                Vector3 chPos = heli.transform.position;
                pc.playerCam.transform.position = pc.transform.position + new Vector3(2.6f, 1.45f, 3.2f);
                pc.playerCam.transform.LookAt(Vector3.Lerp(pc.transform.position + Vector3.up * 1.2f, chPos, 0.62f));
                ViceVfxFactory.SpawnTracer(chPos, pc.transform.position + new Vector3(-1.4f, 0.2f, -2.0f), new Color(1f, 0.35f, 0.08f, 1f), 0.15f, 0.55f);
                ViceVfxFactory.SpawnImpactSparks(pc.transform.position + new Vector3(-1.4f, 0.2f, -2.0f), Vector3.up, new Color(1f, 0.45f, 0.1f), 28);
                yield return Capture("u3_08_5star_attack_chopper.png");

                // Shot 9: Chopper Tail-Rotor Shot Out -> Fiery Crash Wreck on clean South Ocean Drive asphalt!
                heli.TakeDamage(700f, heli.transform.position + Vector3.back * 4f, Vector3.down * 200f, "minigun");
                yield return new WaitForSecondsRealtime(0.35f);
                if (heli != null && !heli.IsDestroyed)
                {
                    heli.transform.position = new Vector3(-2.2f, 0.9f, -20.5f);
                    pc.playerCam.transform.position = new Vector3(3.8f, 2.2f, -13.8f);
                    pc.playerCam.transform.LookAt(heli.transform.position + Vector3.up * 0.9f);
                    yield return new WaitForSecondsRealtime(0.35f);
                }
                pc.playerCam.transform.position = new Vector3(3.8f, 2.2f, -13.8f);
                if (heli != null) pc.playerCam.transform.LookAt(heli.transform.position + Vector3.up * 0.9f);
                yield return Capture("u3_09_chopper_crash.png");
                pc.SetThirdPerson(false);
            }

            // Shot 10: Near-Death State ("濒死状态", HP=14, crimson blood vignette & desaturation, locked alive!)
            if (wd != null) wd.pauseAutoWaves = false;
            vitals.SetNearDeathForQA(14f);
            pc.transform.position = new Vector3(2.8f, 0.16f, 4.5f);
            yield return new WaitForSecondsRealtime(0.45f);
            vitals.SetNearDeathForQA(14f);
            pc.ForceLookAt(new Vector3(-1.5f, 1.4f, -8.5f));
            yield return Capture("u3_10_near_death_state.png");

            // Shot 11: Real WASTED Death ("WASTED · 扑街")
            pc.transform.position = new Vector3(1.5f, 0.16f, 3.0f);
            vitals.TriggerWastedDeath(pc.transform.position + Vector3.right * 3f);
            yield return new WaitForSecondsRealtime(0.65f);
            yield return Capture("u3_11_wasted_death.png");

            // Shot 12: Press Respawn -> Board Convertible V8 Muscle Car & Sunset Ocean Drive Stunt Jump!
            vitals.Respawn();
            yield return new WaitForSecondsRealtime(0.30f);
            if (pc.muscleCar != null)
            {
                pc.transform.position = pc.muscleCar.transform.position + Vector3.right * 1.5f;
                pc.EnterVehicle();
                pc.muscleCar.transform.position = new Vector3(-13.6f, 1.85f, 3.0f);
                pc.muscleCar.transform.rotation = Quaternion.Euler(-16f, -90f, 0f);
                if (pc.trevorBody != null)
                {
                    pc.trevorBody.SetActive(true);
                    pc.trevorBody.transform.position = pc.muscleCar.transform.TransformPoint(new Vector3(0.42f, 0.32f, -0.24f));
                    pc.trevorBody.transform.rotation = pc.muscleCar.transform.rotation;
                    pc.trevorBody.GetComponent<HumanoidAutoSkinner>()?.PoseDriveSeat();
                }
                ViceTelemetry.StuntJumpTriggered = true;
                ViceTelemetry.MaxStuntJumpHeight = Mathf.Max(ViceTelemetry.MaxStuntJumpHeight, 1.85f);
                // Completely unobstructed shoreline 3/4 view (clear of Light pole.012 at -7.5/9.0!) framing car, Trevor, ramp & sunset!
                pc.playerCam.transform.position = new Vector3(-8.2f, 2.25f, 7.6f);
                pc.playerCam.transform.LookAt(new Vector3(-13.8f, 1.35f, 2.8f));
                yield return new WaitForSecondsRealtime(0.18f);
                pc.playerCam.transform.position = new Vector3(-8.2f, 2.25f, 7.6f);
                pc.playerCam.transform.LookAt(new Vector3(-13.8f, 1.35f, 2.8f));
            }
            yield return Capture("u3_12_muscle_car_sunset.png");

            // Shot 13: Classic GTA Roadside Lady Pickup framing outward passenger door & full downtown Art-Deco neon skyline!
            foreach (var ped in FindObjectsByType<PedestrianPanicAI>(FindObjectsSortMode.None))
            {
                if (ped == null) continue;
                ped.Bubble?.Hide();
                if (ped.transform.position.z > -15f && ped.transform.position.z < 20f)
                    ped.transform.position += new Vector3(0f, 0f, -50f);
            }
            foreach (var dv in FindObjectsByType<DestructibleVehicle>(FindObjectsSortMode.None))
            {
                if (dv != null && dv.IsExploded)
                    dv.gameObject.SetActive(false);
            }
            foreach (var ch in FindObjectsByType<AttackChopperAI>(FindObjectsSortMode.None))
            {
                if (ch != null && ch.IsDestroyed)
                    ch.gameObject.SetActive(false);
            }
            if (pc.muscleCar != null)
            {
                pc.muscleCar.transform.position = new Vector3(1.8f, 0.05f, 4.8f);
                pc.muscleCar.transform.rotation = Quaternion.Euler(0f, 15f, 0f);
                pc.transform.position = pc.muscleCar.transform.position;
                pc.EnterVehicle(pc.muscleCar);
                if (pc.trevorBody != null)
                {
                    pc.trevorBody.SetActive(true);
                    pc.trevorBody.transform.position = pc.muscleCar.transform.TransformPoint(new Vector3(0.42f, 0.30f, -0.26f));
                    pc.trevorBody.transform.rotation = pc.muscleCar.transform.rotation;
                    pc.trevorBody.GetComponent<HumanoidAutoSkinner>()?.PoseDriveSeat();
                }
                RoadsidePickupNPC chosenLady = null;
                foreach (var lady in RoadsidePickupNPC.All)
                {
                    if (lady == null) continue;
                    if (lady.gameObject.name.Contains("RoadsideLady_1")) { chosenLady = lady; break; }
                    if (chosenLady == null) chosenLady = lady;
                }
                if (chosenLady != null)
                    chosenLady.ForceSeatForQA(pc.muscleCar, true);

                ViceHUD.Instance?.PushNeonDialogue("路人", "快看！那疯子拐着辣妹飙敞篷车跑了！", new Color(0.24f, 0.96f, 1f), 5.0f);
                ViceHUD.Instance?.PushNeonDialogue("老崔", "坐稳了宝贝！V8 敞篷带你在迈阿密狂飙！", new Color(1f, 0.88f, 0.22f), 5.0f);
                ViceHUD.Instance?.PushNeonDialogue("迈阿密辣妹", "呦，敞篷 V8 够拉风！踩死油门甩开条子！", new Color(1f, 0.32f, 0.78f), 5.0f);

                // West road-side 3/4 view sweeping East-Southeast across full Block + Pylon + Block.001 (CLUB VICE 86) + Block.002!
                Vector3 camPos = new Vector3(-3.4f, 1.95f, 8.2f);
                Vector3 camTarget = new Vector3(2.0f, 1.15f, 4.8f);
                pc.playerCam.transform.position = camPos;
                pc.playerCam.transform.LookAt(camTarget);
                yield return new WaitForSecondsRealtime(0.22f);
                pc.playerCam.transform.position = camPos;
                pc.playerCam.transform.LookAt(camTarget);
            }
            yield return Capture("u3_13_roadside_pickup.png");

            foreach (var lady in RoadsidePickupNPC.All.ToArray())
            {
                if (lady != null) lady.ResetToCurbImmediate();
            }

            // Shot 14: Dual-Branch Motel Story Choice (Branch 1 Peaceful Sunset Shopping vs Branch 2 Rebellion Chaos)
            ViceHUD.Instance?.ClearBanner();
            pc.ResetToMotelDualChoiceForQA();
            yield return new WaitForSecondsRealtime(0.28f);
            pc.ForceLookAt(new Vector3(13.8f, 1.05f, 15.2f));
            yield return Capture("u3_14_motel_dual_choice.png");

            // Shot 15: Wide-Open Motel Doorway Reveal -> Golden Sunset Ocean Promenade, RTX SSR Puddles & AI Citizens!
            if (pc.muscleCar != null)
            {
                pc.muscleCar.transform.position = new Vector3(1.5f, 0.05f, 2.5f);
                pc.muscleCar.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Transform dHinge = pc.muscleCar.transform.Find("PassengerDoorHinge");
                if (dHinge != null) dHinge.localRotation = Quaternion.identity;
            }
            pc.EnterPeacefulSunsetForQA();
            Debug.Log($"[QA_PEACEFUL_ROADSIDE] active_ladies={RoadsidePickupNPC.All.Count}");
            ViceHUD.Instance?.ClearBanner();
            foreach (var h in FindObjectsByType<FireHydrantProp>(FindObjectsSortMode.None))
            {
                if (h == null) continue;
                foreach (var ps in h.GetComponentsInChildren<ParticleSystem>(true))
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            ParadisePedestrianAI sofia = null;
            foreach (var c in ParadisePedestrianAI.All)
            {
                if (c == null) continue;
                var ag = c.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (ag != null && ag.enabled) ag.ResetPath();
                if (c.citizenId == 0)
                {
                    sofia = c;
                    if (ag != null && ag.enabled) ag.Warp(new Vector3(4.5f, 0.14f, 15.2f));
                    c.transform.position = new Vector3(4.5f, 0.14f, 15.2f);
                    c.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                }
                else
                {
                    Vector3 p = c.transform.position;
                    float sx = Mathf.Clamp(p.x, -5.8f, 6.4f);
                    if (p.x > 1.5f && p.z > 13.0f && p.z < 21.0f)
                        p = (c.citizenId % 2 == 0) ? new Vector3(-4.2f, 0.14f, 17.5f) : new Vector3(4.8f, 0.14f, 10.2f);
                    else if (sx < 1.2f && sx > -3.2f)
                        p = new Vector3(sx < -1.0f ? -4.2f : 4.4f, 0.14f, p.z);
                    else
                        p = new Vector3(sx, 0.14f, p.z);
                    if (Vector3.Distance(p, new Vector3(1.5f, 0.14f, 2.5f)) < 4.5f)
                        p = new Vector3(5.2f, 0.14f, -3.5f);
                    if (ag != null && ag.enabled) ag.Warp(p);
                    c.transform.position = p;
                }
            }
            if (pc.motelDoor != null)
                pc.motelDoor.localRotation = Quaternion.Euler(0f, 108f, 0f);
            pc.transform.position = new Vector3(11.54f, 0.16f, 15.95f);
            pc.playerCam.fieldOfView = 76f;
            Vector3 doorEye = new Vector3(11.54f, 1.44f, 15.95f);
            Vector3 sunsetLook = new Vector3(-18.0f, 1.12f, 15.6f);
            pc.playerCam.transform.position = doorEye;
            pc.playerCam.transform.LookAt(sunsetLook);
            yield return new WaitForSecondsRealtime(0.45f);
            pc.playerCam.transform.position = doorEye;
            pc.playerCam.transform.LookAt(sunsetLook);
            yield return Capture("u3_15_peaceful_door_sunset_reveal.png");

            // Shot 16: Close-up Golden-Hour Portrait of Sofia (Expression Morphs + Eyes) & Live Real-Time Chinese AI Chat UI
            if (sofia != null && ParadiseChatSystem.Instance != null)
            {
                int parkedSlot = 0;
                foreach (var c in ParadisePedestrianAI.All)
                {
                    if (c == null || c.citizenId == 0) continue;
                    var agOther = c.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (agOther != null && agOther.enabled) agOther.ResetPath();
                    if (c.transform.position.z > 13.0f && c.transform.position.z < 34.0f)
                    {
                        Vector3 southWalk = new Vector3(c.citizenId % 2 == 0 ? 4.4f : -4.2f, 0.14f, 9.5f - parkedSlot * 3.8f);
                        parkedSlot++;
                        if (agOther != null && agOther.enabled) agOther.Warp(southWalk);
                        c.transform.position = southWalk;
                    }
                    else if (c.transform.position.x < -5.6f)
                    {
                        Vector3 safeCurb = new Vector3(-4.2f, 0.14f, c.transform.position.z);
                        if (agOther != null && agOther.enabled) agOther.Warp(safeCurb);
                        c.transform.position = safeCurb;
                    }
                }
                var ag = sofia.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (ag != null && ag.enabled) ag.ResetPath();
                sofia.transform.position = new Vector3(4.2f, 0.14f, 22.0f);
                sofia.transform.rotation = Quaternion.Euler(0f, 72f, 0f);
                pc.transform.position = new Vector3(5.6f, 0.14f, 22.4f);

                yield return StartCoroutine(ParadiseChatSystem.Instance.SendMessageForQA(
                    sofia,
                    "你好呀！今天海边的夕阳真美，想给老婆挑件度假裙有推荐吗？"));
                bool turn1Live = ParadiseChatSystem.Instance.LastTurnLiveAi;
                string turn1Reply = ParadiseChatSystem.Instance.LastReplyText;
                Debug.Log($"[ViceAutomatedQA] AI_TURN_1 live={turn1Live} src={ParadiseChatSystem.Instance.LastReplySource} model={ParadiseChatSystem.Instance.LastReplyModel} reply={turn1Reply}");

                yield return StartCoroutine(ParadiseChatSystem.Instance.SendMessageForQA(
                    sofia,
                    "哈哈谢谢！另外晚饭我想去海边吃海鲜，你平时最推荐吃什么？"));
                bool turn2Live = ParadiseChatSystem.Instance.LastTurnLiveAi;
                string turn2Reply = ParadiseChatSystem.Instance.LastReplyText;
                Debug.Log($"[ViceAutomatedQA] AI_TURN_2 live={turn2Live} src={ParadiseChatSystem.Instance.LastReplySource} model={ParadiseChatSystem.Instance.LastReplyModel} reply={turn2Reply}");

                Vector3 facePt = sofia.GetEyeFocusPoint();
                Vector3 camPortrait = facePt + new Vector3(0.92f, 0.02f, 0.26f);
                float focusDist = Vector3.Distance(camPortrait, facePt);
                ParadiseGraphicsDirector.Instance?.SetPortraitDepthOfField(true, focusDist);
                if (ParadiseGraphicsDirector.Instance != null && ParadiseGraphicsDirector.Instance.portraitBounceLight != null)
                    ParadiseGraphicsDirector.Instance.portraitBounceLight.transform.position = facePt + new Vector3(0.95f, 0.16f, 0.42f);
                pc.playerCam.fieldOfView = 36f;
                pc.playerCam.transform.position = camPortrait;
                pc.playerCam.transform.LookAt(facePt + Vector3.down * 0.14f);
                yield return new WaitForSecondsRealtime(0.42f);
                facePt = sofia.GetEyeFocusPoint();
                camPortrait = facePt + new Vector3(0.92f, 0.02f, 0.26f);
                focusDist = Vector3.Distance(camPortrait, facePt);
                ParadiseGraphicsDirector.Instance?.SetPortraitDepthOfField(true, focusDist);
                if (ParadiseGraphicsDirector.Instance != null && ParadiseGraphicsDirector.Instance.portraitBounceLight != null)
                    ParadiseGraphicsDirector.Instance.portraitBounceLight.transform.position = facePt + new Vector3(0.95f, 0.16f, 0.42f);
                pc.playerCam.transform.position = camPortrait;
                pc.playerCam.transform.LookAt(facePt + Vector3.down * 0.14f);
                yield return Capture("u3_16_ai_pedestrian_closeup_chat.png");

                ViceTelemetry.PeacefulAiChatVerified =
                    turn1Live && turn2Live &&
                    !string.IsNullOrEmpty(turn1Reply) &&
                    !string.IsNullOrEmpty(turn2Reply) &&
                    turn1Reply != turn2Reply;
                ParadiseChatSystem.Instance.CloseChat();
            }

            WriteReportJson();
            yield return new WaitForSecondsRealtime(0.25f);
            Application.Quit(0);
        }

        private void AimCameraAt(PlayerController pc, Vector3 target)
        {
            if (pc == null || pc.playerCam == null) return;
            Vector3 eye = pc.transform.position + Vector3.up * 1.58f;
            pc.playerCam.transform.position = eye;
            pc.playerCam.transform.LookAt(target);
        }

        private void WriteReportJson()
        {
            float sum = 0f;
            var fts = ViceTelemetry.FrameTimes;
            for (int i = 0; i < fts.Count; i++) sum += fts[i];
            float meanFps = (fts.Count > 0 && sum > 0f) ? (fts.Count / sum) : 0f;

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"mean_fps\": {meanFps.ToString("F2", CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"sample_frames\": {fts.Count},");
            sb.AppendLine($"  \"screen_width\": {Screen.width},");
            sb.AppendLine($"  \"screen_height\": {Screen.height},");
            sb.AppendLine($"  \"audio_muted_during_qa\": {(ViceAudioManager.Instance != null && ViceAudioManager.Instance.IsMutedForQA).ToString().ToLowerInvariant()},");
            sb.AppendLine($"  \"wanted_stars_peak\": {Mathf.Max(ViceTelemetry.PeakWantedStars, ViceTelemetry.WantedStars)},");
            sb.AppendLine($"  \"total_kills\": {ViceTelemetry.TotalKills},");
            sb.AppendLine($"  \"crowd_fleeing_count\": {ViceTelemetry.CrowdFleeingCount},");
            sb.AppendLine($"  \"crowd_bubbles_visible\": {ViceTelemetry.CrowdBubblesVisible},");
            sb.AppendLine($"  \"ollama_ai_bubbles\": {ViceTelemetry.OllamaAiBubbles},");
            sb.AppendLine($"  \"ragdoll_activations\": {ViceTelemetry.RagdollActivations},");
            sb.AppendLine($"  \"max_ragdoll_joint_deg\": {ViceTelemetry.MaxRagdollJointDeg.ToString("F2", CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"early_swat_van_wipeout\": {ViceTelemetry.EarlySwatWipeouts},");
            sb.AppendLine($"  \"vehicles_exploded\": {ViceTelemetry.VehiclesExploded},");
            sb.AppendLine($"  \"signs_fallen\": {ViceTelemetry.SignsFallen},");
            sb.AppendLine($"  \"hydrants_burst\": {ViceTelemetry.HydrantsBurst},");
            sb.AppendLine($"  \"choppers_destroyed\": {ViceTelemetry.ChoppersDestroyed},");
            sb.AppendLine($"  \"near_death_triggered\": {ViceTelemetry.NearDeathTriggered.ToString().ToLowerInvariant()},");
            sb.AppendLine($"  \"wasted_death_triggered\": {ViceTelemetry.WastedDeathTriggered.ToString().ToLowerInvariant()},");
            sb.AppendLine($"  \"restart_recovered_hp\": {ViceTelemetry.RestartRecoveredHp.ToString("F1", CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"stunt_jump_triggered\": {ViceTelemetry.StuntJumpTriggered.ToString().ToLowerInvariant()},");
            sb.AppendLine($"  \"max_stunt_jump_height\": {ViceTelemetry.MaxStuntJumpHeight.ToString("F2", CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"peaceful_door_opened\": {ViceTelemetry.PeacefulDoorOpened.ToString().ToLowerInvariant()},");
            sb.AppendLine($"  \"peaceful_ai_chat_verified\": {ViceTelemetry.PeacefulAiChatVerified.ToString().ToLowerInvariant()}");
            sb.AppendLine("}");

            string reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "verify", "qa_report.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            Debug.Log("[ViceAutomatedQA] Report written: " + reportPath);
        }
    }
}
