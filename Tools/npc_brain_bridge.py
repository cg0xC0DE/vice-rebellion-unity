"""Miami Vice Rebellion 3.0 NPC Brain Director.
Local Ollama GPU/CPU chat (/api/npc_chat) + ambient panic crowds (/decide) with async fallback.
Start with --offline to skip Ollama.
"""
import argparse
from collections import OrderedDict
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import math
import re
import threading
import time
import requests

PORT = 18769
MODEL_NAME = "qwen3.6:heretic"
CHAT_MODEL_PREFERRED = "qwen2.5:3b"
SESSION = requests.Session()
SESSION.trust_env = False
BASE = "http://127.0.0.1:11434"
VALID_ACTIONS = ("flee_beach", "flee_alley", "crouch_cover", "film_phone", "cheer_trevor")
VALID_EMOTIONS = ("smile", "laugh", "warm", "surprised", "thoughtful")

LINES = {
    "none": (
        "海风吹得挺舒服！",
        "这老爷车真拉风！",
        "迈阿密落日绝了！",
        "今天沙滩人好多！",
        "来杯冰镇汽水！",
        "夕阳下的海洋大道！",
    ),
    "panic": (
        "啊！这个人疯了！",
        "警察！快叫警察！",
        "快跑啊他掏出加特林了！",
        "救命啊别扫射我！",
        "疯子在街上开火了！",
        "快找掩体蹲下！",
    ),
    "swat_van_early_wipeout": (
        "特警车没下人就炸了！",
        "哇靠直接端锅团灭！",
        "SWAT全灭快逃命！",
        "他连装甲车都轰爆了！",
        "警察根本拦不住他！",
        "快跑！特警全报销了！",
    ),
    "neon_sign_fall": (
        "霓虹灯牌被打爆了！",
        "火花乱溅快闪开！",
        "招牌砸下来了小心！",
        "高压电火花好吓人！",
        "天啊灯牌掉下来了！",
        "别站路灯下面！",
    ),
    "hydrant_geyser": (
        "消防栓炸成喷泉了！",
        "街头冲天大水柱！",
        "浑身全湿透了救命！",
        "他把消防栓轰爆了！",
        "别踩滑了快躲开！",
        "水柱喷了十米高！",
    ),
    "chopper_inbound": (
        "直升机来了快躲起来！",
        "天上警用机炮锁定了！",
        "探照灯照过来了快趴！",
        "空中机炮扫射过来了！",
        "直升机尾桨冒烟了！",
        "快进巷子躲机炮！",
    ),
    "player_near_death": (
        "那疯子快倒下了！",
        "他全身是血快冲啊！",
        "快看他一瘸一拐的！",
        "老崔残血还在硬刚！",
        "警察要围死他了！",
        "撑住啊再捡个血包！",
    ),
    "car_explosion": (
        "车炸了！快闪开！",
        "连环爆车了救命啊！",
        "警车飞上天了！",
        "热浪扑脸快往后退！",
        "整条街都在炸！",
        "别靠近着火的车！",
    ),
}

SYSTEM_PROMPT = (
    "你是《罪恶反叛》迈阿密街头AI路人导演。按输入event为每个id生成1条写实街头惊慌反应，"
    "含标点最多12个汉字，分配动作：flee_beach/flee_alley/crouch_cover/film_phone/cheer_trevor。"
    "event说明：panic街头拔枪扫射、swat_van_early_wipeout特警车未下车直接被加特林炸爆端锅、"
    "neon_sign_fall霓虹灯牌与路灯被打爆坠落、hydrant_geyser消防栓炸出高压水柱、"
    "chopper_inbound警用武装直升机探照灯机炮压制、player_near_death主角濒死残血、car_explosion车辆连环爆炸。"
    "严格按JSON格式输出。"
)


def normalize(p):
    if type(p) != dict:
        raise ValueError
    ids = p.get("npc_ids", [2, 3, 4, 5])
    if type(ids) != list or any(type(x) != int or abs(x) > 2147483647 for x in ids):
        raise ValueError
    ids = tuple(dict.fromkeys(ids))[:6]
    event = p.get("event", "none")
    if event == "gun_drawn":
        event = "panic"
    if not isinstance(event, str) or event not in LINES:
        raise ValueError
    stars = int(p.get("stars", 1))
    if event == "none" and (p.get("swat") or p.get("firing") or stars >= 1):
        event = "panic"
    timeout = float(p.get("timeout_s", 14))
    if not math.isfinite(timeout):
        raise ValueError
    return (event, ids, stars, bool(p.get("firing")), bool(p.get("swat"))), min(max(0.1, timeout), 45.0)


def fallback(key, source="fallback"):
    event, ids, *_ = key
    seq = (3, 4, 3, 4, 3, 3) if event == "none" else (0, 1, 2, 0, 1, 3)
    return dict(
        source=source,
        model=MODEL_NAME,
        event=event,
        decisions=[dict(id=i, action=VALID_ACTIONS[seq[k]], line=LINES[event][k % 6]) for k, i in enumerate(ids)],
    )


def query(key, timeout):
    event, ids, stars, firing, swat = key
    item = dict(
        type="object",
        required=["id", "action", "line"],
        properties={
            "id": dict(type="integer", enum=list(ids)),
            "line": dict(type="string", minLength=1, maxLength=12),
            "action": dict(type="string", enum=list(VALID_ACTIONS)),
        },
    )
    schema = dict(
        type="object",
        properties={"decisions": dict(type="array", minItems=len(ids), maxItems=len(ids), items=item)},
        required=["decisions"],
    )
    state = dict(event=event, npc_ids=ids, stars=stars, firing=firing, swat=swat, example=LINES[event][0])
    body = dict(
        model=MODEL_NAME,
        think=False,
        stream=False,
        format=schema,
        keep_alive="10m",
        options=dict(num_gpu=0, num_thread=4, num_predict=256, temperature=0.72, num_ctx=1536),
        messages=[
            dict(role="system", content=SYSTEM_PROMPT),
            dict(role="user", content=json.dumps(state, ensure_ascii=False)),
        ],
    )
    r = SESSION.post(BASE + "/api/chat", json=body, timeout=timeout, allow_redirects=False)
    r.raise_for_status()
    rows = json.loads(r.json()["message"]["content"])["decisions"]
    if type(rows) != list or len(rows) != len(ids):
        raise ValueError
    by_id = {}
    for row in rows:
        i, a, t = row["id"], row["action"], row["line"]
        if type(i) != int or i not in ids or i in by_id or a not in VALID_ACTIONS:
            raise ValueError
        if type(t) != str or not t.strip() or len(t) > 12 or not t.isprintable():
            raise ValueError
        by_id[i] = dict(id=i, action=a, line=t)
    return dict(source="ollama_nothink", model=MODEL_NAME, event=event, decisions=[by_id[i] for i in ids])


class Director:
    def __init__(self, offline=False):
        self.offline = offline
        self.cache = OrderedDict()
        self.lock = threading.Lock()
        self.busy = False
        self.chat_model = CHAT_MODEL_PREFERRED
        if not self.offline:
            threading.Thread(target=self._warmup_chat_model, daemon=True).start()

    def _resolve_chat_model(self):
        try:
            r = SESSION.get(BASE + "/api/tags", timeout=1.2, allow_redirects=False)
            if r.status_code == 200:
                names = [m.get("name", "") for m in r.json().get("models", [])]
                if any(CHAT_MODEL_PREFERRED in n for n in names):
                    self.chat_model = CHAT_MODEL_PREFERRED
                    return CHAT_MODEL_PREFERRED
                if names:
                    self.chat_model = names[0]
                    return names[0]
        except requests.RequestException:
            pass
        self.chat_model = MODEL_NAME
        return MODEL_NAME

    def _warmup_chat_model(self):
        model = self._resolve_chat_model()
        try:
            payload = dict(
                model=model,
                stream=False,
                keep_alive="15m",
                options=dict(num_gpu=0, num_thread=10, num_predict=16, temperature=0.78, num_ctx=1024),
                messages=[dict(role="user", content="hi")],
            )
            if "qwen3" in model:
                payload["think"] = False
            SESSION.post(BASE + "/api/chat", json=payload, timeout=20, allow_redirects=False)
        except requests.RequestException:
            pass

    def chat(self, p):
        start = time.monotonic()
        if not isinstance(p, dict):
            raise ValueError
        npc_name = str(p.get("name") or "迈阿密市民")[:32]
        persona = str(p.get("persona") or "迈阿密海滨大道傍晚散步的当地居民，性格友善热情")[:300]
        player_text = str(p.get("player_text") or "").strip()[:300]
        if not player_text:
            player_text = "你好呀！"
        raw_hist = p.get("history") or []
        history = []
        if isinstance(raw_hist, list):
            for item in raw_hist[-6:]:
                if isinstance(item, dict) and item.get("role") in ("user", "assistant") and isinstance(item.get("content"), str):
                    history.append(dict(role=item["role"], content=item["content"][:220]))

        def finish(reply, emotion, source, model_used):
            return dict(
                reply=reply,
                emotion=emotion if emotion in VALID_EMOTIONS else "smile",
                source=source,
                model=model_used,
                latency_ms=round((time.monotonic() - start) * 1000, 2),
            )

        if self.offline:
            return finish(self._offline_reply(npc_name, player_text), "smile", "fallback:offline", "offline")

        model = self._resolve_chat_model()
        sys_msg = (
            f"你是《罪恶反叛》迈阿密海洋大道傍晚夕阳下的居民「{npc_name}」。\n"
            f"人设：{persona}\n"
            "规则：\n"
            "1. 你正与迎面走来、刚从汽车旅馆出来逛街的路人崔佛面对面愉快聊天（此时街头风和日丽、夕阳绝美、无任何冲突）。\n"
            "2. 用自然口语化的中文回复，18到45个字左右，亲切生动、有画面感。\n"
            "3. 必须在回复最开头用方括号标出你此刻的面部表情标签之一：[smile]、[laugh]、[warm]、[surprised]、[thoughtful]，例如：[smile] 傍晚的海风配上这片晚霞真是绝了！\n"
            "4. 绝不输出JSON、Markdown或多余解释。"
        )
        msgs = [dict(role="system", content=sys_msg)] + history + [dict(role="user", content=player_text)]
        try:
            body = dict(
                model=model,
                stream=False,
                keep_alive="15m",
                options=dict(num_gpu=0, num_thread=10, num_predict=72, temperature=0.78, num_ctx=1024),
                messages=msgs,
            )
            if "qwen3" in model:
                body["think"] = False
            r = SESSION.post(BASE + "/api/chat", json=body, timeout=11.0, allow_redirects=False)
            r.raise_for_status()
            raw = str(r.json()["message"]["content"]).strip()
            emotion = "smile"
            m = re.search(r"\[(smile|laugh|warm|surprised|thoughtful)\]", raw, re.IGNORECASE)
            if m:
                emotion = m.group(1).lower()
            raw = re.sub(r"\[(?:smile|laugh|warm|surprised|thoughtful)\]", "", raw, flags=re.IGNORECASE)
            raw = re.sub(r"\s+", " ", raw).strip(" \"'“”")
            if not raw:
                return finish(self._offline_reply(npc_name, player_text), "smile", "fallback:empty", model)
            return finish(raw, emotion, "ollama_live_chat", model)
        except (requests.RequestException, ValueError, KeyError, TypeError) as e:
            return finish(self._offline_reply(npc_name, player_text), "warm", "fallback:" + type(e).__name__, model)

    def _offline_reply(self, npc_name, player_text):
        if "衣服" in player_text or "买" in player_text or "裙" in player_text:
            return "前面拐角 Solana 精品店新上了不少迈阿密度假裙，夕阳照着试穿特别衬肤色！"
        if "夕阳" in player_text or "美" in player_text or "海" in player_text:
            return "对啊！每天这个点大西洋上的橘红色晚霞把整排椰子树都镀金了，看着特别治愈。"
        if "吃" in player_text or "喝" in player_text or "玩" in player_text:
            return "海洋大道晚风超舒服，前面露天吧台有冰镇青柠特饮，边吹海风边逛最惬意！"
        return f"嗨！我是{npc_name}，今天海洋大道的日落太迷人了，你随便逛逛，有啥想聊随时喊我！"

    def decide(self, p):
        start = time.monotonic()
        key, timeout = normalize(p)

        def finish(res, hit=False):
            return dict(res, cached=hit, latency_ms=round((time.monotonic() - start) * 1000, 3))

        with self.lock:
            saved = self.cache.get(key)
            if saved and saved[0] > start:
                return finish(saved[1], True)
            if self.busy:
                return finish(fallback(key, "fallback:busy"))
            self.busy = True
        if not self.offline and key[1] and "timeout_s" not in p:
            threading.Thread(target=self.resolve, args=(key, 120), daemon=True).start()
            return finish(fallback(key, "fallback:pending"))
        return finish(self.resolve(key, timeout))

    def resolve(self, key, timeout):
        try:
            try:
                res = fallback(key, "fallback:offline") if self.offline or not key[1] else query(key, timeout)
            except (requests.RequestException, ValueError, KeyError, TypeError, IndexError) as e:
                res = fallback(key, "fallback:" + type(e).__name__)
            with self.lock:
                self.cache[key] = (time.monotonic() + 10, res)
                self.cache.move_to_end(key)
                if len(self.cache) > 96:
                    self.cache.popitem(last=False)
            return res
        finally:
            with self.lock:
                self.busy = False


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def send(self, status, obj):
        data = json.dumps(obj, ensure_ascii=False).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        try:
            self.wfile.write(data)
        except ConnectionError:
            pass

    def do_GET(self):
        if self.path != "/health":
            return self.send(404, {"ok": False})
        up = False
        if not self.server.brain.offline:
            try:
                up = SESSION.get(BASE + "/api/tags", timeout=0.6, allow_redirects=False).status_code == 200
            except requests.RequestException:
                pass
        self.send(200, dict(
            ok=True,
            model=MODEL_NAME,
            chat_model=self.server.brain.chat_model,
            think=False,
            ollama_up=up,
            offline=self.server.brain.offline,
        ))

    def do_POST(self):
        if self.path not in ("/decide", "/api/npc_chat"):
            return self.send(404, {"ok": False})
        try:
            n = int(self.headers.get("Content-Length", "0"))
            if not 0 < n <= 32768:
                return self.send(413, {"ok": False})
            payload = json.loads(self.rfile.read(n))
            if self.path == "/api/npc_chat":
                result = self.server.brain.chat(payload)
            else:
                result = self.server.brain.decide(payload)
        except (ValueError, TypeError, OverflowError, RecursionError):
            return self.send(400, {"ok": False})
        self.send(200, result)


def server(port=PORT, offline=False):
    srv = ThreadingHTTPServer(("127.0.0.1", port), Handler)
    srv.brain = Director(offline)
    return srv


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("port", type=int, nargs="?", default=PORT)
    p.add_argument("--offline", action="store_true")
    a = p.parse_args()
    with server(a.port, a.offline) as srv:
        srv.serve_forever()
