using System.Collections.Generic;
using UnityEngine;

namespace ViceRebellion
{
    public class ViceHUD : MonoBehaviour
    {
        public static ViceHUD Instance { get; private set; }

        private class NeonLine
        {
            public string speaker;
            public string text;
            public Color neonColor;
            public float expiresAt;
        }
        private readonly List<NeonLine> _neonLines = new List<NeonLine>();

        private string _bannerText = "";
        private Color _bannerCol = Color.white;
        private float _bannerUntil = 0f;

        private string _toastText = "";
        private Color _toastCol = Color.green;
        private float _toastUntil = 0f;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _statStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _wastedStyle;
        private Texture2D _whiteTex;
        private Texture2D _bloodVigTex;
        private float _smoothFps = 60f;

        private PedestrianPanicAI[] _cachedPeds = new PedestrianPanicAI[0];
        private PickupItem[] _cachedPickups = new PickupItem[0];
        private float _nextRadarScanAt = -1f;
        private float _hitMarkerUntil = 0f;
        private bool _hitMarkerKill = false;

        public void TriggerHitMarker(bool isKill)
        {
            _hitMarkerUntil = Time.unscaledTime + (isKill ? 0.24f : 0.14f);
            if (isKill) _hitMarkerKill = true;
            else if (Time.unscaledTime > _hitMarkerUntil - 0.05f) _hitMarkerKill = false;
        }

        public void PushNeonDialogue(string speaker, string text, Color neonColor, float duration = 4.2f)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = _neonLines.Count - 1; i >= 0; i--)
            {
                if (_neonLines[i].text == text && _neonLines[i].expiresAt > Time.unscaledTime + 1.5f)
                    return;
            }
            _neonLines.Add(new NeonLine { speaker = speaker, text = text, neonColor = neonColor, expiresAt = Time.unscaledTime + duration });
            if (_neonLines.Count > 3) _neonLines.RemoveAt(0);
        }

        private void Awake() => Instance = this;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
            {
                ViceTelemetry.FrameTimes.Add(dt);
                _smoothFps = Mathf.Lerp(_smoothFps, 1f / dt, 0.08f);
            }
            for (int i = _neonLines.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > _neonLines[i].expiresAt) _neonLines.RemoveAt(i);
            if (Time.unscaledTime >= _nextRadarScanAt)
            {
                _nextRadarScanAt = Time.unscaledTime + 0.45f;
                _cachedPeds = FindObjectsByType<PedestrianPanicAI>(FindObjectsSortMode.None);
                _cachedPickups = FindObjectsByType<PickupItem>(FindObjectsSortMode.None);
            }
        }

        public void ShowBanner(string text, Color col, float dur = 3.5f)
        {
            _bannerText = text;
            _bannerCol = col;
            _bannerUntil = Time.unscaledTime + dur;
        }

        public void ClearBanner()
        {
            _bannerText = "";
            _bannerUntil = 0f;
        }

        public void ClearNeonDialogue()
        {
            _neonLines.Clear();
        }

        public void ShowToast(string text, Color col, float dur = 2.5f)
        {
            _toastText = text;
            _toastCol = col;
            _toastUntil = Time.unscaledTime + dur;
        }

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_bloodVigTex == null)
            {
                const int N = 128;
                _bloodVigTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                _bloodVigTex.wrapMode = TextureWrapMode.Clamp;
                var cols = new Color[N * N];
                float inv = 2f / (N - 1);
                for (int y = 0; y < N; y++)
                {
                    float dy = y * inv - 1f;
                    for (int x = 0; x < N; x++)
                    {
                        float dx = x * inv - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float edge = Mathf.Clamp01((r - 0.36f) / 0.65f);
                        float a = Mathf.Pow(edge, 1.35f) * 0.96f;
                        cols[y * N + x] = new Color(0.76f, 0.02f, 0.03f, a);
                    }
                }
                _bloodVigTex.SetPixels(cols);
                _bloodVigTex.Apply();
            }
            if (_titleStyle != null) return;
            Font fn = ViceTelemetry.GetChineseFont(26);
            _titleStyle = new GUIStyle(GUI.skin.label) { font = fn, fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            _titleStyle.normal.textColor = Color.white;

            _statStyle = new GUIStyle(GUI.skin.label) { font = fn, fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            _statStyle.normal.textColor = Color.white;

            _subStyle = new GUIStyle(GUI.skin.label) { font = fn, fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _subStyle.normal.textColor = new Color(1f, 0.94f, 0.65f);

            _bannerStyle = new GUIStyle(GUI.skin.label) { font = fn, fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _wastedStyle = new GUIStyle(GUI.skin.label) { font = fn, fontSize = 68, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width;
            float h = Screen.height;
            float sc = Mathf.Clamp(h / 1080f, 0.75f, 1.5f);

            var pc = PlayerController.Instance;
            var vitals = pc != null ? pc.GetComponent<PlayerVitals>() : null;

            // 0. Near-Death / Wasted Radial Crimson Blood-Edge Vignette Overlay
            if (vitals != null && (vitals.IsNearDeath || vitals.IsDead))
            {
                float alpha = vitals.IsDead
                    ? 0.78f
                    : Mathf.Clamp01(0.78f + 0.18f * Mathf.Sin(Time.unscaledTime * 7.5f));
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), _bloodVigTex, ScaleMode.StretchToFill);
                GUI.color = prev;
            }

            // Cinematic Hero Intro Nameplate ("崔佛") during frontal hero reveal
            if (pc != null && pc.CurrentAct == PlayerController.ActPhase.Intro360)
            {
                if (pc.ShowIntroNameCard)
                {
                    float nx = 56f * sc;
                    float nw = 380f * sc;
                    float nh = 132f * sc;
                    float ny = h * 0.56f;
                    DrawRect(new Rect(nx, ny, nw, nh), new Color(0.03f, 0.04f, 0.07f, 0.84f));
                    DrawRect(new Rect(nx, ny, 7f * sc, nh), new Color(1f, 0.58f, 0.14f));
                    _statStyle.fontSize = Mathf.RoundToInt(64 * sc);
                    _statStyle.normal.textColor = Color.black;
                    GUI.Label(new Rect(nx + 24f * sc, ny + 12f * sc, nw - 32f * sc, 78f * sc), "崔佛", _statStyle);
                    _statStyle.normal.textColor = new Color(0.98f, 0.96f, 0.92f);
                    GUI.Label(new Rect(nx + 21f * sc, ny + 9f * sc, nw - 32f * sc, 78f * sc), "崔佛", _statStyle);
                    _statStyle.fontSize = Mathf.RoundToInt(19 * sc);
                    _statStyle.normal.textColor = new Color(1f, 0.72f, 0.24f);
                    GUI.Label(new Rect(nx + 23f * sc, ny + 88f * sc, nw - 30f * sc, 28f * sc), "南方荒原狠人  ·  迈阿密暴走主角", _statStyle);
                    _statStyle.fontSize = Mathf.RoundToInt(14 * sc);
                    _statStyle.normal.textColor = new Color(0.80f, 0.85f, 0.92f, 0.85f);
                    GUI.Label(new Rect(w - 220f * sc, 22f * sc, 196f * sc, 26f * sc), "按 [Space] 跳过开场", _statStyle);
                    _statStyle.normal.textColor = Color.white;
                }
                // Hide combat HUD widgets during frontal intro reveal; show skip hint & bottom subtitle only
            }

            bool showCombatHud = pc != null && (pc.InCombatSandbox || pc.CurrentAct == PlayerController.ActPhase.DoorCuffCG);
            if (pc != null && pc.CurrentAct == PlayerController.ActPhase.MotelChore)
            {
                DrawRect(new Rect(w - 436f * sc, 14f * sc, 418f * sc, 70f * sc), new Color(0.03f, 0.05f, 0.09f, 0.80f));
                DrawRect(new Rect(w - 436f * sc, 14f * sc, 5f * sc, 70f * sc), new Color(1f, 0.72f, 0.24f));
                _titleStyle.fontSize = Mathf.RoundToInt(20 * sc);
                _titleStyle.normal.textColor = new Color(1f, 0.86f, 0.46f);
                GUI.Label(new Rect(w - 424f * sc, 20f * sc, 396f * sc, 28f * sc), "迈阿密汽车旅馆 · 客厅", _titleStyle);
                _titleStyle.fontSize = Mathf.RoundToInt(15 * sc);
                _titleStyle.normal.textColor = new Color(0.78f, 0.90f, 0.98f);
                GUI.Label(new Rect(w - 424f * sc, 49f * sc, 396f * sc, 24f * sc), $"按 [1] 出门买衣服  |  [2]/[E] 掀翻  |  {_smoothFps:F0} FPS", _titleStyle);
            }
            if (showCombatHud)
            {
                // 1. Top-Right Wanted Stars & Combat HUD (dark backing card fits spin readout inside cleanly)
                float trH = (pc != null && pc.InCombatSandbox) ? 136f * sc : 114f * sc;
                DrawRect(new Rect(w - 436 * sc, 14 * sc, 418 * sc, trH), new Color(0.03f, 0.05f, 0.09f, 0.80f));
                GUILayout.BeginArea(new Rect(w - 424 * sc, 20 * sc, 396 * sc, 110 * sc));
                string stars = "";
                for (int i = 0; i < 5; i++) stars += i < ViceTelemetry.WantedStars ? "★ " : "☆ ";
                bool flash = (ViceTelemetry.WantedStars > 0) && (Mathf.FloorToInt(Time.unscaledTime * 5f) % 2 == 0);
                _titleStyle.fontSize = Mathf.RoundToInt(28 * sc);
                _titleStyle.normal.textColor = flash ? new Color(1f, 0.25f, 0.25f) : (ViceTelemetry.WantedStars > 0 ? new Color(1f, 0.85f, 0.25f) : new Color(0.75f, 0.80f, 0.88f));
                GUILayout.Label(stars.TrimEnd(), _titleStyle);

                _titleStyle.fontSize = Mathf.RoundToInt(18 * sc);
                _titleStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f);
                string weaponName = pc != null && pc.IsDriving ? "V8 敞篷肌肉车 [F下车]" : (pc != null && pc.InCombatSandbox ? "M134 六管加特林 [左键扫射]" : "赤手空拳 [E掀翻/找武器]");
                GUILayout.Label(weaponName, _titleStyle);
                GUILayout.Label($"击杀 {ViceTelemetry.TotalKills}  |  爆车 {ViceTelemetry.VehiclesExploded}  |  AI路人 {ViceTelemetry.CrowdFleeingCount}  |  {_smoothFps:F0} FPS", _titleStyle);
                GUILayout.EndArea();

                if (pc != null && pc.InCombatSandbox && pc.MinigunSpin > 0.05f)
                {
                    float sw = 248f * sc;
                    float sx = w - 424f * sc + (396f * sc - sw);
                    float sy = 114f * sc;
                    DrawRect(new Rect(sx, sy, sw, 14f * sc), new Color(0.10f, 0.13f, 0.18f, 0.95f));
                    Color spinCol = pc.MinigunSpin >= 0.88f ? new Color(1f, 0.52f, 0.12f) : new Color(1f, 0.82f, 0.22f);
                    DrawRect(new Rect(sx, sy, sw * pc.MinigunSpin, 14f * sc), spinCol);
                    _statStyle.fontSize = Mathf.RoundToInt(14 * sc);
                    _statStyle.normal.textColor = new Color(1f, 0.88f, 0.42f);
                    GUI.Label(new Rect(sx - 134f * sc, sy - 3f * sc, 128f * sc, 22f * sc), $"转速 {Mathf.RoundToInt(pc.MinigunSpin * 100f)}%", _statStyle);
                    _statStyle.normal.textColor = Color.white;
                }
            }

            // 2. Bottom-Left GTA Radar Minimap + Green HP Bar + Blue Armor Bar
            float mapSize = 165f * sc;
            float mapX = 24f * sc;
            float mapY = h - mapSize - 56f * sc;
            float cardX = mapX + mapSize + 14f * sc;
            float cardW = 304f * sc;
            float cardH = 102f * sc;
            float cardY = mapY + mapSize - cardH + 4f * sc;
            bool showRadarAndVitals = pc == null || (pc.CurrentAct != PlayerController.ActPhase.Intro360 && pc.CurrentAct != PlayerController.ActPhase.PeacefulSunset && pc.CurrentAct != PlayerController.ActPhase.MotelChore);
            if (showRadarAndVitals)
            {
                DrawRect(new Rect(mapX - 4f, mapY - 4f, mapSize + 8f, mapSize + 8f), new Color(0.03f, 0.04f, 0.07f, 0.88f));
                DrawRect(new Rect(mapX, mapY, mapSize, mapSize), new Color(0.09f, 0.14f, 0.20f, 0.92f));
            // Coastline blue strip on left of radar (-X is ocean!)
            DrawRect(new Rect(mapX, mapY, mapSize * 0.24f, mapSize), new Color(0.06f, 0.34f, 0.48f, 0.78f));

            if (pc != null)
            {
                Vector3 pPos = pc.transform.position;
                float radarRange = 55f;
                Vector2 ToRadar(Vector3 world)
                {
                    float dx = Mathf.Clamp((world.x - pPos.x) / radarRange, -0.48f, 0.48f);
                    float dz = Mathf.Clamp((world.z - pPos.z) / radarRange, -0.48f, 0.48f);
                    return new Vector2(mapX + mapSize * (0.5f + dx), mapY + mapSize * (0.5f - dz));
                }
                // Crowd dots (cyan/white)
                foreach (var ped in _cachedPeds)
                {
                    if (ped == null || ped.IsDead) continue;
                    var rp = ToRadar(ped.transform.position);
                    DrawRect(new Rect(rp.x - 2f, rp.y - 2f, 4f, 4f), ped.IsPanicking ? Color.yellow : Color.white);
                }
                // Enemy dots (red/blue)
                if (WantedDirector.Instance != null)
                {
                    foreach (var en in WantedDirector.Instance.ActiveEnemies)
                    {
                        if (en == null || en.IsDead) continue;
                        var rp = ToRadar(en.transform.position);
                        DrawRect(new Rect(rp.x - 3f, rp.y - 3f, 6f, 6f), Color.red);
                    }
                    if (WantedDirector.Instance.ActiveChopper != null)
                    {
                        var rp = ToRadar(WantedDirector.Instance.ActiveChopper.transform.position);
                        DrawRect(new Rect(rp.x - 5f, rp.y - 5f, 10f, 10f), new Color(1f, 0.25f, 1f));
                    }
                }
                // Pickups (green)
                foreach (var pk in _cachedPickups)
                {
                    if (pk == null) continue;
                    var rp = ToRadar(pk.transform.position);
                    DrawRect(new Rect(rp.x - 3f, rp.y - 3f, 6f, 6f), new Color(0.25f, 1f, 0.45f));
                }
                // V8 Convertible Muscle Car (bright cyan car marker)
                if (pc.muscleCar != null)
                {
                    var rp = ToRadar(pc.muscleCar.transform.position);
                    DrawRect(new Rect(rp.x - 4f, rp.y - 4f, 8f, 8f), new Color(0.20f, 0.92f, 1f));
                }
                // Roadside Pickup Ladies (hot neon pink markers)
                foreach (var lady in RoadsidePickupNPC.All)
                {
                    if (lady == null || lady.State == RoadsidePickupNPC.PickupState.SeatedPassenger) continue;
                    var rp = ToRadar(lady.transform.position);
                    DrawRect(new Rect(rp.x - 3.5f, rp.y - 3.5f, 7f, 7f), new Color(1f, 0.25f, 0.78f));
                }
                // Center Trevor marker
                DrawRect(new Rect(mapX + mapSize * 0.5f - 4f, mapY + mapSize * 0.5f - 4f, 8f, 8f), new Color(1f, 0.65f, 0.12f));
            }

            // Bold frosted Vitals Card right beside minimap for instant readability
            float hpVal = vitals != null ? vitals.HP : 100f;
            float maxHpVal = vitals != null ? vitals.maxHp : 100f;
            float armVal = vitals != null ? vitals.Armor : 0f;
            float maxArmVal = vitals != null ? vitals.maxArmor : 100f;
            float hpPct = Mathf.Clamp01(hpVal / maxHpVal);
            float armPct = Mathf.Clamp01(armVal / maxArmVal);

            DrawRect(new Rect(cardX, cardY, cardW, cardH), new Color(0.03f, 0.05f, 0.09f, 0.84f));
            DrawRect(new Rect(cardX, cardY, 4f * sc, cardH), hpPct <= 0.28f ? new Color(1f, 0.2f, 0.2f) : new Color(0.22f, 0.88f, 0.42f));

            float bx = cardX + 14f * sc;
            float bw = cardW - 26f * sc;
            float hpY = cardY + 10f * sc;
            DrawRect(new Rect(bx, hpY, bw, 25f * sc), new Color(0.10f, 0.12f, 0.16f, 0.94f));
            Color hpCol = hpPct <= 0.28f ? new Color(0.98f, 0.18f, 0.18f) : (hpPct <= 0.55f ? new Color(0.95f, 0.72f, 0.18f) : new Color(0.18f, 0.86f, 0.36f));
            DrawRect(new Rect(bx, hpY, bw * hpPct, 25f * sc), hpCol);
            _statStyle.fontSize = Mathf.RoundToInt(16 * sc);
            _statStyle.normal.textColor = Color.white;
            string regenTag = "";
            if (vitals != null && vitals.SpawnShieldRemaining > 0.05f)
                regenTag = $"  [保护 {vitals.SpawnShieldRemaining:F1}s]";
            else if (vitals != null && vitals.IsRegenerating)
                regenTag = "  +缓慢回血";
            GUI.Label(new Rect(bx + 8f * sc, hpY + 2f * sc, bw - 12f * sc, 23f * sc), $"HP  {Mathf.CeilToInt(hpVal)} / {Mathf.RoundToInt(maxHpVal)}{regenTag}", _statStyle);

            float armY = hpY + 33f * sc;
            DrawRect(new Rect(bx, armY, bw, 22f * sc), new Color(0.10f, 0.12f, 0.16f, 0.94f));
            DrawRect(new Rect(bx, armY, bw * armPct, 22f * sc), new Color(0.20f, 0.74f, 1f));
            _statStyle.fontSize = Mathf.RoundToInt(15 * sc);
            GUI.Label(new Rect(bx + 8f * sc, armY + 2f * sc, bw - 12f * sc, 20f * sc), $"防弹护甲  {Mathf.CeilToInt(armVal)} / {Mathf.RoundToInt(maxArmVal)}", _statStyle);

            _statStyle.fontSize = Mathf.RoundToInt(13 * sc);
            _statStyle.normal.textColor = new Color(0.80f, 0.86f, 0.94f);
            GUI.Label(new Rect(bx, armY + 28f * sc, bw, 20f * sc), "掩体后方4秒缓慢回血  |  掉落药包/护甲", _statStyle);
            _statStyle.normal.textColor = Color.white;
            } // end if !Intro360

            // 2B. Motel Dual-Branch Choice Overlay & Peaceful Sunset Minimalist HUD
            bool chatOpen = ParadiseChatSystem.Instance != null && ParadiseChatSystem.Instance.IsChatOpen;
            if (pc != null && pc.CurrentAct == PlayerController.ActPhase.MotelChore && !pc.ChoreFlipped && !pc.PeacefulChoiceSelected)
            {
                float cw = 880f * sc;
                float ch = 128f * sc;
                float cxBox = w * 0.5f - cw * 0.5f;
                float cyBox = h * 0.54f;
                DrawRect(new Rect(cxBox, cyBox, cw, ch), new Color(0.03f, 0.05f, 0.09f, 0.88f));
                DrawRect(new Rect(cxBox, cyBox, 6f * sc, ch), new Color(1f, 0.72f, 0.24f));

                _statStyle.fontSize = Mathf.RoundToInt(20 * sc);
                _statStyle.normal.textColor = new Color(1f, 0.88f, 0.45f);
                GUI.Label(new Rect(cxBox + 22f * sc, cyBox + 10f * sc, cw - 36f * sc, 30f * sc), "索尔让你出去买新衣服 —— 选择你的今日迈阿密路线：", _statStyle);

                DrawRect(new Rect(cxBox + 22f * sc, cyBox + 46f * sc, cw - 44f * sc, 34f * sc), new Color(0.08f, 0.22f, 0.24f, 0.90f));
                _statStyle.fontSize = Mathf.RoundToInt(18 * sc);
                _statStyle.normal.textColor = new Color(0.45f, 0.98f, 0.96f);
                GUI.Label(new Rect(cxBox + 32f * sc, cyBox + 50f * sc, cw - 60f * sc, 28f * sc), "按 [1]  老老实实出门买衣服  ·  夕阳海滨极限光追画质大赏（零警卫 + 真实 AI 自由打字聊天）", _statStyle);

                DrawRect(new Rect(cxBox + 22f * sc, cyBox + 85f * sc, cw - 44f * sc, 34f * sc), new Color(0.24f, 0.08f, 0.10f, 0.90f));
                _statStyle.normal.textColor = new Color(1f, 0.56f, 0.44f);
                GUI.Label(new Rect(cxBox + 32f * sc, cyBox + 89f * sc, cw - 60f * sc, 28f * sc), "按 [2] 或 [E]  掀翻洗衣篮拒绝跑腿  ·  触发警匪突袭与全城加特林暴走线", _statStyle);
                _statStyle.normal.textColor = Color.white;
            }
            else if (pc != null && pc.CurrentAct == PlayerController.ActPhase.PeacefulSunset && !chatOpen)
            {
                DrawRect(new Rect(w - 614f * sc, 16f * sc, 596f * sc, 68f * sc), new Color(0.04f, 0.06f, 0.10f, 0.72f));
                DrawRect(new Rect(w - 614f * sc, 16f * sc, 5f * sc, 68f * sc), new Color(1f, 0.70f, 0.28f));
                _titleStyle.fontSize = Mathf.RoundToInt(18 * sc);
                _titleStyle.normal.textColor = new Color(1f, 0.86f, 0.48f);
                GUI.Label(new Rect(w - 600f * sc, 21f * sc, 570f * sc, 26f * sc), $"迈阿密海滨 · 夕阳画质巡礼  |  {_smoothFps:F0} FPS", _titleStyle);
                _titleStyle.fontSize = Mathf.RoundToInt(15 * sc);
                _titleStyle.normal.textColor = new Color(0.75f, 0.94f, 1f);
                string dressHint = pc.BoughtDressForSol ? "已购入夕阳礼服" : "前往 Solana 精品店买礼服";
                GUI.Label(new Rect(w - 600f * sc, 49f * sc, 570f * sc, 24f * sc), $"RTX SSR+GTAO 全开  |  {dressHint}  |  [F2] 切暴走线", _titleStyle);
            }

            // 3. Center-Top Event Banner & Door Rage Bar
            if (pc != null && pc.CurrentAct == PlayerController.ActPhase.DoorCuffCG)
            {
                float rw = 440f * sc;
                DrawRect(new Rect(w * 0.5f - 290f * sc, h * 0.045f, 580f * sc, 94f * sc), new Color(0.03f, 0.03f, 0.05f, 0.72f));
                DrawRect(new Rect(w * 0.5f - rw * 0.5f, h * 0.105f, rw, 24f * sc), new Color(0f, 0f, 0f, 0.85f));
                DrawRect(new Rect(w * 0.5f - rw * 0.5f, h * 0.105f, rw * pc.RageProgress, 24f * sc), new Color(0.95f, 0.12f, 0.12f));
                _bannerStyle.fontSize = Mathf.RoundToInt(25 * sc);
                _bannerStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);
                GUI.Label(new Rect(w * 0.5f - 280f * sc, h * 0.052f, 560f * sc, 40f * sc), $"怒气爆表挣脱手铐！ {Mathf.RoundToInt(pc.RageProgress * 100)}%", _bannerStyle);
            }
            else if (Time.unscaledTime < _bannerUntil && !string.IsNullOrEmpty(_bannerText))
            {
                DrawRect(new Rect(w * 0.5f - 360f * sc, 26f * sc, 720f * sc, 52f * sc), new Color(0.04f, 0.04f, 0.06f, 0.82f));
                _bannerStyle.fontSize = Mathf.RoundToInt(28 * sc);
                _bannerStyle.normal.textColor = _bannerCol;
                GUI.Label(new Rect(w * 0.5f - 360f * sc, 26f * sc, 720f * sc, 52f * sc), _bannerText, _bannerStyle);
            }

            // Toast notification
            if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toastText))
            {
                _bannerStyle.fontSize = Mathf.RoundToInt(22 * sc);
                _bannerStyle.normal.textColor = _toastCol;
                GUI.Label(new Rect(cardX, cardY - 34f * sc, cardW, 30f * sc), _toastText, _bannerStyle);
            }

            // 4. Center Dynamic Recoil Crosshair & Hit/Kill Marker during combat
            if (pc != null && pc.InCombatSandbox && !pc.IsDriving && (vitals == null || !vitals.IsDead))
            {
                float cx = w * 0.5f, cy = h * 0.5f;
                float gap = (4.5f + pc.RecoilHeat * 12f + pc.MinigunSpin * 4.5f) * sc;
                float len = (9.5f + pc.RecoilHeat * 3.5f) * sc;
                float th = 2.8f * sc;
                Color shadow = new Color(0f, 0f, 0f, 0.78f);
                Color cc = pc.IsFiring ? new Color(1f, 0.56f, 0.16f) : new Color(1f, 1f, 1f, 0.94f);
                DrawRect(new Rect(cx - gap - len - 1f, cy - th * 0.5f - 1f, len + 2f, th + 2f), shadow);
                DrawRect(new Rect(cx + gap - 1f, cy - th * 0.5f - 1f, len + 2f, th + 2f), shadow);
                DrawRect(new Rect(cx - th * 0.5f - 1f, cy - gap - len - 1f, th + 2f, len + 2f), shadow);
                DrawRect(new Rect(cx - th * 0.5f - 1f, cy + gap - 1f, th + 2f, len + 2f), shadow);
                DrawRect(new Rect(cx - gap - len, cy - th * 0.5f, len, th), cc);
                DrawRect(new Rect(cx + gap, cy - th * 0.5f, len, th), cc);
                DrawRect(new Rect(cx - th * 0.5f, cy - gap - len, th, len), cc);
                DrawRect(new Rect(cx - th * 0.5f, cy + gap, th, len), cc);
                DrawRect(new Rect(cx - 1.5f * sc, cy - 1.5f * sc, 3f * sc, 3f * sc), cc);

                if (Time.unscaledTime < _hitMarkerUntil)
                {
                    Color hc = _hitMarkerKill ? new Color(1f, 0.15f, 0.15f, 0.96f) : new Color(1f, 0.92f, 0.35f, 0.92f);
                    float m = (_hitMarkerKill ? 12f : 8f) * sc;
                    for (int k = 0; k < 4; k++)
                    {
                        float off = (3.5f + k * 2.2f) * sc;
                        float sz = 2.6f * sc;
                        DrawRect(new Rect(cx - off - sz * 0.5f, cy - off - sz * 0.5f, sz, sz), hc);
                        DrawRect(new Rect(cx + off - sz * 0.5f, cy - off - sz * 0.5f, sz, sz), hc);
                        DrawRect(new Rect(cx - off - sz * 0.5f, cy + off - sz * 0.5f, sz, sz), hc);
                        DrawRect(new Rect(cx + off - sz * 0.5f, cy + off - sz * 0.5f, sz, sz), hc);
                    }
                    if (_hitMarkerKill) DrawRect(new Rect(cx - m, cy - 1f, m * 2f, 2f), new Color(1f, 0.15f, 0.15f, 0.35f));
                }
            }

            // 5. Contextual Interaction Prompts & Wanted Escape Timer + Cyberpunk 2077 Glowing Neon Dialogue Feed
            var wd = WantedDirector.Instance;
            if (wd != null && wd.IsEscaping && (vitals == null || !vitals.IsDead))
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 8f);
                DrawRect(new Rect(w * 0.5f - 210f * sc, 92f * sc, 420f * sc, 36f * sc), new Color(0.03f, 0.08f, 0.05f, 0.86f));
                _bannerStyle.fontSize = Mathf.RoundToInt(20 * sc);
                _bannerStyle.normal.textColor = new Color(0.28f, 1f, 0.55f, pulse);
                GUI.Label(new Rect(w * 0.5f - 210f * sc, 94f * sc, 420f * sc, 32f * sc), $"正在甩开警察追捕... {Mathf.Max(0.1f, 8.0f - wd.EscapeTimer):F1}s", _bannerStyle);
            }

            string ctxPrompt = null;
            if (pc != null && pc.CurrentAct == PlayerController.ActPhase.PeacefulSunset && !chatOpen)
            {
                if (pc.IsDriving && pc.NearbyPickupLady != null)
                    ctxPrompt = "按 [H] 鸣笛 / [E] 招呼路边辣妹上副驾";
                else if (pc.IsDriving && RoadsidePickupNPC.ActivePassenger != null && pc.CurrentCarSpeedAbs < 5.5f)
                    ctxPrompt = "按 [E] 让副驾下车  |  [H] 鸣笛  |  [Space] 手刹漂移  |  [F] 下车";
                else if (pc.IsDriving)
                    ctxPrompt = "[WASD] 夕阳海岸兜风驾驶  |  [Space] 手刹漂移  |  [H] 鸣笛  |  [F] 下车";
                else if (pc.NearbyParadiseNpc != null && pc.NearbyDrivableCar != null)
                    ctxPrompt = $"按 [E] 跟「{pc.NearbyParadiseNpc.displayName}」聊天  |  按 [F] 上车兜风";
                else if (pc.NearbyParadiseNpc != null)
                    ctxPrompt = $"按 [E] 跟「{pc.NearbyParadiseNpc.displayName}」打招呼 · 打开实时 AI 对话框";
                else if (pc.NearBoutique && !pc.BoughtDressForSol)
                    ctxPrompt = "按 [E] 在 Solana 海滨精品店为索尔选购日落礼服";
                else if (pc.NearbyDrivableCar != null)
                    ctxPrompt = "按 [F] 驾驶载具 / 沿迈阿密夕阳大道兜风";
            }
            else if (pc != null && pc.InCombatSandbox && (vitals == null || !vitals.IsDead))
            {
                if (!pc.IsDriving && pc.NearbyDrivableCar != null)
                    ctxPrompt = "按 [F] 驾驶载具 / 冲出重围";
                else if (pc.IsDriving && pc.NearbyPickupLady != null)
                    ctxPrompt = "按 [H] 鸣笛 / [E] 招呼路边辣妹上副驾";
                else if (pc.IsDriving && RoadsidePickupNPC.ActivePassenger != null && pc.CurrentCarSpeedAbs < 5.5f)
                    ctxPrompt = "按 [E] 让副驾下车  |  [H] 鸣笛  |  [Space] 手刹漂移";
                else if (pc.IsDriving)
                    ctxPrompt = "[WASD] 驾驶逃逸  |  [Space] 手刹漂移  |  [H] 鸣笛  |  [F] 下车";
            }
            if (!string.IsNullOrEmpty(ctxPrompt))
            {
                DrawRect(new Rect(w * 0.5f - 290f * sc, h - 220f * sc, 580f * sc, 34f * sc), new Color(0.03f, 0.05f, 0.09f, 0.78f));
                _bannerStyle.fontSize = Mathf.RoundToInt(17 * sc);
                _bannerStyle.normal.textColor = new Color(0.32f, 0.96f, 1f);
                GUI.Label(new Rect(w * 0.5f - 285f * sc, h - 218f * sc, 570f * sc, 30f * sc), ctxPrompt, _bannerStyle);
            }

            // Build Cyberpunk 2077-style fluorescent glowing bottom dialogue feed (hidden when Interactive Chat UI is open!)
            if (!chatOpen)
            {
                var feed = new List<(string text, Color glow)>();
                string curSub = ViceAudioManager.Instance != null ? ViceAudioManager.Instance.CurrentSubtitle : "";
                if (!string.IsNullOrEmpty(curSub))
                    feed.Add((curSub, InferNeonColor(curSub)));
                for (int i = 0; i < _neonLines.Count; i++)
                {
                    var nl = _neonLines[i];
                    string formatted = string.IsNullOrEmpty(nl.speaker) ? nl.text : $"{nl.speaker}：{nl.text}";
                    if (!string.IsNullOrEmpty(curSub) && (curSub.Contains(nl.text) || formatted == curSub)) continue;
                    feed.Add((formatted, nl.neonColor));
                }
                while (feed.Count > 3) feed.RemoveAt(0);

                _subStyle.fontSize = Mathf.RoundToInt(24 * sc);
                float maxW = 940f * sc;
                float cursorBottom = h - 22f * sc;
                for (int idx = 0; idx < feed.Count; idx++)
                {
                    var entry = feed[feed.Count - 1 - idx];
                    float textH = _subStyle.CalcHeight(new GUIContent(entry.text), maxW - 32f * sc);
                    float boxH = Mathf.Max(44f * sc, textH + 18f * sc);
                    float ly = cursorBottom - boxH;
                    DrawNeonDialogueLine(w * 0.5f, ly, maxW, boxH, sc, entry.text, entry.glow);
                    cursorBottom = ly - 8f * sc;
                }
            }

            // 6. WASTED · 扑街 Real Death Overlay
            if (vitals != null && vitals.IsDead)
            {
                DrawRect(new Rect(0f, h * 0.32f, w, h * 0.34f), new Color(0.05f, 0.01f, 0.01f, 0.86f));
                _wastedStyle.fontSize = Mathf.RoundToInt(74 * sc);
                _wastedStyle.normal.textColor = new Color(0.95f, 0.14f, 0.16f);
                GUI.Label(new Rect(0f, h * 0.34f, w, 90f * sc), "WASTED · 扑街", _wastedStyle);

                _bannerStyle.fontSize = Mathf.RoundToInt(24 * sc);
                _bannerStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(0f, h * 0.46f, w, 40f * sc), $"本次暴走战绩：击杀 {ViceTelemetry.TotalKills}  |  爆车 {ViceTelemetry.VehiclesExploded}  |  击落直升机 {ViceTelemetry.ChoppersDestroyed}", _bannerStyle);
                _bannerStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);
                GUI.Label(new Rect(0f, h * 0.53f, w, 40f * sc), "按 [R] 立即复活重开", _bannerStyle);
            }
        }

        private static Color InferNeonColor(string line)
        {
            if (line.StartsWith("迈阿密辣妹")) return new Color(1f, 0.30f, 0.80f);
            if (line.StartsWith("迈阿密警探") || line.StartsWith("空中一号") || line.StartsWith("SWAT")) return new Color(1f, 0.28f, 0.34f);
            if (line.StartsWith("索尔")) return new Color(0.42f, 1f, 0.62f);
            if (line.StartsWith("路人") || line.StartsWith("AI路人")) return new Color(0.24f, 0.96f, 1f);
            return new Color(1f, 0.84f, 0.30f);
        }

        private void DrawNeonDialogueLine(float cx, float cy, float maxW, float boxH, float sc, string text, Color glow)
        {
            float halfW = maxW * 0.5f;
            Rect textRect = new Rect(cx - halfW + 16f * sc, cy + 4f * sc, maxW - 32f * sc, boxH - 8f * sc);
            DrawRect(new Rect(cx - halfW, cy, maxW, boxH), new Color(0.02f, 0.03f, 0.06f, 0.78f));
            Color outerHalo = new Color(glow.r, glow.g, glow.b, 0.26f);
            Color innerHalo = new Color(glow.r, glow.g, glow.b, 0.48f);
            float o1 = 2.4f * sc;
            float o2 = 1.2f * sc;
            _subStyle.normal.textColor = outerHalo;
            GUI.Label(new Rect(textRect.x - o1, textRect.y, textRect.width, textRect.height), text, _subStyle);
            GUI.Label(new Rect(textRect.x + o1, textRect.y, textRect.width, textRect.height), text, _subStyle);
            GUI.Label(new Rect(textRect.x, textRect.y - o1, textRect.width, textRect.height), text, _subStyle);
            GUI.Label(new Rect(textRect.x, textRect.y + o1, textRect.width, textRect.height), text, _subStyle);
            _subStyle.normal.textColor = innerHalo;
            GUI.Label(new Rect(textRect.x - o2, textRect.y - o2, textRect.width, textRect.height), text, _subStyle);
            GUI.Label(new Rect(textRect.x + o2, textRect.y + o2, textRect.width, textRect.height), text, _subStyle);
            _subStyle.normal.textColor = Color.Lerp(glow, Color.white, 0.74f);
            GUI.Label(textRect, text, _subStyle);
        }
    }
}
