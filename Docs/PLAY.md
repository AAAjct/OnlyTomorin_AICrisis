# 只鹅 · 智械危机

本页介绍 Unity 6000.7.0f1 / URP 项目的首关「落潮庭」。

## 开始游玩

打开 `Assets/Scenes/InkStart.unity`，进入 Play 模式，选择「单人游玩」。也可以打开 `Assets/Scenes/AshenCourt.unity`，按 Enter 开始。沿栈桥击败三名奶蛙拳卫，穿过解封的庭门，在圆台挑战「司潮者 · 沧溟」。

Windows 独立版若已构建，入口为 `Builds/AshenCourt/Tomorin_AshenCourt.exe`。编辑器菜单 `Tools > Tomorin > Build Windows player` 可以重建。

| 操作 | 键鼠 | 手柄 |
| --- | --- | --- |
| 移动 / 视角 | WASD / 鼠标 | 左 / 右摇杆 |
| 奔跑（设置中选择切换 / 长按） | 左 Shift | 左摇杆按键 |
| 四连斩 | 左键或 J，衔接时再次输入 | X / 西侧按钮 |
| 重斩 | Q | RB / R1 |
| 格挡 / 弹反 | 按住右键或 K | LB / L1 |
| 闪避翻滚 | Space | B / 东侧按钮 |
| 跳跃 / 小跃起手 | 左 Ctrl / 右 Ctrl | Y / △ |
| 锁定 / 解除 | Tab 或鼠标中键 | 按下右摇杆 |
| 饮用灵露 | R | 方向键上 |
| 开始 / 死亡后重生 | Enter | A / 南侧按钮 |
| 暂停 | Esc | Start |

## 战斗规则

- 玩家基础生命 200、耐力 630，初始携带 3 瓶灵露。「定心」增加 15 点最大耐力。移动时每秒自然回复 120 点，站定时每秒回复 165 点，持续格挡时暂停自然回复。
- 普通移动速度 5 m/s，疾跑 8 m/s。锁定时面向目标横移，疾跑每秒消耗 5 点耐力。
- 轻斩、重斩、闪避有 0.36 秒输入缓冲。四段轻斩可在 64% 进度后接下一斩或重击；轻斩 50%、重斩 58% 后可闪避取消，58% 后可格挡取消。轻击接重击依段数衍生升斩、突刺、终结斩，两段轻击接闪避可发动回风斩，闪避后段接轻击可追击。
- 格挡只覆盖前方 180°。从侧面或背后打来的攻击正常结算，部分弹道与场地攻击按各自的来向判定。
- 小怪普攻和 Boss 黄招被普通格挡时，每次消耗最大耐力的 6%，另加来袭伤害的 42%（这部分限制在 10–24 点）。小怪擦伤为来袭伤害的 40%，黄招为 15%，擦伤最低将生命扣到 1。耐力不足以支付消耗时会破防，本次攻击按受击结算。
- Boss 红招和蓝招同样能从正面挡住。普通格挡清空当前耐力，起手前 0.20 秒的完美格挡扣除最大耐力的 50%，最低扣到 0。两种情况下本次攻击都被挡下。具备弹反判定的招式仍可在完美格挡时触发反制。
- 普通格挡命中时会播放金属碰撞声，并在来袭侧显示蓝色弧光和金色火花。挡下招式并耗尽耐力时，也会播放格挡反馈。
- 翻滚有短暂无敌窗口，受伤后有 0.42 秒保护，避免重叠弹幕瞬间连续扣血。
- 灵露在喝药动作完成约 63% 时生效，受击打断前不会消耗。
- 敌人有追击、起手、攻击、收招、架势崩溃与死亡状态。Boss 基础生命 1400，联机时乘以当前人数；低于 55% 后进入「深海觉醒」并开启 `TiePen` 铁盆形态，低于 25% 进入狂潮。
- 单人死亡后选择重试。庭门开启前回到栈桥起点，开门后从圆台入口直接重试首领。重新开始整关会重置守卫。

## 动画与资产

`Assets/Scripts/Trial/Animation/TrialRig.cs` 为现有 16 根加权骨骼实现专用动作，以手臂双骨 IK 配合躯干扭转、腿部摆动和翻滚驱动；剑跟随右手。奔跑根据实际位移速度驱动步频，并增加抬腿、摆臂、身体前倾与转向侧倾；锁定横移使用移动方向驱动腿部。原始模型没有完整膝关节与手指骨骼，因此仍采用适配该模型的夸张动作。

`Assets/Anims/Trial/` 包含 19 个可检查与重新导出的 Generic 动画片段：Idle、Walk、Run、Sprint、Slash01/02/03/04、RisingSlash、ChainThrust、ChainFinisher、WindDodgeSlash、DodgePursuit、Heavy、Dodge、Guard、Drink、Hit、Death。`TomorinSword.controller` 和 `Assets/Prefabs/Trial/Tomorin_SwordRig.prefab` 可预览这些动作。运行时由同一套动作方程混合骨骼，战斗判定独立于动画事件。

`TrialBossRig.cs` 使用 DeepSeek 原模型的躯干、手臂、腿、膝盖、尾巴、耳朵及头发骨骼。`Assets/Anims/DeepSeek/` 导出 Idle、Swim、TailSweep、TidalCharge、BellySlam、BubbleBarrage、Maelstrom、Enrage、Stagger、Death 共 10 个动画，附 `DeepSeekBoss.controller` 和 `Assets/Prefabs/Trial/DeepSeek_BossRig.prefab`。编辑器菜单 `Tools > Tomorin > Update movement and DeepSeek boss assets` 可以重新导出并更新场景引用。

## 司潮者 · 沧溟

| 技能 | 表现与应对 |
| --- | --- |
| 摆尾断浪 | 蓄力扭身后扫出前方扇形水刃；金色预警，可格挡和弹反，弹反后获得追击破绽。 |
| 破潮 | 矩形红色预警后沿固定方向高速冲撞。可以侧闪，也可以正面格挡。普通格挡会清空耐力，完美格挡消耗半条最大耐力并可触发反制。 |
| 落潮 | 起跳前锁定落点，红圈落定后向外移动。落地后有反击窗口。 |
| 浮沫 | 连续三轮扇形泡泡，轮次之间偏转射角；侧移找空隙，也可格挡和闪避。 |
| 涡流三重奏 | 觉醒后连续释放三道扩散水环；按水环接近的节奏闪避。 |
| 回澜 | 前方扫尾后接后方扫尾，可弹反；避开可见水刃轨迹或进入安全扇区。 |
| 折流 | 两次分别锁定方向的冲撞，第二次有独立预警。 |
| 叠潮 | 觉醒后沿起手方向依次引爆三处水印。横移脱离，避免沿直线后退。重叠处每人只结算一次。 |
| 骤雨 | 标记全队脚下的位置。单人会追加一轮。引导落点后移出圆圈。 |

技能都有起手、命中与收招阶段，HUD 显示技能及可完美弹反提示。扫尾的扇区、水刃轨迹与命中角度一致。红色冲撞可在完美格挡窗口反制，其他红色范围招可按上面的格挡规则处理，也可以走位或闪避。Boss 战开始后入口封闭，重开解除封场。泡泡和水环使用固定容量 64 的对象池，全队点名标记按人数扩展。

`TrialWorld.cs` 加载 `FallingTide.fbx` 和 `LotusGrove.fbx`，分别用于落潮庭和莲庭系列。可编辑的 Blender 文件在 `ArtSource/`。主场地的栈桥碰撞与模型共用沿程宽度和中心线，改桥时需要同步更新二者。木板、树皮和岩石纹理来自 [Poly Haven](https://polyhaven.com/license)，采用 CC0。

## 代码分工

- `TrialGame`：明确的场景组合与试炼流程。
- `TrialPlayer` / `TrialEnemy` / `TrialFighter`：角色状态、移动、近战与资源。
- `TrialInput`：复用原 Player Input Actions 并增加剑术按键，支持设备筛选。
- `TrialCamera`：第三人称跟随、锁定与遮挡收近。
- `TrialRig`：Tomorin 骨骼动作。
- `TrialBoss` / `TrialBossRig`：DeepSeek 技能、预警、弹幕池和骨骼动作。
- `TrialWorld` / `TrialEffects`：关卡、美术、粒子、停顿与原创合成音效。
- `TrialHud`：中文 Canvas HUD、标题、暂停、死亡与通关界面。
- `Assets/Editor/Trial/`：场景生成、动画导出、Play Mode 集成验证与截图工具。

## 验证

`Tools > Tomorin > Run gameplay smoke checks (Play Mode)` 会临时接管角色并重置进度，以虚拟键盘实际驱动输入。`Verify movement and DeepSeek boss (Play Mode)` 会在原有检查之后继续验证奔跑骨骼、急停、反向、锁定横移、连招取消、Boss 五种技能、半血觉醒、暂停、弹幕清理和重生。结果写入 `Logs/Trial/Validation.txt`。

早期版本的验证记录见 [COMBAT_VALIDATION.md](COMBAT_VALIDATION.md)。

为本地编辑器操作新增 `com.unity.pipeline`；默认端口范围在此机器不可用，编辑器服务使用 18080。本地控制服务不会启用在发行构建中。保留了用户原有 Mobile_RPAsset.asset 修改。
