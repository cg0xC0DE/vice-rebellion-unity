@echo off
chcp 65001 >nul
title 罪恶反叛 3.0 · Unity 6.7 URP 开源版

cd /d "%~dp0"
set "VICE_SILENT_QA="

echo ============================================================
echo   《罪恶反叛 3.0 · Unity 6.7 URP 开源版》
echo ============================================================
echo.
echo [1/3] 检查本地 Ollama 服务 (127.0.0.1:11434 / qwen2.5:3b)...
netstat -ano | findstr ":11434 " >nul 2>&1
if errorlevel 1 (
    if exist "%LOCALAPPDATA%\Programs\Ollama\ollama.exe" (
        start /min "OllamaServe" "%LOCALAPPDATA%\Programs\Ollama\ollama.exe" serve
    ) else (
        start /min "OllamaServe" ollama serve
    )
    timeout /t 2 /nobreak >nul
    echo       已后台启动 Ollama 本地大模型服务。
) else (
    echo       检测到 11434 端口 Ollama 服务已就绪。
)

echo [2/3] 检查本地 AI 市民大脑桥 (127.0.0.1:18769)...
netstat -ano | findstr ":18769 " >nul 2>&1
if errorlevel 1 (
    if exist "%LOCALAPPDATA%\Python\bin\python.exe" (
        start /min "ViceNPCBrain" "%LOCALAPPDATA%\Python\bin\python.exe" Tools\npc_brain_bridge.py
    ) else (
        start /min "ViceNPCBrain" python Tools\npc_brain_bridge.py
    )
    timeout /t 2 /nobreak >nul
    echo       已后台启动 NPC AI 大脑桥服务（实时聊天与街头 AI 同步激活）。
) else (
    echo       检测到 18769 端口服务已就绪。
)

echo [3/3] 启动 2560x1440 独立客户端（双分支剧情 / RTX 光影与 AI 实时对话）...
echo.
echo 操作键位说明：
echo   开场公寓选择    : [1] 听索尔的话出去买衣服（日落海滨极限画质 + 真实 AI 自由聊天）
echo                     [2] / [E] 掀翻屋子拒做家务（经典老崔暴走抢车火力线）
echo   和平日落海滨线  : 靠近路边高精 AI 市民按 [E] 打招呼，底部可中文打字实时聊天；[F2] 可随时切换暴走线
echo   WASD / 方向键   : 漫步 / 驾驶敞篷 V8 肌肉车（[H] 鸣笛 / [E] 招募辣妹上副驾 / [Space] 漂移）
echo   Left Shift      : 加速 / 冲刺
echo   鼠标左键 / 右键 : M134 加特林扫射 / 精准瞄准（暴走线）
echo   V / F / R       : 一三人称切换 / 上下任意未爆车辆 / 扑街满血重开
echo   Esc             : 结束聊天或锁定 / 释放鼠标指针
echo.

start "" "%~dp0Builds\ViceRebellionUnity\ViceRebellionUnity.exe" -screen-width 2560 -screen-height 1440 -popupwindow
