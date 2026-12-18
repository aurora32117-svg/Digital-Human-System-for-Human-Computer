# 基于多模态交互的数字人助演系统

**Multimodal Interactive Digital Human Assistant · V1.0**

面向数字媒体展示、教育演示及人机交互场景的实时 3D 数字人应用。系统基于 Unity 构建虚拟角色，通过语音识别、本地大语言模型、语音合成和动画控制，实现语音/文本问答、预设内容助演及角色行为反馈。

## 项目演示

演示视频待上传至可公开访问的链接后补充。

建议观看顺序：语音唤醒 → 自然语言问答 → 情绪与动作反馈 → 预设讲解 → 交互打断。

## 核心功能

| 功能 | 实现说明 |
| --- | --- |
| 语音交互 | Windows 语音关键词唤醒、麦克风录音、静音检测与百度语音识别 |
| 文本交互 | 输入文字并提交，界面显示数字人的回复 |
| 智能问答 | 通过 Ollama 的本地 Chat API 调用 DeepSeek-R1 7B 模型 |
| 预设助演 | 匹配配置好的关键词，触发预设讲解内容 |
| 语音播报 | 调用百度语音合成服务，播放生成的音频 |
| 角色反馈 | 通过结构化情绪结果、关键词和 Animator 驱动动作与表情 |
| 口型同步 | 整合 uLipSync，配合角色与音频配置呈现口型变化 |
| 交互打断 | 支持中断当前播报，并使用对话轮次标识过滤过期的部分反馈 |
| 界面反馈 | TextMeshPro 对话展示、状态提示与打字效果 |

## 系统架构

```mermaid
flowchart TD
    A[语音输入] --> B[关键词唤醒与录音]
    B --> C[百度 ASR]
    D[文字输入] --> E[NPCInteraction]
    C --> E
    E --> F{预设关键词匹配}
    F -->|命中| G[HostScriptTrigger 预设讲解]
    F -->|未命中| H[Ollama 本地 LLM]
    H --> I[结构化回复与情绪]
    G --> J[文本清洗与 TTS]
    I --> J
    J --> K[音频播放与口型同步]
    I --> L[Animator 动作与表情]
    E --> M[交互 UI 与轮次管理]
```

系统将输入采集、对话处理、预设内容、角色反馈及界面展示分为独立模块。预设讲解与模型问答采用不同的处理路径，便于在展示过程中控制内容。

## 技术栈

- **实时引擎：** Unity 2022.3.62f3、C#
- **大语言模型：** Ollama、DeepSeek-R1 7B、JSON 结构化输出
- **语音交互：** Windows Speech、百度智能云 ASR / TTS
- **角色动画：** Animator、uLipSync
- **界面与通信：** TextMeshPro、UnityWebRequest、Coroutine

## 运行环境

- Windows 11（Windows 语音唤醒功能依赖 Windows 环境）
- Unity Hub 与 Unity Editor 2022.3.62f3
- Ollama 及可运行对应本地模型的硬件
- 麦克风、音频输出设备
- 已开通相应能力的百度智能云语音服务账号（语音服务需联网）

### 1. 获取工程

```bash
git clone https://github.com/aurora32117-svg/Digital-Human-System-for-Human-Computer.git
cd Digital-Human-System-for-Human-Computer
```

工程含 Git LFS 管理的资源。如需要完整资产，请安装 Git LFS 并执行 `git lfs pull`。使用 Unity Hub 将仓库根目录添加为本地项目，等待 Package Manager 完成依赖导入。

### 2. 启动本地模型

安装 [Ollama](https://ollama.com/)，在终端执行：

```bash
ollama pull deepseek-r1:7b
ollama serve
```

若 Ollama 桌面程序已在运行，无需再次启动服务。默认接口为 `http://localhost:11434/api/chat`，模型名称可在 `DialogueManager` 组件中设置。

### 3. 配置语音服务

在本地场景中配置百度语音识别与合成组件，并使用自己账号的 API 凭据。请勿提交填写后的场景文件、配置文件或包含凭据的运行包。

**安全提示：** 公共源码及构建产物不应包含真实密钥。正式部署建议通过服务端代理或受保护的运行时配置管理凭据；不要将生产环境凭据直接嵌入客户端。

### 4. 打开并运行场景

打开 `Assets/Scenes/SampleScene.unity`，检查麦克风权限、角色动画、音频输出和主要交互组件的绑定，点击 Unity 的 Play 按钮。

## 操作流程

| 步骤 | 操作 | 预期反馈 |
| --- | --- | --- |
| 1 | 启动场景并确保 Ollama 服务可用 | 显示数字人及交互界面 |
| 2 | 对麦克风说唤醒词“依依” | 进入录音和语音识别流程 |
| 3 | 说出问题，或通过输入框提交文字 | 根据预设关键词或大模型生成回复 |
| 4 | 尝试配置好的问候、讲解等内容 | 播报回复并触发对应角色反馈 |
| 5 | 在播报时提交新的交互 | 尝试中断当前播报并处理新请求 |

实际动作、表情、唤醒词、预设内容及响应时间以当前场景配置、硬件和网络环境为准。

## 关键代码模块

| 文件 | 职责 |
| --- | --- |
| `Assets/Scripts/DialogueManager.cs` | Ollama 请求、Prompt 构造、JSON 解析和情绪结果处理 |
| `Assets/Scripts/NPCInteraction.cs` | 会话流程、语音播放、UI 更新、打断与轮次状态 |
| `Assets/Scripts/HoldToTalkButton.cs` | 麦克风采集、RMS 音量检测、静音判断与录音状态 |
| `Assets/Scripts/Voice/HostScriptTrigger.cs` | 关键词匹配和预设讲解触发 |
| `Assets/Scripts/Voice/Baidu/` | 百度语音识别、合成与认证设置 |
| `Assets/Scripts/WOV/` | 语音唤醒抽象与 Windows 实现 |
| `Assets/Scripts/SpeechTextSanitizer.cs` | 语音播报前的文本清洗 |
| `Assets/Bernice/Scripts/` | 角色动作、表情和演示播放 |
| `Assets/SapphiArt/SapphiArtchan/Scripts/` | 角色动画与情绪控制 |

## 工程实践要点

- 使用本地大模型提供自然语言回复，并约束 JSON 输出格式，便于角色动画模块解析。
- 将预设讲解与开放式问答分流，避免所有交互都依赖模型生成。
- 通过录音状态、音量检测和静音阈值减少无效录音。
- 使用对话轮次标识处理部分异步反馈，降低交互打断后的状态冲突。
- 对模型输出进行播报前清洗，改善语音交互体验。

## 项目范围与后续优化

- 当前模型可用性及响应速度受本地推理硬件影响；语音识别和合成依赖网络服务。
- 当前 Ollama 对话请求为非流式方式，可进一步优化流式响应与完整的请求取消机制。
- 后续可补充可复现的交互测试、故障恢复测试及更安全的凭据管理方案。
- 第三方模型、角色资源、字体及插件应遵循各自许可；本仓库未另行声明统一开源许可。

