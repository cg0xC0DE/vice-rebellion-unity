using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ViceRebellion
{
    public class ParadisePedestrianAI : MonoBehaviour
    {
        public static readonly List<ParadisePedestrianAI> All = new List<ParadisePedestrianAI>();

        public int citizenId;
        public string displayName = "索菲亚";
        public string roleTag = "海滨冲浪教练 · 摄影师";
        public string personaPrompt = "热情开朗的迈阿密当地冲浪教练与日落摄影师，熟悉海洋大道网红打卡点、海滨穿搭和美食。";
        public string defaultGreeting = "嗨！傍晚海洋大道的夕阳真是绝美，想随便聊聊还是找我推荐逛街去处？";
        public Vector3 strollAnchor;
        public float strollRadius = 11f;
        public ParadisePedestrianAI partnerNpc;

        public bool IsConversing { get; private set; }
        public string CurrentEmotion { get; private set; } = "smile";
        public string CurrentMoodLabel
        {
            get
            {
                return CurrentEmotion switch
                {
                    "laugh" => "开怀大笑",
                    "warm" => "温柔微笑",
                    "surprised" => "惊喜好奇",
                    "thoughtful" => "认真思索",
                    _ => "微笑中"
                };
            }
        }

        private HumanoidAutoSkinner _skinner;
        private SpeechBubbleUI _bubble;
        private NavMeshAgent _agent;
        private Transform _converseTarget;
        private float _greetUntil;
        private float _talkUntil;
        private float _nextStrollTime;
        private float _nextBlinkAt;
        private float _blinkTimer;
        private float _phase;
        private float _nextChatterAt;

        private struct BlendEntry
        {
            public SkinnedMeshRenderer smr;
            public int idxSmile, idxLaugh, idxBlink, idxTalk, idxBrow, idxSquint;
            public float sSmile, sLaugh, sBlink, sTalk, sBrow, sSquint;
        }
        private readonly List<BlendEntry> _blends = new List<BlendEntry>();

        private float _wSmile, _wLaugh, _wBlink, _wTalk, _wBrow, _wSquint;

        private static readonly string[] AmbientSunsetLines =
        {
            "今天的晚霞把海面全染成金橘色了！",
            "晚风吹得好舒服，周末就该这样漫步。",
            "前面 Solana 精品店刚上了新款度假裙！",
            "看那几只海鸥，夕阳逆光也太好看了吧。"
        };

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        private void Awake()
        {
            _phase = citizenId * 1.37f;
            _nextBlinkAt = Time.time + Random.Range(1.8f, 4.5f);
            _nextChatterAt = Time.time + Random.Range(5f, 14f);

            _skinner = GetComponent<HumanoidAutoSkinner>() ?? gameObject.AddComponent<HumanoidAutoSkinner>();
            _skinner.BuildSkeletonAndSkin();
            _bubble = GetComponent<SpeechBubbleUI>() ?? gameObject.AddComponent<SpeechBubbleUI>();

            if (GetComponent<Collider>() == null)
            {
                var cap = gameObject.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.90f, 0f);
                cap.radius = 0.36f;
                cap.height = 1.78f;
            }

            _agent = GetComponent<NavMeshAgent>() ?? gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = Random.Range(1.32f, 1.58f);
            _agent.angularSpeed = 300f;
            _agent.acceleration = 6f;
            _agent.radius = 0.34f;
            _agent.height = 1.75f;
            _agent.stoppingDistance = 0.45f;

            CacheBlendShapes();
        }

        private void CacheBlendShapes()
        {
            _blends.Clear();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || smr.sharedMesh.blendShapeCount == 0) continue;
                var m = smr.sharedMesh;
                float ScaleFor(int idx)
                {
                    if (idx < 0) return 1f;
                    int fc = m.GetBlendShapeFrameCount(idx);
                    return fc > 0 ? Mathf.Max(0.01f, m.GetBlendShapeFrameWeight(idx, fc - 1)) : 1f;
                }
                int iS = m.GetBlendShapeIndex("Smile");
                int iL = m.GetBlendShapeIndex("Laugh");
                int iB = m.GetBlendShapeIndex("Blink");
                int iT = m.GetBlendShapeIndex("TalkOpen");
                int iBr = m.GetBlendShapeIndex("BrowRaise");
                int iSq = m.GetBlendShapeIndex("WarmSquint");
                _blends.Add(new BlendEntry
                {
                    smr = smr,
                    idxSmile = iS, idxLaugh = iL, idxBlink = iB, idxTalk = iT, idxBrow = iBr, idxSquint = iSq,
                    sSmile = ScaleFor(iS), sLaugh = ScaleFor(iL), sBlink = ScaleFor(iB),
                    sTalk = ScaleFor(iT), sBrow = ScaleFor(iBr), sSquint = ScaleFor(iSq)
                });
            }
        }

        public Vector3 GetEyeFocusPoint()
        {
            if (_skinner != null && _skinner.Bones != null && _skinner.Bones.Length > 2 && _skinner.Bones[2] != null)
                return _skinner.Bones[2].position + Vector3.up * 0.055f;
            return transform.position + Vector3.up * 1.54f;
        }

        public void BeginConversation(Transform player)
        {
            IsConversing = true;
            _converseTarget = player;
            _greetUntil = Time.time + 1.25f;
            _talkUntil = Time.time + 2.6f;
            ApplyEmotion("smile", 2.6f);

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.ResetPath();
        }

        public void HideBubble() => _bubble?.Hide();

        public void EndConversation()
        {
            IsConversing = false;
            _converseTarget = null;
            CurrentEmotion = "smile";
            _nextStrollTime = Time.time + 1.2f;
        }

        public void ApplyEmotion(string emotion, float talkDuration = 3.2f)
        {
            CurrentEmotion = string.IsNullOrEmpty(emotion) ? "smile" : emotion.ToLowerInvariant();
            _talkUntil = Time.time + talkDuration;
        }

        public void TriggerSpeakBubble(string line, string emotion, float duration = 4.8f)
        {
            ApplyEmotion(emotion, Mathf.Min(duration, 4.0f));
            _bubble?.Show(line, true, duration, displayName, new Color(0.45f, 0.96f, 1f));
        }

        private void PickStrollDestination()
        {
            _nextStrollTime = Time.time + Random.Range(5.5f, 9.5f);
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;

            Vector3 anchor = strollAnchor == Vector3.zero ? transform.position : strollAnchor;
            if (partnerNpc != null && partnerNpc.citizenId < citizenId)
            {
                // Companion walks side-by-side ~1.1m beside lead partner
                Vector3 beside = partnerNpc.transform.position + partnerNpc.transform.right * 1.05f;
                if (NavMesh.SamplePosition(beside, out NavMeshHit hitP, 3.0f, NavMesh.AllAreas))
                {
                    _agent.SetDestination(hitP.position);
                    return;
                }
            }

            Vector2 rnd = Random.insideUnitCircle * strollRadius;
            Vector3 cand = new Vector3(
                Mathf.Clamp(anchor.x + rnd.x, -12.5f, 8.8f),
                0.14f,
                Mathf.Clamp(anchor.z + rnd.y, -28f, 44f));
            if (NavMesh.SamplePosition(cand, out NavMeshHit hit, 5.0f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }

        private void Update()
        {
            UpdateFacialExpressions();

            if (IsConversing)
            {
                float headYaw = 0f;
                float headPitch = -2f;
                if (_converseTarget != null)
                {
                    Vector3 toP = _converseTarget.position - transform.position;
                    toP.y = 0f;
                    if (toP.sqrMagnitude > 0.05f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(toP.normalized);
                        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6.5f);
                        float signed = Vector3.SignedAngle(transform.forward, toP.normalized, Vector3.up);
                        headYaw = Mathf.Clamp(signed, -38f, 38f);
                    }
                    Vector3 camEye = _converseTarget.position + Vector3.up * 1.58f;
                    Vector3 dirEye = camEye - GetEyeFocusPoint();
                    headPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dirEye.normalized.y, -0.5f, 0.5f)) * Mathf.Rad2Deg, -18f, 18f);
                }

                if (Time.time < _greetUntil)
                {
                    float w = Mathf.Clamp01((_greetUntil - Time.time) / 0.45f);
                    _skinner?.PoseWaveGreeting(Time.time + _phase, w);
                }
                else
                {
                    float talkW = Time.time < _talkUntil ? 0.85f : 0.28f;
                    _skinner?.PoseFriendlyConverse(Time.time + _phase, talkW, headYaw, headPitch);
                }
                return;
            }

            // Relaxed seaside sunset promenade stroll
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                if ((!_agent.pathPending && _agent.remainingDistance < 0.7f && Time.time >= _nextStrollTime) || Time.time >= _nextStrollTime + 5f)
                    PickStrollDestination();
            }

            float spd = (_agent != null && _agent.enabled) ? _agent.velocity.magnitude : 0f;
            float move01 = Mathf.Clamp01(spd / 1.45f);
            float headYawAmb = 0f;
            if (partnerNpc != null)
            {
                Vector3 toPartner = (partnerNpc.transform.position - transform.position);
                toPartner.y = 0f;
                if (toPartner.sqrMagnitude > 0.1f && toPartner.sqrMagnitude < 16f)
                    headYawAmb = Mathf.Clamp(Vector3.SignedAngle(transform.forward, toPartner.normalized, Vector3.up) * 0.55f, -35f, 35f);
            }
            else
            {
                headYawAmb = Mathf.Sin(Time.time * 0.7f + _phase) * 18f;
            }

            if (move01 > 0.12f)
            {
                _phase += Time.deltaTime * (3.4f * move01 + 1.2f);
                _skinner?.PoseNaturalStroll(_phase, move01, headYawAmb, -2f);
            }
            else
            {
                _skinner?.PoseFriendlyConverse(Time.time + _phase, partnerNpc != null ? 0.45f : 0.10f, headYawAmb, -2f);
            }

            // Ambient joyful chatter among paired walkers
            if (partnerNpc != null && !ViceAutomatedQA.IsRunning && Time.time >= _nextChatterAt)
            {
                _nextChatterAt = Time.time + Random.Range(11f, 20f);
                var pc = PlayerController.Instance;
                if (pc != null && pc.CurrentAct == PlayerController.ActPhase.PeacefulSunset && Vector3.Distance(pc.transform.position, transform.position) < 22f)
                {
                    string line = AmbientSunsetLines[(citizenId + Random.Range(0, AmbientSunsetLines.Length)) % AmbientSunsetLines.Length];
                    _bubble?.Show(line, false, 3.8f, displayName, new Color(0.56f, 0.96f, 1f));
                }
            }
        }

        private void UpdateFacialExpressions()
        {
            // Natural involuntary blink every 3.0 - 5.2s
            if (Time.time >= _nextBlinkAt && _blinkTimer <= 0f)
            {
                _blinkTimer = 0.16f;
                _nextBlinkAt = Time.time + Random.Range(3.0f, 5.2f);
            }
            float targetBlink = 0f;
            if (_blinkTimer > 0f)
            {
                _blinkTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(_blinkTimer / 0.16f);
                targetBlink = Mathf.Sin(u * Mathf.PI);
            }

            float tSmile = IsConversing ? 0.85f : 0.60f;
            float tLaugh = 0f;
            float tBrow = IsConversing ? 0.34f : 0.20f;
            float tSquint = IsConversing ? 0.42f : 0.24f;

            if (CurrentEmotion == "laugh")
            {
                tSmile = 0.55f; tLaugh = 0.85f; tSquint = 0.62f; tBrow = 0.36f;
            }
            else if (CurrentEmotion == "warm")
            {
                tSmile = 0.88f; tSquint = 0.50f; tBrow = 0.34f;
            }
            else if (CurrentEmotion == "surprised")
            {
                tSmile = 0.30f; tBrow = 0.78f; tSquint = 0f;
            }
            else if (CurrentEmotion == "thoughtful")
            {
                tSmile = 0.28f; tBrow = 0.22f; tSquint = 0.30f;
            }

            float tTalk = 0f;
            if (Time.time < _talkUntil && CurrentEmotion != "laugh")
            {
                float wave = Mathf.Max(0f, Mathf.Sin(Time.time * 13.5f) * 0.65f + Mathf.Sin(Time.time * 22.0f) * 0.35f);
                tTalk = wave * 0.52f;
            }

            float dt = Time.deltaTime * 8.5f;
            _wSmile = Mathf.Lerp(_wSmile, tSmile, dt);
            _wLaugh = Mathf.Lerp(_wLaugh, tLaugh, dt);
            _wBlink = Mathf.Lerp(_wBlink, targetBlink, Time.deltaTime * 28f);
            _wTalk = Mathf.Lerp(_wTalk, tTalk, Time.deltaTime * 18f);
            _wBrow = Mathf.Lerp(_wBrow, tBrow, dt);
            _wSquint = Mathf.Lerp(_wSquint, tSquint, dt);

            for (int i = 0; i < _blends.Count; i++)
            {
                var b = _blends[i];
                if (b.smr == null) continue;
                if (b.idxSmile >= 0) b.smr.SetBlendShapeWeight(b.idxSmile, _wSmile * b.sSmile);
                if (b.idxLaugh >= 0) b.smr.SetBlendShapeWeight(b.idxLaugh, _wLaugh * b.sLaugh);
                if (b.idxBlink >= 0) b.smr.SetBlendShapeWeight(b.idxBlink, _wBlink * b.sBlink);
                if (b.idxTalk >= 0) b.smr.SetBlendShapeWeight(b.idxTalk, _wTalk * b.sTalk);
                if (b.idxBrow >= 0) b.smr.SetBlendShapeWeight(b.idxBrow, _wBrow * b.sBrow);
                if (b.idxSquint >= 0) b.smr.SetBlendShapeWeight(b.idxSquint, _wSquint * b.sSquint);
            }
        }
    }
}
