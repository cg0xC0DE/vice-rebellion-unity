using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class RoadsidePickupNPC : MonoBehaviour
    {
        public enum PickupState { IdleCurb, WalkingToCar, BoardingDoor, SeatedPassenger, ExitingCar }

        public static readonly List<RoadsidePickupNPC> All = new List<RoadsidePickupNPC>();
        public static RoadsidePickupNPC ActivePassenger { get; private set; }

        public PickupState State { get; private set; } = PickupState.IdleCurb;
        public string ladyName = "迈阿密辣妹";

        private HumanoidAutoSkinner _skinner;
        private SpeechBubbleUI _bubble;
        private NavMeshAgent _agent;
        private GameObject _targetCar;
        private Vector3 _curbSpot;
        private float _curbYaw;
        private float _seed;
        private float _nextBanterAt;

        private static readonly Color NeonPink = new Color(1f, 0.32f, 0.78f);

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (ActivePassenger == this) ActivePassenger = null;
        }

        private void Awake()
        {
            _curbSpot = transform.position;
            _curbYaw = transform.eulerAngles.y;
            _seed = Random.Range(0f, 12f);

            _skinner = GetComponent<HumanoidAutoSkinner>() ?? gameObject.AddComponent<HumanoidAutoSkinner>();
            _skinner.BuildSkeletonAndSkin();
            _bubble = GetComponent<SpeechBubbleUI>() ?? gameObject.AddComponent<SpeechBubbleUI>();

            if (GetComponent<Collider>() == null)
            {
                var cap = gameObject.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.88f, 0f);
                cap.radius = 0.40f;
                cap.height = 1.75f;
            }

            _agent = GetComponent<NavMeshAgent>() ?? gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = 3.5f;
            _agent.angularSpeed = 540f;
            _agent.radius = 0.32f;
            _agent.height = 1.75f;
            _agent.stoppingDistance = 0.25f;
        }

        public bool CanRecruitFrom(PlayerController pc)
        {
            if (State != PickupState.IdleCurb || ActivePassenger != null || pc == null) return false;
            if (!pc.IsDriving || pc.ActiveVehicle == null || pc.CurrentCarSpeedAbs >= 5.5f) return false;
            return Vector3.Distance(transform.position, pc.ActiveVehicle.transform.position) < 11.5f;
        }

        public void StartRecruit(PlayerController pc)
        {
            if (!CanRecruitFrom(pc)) return;
            _targetCar = pc.ActiveVehicle;
            State = PickupState.WalkingToCar;
            ViceAudioManager.Instance?.PlayCarHorn();
            _bubble?.Show("呦，敞篷 V8 够拉风！停稳了，姐这就上副驾！", false, 4.2f, ladyName, NeonPink);
            ViceAudioManager.Instance?.PlayVoice(null, $"{ladyName}：呦，V8 敞篷够拉风！停稳了，姐这就上副驾！", 4.0f, true);
        }

        private void Update()
        {
            if (State == PickupState.IdleCurb)
            {
                _skinner?.PoseIdle(Time.time + _seed);
                var pc = PlayerController.Instance;
                if (pc != null && pc.IsDriving && pc.ActiveVehicle != null && ActivePassenger == null && Vector3.Distance(transform.position, pc.ActiveVehicle.transform.position) < 16f)
                {
                    Vector3 toCar = pc.ActiveVehicle.transform.position - transform.position;
                    toCar.y = 0f;
                    if (toCar.sqrMagnitude > 0.1f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toCar.normalized), Time.deltaTime * 4f);
                }
            }
            else if (State == PickupState.WalkingToCar)
            {
                if (_targetCar == null) { State = PickupState.IdleCurb; return; }
                Vector3 doorWait = _targetCar.transform.TransformPoint(new Vector3(-1.45f, 0f, -0.25f));
                doorWait.y = transform.position.y;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                    _agent.SetDestination(doorWait);
                else
                    transform.position = Vector3.MoveTowards(transform.position, doorWait, 3.5f * Time.deltaTime);

                _skinner?.PoseWalk(Time.time * 7.5f, 0.75f);
                if (Vector3.Distance(transform.position, doorWait) < 1.15f)
                {
                    StartCoroutine(BoardPassengerSeatCoroutine());
                }
            }
            else if (State == PickupState.SeatedPassenger)
            {
                if (Time.time >= _nextBanterAt && !ViceAutomatedQA.IsRunning)
                {
                    _nextBanterAt = Time.time + Random.Range(9f, 15f);
                    string line = ViceTelemetry.WantedStars >= 2
                        ? "条子追上来啦！油门踩到底别让他们拦住！"
                        : "吹着迈阿密海风飙车才叫活着！";
                    _bubble?.Show(line, false, 4.0f, ladyName, NeonPink);
                }
            }
        }

        private void LateUpdate()
        {
            if (State == PickupState.SeatedPassenger && _targetCar != null)
            {
                transform.position = _targetCar.transform.TransformPoint(new Vector3(-0.41f, 0.30f, -0.26f));
                transform.rotation = _targetCar.transform.rotation;
                _skinner?.PoseDriveSeat();
            }
        }

        private IEnumerator BoardPassengerSeatCoroutine()
        {
            State = PickupState.BoardingDoor;
            if (_agent != null) _agent.enabled = false;
            Transform doorHinge = _targetCar != null ? _targetCar.transform.Find("PassengerDoorHinge") : null;

            float t = 0f;
            while (t < 0.42f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.42f);
                if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 68f, k), 0f);
                yield return null;
            }

            if (_targetCar != null)
            {
                Vector3 outsidePos = transform.position;
                Vector3 seatPos = _targetCar.transform.TransformPoint(new Vector3(-0.41f, 0.30f, -0.26f));
                Quaternion startRot = transform.rotation;
                t = 0f;
                while (t < 0.45f)
                {
                    t += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                    transform.position = Vector3.Lerp(outsidePos, seatPos, k);
                    transform.rotation = Quaternion.Slerp(startRot, _targetCar.transform.rotation, k);
                    _skinner?.PoseDriveSeat();
                    yield return null;
                }
            }

            t = 0f;
            while (t < 0.30f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.30f);
                if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(68f, 0f, k), 0f);
                yield return null;
            }
            if (ViceAudioManager.Instance != null && ViceAudioManager.Instance.doorKick != null)
                ViceAudioManager.Instance.Play2D(ViceAudioManager.Instance.doorKick, 0.45f);

            State = PickupState.SeatedPassenger;
            ActivePassenger = this;
            _nextBanterAt = Time.time + 7.5f;

            var pc = PlayerController.Instance;
            var vitals = pc != null ? pc.GetComponent<PlayerVitals>() : null;
            if (vitals != null)
            {
                vitals.Heal(100f);
                vitals.AddArmor(35f);
            }
            bool isPeaceful = pc != null && pc.IsPeacefulSunset;
            if (isPeaceful)
            {
                ViceHUD.Instance?.ShowBanner("辣妹坐上副驾驶！夕阳海滨敞篷兜风开始！", NeonPink, 3.6f);
                _bubble?.Show("迈阿密夕阳太绝了！载我沿海岸大道慢慢兜风吧！", false, 4.5f, ladyName, NeonPink);
                ViceAudioManager.Instance?.PlayVoice(null, $"{ladyName}：迈阿密夕阳太绝了！载我沿海岸大道慢慢兜风吧！", 4.2f, true);
            }
            else
            {
                ViceHUD.Instance?.ShowBanner("辣妹坐上副驾驶！生命回满 + 护甲补给！", NeonPink, 3.6f);
                _bubble?.Show("兜风开始！踩死油门甩开这帮条子吧！", false, 4.5f, ladyName, NeonPink);
                ViceAudioManager.Instance?.PlayVoice(null, $"{ladyName}：兜风开始！踩死油门甩开这帮条子吧！", 4.2f, true);
            }
        }

        public void Disembark()
        {
            if (State != PickupState.SeatedPassenger) return;
            StartCoroutine(DisembarkCoroutine());
        }

        private IEnumerator DisembarkCoroutine()
        {
            State = PickupState.ExitingCar;
            if (ActivePassenger == this) ActivePassenger = null;
            Transform doorHinge = _targetCar != null ? _targetCar.transform.Find("PassengerDoorHinge") : null;

            float t = 0f;
            while (t < 0.32f)
            {
                t += Time.deltaTime;
                if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 65f, t / 0.32f), 0f);
                yield return null;
            }
            if (_targetCar != null)
            {
                Vector3 curbOut = _targetCar.transform.TransformPoint(new Vector3(-1.85f, 0f, -0.25f));
                curbOut.y = 0.14f;
                transform.position = curbOut;
            }
            t = 0f;
            while (t < 0.28f)
            {
                t += Time.deltaTime;
                if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(65f, 0f, t / 0.28f), 0f);
                yield return null;
            }

            _targetCar = null;
            _skinner?.ResetToStanding();
            if (_agent != null)
            {
                _agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }
            State = PickupState.IdleCurb;
            _bubble?.Show("谢了帅哥！下次有空再来接我兜风！", false, 3.6f, ladyName, NeonPink);
        }

        public void ForceSeatForQA(GameObject car, bool leaveDoorOpen = false)
        {
            if (car == null) return;
            if (_agent != null) _agent.enabled = false;
            _targetCar = car;
            State = PickupState.SeatedPassenger;
            ActivePassenger = this;
            transform.position = car.transform.TransformPoint(new Vector3(-0.41f, 0.30f, -0.26f));
            transform.rotation = car.transform.rotation;
            _skinner?.PoseDriveSeat();
            Transform doorHinge = car.transform.Find("PassengerDoorHinge");
            if (doorHinge != null) doorHinge.localRotation = Quaternion.Euler(0f, leaveDoorOpen ? 62f : 0f, 0f);
            _bubble?.Show("呦，敞篷 V8 够拉风！踩死油门甩开条子！", false, 4.5f, ladyName, NeonPink);
        }

        public void ResetToCurbImmediate()
        {
            StopAllCoroutines();
            if (ActivePassenger == this) ActivePassenger = null;
            _targetCar = null;
            State = PickupState.IdleCurb;
            _bubble?.Hide();
            _skinner?.ResetToStanding();
            transform.position = _curbSpot;
            transform.rotation = Quaternion.Euler(0f, _curbYaw, 0f);
            if (_agent != null)
            {
                _agent.enabled = true;
                if (_agent.isOnNavMesh)
                    _agent.Warp(_curbSpot);
                else if (NavMesh.SamplePosition(_curbSpot, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }
        }
    }
}
