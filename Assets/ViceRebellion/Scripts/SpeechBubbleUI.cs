using UnityEngine;
using UnityEngine.UI;

namespace ViceRebellion
{
    public class SpeechBubbleUI : MonoBehaviour
    {
        private Canvas _canvas;
        private Text _text;
        private Image _bg;
        private float _hideAt;
        private bool _isAi;

        public bool IsVisible => _canvas != null && _canvas.enabled;
        public bool IsAiTagged => _isAi;

        private void EnsureUI()
        {
            if (_canvas != null) return;

            var go = new GameObject("BubbleCanvas");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.26f, 0f);
            go.transform.localScale = Vector3.one * 0.0042f;

            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 40;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(600f, 156f);

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(go.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _bg = bgGo.AddComponent<Image>();
            _bg.color = new Color(0.05f, 0.07f, 0.12f, 0.94f);

            // Bright crisp GTA comic border accent
            var outline = bgGo.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.78f, 0.22f, 0.98f);
            outline.effectDistance = new Vector2(4f, -4f);

            var txtGo = new GameObject("Txt");
            txtGo.transform.SetParent(bgGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(18f, 10f);
            txtRt.offsetMax = new Vector2(-18f, -10f);

            _text = txtGo.AddComponent<Text>();
            _text.font = ViceTelemetry.GetChineseFont(40);
            _text.fontSize = 40;
            _text.lineSpacing = 0.96f;
            _text.fontStyle = FontStyle.Bold;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.color = new Color(1f, 0.94f, 0.65f, 1f);

            _canvas.enabled = false;
        }

        public void Show(string line, bool isAi = false, float duration = 4.6f, string speakerTag = null, Color? neonCol = null)
        {
            if (string.IsNullOrEmpty(line)) return;
            EnsureUI();
            _isAi = isAi;
            _text.text = isAi ? $"<color=#38E8FF>[AI]</color> {line}" : line;
            _text.supportRichText = true;
            _bg.color = isAi ? new Color(0.04f, 0.10f, 0.18f, 0.95f) : new Color(0.07f, 0.06f, 0.10f, 0.94f);
            _hideAt = Time.time + duration;
            _canvas.enabled = true;

            // Stream nearby NPC lines into Cyberpunk 2077-style glowing bottom-screen subtitle feed!
            var cam = Camera.main;
            if (cam == null || Vector3.Distance(cam.transform.position, transform.position) < 30f)
            {
                string tag = string.IsNullOrEmpty(speakerTag) ? (isAi ? "AI路人" : "路人") : speakerTag;
                Color c = neonCol ?? (isAi ? new Color(0.24f, 0.96f, 1f) : new Color(0.45f, 0.92f, 1f));
                ViceHUD.Instance?.PushNeonDialogue(tag, line, c, Mathf.Min(duration, 4.0f));
            }
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.enabled = false;
        }

        private void LateUpdate()
        {
            if (_canvas == null || !_canvas.enabled) return;
            if (Time.time > _hideAt)
            {
                _canvas.enabled = false;
                return;
            }
            var cam = Camera.main;
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, _canvas.transform.position);
                if (dist > 44f)
                {
                    _canvas.enabled = false;
                    return;
                }
                float dynScale = Mathf.Clamp(dist * 0.00046f, 0.0028f, 0.0068f);
                _canvas.transform.localScale = Vector3.one * dynScale;
                _canvas.transform.rotation = Quaternion.LookRotation(_canvas.transform.position - cam.transform.position, Vector3.up);
            }
        }
    }
}
