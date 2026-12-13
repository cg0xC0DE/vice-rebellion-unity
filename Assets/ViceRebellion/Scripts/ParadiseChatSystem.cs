using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ViceRebellion
{
    public class ParadiseChatSystem : MonoBehaviour
    {
        public static ParadiseChatSystem Instance { get; private set; }

        public bool IsChatOpen { get; private set; }
        public ParadisePedestrianAI ActiveNpc { get; private set; }
        public bool IsAwaitingReply { get; private set; }
        public bool LiveAiReplyReceived { get; private set; }
        public string LastReplyModel { get; private set; } = "";
        public string LastReplySource { get; private set; } = "";
        public string LastReplyText { get; private set; } = "";
        public bool LastTurnLiveAi { get; private set; }

        [Serializable]
        private class ChatMessagePayload
        {
            public string role;
            public string content;
        }

        [Serializable]
        private class OllamaOptions
        {
            public int num_gpu = 0;
            public int num_thread = 10;
            public int num_ctx = 1024;
            public float temperature = 0.72f;
            public int num_predict = 96;
        }

        [Serializable]
        private class OllamaChatRequest
        {
            public string model;
            public bool stream;
            public string keep_alive;
            public OllamaOptions options;
            public ChatMessagePayload[] messages;
        }

        [Serializable]
        private class OllamaChatResponse
        {
            public string model;
            public ChatMessagePayload message;
            public bool done;
        }

        [Serializable]
        private class ChatRequestPayload
        {
            public int npc_id;
            public string name;
            public string persona;
            public string player_text;
            public ChatMessagePayload[] history;
        }

        [Serializable]
        private class ChatResponsePayload
        {
            public string reply;
            public string emotion;
            public string source;
            public string model;
            public float latency_ms;
        }

        private readonly Dictionary<int, List<ChatMessagePayload>> _perNpcHistory = new Dictionary<int, List<ChatMessagePayload>>();
        private List<ChatMessagePayload> _history = new List<ChatMessagePayload>();
        private Canvas _canvas;
        private GameObject _panel;
        private Text _headerTitle;
        private Text _headerMood;
        private Text _historyText;
        private InputField _inputField;
        private Text _statusLabel;
        private Font _font;
        private int _lastSubmitFrame = -1;
        private bool _warmupSent = false;

        private const string OllamaChatUrl = "http://127.0.0.1:11434/api/chat";
        private const string OllamaModel = "qwen2.5:3b";
        private const string BridgeChatUrl = "http://127.0.0.1:18769/api/npc_chat";

        private static readonly string[] QuickTopics =
        {
            "今天海边夕阳真美！",
            "想给老婆买件衣服，有推荐吗？",
            "你平时在这边做什么？"
        };

        private void Awake()
        {
            Instance = this;
        }

        private void EnsureUI()
        {
            if (_canvas != null) return;

            if (EventSystem.current == null)
            {
                var esGo = new GameObject("ParadiseEventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }

            _font = ViceTelemetry.GetChineseFont(24);

            var cGo = new GameObject("ParadiseChatCanvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            // Bottom-center frosted glass dialog card (docked flush at bottom edge so arms never peek under corners)
            _panel = MakeRect("ChatPanel", cGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1140f, 330f));
            var panelImg = _panel.AddComponent<Image>();
            panelImg.color = new Color(0.04f, 0.06f, 0.11f, 0.88f);
            var panelOutline = _panel.AddComponent<Outline>();
            panelOutline.effectColor = new Color(1f, 0.72f, 0.30f, 0.90f);
            panelOutline.effectDistance = new Vector2(2f, -2f);

            // Warm sunset top accent strip
            var accent = MakeRect("TopAccent", _panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f));
            accent.AddComponent<Image>().color = new Color(1f, 0.64f, 0.24f, 0.98f);

            // Header bar
            var header = MakeRect("Header", _panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-36f, 38f));
            _headerTitle = MakeText("Title", header.transform, 22, FontStyle.Bold, new Color(1f, 0.86f, 0.52f), TextAnchor.MiddleLeft);
            var hTitleRt = _headerTitle.GetComponent<RectTransform>();
            hTitleRt.anchorMin = new Vector2(0f, 0f); hTitleRt.anchorMax = new Vector2(0.58f, 1f);
            hTitleRt.offsetMin = Vector2.zero; hTitleRt.offsetMax = Vector2.zero;

            _headerMood = MakeText("MoodBadge", header.transform, 18, FontStyle.Bold, new Color(0.38f, 0.95f, 1f), TextAnchor.MiddleCenter);
            var moodRt = _headerMood.GetComponent<RectTransform>();
            moodRt.anchorMin = new Vector2(0.58f, 0.08f); moodRt.anchorMax = new Vector2(0.80f, 0.92f);
            moodRt.offsetMin = Vector2.zero; moodRt.offsetMax = Vector2.zero;

            var closeBtnGo = MakeRect("CloseBtn", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(158f, 32f));
            closeBtnGo.AddComponent<Image>().color = new Color(0.22f, 0.12f, 0.14f, 0.95f);
            var closeBtn = closeBtnGo.AddComponent<Button>();
            closeBtn.onClick.AddListener(CloseChat);
            var closeTxt = MakeText("CloseTxt", closeBtnGo.transform, 16, FontStyle.Bold, new Color(1f, 0.82f, 0.82f), TextAnchor.MiddleCenter);
            closeTxt.text = "[Esc] 结束聊天";
            FillParent(closeTxt.rectTransform);

            // Multi-turn transcript area (170px tall fits 6 wrapped lines cleanly so newest AI reply never clips)
            var histBg = MakeRect("HistoryBox", _panel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1088f, 170f));
            histBg.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.07f, 0.72f);
            _historyText = MakeText("HistoryText", histBg.transform, 18, FontStyle.Normal, Color.white, TextAnchor.LowerLeft);
            _historyText.supportRichText = true;
            _historyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _historyText.verticalOverflow = VerticalWrapMode.Truncate;
            _historyText.lineSpacing = 1.08f;
            FillParent(_historyText.rectTransform, 14f, 8f);

            // Quick topic suggestion chips row
            for (int i = 0; i < QuickTopics.Length; i++)
            {
                string topic = QuickTopics[i];
                float chipX = -336f + i * 336f;
                var chipGo = MakeRect($"Chip_{i}", _panel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(chipX, 74f), new Vector2(322f, 32f));
                chipGo.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.25f, 0.92f);
                var chipBtn = chipGo.AddComponent<Button>();
                chipBtn.onClick.AddListener(() => SendPlayerMessage(topic));
                var chipTxt = MakeText($"ChipTxt_{i}", chipGo.transform, 15, FontStyle.Bold, new Color(0.55f, 0.94f, 1f), TextAnchor.MiddleCenter);
                chipTxt.text = topic;
                FillParent(chipTxt.rectTransform, 8f, 2f);
            }

            // Input bar + Send button
            var inputGo = MakeRect("InputField", _panel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 18f), new Vector2(855f, 44f));
            inputGo.AddComponent<Image>().color = new Color(0.08f, 0.11f, 0.18f, 0.96f);
            var inOut = inputGo.AddComponent<Outline>();
            inOut.effectColor = new Color(0.35f, 0.80f, 1f, 0.70f);
            inOut.effectDistance = new Vector2(1.5f, -1.5f);

            var txtComp = MakeText("Text", inputGo.transform, 20, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
            txtComp.supportRichText = false;
            FillParent(txtComp.rectTransform, 14f, 6f);

            var phComp = MakeText("Placeholder", inputGo.transform, 19, FontStyle.Italic, new Color(0.62f, 0.70f, 0.82f, 0.85f), TextAnchor.MiddleLeft);
            phComp.text = "输入想说的话（支持中文拼音输入），按 Enter 发送...";
            FillParent(phComp.rectTransform, 14f, 6f);

            _inputField = inputGo.AddComponent<InputField>();
            _inputField.textComponent = txtComp;
            _inputField.placeholder = phComp;
            _inputField.characterLimit = 180;
            _inputField.onSubmit.AddListener(OnInputSubmit);

            var sendGo = MakeRect("SendBtn", _panel.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(150f, 44f));
            sendGo.AddComponent<Image>().color = new Color(0.92f, 0.56f, 0.14f, 0.98f);
            var sendBtn = sendGo.AddComponent<Button>();
            sendBtn.onClick.AddListener(OnSendButtonClick);
            var sendTxt = MakeText("SendTxt", sendGo.transform, 20, FontStyle.Bold, new Color(0.06f, 0.04f, 0.02f), TextAnchor.MiddleCenter);
            sendTxt.text = "发送";
            FillParent(sendTxt.rectTransform);

            // Status hint at top right of history
            _statusLabel = MakeText("StatusLabel", _panel.transform, 15, FontStyle.Italic, new Color(0.75f, 0.85f, 0.96f), TextAnchor.MiddleRight);
            var stRt = _statusLabel.rectTransform;
            stRt.anchorMin = new Vector2(0.65f, 0f); stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(1f, 0f);
            stRt.anchoredPosition = new Vector2(-24f, 108f);
            stRt.sizeDelta = new Vector2(300f, 24f);
            _statusLabel.text = "";

            _panel.SetActive(false);
        }

        public void OpenChat(ParadisePedestrianAI npc)
        {
            if (npc == null) return;
            EnsureUI();

            if (ActiveNpc != null && ActiveNpc != npc)
                ActiveNpc.EndConversation();

            ActiveNpc = npc;
            IsChatOpen = true;
            if (!_perNpcHistory.TryGetValue(npc.citizenId, out _history))
            {
                _history = new List<ChatMessagePayload>
                {
                    new ChatMessagePayload { role = "assistant", content = npc.defaultGreeting }
                };
                _perNpcHistory[npc.citizenId] = _history;
            }
            npc.BeginConversation(PlayerController.Instance != null ? PlayerController.Instance.transform : null);
            npc.HideBubble();
            ParadiseGraphicsDirector.Instance?.SetPortraitDepthOfField(true, 1.65f);
            WarmupOllama();

            _panel.SetActive(true);
            RefreshPanelText();

            if (!ViceTelemetry.DetectSilentMode())
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Input.imeCompositionMode = IMECompositionMode.On;
                _inputField.ActivateInputField();
                _inputField.Select();
            }
        }

        public void CloseChat()
        {
            if (!IsChatOpen) return;
            IsChatOpen = false;
            IsAwaitingReply = false;
            if (ActiveNpc != null)
            {
                ActiveNpc.EndConversation();
                ActiveNpc = null;
            }
            ParadiseGraphicsDirector.Instance?.SetPortraitDepthOfField(false);
            if (_panel != null) _panel.SetActive(false);

            if (!ViceTelemetry.DetectSilentMode())
            {
                Input.imeCompositionMode = IMECompositionMode.Auto;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            if (!IsChatOpen) return;
            if (_headerMood != null && ActiveNpc != null)
                _headerMood.text = $"● {ActiveNpc.CurrentMoodLabel}";

            if (_inputField != null && _inputField.isFocused &&
                (ViceInput.KeyDown(UnityEngine.InputSystem.Key.Enter) || ViceInput.KeyDown(UnityEngine.InputSystem.Key.NumpadEnter)))
            {
                if (!string.IsNullOrWhiteSpace(_inputField.text))
                    OnInputSubmit(_inputField.text);
            }

            if (ViceInput.KeyDown(UnityEngine.InputSystem.Key.Escape))
            {
                CloseChat();
            }
        }

        private void OnInputSubmit(string text)
        {
            if (Time.frameCount == _lastSubmitFrame) return;
            if (string.IsNullOrWhiteSpace(text)) return;
            _lastSubmitFrame = Time.frameCount;
            SendPlayerMessage(text);
            _inputField.text = "";
            if (!ViceTelemetry.DetectSilentMode())
            {
                _inputField.ActivateInputField();
                _inputField.Select();
            }
        }

        public void WarmupOllama()
        {
            if (_warmupSent) return;
            _warmupSent = true;
            StartCoroutine(WarmupOllamaCoroutine());
        }

        private IEnumerator WarmupOllamaCoroutine()
        {
            var reqObj = new OllamaChatRequest
            {
                model = OllamaModel,
                stream = false,
                keep_alive = "15m",
                options = new OllamaOptions { num_gpu = 0, num_thread = 10, num_ctx = 1024, temperature = 0.72f, num_predict = 1 },
                messages = new[] { new ChatMessagePayload { role = "user", content = "你好" } }
            };
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(reqObj));
            using (var req = new UnityWebRequest(OllamaChatUrl, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                req.timeout = 20;
                yield return req.SendWebRequest();
            }
        }

        private void OnSendButtonClick()
        {
            if (_inputField == null || string.IsNullOrWhiteSpace(_inputField.text)) return;
            string t = _inputField.text;
            _inputField.text = "";
            SendPlayerMessage(t);
            if (!ViceTelemetry.DetectSilentMode())
            {
                _inputField.ActivateInputField();
                _inputField.Select();
            }
        }

        public void SendPlayerMessage(string playerText)
        {
            if (!IsChatOpen || ActiveNpc == null || IsAwaitingReply) return;
            string clean = playerText.Trim();
            if (string.IsNullOrEmpty(clean)) return;
            StartCoroutine(SendChatCoroutine(ActiveNpc, clean));
        }

        public IEnumerator SendMessageForQA(ParadisePedestrianAI npc, string playerText)
        {
            OpenChat(npc);
            yield return StartCoroutine(SendChatCoroutine(npc, playerText));
        }

        private IEnumerator SendChatCoroutine(ParadisePedestrianAI npc, string playerText)
        {
            IsAwaitingReply = true;
            LastTurnLiveAi = false;
            LastReplyText = "";
            _history.Add(new ChatMessagePayload { role = "user", content = playerText });
            if (_statusLabel != null) _statusLabel.text = $"{npc.displayName} 正在思考 ({OllamaModel})...";
            RefreshPanelText();

            // 1. Primary path: call local Ollama directly (127.0.0.1:11434/api/chat) so direct EXE runs work with zero Python dependency
            var msgs = new List<ChatMessagePayload>
            {
                new ChatMessagePayload
                {
                    role = "system",
                    content = $"你是{npc.displayName}（{npc.roleTag}）。人设：{npc.personaPrompt}\n现在你正漫步在迈阿密海滨夕阳大道上，与路过的崔佛面对面自然聊天。请严格遵守：\n1. 用自然口语化中文直接回应对方刚才提出的具体话题与问题（1~2句话），记住前面的对话上下文；\n2. 不要机械重复问候语，也不要主动推销服装店（只有对方明确提到买衣服/穿搭/逛街时才顺带提及 Solana 精品店）；\n3. 仅在回复最末尾附带一个情绪标签：[smile]、[laugh]、[warm]、[surprised] 或 [thoughtful]。"
                }
            };
            int keepStart = Mathf.Max(0, _history.Count - 10);
            for (int i = keepStart; i < _history.Count; i++)
                msgs.Add(_history[i]);

            var ollamaReq = new OllamaChatRequest
            {
                model = OllamaModel,
                stream = false,
                keep_alive = "15m",
                options = new OllamaOptions(),
                messages = msgs.ToArray()
            };
            byte[] ollamaBody = Encoding.UTF8.GetBytes(JsonUtility.ToJson(ollamaReq));

            string replyText = null;
            string emotion = "smile";
            string rawErr = null;

            using (var req = new UnityWebRequest(OllamaChatUrl, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(ollamaBody);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                req.timeout = 25;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<OllamaChatResponse>(req.downloadHandler.text);
                        string raw = resp != null && resp.message != null ? resp.message.content : "";
                        if (!string.IsNullOrWhiteSpace(raw))
                        {
                            var m = Regex.Match(raw, @"\[(smile|laugh|warm|surprised|thoughtful)\]", RegexOptions.IgnoreCase);
                            if (m.Success) emotion = m.Groups[1].Value.ToLowerInvariant();
                            replyText = Regex.Replace(raw, @"\[(?:smile|laugh|warm|surprised|thoughtful)\]", "", RegexOptions.IgnoreCase).Trim();
                            LastReplyModel = !string.IsNullOrEmpty(resp.model) ? resp.model : OllamaModel;
                            LastReplySource = "ollama_live_chat";
                            LastTurnLiveAi = true;
                            LiveAiReplyReceived = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        rawErr = ex.Message;
                    }
                }
                else
                {
                    rawErr = $"Ollama 11434 HTTP {req.responseCode}: {req.error}";
                }
            }

            // 2. Secondary fallback: NPC brain bridge (127.0.0.1:18769/api/npc_chat) if Ollama 11434 failed
            if (string.IsNullOrEmpty(replyText))
            {
                var reqObj = new ChatRequestPayload
                {
                    npc_id = npc.citizenId,
                    name = npc.displayName,
                    persona = npc.personaPrompt,
                    player_text = playerText,
                    history = _history.ToArray()
                };
                byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(reqObj));
                using (var req = new UnityWebRequest(BridgeChatUrl, UnityWebRequest.kHttpVerbPOST))
                {
                    req.uploadHandler = new UploadHandlerRaw(body);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                    req.timeout = 18;
                    yield return req.SendWebRequest();

                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            var resp = JsonUtility.FromJson<ChatResponsePayload>(req.downloadHandler.text);
                            if (resp != null && !string.IsNullOrEmpty(resp.reply))
                            {
                                var m = Regex.Match(resp.reply, @"\[(smile|laugh|warm|surprised|thoughtful)\]", RegexOptions.IgnoreCase);
                                if (m.Success) emotion = m.Groups[1].Value.ToLowerInvariant();
                                replyText = Regex.Replace(resp.reply, @"\[(?:smile|laugh|warm|surprised|thoughtful)\]", "", RegexOptions.IgnoreCase).Trim();
                                LastReplyModel = resp.model ?? "";
                                LastReplySource = resp.source ?? "bridge_live_chat";
                                if (LastReplySource == "ollama_live_chat")
                                {
                                    LastTurnLiveAi = true;
                                    LiveAiReplyReceived = true;
                                }
                            }
                        }
                        catch { }
                    }
                    else
                    {
                        rawErr = (rawErr ?? "") + $" | Bridge 18769: {req.error}";
                    }
                }
            }

            if (!string.IsNullOrEmpty(replyText))
            {
                LastReplyText = replyText;
                if (_statusLabel != null)
                    _statusLabel.text = LastTurnLiveAi ? $"AI 实时回复 ({LastReplyModel})" : $"智能桥接回复 ({LastReplySource})";

                _history.Add(new ChatMessagePayload { role = "assistant", content = replyText });
                if (npc != null)
                {
                    npc.ApplyEmotion(emotion, 3.6f);
                    npc.HideBubble();
                }
            }
            else
            {
                Debug.LogWarning($"[ParadiseChatSystem] Live AI chat unavailable: {rawErr}");
                LastReplySource = "offline_error";
                if (_history.Count > 0 && _history[_history.Count - 1].role == "user")
                    _history.RemoveAt(_history.Count - 1);
                if (_statusLabel != null)
                    _statusLabel.text = "未连接本地 AI (11434)，请确认 Ollama 已启动";
                if (_historyText != null)
                {
                    RefreshPanelText();
                    _historyText.text += "\n<color=#FF7777>系统提示：未检测到本地 Ollama (127.0.0.1:11434)，请先启动 Ollama 或使用 play_vice_unity.bat 后重试。</color>";
                    IsAwaitingReply = false;
                    yield break;
                }
            }

            IsAwaitingReply = false;
            RefreshPanelText();
            if (!ViceTelemetry.DetectSilentMode() && _inputField != null && IsChatOpen)
            {
                _inputField.ActivateInputField();
                _inputField.Select();
            }
        }

        private void RefreshPanelText()
        {
            if (ActiveNpc == null) return;
            if (_headerTitle != null)
                _headerTitle.text = $"{ActiveNpc.displayName}  ·  {ActiveNpc.roleTag}";
            if (_headerMood != null)
                _headerMood.text = $"● {ActiveNpc.CurrentMoodLabel}";

            if (_historyText != null)
            {
                int start = Mathf.Max(0, _history.Count - 1);
                int estLines = 0;
                for (int i = _history.Count - 1; i >= 0; i--)
                {
                    int len = (_history[i].content != null ? _history[i].content.Length : 0) + 8;
                    int msgLines = Mathf.Max(1, Mathf.CeilToInt(len / 50f));
                    int kept = _history.Count - i;
                    if (kept > 2 && estLines + msgLines > 6) break;
                    estLines += msgLines;
                    start = i;
                    if (kept >= 6) break;
                }
                var sb = new StringBuilder();
                for (int i = start; i < _history.Count; i++)
                {
                    var m = _history[i];
                    if (m.role == "user")
                        sb.AppendLine($"<color=#FFD266>崔佛（你）：</color>{m.content}");
                    else
                        sb.AppendLine($"<color=#64EEFF>{ActiveNpc.displayName}：</color>{m.content}");
                }
                _historyText.text = sb.ToString().TrimEnd();
            }
        }

        private GameObject MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text MakeText(string name, Transform parent, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            return t;
        }

        private static void FillParent(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
