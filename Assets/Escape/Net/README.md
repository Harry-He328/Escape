# 联网层接入说明

局域网双人联机。一台电脑「创建房间」当主机，另一台输入主机 IP「加入」。
所有判定（关卡切换、失败、出口确认、隐藏选择）都在主机上执行。

## 目录

| 路径 | 内容 |
|---|---|
| `Runtime/Core` | 会话（GameSession）、出口确认（ExitSync）、隐藏选择（PrivateChoices）、连接界面（NetLauncher） |
| `Runtime/Level` | 关卡里摆放的组件：LevelContext、NetDoor、ExitButton、FailZone、Interactable 基类 |
| `Runtime/Player` | 联网玩家与临时第一人称移动 |
| `Runtime/Debug` | 临时状态界面和主机调试快捷键 |
> **待搭建（在编辑器里通过 MCP 完成）**：启动场景（NetworkManager + UnityTransport + NetLauncher/NetStatusHud/NetDebugHotkeys + 菜单摄像机）、
> 玩家预制体（CharacterController + NetworkObject + NetworkTransform[Owner] + NetPlayer + FirstPersonController + PlayerInteractor + 摄像机）、
> 会话预制体（NetworkObject + GameSession，自动附带 ExitSync、PrivateChoices）、关卡顺序配置 `GameFlowConfig`、测试关卡。
> 启动场景必须是打包列表第 0 个。

## 运行与测试

- **编辑器里单人看效果**：打开 `Net_Bootstrap`，运行，点「创建房间」。要两人到齐才会开始。
- **编辑器里双人测试**：菜单 Window → Multiplayer → Multiplayer Play Mode，勾选 Player 2，运行后一个窗口「创建房间」，另一个输入 `127.0.0.1`「加入」。
- **两台电脑**：打包后把整个文件夹拷到两台电脑，连同一个路由器或热点。
- **命令行参数**（可选）：`Escape.exe -escape-host` 直接创建房间；`Escape.exe -escape-join 192.168.1.23` 直接加入。
- 操作：WASD 移动，Shift 跑，鼠标看，E 交互，Esc 释放鼠标、点击画面重新锁定。
- 主机调试键：F4 上一个事件，F5 重开当前事件 / 全部结束后从头开始，F6 下一个事件，F7 模拟失败，F8 交换角色，F9 公布隐藏选择 `test`。

## 新增一个关卡

1. 新建场景，把两名玩家的空间放在**相距很远**的位置（例如 A 在原点，B 在 x=60），保证互相看不见。
2. 场景里放一个物体，挂 **LevelContext**：
   - `Spawn Phases` 至少一组，填 A、B 的出生点（Transform，蓝色朝向即玩家朝向）。
   - 关卡中途要换角色并换位置，就再加一组。
   - 勾选 `Exit Locked At Start` 表示出口一开始锁着，等谜题解开再解锁。
3. 两个空间各放一个出口按钮（挂 **ExitButton**，需要非 Trigger 的 Collider）和一扇出口门（挂 **NetDoor**，id 为 `exit`）。
4. 把场景加入 Build Profiles 的场景列表。
5. 在 `Generated/GameFlowConfig.asset` 的 `Levels` 里加一条：场景名、主机担任 A 还是 B、本关能否说话。顺序就是游玩顺序。

## 事件推进

整个游戏在 Office 一个场景里，按事件推进，不切换场景。

- 每个事件是场景里一个挂 **GameEvent** 的物体，按顺序拖进 **LevelContext** 的 `Events` 列表。
- 事件可以指定自己的 A、B 出生点；不指定就用 LevelContext 的出生点。
- `Active During`：只在本事件进行中启用的物体；`Enable After` / `Disable After`：本事件完成后启用 / 隐藏的物体。
- 完成当前事件：`GetComponent<GameEvent>().Complete()` 或 `GameSession.Instance.RequestCompleteEvent(序号)`，任意一方都可以调用。最后一个事件完成后本关结束。
- 失败（`RequestFail`）会重新加载场景，从当前事件开始；排在前面的事件直接套用"完成后"的状态。
- 复杂事件继承 GameEvent，重写 `OnBegin` / `OnEnd` / `OnAppliedCompleted`（两台电脑都会调用，主机专属逻辑用 `IsServer` 判断）。
- 测试时可在 `GameFlowConfig` 的 `Start Event Index` 指定从第几个事件开始。
- 事件切换通知：`GameSession.EventStarted`（参数是事件序号），当前序号 `GameSession.Instance.EventIndex`。

## 四键交流面板

- 界面在 `Net_Bootstrap` 的 `HUD/CommPanelRoot`，逻辑在 HUD 上的 **CommPanel** 组件。只在关卡进行中显示。
- 按键 1 / 2 / 3 / 4 = 左 / 右 / 红 / 绿（可在 CommPanel 的 `Keys` 里改）。按下后自己的按钮缩一下，对方面板上对应按钮亮起。
- 灯还亮着时又收到同一个信号，会先短暂熄灭再亮，连按能分辨出来。
- `CommPanel.Instance.SetLocalEnabled(false)`：本机面板不可用（例如没电），既不能发也看不到对方信号。每次进入或重开关卡自动恢复可用。
- 事件：`CommPanel.LocalSent`（本机发出）、`CommPanel.PartnerReceived`（收到对方），参数是 `CommSignal`（Left / Right / Red / Green）。

## 字幕卡

- 界面在 `Net_Bootstrap` 的 `HUD/IntertitleRoot`，逻辑在 HUD 上的 **IntertitlePlayer** 组件。
- 关卡里放一个挂 **Intertitle** 的物体（建议放在对应事件下面），填 `Id`（唯一）和 `Cards`：
  - 每张卡有 `Text A`、`Text B`（B 留空表示和 A 相同）、`Duration`（0 = 按字数自动）。
  - `Trigger`：Manual（代码调用 `Play()`）/ EventBegin（事件开始时）/ EventBeginDelay（事件开始后 Delay 秒）/ ZoneEnter（玩家走进本物体上的 Trigger 碰撞体，可限定角色）。
  - `Replay On Restart`：失败重开后是否再播放。
- 由主机统一播放，两边同时开始、同时结束；同一次加载只播一次；多组会排队，不重叠。
- 播放期间冻结移动、视角、交互和面板（`FirstPersonController.FreezeCount`），不释放鼠标。
- 自动时长 = max(最短秒数, 额外秒数 + 字数 × 每字秒数)，按两人中较长的文字算；参数在 IntertitlePlayer 上调。
- 事件：`IntertitlePlayer.Started` / `Finished`（参数是 Id）。

## 任务栏

- 数据在 `Net_Bootstrap` 的 HUD 上的 **TaskBoard** 组件；显示暂时借用 NetStatusHud 的左上角框（临时外观）。
- **GameEvent** 上填 `Task A` / `Task B`：事件开始时设置两人的任务（留空 = 没有任务）。
- 事件进行中更新任务：放一个挂 **TaskUpdate** 的物体，对 A、B 分别选 Keep（不变）/ Set（改成指定文字）/ Clear（清空）。触发方式同字幕卡（事件开始、延时、走进区域、代码 `Fire()`）。同一次加载只生效一次。
- 失败重开时任务清空，再由当前事件重新设置。
- 代码：`TaskBoard.Instance.SetBoth(a, b)` / `Apply(...)`，本机当前任务 `LocalTask`，变化通知 `TaskBoard.LocalTaskChanged`。
- 提示文字只写游戏确实知道的事实，不预设、不解读玩家按了什么键。

## 触发器通用设置（LevelTrigger）

字幕卡（Intertitle）和任务更新（TaskUpdate）共用：Manual / EventBegin / EventBeginDelay / ZoneEnter。ZoneEnter 需要本物体上有 Trigger 碰撞体。

## 门后空间（PortalDoorGroup / PortalDoor）

- **PortalDoorGroup**：一层门。`Doors` 按 B 看过去从左到右排列；`Variants` 预设组合（每扇门的颜色 + 箭头、正确的门），每次加载 / 失败重开由主机轮换到下一组，门的外观和示意图一起变；没有组合时用 `Correct Index`；`Space Anchor` 门后区域的位置；`Correct Space` / `Wrong Spaces` 开对 / 开错时在门后生成的预制体（开错时随机选一个）；`Wrong Fail Delay` 开错后多久判失败。
- 一层只能开一扇门，由主机判定，两边生成同一个空间；失败重开随场景一起重置。
- **PortalDoor**：门根物体挂它（默认只有 B 能开），`Panel` 是开门时隐藏的门板，`Slab` / `Arrow` 用于切换组合时换颜色和箭头方向（箭头默认朝左），`Label` 是示意图上的描述（有组合时自动生成）。
- 门后空间预制体里放 FailZone（Trigger）来判定掉落失败。
- **DoorDiagramScreen**：A 的电脑（占位），按 E 打开 / 关闭示意图。
- **CompleteEvent**：LevelTrigger 的一种，触发时完成指定事件（如走进公司大门）。

## 常用接口

所有 `Server…` / 标注「仅主机」的方法只能在主机上调用，用 `GameSession.Instance.IsServer` 判断。

**查询**（两台电脑都可以用）

```csharp
var s = GameSession.Instance;
s.LocalRole          // 我在本关是 A 还是 B
s.CurrentLevel       // 当前关卡配置（id、名称、能否说话…）
s.IsPlaying          // 关卡是否进行中
NetPlayer.Local      // 本机玩家（Camera、CanAct 等）
```

**事件**（每台电脑各自触发，用来接演出和界面）

```csharp
GameSession.LevelStarted      // 关卡开始，两人已就位
GameSession.LevelFailed       // 关卡失败 → 奶蛙演出接这里；之后自动重开（延迟见配置 failRestartDelay）
GameSession.LevelCompleted    // 过关
GameSession.LocalRoleChanged  // A/B 交换
GameSession.DoorOpened        // 某扇门被打开
ExitSync.SyncMissed / ExitSync.ExitOpened
PrivateChoices.Revealed       // 隐藏选择被公布
```

**失败、过关、开门**

```csharp
GameSession.Instance.RequestFail("原因");        // 任意一方：两人一起重开本关
GameSession.Instance.CompleteLevel();            // 仅主机：直接过关（一般由出口确认自动触发）
GameSession.Instance.OpenDoor("door_id");        // 仅主机：两边一起开门
GameSession.Instance.SwapRoles(1);               // 仅主机：交换 A/B，并移到第 1 组出生点；传 -1 表示原地交换
ExitSync.Instance.ServerSetLocked(false);        // 仅主机：解锁出口
```

**自己写交互物**：继承 `Interactable`，重写 `Interact()`。`m_AllowedRole` 可限制只有 A 或 B 能用。

**同步关卡里的数据**（例如摄像头角度、画板笔画、输入框文字）

```csharp
GameSession.Instance.SendToPartner("cam", "30,15");      // 直接发给对方
GameSession.MessageFromPartner += (channel, payload) => { ... };

GameSession.Instance.SendToServer("answer", "3");        // 发给主机判定
GameSession.ServerMessageReceived += (channel, payload, senderId) => { ... };  // 主机上接收
GameSession.Instance.SendToRole(PlayerRole.A, "hint", "…");                    // 主机只发给 A
GameSession.Instance.Broadcast("event", "…");                                   // 主机发给两人
GameSession.MessageFromServer += (channel, payload) => { ... };
```

内容是字符串，格式自己定。适合低频数据（每秒几十次以内）。需要逐帧平滑同步的物体，可以另做带 NetworkObject 的预制体。

**隐藏选择**（变异、最后一关开关）

```csharp
PrivateChoices.Instance.Submit("mutated", 1, final: true);   // 提交自己的选择；final = 之后不可更改
PrivateChoices.Instance.TryGetMine("mutated", out var v);   // 只能查到自己的值
// 仅主机：
PrivateChoices.Instance.ServerTryGet(PlayerRole.A, "mutated", out var a);
PrivateChoices.Instance.ServerReveal("switch");              // 结算时向两人公布
```

选择跟着玩家走，不跟着 A/B 角色走。新开一局时会自动清空。

## 已知限制

- 不支持断线重连：任何一方断开（强退约 10 秒后判定），两人都回到连接界面，需要从头开始。
- 主机电脑理论上能读到对方的隐藏选择，演示场景下可接受。
- 连接界面和状态界面都是临时的文字界面，正式界面做好后替换 `NetLauncher.OnGUI` 和 `NetStatusHud`。
