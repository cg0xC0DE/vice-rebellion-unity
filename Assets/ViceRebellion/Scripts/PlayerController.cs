using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ViceRebellion
{
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public enum ActPhase { Intro360, MotelChore, DoorCuffCG, OceanDriveSandbox, PeacefulSunset }
        public ActPhase CurrentAct { get; private set; } = ActPhase.Intro360;
        public bool InCombatSandbox => CurrentAct == ActPhase.OceanDriveSandbox;
        public bool IsPeacefulSunset => CurrentAct == ActPhase.PeacefulSunset;
        public bool IsFiring { get; private set; }
        public bool IsThirdPerson { get; private set; }
        public bool IsDriving { get; private set; }
        public float RageProgress { get; private set; }
        public bool ChoreFlipped { get; private set; }
        public bool PeacefulChoiceSelected { get; private set; }
        public bool BoughtDressForSol { get; private set; }
        public ParadisePedestrianAI NearbyParadiseNpc { get; private set; }
        public bool NearBoutique { get; private set; }
        public float MinigunSpin { get; private set; }
        public float RecoilHeat { get; private set; }
        public GameObject ActiveVehicle { get; private set; }
        public float CurrentCarSpeedAbs => Mathf.Abs(_carSpeed);
        public GameObject NearbyDrivableCar { get; private set; }
        public RoadsidePickupNPC NearbyPickupLady { get; private set; }
        public bool ShowIntroNameCard => CurrentAct == ActPhase.Intro360 && _introTimer >= 0.20f && _introTimer <= 4.35f;

        [Header("Scene References (Wired by ViceSceneBuilder)")]
        public Camera playerCam;
        public GameObject trevorBody;
        public GameObject wifeSol;
        public Transform motelDoor;
        public GameObject laundryBasket;
        public GameObject fpMinigunRig;
        public Transform minigunBarrels;
        public Transform minigunMuzzle;
        public GameObject muscleCar;
        public GameObject doorCopActor;

        private CharacterController _cc;
        private HumanoidAutoSkinner _trevorSkinner;
        private HumanoidAutoSkinner _solSkinner;
        private RagdollController _trevorRagdoll;
        private GameObject _trevorRespawnTemplate;
        private float _yaw = -90f;
        private float _pitch = 4f;
        private float _vertVel = 0f;
        private float _fireCooldown = 0f;
        private float _stepTimer = 0f;
        private float _carSpeed = 0f;
        private float _introTimer = 0f;
        private Vector3 _sandboxSpawn = new Vector3(7.5f, 0.16f, 15.9f);
        private float _jumpPeakY = 0f;
        private float _camShakeAmp = 0f;
        private float _recoilPitchKick = 0f;
        private float _recoilYawKick = 0f;
        private float _muzzleFlashTimer = 0f;
        private GameObject _muzzleFlashObj;
        private Light _muzzleLight;
        private AudioSource _minigunSpinAudio;
        private AudioSource _carEngineAudio;

        public void SetQaMinigunSpin(float spin) => MinigunSpin = Mathf.Clamp01(spin);

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
        }

        private void Start()
        {
            if (playerCam == null) playerCam = Camera.main;
            ViceAudioManager.Instance?.EnsureLowPassOnCamera(playerCam);

            if (trevorBody != null)
            {
                // Preserve clean unskinned template so Respawn restores visible 3rd-person / driver Trevor!
                _trevorRespawnTemplate = Instantiate(trevorBody);
                _trevorRespawnTemplate.name = "TrevorRespawnTemplate";
                _trevorRespawnTemplate.SetActive(false);

                _trevorSkinner = trevorBody.GetComponent<HumanoidAutoSkinner>() ?? trevorBody.AddComponent<HumanoidAutoSkinner>();
                _trevorSkinner.BuildSkeletonAndSkin();
                _trevorRagdoll = trevorBody.GetComponent<RagdollController>() ?? trevorBody.AddComponent<RagdollController>();
            }
            if (wifeSol != null)
            {
                _solSkinner = wifeSol.GetComponent<HumanoidAutoSkinner>() ?? wifeSol.AddComponent<HumanoidAutoSkinner>();
                _solSkinner.BuildSkeletonAndSkin();
            }

            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            EnsureMuzzleFlashRig();

            if (ViceAudioManager.Instance != null && ViceAudioManager.Instance.minigunSpin != null)
            {
                _minigunSpinAudio = gameObject.AddComponent<AudioSource>();
                _minigunSpinAudio.clip = ViceAudioManager.Instance.minigunSpin;
                _minigunSpinAudio.loop = true;
                _minigunSpinAudio.spatialBlend = 0f;
                _minigunSpinAudio.playOnAwake = false;
                _minigunSpinAudio.volume = 0f;
            }
            if (ViceAudioManager.Instance != null && ViceAudioManager.Instance.v8EngineLoop != null)
            {
                _carEngineAudio = gameObject.AddComponent<AudioSource>();
                _carEngineAudio.clip = ViceAudioManager.Instance.v8EngineLoop;
                _carEngineAudio.loop = true;
                _carEngineAudio.spatialBlend = 0f;
                _carEngineAudio.playOnAwake = false;
                _carEngineAudio.volume = 0f;
            }

            if (!ViceTelemetry.DetectSilentMode())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorIntro,
                "老崔：见鬼！刚睁眼就听见娘们嚷嚷着让老子出去买衣服？", 4.4f, true);
        }

        public Vector3 GetBodyCenter() => transform.position + Vector3.up * 1.15f;

        private void Update()
        {
            var vitals = GetComponent<PlayerVitals>();
            if (vitals != null && vitals.IsDead)
            {
                IsFiring = false;
                if (playerCam != null && trevorBody != null)
                {
                    Vector3 deathCamGoal = trevorBody.transform.position + new Vector3(-3.8f, 2.7f, -3.2f);
                    playerCam.transform.position = Vector3.Lerp(playerCam.transform.position, deathCamGoal, Time.unscaledDeltaTime * 3.5f);
                    playerCam.transform.LookAt(trevorBody.transform.position + Vector3.up * 0.45f);
                }
                return;
            }

            // Wife Sol animation always ticks in motel and faces Trevor dynamically
            if (wifeSol != null)
            {
                if (CurrentAct == ActPhase.Intro360 || CurrentAct == ActPhase.MotelChore)
                {
                    Vector3 toPlayer = transform.position - wifeSol.transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.04f)
                        wifeSol.transform.rotation = Quaternion.Slerp(wifeSol.transform.rotation, Quaternion.LookRotation(toPlayer.normalized), Time.deltaTime * 6f);
                }
                _solSkinner?.PoseWifeNagOr911(Time.time, ChoreFlipped);
            }

            _camShakeAmp = Mathf.MoveTowards(_camShakeAmp, 0f, Time.deltaTime * 0.24f);
            _recoilPitchKick = Mathf.MoveTowards(_recoilPitchKick, 0f, Time.deltaTime * 16f);
            _recoilYawKick = Mathf.MoveTowards(_recoilYawKick, 0f, Time.deltaTime * 18f);
            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f)
                {
                    if (_muzzleFlashObj != null) _muzzleFlashObj.SetActive(false);
                    if (_muzzleLight != null) _muzzleLight.intensity = 0f;
                }
            }

            if (CurrentAct == ActPhase.Intro360)
            {
                UpdateIntro360();
                return;
            }

            if (CurrentAct == ActPhase.DoorCuffCG)
            {
                return;
            }

            if (CurrentAct == ActPhase.PeacefulSunset && ParadiseChatSystem.Instance != null && ParadiseChatSystem.Instance.IsChatOpen)
            {
                if (!ViceAutomatedQA.IsRunning && ParadiseChatSystem.Instance.ActiveNpc != null && playerCam != null)
                {
                    Vector3 eyeFocus = ParadiseChatSystem.Instance.ActiveNpc.GetEyeFocusPoint();
                    Vector3 toPlayer = (transform.position + Vector3.up * 1.56f - eyeFocus);
                    toPlayer.y = 0f;
                    Vector3 dir = toPlayer.sqrMagnitude > 0.02f ? toPlayer.normalized : Vector3.forward;
                    Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 camGoal = eyeFocus + dir * 1.48f + right * 0.22f + Vector3.down * 0.03f;
                    playerCam.transform.position = Vector3.Lerp(playerCam.transform.position, camGoal, Time.deltaTime * 6f);
                    playerCam.transform.rotation = Quaternion.Slerp(playerCam.transform.rotation, Quaternion.LookRotation((eyeFocus - camGoal).normalized), Time.deltaTime * 7f);
                    playerCam.fieldOfView = Mathf.Lerp(playerCam.fieldOfView, 46f, Time.deltaTime * 6f);
                    if (ParadiseGraphicsDirector.Instance != null && ParadiseGraphicsDirector.Instance.portraitBounceLight != null)
                        ParadiseGraphicsDirector.Instance.portraitBounceLight.transform.position = eyeFocus + dir * 1.10f + right * 0.34f + Vector3.up * 0.14f;
                }
                return;
            }

            if (ViceInput.KeyDown(Key.Escape))
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }

            if (ViceInput.KeyDown(Key.V) && !IsDriving)
                SetThirdPerson(!IsThirdPerson);

            if (IsDriving)
                UpdateDriving();
            else
                UpdateFootControl();
        }

        private void UpdateIntro360()
        {
            _introTimer += Time.deltaTime;
            if (trevorBody != null)
            {
                trevorBody.transform.position = new Vector3(transform.position.x, 0.14f, transform.position.z);
                trevorBody.transform.rotation = Quaternion.Euler(0f, -142f, 0f);
            }
            Vector3 trevorPos = trevorBody != null ? trevorBody.transform.position : transform.position;
            Vector3 fwd = trevorBody != null ? trevorBody.transform.forward : (Quaternion.Euler(0f, -142f, 0f) * Vector3.forward);
            Vector3 right = trevorBody != null ? trevorBody.transform.right : (Quaternion.Euler(0f, -142f, 0f) * Vector3.right);
            Vector3 focusPt = trevorPos + Vector3.up * 1.12f;

            if (_introTimer <= 4.2f)
            {
                // Phase A: Upright Southern Redneck frontal hero shot + head scratch!
                if (trevorBody != null) trevorBody.SetActive(true);
                float kA = Mathf.SmoothStep(0f, 1f, _introTimer / 4.2f);
                float scratchW = _introTimer < 0.35f ? Mathf.Clamp01(_introTimer / 0.35f) : (_introTimer < 3.45f ? 1f : Mathf.Clamp01((4.15f - _introTimer) / 0.70f));
                _trevorSkinner?.PoseIntroScratchHead(Time.time, scratchW);

                float dist = Mathf.Lerp(2.15f, 1.78f, kA);
                Vector3 camPos = trevorPos + fwd * dist + right * 0.08f + Vector3.up * 1.12f;
                camPos.x = Mathf.Clamp(camPos.x, 11.4f, 18.0f);
                camPos.z = Mathf.Clamp(camPos.z, 13.7f, 19.5f);
                playerCam.transform.position = camPos;
                playerCam.transform.LookAt(focusPt);
                playerCam.fieldOfView = 44f;
            }
            else
            {
                // Phase B (4.2s .. 6.4s): Push in, orbit smoothly around shoulder & enter 1st-person POV!
                float kB = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_introTimer - 4.2f) / 2.2f));
                _trevorSkinner?.PoseIntroScratchHead(Time.time, 0f);
                if (trevorBody != null) trevorBody.SetActive(kB < 0.84f);

                float orbitAng = Mathf.Lerp(0f, Mathf.PI, kB);
                float rad = Mathf.Lerp(1.78f, 0f, Mathf.Pow(kB, 0.85f));
                Vector3 arcOffset = (fwd * Mathf.Cos(orbitAng) + right * Mathf.Sin(orbitAng)) * rad;
                Vector3 eyeGoal = transform.position + Vector3.up * 1.58f;
                Vector3 camPos = Vector3.Lerp(trevorPos + Vector3.up * 1.12f, eyeGoal, kB) + arcOffset;
                camPos.x = Mathf.Clamp(camPos.x, 11.4f, 18.0f);
                camPos.z = Mathf.Clamp(camPos.z, 13.7f, 19.5f);
                playerCam.transform.position = camPos;

                Vector3 phaseAEndPos = trevorPos + fwd * 1.78f + right * 0.08f + Vector3.up * 1.12f;
                Quaternion startLook = Quaternion.LookRotation((focusPt - phaseAEndPos).normalized);
                Quaternion povLook = Quaternion.Euler(10f, -142f, 0f);
                playerCam.transform.rotation = Quaternion.Slerp(startLook, povLook, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((kB - 0.12f) / 0.88f)));
                playerCam.fieldOfView = Mathf.Lerp(44f, 66f, kB);
            }

            if (_introTimer >= 6.4f || ViceInput.KeyDown(Key.Space))
                EnterMotelChoreAct();
        }

        public void EnterMotelChoreAct()
        {
            CurrentAct = ActPhase.MotelChore;
            if (trevorBody != null) trevorBody.SetActive(false);
            if (playerCam != null) playerCam.fieldOfView = 66f;
            _yaw = -142f;
            _pitch = 10f;
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voWifeNag01,
                "索尔：崔佛！衣柜里都没几件像样的衣服了，趁着太阳还没落山，赶紧去海滨街帮我买几件回来！", 4.4f, false);
        }

        private void UpdateFootControl()
        {
            // Mouse look
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 md = ViceInput.MouseDelta();
                _yaw += md.x * 0.14f;
                _pitch = Mathf.Clamp(_pitch - md.y * 0.14f, -80f, 82f);
            }

            Vector2 mv = ViceInput.MoveAxes();
            bool sprint = ViceInput.KeyHeld(Key.LeftShift);
            float speed = CurrentAct == ActPhase.PeacefulSunset ? (sprint ? 6.2f : 3.6f) : (sprint ? 7.8f : 5.1f);

            Vector3 fwd = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
            Vector3 move = (fwd * mv.y + right * mv.x) * speed;

            if (_cc.isGrounded)
            {
                _vertVel = -1.5f;
                if (ViceInput.KeyDown(Key.Space)) _vertVel = 6.2f;
            }
            else
            {
                _vertVel += Physics.gravity.y * 1.4f * Time.deltaTime;
            }
            move.y = _vertVel;
            _cc.Move(move * Time.deltaTime);

            // Footstep foley (wood inside motel, street outdoors)
            if (_cc.isGrounded && mv.sqrMagnitude > 0.1f)
            {
                _stepTimer -= Time.deltaTime * (sprint ? 1.45f : 1f);
                if (_stepTimer <= 0f)
                {
                    _stepTimer = 0.40f;
                    var vm = ViceAudioManager.Instance;
                    if (vm != null)
                    {
                        var bank = transform.position.x > 10.6f ? vm.footstepsWood : vm.footstepsStreet;
                        if (bank != null && bank.Length > 0)
                            vm.PlayAt(bank[Random.Range(0, bank.Length)], transform.position, 0.34f, 0.92f, 1.08f, 18f);
                    }
                }
            }

            // Motel Interactions: Dual Story Branch
            if (CurrentAct == ActPhase.MotelChore)
            {
                if (!ChoreFlipped && !PeacefulChoiceSelected)
                {
                    if (ViceInput.KeyDown(Key.Digit1))
                        ChoosePeacefulShopping();
                    else if (ViceInput.KeyDown(Key.Digit2) || ViceInput.KeyDown(Key.E))
                        FlipLaundryAndSmashRoom();
                }

                // Approaching motel doorway (+10.57, 1.27, 15.95) leads either into Sunset Paradise (Branch 1) or Door Cuff CG (Branch 2)!
                if (transform.position.x < 12.1f && Mathf.Abs(transform.position.z - 15.95f) < 2.2f)
                {
                    if (PeacefulChoiceSelected)
                        StartCoroutine(PlayPeacefulDoorReveal());
                    else if (ChoreFlipped)
                        StartCoroutine(PlayDoorCuffRageCG());
                }
            }

            // Peaceful Sunset Citizen Chat & Boutique Interactions
            NearbyParadiseNpc = null;
            NearBoutique = false;
            if (CurrentAct == ActPhase.PeacefulSunset)
            {
                float bestNpcD = 4.2f;
                foreach (var npc in ParadisePedestrianAI.All)
                {
                    if (npc == null || !npc.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(transform.position, npc.transform.position);
                    if (d < bestNpcD) { bestNpcD = d; NearbyParadiseNpc = npc; }
                }
                var bFocus = ParadiseGraphicsDirector.Instance != null ? ParadiseGraphicsDirector.Instance.boutiqueFocus : null;
                if (bFocus != null && Vector3.Distance(transform.position, bFocus.position) < 3.8f)
                    NearBoutique = true;

                if (ViceInput.KeyDown(Key.E))
                {
                    if (NearbyParadiseNpc != null)
                        ParadiseChatSystem.Instance?.OpenChat(NearbyParadiseNpc);
                    else if (NearBoutique && !BoughtDressForSol)
                    {
                        BoughtDressForSol = true;
                        ViceHUD.Instance?.ShowBanner("已为索尔挑好夕阳度假礼服！按 [F2] 可切换暴走线", new Color(1f, 0.80f, 0.36f), 4.0f);
                    }
                }
                if (ViceInput.KeyDown(Key.F2))
                    SwitchPeacefulToChaosMode();
            }

            // Enter Muscle Car or any unexploded road vehicle on F (enabled in both Peaceful Sunset cruising & Combat Sandbox)
            bool canDrive = InCombatSandbox || IsPeacefulSunset;
            NearbyDrivableCar = canDrive ? FindNearestDrivableCar() : null;
            NearbyPickupLady = null;
            if (canDrive && ViceInput.KeyDown(Key.F) && NearbyDrivableCar != null)
                EnterVehicle(NearbyDrivableCar);

            // First/Third person camera positioning + Minigun handling
            if (trevorBody != null)
            {
                trevorBody.SetActive(IsThirdPerson);
                trevorBody.transform.position = transform.position;
                trevorBody.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                if (IsThirdPerson)
                    _trevorSkinner?.PoseCombatAim(Time.time, Time.time * 9f, mv.sqrMagnitude > 0.1f);
            }

            float aimFov = ViceInput.RightMouseHeld() ? 46f : 66f;
            playerCam.fieldOfView = Mathf.Lerp(playerCam.fieldOfView, aimFov, Time.deltaTime * 10f);

            if (!IsThirdPerson)
            {
                Vector3 shakeOffset = (!ViceAutomatedQA.IsRunning && _camShakeAmp > 0.0005f)
                    ? new Vector3(Random.Range(-_camShakeAmp, _camShakeAmp), Random.Range(-_camShakeAmp, _camShakeAmp), Random.Range(-_camShakeAmp * 0.5f, _camShakeAmp * 0.5f))
                    : Vector3.zero;
                float pitchShake = (!ViceAutomatedQA.IsRunning) ? _recoilPitchKick : 0f;
                float yawShake = (!ViceAutomatedQA.IsRunning) ? _recoilYawKick : 0f;
                playerCam.transform.position = transform.position + Vector3.up * 1.58f + shakeOffset;
                playerCam.transform.rotation = Quaternion.Euler(_pitch + pitchShake, _yaw + yawShake, 0f);
                if (fpMinigunRig != null && InCombatSandbox)
                {
                    fpMinigunRig.SetActive(true);
                    float vib = (!ViceAutomatedQA.IsRunning) ? (MinigunSpin * 0.0045f + (IsFiring ? 0.007f : 0f)) : 0f;
                    float kickZ = IsFiring ? Mathf.Abs(Mathf.Sin(Time.time * 46f)) * 0.022f : 0f;
                    PositionFpMinigun(vib, kickZ);
                }
            }
            else
            {
                if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
                Vector3 pivot = transform.position + Vector3.up * 1.48f;
                Vector3 dir = Quaternion.Euler(_pitch * 0.65f, _yaw, 0f) * Vector3.back;
                playerCam.transform.position = pivot + dir * 3.4f + playerCam.transform.right * 0.45f;
                playerCam.transform.LookAt(pivot + Vector3.forward * 0.01f);
            }

            // Minigun 0.48s electric spool-up, 0.85s coast-down, Z-spin barrels, 14 Hz fire & multi-axis recoil
            if (InCombatSandbox)
            {
                bool triggerHeld = ViceInput.LeftMouseHeld();
                if (!ViceAutomatedQA.IsRunning)
                {
                    if (triggerHeld) MinigunSpin = Mathf.MoveTowards(MinigunSpin, 1f, Time.deltaTime / 0.48f);
                    else MinigunSpin = Mathf.MoveTowards(MinigunSpin, 0f, Time.deltaTime / 0.85f);
                }

                if (minigunBarrels != null && MinigunSpin > 0.01f)
                    minigunBarrels.Rotate(0f, 0f, 2600f * MinigunSpin * Time.deltaTime, Space.Self);

                IsFiring = triggerHeld && MinigunSpin >= 0.88f;
                if (IsFiring) RecoilHeat = Mathf.MoveTowards(RecoilHeat, 1f, Time.deltaTime * 1.35f);
                else RecoilHeat = Mathf.MoveTowards(RecoilHeat, 0f, Time.deltaTime * 2.6f);

                if (IsFiring)
                {
                    _fireCooldown -= Time.deltaTime;
                    if (_fireCooldown <= 0f)
                    {
                        _fireCooldown = 1f / 14f;
                        FireMinigunRound(playerCam.transform.position, playerCam.transform.forward);
                    }
                }
                else
                {
                    _fireCooldown = 0f;
                }

                if (_minigunSpinAudio != null)
                {
                    bool allowAudio = !(ViceAudioManager.Instance != null && ViceAudioManager.Instance.IsMutedForQA) && !ViceTelemetry.DetectSilentMode();
                    if (allowAudio && MinigunSpin > 0.02f)
                    {
                        if (!_minigunSpinAudio.isPlaying) _minigunSpinAudio.Play();
                        _minigunSpinAudio.volume = MinigunSpin * 0.36f;
                        _minigunSpinAudio.pitch = 0.72f + MinigunSpin * 0.58f;
                    }
                    else
                    {
                        _minigunSpinAudio.volume = 0f;
                        if (_minigunSpinAudio.isPlaying) _minigunSpinAudio.Pause();
                    }
                }
            }
        }

        public void ChoosePeacefulShopping()
        {
            if (ChoreFlipped || PeacefulChoiceSelected) return;
            PeacefulChoiceSelected = true;
            if (doorCopActor != null) doorCopActor.SetActive(false);
            ViceHUD.Instance?.ClearNeonDialogue();
            ViceAudioManager.Instance?.ClearSubtitle();
            StartCoroutine(OpenMotelDoorSmooth());
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance?.voSolPeacefulOk,
                "索尔：哟，今天这么体贴？行，门开着呢，外头夕阳正好，帮我挑件好看的回来！", 4.5f, false);
            ViceHUD.Instance?.ShowBanner("已选择和平逛街线 · 走出房门欣赏迈阿密夕阳海岸", new Color(1f, 0.82f, 0.42f), 3.8f);
        }

        private IEnumerator OpenMotelDoorSmooth()
        {
            float t = 0f;
            while (t < 0.65f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.65f);
                if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 108f, k), 0f);
                yield return null;
            }
        }

        private bool _peacefulDoorRunning = false;

        public IEnumerator PlayPeacefulDoorReveal()
        {
            if (_peacefulDoorRunning || CurrentAct == ActPhase.PeacefulSunset) yield break;
            _peacefulDoorRunning = true;
            CurrentAct = ActPhase.PeacefulSunset;
            ViceTelemetry.PeacefulDoorOpened = true;
            ViceHUD.Instance?.ClearBanner();
            ViceHUD.Instance?.ClearNeonDialogue();
            ViceAudioManager.Instance?.ClearSubtitle();
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            if (doorCopActor != null) doorCopActor.SetActive(false);
            if (WantedDirector.Instance != null)
            {
                WantedDirector.Instance.pauseAutoWaves = true;
                WantedDirector.Instance.ResetForPlayerRespawn();
            }
            ParadiseGraphicsDirector.Instance?.SetPeacefulUltra(true);
            if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, 108f, 0f);

            Vector3 startPos = transform.position;
            Vector3 exitGoal = new Vector3(8.6f, 0.16f, 15.9f);
            float dur = 1.25f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, elapsed / dur);
                _cc.enabled = false;
                transform.position = Vector3.Lerp(startPos, exitGoal, k);
                _cc.enabled = true;
                _yaw = Mathf.LerpAngle(_yaw, -90f, k);
                _pitch = Mathf.Lerp(_pitch, 1f, k);
                if (playerCam != null)
                {
                    playerCam.transform.position = transform.position + Vector3.up * 1.58f;
                    playerCam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                }
                yield return null;
            }
            _yaw = -90f;
            _pitch = 1f;
            _peacefulDoorRunning = false;
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance?.voTrevorSunsetWow,
                "老崔：哇……迈阿密傍晚这片海景和夕阳，今天倒真是值得出来走一趟。", 4.5f, true);
        }

        public void EnterPeacefulSunsetForQA()
        {
            PeacefulChoiceSelected = true;
            ChoreFlipped = false;
            IsDriving = false;
            IsThirdPerson = false;
            ActiveVehicle = null;
            _cc.enabled = true;
            ViceHUD.Instance?.ClearBanner();
            ViceHUD.Instance?.ClearNeonDialogue();
            ViceAudioManager.Instance?.ClearSubtitle();
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            if (trevorBody != null) trevorBody.SetActive(false);
            if (doorCopActor != null) doorCopActor.SetActive(false);
            if (WantedDirector.Instance != null)
            {
                WantedDirector.Instance.pauseAutoWaves = true;
                WantedDirector.Instance.ResetForPlayerRespawn();
            }
            ParadiseGraphicsDirector.Instance?.SetPeacefulUltra(true);
            if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, 108f, 0f);
            CurrentAct = ActPhase.PeacefulSunset;
            ViceTelemetry.PeacefulDoorOpened = true;
        }

        public void ResetToMotelDualChoiceForQA()
        {
            ParadiseChatSystem.Instance?.CloseChat();
            ParadiseGraphicsDirector.Instance?.SetPeacefulUltra(false);
            ViceHUD.Instance?.ClearBanner();
            ViceHUD.Instance?.ClearNeonDialogue();
            ViceAudioManager.Instance?.ClearSubtitle();
            if (doorCopActor != null) doorCopActor.SetActive(false);
            if (WantedDirector.Instance != null)
            {
                WantedDirector.Instance.pauseAutoWaves = true;
                WantedDirector.Instance.ResetForPlayerRespawn();
            }
            IsDriving = false;
            IsThirdPerson = false;
            ActiveVehicle = null;
            ChoreFlipped = false;
            PeacefulChoiceSelected = false;
            _peacefulDoorRunning = false;
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            if (trevorBody != null) trevorBody.SetActive(false);
            if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, 0f, 0f);
            _cc.enabled = false;
            transform.position = new Vector3(15.6f, 0.24f, 17.66f);
            _cc.enabled = true;
            EnterMotelChoreAct();
        }

        public void SwitchPeacefulToChaosMode()
        {
            ParadiseChatSystem.Instance?.CloseChat();
            ParadiseGraphicsDirector.Instance?.SetPeacefulUltra(false);
            if (WantedDirector.Instance != null) WantedDirector.Instance.pauseAutoWaves = false;
            ChoreFlipped = true;
            PeacefulChoiceSelected = false;
            FinishDoorCGAndEquipMinigun();
        }

        public void FlipLaundryAndSmashRoom()
        {
            if (ChoreFlipped) return;
            ChoreFlipped = true;
            ViceAudioManager.Instance?.Play2D(ViceAudioManager.Instance.laundryCrash, 0.85f);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorFlip,
                "老崔：去他的叠衣服！老子今天就要掀翻这破屋子！", 3.6f, true);

            if (laundryBasket != null)
            {
                var rbs = laundryBasket.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in rbs)
                {
                    rb.isKinematic = false;
                    rb.AddForce(new Vector3(0.4f, 3.6f, 0.4f) * rb.mass + Random.insideUnitSphere * (0.8f * rb.mass), ForceMode.Impulse);
                    rb.AddTorque(Random.onUnitSphere * 8f, ForceMode.Impulse);
                }
            }
            // Smash nearby motel props automatically with laundry blast
            foreach (var dp in FindObjectsByType<DestructibleProp>(FindObjectsSortMode.None))
            {
                if (Vector3.Distance(dp.transform.position, transform.position) < 6.5f)
                    dp.TakeDamage(55f, dp.transform.position, new Vector3(-180f, 140f, 60f), "melee");
            }

            StartCoroutine(DelayedWife911());
        }

        private IEnumerator DelayedWife911()
        {
            yield return new WaitForSeconds(1.2f);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voWife911,
                "索尔：911吗？！这个疯子砸烂了一切，快来抓他！", 3.8f, false);
        }

        public IEnumerator PlayDoorCuffRageCG()
        {
            if (CurrentAct == ActPhase.DoorCuffCG || InCombatSandbox) yield break;
            CurrentAct = ActPhase.DoorCuffCG;
            RageProgress = 0f;
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            _cc.enabled = false;
            transform.position = new Vector3(12.25f, 0.14f, 15.95f);
            _cc.enabled = true;

            if (doorCopActor != null)
            {
                doorCopActor.SetActive(true);
                doorCopActor.transform.position = new Vector3(10.15f, 0.14f, 15.95f);
                doorCopActor.transform.rotation = Quaternion.LookRotation(Vector3.right);
            }

            var doorCopSkin = doorCopActor != null ? (doorCopActor.GetComponent<HumanoidAutoSkinner>() ?? doorCopActor.AddComponent<HumanoidAutoSkinner>()) : null;
            if (doorCopSkin != null && doorCopActor.transform.childCount > 0) doorCopSkin.BuildSkeletonAndSkin();
            if (doorCopActor != null)
            {
                var copAgent = doorCopActor.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (copAgent != null) copAgent.enabled = false;
            }

            // Beat 1 (0 -> 0.72s): Kick door open & Cop storms inside toward Trevor
            ViceAudioManager.Instance?.Play2D(ViceAudioManager.Instance.doorKick, 0.90f);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voCopFreeze,
                "迈阿密警探：别动！把手举起来趴在地上！！", 2.8f, true);
            float b1 = 0f;
            Vector3 copStart = new Vector3(10.15f, 0.14f, 15.95f);
            Vector3 copLunge = new Vector3(11.35f, 0.14f, 15.95f);
            while (b1 < 0.72f)
            {
                b1 += Time.deltaTime;
                float k = Mathf.Clamp01(b1 / 0.72f);
                if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-8f, -96f, Mathf.SmoothStep(0f, 1f, k)), 0f);
                if (doorCopActor != null) doorCopActor.transform.position = Vector3.Lerp(copStart, copLunge, Mathf.SmoothStep(0f, 1f, k));
                doorCopSkin?.PoseCuffOverPlayer(Time.time);
                Vector3 camEye = transform.position + Vector3.up * 1.56f;
                playerCam.transform.position = camEye;
                Vector3 copChest = (doorCopActor != null ? doorCopActor.transform.position : copLunge) + Vector3.up * 1.32f;
                playerCam.transform.rotation = Quaternion.LookRotation((copChest - camEye).normalized);
                yield return null;
            }

            // Beat 2 (0.72 -> 2.45s): Slammed face-down / pinned low at y=0.40m with camera roll, cuffed while glaring up at Cop
            ViceAudioManager.Instance?.Play2D(ViceAudioManager.Instance.handcuffClick, 0.92f);
            ViceHUD.Instance?.ShowBanner("被按倒在地扣上手铐！暴怒值狂飙中...", new Color(1f, 0.34f, 0.25f), 1.8f);
            float b2 = 0f;
            Vector3 trevorDownPos = new Vector3(12.05f, 0.14f, 15.95f);
            while (b2 < 1.73f)
            {
                b2 += Time.deltaTime;
                float k = Mathf.Clamp01(b2 / 1.73f);
                RageProgress = Mathf.Lerp(0f, 0.85f, k);
                transform.position = Vector3.Lerp(new Vector3(12.25f, 0.14f, 15.95f), trevorDownPos, Mathf.Min(1f, k * 2.4f));
                doorCopSkin?.PoseCuffOverPlayer(Time.time);
                float camH = Mathf.Lerp(1.56f, 0.40f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 2.2f)));
                float slamShake = (k < 0.35f) ? Mathf.Sin(b2 * 45f) * 0.035f * (1f - k * 2.8f) : 0f;
                float roll = Mathf.Lerp(0f, 16f, Mathf.Sin(Mathf.Min(1f, k * 1.8f) * Mathf.PI * 0.5f));
                Vector3 camPos = transform.position + new Vector3(slamShake, camH, slamShake * 0.5f);
                Vector3 lookTarget = (doorCopActor != null ? doorCopActor.transform.position : copLunge) + new Vector3(0.08f, 1.18f, 0f);
                Quaternion baseLook = Quaternion.LookRotation((lookTarget - camPos).normalized);
                playerCam.transform.position = camPos;
                playerCam.transform.rotation = baseLook * Quaternion.Euler(0f, 0f, roll);
                yield return null;
            }

            // Beat 3 (2.45 -> 3.45s): RAGE 100%! Trevor springs up & throws Cop ragdoll out through open doorway!
            RageProgress = 1f;
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorRage,
                "老崔：区区破手铐也想按住老子？！给我滚出这扇门！！", 3.8f, true);
            if (doorCopActor != null)
            {
                var ec = doorCopActor.GetComponent<EnemyCombatAI>();
                if (ec != null) ec.Die(doorCopActor.transform.position + Vector3.up, new Vector3(-420f, 190f, -65f));
            }
            float b3 = 0f;
            while (b3 < 1.0f)
            {
                b3 += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, b3 / 1.0f);
                float camH = Mathf.Lerp(0.40f, 1.58f, k);
                float roll = Mathf.Lerp(16f, 0f, k);
                Vector3 camPos = transform.position + Vector3.up * camH;
                Vector3 outLook = new Vector3(8.5f, 1.20f, 15.9f);
                playerCam.transform.position = camPos;
                playerCam.transform.rotation = Quaternion.LookRotation((outLook - camPos).normalized) * Quaternion.Euler(0f, 0f, roll);
                yield return null;
            }

            // Beat 4 (3.45 -> 4.70s): Continuous walk out through open doorway onto Ocean Drive while raising M134 Minigun!
            Vector3 walkStart = transform.position;
            Vector3 walkGoal = _sandboxSpawn;
            if (fpMinigunRig != null && !IsThirdPerson) fpMinigunRig.SetActive(true);
            float b4 = 0f;
            while (b4 < 1.25f)
            {
                b4 += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, b4 / 1.25f);
                _cc.enabled = false;
                transform.position = Vector3.Lerp(walkStart, walkGoal, k);
                _cc.enabled = true;
                float bob = Mathf.Sin(b4 * 12f) * 0.045f * (1f - k * 0.5f);
                playerCam.transform.position = transform.position + Vector3.up * (1.58f + bob);
                playerCam.transform.rotation = Quaternion.Euler(Mathf.Lerp(4f, 2f, k), -90f, 0f);
                if (fpMinigunRig != null && fpMinigunRig.activeInHierarchy)
                {
                    Vector3 gunLocal = Vector3.Lerp(new Vector3(0.28f, -0.44f, 0.14f), new Vector3(0.24f, -0.14f, -0.08f), k);
                    fpMinigunRig.transform.position = playerCam.transform.TransformPoint(gunLocal);
                    fpMinigunRig.transform.rotation = playerCam.transform.rotation * Quaternion.Euler(-4.5f, 188.5f, 0f);
                }
                yield return null;
            }

            FinishDoorCGAndEquipMinigun();
        }

        public void FinishDoorCGAndEquipMinigun()
        {
            if (motelDoor != null) motelDoor.localRotation = Quaternion.Euler(0f, -96f, 0f);
            CurrentAct = ActPhase.OceanDriveSandbox;
            RageProgress = 0f;
            _cc.enabled = false;
            transform.position = _sandboxSpawn;
            _cc.enabled = true;
            _yaw = -90f;
            _pitch = 2f;
            if (fpMinigunRig != null && !IsThirdPerson) fpMinigunRig.SetActive(true);
            ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorMinigun,
                "老崔：加特林在手！今天让整条迈阿密大道炸开花！！", 3.8f, false);
            CrowdPanicManager.Instance?.TriggerGlobalPanic(transform.position, "panic");
            WantedDirector.Instance?.BeginChase(2);
        }

        private void EnsureMuzzleFlashRig()
        {
            if (_muzzleFlashObj != null || minigunMuzzle == null) return;
            _muzzleFlashObj = new GameObject("MinigunMuzzleStarFlare");
            _muzzleFlashObj.transform.SetParent(minigunMuzzle, false);
            _muzzleFlashObj.transform.localPosition = new Vector3(0f, 0f, -0.06f);

            var flashMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
            flashMat.color = new Color(1f, 0.74f, 0.20f, 0.92f);
            if (flashMat.HasProperty("_BaseColor")) flashMat.SetColor("_BaseColor", new Color(1f, 0.74f, 0.20f, 0.92f));
            if (flashMat.HasProperty("_Surface")) { flashMat.SetFloat("_Surface", 1f); flashMat.SetFloat("_Blend", 2f); flashMat.SetFloat("_ZWrite", 0f); flashMat.renderQueue = 3050; }
            flashMat.EnableKeyword("_EMISSION");
            flashMat.SetColor("_EmissionColor", new Color(9f, 3.8f, 0.65f));

            var coreMat = new Material(flashMat);
            coreMat.color = Color.white;
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.72f, 0.98f));
            coreMat.SetColor("_EmissionColor", new Color(15f, 11f, 5.5f));

            for (int i = 0; i < 6; i++)
            {
                var ray = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ray.GetComponent<Collider>());
                ray.transform.SetParent(_muzzleFlashObj.transform, false);
                float ang = i * 60f;
                ray.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                ray.transform.localPosition = Quaternion.Euler(0f, 0f, ang) * new Vector3(0f, 0.09f, -0.03f);
                ray.transform.localScale = new Vector3(0.024f, 0.19f, 0.06f);
                ray.GetComponent<Renderer>().sharedMaterial = flashMat;
            }
            var jetCone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(jetCone.GetComponent<Collider>());
            jetCone.transform.SetParent(_muzzleFlashObj.transform, false);
            jetCone.transform.localPosition = new Vector3(0f, 0f, -0.16f);
            jetCone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            jetCone.transform.localScale = new Vector3(0.065f, 0.17f, 0.065f);
            jetCone.GetComponent<Renderer>().sharedMaterial = flashMat;

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(_muzzleFlashObj.transform, false);
            core.transform.localScale = new Vector3(0.10f, 0.10f, 0.18f);
            core.GetComponent<Renderer>().sharedMaterial = coreMat;

            var lgo = new GameObject("MinigunMuzzleLight");
            lgo.transform.SetParent(minigunMuzzle, false);
            lgo.transform.localPosition = new Vector3(0f, 0f, -0.14f);
            _muzzleLight = lgo.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = new Color(1f, 0.68f, 0.22f);
            _muzzleLight.range = 10f;
            _muzzleLight.intensity = 0f;

            _muzzleFlashObj.SetActive(false);
        }

        public void FireMinigunRound(Vector3 origin, Vector3 dir)
        {
            EnsureMuzzleFlashRig();
            Vector3 spreadDir = (dir + new Vector3(Random.Range(-0.022f, 0.022f), Random.Range(-0.018f, 0.018f), Random.Range(-0.022f, 0.022f))).normalized;
            Vector3 muzzle = (minigunMuzzle != null && fpMinigunRig != null && fpMinigunRig.activeInHierarchy)
                ? minigunMuzzle.position
                : origin + dir * 0.75f + playerCam.transform.right * 0.22f - playerCam.transform.up * 0.14f;

            ViceAudioManager.Instance?.PlayAt(ViceAudioManager.Instance.minigunFire, muzzle, 0.56f, 0.94f, 1.08f, 65f);
            if (Random.value < 0.75f) ViceVfxFactory.SpawnShellCasing(muzzle - dir * 0.35f, playerCam.transform.right);
            ViceVfxFactory.SpawnMuzzleBlast(muzzle, spreadDir);

            _muzzleFlashTimer = 0.085f;
            if (_muzzleFlashObj != null)
            {
                _muzzleFlashObj.SetActive(true);
                float sc = Random.Range(0.68f, 0.95f);
                _muzzleFlashObj.transform.localScale = new Vector3(sc, sc, sc * 1.12f);
                _muzzleFlashObj.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));
            }
            if (_muzzleLight != null) _muzzleLight.intensity = 7.5f;

            if (!ViceAutomatedQA.IsRunning)
            {
                float heatMul = 0.65f + 0.65f * RecoilHeat;
                float climb = Random.Range(0.24f, 0.52f) * heatMul;
                float driftY = (Mathf.PerlinNoise(Time.time * 4.3f, 1.7f) - 0.5f) * 2.1f + Random.Range(-0.42f, 0.42f);
                float driftX = (Mathf.PerlinNoise(Time.time * 5.8f, 9.2f) - 0.5f) * 0.55f;
                _pitch = Mathf.Clamp(_pitch - climb + driftX, -80f, 82f);
                _yaw += driftY * heatMul;
                _camShakeAmp = Mathf.Min(0.055f, _camShakeAmp + 0.026f);
                _recoilPitchKick = Random.Range(-1.35f, 1.35f);
                _recoilYawKick = Random.Range(-1.75f, 1.75f);
            }

            Vector3 endPos = origin + spreadDir * 110f;
            if (Physics.SphereCast(origin, 0.14f, spreadDir, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<PlayerController>() != null)
                {
                    if (Physics.Raycast(hit.point + spreadDir * 0.2f, spreadDir, out RaycastHit hit2, 110f))
                        hit = hit2;
                }
                endPos = hit.point;
                var dmg = hit.collider.GetComponentInParent<IDamageable>();
                if (dmg != null)
                    dmg.TakeDamage(32f, hit.point, spreadDir * 240f, "minigun");
                else
                    ViceVfxFactory.SpawnImpactSparks(hit.point, hit.normal, new Color(1f, 0.72f, 0.28f, 1f), 8);
            }
            ViceVfxFactory.SpawnTracer(muzzle, endPos, new Color(1f, 0.82f, 0.22f, 1f), 0.055f, 0.065f);
        }

        public void SetThirdPerson(bool tp) => IsThirdPerson = tp;

        private void PositionFpMinigun(float vib = 0f, float kickZ = 0f)
        {
            if (fpMinigunRig == null || playerCam == null) return;
            fpMinigunRig.transform.position = playerCam.transform.TransformPoint(new Vector3(
                0.24f + Random.Range(-vib, vib),
                -0.14f + Random.Range(-vib, vib),
                -0.08f + kickZ));
            fpMinigunRig.transform.rotation = playerCam.transform.rotation * Quaternion.Euler(-4.5f, 188.5f, 0f);
        }

        private GameObject FindNearestDrivableCar()
        {
            GameObject best = null;
            float bestD = 6.5f;
            if (muscleCar != null)
            {
                float dm = Vector3.Distance(transform.position, muscleCar.transform.position);
                if (dm < bestD) { bestD = dm; best = muscleCar; }
            }
            foreach (var dv in FindObjectsByType<DestructibleVehicle>(FindObjectsSortMode.None))
            {
                if (dv == null || dv.IsExploded || dv.role == DestructibleVehicle.VehicleRole.SwatVan) continue;
                float d = Vector3.Distance(transform.position, dv.transform.position);
                if (d < bestD) { bestD = d; best = dv.gameObject; }
            }
            return best;
        }

        public void ForceLookAt(Vector3 worldTarget)
        {
            if (playerCam == null) return;
            Vector3 eye = transform.position + Vector3.up * 1.58f;
            Vector3 d = (worldTarget - eye).normalized;
            if (d.sqrMagnitude < 0.0001f) return;
            Vector3 euler = Quaternion.LookRotation(d).eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            _pitch = Mathf.Clamp(_pitch, -80f, 82f);
            playerCam.transform.position = eye;
            playerCam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            if (fpMinigunRig != null && InCombatSandbox && !IsThirdPerson && !IsDriving)
            {
                fpMinigunRig.SetActive(true);
                PositionFpMinigun();
            }
        }

        public void SnapDrivingCamera()
        {
            GameObject veh = ActiveVehicle != null ? ActiveVehicle : muscleCar;
            if (veh == null || playerCam == null) return;
            Vector3 camGoal = veh.transform.position - veh.transform.forward * 6.4f + Vector3.up * 2.4f;
            playerCam.transform.position = camGoal;
            playerCam.transform.LookAt(veh.transform.position + Vector3.up * 0.9f);
        }

        public void EnterVehicle() => EnterVehicle(muscleCar);

        public void EnterVehicle(GameObject vehicle)
        {
            if (vehicle == null) return;
            ActiveVehicle = vehicle;
            IsDriving = true;
            IsFiring = false;
            NearbyDrivableCar = null;
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            if (trevorBody != null)
            {
                trevorBody.SetActive(true);
                _trevorSkinner?.PoseDriveSeat();
            }
            _cc.enabled = false;
            _jumpPeakY = vehicle.transform.position.y;
            if (IsPeacefulSunset)
                ViceHUD.Instance?.ShowBanner("夕阳兜风模式 · [WASD] 驾驶  |  [Space] 漂移  |  [H] 鸣笛招路边辣妹  |  [F] 下车", new Color(1f, 0.80f, 0.36f), 3.6f);
            else
                ViceAudioManager.Instance?.PlayVoice(ViceAudioManager.Instance.voTrevorStunt,
                    "老崔：踩死 V8 油门甩开条子，顺便去路边晃悠一圈！", 3.6f, true);
        }

        public void ExitVehicle()
        {
            if (!IsDriving) return;
            GameObject veh = ActiveVehicle != null ? ActiveVehicle : muscleCar;
            RoadsidePickupNPC.ActivePassenger?.Disembark();
            IsDriving = false;
            ActiveVehicle = null;
            NearbyPickupLady = null;
            if (_carEngineAudio != null && _carEngineAudio.isPlaying) _carEngineAudio.Stop();
            _trevorSkinner?.ResetToStanding();
            if (veh != null)
                transform.position = veh.transform.position + veh.transform.right * 2.0f + Vector3.up * 0.3f;
            _cc.enabled = true;
        }

        private void UpdateDriving()
        {
            GameObject veh = ActiveVehicle != null ? ActiveVehicle : muscleCar;
            if (veh == null || ViceInput.KeyDown(Key.F)) { ExitVehicle(); return; }
            if (IsPeacefulSunset && ViceInput.KeyDown(Key.F2)) { ExitVehicle(); SwitchPeacefulToChaosMode(); return; }
            NearbyDrivableCar = null;

            Vector2 mv = ViceInput.MoveAxes();
            bool handbrake = ViceInput.KeyHeld(Key.Space);
            if (handbrake)
                _carSpeed = Mathf.MoveTowards(_carSpeed, 0f, 22f * Time.deltaTime);
            else if (Mathf.Abs(mv.y) >= 0.05f)
                _carSpeed = Mathf.Clamp(_carSpeed + mv.y * 26f * Time.deltaTime, -14f, 42f);
            else
                _carSpeed = Mathf.MoveTowards(_carSpeed, 0f, 8.5f * Time.deltaTime);

            float steerMul = handbrake ? 1.42f : 1f;
            float steer = mv.x * 86f * steerMul * Mathf.Clamp01(Mathf.Abs(_carSpeed) / 5.5f);
            veh.transform.Rotate(0f, steer * Time.deltaTime, 0f, Space.World);
            Vector3 nextPos = veh.transform.position + veh.transform.forward * (_carSpeed * Time.deltaTime);
            nextPos.x = Mathf.Clamp(nextPos.x, -22f, 9.8f);
            nextPos.z = Mathf.Clamp(nextPos.z, -168f, 168f);

            if (!ViceAutomatedQA.IsRunning)
            {
                var hits = Physics.RaycastAll(nextPos + Vector3.up * 4f, Vector3.down, 12f);
                float bestGround = 0.05f;
                bool foundGround = false;
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(veh.transform)) continue;
                    if (trevorBody != null && h.collider.transform.IsChildOf(trevorBody.transform)) continue;
                    if (RoadsidePickupNPC.ActivePassenger != null && h.collider.transform.IsChildOf(RoadsidePickupNPC.ActivePassenger.transform)) continue;
                    if (!foundGround || h.point.y > bestGround) { bestGround = h.point.y; foundGround = true; }
                }
                if (foundGround) nextPos.y = bestGround;
                veh.transform.position = nextPos;
            }
            transform.position = veh.transform.position;
            if (trevorBody != null)
            {
                trevorBody.SetActive(true);
                trevorBody.transform.position = veh.transform.TransformPoint(new Vector3(0.42f, 0.30f, -0.26f));
                trevorBody.transform.rotation = veh.transform.rotation;
                _trevorSkinner?.PoseDriveSeat();
            }

            if (_carEngineAudio != null)
            {
                bool allowAudio = !(ViceAudioManager.Instance != null && ViceAudioManager.Instance.IsMutedForQA) && !ViceTelemetry.DetectSilentMode();
                if (allowAudio)
                {
                    if (!_carEngineAudio.isPlaying) _carEngineAudio.Play();
                    float sp = Mathf.Clamp01(Mathf.Abs(_carSpeed) / 38f);
                    _carEngineAudio.volume = 0.22f + sp * 0.32f;
                    _carEngineAudio.pitch = 0.85f + sp * 0.72f;
                }
                else if (_carEngineAudio.isPlaying)
                {
                    _carEngineAudio.Pause();
                }
            }

            // Roadside pickup recruitment ([H] horn or [E] interact when stopped nearby)
            RoadsidePickupNPC bestLady = null;
            float bestLadyDist = 11.5f;
            foreach (var lady in RoadsidePickupNPC.All)
            {
                if (lady == null || !lady.CanRecruitFrom(this)) continue;
                float d = Vector3.Distance(veh.transform.position, lady.transform.position);
                if (d < bestLadyDist) { bestLadyDist = d; bestLady = lady; }
            }
            NearbyPickupLady = bestLady;

            if (ViceInput.KeyDown(Key.H))
            {
                ViceAudioManager.Instance?.PlayCarHorn();
                if (NearbyPickupLady != null) NearbyPickupLady.StartRecruit(this);
            }
            if (ViceInput.KeyDown(Key.E))
            {
                if (RoadsidePickupNPC.ActivePassenger != null && CurrentCarSpeedAbs < 5.5f)
                    RoadsidePickupNPC.ActivePassenger.Disembark();
                else if (NearbyPickupLady != null)
                    NearbyPickupLady.StartRecruit(this);
            }

            // Ramming enemies & pedestrians at speed > 6.5 m/s
            if (CurrentCarSpeedAbs > 6.5f)
            {
                Vector3 ramImp = veh.transform.forward * (_carSpeed * 18f) + Vector3.up * 160f;
                if (WantedDirector.Instance != null)
                {
                    for (int i = WantedDirector.Instance.ActiveEnemies.Count - 1; i >= 0; i--)
                    {
                        var en = WantedDirector.Instance.ActiveEnemies[i];
                        if (en != null && !en.IsDead && Vector3.Distance(veh.transform.position, en.transform.position) < 2.25f)
                            en.TakeDamage(150f, en.transform.position + Vector3.up, ramImp, "vehicle");
                    }
                }
                foreach (var ped in FindObjectsByType<PedestrianPanicAI>(FindObjectsSortMode.None))
                {
                    if (ped != null && !ped.IsDead && Vector3.Distance(veh.transform.position, ped.transform.position) < 2.1f)
                        ped.TakeDamage(100f, ped.transform.position + Vector3.up, ramImp, "vehicle");
                }
            }

            if (nextPos.y > _jumpPeakY) _jumpPeakY = nextPos.y;
            if (_jumpPeakY > 1.8f)
            {
                ViceTelemetry.StuntJumpTriggered = true;
                ViceTelemetry.MaxStuntJumpHeight = Mathf.Max(ViceTelemetry.MaxStuntJumpHeight, _jumpPeakY);
            }

            if (!ViceAutomatedQA.IsRunning)
            {
                Vector3 camGoal = veh.transform.position - veh.transform.forward * 6.8f + Vector3.up * 2.9f;
                playerCam.transform.position = Vector3.Lerp(playerCam.transform.position, camGoal, Time.deltaTime * 7f);
                playerCam.transform.LookAt(veh.transform.position + Vector3.up * 1.1f);
            }
        }

        public void OnPlayerWasted(Vector3 attackerPos)
        {
            IsFiring = false;
            if (IsDriving) ExitVehicle();
            if (fpMinigunRig != null) fpMinigunRig.SetActive(false);
            if (trevorBody != null)
            {
                trevorBody.SetActive(true);
                trevorBody.transform.position = transform.position;
                Vector3 imp = (transform.position - attackerPos).normalized * 260f + Vector3.up * 120f;
                _trevorRagdoll?.ActivateRagdoll(transform.position + Vector3.up * 1.1f, imp);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OnPlayerRespawn()
        {
            if (trevorBody != null)
            {
                Destroy(trevorBody);
                trevorBody = null;
            }
            if (_trevorRespawnTemplate != null)
            {
                trevorBody = Instantiate(_trevorRespawnTemplate);
                trevorBody.name = "TrevorBody";
                trevorBody.SetActive(false);
                _trevorSkinner = trevorBody.GetComponent<HumanoidAutoSkinner>() ?? trevorBody.AddComponent<HumanoidAutoSkinner>();
                _trevorSkinner.BuildSkeletonAndSkin();
                _trevorRagdoll = trevorBody.GetComponent<RagdollController>() ?? trevorBody.AddComponent<RagdollController>();
            }
            _cc.enabled = false;
            transform.position = _sandboxSpawn;
            _cc.enabled = true;
            SetThirdPerson(false);
            if (fpMinigunRig != null) fpMinigunRig.SetActive(true);
            if (!ViceTelemetry.SilentQA)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
