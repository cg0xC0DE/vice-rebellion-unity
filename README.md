# Vice Rebellion Unity (`《罪恶反叛 3.0 · Unity URP》`)

基于 **Unity `6000.7.0f1` (URP 17.7)** 构建的迈阿密海滨双分支都市沙盒原型：支持在汽车旅馆开场选择**和平日落海岸逛街线**（SSR 湿润路面、高精度 BlendShape 市民与本地 Ollama 实时多轮中文 AI 对话、敞篷车兜风）或**海洋大道暴走反叛线**（M134 六管加特林扫射、通缉 1–5 星警力/SWAT/武装直升机围剿、飞车跳跃、路边鸣笛载客兜风）。

> 本仓库采用**代码与大型二进制资产分离（Option C）**方案：Git 主仓仅包含场景、C# 源码、Shader 与工程配置（约 `7.8 MiB`）；高精度 `.glb` 模型、`4K HDR` 天空盒与 `.wav` 音频打包托管在 GitHub Releases（`assets-v1`，约 `360 MiB`）。

---

## 快速上手：从零克隆到本地编译运行

### 环境要求

- **Unity Editor**: `6000.7.0f1`（含 Windows Build Support / URP）
- **Python 3.8+** 或 **Windows PowerShell 5.1+**（用于自动拉取 Release 资产包）
- **可选（启用和平模式实时 AI 聊天与暴走线街头 AI）**：[Ollama](https://ollama.com/) + `qwen2.5:3b`

### 1. 克隆代码仓库

```bash
git clone https://github.com/cg0xC0DE/vice-rebellion-unity.git
cd vice-rebellion-unity
```

### 2. 下载并校验 Release 二进制资产包（必须）

在仓库根目录执行以下任一命令，脚本会自动从 GitHub Release `assets-v1` 下载 `vice-rebellion-assets-v1.zip`、校验 SHA-256 并解压回 `Assets/ViceRebellion/`（保留全部原始 GUID `.meta`）：

```bash
# 方式 A：跨平台 Python（推荐，零第三方依赖）
python scripts/fetch_assets.py
```

```powershell
# 方式 B：Windows PowerShell
.\scripts\fetch_assets.ps1
```

如果已手动从 Releases 页面下载好压缩包，可离线校验并解压：

```bash
python scripts/fetch_assets.py --local-zip /path/to/vice-rebellion-assets-v1.zip
```

> 若未下载资产包就直接打开 Unity，编辑器内置的 `AssetPackGuard` 会自动弹窗提示执行上述脚本。

### 3. 使用 Unity `6000.7.0f1` 打开、试玩与编译 EXE

1. 通过 Unity Hub 打开本项目目录，选择 **Unity `6000.7.0f1`**。
2. 等待首次资源导入与 URP Shader 编译完成。
3. 打开主场景 [ViceMiamiUltra.unity](Assets/Scenes/ViceMiamiUltra.unity)，点击顶部 **Play** 即可直接在编辑器中试玩。
4. 如需打包独立 Windows EXE，点击 **File -> Build Profiles -> Build**，将输出路径设为 `Builds/ViceRebellionUnity/ViceRebellionUnity.exe`，编译完成后即可直接运行（也可配合根目录 `play_vice_unity.bat` 一键连同本地 Ollama/AI 桥启动）。

---

## 可选：开启本地 Ollama 实时 AI 对话

游戏在无 AI 服务状态下仍可完整游玩；若希望和平日落分支里的 6 位高精度路人支持中文打字自由对话、多轮上下文记忆与情绪微表情，请本地安装 Ollama 后拉取轻量化中文模型：

```bash
ollama pull qwen2.5:3b
ollama serve
```

- 和平线聊天面板直接请求 `http://127.0.0.1:11434/api/chat`（默认 `num_gpu=0` 纯 CPU 推理，零显存占用），无需额外中间件即可工作。
- 如需同时激活暴走线的街头动态恐慌大脑（`127.0.0.1:18769/decide`），可另外运行：
  ```bash
  pip install requests
  python Tools/npc_brain_bridge.py
  ```

---

## 操控与键位说明

| 场景 / 状态 | 按键 | 功能说明 |
| --- | --- | --- |
| **开场旅馆客厅抉择** | `1` | **和平日落分支**：出门买衣服，零战斗漫步海岸、SSR 湿路面夕阳夜景、与路人 AI 自由对话 |
| **开场旅馆客厅抉择** | `2` 或 `E` | **暴走反叛分支**：掀翻洗衣篮，触发 911 报警与门口按倒怒气 CG，切入海洋大道火力狂飙 |
| **通用移动** | `WASD` / `Left Shift` / `V` | 移动 / 冲刺 / 切换第一、第三人称视角 |
| **和平日落海滨线** | `E`（靠近市民 / 精品店） | 打开底部实时 AI 对话框（`Esc` 退出）或在海滨精品店选购礼服 |
| **和平 / 暴走通用** | `F2` | 从和平日落线随时切换到暴走沙盒线 |
| **载具与路边互动** | `F` / `WASD` / `Space` | 就近上、下任意未爆车辆 / 驾驶 / 手刹漂移 |
| **路边辣妹兜风** | `H` 或 `E`（车内靠近辣妹且减速） | 鸣笛或招呼东侧霓虹路边辣妹上副驾（暴走线可回血加护甲；减速后按 `E` 下车） |
| **暴走战斗** | 鼠标左键 / 右键 / `R` | M134 加特林扫射（含转速预热与后坐力） / 瞄准 / 扑街后满血重开 |

---

## 仓库目录结构

```text
vice-rebellion-unity/
├── Assets/
│   ├── Scenes/ViceMiamiUltra.unity     # 主关卡场景（含烘焙光照、NavMesh 与双分支舞台）
│   ├── Settings/                       # URP 17.7 管线与画质配置
│   └── ViceRebellion/
│       ├── Scripts/                    # 核心玩法、通缉 AI、载具物理、HUD 与 Ollama 直连对话系统
│       ├── Editor/                     # 场景程序化装配器 ViceSceneBuilder 与 AssetPackGuard
│       ├── Shaders/                    # 海浪、湿润路面与体积光柱自定义 Shader
│       ├── Resources/                  # 运行时材质库
│       └── Textures/                   # 路面 PBR 贴图与木纹（HDR/GLB/WAV 见 assets-v1 Release）
├── Packages/                           # Unity 包清单与锁文件（URP / glTFast / AI Navigation / InputSystem）
├── ProjectSettings/                    # 脱敏后的 Unity 工程与物理标签配置
├── Tools/npc_brain_bridge.py           # 可选本地人群恐慌与 AI 桥接服务
├── scripts/
│   ├── fetch_assets.py                 # 跨平台 Release 资产拉取与 SHA-256 校验脚本
│   └── fetch_assets.ps1                # Windows PowerShell 资产拉取脚本
├── play_vice_unity.bat                 # 可选一键启动器（拉起 Ollama + AI 桥 + 独立 EXE）
├── CREDITS.md                          # 第三方 CC0 资产署名清单
└── LICENSE                             # MIT 开源协议
```

## 开源协议与致谢

- 本仓库源代码与自定义场景逻辑采用 [MIT License](LICENSE) 开源。
- 第三方基础资产、HDR 环境贴图与音效遵循各自 `CC0` / `CC0-1.0` 协议，详情见 [CREDITS.md](CREDITS.md)。
