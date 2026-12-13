using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ViceRebellion
{
    public class CrowdPanicManager : MonoBehaviour
    {
        public static CrowdPanicManager Instance { get; private set; }

        public string bridgeUrl = "http://127.0.0.1:18769/decide";
        public bool IsGlobalPanic { get; private set; }

        [SerializeField] private List<PedestrianPanicAI> _peds = new List<PedestrianPanicAI>();
        private float _nextPollTime = 0f;
        private bool _inFlight = false;
        private string _pendingEvent = "none";
        private Vector3 _pendingPos;

        [Serializable]
        private class DecideReq
        {
            public string @event;
            public int[] npc_ids;
            public int stars;
            public bool firing;
            public bool swat;
        }

        [Serializable]
        private class DecisionItem
        {
            public int id;
            public string action;
            public string line;
        }

        [Serializable]
        private class DecideResp
        {
            public string source;
            public string @event;
            public DecisionItem[] decisions;
        }

        private void Awake() => Instance = this;

        private void Start()
        {
            if (_peds.Count == 0)
            {
                var found = FindObjectsByType<PedestrianPanicAI>(FindObjectsSortMode.None);
                RegisterPedestrians(found);
            }
        }

        public void RegisterPedestrians(IEnumerable<PedestrianPanicAI> peds)
        {
            _peds.Clear();
            _peds.AddRange(peds);
            _peds.Sort((a, b) => a.npcId.CompareTo(b.npcId));
        }

        public void TriggerGlobalPanic(Vector3 threatPos, string ev = "panic")
        {
            bool firstPanic = !IsGlobalPanic;
            IsGlobalPanic = true;
            _pendingEvent = ev;
            _pendingPos = threatPos;

            string[] stock = { "啊！这个人疯了！", "警察！快叫警察！", "快跑啊他有加特林！", "救命啊别扫射我！" };
            for (int i = 0; i < _peds.Count; i++)
            {
                var p = _peds[i];
                if (p == null || p.IsDead) continue;
                p.TriggerImmediatePanic(threatPos, stock[i % stock.Length], false);
            }

            ViceAudioManager.Instance?.SetCrowdPanicLevel(true, 0.42f);
            if (firstPanic)
            {
                ViceAudioManager.Instance?.PlayCrowdScream(threatPos, true);
                StartCoroutine(QueryOllamaBridge(ev, threatPos));
            }
        }

        public void NotifyCombatEvent(string ev, Vector3 pos)
        {
            IsGlobalPanic = true;
            _pendingEvent = ev;
            _pendingPos = pos;
            ViceAudioManager.Instance?.PlayCrowdScream(pos, false);

            // Immediately surface expressive event reaction on nearest pedestrians while Ollama thinks async!
            string quickLine = ev switch
            {
                "swat_van_early_wipeout" => "特警车没下人就炸了！",
                "neon_sign_fall" => "霓虹灯牌被打爆掉下来了！",
                "hydrant_geyser" => "消防栓炸成喷泉了！",
                "chopper_inbound" => "直升机来了快找掩体！",
                "player_near_death" => "那疯子残血快倒下了！",
                "car_explosion" => "车炸了！快闪开！",
                _ => "啊！这个人疯了！"
            };
            int shown = 0;
            foreach (var p in _peds)
            {
                if (p == null || p.IsDead) continue;
                if ((p.transform.position - pos).sqrMagnitude < 900f)
                {
                    p.TriggerImmediatePanic(pos, shown == 0 ? quickLine : null, false);
                    shown++;
                    if (shown >= 5) break;
                }
            }

            if (!_inFlight)
                StartCoroutine(QueryOllamaBridge(ev, pos));
        }

        private void Update()
        {
            int fleeing = 0;
            int visibleBubbles = 0;
            foreach (var p in _peds)
            {
                if (p == null || p.IsDead) continue;
                if (p.IsPanicking) fleeing++;
                if (p.Bubble != null && p.Bubble.IsVisible) visibleBubbles++;
            }
            ViceTelemetry.CrowdFleeingCount = Mathf.Max(ViceTelemetry.CrowdFleeingCount, fleeing);
            ViceTelemetry.CrowdBubblesVisible = Mathf.Max(ViceTelemetry.CrowdBubblesVisible, visibleBubbles);

            if (IsGlobalPanic && !_inFlight && Time.time >= _nextPollTime)
            {
                _nextPollTime = Time.time + 3.2f;
                StartCoroutine(QueryOllamaBridge(_pendingEvent, _pendingPos));
            }
        }

        private IEnumerator QueryOllamaBridge(string ev, Vector3 pos)
        {
            if (_inFlight || _peds.Count == 0) yield break;
            _inFlight = true;

            var aliveIds = new List<int>();
            foreach (var p in _peds)
            {
                if (p != null && !p.IsDead) aliveIds.Add(p.npcId);
                if (aliveIds.Count >= 5) break;
            }
            if (aliveIds.Count == 0) { _inFlight = false; yield break; }

            var reqObj = new DecideReq
            {
                @event = string.IsNullOrEmpty(ev) ? "panic" : ev,
                npc_ids = aliveIds.ToArray(),
                stars = Mathf.Max(1, ViceTelemetry.WantedStars),
                firing = PlayerController.Instance != null && PlayerController.Instance.IsFiring,
                swat = ViceTelemetry.WantedStars >= 3
            };
            string json = JsonUtility.ToJson(reqObj);

            using (var req = new UnityWebRequest(bridgeUrl, "POST"))
            {
                byte[] body = Encoding.UTF8.GetBytes(json);
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                req.timeout = 5;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<DecideResp>(req.downloadHandler.text);
                        bool fromOllama = resp != null && !string.IsNullOrEmpty(resp.source) && resp.source.StartsWith("ollama");
                        if (resp != null && resp.decisions != null)
                        {
                            foreach (var d in resp.decisions)
                            {
                                var ped = _peds.Find(x => x != null && !x.IsDead && x.npcId == d.id);
                                if (ped != null)
                                {
                                    ped.ApplyAiDecision(d.action, d.line, pos, fromOllama);
                                    if (fromOllama) ViceTelemetry.OllamaAiBubbles++;
                                }
                            }
                        }
                    }
                    catch { /* never disrupt frame on malformed JSON */ }
                }
            }

            _inFlight = false;
        }
    }
}
