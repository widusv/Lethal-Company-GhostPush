// GhostPush.dll  v0.23beta
// 版本规则：每次改动 +0.1（0.6 / 0.7 / …），到 1.0 时去掉 beta 后缀
// 注入契约：命名空间 GhostPush / 类 Loader / 方法 Init
//
// 默认 = 地面模式（真实走路）：
//   WASD 移动   Shift 加速   Ctrl 蹲走(减速)   Space 跳一下(带冷却)
//   F10 切到自由模式（飞行 + 穿墙），再按回到地面模式
//
// 热键总表：
//   F1 画面底色   F2 去雾去黑   F3 声音跟随(默认关)  F4 选怪窗口   F5 下一个
//   F6 附身/退出  F7 带人一起走(开关)  F8 一/三人称  F9 相机距离
//   F10 自由模式(飞/穿墙)  F11 网络诊断  F12 冻结写入   END 一键卸载
//
// v5.1 变更：
//   界面文字全部改为中文；IMGUI 默认字体（Arial）不含汉字，
//   所以启动时用系统雅黑/黑体/等线/宋体创建动态字体，并整份替换 GUISkin 的字体。
//
// v5.2 变更（声音）：
//   AudioListener 接管改为默认关闭。Unity 全场景只认一只 listener，把游戏那只
//   禁用再新建一只会让距离衰减失效 → 全图声音一起响。现在只有按 F3 才接管，
//   而且接管时把场景里所有 listener 都记下来、退出附身时逐一还原。
//
// v5.3 变更（光标）：
//   选怪窗口打开时记下 Cursor 原状态，关闭时还原（之前只解锁不还原，
//   关窗后鼠标一直浮着，必须 ESC 进出设置才恢复）；暂停(Esc)期间不插手；
//   窗口开着时屏蔽鼠标转视角，点按钮不会再让镜头乱转。
//
// v5.4 变更（声音）：
//   F3 接管声音时把 AudioListener.volume 记下来并压到 0.45，关闭时还原，
//   避免"全图可闻 + 满音量"直接把耳朵炸掉。默认仍然关闭，不用 F3 就完全不受影响。
//
// v5.6 变更（去雾去黑，照 LethalMenu 的 NoFog / NightVision 抄）：
//   雾：LocalVolumetricFog.enabled = false + 名为 VolumeMain / StormVolume 的 Volume 整体禁用
//      （这两条就是你那个 LethalMenu.dll 里 Cheats.NoFog 干的事，我从它的元数据里核过）
//   亮度：优先开游戏自带的 PlayerControllerB.nightVision 那盏灯（Cheats.NightVision 的做法），
//      它强度为 0 时退回自建点光，保证死了、身体不在怪身上也能看见路
//   还原：退出附身 / 再按 F2 时，雾的 enabled、active、环境光、雾密度、夜视灯参数全部写回
//
// v5.7 变更（相机）：
//   焦点改用敌人 Renderer 包围盒中心；加 OverlapSphere 内部检测 + 逐段回退，贴墙时自动切第一人称
//
// v5.8 变更：
//   1. 相机补上 HDAdditionalCameraData（HDRP 必须有，否则只是"叠"在游戏画面上，
//      自己没画到的地方会漏出玩家视角 → 就是"两个视角糊在一起"）
//   2. F1 切画面底色：天空盒 / 纯黑 / 叠加（排错用）
//   3. END 一键卸载：撤掉本插件全部效果并调 LethalMenu.Loader.Unload()，
//      之后重跑 2-inject.bat 即可再用，不用重启游戏
//
// v6.1 变更（画面全黑）：
//   不再自建相机，改为"接管游戏自己那台相机"——每帧在 onBeforeRender 里把它的
//   位置/旋转改成怪物视角。HDRP 对自建相机支持很差（要么叠两层、要么全清成黑），
//   而游戏相机一定渲染正常；退出附身时游戏自己的 LateUpdate 会立刻把姿态写回去。
//   同时补光灯改挂独立 GameObject，不再依赖相机。
//
// v6.4 变更（画面发黑 / 物体全黑）：
//   取相机顺序改为走游戏字段：StartOfRound.activeCamera → spectateCamera →
//   PlayerControllerB.gameplayCamera → Camera.main → 挂 AudioListener 的相机 →
//   depth 最高（排除 UI / 正交相机）。之前会误抓好几台相机之外的相机，
//   或者干脆自建一台——自建相机抄不到 volumeLayerMask，HDRP 拿不到天空和
//   环境光，物体就渲染成全黑剪影、背景一片灰。
//
// v6.5 变更（卡脚 / 跳不起来）：
//   1. 移动碰撞改双探针（膝盖 0.3m + 胸口 0.95m）：只有两根都被挡才算墙，
//      台阶/路沿可以直接迈过去，不再"贴地就卡住"。
//   2. 贴地吸地加条件 vy <= 0：起跳第一帧升高 0.09m 就够不着 0.12 阈值，
//      原来会被立刻按回地面 —— 这就是"跳不起来"的根因。
//   3. 贴地改为 地面 + footOffset（模型最低点到原点的距离），
//      蜘蛛这种原点在身体中心的怪不再半截陷进地板。
//
// v6.6 变更（走着走着飞天）：
//   1. footOffset 上限从 4 米收到 0.6 米：蜘蛛贴墙/贴天花板时包围盒低得离谱，
//      按 4 米算等于一落地就把身体顶到地面上方 4 米。
//   2. GroundY 只认 normal.y >= 0.55 的表面，并排除玩家自己。
//   3. 吸附前加"不许往上抬超过 1 米"的检查：射线打到船顶/管道时直接忽略，
//      不会一格一格把怪顶上天。
//
// v6.7 变更（确认是视角侧的"飞天"）：
//   相机焦点原来每帧取 Renderer.bounds.center —— 蜘蛛是蒙皮动画模型，腿一摆/一爬墙，
//   包围盒中心就上下跳，镜头跟着一起"飞"。现在焦点高度在附身时按体型算一次，
//   之后固定在 virtualPos + up*focusHeight，动画再抖也不影响镜头。
//
// v6.8 变更（视频复盘）：补光灯原来挂在相机上，离灯 0.3 米的自己手臂被打成纯白斑；
//   改成每帧摆到焦点（怪身体中心）、range 5.5、强度按档位缩放；聚光灯起点前移 0.35 米；
//   亮度档位重调为 0 / 2500 / 12000 / 40000 流明。
//
// v6.9 变更（满屏黑腿）：相机距离改为 max(F9 设定, 体型半径*3)。
//   蜘蛛这种大怪的半径 2m 以上，固定 6 米会直接站在模型内部，看到的全是它自己的腿。
//
// v7.0 变更（怪往上升 + 穿墙 + 一/三称来回跳）：
//   1. 移动碰撞回到严格判定：胸口撞=墙，只有膝盖撞且是 <=55cm 的矮台阶才允许迈上去。
//      上一版"胸口不挡就放行"会让怪直接走进墙里。
//   2. 贴地只允许抬 <=0.55m（台阶高度）：原来 1.0m 的容差会让怪一格一格爬到墙顶。
//   3. 相机距离加平滑 + 一称/三称滞回（<=1.2m 切一称，>=2.4m 回三称），
//      不再在"贴墙收近"和"放开推远"之间每帧来回跳。
//
// v7.1 变更（视频 10 秒后可见"被顶起来"）：
//   1. 附身期间把怪的 Rigidbody 全部 isKinematic=true / useGravity=false。
//      我们把 transform 写进墙里/地板里时，PhysX 会把穿透刚体沿最短方向"顶"出来，
//      那条最短方向基本就是向上 —— 这就是"被顶起来 / 直接飞起来"的真凶。
//   2. 台阶迈步增加前置条件 grounded，高度上限 0.55→0.40，
//      避免连续两帧都判定"台阶"而一格格往上垒。
//
// v7.2 变更（审查补充）：
//   1. Reacquire（目标死亡后自动换怪）之前没解冻旧目标、也没重算体型/焦点/相机距离，
//      会导致新目标带着旧的相机参数、旧目标一直保持 isKinematic。已修。
//   2. 目标丢失时每帧全场景 FindObjectsOfType → 改为 1 秒一次。
//   3. HUD 在接管游戏相机时不再显示"天空盒/纯黑"（那只对自建相机有效）。
//
// v7.3 变更（视频复盘：雪地/斜坡上卡脚）：
//   碰撞探针把"可走面"（normal.y > 0.55 的地面、缓坡、踏面）从障碍里排除了。
//   之前在雪地/斜坡上，水平射线一打地面就被判成"撞墙"，怪只能一点点蹭 —— 就是卡脚。
//   另外强制一称时相机抬到眼位并前移一个体型半径，不再埋进自己身体（视频里那块粉白大块）。
//   3. footOffset 上限 0.6 → 0.15：视频里 MouthDog 前爪离地 20~30cm 悬空就是它造成的。
//
// v7.4 变更（胡桃夹子附身后"能看见我"）：
//   根因有两条：
//   ① 我们接管的就是 PlayerControllerB.gameplayCamera，每帧把它搬到怪物身上。
//      而 EnemyAI 的视线判定 = "从怪眼睛朝玩家 gameplayCamera 的位置打一条射线"，
//      相机跟着怪走 → 玩家眼睛等于长在怪身上 → 距离≈0、必然命中，谁附身谁被发现。
//   ② 本体人还站在原地，怪物 AI 本来就会正常发现它（它只是被我们冻结了位移，AI 没停）。
//   做法：附身期间让"本体"对所有 EnemyAI 彻底不可目标化。
//     a. 用 BepInEx 的 0Harmony（反射调用，不新增编译依赖）给 EnemyAI 家族打后置钩子：
//        PlayerIsTargetable / CheckLineOfSightForPlayer / CheckLineOfSightForClosestPlayer /
//        GetClosestPlayer / CheckForPlayersInLineOfSight / CheckLineOfSightForLocalPlayer /
//        GetAllPlayersInLineOfSight(NonAlloc) / TargetClosestPlayer* / DetectAndLookAtPlayers /
//        AvoidClosestPlayer —— 只要结果指向本体，一律抹成"没看见"。
//     b. 每帧清掉所有怪物身上指向本体的 targetPlayer（已经被锁定的也会在下一帧丢掉）。
//     c. 万一机器上没有 Harmony：退化成把 lp.gameplayCamera 换成一个停在本体脚下的假相机，
//        至少不再出现"玩家眼睛长在怪身上"这种必然发现的假命中。
//     d. 附身期间本体与【所有】怪物的碰撞体互相忽略（胡桃夹子靠脚踢、狒狒靠撞）。
//   开关：` 键（反引号）切换隐身，默认开；退出附身/卸载自动还原。
//
// v7.5 变更（①相机被自己操控的怪挡住 ②非房主也能同步）：
//   ① 遮挡：第三人称相机贴在怪背后，一贴墙就被挤进模型内部，近裁剪面把整条腿切在屏幕上。
//      改法：2 键循环「关 / 贴脸隐藏（默认）/ 始终隐藏」——相机到焦点距离小于
//      max(1.6, 体半径*2.2) 时把这只怪的 Renderer 全关；同时把"贴墙自动切一称"的
//      阈值从固定 1.2 米改成按体半径算（大怪腿宽，1.2 米根本不够），退出附身全部还原。
//   ② 客机同步：房主那条路本来就是服务器权威，直接写 transform 即可；客机这条路的
//      做法是走游戏自己做联机用的接口，让房主把这只怪的移动数据当"合法移动"接收：
//        a. ChangeEnemyOwnerServerRpc(自己 clientId) —— 把这只怪的所有权要过来
//           （LC 的敌人本来就是"所有者客户端跑 AI"，所以这是设计内行为）；
//        b. UpdateEnemyPositionRpc(坐标) —— 每 50ms 把虚拟坐标交给服务器
//           （游戏自己的敌人同步就是这个 RPC，房主收到的只是普通怪物位移）。
//      先抢所有权、再发坐标；F11 网络诊断里会打印「所有者=」和「同步=」两栏，
//      所有者变成你自己的 clientId 且 发送 OK，就说明房主已经接受了你发的位置。
//
// v7.6 变更（把朝向也同步出去）：
//   用 UpdateEnemyRotationServerRpc(short)。IL 反查结论：
//     ServerRpc 体内直接 call UpdateEnemyRotationClientRpc(short) 广播，
//     ClientRpc 体内只有 `ldarg.1 / conv.r4 / stfld <目标角度>` 这一句，
//     全程没有 ÷100 也没有 ×100 —— 所以这个 short 就是【整数角度】，不是角度×100。
//   所以发送值是 round(Repeat(faceYaw,360))，并加了 1 度死区，避免 20Hz 刷包。
//   失败 5 次自动停发（和老版本位置同步一样有退避），不会刷日志。
//
// v7.7 变更（在设施外控制设施里的怪 → 地形全没）：
//   真凶是 Assembly-CSharp 的 AdjacentRoomCullingModified（不在 Unity 引擎侧，是游戏自己写的）：
//   它按 targetTransform 所在 tile 只渲染 AdjacentTileDepth 以内的房间，其余房间的
//   Renderer 全关。人在设施外时 target 是玩家本体 → 设施整片被剔 → 只剩天空和室外远景。
//   这个类自带 TargetOverride（游戏的观战相机/船上监控就是用它的），
//   附身期间把一个跟着相机走的探针塞进 TargetOverride，房间剔除就跟着相机走，房间全回来。
//   另外顺手把相机的 useOcclusionCulling 关掉（跨 cell 瞬移会让 Umbra 拿到错误 PVS），
//   退出附身原样还原。
//   顺带修了客机同步的顺序 bug：原来是"抢完所有权立刻发位置"，服务器往返没回来时
//   位置包会被当无权限丢掉，连续 5 次后直接停摆。现在改成先确认 owner 是自己再发。
//
// v7.8 变更（很容易掉进虚空）：
//   1. dt 夹紧到 0.05s：开了 ESP/透视之后帧率会抖，卡一帧 dt 能到 0.3s，一帧位移 1.5 米，
//      直接穿过地板 —— 这是"很容易掉进虚空"的主因。
//   2. 重力加终端速度 -30m/s，一帧的位移不会再失控。
//   3. GroundY 射线 8 米 → 40 米：设施的竖井/楼梯井落差动辄十几米，原来看不到地面就
//      一路自由落体。加长只是"看得更远"，吸地那头还有 0.55 米上限，不会把人瞬吸上来。
//   4. 新增虚空保护：落稳时记安全点；连续下坠 3.5 秒或掉深 80 米 → 自动拉回最后落稳的位置。
//      手动脱困按 3。
//   5. 顺带核实了 AdjacentRoomCullingModified.SetTileVisibility 只动 Renderer.enabled 和
//      Behaviour.enabled（灯），不会关 GameObject / 碰撞体 —— 所以房间剔除不会导致掉下去，
//      掉下去是位移那侧的问题。
//
// v7.9 变更（按你的要求退回"纯本地附身"）：
//   客机位置同步（抢所有权 + UpdateEnemyPositionRpc + 朝向 RPC）默认关闭，按键 4 才能打开。
//   原因：截图里 owner=6 就是你自己，说明这只怪的所有权本来就是游戏分配的，不是我们去抢；
//   而 UpdateEnemyPositionRpc 在客户端侧被 NGO 拦掉，5 次失败后彻底停手 —— 这条路在别人
//   房里走不通，还白白折腾。默认关掉 = 回到 v7.4 那套只在本地生效的附身模式，
//   HUD 也不再显示同步状态（只有按 4 打开才显示）。
//   本地能用的东西一个没少：附身、视角、去雾、亮度、隐身、自模遮挡、房剔接管、虚空保护。
//
// v7.10 变更（"又看不到模型了"，只有一把枪悬空）：
//   两个错叠在一起：
//   ① 自模隐藏用的是 Renderer.enabled —— 但 AdjacentRoomCullingModified 也在用 enabled 控房间，
//      我们缓存"原始状态"时抓到的很可能是它刚关掉的 false，于是模型永远不显示。
//      改成 Renderer.forceRenderingOff（反射取，取不到才退回 enabled）：只叠加"我不画"，
//      不覆盖 enabled，房间剔除和我们互不干扰。
//   ② hideR = max(1.6, 体半径*2.2)：怪一大，6 米内就整只隐藏 —— 走廊里当然看不到。
//      改成 Clamp(体半径*0.6, 0.8, 1.3)，只有相机真的钻进模型才隐藏；一称时必定隐藏。
//   枪还能看见是因为枪不在怪的层级里（是独立的 ShotgunItem），所以没被我们关掉。
//
// v7.11 变更（日志里的"缺方法 UpdateEnemyPositionRpc"）：
//   根因是反射查找器 M() 只查了 o.GetType() 这一层，而 NGO 生成的 RPC 全是 private；
//   GetMethods 不会把基类的 private 方法返回给子类，所以 BunkerBugAI / NutcrackerAI 这种
//   子类实例上永远"缺方法"。也就是说：之前所有"发不出去 / 服务器拒绝"，包根本没发出去过，
//   不是权限问题。现在改成和 F() 一样沿继承链逐层 DeclaredOnly 查。
//   顺带加了 RpcSendTo()：调之前先读 [Rpc]/[ServerRpc] 特性里的 SendTo，
//   不是 Server（0）就直接不发 —— 客户端发服务器广播方向的 RPC 只会被 NGO 丢掉并刷错误日志。
//
// v7.12 变更（朝向手感）：
//   原来"移动时朝移动方向、静止时朝视角"，按 A/D 侧移会让怪横着走、按 S 会转身。
//   改成一律跟鼠标视角 yaw，WASD 只负责平移（S = 倒退），lerp 从 15 提到 20 更跟手。
//
// v7.13 变更（四个问题一起修）：
//   ① 解除控制后原地不动（伪人 Masked / 孢子蜥蜴 Spore Lizard 最明显）：
//      根因是我们把怪写到了非 NavMesh 的位置（半空、墙里、台阶边），
//      agent.enabled = true 之后 isOnNavMesh = false，而大部分 AI 的 Update 第一句就是
//      "if (!agent.isOnNavMesh) return;" → 永远不动。
//      修法：Detach / 换目标时先 NavMesh.SamplePosition 吸附（12 米内找不到就退回附身前的
//      原始位置 spawnPos），再 agent.Warp 强制贴回 NavMesh，最后 ResetPath + isStopped=false。
//      这是所有用 NavMeshAgent 的怪的共性问题，不是某两只的毛病 —— 通用修复。
//   ② 第三人称被自己挡住 + 一称/三称来回跳：
//      Blocked() / InsideGeo() 现在直接跳过任何 EnemyAI 的碰撞体（只认地形建筑），
//      自己操控的那只、路过的其它怪都不会再挤镜头；一三称切换加 0.35 秒冷却防抖。
//   ③ 飞船附近卡脚：膝盖迈步上限 0.45 → 0.60；另外加"卡住自救"——
//      按着方向键但横向 0.2 秒内几乎没动，就抬 0.35 米再试（贴地会立刻吸回去，最多跨个坎）。
//   ④ 路过别的怪会把别人挡开：附身期间把被操控的怪与其它所有怪的碰撞体两两 IgnoreCollision，
//      每秒补一次（新刷出来的怪也能覆盖），退出附身全部还原。这不是必须的限制，可以关。
//
// v7.14 变更（胡桃夹子"一回头就变第一人称"）：
//   真因是自动切一称的阈值按体型算：fpIn = bodyRadius*1.8（胡桃夹子能到 2.7~4 米），
//   而设施走廊只有 2~3 米宽。一转头，相机后方就是墙 → allow 被压到 1~2 米 →
//   直接判定"相机被挤进身子" → 跳一称。体型越大越容易触发，所以只有胡桃夹子这类最明显。
//   改成固定 fpIn=0.6 / fpOut=1.4：走廊里永远是三称，只有真挤到贴脸才切。
//   同时 wantDist 的体型补偿从 bodyRadius*3 降到 *1.8，别把相机硬推到 8~9 米去撞墙。
//   贴脸隐藏的半径同步收到 0.7~1.1 米，避免正常距离就看不见自己操控的怪。
//
// v7.15 变更（附身时去掉"面罩"，对应 LethalMenu 里的「无头盔」）：
//   菜单里那个「无头盔」的真实键名是 VisualsTab.NoVisor —— 游戏字段 localVisor
//   （HUDManager 上贴在镜头前的那层护目镜模型）。它挂在 HUD 上、不跟相机走，
//   所以附身后照样糊在屏幕四周，第一人称尤其挡视线。
//   现在附身时自动 SetActive(false)，退出还原；找不到就依次退到
//   HUDManager 子树里名字带 visor 的物体、本地玩家子树里名字带 visor 的物体。
//
// v7.16 变更（改为直接调 LethalMenu 自己的功能）：
//   LethalMenu.dll 里「无头盔」= LethalMenu.Hack.NoVisor，开关由
//   LethalMenu.HackExtensions.SetToggle(Hack, bool) / IsEnabled(Hack) 这对静态扩展方法管
//   （菜单项点一下就是调它）。附身时反射调 SetToggle(NoVisor, true)，退出时——
//   只有"本来就是关的"才关回去，尊重用户自己在菜单里的设置。
//   调不到（没装 LethalMenu / 换版本改名）才退回上一版"直接隐藏 localVisor"的兜底。
//   FindTypeByName 也扩成跨程序集按简单名找，并加了结果缓存。
//
// v7.17 变更（第一人称乱跳 / 胡桃夹子无限子弹 / 怪挡镜头 / 移速）：
//   ① 彻底删掉"自动切一称"。之前相机被墙挤到 0.6 米就跳一称，而贴墙转身必然挤到
//      0.45 米（allow 的下限），所以胡桃夹子一回头就中招。现在恒为三称，只认 F8。
//   ② 附身时把 EnemyAI 组件本身 enabled = false（原来只禁了 NavMeshAgent）。
//      AI 还在跑 → 它照样"睁眼巡视、回头、开枪"，胡桃夹子的无限子弹就是它自己开的火。
//      退出时 RestoreEnemyNav 会重新 enabled + Warp 回 NavMesh。
//   ③ 相机 2.4 米内的其它怪不再绘制（forceRenderingOff）。相机的碰撞已经不算怪，
//      所以贴脸的怪会糊镜头 —— 这一手补掉，只影响视觉，不影响物理。
//   ④ 移速：dt 夹紧从 0.05 放宽到 0.08（低帧率时不再被吃掉速度），
//      并新增 6 键五档移速（4 / 5.5 / 7 / 9 / 12 m/s，默认 7），HUD 会显示当前值。
//   ⑤ **隐身默认关闭**。隐身那套 Harmony 钩子会让所有怪"看不见你但状态机还在跑"，
//      很可能就是胡桃夹子连射不装弹的根源（它对目标的判断被我们改了）。
//      默认关 = 行为回到原版；要隐身在附身时按反引号键。
//
// v7.18 变更（回退 v7.17 的"停 AI"，并给空气墙一个开关）：
//   ① **撤销 v7.17 的 target.enabled = false**。停掉 EnemyAI 组件后它不再更新
//      creatureAnimator 的速度参数，模型就定在 idle 姿势被我们拖着走 —— 也就是"平移"；
//      同时攻击逻辑也一起停了，所以"控制的怪不能攻击"。这两条都是那一次改动的副作用，
//      现在改回"只禁 NavMeshAgent + 每帧清 targetPlayer"，动画和攻击都恢复原样。
//   ② 空气墙：SlideAlong 的贴墙余量 0.45 → 0.30（贴着墙走不再被顶住），
//      另外加 7 键"穿墙移动"——开启后 ApplyCollision 直接放行，贴地/重力照旧，
//      用来判断到底是真墙还是空气墙（穿过去没掉虚空 = 空气墙）。
//
// v7.19 变更（客机"发送 OK"是假象）：
//   用 Unity.Netcode.Runtime.dll 的元数据核实：RpcAttribute 只有
//   Delivery / RequireOwnership / DeferLocal / AllowTargetOverride 四个字段，
//   SendTo 是构造函数参数，而 UpdateEnemyPositionRpc 的构造参数 = 5 = SendTo.NotMe。
//   NGO 对"非服务器调用 NotMe/Client 类 RPC"是【静默丢弃、不抛异常】，
//   所以 HUD 打的 "发送 OK ×N" 一直是真的发出去了、但被丢掉了。
//   现在直接停用位置同步，只保留朝向（UpdateEnemyRotationServerRpc 是
//   [ServerRpc(RequireOwnership=false)]，客户端调用服务器会真的执行并广播）。
//   HUD 同步栏会明确写「仅朝向同步（位置：游戏不允许客户端发）」。
//
// v7.20（实测推翻 v7.19 的结论）：
//   客机下操控胡桃夹子把队友踹死了 —— 说明位置**是同步的**。
//   真相：LC 的敌人是"所有者客户端权威"，只要 NetworkObject.OwnerClientId == 你，
//   你本地写的 transform 就会被 NetworkTransform 自动广播，根本不需要那个位置 RPC。
//   v7.19 停用位置 RPC 是对的（它确实被 NGO 静默丢弃），但"位置不能同步"的结论是错的。
//   现在 HUD 写「位置靠所有权同步 owner=X(我=Y)」；owner 不是你时用
//   ChangeEnemyOwnerServerRpc 抢（ServerRpc(RequireOwnership=false)，客户端能发）。
//   要让人在别人房里也能踹人，4 键打开即可，前提是 owner 是你。
//
// v7.21（"第一天不行、第二天行"到底是不是概率）：
//   不是概率，是"这只怪的所有权归谁"。LC 的敌人会被服务器分配给某个客户端，
//   owner == 你 → 你写的 transform 广播出去（能踹人）；owner 是别人 → 只在本机生效。
//   所以同一天里，有的怪你能带出去、有的不能，取决于它分给了谁。
//   本版把状态显性化：HUD 的同步栏写「所有权 ✅/❌ owner=X(我=Y)」，
//   并按 8 键立刻抢这只怪的所有权，0.8 秒后状态行直接回报"成功 / 没生效"。
//
// v7.23（低暴露模式 + 隐蔽机制，默认开）：
//   房主端的反作弊只能看服务器收到的数据，所以把"服务器能看出异常"的几项默认掐掉：
//   ① 本体跟随默认关（F7）。玩家位置是客户端权威，本体瞬移是房主端最容易抓的特征。
//   ② 低暴露下禁用 Shift 加速、移速锁 7、禁止 7 键穿墙（穿墙在服务器视角就是 teleport）。
//   ③ 低暴露下不主动抢所有权（ChangeEnemyOwnerServerRpc 的调用方异常会被记录）。
//   ④ 低暴露下非 owner 不发 UpdateEnemyRotationServerRpc
//      （服务器会记录"调用者 ≠ 该怪所有者"）。
//   ⑤ 隐身仍然默认关 —— 它改的是本地目标判定，开着会让所有怪的行为看起来不对，
//      而且会让胡桃夹子出现"只开火不装弹"。
//   9 键切换。打开时 HUD 会显示「低暴露」。剩下的功能服务器视角和正常玩家没区别。
//
// v7.24（实测放宽）：
//   实测附身怪飞行、穿墙、超速，房主端反作弊都不管 —— 说明它只盯"玩家自身"的异常
//   （本体瞬移、无敌、伤害来源），不分析"怪物行为"。
//   所以低暴露只保留两条真正有用的：① 本体不跟随 ② 不主动抢所有权 + 非 owner 不发朝向 RPC。
//   移速档位、7 键穿墙、Shift 加速、F10 自由飞行全部放开，不再强制。
//
// v7.25：低暴露模式改为**默认关**（按 9 手动开）。默认状态下不抢所有权也会自动尝试，
//   本体跟随仍然是关的（F7 手动开）。
//
// v7.26：
//   ① 默认亮度 中 → 低（流明表也整体下压：0 / 1800 / 9000 / 32000），"中"确实过曝发白。
//   ② 抢所有权失败时状态行直接给下一步：「服务器不放权，按 F5 换一只再试」；
//      HUD 里 ❌ 后面也补了「按8抢」提示。
//      实操：开 4 之后每 2.5 秒会自动重试抢，抢不到就 F5 换怪 —— LC 的敌人所有权是
//      服务器轮转分配的，多换几只总能碰到一只本来就归你的。
//
// v7.27（胡桃夹子附身后"左右抖、锁不住人、抽冷子开枪"）：
//   根因是两套东西在抢 transform.rotation：
//     AI 每 0.2~0.5 秒通过 TargetClosestPlayer 重新锁定你 → TurnTowardsTarget 瞬间写朝向；
//     我们每帧按鼠标 yaw 写朝向。两个都写 → 画面左右抖，AI 自己的转向也永远"到不了"目标。
//   两手处理：
//     ① Harmony 前置钩子掐掉 EnemyAI.TargetClosestPlayer 和
//        CheckLineOfSightForClosestPlayer —— 只对附身中的那一条怪生效（gpSuppressTarget），
//        它再也找不到目标，就不会自主转向和开火；其它怪不受影响。
//     ② 在 BeforeRender（画面生成前）再写一次 rotation，把 AI 可能写过的那一帧盖掉。
//   如果 ① 没挂上（patchOk 不变 / 没装 Harmony），② 至少能保证画面不抖。
//
// v7.28（伪人：别人看不到它走，但解除控制瞬间在别人屏幕上瞬移并感染队友）：
//   根因是"所有权 + 解除时的位置提交"两件事错位：
//     ① owner 不是你 → 你控制期间写的 transform 只在本机生效，别人屏幕上它一直站在原处；
//     ② 解除时我们无条件把 virtualPos（你走到的位置）写回去 —— 服务器下一次同步
//        就把整只怪瞬移过去，正好落在队友脚下，伪人当场感染。
//   修法：解除前先算 authoritative = 房主 || owner==我。
//     有权限 → 提交 virtualPos（正常）；
//     没权限 → 回退 spawnPos（附身前的位置），服务器那边从头到尾没变，不会瞬移。
//   另外附身后第一次发现"owner 不是你"时，状态行会明确警告一次。
//
// v7.29（"归我所有权的怪，队友也看不到位置"到底为什么）：
//   把 UpdateEnemyPositionRpc 的 IL 逐条读了一遍，结论很硬：
//     ldarg.0 → get_NetworkManager → get_IsListening → brfalse
//     __beginSendRpc → brtrue  ← 客户端调用时 NGO 在这里返回 true（"已处理"），直接跳过发包
//     WriteValueSafe / __endSendRpc（只有服务器才会走到）
//     然后本地执行：serverPosition = 传入值 → OnSyncPositionFromServer()（空方法）
//   也就是说：客户端调这个 RPC = 只改本地 serverPosition，一个字节都不会发出去。
//   位置唯一的上行通道是 Owner 自己的 NetworkTransform（如果有）。
//   所以本版先不动同步逻辑，改为"自动取证"：
//     附身后每 4 秒打一条 "网络诊断#N"，输出 NetworkObject 在哪个物体（自己身上还是在父级）、
//     NetworkTransform 有没有 / IsOwner 是什么、serverPosition 与本机坐标差多少、
//     EnemyAI 是否处于"客户端算 AI"（该状态下它的 Update 被游戏自己关掉）。
//   这三条日志能直接判定：是属于"没有 NetworkTransform 所以根本没法同步"，
//   还是"NetworkTransform 在父物体上、我们写错了 transform"。
//   FindNetworkObject 也补了沿父链查找（最多 6 层）。
//
// v7.30（自检结果，本轮只做性能与正确性修补，不动玩法）：
//   ① 房主模式每帧都调 SyncPositionToClients + UpdateEnemyPositionRpc —— 60Hz 位置包。
//      现在 10Hz 只调 SyncPositionToClients（它内部会按距离决定要不要发那个 RPC），
//      少一次反射 Invoke，也少一半无谓广播。
//   ② CameraClearTick 每 0.1 秒把所有怪的 Renderer 全写一遍（包括根本不该动的）。
//      加了 nearState 缓存，只在"进入/离开 2.4 米"那一刻写一次。
//   ③ F5 换目标时没有恢复"被相机隐藏的怪"，旧怪可能残留在不可见状态。已补 RestoreNearHidden。
//   ④ 清掉一批死代码：RpcSendTo / posSendTo / rpcOk / rpcFail / lastRpcErr / ownerCheckResult。
//      其中 RpcSendTo 是 v7.11 想读 [Rpc] 特性 SendTo 的，但那个值只在构造参数里、运行时读不到。
//   ⑤ （v0.15 已彻底删除没用的 EnableNativeNightVision / RestoreNativeNightVision —— 夜视一直由 viewLight 承担）
//
// v7.31（服务端接口面板，0 键）：
//   把 Assembly-CSharp 里所有带 [ServerRpc] 的方法扫了一遍：共 252 个 RequireOwnership = false，
//   也就是"任何客户端调用都属于设计允许"。这不是绕过，是游戏本来就开放的入口。
//   面板挑了 9 个参数最简单的做成按钮，参数全部取场景里的真实对象（不伪造 ID）：
//     全杀怪 / 飞船灯 / 飞船门 / 警报 / 炮塔狂暴 / 引地雷 / 尖刺 / 电梯 / 提前起飞
//   为什么反作弊难管：它只能看到"谁调了哪个 RPC、参数是什么"，
//   而这些调用在你这边完全合法（本来就不要求所有权）；除非它做上下文校验
//   （比如"你离地雷 50 米却引爆它"），否则没有异常特征。
//
// v7.32（砍掉杂项，只优化"控制怪物"本身）：
//   ① 删掉 v7.31 的服务端接口面板（0 键）—— 用户明确说有多余的挂就够，不重复造。
//   ② 动画驱动：附身时读一次 Animator 参数表，把名字里带 speed/vel/move/walk 的 float
//      全部每帧喂成当前水平速度 —— 禁了 agent 之后模型不再"滑行"。
//   ③ 左键攻击：开 0.8 秒窗口，期间 Pre_SuppressTarget 放行，让这只怪用它**自己的 AI**
//      去锁定最近的玩家并出手（不写死任何一只怪的攻击方法）；窗口内朝向让给 AI，
//      窗口一过立刻清 targetPlayer，免得它继续追打、继续和我们抢 rotation。
//   ④ 移动探针高度按体型缩放：probe = clamp(focusHeight/1.8, 0.55, 2.0)。
//      原来固定 0.35/0.95 米，胡桃夹子 3 米高等于只探到小腿，撞墙判定自然失真。
//   注：Animator 在 UnityEngine.AnimationModule.dll，1-build.bat 已补这条引用。
//
// v7.33（中键锁定目标 —— "只控移动，攻击交给 AI"）：
//   从相机正前方 80 米打一条 RaycastAll，跳过自己这只怪和本体，取最近的 PlayerControllerB。
//   命中就把他钉成 targetPlayer，并且每帧续期 gpAttackUntil（= 不压制 AI 的寻敌/视线）。
//   于是：移动、视角由你；"打不打、怎么打、什么时候打"全由这只怪自己的 AI 决定。
//   再按中键取消；目标死亡自动取消；换怪/解除附身自动清空。
//   观感上就是"今天这只怪盯上你了"，没有凭空伤害、没有不自然的出手。
//
// v7.34：中键允许锁定**自己的本体**（原来被排除掉）。
//   优先锁准星里的其他玩家；一个都没瞄到时兜底锁本体，方便单人自建房验证攻击链路。
//   状态行会明确区分"锁定目标 XXX"和"未瞄到别人，已锁定本体（单人自测用）"。
//
// v7.35（锁定距离 + 取消语义）：
//   ① 只有 30 米内的玩家能被锁（射线打 60 米，超出的直接忽略）—— 不会手一抖锁到远处的人。
//   ② 已经锁着时，按中键**一律取消**，不管准星对着人还是空地 —— 想解仇就随手按一下。
//   ③ 去掉 v7.34 的"没瞄到就兜底锁本体"：现在对着空地按中键不会莫名其妙锁上自己；
//      要自测就把镜头对准本体再按（本体在 30 米内就能锁）。
//
// v7.36（"必须贴脸/变一称才开火"）：
//   逐帧看下来真因不是相机，是**朝向**：我们每帧把 transform.rotation 按鼠标 yaw 覆盖，
//   胡桃夹子要开火必须自己转到面向目标，被覆盖之后就永远瞄不准 → 不开火。
//   只有按左键（gpAttackUntil 放行）或锁定期间它才拿到朝向控制权，那两件事往往和
//   "镜头贴到它身上"同时发生，所以看起来像"贴脸才开火"。
//   两手：
//     ① 自动交战：附近 8 米内有活着的玩家（不含本体）→ 自动放行 0.6 秒，
//        它自己转身、举枪、开火；人走开就恢复"朝向跟鼠标"。
//     ② 自身模型隐藏距离 0.7~1.1 → 1.2~2.0 米，贴脸时不再被帽子糊满屏幕。
//
// v7.37（"转个视角就被挤成疑似第一人称"）：
//   ① 相机把"怪"当障碍这件事，原来只靠 IsEnemyBody(GetComponentInParent<EnemyAI>) 判断。
//      只要某只怪的某个身体碰撞体没挂在 EnemyAI 层级下，就会被当成墙 → 相机被推近 → 贴脸缩小。
//      现在每秒把"所有怪的所有碰撞体"收进 enemyCols 集合，Blocked/InsideGeo 直接查表，
//      不再依赖 prefab 层级；IsEnemyBody 只作为表还没建好时的兜底。
//   ② 相机最小距离 0.45 → 1.2 米。原来贴墙能压到 0.45，正好钻进模型里，看起来就是
//      "被什么东西挡住、缩成第一人称"。抬到 1.2 后宁可贴墙也不会钻进身体；配合
//      1.2~2.0 米的自身隐藏，画面里不会再出现"帽子占半屏"。
//
// v7.39（离本体 50 米，怪还能锁定开火）：
//   根因在 AI 的视线判定：CheckLineOfSightForPlayer 的终点是 player.gameplayCamera 的位置。
//   我们把相机搬到怪身上之后，这个终点也跟着到了怪身上 —— 从怪的眼睛到"目标"距离 0，
//   于是它永远"看得见"，五十米外照样锁定开火，看起来就是"背后有个摄像头盯着他"。
//   修法：附身期间调用 SwapEyeForPhantom(true)，把 player.gameplayCamera 换成一个
//   钉在本体脚下、enabled=false 的假相机。AI 于是按本体真实位置算视线，超出感知范围就不会锁。
//   （解除附身时 StealthOff → SwapEyeForPhantom(false) 会原样换回来。）
//   另外锁定加 20 米硬上限：超过自动取消，不会挂着一个天边的目标开火。
//
// v7.40（"正面看他就不停开火 + 无限子弹"）：
//   ① 截图里第三人称在他背后，看到的却是**正脸**（胸前红制服、交叉皮带都在正面）。
//      说明这只怪的模型正面朝 -Z，而 Unity 的 forward 是 +Z —— 我们的朝向整体差了 180°。
//      加了 0 键"朝向校正"：切到 180 后模型正面才和 transform.forward 对齐，
//      按 W 是"往前走"而不是倒着走，AI 也不会把镜头当成"正前方的目标"。
//   ② 无限子弹的根因是 FreezeAgent 把 NavMeshAgent 整个 enabled = false。
//      agent 一关，AI 的协程/状态机会卡在"正在开火"里退不出来 ——
//      于是它一直 FireGun、永远走不到装弹那一步。
//      改成：agent 保持启用，但 isStopped = true、updatePosition = false、updateRotation = false。
//      它照样算路径、照样走状态机，只是不接管 transform/旋转 —— 位置和朝向仍然由我们写。
//
// v7.41（无限连射还是没修好，改成从外面按节奏催它装弹）：
//   监控 NutcrackerEnemyAI.gun.shellsLoaded 与 reloadingGun：
//     · 开过 2 发，或弹仓 <= 0，或距上次强制装弹满 5 秒 → 直接调 target.ReloadGun()
//     · 调用后 2.4 秒内不再重复
//   它会真的播装弹动作、进 reloadingGun 状态，射速被压回正常节奏。
//   日志会打「强制装弹 shells=N → 已调用」或具体失败原因，用来确认这条链通不通。
//
// v7.42（枪还是会挡视野 → 索性不画枪）：
//   胡桃夹子举枪时枪管很长，第三人称下从背后看会横穿整个画面。之前靠"相机贴到部件才隐藏"
//   只能治标（遮挡物是枪管中段，相机根本没贴到它的包围盒）。
//   现在附身期间把这只怪的枪整体关掉：
//     · 优先取 target.gunObjectRef（GameObject），其次 target.gun（ShotgunItem 组件），
//       最后按名字扫 gun/shotgun/weapon；
//     · 这些 Renderer 单独存一张表，SelfModelTick 里无条件不画，与"自模"档位无关；
//     · 枪是 GrabGun 之后才生成的，所以表为空时每秒重扫一次；
//     · 解除附身时 RestoreSelfRenderers 一并还原。
//   代价：看不到枪口火光（粒子和枪同一层级）；攻击判定、音效、装弹动作都不受影响。
//
// v7.43（按用户要求删键）：
//   ① 删掉 0 键"朝向校正"，yawOffset 固定 0（那套偏移代码保留，以后要加回来只接一行按键）。
//   ② 删掉 2 键"自身模型"三档。hideMode 固定成 1（贴脸隐藏）—— 不是完全关掉：
//      相机被压到 1.2 米时模型仍会糊满屏，这一层保留，只是不再让用户手动切。
//      HUD 里的"自模XX"也一并去掉。
//
// v7.44（v7.42 理解错了：不是"把枪删掉"，是"枪别挡住镜头"）：
//   改成按视线判定：每 0.03 秒从相机到焦点连一条线段，用 Bounds.IntersectRay
//   和每个枪部件的包围盒求交 —— 命中且交点在焦点之前 = 这一帧枪挡视线 → 不画枪。
//   其它角度枪正常显示，所以你能看到它举枪的姿态，只是枪管横扫镜头时才会消失。
//   身体部分仍然走"贴到 1.2~2 米才隐藏"的老逻辑，两者互不干扰。
//
// v7.45（四个体验问题）：
//   ① 枪的遮挡判定从 AABB 求交改成 **8 角点采样** —— AABB 盒子比枪身大，枪斜着举时
//      会"还没真挡到就消失"；角点法判的是"有没有角落进视野锥且在焦点之前"，准得多。
//   ② 跳跃去掉 0.35 秒冷却：按住空格，落地就继续跳。
//   ③ 本体跟随关闭时，本体彻底冻结 —— 位置钉锚点、朝向钉 bodyAnchorRot、isCrouching 强制 false，
//      WASD / 蹲 / 跳 / 转视角都不可能再让它动或转身。
//   ④ F4 选怪面板打开期间玩家视角冻结（disableLookInput = true）；关闭且未附身时
//      调 SetPlayerInput(true) 把控制权还给游戏。
//
// v7.46（编译通过后的自检修补）：
//   ① bodyAnchorRot 之前只在"开跟随"分支赋值，若从未开过 F7 就进冻结分支，
//      会拿 Quaternion.identity 把本体掰向世界 +Z。补 hasAnchorRot 标志，并在
//      SetBodyAnchor 里一并记录朝向。
//   ② FreezeAgent 里 agent 从 disabled 变 enabled 的瞬间会尝试对齐 NavMesh，
//      怪可能跳一下。现在 enable 后立刻用当前站位 Warp 一次抵消。
//
// v7.48（假眼把另一个 mod 的 ESP 投影搞歪了）：
//   SwapEyeForPhantom 会把 player.gameplayCamera 换成本体脚下的假相机，
//   而 ESP 用 gameplayCamera.WorldToScreenPoint 算标签位置 —— 全部按"本体视角"投影，
//   于是标签飘到画面另一边。现在彻底不用假眼了，改成：
//     EnemyAI.CheckLineOfSightForPlayer 加后置钩子 Post_VisionRange，
//     只对附身中的那只怪生效：看见的目标如果**按本体真实坐标**算距离 > 18 米 → 置 null。
//   gameplayCamera 保持原样，ESP / 准星 / 其它依赖它的 mod 都不受影响。
//   附带：过肩视角（相机偏右肩 0.6 米、抬高 0.15 米），从根上避开举枪的那一侧。
//
// v7.49（视线钩子没拦住：它还是会回头打远处的本体、还是不换弹）：
//   说明胡桃夹子的"看见"不走 CheckLineOfSightForPlayer，钩子挂不上它的真正路径。
//   改成直接拦开火本身 —— NutcrackerEnemyAI.FireGun 加前置钩子 Pre_FireGate：
//     · 要打的目标离它 > 18 米 → 这一枪直接不放（不管它从哪拿到目标的）
//     · 近处的目标照打，但射速压成"两发一停"：两发之后 2.2 秒内不再放行，
//       这 2.2 秒里顺手调一次 ReloadGun，让它播装弹动作
//   另外每帧检查 targetPlayer：超过 18 米就清掉（近处保留，正常交战）。
//   这条路不依赖它自己的状态机，装不装弹都拦得住。
//
// v7.50（逐帧看完视频：它一直"脸朝镜头、举枪瞄你"）：
//   真因不是模型反，是**自动交战**。附近 8 米内有玩家时我们就把朝向让给 AI，
//   而这只怪于是长期扭头对着本体/队友 —— 第三人称看到的就是"脸朝镜头"，
//   并且它会真的朝那个方向开火。也就是说"打背后的真眼"是我们自己让出去的朝向。
//   处理：
//     ① 删掉自动交战。朝向恒由鼠标 yaw 决定，要它打人用左键 / 中键锁定。
//     ② 顺手给胡桃夹子加 180° 朝向基准（它的模型正面朝 -Z，日志会打
//        「朝向基准 180°（NutcrackerEnemyAI）」），让"脸"和 transform.forward 对齐。
//
// v7.51（"开枪看视线、踹人看真身"）：
//   这两件事在游戏里本来就是两套判定：
//     · 开枪 FireGun：需要视线 + 瞄准，所以被 Post_VisionRange / Pre_FireGate 管住；
//     · 踹人 LegKickPlayer(int playerId)：纯粹按玩家碰撞体的**真实距离**判定，
//       跟视线无关 —— 本体站在脚边就会被踢，哪怕我们根本没在锁本体。
//   所以给 LegKickPlayer 加前置钩子 Pre_KickGate：
//     只对附身中的那只怪生效；playerId 解析出来如果是本体，直接不放行。
//     例外：你中键锁着本体做自测时（lockTarget == 本体）放行，方便验证踹人逻辑。
//
// v7.52（F4 关掉面板后视角彻底锁死 —— 这是我上一版的锅）：
//   上一版在"面板打开"时直接 Set(disableLookInput, true)，关掉时却调 SetPlayerInput(true)，
//   而那个方法的还原分支是 `else if (playerInputSaved)` —— 从没走过"禁用"路径时
//   playerInputSaved 是 false，于是它什么都不做，锁就一直挂着。
//   修法：加一个 pickerLookLocked 标志，加锁/解锁成对出现：
//     · 面板打开且未附身 → 置 true 并禁用 look
//     · 面板关闭或被附身接管 → 置 false，并直接把 disableLookInput 还原成
//       （playerInputSaved ? savedDisableLook : false）
//   F4 处理里那次 SetPlayerInput(true) 也换成了 RestorePickerLook()，不再依赖内部状态机。
//
// v7.53（"倒着走 + 还是无限子弹"）：
//   ① 倒着走是我 v7.50 加错 180° 造成的。这只怪模型正面本来就朝 +Z，
//      之前看到的"正脸"是 AI 自动转向（v7.50 已撤），我把因果搞反了。yawOffset 恒 0。
//   ② 无限子弹改成硬抑制：每 0.1 秒把 NutcrackerEnemyAI.timeSinceFiringGun 按回 0。
//      它的开火条件是"距上次开火超过间隔"，归零后冷却永远到不了点，
//      这一步不依赖任何 patch 是否挂上。
//      同时 FireGun / FireGunServerRpc 两个入口都挂 Pre_FireGate，用 30ms 时间窗去重，
//      避免同一次射击被计两次。
//
// v7.54（去掉"隐藏枪"这套，改成纯相机避开）：
//   用户提醒得对：胡桃夹子的上半身是**独立骨骼**，能 360° 拧，不归 transform.rotation 管。
//   所以任何"用整体朝向来修正它"的思路都是错的，yawOffset 恒 0，不再碰。
//   枪也不再隐藏：gunRenderers / CacheGunRenderers / GunBlocksView 全部删除。
//   改成把相机抬到它肩膀上方俯视：
//     右肩偏移 0.6 → 0.75 米，抬高 0.15 → 0.4 米，最小距离 1.2 → 1.6 米。
//   枪举在胸前（约 1.9 米），焦点在 2.0 米，相机在 2.4 米高处从后上方看 ——
//   枪的投影落到画面下缘，而不是横穿中间。模型始终可见，没有"消失"这种处理。
//
// v7.55（"为什么不能无视枪的遮挡"）：
//   渲染上没有"无视遮挡"这个开关。物体位于相机与世界之间，就一定会被画进画面 ——
//   这是光栅化的定义，不是引擎的参数。想让结果变，只有三条路：
//     ① 不画它（隐藏）           —— 你否掉了
//     ② 让它半透明（能看穿）     —— 本版采用
//     ③ 把相机移开              —— v7.47/7.54 的过肩俯视，一直在做
//   所以现在走 ②：附身时把枪的材质实例化，改成 HDRP 的 Transparent 表面、
//   Alpha 0.35、关 ZWrite、渲染队列 3000。形状还在、颜色还在，但你能隔着它看。
//   解除附身时按保存的 sharedMaterial 原样还原。
//   如果材质不是 HDRP/Lit（参数名对不上），这些 SetFloat 会静默失效 —— 不崩，但也不透明；
//   那种情况日志里仍是"枪已半透明化 N 个部件"，需要换 MaterialPropertyBlock 方案。
//
// v7.56（枪直接消失 / 连射没修好 / 本体彻底发现不到）：
//   ① 总根因找到了：InstallStealthPatches() 只在"开隐身"时才被调用！
//      不开隐身 → Pre_FireGate / Pre_KickGate / Post_VisionRange / Pre_SuppressTarget
//      一个都没挂上。所谓"闸门"从来没生效过。现在改成附身即安装，
//      并且失败后允许下次附身重试（原来的 harmonyTried 一次性上锁太死）。
//   ② 半透明那套撤掉：HDRP 材质换透明后整把枪不渲染了，比挡视野更糟。
//   ③ 连射加了不依赖 patch 的兜底：每 1.3 秒只放 1 发进弹仓，其余时间 shellsLoaded = 0。
//   ④ 视线/开火阈值 18 → 25 米，避免"完全发现不到本体"。
//
// v7.57：删掉 F4 面板的视角冻结（pickerLookLocked / RestorePickerLook 全部移除）。
//   加锁容易解不掉，代价远大于收益。现在按 F4 只解锁鼠标，视角照常由鼠标控制。
//
// v7.58（"不管控没控制，装上就所有怪无限子弹" + "控制后还是不攻击"）：
//   按用户建议，把"改 AI 行为"的东西全部撤掉：
//     · 不再 patch TargetClosestPlayer / CheckLineOfSightForClosestPlayer（寻敌完全放开）
//     · 不再 patch CheckLineOfSightForPlayer（25 米视线限制去掉）
//     · 不再 patch FireGun / FireGunServerRpc（开火闸门去掉）
//     · 不再写 timeSinceFiringGun / shellsLoaded（弹药干预去掉，GunGuardTick 停用）
//   原因：这些补丁是**方法级**的，一旦挂上对所有实例都生效，任何一处逻辑写错
//   都会变成"全局所有怪都异常"。之前几版把无限子弹归咎于怪自己的状态机，
//   实际最可能就是这些写入/拦截在全局层面把弹药逻辑搅坏了。
//   中键锁定现在只做一件事：把 targetPlayer 设成那个人（给仇恨），不再压制 AI。
//   朝向恒由鼠标写，AI 用上半身骨骼自己瞄准，互不干扰。
//   只保留 Pre_KickGate（本体不被附身怪踢），它只拦这一种情况。
//
// v7.59：Pre_KickGate 也删了。用户担心"万一判断错把队友也算成本体，就谁都踹不了"，
//   而本体挨不挨踹他本来就不在乎 —— 那就一个都别拦。
//   现在这个 DLL 里**没有任何会改 AI 行为的前置钩子**（PatchPrefix 调用数 = 0），
//   只剩隐身那套后置钩子，它们内部第一句就是 if (!stealthOn) return;
//   所以"控制之后谁都踹不了"这种情况在结构上不可能发生。
//
// v7.60：中键锁定在"别人房间"（owner 不是我）时，额外调
//   NutcrackerEnemyAI.SwitchTargetServerRpc(playerId)（RequireOwnership = false），
//   0.5 秒一次。这是不抢所有权也能"指挥它去打谁"的路径。
//
// v7.61（全抢所有权，5 键）：
//   接口层面只有一条路：ChangeEnemyOwnerServerRpc(clientId)。NGO 的所有权变更入口
//   只有 NetworkObject.ChangeOwnership，必须服务器执行，客户端能做的极限就是
//   "把这条 RPC 对每一只怪都调一遍"。
//   5 键：遍历所有怪入队，每 0.12 秒推一只（避免一次性刷爆），推完 2 秒后统计
//   "全抢结果 N/M 只归我"，用结果判断服务器到底拒不拒。
//
// v7.62（F11 实时枪械诊断）：
//   每秒把所有"带枪的怪"打一行日志：
//     [GhostPush][枪] NutcrackerEnemyAI#12345 shells=1 reload=False sinceFire=0.03 state=2 <受控>
//   shells   = gun.shellsLoaded
//   reload   = reloadingGun
//   sinceFire= timeSinceFiringGun（归零=一直在开火）
//   state    = currentBehaviourStateIndex
//   受控那只会标 <受控>，可以直接对比"控没控制"的差别 ——
//   如果不受控的怪也是 shells 恒 1 / sinceFire 恒 0，那无限子弹就不是本模组造成的。
//   HUD 第一行在 F11 打开时会显示 "枪:弹数/装填状态/距上次开火"。
//
// v7.64（反编译 LethalMenu 看它怎么控制怪物）：
//   EnemyControl.Control()：ChangeEnemyOwnerServerRpc 一次 → 建一个带 CharacterController 的
//     "movement" 对象 → SetAIControl 里 enemy.agent.Warp + SyncPositionToClients，
//     并把 agent 的 updatePosition / updateRotation 关掉。
//   EnemyControl.Update()：**每一帧**都检查 IsSpawned，owner 不是自己就再调一次
//     ChangeEnemyOwnerServerRpc —— 也就是"抢不到就一直抢"。
//   UpdateEnemyPosition()：只是 enemy.transform.position = movement.transform.position，
//     **没有任何网络调用** —— 说明它的位置同步同样依赖"成为 owner"这一条路。
//   我们据此把自动抢权间隔 2.5 秒 → 0.5 秒（2Hz），比每帧温和，比 2.5 秒积极得多。
//
// v7.65（关键发现：LethalMenu 在 SetAIControl 里调了 enemy.SyncPositionToClients()）：
//   我们之前只在"房主"时调它。但 LethalMenu 是在**接管瞬间无条件调一次**，
//   说明 owner 客户端调这个方法是有效的 —— 它会把本地 transform 写进 EnemyAI.serverPosition，
//   服务器下一次广播就带着新位置出去了。
//   改成：只要"我是 owner 或我是房主"，就 10Hz 调一次 SyncPositionToClients。
//   客机上"别人看不到位置"很可能就是缺这一下。
//
// v7.66（用户确认：无限子弹是另一个外挂造成的；我方按方案 A 重写移动）：
//   ① 影子 CharacterController：附身时建一个隐藏对象（胶囊半径/高度按怪的体型算），
//      每帧只给它一个水平方向，重力/台阶/斜坡/墙碰撞全交给 Unity 的 CC.Move。
//      手写那套"三根射线贴地 + CheckCapsule"保留为 fallback（CC 建失败时用）。
//      创建时对怪自己的所有碰撞体 IgnoreCollision —— 否则影子生成在身体里会被顶住。
//   ② 左键：胡桃夹子直接调本地 FireGun()（走冷却/扣弹/装弹），不是 FireGunServerRpc。
//      其它怪仍然走"放行 AI 0.8 秒"。
//   ③ 0 键：本体锁血（health 每帧回 100），给去掉别的无敌挂之后测试用。
//
// v7.67（F1 作弊面板，照 LethalMenu 的实现）：
//   ① F1 打开面板（原"画面底色"占用 F1，已让位）。三项：
//      无敌 / 飞天（自由模式）/ 在准星前刷一只同类型怪，另加"把本体传送到怪身边"。
//   ② 无敌：Harmony 拦 PlayerControllerB.KillPlayer 的**所有重载**，
//      只对 StartOfRound.localPlayerController 生效，开关是 godBody。
//      （LethalMenu 是给每种怪各挂一个 Prefix，我们只拦玩家自己的 KillPlayer 就够了。）
//   ③ 飞天：直接复用已有的 freeMode（F10 同一个开关，空格升 / Ctrl 降 / 穿墙）。
//   ④ 刷怪：照 LethalMenu 的 SpawnEnemy —— RoundManager.SpawnEnemyGameObject(
//      spawnPosition, yRot, enemyNumber, enemyType)。它没有 [ServerRpc]，
//      所以只有房主调用才会真正联网生成；客机调用只在本机冒一个不联网的空壳。
//      模板用当前附身那只的 enemyType，位置取准星前 3.5 米。
//
// v7.69：刷怪改成**只刷胡桃夹子**（目前它的坑最多，方便定点复现）。
//   类型来源三级兜底：
//     ① 场上已存在的 NutcrackerEnemyAI 的 enemyType（最可靠）
//     ② 当前关卡刷怪表里名字带 "nutcracker" 的条目（反射读，不看字段大小写）
//     ③ 当前附身那只的 enemyType
//   生成位置还是准星前 3.5 米，朝向跟视角一致。
//
// v7.70（"无敌和飞行都无法使用"）：
//   ① 无敌失效的原因：KillPlayer 的钩子挂在 InstallStealthPatches 里，
//      而那个方法只有在"附身"时才被调用 —— 没附身就开无敌，等于什么都没挂。
//      改成 EnsureGodHook()：第一次打开无敌时按需安装（内部会先把 Harmony 句柄建起来），
//      Update 里只要 godBody 为真就再兜一次。日志会打「无敌钩子 N 个 KillPlayer 重载」。
//   ② 飞行失效的原因：freeMode 只驱动"被控制的怪"，不附身时点面板没有任何对象可动。
//      v9.20：只保留"附身 → 怪飞（freeMode）"；本体飞行删掉，交给 LethalMenu。
//      本体飞行关闭 CharacterController（不再受重力/碰撞束缚），保留视角控制，
//      逐帧平移 position：WASD 平移、空格升、Ctrl 降。
//
// v7.71（控制时又被"面具"挡住）：自模的逐部件隐藏条件太窄。
//   原来只有"包围盒离相机 0.5 米内"才藏，而帽子/面具/枪管这些挂在头部的部件
//   经常停在 0.6~1.5 米之间 —— 挡住了却达不到阈值。
//   现在加两条：① 相机 1.2 米内；② 该部件的包围盒与"相机→焦点"射线在 2 米内相交。
//   命中任意一条就只藏那一个部件，身体其余部分照常显示。
//
// v7.72（"模型比门大就过不去"）：
//   影子胶囊原来按怪的体型算（radius = bodyRadius*0.85，height = focusHeight*1.7），
//   胡桃夹子三米高 → 胶囊三米高 → 任何门洞都撞。
//   但游戏自己让这些怪走 NavMesh，根本不吃物理碰撞，所以它们能穿门。
//   现在把胶囊压到玩家级尺寸：
//     radius = clamp(bodyRadius*0.55, 0.28, 0.32)   ≈ 0.3 米
//     height = clamp(focusHeight*1.7, 1.2, 1.5)     ≈ 1.5 米
//   "能不能过"取决于门洞，不再取决于模型有多高。头部穿模不管。
//
// v7.73（"胡桃夹子完全不攻击自己" + "无敌只是不死但会受伤"）：
//   ① 朝向：v7.58 改成"恒由鼠标写"之后，AI 即使在锁人、也被每帧覆盖 transform.rotation，
//      胡桃夹子永远瞄不准 → 不开火。弹簧头是距离触发的，不受影响，所以它能打到人。
//      现在每 0.1 秒查一次 targetPlayer：锁着人 → 朝向完全让给 AI；没目标 → 跟鼠标。
//   ② 无敌：原来只拦 KillPlayer，所以"死不了但掉血"。现在把 DamagePlayer 的所有重载
//      也一起拦（只对本地玩家），血条不再动。日志会打 KillPlayer/DamagePlayer 各挂几个。
//
// v7.74（"控制怪物后视角上下有遮挡" —— 这是 v7.54 埋的雷）：
//   v7.54 为了"不贴脸"，把三称相机的最小距离下限设成 1.6 米：
//     allow = Clamp(hit.distance - 0.35, 1.6, wantDist)
//   如果墙在 0.5 米处，这一句会把相机强行放到 1.6 米 —— 直接穿进墙里，
//   画面就是"岩石/天花板的内壁"，也就是用户看到的上下黑色弧形遮挡。
//   改回 0.35 米下限：贴着墙留 0.35 米，宁可压近也不穿进去；
//   压近后的糊屏由 v7.71 的逐部件隐藏兜住。
//
// v7.75（HUD 报「开枪失败 缺方法 FireGun」）：
//   NutcrackerEnemyAI.FireGun 的签名是 FireGun(Vector3 gunPosition, Vector3 gunForward)，
//   我之前按无参调用，TryCall 找不到 argc=0 的重载，所以一直失败。
//   现在：枪口位置取 target.gunPoint（没有就按身位估），朝向优先指向 targetPlayer，
//   没目标时用视角 yaw。这条路径会正常走冷却/扣弹/装弹，不会像 FireGunServerRpc 那样无限。
//
// v7.76（"视角上下遮挡"的真凶：玩家头盔模型）：
//   LethalMenu 的「无头盔」实现只有一行 —— GameObject.Find("Systems/Rendering/PlayerHUDHelmetModel/")
//   然后 SetActive(false)。之前日志里那句「已启用 LethalMenu NoVisor」就是它在起作用，
//   后来 LethalMenu 被删掉，头盔就回来了，所以控制怪物时上下总有块黑边。
//   现在自己做：附身时 SetActive(false)，退出时 true，对象缓存、换场景重找。
//   （v7.74 修的"相机穿墙"是另一个真 bug，但那不是这块遮挡的来源。）
//
// v7.77（控制怪物时穿过所有玩家的模型）：
//   三处都放开了：
//     ① 影子胶囊：对 StartOfRound.allPlayerScripts 里每个人的所有 Collider 做 IgnoreCollision，
//        每 2 秒重刷一次（玩家会进出/复活，IgnoreCollision 幂等，重复调用无害）；
//     ② 相机遮挡 Blocked：跳过带 PlayerControllerB 的碰撞体；
//     ③ 卡几何判定 InsideGeo：同样跳过玩家，玩家不再被当成"墙"把相机推开。
//   效果：怪可以直接穿过队友身体，相机也不会因为队友站在中间而突然缩近。
//
// v7.78（"不踹人 / 不打背后的本体"）：
//   根因是 agent 一直被我们冻结（isStopped=true + updatePosition=false），
//   怪只会站在原地，永远够不到人 —— 所以既不踹也不近身开枪。
//   现在：中键锁定 = 把这只怪整个交还给它的 NavMeshAgent（Warp 到当前站位、
//   updatePosition/updateRotation 打开、isStopped 关掉），它会自己走过去、自己踹、自己打；
//   再按中键取消 → 收回，影子 CharacterController 重新接管移动。
//   锁定期间的移动不再由玩家控制，这是有意的（你锁定的是"让它去打谁"）。
//
// v7.79（"控制怪物时它完全没有我的仇恨、看不见我"）：
//   之前每帧检查 targetPlayer，超过 25 米就 Set(null) —— 仇恨被我们自己清掉了，
//   怪当然不追人、不踹人。现在这一整块删掉，仇恨完全交给 AI 维护
//   （中键锁定时由我们指定，其余时候随它自己怎么锁）。
//
// v7.80（对齐 LethalMenu 的同步节奏）：
//   我把整个 LethalMenu.dll 的字符串常量扫了一遍：**没有任何自定义网络代码** ——
//   没有 CustomMessagingManager / NamedMessage，没有自定义 RPC，也没有动态加 NetworkTransform。
//   它的 EnemyControl 里唯一的网络动作是：
//     · 每帧 ChangeEnemyOwnerServerRpc（抢不到就一直抢）
//     · 成为 owner 后每帧 SyncPositionToClients
//   所以"别人能看到"如果成立，只能靠这两条。我们之前是 0.5 秒抢、10Hz 同步，
//   经常在"不是 owner"的状态下整段跳过 —— 现在改成每帧，与它完全一致。
//
// v7.81（找到 LethalMenu "传送到选择的玩家"的源码，推翻我之前的错误判断）：
//   EnemyHandler.SyncEnemyPosition 的 IL 只有三步：
//     if (enemy.transform.position != pos) enemy.transform.position = pos;
//     enemy.SyncPositionToClients();
//   也就是说 —— **客户端（owner）调 SyncPositionToClients 是有效的**。
//   我之前按标准 NGO 推断"客户端调 SendTo.NotMe 会被拒"，是错的；LC 的这条链路允许。
//   所以 v7.80 的"每帧抢权 + 每帧 Sync"方向正确，客机同步是能做到的。
//   本版加一个按钮直接验证：抢权 → 写位置 → SyncPositionToClients，
//   按一下看队友那边怪有没有瞬移过来。
//
// v7.82（"主机端也传不动怪" —— 找到真凶了）：
//   我们每帧在写 transform 之后，还额外写了 enemy.serverPosition = 新位置。
//   而 SyncPositionToClients 的第一句判断是：
//       if (Vector3.Distance(transform.position, serverPosition) > 0.05f) → 才发 UpdateEnemyPositionRpc
//   我们把 serverPosition 也改成同一个值 → 差值恒为 0 → **一个位置包都没发出去**。
//   等于自己把广播短路了。这也解释了为什么主机端也不行：主机同样走这条判断。
//   现在三处 serverPosition 写入全部删除（PushEnemy / 传送按钮 / Detach 回退），
//   让 SyncPositionToClients 能真正检测到"本地坐标和服务器记录不一致"并广播。
//
// v7.83：传送按钮加诊断 —— 直接打印 Distance(transform, serverPosition)。
//   >0.05 说明 RPC 会发；=0.00 说明还有别的地方在写 serverPosition。
//   同一行还打印 owner 和 我的 clientId，一眼能看出是不是"没抢到所有权"。
//
// v7.84：删掉 0 键（无敌）。无敌只在 F1 面板里开关，不再占用数字键。
//
// v7.85/86（"传送点了没反应"）：
//   ① 传送后 0.35 秒进入保护窗口：这一段时间内完全不写 target.transform.position，
//      否则下一帧运动学算出来的结果会把它拉回原地 —— 点了等于没点。
//   ② 目标点从"本体 + 1.8 米"改成"当前视角正前方 5 米"。
//      本体就钉在附身点，1.8 米的位移加上相机跟随，肉眼几乎看不出来；
//      5 米是有明显位移的量级，也能一眼确认同步有没有生效。
//   ③ 日志同时打印 前 / 后 / 本体坐标 / 与 serverPosition 的差 / owner / 我的 id。
//
// v7.87（"刷怪只有附身时才能用"）：
//   刷怪位置原来取 FocusPoint() 和 virtualPos，这两个字段只在附身时才有值，
//   未附身时是 (0,0,0) → 怪被刷到地图原点，看上去就是"没反应"。
//   现在分两种：附身 → 用怪的焦点位置；未附身 → 用本地玩家位置 + 朝向。
//
// v7.88（"位置有变化但不是传到我面前，而且一秒后弹回去"）：
//   ① 目标点改成"本体正前方 2 米"。之前是"相机位置 + 5 米"，而相机在怪背后，
//      算出来是怪的前方，不是玩家面前。
//   ② 传送后对 NavMeshAgent 做一次 Warp。不然 agent 内部还记着旧坐标，
//      下一帧算路径就把怪拽回原来的 NavMesh 点 —— 这就是"一秒后弹回去"。
//   ③ 冻结窗口 0.35 秒 → 1.0 秒，扛过服务器的一次广播覆盖。
//   ④ SyncPositionToClients 连发两次，提高服务器收到的概率。
//
// v7.89 —— 解包 + IL 反编译，把这件事彻底定死了：
//   ① 解包 sharedassets1.assets，找到 prefab "NutcrackerEnemy"（path_id 7106），
//      它的组件只有 4 个：Transform / MonoBehaviour / NavMeshAgent / MonoBehaviour。
//      **没有 NetworkTransform，没有 NetworkRigidbody，没有任何碰撞体**。
//   ② 反编译 EnemyAI.Update：
//        get_IsOwner → get_IsOwner → SyncPositionToClients
//      位置上报是在 **IsOwner** 分支里调的，不是 IsServer。
//   ③ 结论：谁拥有这只怪，谁负责广播位置。所以客机只要抢到所有权就能同步；
//      反之，不是 owner 时，真正的 owner（房主）每帧广播它自己的坐标，
//      我们本地改了也会被下一秒的广播弹回去 —— 这正是"一秒后拉回"的机制。
//   ④ 传送按钮改成：先确认 owner 是自己，不是就先申请并提示"等 1 秒再点"。
//
// v7.90（解包之后的自检清理）：
//   ① 删掉死代码：ApplyGunTransparency_Disabled / NearbyPlayer / autoEngage / nextAutoEngage。
//   ② 手动 SyncPositionToClients 从"每帧"降到 10Hz —— 因为 EnemyAI.Update 在 IsOwner 分支里
//      本来就会每帧调它，我们只是在 EnemyAI 被关掉时兜底，60Hz 反射调用纯浪费。
//   ③ GunBrief（HUD 上那串"枪:x/装/0.0"）从每帧反射 4 次改成 0.25 秒缓存一次。
//   ④ 换目标（Reacquire）时重置 aiChase / lockTarget，避免新怪被错误地当成"已交给 AI"。
//
// v7.92/93（HUD 自己招供："所有权不在你手上（owner=0 我=0）"）：
//   0 是房主的**合法** clientId。之前所有地方都拿 `myClientId == 0` 当"没拿到 id"，
//   于是房主永远被判成"所有权不在你手上"，传送逻辑一次都没真正执行过。
//   修法：新增 clientIdOk 标志 —— 只要成功读到过 LocalClientId（包括 0）就置 true，
//   所有判断改用 clientIdOk，不再用 0 当哨兵值。
//   EnsureMyClientId 也改成 >= 0 都接受（原来 `(int)lid > 0` 会把 0 丢掉）。
//
// v7.94（移动一顿一顿）：先做两个不改变手感的参数修正。
//   ① 影子 CC 的 skinWidth 0.04 → 0.08、minMoveDistance 0 → 0.001。
//      0.04 太薄，贴着台阶/地板接缝时 CC 会反复"陷入-弹出"，就是那种一顿一顿的抖。
//      0.08 是 Unity 推荐值（半径的 ~10%）。minMoveDistance=0 会让极微小位移也跑一次
//      碰撞求解，同样制造抖动。
//   ② 手动 SyncPositionToClients 从 10Hz 降到 8Hz（引擎在 IsOwner 时自己每帧调，
//      这条只是保险，没必要叠加太密）。
//   剩余优化项（暂不动，等确认是本地卡还是别人看卡）：
//     · 用"伪造 serverPosition → 定时制造差异"的办法把引擎的 60Hz 发包压到 12Hz
//       —— 能显著降低客机上行压力，但会重新引入 v7.82 那类风险，不轻易上。
//     · 相机位置加 lerp 平滑 —— 能盖住帧间抖动，但会引入 1~2 帧延迟，手感变"软"。
//
// v7.95（日志实证 + 两个针对性修改）：
//   日志证据：
//     [GhostPush] 网络 房主=False 所有者=16 同步=所有权 ✅ owner=16(我=16)
//     [GhostPush] 网络诊断 owner=0 ... 客户端算AI=False      ← 过一会儿又被收回
//   ① 客机抢权是**真的能成功**的（我=16、owner=16、房主=False），之前"客机不行"的判断作废。
//      但服务器会周期性把 owner 收回给 0，所以我们 0.15 秒一次的节奏压不住 —— 改成 0.05 秒（20Hz）。
//   ② "队友看像高延迟"：UpdateEnemyPositionRpc 走 Reliable 通道，60Hz 位置包会把发送队列堆满，
//      延迟越积越多。改成限流 20Hz：每帧把 serverPosition 写成当前值（引擎那一次不算差异、不发），
//      再每 0.05 秒故意制造一次差异触发一次真实发送。队列不堆，观感反而更顺。
//
// v7.96（"中键一按怪就冻住" + "视角朝向锁死"）：
//   两个都是 v7.73/7.78 的"锁定即交给 AI"带来的副作用：
//     · SetAiChase(true) 把 NavMeshAgent 重新打开，AI 没有有效路径时怪直接站住 → 冻住；
//     · aiAiming 一旦为真就停止写 transform.rotation，AI 又没转身 → 视角跟着锁死。
//   现在：中键只做"给仇恨"（lockTarget + targetPlayer + SwitchTargetServerRpc），
//         移动和朝向始终由玩家控制；aiAiming 也只在"我们主动锁定"时为真。
//
// v7.97（"取消锁定后怪瞬移回原位"）：
//   两个可能的来源都掐掉了：
//   ① 取消时那句 faceYaw = target.transform.eulerAngles.y —— 朝向被瞬间拽到 AI 的角度，
//      相机绕焦点猛转一下，观感就是"跳了一下/瞬移"。
//   ② SetAiChase 整个方法停用（改成只把 aiChase 置 false，不再碰 NavMeshAgent）。
//      NavMeshAgent 在 updatePosition 由 true 切回 false 的那一帧，会把内部位置写回 transform，
//      如果内部位置还停在旧路径点上，就是真的位置瞬移。
//
// v7.98（视频里那种"整屏砖墙"的视角）：
//   那不是穿墙，是相机被挤到 0.35 米 —— 贴着墙当然满屏墙。
//   现在在算完有效距离后加一步：如果被压到 1.6 米以内，把相机基点抬高
//   （0.35 米时抬 0.9，1.6 米时抬 0.2），再重新打一次射线。
//   抬高之后能退开就用新距离，退不开就维持近距俯视 —— 视野至少是往下看，
//   而不是一张贴在砖墙上的脸。
//
// v7.99（"胡桃夹子腿部朝向锁死、不跟鼠标转"）：
//   v7.96 把让位条件收窄成 lockTarget != null，但只要锁定着，aiAiming 就恒为真，
//   于是 PushEnemy 里那行 `if (!aiAiming) target.transform.rotation = ...` 永久跳过 ——
//   腿和身体就定在那个角度不动了。
//   现在 aiAiming 恒为 false：身体朝向永远跟鼠标。开火方向不依赖身体朝向，
//   FireGun(gunPos, gunForward) 的 gunForward 直接指向 targetPlayer，所以照样打得中。
//
// v8.00：删除中键整套（MousePressed("middleButton") + lockTarget 字段 + 远程改目标的节流循环）。
//   它带来的副作用远大于收益：锁定后朝向被别人管、取消时瞬移/视角跳、还多一条 20Hz 的 RPC。
//   现在仇恨完全交给 AI 自己维护，玩家只管移动和开枪。
//
// v8.01（"让所有人都看不到我、观战也找不到"）：
//   先说边界：玩家模型的渲染发生在**别人的客户端**上，我们没有权限去关他们的 Renderer。
//   所以纯客机 mod 能做的只有三件事：
//     ① 让 AI 完全无视你（已有：Post_NotTargetable / Post_NullPlayer / ClearAllEnemyTargets）；
//     ② 让你在**自己**屏幕上隐身（thisPlayerModel.enabled = false，本版新增）；
//     ③ 掐掉位置上报（本版新增 Pre_StealthPosition）—— 服务器收不到新坐标，
//        别人一直显示你最后上报的那个点，肉眼看就是"人停在原地，然后消失了"。
//   真正让每个客户端都不渲染你，只有两条路：
//     · 伪装死亡（KillPlayerServerRpc 会广播 DisablePlayerModel 给所有人），但你也就死了；
//     · 所有客户端都装本 mod，各自本地隐藏。
//
// v8.02（提升空间盘点后先落的两项）：
//   ① 性能：Get/Set 的属性回退路径原来没有缓存 —— 字段名不存在时每次都 t.GetProperty 全表扫描，
//      而 PushEnemy 每帧都在 Set("serverRotation")、GunBrief 每 0.25 秒读 4 个字段。
//      现在加 propCache（含"不存在"的结果），避免每帧重复反射。
//   ② 右键落地：让附身中的胡桃夹子踹 4 米内最近的玩家（LegKickPlayerServerRpc，客户端可调）。
//      右键原本是空的，这一下把"近距离压制"补上了。
//
// v8.03（按"只负责移动、攻击交给 AI"重新定位）：
//   ① 删掉右键踹人 —— 不需要主动攻击入口，让怪自己动手。
//   ② HUD 精简：底部键位表默认收起，只留一行状态；按 F2 展开/收起（F2 原本空着）。
//   ③ 移动惯性：水平速度用 MoveTowards 过渡（起步 12 m/s²、停步 20 m/s²），
//      不再"松键瞬停"。附身/换目标/传送时清零，避免残留速度滑一下。
//   ④ 抢权量级：
//      · 5 键全抢的入队间隔 0.12 秒 → 0.06 秒（7 只怪 0.84s → 0.42s）；
//      · 新增 HuntTick 保权循环：全抢过的怪记进名单，每 0.2 秒挑最多 3 只
//        "不属于我"的补申请一次，压住服务器周期性收回所有权。
//
// v5.9 变更（F7 失效）：
//   F7 关闭时不再只是"不搬"，而是把本体钉在锚点（偏出 3cm 才纠偏），
//   并且在附身期间让本体与这只怪互不碰撞 —— 之前怪被拽到身上时，
//   碰撞/物理推挤会把人推走，看起来就像 F7 关不掉。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using GameNetcodeStuff;

namespace GhostPush
{
    public class Loader
    {
        public static void Init()
        {
            try
            {
                GameObject go = new GameObject("GhostPush_Host");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<GhostPushBehaviour>();
                Debug.Log("[GhostPush] v0.23beta 已加载");
            }
            catch (Exception e) { Debug.LogError("[GhostPush] 初始化失败: " + e); }
        }
    }

    public partial class GhostPushBehaviour : MonoBehaviour
    {
        private const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic
                                        | BindingFlags.Instance | BindingFlags.Static;

        // 状态
        private bool attached = false;
        private bool wasDead = false;
        private bool autoDetachOnDeath = true;   // v9.26：死亡自动退出附身（把相机还给观战）
        private float releaseGuardUntil = 0f;    // v9.28：释放后 3 秒内不抢权/不写位置
        private const float ReleaseGuard = 3f;
        private float nextTargetInfoAt = 0f;     // 目标状态行节流
        private string targetInfoA = "目标：-";
        private string targetInfoB = "";
        private string targetInfoC = "";
        private EnemyAI target = null;
        private Vector3 virtualPos;
        private Vector3 lastPos;
        private bool hasVirtual = false;
        private float footOffset = 0f;      // transform 原点到模型最低点的距离（贴地用）
        private float focusHeight = 1.0f;   // 相机绕哪个高度转（附身时算一次，别每帧跟着动画变）
        private float bodyRadius = 0.5f;
        private float camSmooth = 6f;       // 相机距离平滑值（防抖）
        private bool camFP = false;         // v7.17 起不再自动切一称，恒为 false（只留 F8 手动）
        private float yaw = 0f, pitch = 14f, faceYaw = 0f;
        private float yawOffset = 0f;       // 0 键：朝向校正（模型正面朝 -Z 的怪需要 +180）
        private float turnSpeed = 720f;          // 被控怪的转身角速度（°/s）：原先硬编码 260，转得很慢
        private float speed = 7f;
        private static readonly float[] speedSteps = new float[] { 4f, 5.5f, 7f, 9f, 12f };
        private int speedIdx = 2;              // 6 键：移速档位（默认 7 m/s）
        private float nextHostSync = 0f;      // 房主位置广播节流（10Hz）
        private bool lowProfile = false;       // 9 键：低暴露模式（默认关，需要时手动开）
        private string status = "";

        // 模式
        private bool thirdPerson = true;
        private bool freeMode = false;      // F10：飞行 + 穿墙
        private bool followPlayer = false;  // F7：本体跟着走（v7.23 默认关 —— 本体瞬移是最容易被反作弊抓的特征）
        private float vy = 0f;
        private bool grounded = true;
        // 虚空保护：掉出地图/穿地板时把人拉回上一个落稳的位置
        private Vector3 lastSafePos = Vector3.zero;
        private bool safeSet = false;
        private float fallT = 0f;
        private float fallY = 0f;

        // 卡脚自救：贴着飞船/箱子走不动时自动抬一脚
        private float stuckT = 0f;
        private float nextStepUp = 0f;

        // 视角不再被"怪"挡住：一/三称切换加冷却，避免来回跳

        // 被附身的怪与其它怪的碰撞忽略（走过去不会把别人推开）
        private readonly List<Collider> pushA = new List<Collider>();
        private readonly List<Collider> pushB = new List<Collider>();
        private readonly HashSet<long> pushPairs = new HashSet<long>();
        private float nextNoPush = 0f;
        private Vector3 spawnPos = Vector3.zero;      // 附身前这只怪的原始位置（NavMesh 恢复兜底）

        // 相机
        private Camera myCam = null;        // 兜底：自建相机
        private Camera gameCam = null;      // 主用：接管游戏自己的相机（HDRP 只保证它渲染正常）
        private bool usingGameCam = false;
        private Vector3 camSavedLocalPos = Vector3.zero;
        private Quaternion camSavedLocalRot = Quaternion.identity;
        private bool camPoseSaved = false;
        private bool occlSaved = true;          // 接管前相机的 useOcclusionCulling
        // 本帧期望的相机位姿：onBeforeRender 与 onPreCull 都套一次，谁后执行都能生效
        private Vector3 wantCamPos = Vector3.zero;
        private Quaternion wantCamRot = Quaternion.identity;
        private bool wantCamValid = false;
        private GameObject lightRig = null; // 补光灯挂这里，不依赖相机类型
        private AudioListener myListener = null;
        // 本体锚点：F7 关闭时把人物钉在这里，抵消"怪贴上来把人物挤走"
        private Vector3 bodyAnchor = Vector3.zero;
        private bool anchorSet = false;
        private Quaternion bodyAnchorRot = Quaternion.identity;
        private bool hasAnchorRot = false;
        private readonly List<Rigidbody> frozenBodies = new List<Rigidbody>();
        private readonly List<bool> frozenKinematic = new List<bool>();
        private readonly List<bool> frozenGravity = new List<bool>();
        private readonly List<Collider> ignoreA = new List<Collider>();

        // 物理查询缓存（避免 RaycastAll/OverlapSphere 每帧产生垃圾）
        private static readonly RaycastHit[] hitBuf = new RaycastHit[64];
        private static readonly Collider[] colBuf = new Collider[64];

        // 附身期间抑制玩家自身的移动/视角输入，避免和 F7 抢身体
        private bool savedDisableMove = false;
        private bool savedDisableLook = false;
        private bool playerInputSaved = false;

        // 选怪列表缓存（OnGUI 每帧都会调，不能每次都 FindObjectsOfType）
        private EnemyAI[] enemyCache = null;
        private float enemyCacheTime = -10f;
        private readonly List<Collider> ignoreB = new List<Collider>();

        // ---------------- 隐身（v7.4） ----------------
        // 这两个是静态的：Harmony 后置钩子跑在 EnemyAI 自己的调用栈里，摸不到 MonoBehaviour 实例，
        // 只能读静态开关。每帧由 StealthTick() 刷新。
        private static bool stealthOn = false;          // AI 钩子开关（对怪隐身）
        private static bool hideFromPlayers = false;   // 对玩家隐身（拦上报/推假坐标）
        private static EnemyAI fastFireTarget = null;  // 当前受控怪（前摇相关 patch 只对它生效）
        private bool rageMode = true;                  // v0.16：狂暴模式（强制走残血快瞄分支），F11 切换
        private static bool rageModeStatic = true;
        private static int hpFakeOrig = -1;            // v0.11：为了走"残血分支"临时改 HP，下一帧恢复
        private static float hpFakeRestoreAt = 0f;
        private bool monsterStealth = true;            // 附身时默认对怪隐身（面板可关）
        private static EnemyAI gpSuppressTarget = null;   // 附身中的那只怪：不让它自己找人
        private static float gpAttackUntil = 0f;          // 左键攻击窗口：这段时间内放行 AI 自己去锁定/攻击
        // v7.61：全抢所有权用的队列（每 0.12 秒推一只，避免一次性刷爆服务器）
        private readonly List<EnemyAI> grabQueue = new List<EnemyAI>();
        private float nextGrabAt = 0f;
        private float grabCheckAt = 0f;
        private int grabTotal = 0;
        // v8.03：全抢之后持续保权 —— 服务器会周期性把 owner 收回，只抢一次会掉。
        private readonly List<EnemyAI> huntList = new List<EnemyAI>();
        private float nextHuntAt = 0f;
        private static PlayerControllerB stealthWho = null;

        private bool stealthWanted = false;      // ` 键切换（v7.17 默认关，见文件头说明）
        private bool stealthApplied = false;     // 当前是否真的处于隐身状态
        private bool harmonyTried = false;
        private static object hInst = null;      // HarmonyLib.Harmony 实例
        private static Type tHarmony = null;
        private static Type tHarmonyMethod = null;
        private static MethodInfo hPatch = null;
        private static ConstructorInfo hmCtor = null;
        private static string patchLog = "未装";
        private static int patchOk = 0, patchFail = 0;

        // 附身期间与"所有"怪物的碰撞忽略对（胡桃夹子的脚踢走的是碰撞触发，不是视线）
        private readonly List<Collider> stealthA = new List<Collider>();
        private readonly List<Collider> stealthB = new List<Collider>();
        private readonly HashSet<long> stealthPairs = new HashSet<long>();
        private float nextStealthCollide = 0f;

        // Harmony 不可用时的兜底：把 gameplayCamera 字段换成一只停在本体脚下的假相机
        private Camera eyePhantom = null;
        private Camera eyeSaved = null;
        private bool eyeSwapped = false;

        // ---------------- 自身模型遮挡（v7.5） ----------------
        // 0=关（怪会挡镜头） 1=贴脸隐藏（默认） 2=始终隐藏
        private int hideMode = 1;
        private static readonly string[] hideModeNames = new string[] { "关", "贴脸隐藏", "始终隐藏" };
        private readonly List<Renderer> selfRenderers = new List<Renderer>();
        private float nextSelfModel = 0f;

        // ---------------- 客机同步（v7.5） ----------------
        // 房主那条路本来就是服务器权威，直接写就行；客机这条路要让房主接受我们的位置：
        //   ChangeEnemyOwnerServerRpc(自己) 抢所有权 → UpdateEnemyPositionRpc(坐标) 把坐标交给服务器
        // 这两个都是游戏自己给客户端用的合法接口（LC 的敌人本来就是"所有者客户端跑 AI"）。
        private ulong myClientId = 0;
        private bool clientIdOk = false;   // 真正取到过 LocalClientId（0 也是合法值：房主就是 0）
        private float nextOwnerTry = 0f;
        private string ownerState = "未申请";
        private float ownerCheckAt = 0f;
        private string ownerCheckBefore = "";
        private string ownerCache = "?";
        private bool warnedNotOwner = false;   // 附身后只提示一次"这只怪不是你的"
        private static bool godBody = false;   // 无敌（静态：Pre_GodMode 是 Harmony 静态钩子）
        private bool aiChase = false;          // 锁定期间把整只怪交给 AI 自己跑（会自己走过去踹人）
        private float tpFreezeUntil = 0f;      // 传送后短暂冻结移动写入，免得被下一帧的运动学覆盖回去
        private bool showHack = false;         // F1 作弊面板
        private string lastHotkeyName;
        private float lastHotkeyTime;
        private bool useNewUI = true;          // v0.19：新 Canvas 风格面板（GhostPushUI.cs），false 回到旧 IMGUI
        private bool showKeyHelp = false;      // F2：展开/收起底部键位表
        private bool panelLookLocked = false;  // F1/F4 面板打开时冻结视角（每帧对齐，不会漏解锁）
        // ===== 隐形（v9.16：不搬身体，只伪造上报坐标）=====
        // ghostMode 现在只表示"正在上报假坐标"，不再有任何身体搬运/相机接管。
        private static bool ghostMode = false;
        private bool ghostWanted = false;             // 面板唯一开关
        // ===== 防踢（v9.01）=====
        private static bool autoBlacklist = true;   // 默认开：被踢时记录房主（静态：Pre_KickDisconnect 要用）
        private static float lastDiscNotice = -99f;  // 最近一次"有人断开"的通知时间
        // ===== 房主黑名单（v9.02）=====
        private static string kickHostName = "";     // 当前房主名（进房时缓存，断开时写入名单）
        private static string kickFileName = "";     // BepInEx/config/GhostPush_kicks.txt
        private bool kickListChecked = false;
        private float nextKickHostPoll = 0f;
        private string kickWarn = "";
        private Vector3 moveVel = Vector3.zero;   // 水平速度（惯性用）

        // ===== v9.11 移动权档位：只控移动，其余 AI 全保留 =====
        // 结论来自反编译 + IL 扫描（见 GhostPush/只控移动-方案.md 第五节）：
        //   伪人   走路动画由 CalculateAnimationDirection 用"位置差"自算 → 我们只写位置，不要回填 velocity
        //   胡桃夹子 没有这套，脚步/动画读 agent.velocity → 必须按实际位移回填
        //   两只都禁止我们写 transform.rotation / serverRotation（伪人会长脖子，胡桃夹子会歪枪）
        private string moveProfileName = "默认";
        private float ccRadiusOverride = -1f;     // <0 = 沿用 v9.10 的体型推算
        private float ccHeightOverride = -1f;
        private bool allowJump = true;            // 胡桃夹子不会跳，给它跳跃一眼假
        private bool backfillVelocity = false;    // 只有 agent 驱动的怪需要（胡桃夹子）
        private float agentSpeedRef = 0f;         // 附身时读一次 agent.speed，仅用于 HUD/参考
        private Vector3 lastPushedPos = Vector3.zero;

        // ===== v9.14：与 LethalMenu 的兼容性自检 =====
        // 只读地查它那几个会和我们抢同一块的功能有没有开着，别去改人家的开关。
        private string lmWarn = "";
        private string lmHint = "";
        private float nextLmAudit = 0f;
        private bool lastPushedValid = false;
        private Rect hackRect = new Rect(120f, 60f, 540f, 620f);
        private Vector2 hackScroll = Vector2.zero;   // v9.18：面板内容可上下滚

        // ===== v9.18：假卡 FakeLag（CS HvH 那种"位置卡住再瞬间补发"）=====
        // 原理：玩家位置本来每帧通过 UpdatePlayerPositionRpc(SendTo.NotMe, Reliable) 发给所有人。
        //   这里周期性把它拦掉一段时间（tick*50ms），队友那边就看你"卡住"，
        //   解除拦截的那一刻补发当前位置 → 队友看到你瞬移过去。
        // 只在"没开隐形"时生效：隐形本身已经全程拦 + 推假坐标，没有可卡的余地。
        private int fakeLagTicks = 0;              // 0=关，1~15
        private static int fakeLagTicksStatic = 0;
        private static float lagUntilStatic = 0f;
        private static float nextLagStartStatic = 0f;

        // ===== v9.19：聊天 / 进房提示 =====
        // 两条路：
        //   FloodChat(n) → 广播空消息把提示顶出可视区（HUDManager.AddTextMessageServerRpc，
        //                  反射核实 RequireOwnership=False，客机可调，所有人可见）
        //   （v9.20 删掉了"只清自己屏幕"那条：多人房里没意义）
        // v9.20：本地清除提示已删（只影响自己屏幕，多人房里没用）；保留广播刷屏。
        private float nextOwnerPoll = 0f;
        private string netSync = "本地模式";
        private bool isHostCached = false;
        private float nextHostCheck = 0f;

        private int clearMode = 0;          // F1：0=天空盒 1=纯黑 2=叠加(旧行为)
        private static readonly string[] clearModeNames = new string[] { "天空盒", "纯黑", "叠加" };

        private float camDist = 6f;
        private static readonly float[] distSteps = new float[] { 3f, 6f, 9f, 12f, 16f };
        private int distIdx = 1;

        // 去雾 / 去黑（F2，附身时默认生效，退出附身自动还原）
        private bool clearView = true;
        private float nextClearScan = 0f;
        private float nextReacquire = 0f;
        private bool fogSaved = false;
        private bool savedRenderFog = false;
        private float savedFogDensity = 0f;
        private Color savedAmbient = Color.black;
        private float savedAmbientIntensity = 1f;
        private Light viewLight = null;        // 前向聚光灯（照明主要靠它）
        private Light fillLight = null;        // 相机处点光，把怪自身也照亮
        private int brightLevel = 1;           // PgUp/PgDn：0=关 1=低 2=中 3=高（默认低，"中"太亮）
        private static readonly float[] brightLumens = new float[] { 0f, 1800f, 9000f, 32000f };
        private static readonly string[] brightNames = new string[] { "关", "低", "中", "高" };
        private readonly List<Behaviour> fogBehaviours = new List<Behaviour>();
        private readonly List<bool> fogBehaviourStates = new List<bool>();
        private readonly List<UnityEngine.Object> fogOverrides = new List<UnityEngine.Object>();
        private readonly List<bool> fogOverrideStates = new List<bool>();

        // 选怪窗口
        private bool showPicker = false;
        // 打开选怪窗口时接管光标，关闭时按原样还原（否则鼠标会一直浮在画面上）
        private bool cursorSaved = false;
        private bool savedCursorVisible = true;
        private CursorLockMode savedLockState = CursorLockMode.None;
        private Rect pickerRect = new Rect(120f, 120f, 420f, 500f);
        private Vector2 pickerScroll = Vector2.zero;

        // 诊断
        private bool debugNet = false;
        private float nextNetLog = 0f;
        private bool freezeWrite = false;

        // 中文字体 / 皮肤
        private static Font cjkFont = null;
        private static GUISkin cjkSkin = null;
        private static int skinTries = 0;

        private static readonly Dictionary<string, FieldInfo> fieldCache = new Dictionary<string, FieldInfo>();
        private static readonly Dictionary<string, MethodInfo> methodCache = new Dictionary<string, MethodInfo>();

        // ---------------- 反射 ----------------
        private static FieldInfo F(Type t, string name)
        {
            string k = t.FullName + "|" + name;
            FieldInfo fi;
            if (fieldCache.TryGetValue(k, out fi)) return fi;
            fi = null;
            try
            {
                Type cur = t;
                while (cur != null && cur != typeof(object))
                {
                    fi = cur.GetField(name, BindingFlags.Public | BindingFlags.NonPublic
                                           | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                    if (fi != null) break;
                    cur = cur.BaseType;
                }
            }
            catch (Exception) { fi = null; }
            fieldCache[k] = fi;
            return fi;
        }

        // v8.02：属性查找也加缓存。原来字段找不到时会走 t.GetProperty（全表扫描），
        // 而 PushEnemy 每帧都在 Set("serverRotation")、GunBrief 每 0.25 秒读 4 个字段 ——
        // 一旦某个名字不存在，就变成每帧一次昂贵的全表反射。缓存后再也不会重复扫描。
        private static readonly Dictionary<string, PropertyInfo> propCache = new Dictionary<string, PropertyInfo>();

        private static PropertyInfo P(Type t, string name)
        {
            string k = t.FullName + "|" + name;
            PropertyInfo pi;
            if (propCache.TryGetValue(k, out pi)) return pi;
            try { pi = t.GetProperty(name, BF); } catch (Exception) { pi = null; }
            propCache[k] = pi;
            return pi;
        }

        private static object Get(object o, string name)
        {
            if (o == null) return null;
            try
            {
                Type t = o.GetType();
                FieldInfo fi = F(t, name);
                if (fi != null) return fi.GetValue(o);
                PropertyInfo pi = P(t, name);
                if (pi != null && pi.CanRead) return pi.GetValue(o, null);
            }
            catch (Exception) { }
            return null;
        }

        private static void Set(object o, string name, object v)
        {
            if (o == null) return;
            try
            {
                Type t = o.GetType();
                FieldInfo fi = F(t, name);
                if (fi != null && !fi.IsInitOnly) { fi.SetValue(o, v); return; }
                PropertyInfo pi = P(t, name);
                if (pi != null && pi.CanWrite) { pi.SetValue(o, v, null); return; }
            }
            catch (Exception) { }
        }

        // v7.11 修：原来只查 o.GetType() 自己这一层，而 NGO 生成的 RPC 基本都是 private。
        // GetMethods 不会把基类的 private 方法返回给子类，于是 BunkerBugAI / NutcrackerAI 这种
        // 子类实例上永远"缺方法 UpdateEnemyPositionRpc" —— 之前所有"发不出去"都是这个原因，
        // 不是权限问题：包根本没发出去过。现在沿继承链逐层查（和 F() 一样）。
        private static MethodInfo M(Type t, string name, int argc)
        {
            string k = t.FullName + "|" + name + "|" + argc;
            MethodInfo mi;
            if (methodCache.TryGetValue(k, out mi)) return mi;
            mi = null;
            try
            {
                Type cur = t;
                while (cur != null && cur != typeof(object))
                {
                    MethodInfo[] all = cur.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                                                      | BindingFlags.Instance | BindingFlags.Static
                                                      | BindingFlags.DeclaredOnly);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].Name != name) continue;
                        if (all[i].GetParameters().Length != argc) continue;
                        mi = all[i];
                        break;
                    }
                    if (mi != null) break;
                    cur = cur.BaseType;
                }
            }
            catch (Exception) { }
            methodCache[k] = mi;
            return mi;
        }

        private static object Call(object o, string name, params object[] args)
        {
            if (o == null) return null;
            try
            {
                MethodInfo mi = M(o.GetType(), name, args == null ? 0 : args.Length);
                if (mi != null) return mi.Invoke(o, args);
            }
            catch (Exception) { }
            return null;
        }

        // ---------------- 输入 ----------------
        private static bool newInput = false, inputProbed = false;
        private static PropertyInfo piCurrent, piPressed;
        private static Type kbType;

        private static void ProbeInput()
        {
            inputProbed = true;
            try
            {
                kbType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
                if (kbType == null) return;
                piCurrent = kbType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                PropertyInfo piKey = kbType.GetProperty("f6Key", BindingFlags.Public | BindingFlags.Instance);
                if (piCurrent == null || piKey == null) return;
                piPressed = piKey.PropertyType.GetProperty("wasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance);
                newInput = piPressed != null;
            }
            catch (Exception) { newInput = false; }
        }

        private static object Kb()
        {
            if (!inputProbed) ProbeInput();
            if (!newInput || piCurrent == null) return null;
            try { return piCurrent.GetValue(null, null); } catch (Exception) { return null; }
        }

        private static bool KeyDown(string prop)
        {
            object kb = Kb();
            if (kb == null) return false;
            try
            {
                PropertyInfo pk = kbType.GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
                if (pk == null) return false;
                object ctrl = pk.GetValue(kb, null);
                if (ctrl == null) return false;
                return (bool)piPressed.GetValue(ctrl, null);
            }
            catch (Exception) { return false; }
        }

        private bool KeyDown(string prop, string hotkeyName)
        {
            if (!KeyDown(prop))
                return false;

            lastHotkeyName = hotkeyName;
            lastHotkeyTime = Time.unscaledTime;
            return true;
        }

        private static bool Held(string prop)
        {
            object kb = Kb();
            if (kb == null) return false;
            try
            {
                PropertyInfo pk = kbType.GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
                if (pk == null) return false;
                object ctrl = pk.GetValue(kb, null);
                if (ctrl == null) return false;
                PropertyInfo p = ctrl.GetType().GetProperty("isPressed", BindingFlags.Public | BindingFlags.Instance);
                if (p == null) return false;
                return (bool)p.GetValue(ctrl, null);
            }
            catch (Exception) { return false; }
        }

        private static Vector2 MouseDelta()
        {
            try
            {
                Type mt = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                if (mt == null) return Vector2.zero;
                PropertyInfo pc = mt.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                if (pc == null) return Vector2.zero;
                object m = pc.GetValue(null, null);
                if (m == null) return Vector2.zero;
                PropertyInfo pd = mt.GetProperty("delta", BindingFlags.Public | BindingFlags.Instance);
                if (pd == null) return Vector2.zero;
                object ctrl = pd.GetValue(m, null);
                if (ctrl == null) return Vector2.zero;
                MethodInfo rv = ctrl.GetType().GetMethod("ReadValue", Type.EmptyTypes);
                if (rv != null)
                {
                    object v = rv.Invoke(ctrl, null);
                    if (v is Vector2) return (Vector2)v;
                }
                return Vector2.zero;
            }
            catch (Exception) { return Vector2.zero; }
        }

        private static bool MousePressed(string buttonName)
        {
            try
            {
                Type mt = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                if (mt == null) return false;
                PropertyInfo pc = mt.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                object m = pc != null ? pc.GetValue(null, null) : null;
                if (m == null) return false;
                PropertyInfo pb = mt.GetProperty(buttonName, BindingFlags.Public | BindingFlags.Instance);
                object btn = pb != null ? pb.GetValue(m, null) : null;
                if (btn == null) return false;
                PropertyInfo st = btn.GetType().GetProperty("wasPressedThisFrame",
                                                           BindingFlags.Public | BindingFlags.Instance);
                return st != null && (bool)st.GetValue(btn, null);
            }
            catch (Exception) { return false; }
        }

        // ---------------- 动画驱动 ----------------
        // 附身时把 agent 关了，AI 也就不再往 Animator 里写速度 → 模型定在 idle 姿势被拖着走（"滑行"）。
        // 这里自己喂：把这只怪所有名字里带 speed/velocity/move/walk 的 float 参数
        // 全部设成当前水平速度。参数表在附身时读一次，之后只写值。
        private Animator targetAnim = null;
        private string[] animFloatNames = null;

        private void CacheAnimParams()
        {
            targetAnim = null;
            animFloatNames = null;
            try
            {
                if (target == null) return;
                targetAnim = target.GetComponentInChildren<Animator>();
                if (targetAnim == null) return;
                AnimatorControllerParameter[] ps = targetAnim.parameters;
                List<string> names = new List<string>();
                for (int i = 0; i < ps.Length; i++)
                {
                    if (ps[i].type != AnimatorControllerParameterType.Float) continue;
                    string n = ps[i].name;
                    string l = n.ToLowerInvariant();
                    if (l.Contains("speed") || l.Contains("vel") || l.Contains("move") || l == "walk")
                        names.Add(n);
                }
                animFloatNames = names.ToArray();
                Debug.Log("[GhostPush] 动画参数 " + targetAnim.gameObject.name + " → "
                          + string.Join(", ", animFloatNames));
            }
            catch (Exception) { targetAnim = null; animFloatNames = null; }
        }

        private void DriveAnim(float v)
        {
            if (targetAnim == null || animFloatNames == null || animFloatNames.Length == 0) return;
            try
            {
                for (int i = 0; i < animFloatNames.Length; i++)
                    targetAnim.SetFloat(animFloatNames[i], v);
            }
            catch (Exception) { }
        }

        // ---------------- 中文字体 / 皮肤 ----------------
        private static Font MakeCjkFont()
        {
            string[] cands = new string[]
            {
                "Microsoft YaHei", "Microsoft YaHei UI", "微软雅黑",
                "SimHei", "黑体", "DengXian", "等线",
                "SimSun", "宋体", "Noto Sans CJK SC", "Arial Unicode MS"
            };
            Font firstOk = null;
            for (int i = 0; i < cands.Length; i++)
            {
                try
                {
                    Font f = Font.CreateDynamicFontFromOSFont(new string[] { cands[i] }, 16);
                    if (f == null) continue;
                    if (firstOk == null) firstOk = f;
                    // HasCharacter 对动态字体在首帧可能还没建图集，所以只当"加分项"，不能当否决项
                    try { if (f.HasCharacter('中')) return f; } catch (Exception) { }
                }
                catch (Exception) { }
            }
            if (firstOk != null) return firstOk;
            // 退化：遍历系统已装字体名，按关键字再找一遍
            try
            {
                string[] inst = Font.GetOSInstalledFontNames();
                for (int i = 0; i < inst.Length; i++)
                {
                    string n = inst[i];
                    if (string.IsNullOrEmpty(n)) continue;
                    string low = n.ToLowerInvariant();
                    bool hit = low.IndexOf("yahei") >= 0 || n.IndexOf("雅黑") >= 0
                               || low.IndexOf("simhei") >= 0 || n.IndexOf("黑体") >= 0
                               || low.IndexOf("dengxian") >= 0 || n.IndexOf("等线") >= 0
                               || low.IndexOf("simsun") >= 0 || n.IndexOf("宋体") >= 0
                               || low.IndexOf("noto sans cjk") >= 0;
                    if (!hit) continue;
                    try
                    {
                        Font f2 = Font.CreateDynamicFontFromOSFont(new string[] { n }, 16);
                        if (f2 != null) return f2;
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return null;
        }

        private static void EnsureSkin()
        {
            if (cjkSkin != null) return;
            if (skinTries >= 3) return;      // 失败最多重试 3 帧，避免每帧刷日志
            skinTries++;
            try
            {
                cjkFont = MakeCjkFont();
                if (cjkFont == null)
                {
                    Debug.LogWarning("[GhostPush] 未找到中文字体，界面可能显示为方块");
                    return;
                }
                GUISkin s = (GUISkin)UnityEngine.Object.Instantiate(GUI.skin);
                s.font = cjkFont;
                GUIStyle[] styles = new GUIStyle[]
                {
                    s.box, s.button, s.toggle, s.label, s.textField, s.textArea, s.window
                };
                for (int i = 0; i < styles.Length; i++)
                {
                    if (styles[i] == null) continue;
                    styles[i].font = cjkFont;
                }
                if (s.label != null) s.label.fontSize = 15;
                cjkSkin = s;
                Debug.Log("[GhostPush] 中文字体: " + cjkFont.name);
            }
            catch (Exception e) { Debug.LogWarning("[GhostPush] 皮肤初始化失败: " + e.Message); }
        }

        // ---------------- 主循环 ----------------
        private void OnEnable()
        {
            LoadCfg();                               // v9.28：启动读配置
            Application.onBeforeRender += BeforeRender;
            Camera.onPreCull += OnCamPreCull;        // 有的项目在 OnPreCull 里写相机，这里再压一次
        }

        private void OnDisable()
        {
            SaveCfg();                               // v9.28：退出写配置
            Application.onBeforeRender -= BeforeRender;
            Camera.onPreCull -= OnCamPreCull;
        }

        private void OnCamPreCull(Camera cam)
        {
            try
            {
                if (!attached || !wantCamValid) return;
                if (gameCam == null || cam != gameCam) return;
                cam.transform.position = wantCamPos;
                cam.transform.rotation = wantCamRot;
            }
            catch (Exception) { }
        }

        private void OnDestroy()
        {
            try
            {
                Application.onBeforeRender -= BeforeRender;
                Camera.onPreCull -= OnCamPreCull;
                if (cursorSaved)
                {
                    Cursor.visible = savedCursorVisible;
                    Cursor.lockState = savedLockState;
                    cursorSaved = false;
                }
            }
            catch (Exception) { }
        }

        private PlayerControllerB LocalPlayer()
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null) return null;
                return sor.localPlayerController;
            }
            catch (Exception) { return null; }
        }

        private bool LocalDead()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) return false;
                return lp.isPlayerDead;
            }
            catch (Exception) { return false; }
        }

        private static bool EnemyDead(EnemyAI e)
        {
            if (e == null) return true;
            // v0.18：isEnemyDead 是 EnemyAI 的公开字段，不需要反射；
            // 而且取不到时按"已死"处理更安全（会触发重新找目标，而不是继续用一只可能已死的怪）。
            try { return e.isEnemyDead; }
            catch (Exception) { return true; }
        }

        private void Update()
        {
            try
            {
                if (!inputProbed) ProbeInput();

                if (godBody) EnsureGodHook();     // 无敌开着但钩子还没装（比如启动后直接按 0）
                GhostTick();                      // 隐形：只伪造上报坐标（v9.17）
                FakeLagTick();                    // 假卡：周期性停发位置
                // v0.11：把为"残血分支"临时改掉的 HP 还回去
                if (hpFakeRestoreAt > 0f && Time.time >= hpFakeRestoreAt)
                {
                    hpFakeRestoreAt = 0f;
                    if (fastFireTarget != null && hpFakeOrig > 0)
                    {
                        try { Set(fastFireTarget, "enemyHP", hpFakeOrig); } catch (Exception) { }
                    }
                    hpFakeOrig = -1;
                }

                // v8.08：进关卡自动隐身。开局在飞船里那几秒是最容易被看到的窗口，
                // 这里只要有 StartOfRound 和本地玩家就立刻切过去（不等落地）。
                // 每个新关卡只自动开一次，避免玩家手动关掉后又被强行打开。
                // v9.02：缓存当前房主名（allPlayerScripts[0] 就是 host），供被踢时写入黑名单。
                if (Time.time >= nextKickHostPoll)
                {
                    nextKickHostPoll = Time.time + 5f;
                    try
                    {
                        StartOfRound sorK2 = StartOfRound.Instance;
                        if (sorK2 != null && sorK2.allPlayerScripts != null && sorK2.allPlayerScripts.Length > 0)
                        {
                            PlayerControllerB h = sorK2.allPlayerScripts[0];
                            if (h != null && !string.IsNullOrEmpty(h.playerUsername)) kickHostName = h.playerUsername;
                        }
                        if (string.IsNullOrEmpty(kickFileName))
                        {
                            try { kickFileName = Application.dataPath + "/../BepInEx/config/GhostPush_kicks.txt"; } catch (Exception) { }
                        }
                        // 进新房间时检查一次：这个房主踢过我吗
                        if (!kickListChecked && !string.IsNullOrEmpty(kickHostName) && File.Exists(kickFileName))
                        {
                            kickListChecked = true;
                            string txt = File.ReadAllText(kickFileName);
                            if (txt.IndexOf(kickHostName, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                kickWarn = "⚠ 这个房主以前踢过你（" + kickHostName + "）";
                                status = kickWarn;
                                Debug.Log("[GhostPush] " + kickWarn);
                            }
                        }
                    }
                    catch (Exception) { }
                }

                // v7.73：AI 锁着人时，把朝向让给它 —— 不然我们用鼠标每帧覆盖 transform.rotation，
                // 胡桃夹子永远瞄不准，就会"完全不攻击"。没目标时朝向照旧跟鼠标，不影响手感。
                // v7.99：朝向永远由玩家控制，不再"让位给 AI"。
                // 之前锁定期间停写 rotation，是为了让 AI 自己转身瞄准；但它的结果是
                // 玩家转鼠标、怪的身体（腿）纹丝不动，看着像卡死。
                // 现在改成：身体始终跟鼠标，开火方向由 FireGun(gunPos, gunForward) 的第二个参数
                // 单独指定（v7.75 已经实现"优先指向 targetPlayer"），所以不转身也能打中。

                if (KeyDown("endKey"))
                {
                    status = "已卸载（END 键）";
                    UnloadGhostPush();
                    return;
                }
                if (KeyDown("f1Key", "F1"))
                {
                    showHack = !showHack;
                    status = showHack ? "作弊面板 打开（F1 关闭）" : "作弊面板 关闭";
                    ApplyCursorState();
                }
                bool pgUp = KeyDown("pageUpKey", "PgUp");
                bool pgDn = KeyDown("pageDownKey", "PgDn");
                if (pgUp || pgDn)
                {
                    brightLevel = Mathf.Clamp(brightLevel + (pgUp ? 1 : -1), 0, brightLumens.Length - 1);
                    ApplyBrightness();
                    status = "亮度 " + brightNames[brightLevel];
                }
                // v7.68：F2 去雾 / F3 声音跟随 的按键都去掉，固定用默认值
                // （去雾恒开、声音跟随恒关）。
                if (KeyDown("f2Key", "F2"))
                {
                    showKeyHelp = !showKeyHelp;
                }

                // v8.04：面板打开时冻结视角。用"每帧对齐目标状态"而不是"加锁/解锁成对调用"，
                // 这样无论面板怎么关（按钮、F1、死亡、切场景）都不会漏解锁。
                {
                    bool needLock = showHack || showPicker;
                    if (needLock != panelLookLocked)
                    {
                        panelLookLocked = needLock;
                        PlayerControllerB lpl = LocalPlayer();
                        if (lpl != null)
                        {
                            try { Set(lpl, "disableLookInput", needLock); } catch (Exception) { }
                        }
                    }
                }
                if (KeyDown("f3Key", "F3"))
                {
                    showPicker = !showPicker;
                    status = showPicker ? "选怪窗口 打开" : "选怪窗口 关闭";
                }
                if (KeyDown("f5Key", "F5")) { if (attached) Detach("手动"); else AttachNearest(); }
                if (KeyDown("f4Key", "F4") && attached) NextTarget();
                // v7.68：F8 切人称去掉，固定第三人称
                if (KeyDown("f7Key", "F7"))
                {
                    distIdx = (distIdx + 1) % distSteps.Length;
                    camDist = distSteps[distIdx];
                    status = "视距 " + camDist.ToString("0") + " 米";
                }
                if (KeyDown("f8Key", "F8"))
                {
                    freeMode = !freeMode;
                    status = freeMode ? "怪：自由飞 + 穿墙" : "怪：地面模式";
                    if (!freeMode) vy = 0f;
                }
                if (KeyDown("f9Key", "F9"))
                {
                    SetGhostCombo(!ghostWanted);
                }
                if (KeyDown("f6Key", "F6"))
                {
                    if (lowProfile)
                    {
                        status = "低暴露模式下本体跟随已锁死（要开先按 5 关低暴露）";
                    }
                    else
                    {
                        followPlayer = !followPlayer;
                        if (!followPlayer) SetBodyAnchor();      // 关掉的那一刻把人钉在原地
                        status = "本体跟随 " + (followPlayer ? "开" : "关");
                    }
                }
                if (KeyDown("f10Key", "F10")) { debugNet = !debugNet; status = "网络诊断 " + (debugNet ? "开" : "关"); }
                if (KeyDown("f11Key", "F11"))
                {
                    rageMode = !rageMode;
                    rageModeStatic = rageMode;
                    SaveCfg();
                    status = "胡桃夹子狂暴（强制残血快瞄）：" + (rageMode ? "开" : "关");
                    Debug.Log("[GhostPush] " + status);
                }
                if (KeyDown("f12Key", "F12")) { freezeWrite = !freezeWrite; status = "位置写入 " + (freezeWrite ? "已暂停" : "开启"); }
                if (KeyDown("digit4Key", "4") && attached)
                {
                    RescueFromVoid();      // 手动脱困：掉进虚空/卡在地板下时按这个
                }
                // v9.29：6 键"客机同步"删掉 —— 它其实只改了一句 HUD 文案（位置同步在 PushEnemy 里做），
                // 属于"按键有显示但没实际作用"的那种，已移除。
                if (KeyDown("digit7Key", "7"))
                {
                    StartGrabAll();
                }
                if (KeyDown("digit3Key", "3"))
                {
                    speedIdx = (speedIdx + 1) % speedSteps.Length;
                    speed = speedSteps[speedIdx];
                    SaveCfg();
                    status = "移速 " + speed.ToString("0.#") + " m/s";
                }
                // v9.29：7 键"穿墙"删掉 —— 影子 CharacterController 分支根本不用 noclipMove，
                // 这个键只会在没有任何效果的情况下改文案。穿墙统一用 F8（怪飞）+ LethalMenu（本体）。

                if (KeyDown("digit6Key", "6") && attached)
                {
                    ForceTakeOwnership();
                }
                if (KeyDown("digit5Key", "5"))
                {
                    lowProfile = !lowProfile;
                    ApplyLowProfile();
                }

                if (debugNet && attached && target != null && Time.time >= nextNetLog)
                {
                    nextNetLog = Time.time + 0.5f;
                    NetDiag();
                }

                // 只在"刚死那一下"自动附身；之后 F6 退出就是真的退出，不会被立刻拉回去
                bool deadNow = LocalDead();
                if (deadNow && !wasDead)
                {
                    // v9.26：死了就把相机还给观战（否则观战视角会被我们钉在怪身上，看不到队友）
                    if (attached && autoDetachOnDeath) Detach("死亡");
                    else if (!attached && !autoDetachOnDeath) AttachNearest();
                }
                wasDead = deadNow;
                if (attached && (target == null || !target || EnemyDead(target)) && Time.time >= nextReacquire)
                {
                    nextReacquire = Time.time + 1.0f;      // 目标丢了别每帧全场景扫描
                    Reacquire();
                }

                // 天气系统会动态创建 Volume，所以每隔一段时间重新扫一遍雾
                if (attached && clearView && Time.time >= nextClearScan)
                {
                    nextClearScan = Time.time + 1.5f;
                    KillFog();
                }

                // 附身期间让本体对全部怪物隐身；退出了就把开关和碰撞都还回去
                if (attached)
                {
                    StealthTick();
                    SelfModelTick();
                    NetFollowTick();
                    RoomCullTick();
                    EnemyNoPushTick();
                    CameraClearTick();
                    NetDiagAuto();
                    GrabAllTick();
                    HuntTick();
                    RefreshPlayerNoPush();
                    GunStateDump();
                    WriteStateFile();
                    // v7.48：不再替换 gameplayCamera（那会让别的 mod 的 ESP/准星投影全部错位）。
                    // 改为在 CheckLineOfSightForPlayer 上加后置钩子，按本体真实坐标限距。
                }
                else if (ghostWanted) StealthTick();        // v9.12：未附身也能用隐形（旧版这里永远不生效）
                else if (stealthApplied) StealthOff();

                ApplyCursorState();
            }
            catch (Exception e) { status = "出错 " + e.Message; }
        }

        // ---------------- 一键卸载 ----------------
        // 真正的"卸载程序集"在 Mono 里做不到，但可以把所有效果撤干净、停掉 Update/OnGUI，
        // 效果等同于卸载；想再用就重新跑 2-inject.bat，不需要重启游戏。
        private void UnloadGhostPush()
        {
            try { Detach("卸载"); } catch (Exception) { }
            // v0.22：卸载时把无敌也关掉。Harmony 的 KillPlayer/DamagePlayer 钩子不会随对象销毁而撤销，
            // godBody 是静态字段，不清的话销毁之后无敌仍然生效。
            try { if (godBody) ToggleGod(false); } catch (Exception) { }
            try { showPicker = false; ApplyCursorState(); } catch (Exception) { }
            try { RestoreClearView(); } catch (Exception) { }
            try { RestoreAudioListener(); } catch (Exception) { }
            try { KillCamera(); } catch (Exception) { }
            try { Application.onBeforeRender -= BeforeRender; } catch (Exception) { }
            try { Camera.onPreCull -= OnCamPreCull; } catch (Exception) { }
            // v9.29：END 只卸自己，不再顺手把 LethalMenu 也卸了（那个副作用太坑）
            try { UnityEngine.Object.Destroy(gameObject); } catch (Exception) { }
        }

        private void ApplyCursorState()
        {
            try
            {
                // 暂停菜单（Esc）期间不插手，交回游戏自己管
                bool paused = Time.timeScale <= 0.001f;

                if ((showPicker || showHack) && !paused)
                {
                    if (!cursorSaved)
                    {
                        savedCursorVisible = Cursor.visible;
                        savedLockState = Cursor.lockState;
                        cursorSaved = true;
                    }
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
                else if (!showPicker && !showHack && cursorSaved && !paused)
                {
                    if (LocalDead())
                    {
                        // 死了之后光标归游戏/观战系统管，不强行还原
                        cursorSaved = false;
                    }
                    else
                    {
                        Cursor.visible = savedCursorVisible;
                        Cursor.lockState = savedLockState;
                        cursorSaved = false;
                    }
                }
            }
            catch (Exception) { }
        }

        private void AttachNearest()
        {
            PlayerControllerB lp = LocalPlayer();
            if (lp == null) { status = "还没进入游戏"; return; }
            EnemyAI best = FindNearest(lp);
            if (best == null) { status = "附近没有活着的怪物"; return; }
            AttachTo(best);
        }

        private void AttachTo(EnemyAI e)
        {
            try
            {
                if (e == null) return;
                if (EnemyDead(e)) { status = "这只是死的"; return; }
                if (target != null && target != e)
                {
                    // 换目标前把旧目标放回 NavMesh，否则它会保留"不在 NavMesh 上"的状态
                    try { RestoreEnemyNav(target, hasVirtual ? virtualPos : target.transform.position); }
                    catch (Exception) { }
                    FreezeRigidbody(false);             // 旧目标的刚体也要解冻
                    IgnorePlayerCollisions(false);      // 换目标前把旧目标的忽略对解开
                    RestoreEnemyNoPush();
                    RestoreNearHidden();      // 切目标前把上一只附近被隐藏的怪恢复
                }

                target = e;
                fastFireTarget = e;               // v0.10：前摇替换只对它生效
                gpSuppressTarget = e;
                aiChase = false;
                spawnPos = e.transform.position;
                attached = true;
                hasVirtual = true;
                virtualPos = e.transform.position;
                lastPos = virtualPos;
                lastSafePos = virtualPos;
                safeSet = true;
                fallT = 0f;
                footOffset = FootOffset(e);
                focusHeight = FocusHeight(e);
                bodyRadius = BodyRadius(e);
                ApplyMoveProfile(e);          // v9.11：按怪下移动档位（必须在 CreateShadow 之前）
                camSmooth = camDist;
                camFP = false;
                vy = 0f;
                grounded = true;
                yaw = e.transform.eulerAngles.y;
                faceYaw = yaw;
                pitch = 14f;
                // v7.53：撤销 180° 偏移。
                // 这只怪的模型正面本来就和 transform.forward 同向（+Z），加 180 之后
                // 人往前走、脸朝镜头，就是"倒着走"的由来。之前看到的"正脸”是 AI 在自动转向，
                // 那个已经在 v7.50 撤掉了，所以这里恒为 0。
                yawOffset = 0f;

                FreezeAgent(target, true);
                FreezeRigidbody(true);
                CreateShadow();
                moveVel = Vector3.zero;
                helmetGO = null;          // 换场景后对象会变，重新找
                ApplyNoHelmet(true);      // 附身期间去掉头盔遮挡
                Set(target, "targetPlayer", null);
                SetBodyAnchor();
                IgnorePlayerCollisions(true);
                SetPlayerInput(false);
                MakeCamera();
                ApplyClearView();
                if (followAudio && !usingGameCam) BindGameAudioListener();

                // 隐身：先把状态归零，本帧末尾的 StealthTick 会重新装钩子、重建忽略对
                stealthApplied = false;
                stealthOn = stealthWanted || monsterStealth;   // v9.24：附身默认对怪隐身
                stealthWho = LocalPlayer();
                nextStealthCollide = 0f;

                // 自身模型遮挡 + 客机同步状态归零
                CacheSelfRenderers();
                CacheAnimParams();
                // v7.56 关键修复：以前所有 Harmony 钩子只在"开隐身"时才安装！
                // 不开隐身 → Pre_FireGate / Pre_KickGate / Post_VisionRange / Pre_SuppressTarget
                // 一个都没挂上，所以连射、踹人、远距锁定全都拦不住。现在附身就装。
                InstallStealthPatches();
                BindRoomCulling();
                SetVisorHidden(true);        // 附身时去掉面罩，别糊在屏幕上
                nextOwnerTry = 0f;
                ownerState = "未申请";
                nextNoPush = 0f;
                myClientId = 0;
                clientIdOk = false;
                ownerCache = "?";
                warnedNotOwner = false;
                diagCount = 0;
                nextDiagAt = Time.time + 2f;
                nextOwnerPoll = 0f;
                ownerCheckAt = 0f;
                EnsureMyClientId();

                // 低暴露模式：只压"本体跟随"这一项 —— 它才是服务器能直接看到的玩家异常。
                // 飞行/穿墙/移速实测房主端不管，不锁了。
                if (lowProfile) followPlayer = false;
                stuckT = 0f;
                isHostCached = IsHost();
                netSync = isHostCached ? "房主·服务器权威" : "本地模式";

                AuditLethalMenuConflicts(true);
                status = "已附身：" + e.GetType().Name + (IsHost() ? "［房主］" : "［客机］");
                Debug.Log("[GhostPush] " + status);
                SelfCheck();
            }
            catch (Exception ex) { status = "附身出错 " + ex.Message; }
        }

        private void Detach(string why)
        {
            try
            {
                if (target != null && hasVirtual)
                {
                    // v7.28：先判断"我们到底有没有权限把位置提交出去"。
                    // 敌人是所有者客户端权威：owner 不是你的时候，你控制期间写的坐标
                    // 只在你自己屏幕上生效，别人的屏幕上它一直站在原处。
                    // 这时候如果解除时把 virtualPos（你走到的位置）写回去，
                    // 服务器下一次同步就会让所有人看到它"瞬移"到你脚下 —— 伪人就是这么把队友感染了。
                    // 所以：没权限就退回附身前的 spawnPos，服务器那边从头到尾没变过，不会瞬移。
                    EnsureMyClientId();
                    bool authoritative = IsHost()
                        || (clientIdOk && OwnerId(target) == myClientId.ToString());

                    Vector3 back = authoritative ? virtualPos : spawnPos;
                    try
                    {
                        NavMeshHit nh;
                        if (NavMesh.SamplePosition(back, out nh, 12f, NavMesh.AllAreas))
                            back = nh.position;
                        else if (NavMesh.SamplePosition(spawnPos, out nh, 12f, NavMesh.AllAreas))
                            back = nh.position;
                        else
                            back = spawnPos;
                    }
                    catch (Exception) { back = spawnPos; }

                    virtualPos = back;
                    RestoreEnemyNav(target, back);
                    // v7.82：这里也不写 serverPosition，否则下面那次 SyncPositionToClients 同样检测不到差异
                    if (IsHost())
                    {
                        Call(target, "SyncPositionToClients");
                        Call(target, "UpdateEnemyPositionRpc");
                    }
                    if (!authoritative)
                        Debug.Log("[GhostPush] 非所有者：解除时回退到附身前位置，避免别人看到瞬移（" + why + "）");
                }
                else
                {
                    FreezeAgent(target, false);
                }
            }
            catch (Exception) { }

            FreezeRigidbody(false);
            RestoreClearView();
            RestoreSelfRenderers();
            RestoreRoomCulling();
            RestoreEnemyNoPush();
            RestoreNearHidden();
            SetVisorHidden(false);
            SetPlayerInput(true);
            IgnorePlayerCollisions(false);
            StealthOff();
            KillCamera();
            RestoreAudioListener();
            showPicker = false;          // 退出附身时顺带关窗口，下次 Update 会把光标还回去
            attached = false;
            wantCamValid = false;
            DestroyShadow();
            ApplyNoHelmet(false);     // 退出附身把头盔还回去

            // v9.27：解除控制后"原地踏步"的修复。
            // 原因：我们每帧 DriveAnim 往 Animator 里写 speed/vel/move，解除后这些值还留着，
            // 动画一直在播走路，但 agent 已经不驱动位移 —— 看着就是原地踏步。
            try { DriveAnim(0f); } catch (Exception) { }
            try
            {
                if (targetAnim != null && animFloatNames != null)
                    for (int i = 0; i < animFloatNames.Length; i++) targetAnim.SetFloat(animFloatNames[i], 0f);
            }
            catch (Exception) { }
            targetAnim = null;
            animFloatNames = null;

            // agent 的朝向/位移更新也要还回去（FreezeAgent 里 updateRotation 恒为 false，会残留）
            try
            {
                if (target != null)
                {
                    NavMeshAgent na = Get(target, "agent") as NavMeshAgent;
                    if (na != null) { na.updateRotation = true; na.updatePosition = true; na.isStopped = false; }
                }
            }
            catch (Exception) { }

            target = null;
            fastFireTarget = null;
            // v0.18：清掉"残血造假"的恢复窗口。
            // 否则若在 30ms 窗口内解除附身，Update 里的恢复分支会因为 fastFireTarget==null 而跳过，
            // 那只怪的 enemyHP 会永久停在 1（死得比正常快）。
            hpFakeRestoreAt = 0f;
            hpFakeOrig = -1;
            gpSuppressTarget = null;
            aiChase = false;
            hasVirtual = false;
            releaseGuardUntil = Time.time + ReleaseGuard;   // 释放后 3 秒内不抢权，让 AI 先接管
            status = "已退出附身（" + why + "）";
            Debug.Log("[GhostPush] " + status);
        }

        // 一键盘点：哪一路没生效，看这行日志就够了
        private void SelfCheck()
        {
            try
            {
                string cam = gameCam != null ? ("原生 " + gameCam.name) : (myCam != null ? "自建" : "无");
                string light = viewLight != null ? ("聚光+补光 亮度" + brightNames[Mathf.Clamp(brightLevel, 0, brightNames.Length - 1)]) : "无灯";
                string audio = gameCam != null ? "原生listener" : (movedListenerGo != null ? ("搬 " + movedListenerGo.name) : "未接管");
                Debug.Log(string.Format(
                    "[GhostPush] 自检 相机={0} 雾={1}(局部)/{2}(Volume) 灯={3} 声音={4} 刚体={5} 输入=已接管 隐身={6}({7}) 自模={8} 房剔={9} 同步={10} 目标={11}",
                    cam, fogBehaviours.Count, fogOverrides.Count, light, audio, frozenBodies.Count,
                    stealthWanted ? "开" : "关", patchLog,
                    hideModeNames[Mathf.Clamp(hideMode, 0, hideModeNames.Length - 1)],
                    roomBound ? ("接管 " + roomCullers.Count) : "未接管", netSync,
                    target != null ? (target.GetType().Name + " 焦点高=" + focusHeight.ToString("0.00") + "m 体半径=" + bodyRadius.ToString("0.00") + "m") : "无"));
            }
            catch (Exception) { }
        }

        private void Reacquire()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) return;
                EnemyAI best = FindNearest(lp);
                if (best == null) { target = null; return; }

                // 旧目标要先解冻并放回 NavMesh，否则换过去之后它还停在"不在 NavMesh 上"的状态
                if (target != null && target != best)
                {
                    try { RestoreEnemyNav(target, virtualPos); } catch (Exception) { }
                    FreezeRigidbody(false);
                    RestoreEnemyNoPush();
                    RestoreNearHidden();
                }

                target = best;
                fastFireTarget = best;
                gpSuppressTarget = best;
                spawnPos = target.transform.position;
                virtualPos = target.transform.position;
                lastPos = virtualPos;
                lastSafePos = virtualPos;
                safeSet = true;
                fallT = 0f;
                footOffset = FootOffset(best);
                focusHeight = FocusHeight(best);
                bodyRadius = BodyRadius(best);
                ApplyMoveProfile(best);
                camSmooth = camDist;
                camFP = false;
                aiChase = false;          // 换目标时收回 AI 控制权，否则新怪会被当成交给 AI 的
                FreezeAgent(target, true);
                FreezeRigidbody(true);
                CreateShadow();
                moveVel = Vector3.zero;
                helmetGO = null;          // 换场景后对象会变，重新找
                ApplyNoHelmet(true);      // 附身期间去掉头盔遮挡
                CacheSelfRenderers();
                nextOwnerTry = 0f;
                ownerState = "未申请";
                status = "重新附身：" + target.GetType().Name;
            }
            catch (Exception) { }
        }

        // v7.40：不再 enabled = false。
        // 把 NavMeshAgent 整个关掉，AI 的协程/状态机会卡在"正在开火"里出不来 ——
        // 胡桃夹子不换弹、无限连射就是这么来的。改成"仍然启用但不动、不接管 transform"：
        //   isStopped = true       让它自己停下来
        //   updatePosition = false 它算路径但绝不写 transform（位置完全由我们控制）
        //   updateRotation = false 旋转也不让它写
        private void FreezeAgent(EnemyAI e, bool freeze)
        {
            try
            {
                NavMeshAgent na = Get(e, "agent") as NavMeshAgent;
                if (na == null) return;
                na.enabled = true;
                if (freeze)
                {
                    // 刚 enable 时 agent 会尝试把自己对齐 NavMesh，位置可能跳一下。
                    // 先按怪当前站位 Warp 一次，抵消这次吸附。
                    try { na.Warp(e.transform.position); } catch (Exception) { }
                }
                na.isStopped = freeze;
                na.updatePosition = !freeze;
                na.updateRotation = false;
                if (freeze) na.velocity = Vector3.zero;
            }
            catch (Exception) { }
        }

        // 解除控制时把怪放回 NavMesh 上，并且强制 Warp 一次。
        // 不做这一步，agent 醒来时不在 NavMesh 上（isOnNavMesh = false），
        // 大部分 AI 的 Update 开头就直接 return —— 表现就是"原地不动"。
        private void RestoreEnemyNav(EnemyAI e, Vector3 pos)
        {
            try
            {
                if (e == null) return;
                // 附身期间我们把 EnemyAI 组件整个关了（AI 不跑，才不会自己巡视/开枪），
                // 这里必须先把组件打开，否则它连 Update 都不进。
                try { if (!e.enabled) e.enabled = true; } catch (Exception) { }

                e.transform.position = pos;

                NavMeshAgent na = Get(e, "agent") as NavMeshAgent;
                if (na == null) return;

                na.enabled = true;
                try
                {
                    // Warp 会把 agent 精确放到 NavMesh 上；不在 NavMesh 上时这也是唯一的补救
                    if (!na.Warp(pos))
                    {
                        NavMeshHit hit;
                        if (NavMesh.SamplePosition(pos, out hit, 20f, NavMesh.AllAreas))
                            na.Warp(hit.position);
                    }
                }
                catch (Exception) { }

                na.isStopped = false;
                na.updatePosition = true;
                na.updateRotation = true;
                na.velocity = Vector3.zero;
                na.ResetPath();
            }
            catch (Exception) { }
        }

        // ---------------- 不推挤其它怪（v7.13） ----------------
        // 被附身的怪是我们每帧硬写 transform 的，它会把路上的其它怪顶开。
        // 附身期间让这两组碰撞体互相忽略，走过去就穿过去，不再推人。
        private void RefreshEnemyNoPush()
        {
            try
            {
                if (target == null) return;
                Collider[] tc = target.GetComponentsInChildren<Collider>(true);
                if (tc == null || tc.Length == 0) return;

                EnemyAI[] all = GetEnemies(false);
                if (all == null) return;

                // 重建"怪的所有碰撞体"表（caught 到才清，避免临时空列表把表清空）
                if (all.Length > 0)
                {
                    enemyCols.Clear();
                    for (int i = 0; i < tc.Length; i++) if (tc[i] != null) enemyCols.Add(tc[i]);
                    for (int e = 0; e < all.Length; e++)
                    {
                        if (all[e] == null) continue;
                        Collider[] cs = all[e].GetComponentsInChildren<Collider>(true);
                        if (cs == null) continue;
                        for (int i = 0; i < cs.Length; i++) if (cs[i] != null) enemyCols.Add(cs[i]);
                    }
                }

                int added = 0;
                for (int e = 0; e < all.Length; e++)
                {
                    EnemyAI en = all[e];
                    if (en == null || en == target) continue;
                    Collider[] oc = en.GetComponentsInChildren<Collider>(true);
                    if (oc == null) continue;
                    for (int i = 0; i < tc.Length; i++)
                    {
                        if (tc[i] == null) continue;
                        for (int j = 0; j < oc.Length; j++)
                        {
                            if (oc[j] == null) continue;
                            long k = ((long)tc[i].GetInstanceID() << 32) ^ (uint)oc[j].GetInstanceID();
                            if (pushPairs.Contains(k)) continue;
                            Physics.IgnoreCollision(tc[i], oc[j], true);
                            pushA.Add(tc[i]);
                            pushB.Add(oc[j]);
                            pushPairs.Add(k);
                            added++;
                        }
                    }
                }
                if (added > 0) Debug.Log("[GhostPush] 不再推挤其它怪：忽略 " + added + " 对碰撞体");
            }
            catch (Exception) { }
        }

        private void RestoreEnemyNoPush()
        {
            try
            {
                for (int i = 0; i < pushA.Count && i < pushB.Count; i++)
                {
                    try
                    {
                        if (pushA[i] != null && pushB[i] != null)
                            Physics.IgnoreCollision(pushA[i], pushB[i], false);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            pushA.Clear();
            pushB.Clear();
            pushPairs.Clear();
        }

        private void EnemyNoPushTick()
        {
            if (Time.time < nextNoPush) return;
            nextNoPush = Time.time + 1f;
            RefreshEnemyNoPush();
        }

        // 冻结被附身怪的刚体：我们把 transform 直接搬到墙里/地板里时，
        // PhysX 会把穿透的刚体"顶"出来（最短路径通常是向上），表现就是怪被顶起来甚至飞天。
        private void FreezeRigidbody(bool freeze)
        {
            try
            {
                if (freeze)
                {
                    if (target == null) return;
                    Rigidbody[] rs = target.GetComponentsInChildren<Rigidbody>();
                    if (rs == null) return;
                    for (int i = 0; i < rs.Length; i++)
                    {
                        if (rs[i] == null) continue;
                        frozenBodies.Add(rs[i]);
                        frozenKinematic.Add(rs[i].isKinematic);
                        frozenGravity.Add(rs[i].useGravity);
                        rs[i].isKinematic = true;
                        rs[i].useGravity = false;
                    }
                }
                else
                {
                    for (int i = 0; i < frozenBodies.Count; i++)
                    {
                        try
                        {
                            if (frozenBodies[i] == null) continue;
                            frozenBodies[i].isKinematic = frozenKinematic[i];
                            frozenBodies[i].useGravity = frozenGravity[i];
                        }
                        catch (Exception) { }
                    }
                    frozenBodies.Clear();
                    frozenKinematic.Clear();
                    frozenGravity.Clear();
                }
            }
            catch (Exception) { }
        }

        private void SetBodyAnchor()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp != null)
                {
                    bodyAnchor = lp.transform.position;
                    bodyAnchorRot = lp.transform.rotation;
                    hasAnchorRot = true;
                    anchorSet = true;
                }
            }
            catch (Exception) { }
        }

        // transform 原点到模型最低点的高度差：蜘蛛/巨人的原点多半在身体中心，
        // 直接把 y 贴到地面会让半截身子陷进地板，看起来就是"卡脚"。
        private float FootOffset(EnemyAI e)
        {
            try
            {
                if (e == null) return 0f;
                float off = 0f;
                Collider c = e.GetComponentInChildren<Collider>();
                if (c != null) off = e.transform.position.y - c.bounds.min.y;
                else
                {
                    Renderer r = e.GetComponentInChildren<Renderer>();
                    if (r != null) off = e.transform.position.y - r.bounds.min.y;
                }
                // 上限收到 0.15 米。
                // 视频里 MouthDog 前爪离地 20~30 厘米悬空，就是因为这里给了 0.6 米：
                // LC 的敌人由 NavMeshAgent 驱动，transform 原点基本就在脚底，
                // 再往上抬多少就悬空多少。这里只保留一点点余量，避免脚尖插进雪面。
                return Mathf.Clamp(off, 0f, 0.15f);
            }
            catch (Exception) { }
            return 0f;
        }

        // 附身期间关掉玩家自己的移动/视角输入：身体完全交给 F7 控制，不和游戏抢
        private void SetPlayerInput(bool enable)
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) return;

                if (!enable)
                {
                    if (!playerInputSaved)
                    {
                        object mv = Get(lp, "disableMoveInput");
                        object lk = Get(lp, "disableLookInput");
                        savedDisableMove = mv is bool && (bool)mv;
                        savedDisableLook = lk is bool && (bool)lk;
                        playerInputSaved = true;
                    }
                    Set(lp, "disableMoveInput", true);
                    Set(lp, "disableLookInput", true);
                }
                else if (playerInputSaved)
                {
                    Set(lp, "disableMoveInput", savedDisableMove);
                    Set(lp, "disableLookInput", savedDisableLook);
                    playerInputSaved = false;
                }
            }
            catch (Exception) { }
        }

        // 让本体与被附身的怪互不碰撞：怪被拽到身上时不会再把人挤走
        private void IgnorePlayerCollisions(bool on)
        {
            try
            {
                if (on)
                {
                    PlayerControllerB lp = LocalPlayer();
                    if (lp == null || target == null) return;
                    Collider[] pc = lp.GetComponentsInChildren<Collider>();
                    Collider[] ec = target.GetComponentsInChildren<Collider>();
                    if (pc == null || ec == null) return;
                    for (int i = 0; i < pc.Length; i++)
                    {
                        if (pc[i] == null) continue;
                        for (int j = 0; j < ec.Length; j++)
                        {
                            if (ec[j] == null) continue;
                            if (ignoreA.Contains(pc[i]) && ignoreB.Contains(ec[j])) continue;
                            Physics.IgnoreCollision(pc[i], ec[j], true);
                            ignoreA.Add(pc[i]);
                            ignoreB.Add(ec[j]);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < ignoreA.Count && i < ignoreB.Count; i++)
                    {
                        try
                        {
                            if (ignoreA[i] != null && ignoreB[i] != null)
                                Physics.IgnoreCollision(ignoreA[i], ignoreB[i], false);
                        }
                        catch (Exception) { }
                    }
                    ignoreA.Clear();
                    ignoreB.Clear();
                }
            }
            catch (Exception) { }
        }

        // ================= 隐身（v7.4） =================
        // 目标：附身期间，本体在任何 EnemyAI 眼里都"不存在"。
        // 三条腿：
        //   1) Harmony 后置钩子（首选）—— 直接把结果抹成"没看见/不可目标"；
        //   2) 每帧清 targetPlayer —— 已经被锁定的怪下一帧就丢目标；
        //   3) 碰撞全忽略 —— 胡桃夹子/狒狒这类靠脚踢、靠撞的，看不见也打不到。
        private void StealthTick()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) return;

                // v9.24：AI 钩子（对怪隐身）与"对玩家隐身"分开算：
                //   对怪隐身 = F1 隐形勾选 || (正在附身 && monsterStealth)
                //   对玩家隐身 = 只有 F1 隐形勾选时才做（拦上报 + 推假坐标）
                bool wantAi = stealthWanted || (attached && monsterStealth);
                hideFromPlayers = stealthWanted;

                if (!wantAi)
                {
                    if (stealthApplied) StealthOff();
                    else { stealthOn = false; stealthWho = null; }
                    return;
                }

                stealthWho = lp;
                stealthOn = true;
                if (!stealthApplied)
                {
                    stealthApplied = true;
                    InstallStealthPatches();
                    Debug.Log("[GhostPush] 隐身开启  钩子=" + patchLog + (patchOk == 0 ? "（退化：假眼）" : ""));
                }

                if (Time.time >= nextStealthCollide)
                {
                    nextStealthCollide = Time.time + 0.2f;
                    RefreshStealthCollisions();
                }

                // 只有"对玩家隐身"才藏本地模型；附身时的对怪隐身不影响自己看自己
                if (hideFromPlayers)
                {
                    try
                    {
                        object tp = Get(lp, "thisPlayerModel");
                        Renderer smr = tp as Renderer;
                        if (smr != null && smr.enabled) smr.enabled = false;
                    }
                    catch (Exception) { }
                }

                ClearAllEnemyTargets(lp);
                if (hideBodyStatic && hideFromPlayers) PushFakePosition(lp);   // 只有真隐形才推假坐标
            }
            catch (Exception) { }
        }

        private void StealthOff()
        {
            try
            {
                stealthOn = false;
                stealthWho = null;
                stealthApplied = false;
                hideFromPlayers = false;
                RestoreStealthCollisions();
                SwapEyeForPhantom(false);

                // v9.00：必须把自己模型恢复回来。
                // StealthTick 里把 thisPlayerModel.enabled 设成了 false，
                // 原来这里没还原 —— 关掉隐身后自己会变成"有身体但看不见自己"的怪状态。
                try
                {
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null)
                    {
                        Renderer smr = Get(lp, "thisPlayerModel") as Renderer;
                        if (smr != null) smr.enabled = true;
                    }
                }
                catch (Exception) { }
            }
            catch (Exception) { }
        }

        // 把所有怪物身上"指向本体"的锁定目标清掉
        private void ClearAllEnemyTargets(PlayerControllerB lp)
        {
            try
            {
                EnemyAI[] all = GetEnemies(false);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    EnemyAI e = all[i];
                    if (e == null) continue;
                    try
                    {
                        object tp = Get(e, "targetPlayer");
                        if (tp != null && object.ReferenceEquals(tp, lp))
                        {
                            Set(e, "targetPlayer", null);
                            Set(e, "movingTowardsTargetPlayer", false);
                        }
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        private bool PairKnown(Collider a, Collider b)
        {
            try
            {
                long k = ((long)a.GetInstanceID() << 32) ^ (uint)b.GetInstanceID();
                return stealthPairs.Contains(k);
            }
            catch (Exception) { return false; }
        }

        private void AddPair(Collider a, Collider b)
        {
            try
            {
                long k = ((long)a.GetInstanceID() << 32) ^ (uint)b.GetInstanceID();
                stealthPairs.Add(k);
            }
            catch (Exception) { }
        }

        // 本体 vs 全部怪物的碰撞体两两忽略（每秒重扫一次，新刷出的怪也能覆盖到）
        private void RefreshStealthCollisions()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) return;
                Collider[] pc = lp.GetComponentsInChildren<Collider>(true);
                if (pc == null || pc.Length == 0) return;

                EnemyAI[] all = GetEnemies(true);
                if (all == null) return;

                int added = 0;
                for (int e = 0; e < all.Length; e++)
                {
                    EnemyAI en = all[e];
                    if (en == null) continue;
                    Collider[] ec = en.GetComponentsInChildren<Collider>(true);
                    if (ec == null) continue;
                    for (int i = 0; i < pc.Length; i++)
                    {
                        if (pc[i] == null) continue;
                        for (int j = 0; j < ec.Length; j++)
                        {
                            if (ec[j] == null) continue;
                            if (PairKnown(pc[i], ec[j])) continue;
                            Physics.IgnoreCollision(pc[i], ec[j], true);
                            stealthA.Add(pc[i]);
                            stealthB.Add(ec[j]);
                            AddPair(pc[i], ec[j]);
                            added++;
                        }
                    }
                }
                if (added > 0) Debug.Log("[GhostPush] 隐身：新忽略 " + added + " 对碰撞体");
            }
            catch (Exception) { }
        }

        private void RestoreStealthCollisions()
        {
            try
            {
                for (int i = 0; i < stealthA.Count && i < stealthB.Count; i++)
                {
                    try
                    {
                        if (stealthA[i] != null && stealthB[i] != null)
                            Physics.IgnoreCollision(stealthA[i], stealthB[i], false);
                    }
                    catch (Exception) { }
                }
                stealthA.Clear();
                stealthB.Clear();
                stealthPairs.Clear();
            }
            catch (Exception) { }
        }

        // 兜底方案：把玩家的 gameplayCamera 字段换成一只停在本体脚下的假相机。
        // 我们每帧把真相机搬到怪身上，而 AI 的视线判定正是"从怪的眼睛打到玩家的
        // gameplayCamera 位置"——不拆的话，玩家眼睛等于长在怪身上，必然被看见。
        private void SwapEyeForPhantom(bool on)
        {
            try
            {
                if (!on)
                {
                    if (!eyeSwapped) return;
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null && eyeSaved != null) Set(lp, "gameplayCamera", eyeSaved);
                    if (eyePhantom != null) UnityEngine.Object.Destroy(eyePhantom.gameObject);
                    eyePhantom = null;
                    eyeSaved = null;
                    eyeSwapped = false;
                    return;
                }

                if (eyeSwapped || gameCam == null) return;
                PlayerControllerB p = LocalPlayer();
                if (p == null) return;
                Camera cur = Get(p, "gameplayCamera") as Camera;
                if (cur == null || cur != gameCam) return;   // 接管的不是玩家那只相机，不必动

                GameObject go = new GameObject("GhostPush_Eye");
                go.transform.SetParent(p.transform, false);
                go.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                Camera c = go.AddComponent<Camera>();
                c.enabled = false;
                c.cullingMask = 0;
                c.depth = -100f;

                eyePhantom = c;
                eyeSaved = cur;
                Set(p, "gameplayCamera", c);
                eyeSwapped = true;
                Debug.Log("[GhostPush] 已把 gameplayCamera 换成假眼");
            }
            catch (Exception) { }
        }

        // ================= 自身模型遮挡（v7.5 / v7.9 重写） =================
        // 相机被自己操控的怪挡住 → 贴墙被挤进模型里，近裁剪面把腿切满屏。
        // 关键教训（v7.9）：不能直接改 Renderer.enabled ——
        //   AdjacentRoomCullingModified 同样在用 enabled 控制房间渲染，
        //   我们记下来的"原始状态"很可能是它刚关掉的 false，于是模型永远不显示。
        // 改用 Renderer.forceRenderingOff（Unity 2020.1+）：只叠加一层"我不画"，
        //   不覆盖 enabled，两边互不干扰。取不到这个属性时才退回 enabled。
        private static PropertyInfo piForceOff = null;
        private static bool piForceOffTried = false;

        private static PropertyInfo ForceOffProp()
        {
            if (piForceOffTried) return piForceOff;
            piForceOffTried = true;
            try
            {
                piForceOff = typeof(Renderer).GetProperty("forceRenderingOff",
                    BindingFlags.Public | BindingFlags.Instance);
            }
            catch (Exception) { piForceOff = null; }
            return piForceOff;
        }

        private static void SetRenderVisible(Renderer rd, bool visible)
        {
            if (rd == null) return;
            try
            {
                PropertyInfo p = ForceOffProp();
                if (p != null) { p.SetValue(rd, !visible, null); return; }
            }
            catch (Exception) { }
            // 极老版本没有 forceRenderingOff 才走这条
            try { if (rd.enabled != visible) rd.enabled = visible; }
            catch (Exception) { }
        }

        private void CacheSelfRenderers()
        {
            // 换目标时先把上一只的"别画"标记清掉，否则它会被永久隐藏
            RestoreSelfRenderers();
            selfRenderers.Clear();
            try
            {
                if (target == null) return;
                Renderer[] rs = target.GetComponentsInChildren<Renderer>(true);
                if (rs == null) return;
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null) continue;
                    selfRenderers.Add(rs[i]);
                }
            }
            catch (Exception) { }
        }

        private void RestoreSelfRenderers()
        {
            for (int i = 0; i < selfRenderers.Count; i++)
            {
                if (selfRenderers[i] == null) continue;
                try
                {
                    PropertyInfo p = ForceOffProp();
                    if (p != null) p.SetValue(selfRenderers[i], false, null);
                }
                catch (Exception) { }
            }
            selfRenderers.Clear();

        }






        // ================= 隐形 / 幽灵（v9.16：只伪造上报坐标，身体不动） =================
        // 上一版（v9.13）把身体搬到飞船下方 150 米，代价是**身体不在门口，进不了设施**，
        // 而且"拦位置上报"只是让模型停在最后上报的位置 —— 队友照样看得见你站在那儿。
        //
        // 现在改成唯一正确的那条路：**身体不动，只把上报的坐标换成假的**。
        //   · 本地身体保持真实位置 → 门口能触发、设施能进、东西能捡、怪能踢你（AI 钩子让它们看不见你）
        //   · UpdatePlayerPositionRpc(Vector3 newPos, ...) 的 newPos 被换成 (0,-5000,0)
        //     → 会这个坐标被广播到所有客户端，你的模型被渲染到地底五千米，谁都看不到
        //   · 不锁输入、不钉身体 → LethalMenu 的飞天/穿墙也恢复正常
        // 依据：`PlayerControllerB.UpdatePlayerPositionRpc(Vector3 newPos, bool inElevator, bool isInShip,
        //        bool exhausted, bool isPlayerGrounded)` 是玩家位置唯一的同步出口（反射核实）。
        private bool hideBody = true;      // 开：上报假坐标（别人看不到模型）；关：只拦上报（模型停在原地）
        private static bool hideBodyStatic = true;   // Harmony 静态回调要用
        private static readonly Vector3 GhostFakePos = new Vector3(0f, -5000f, 0f);

        // 注意：这个"ghostMode"现在只表示"正在上报假坐标"，不再搬身体
        private void SetGhostCombo(bool on)
        {
            ghostWanted = on;
            stealthWanted = on;
            hideBodyStatic = hideBody;

            if (!on)
            {
                ghostMode = false;
                StealthOff();
                status = "隐形 关";
                Debug.Log("[GhostPush] " + status);
                return;
            }

            AuditLethalMenuConflicts(true);
            ghostMode = hideBody;
            status = on
                ? ("隐形 开（" + (hideBody ? "别人看不到你的模型，身体照常走动/进设施" : "只拦上报：队友看你停在原地") + "）")
                : "隐形 关";
            Debug.Log("[GhostPush] " + status);
        }

        private static bool IsLocalPlayerObj(PlayerControllerB p)
        {
            if (p == null) return false;
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.localPlayerController == null) return false;
                return object.ReferenceEquals(p, sor.localPlayerController);
            }
            catch (Exception) { return false; }
        }

        private void FakeLagTick()
        {
            fakeLagTicksStatic = fakeLagTicks;
            if (fakeLagTicks <= 0) return;
            float now = Time.time;
            if (now >= nextLagStartStatic && now >= lagUntilStatic)
            {
                lagUntilStatic = now + fakeLagTicks * 0.05f;          // 1 tick = 50ms
                nextLagStartStatic = lagUntilStatic + 0.45f;          // 卡完留 450ms 正常期
            }
        }

        // ===== v0.11：客机也能"永远残血狂暴"=====
        // IL 证据（<AimGun>d__75.MoveNext）：
        //     if (enemyHP > 1) { if (shellsLoaded == 1) wait 1.3f; else wait 1.75f; }
        //     else               wait 0.5f;            ← 残血快瞄
        // 也就是说"残血前摇短"确实是按 HP 分支的，只是分支在 AimGun（瞄准）里，不在 waitToFireGun。
        // 而 AimGun 是由 AimGunClientRpc 在每个客户端启动的 → 客机可以干预。
        // 做法：协程启动的那一瞬把 HP 临时设成 1（它只在这里读一次 HP），下一帧立刻恢复，
        // 所以只影响"选哪个等待分支"，不影响掉血判定。
        public static bool Pre_AimGun(NutcrackerEnemyAI __instance, Vector3 enemyPos)
        {
            try
            {
                if (__instance == null) return true;
                if (!rageModeStatic) return true;                       // F11 关掉就完全回到原版
                if (fastFireTarget == null || !object.ReferenceEquals(__instance, fastFireTarget)) return true;
                object hp = Get(__instance, "enemyHP");
                if (hp is int && (int)hp > 1)
                {
                    hpFakeOrig = (int)hp;
                    Set(__instance, "enemyHP", 1);
                    hpFakeRestoreAt = Time.time + 0.03f;   // 协程已读过分枝，下一帧还回去
                }
            }
            catch (Exception) { }
            return true;                                    // 放行原协程（逻辑一点不改）
        }

        // v0.13：造假窗口的保险。
        // Pre_AimGun 会把 HP 临时写成 1，虽然只有 ~30ms，但如果这期间正好挨了一下，
        // 本地 HitEnemy 会按 1 扣血 → 直接死。这里在受击前先把真实 HP 还回去，
        // 让这一下按真实血量结算，窗口风险归零。
        public static bool Pre_HitEnemy(NutcrackerEnemyAI __instance)
        {
            try
            {
                if (__instance == null) return true;
                if (fastFireTarget == null || !object.ReferenceEquals(__instance, fastFireTarget)) return true;
                if (hpFakeOrig > 0)
                {
                    Set(__instance, "enemyHP", hpFakeOrig);
                    hpFakeOrig = -1;
                    hpFakeRestoreAt = 0f;
                }
            }
            catch (Exception) { }
            return true;
        }

        // 假卡 prefix：卡住窗口内返回 false = 这一帧不发送位置
        public static bool Pre_FakeLag(PlayerControllerB __instance)
        {
            try
            {
                if (fakeLagTicksStatic <= 0) return true;
                if (stealthOn) return true;                 // 隐形已全程拦，不用叠
                if (!IsLocalPlayerObj(__instance)) return true;
                if (Time.time < lagUntilStatic) return false;
                return true;
            }
            catch (Exception) { return true; }
        }

        // ===== 目标状态行（v9.28）=====
        // 0.25 秒刷一次（反射有开销，不每帧读）。字段都在 EnemyAI 上，之前已核实。
        private void RefreshTargetInfo()
        {
            if (Time.time < nextTargetInfoAt) return;
            nextTargetInfoAt = Time.time + 0.25f;
            try
            {
                if (!attached || target == null) { targetInfoA = "目标：无"; targetInfoB = ""; return; }

                int st = 0; object sv = Get(target, "currentBehaviourStateIndex"); if (sv is int) st = (int)sv;
                int hp = 0; object hv = Get(target, "enemyHP"); if (hv is int) hp = (int)hv;
                bool aiLocal = false; object av = Get(target, "isClientCalculatingAI"); if (av is bool) aiLocal = (bool)av;

                float dist = -1f;
                PlayerControllerB lp = LocalPlayer();
                if (lp != null) dist = Vector3.Distance(lp.transform.position, target.transform.position);

                string shortName = target.GetType().Name.Replace("EnemyAI", "").Replace("Enemy", "").Replace("AI", "");
                targetInfoA = "目标：" + shortName + "  state=" + st + "  HP=" + hp
                            + "  AI=" + (aiLocal ? "本地算" : "服务器算") + "  距离 " + dist.ToString("0") + "m";

                PlayerControllerB tp = Get(target, "targetPlayer") as PlayerControllerB;
                string tgt;
                if (tp != null)
                {
                    string nm = string.IsNullOrEmpty(tp.playerUsername) ? "玩家" : tp.playerUsername;
                    tgt = nm + " @" + Vector3.Distance(tp.transform.position, target.transform.position).ToString("0.0") + "m";
                }
                else tgt = "无";

                float vel = 0f; bool stopped = false;
                NavMeshAgent na = Get(target, "agent") as NavMeshAgent;
                if (na != null) { vel = na.velocity.magnitude; stopped = na.isStopped; }

                float stun = 0f; object stv = Get(target, "stunNormalizedTimer"); if (stv is float) stun = (float)stv;

                targetInfoB = "去向：找 " + tgt + "   vel=" + vel.ToString("0.0")
                            + "   停=" + (stopped ? "是" : "否") + "   眩晕=" + stun.ToString("0.0") + "s";

                // 附近玩家（踢人范围判定用的就是这份数据，一眼看出"范围内到底有没有人"）
                PlayerControllerB near = null;
                float nd = 999f;
                int aliveCnt = 0;
                StartOfRound sor2 = StartOfRound.Instance;
                if (sor2 != null && sor2.allPlayerScripts != null)
                {
                    for (int i = 0; i < sor2.allPlayerScripts.Length; i++)
                    {
                        PlayerControllerB p = sor2.allPlayerScripts[i];
                        if (p == null || p.isPlayerDead) continue;
                        aliveCnt++;
                        if (lp != null && p == lp) continue;
                        float d2 = Vector3.Distance(p.transform.position, target.transform.position);
                        if (d2 < nd) { nd = d2; near = p; }
                    }
                }
                targetInfoC = "附近：" + (near != null
                    ? ((string.IsNullOrEmpty(near.playerUsername) ? "玩家" : near.playerUsername) + " " + nd.ToString("0.0") + "m")
                    : "无其他玩家")
                    + "   活跃 " + aliveCnt + " 人";
            }
            catch (Exception) { }
        }

        // ===== 配置持久化（v9.28，PlayerPrefs，不依赖 BepInEx 引用）=====
        private void LoadCfg()
        {
            try
            {
                speedIdx = Mathf.Clamp(PlayerPrefs.GetInt("gp_speedIdx", speedIdx), 0, speedSteps.Length - 1);
                speed = speedSteps[speedIdx];
                fakeLagTicks = Mathf.Clamp(PlayerPrefs.GetInt("gp_fakeLag", fakeLagTicks), 0, 15);
                fakeLagTicksStatic = fakeLagTicks;
                hideBody = PlayerPrefs.GetInt("gp_hideBody", hideBody ? 1 : 0) != 0;
                hideBodyStatic = hideBody;
                monsterStealth = PlayerPrefs.GetInt("gp_monsterStealth", monsterStealth ? 1 : 0) != 0;
                turnSpeed = Mathf.Clamp(PlayerPrefs.GetFloat("gp_turnSpeed", turnSpeed), 120f, 1440f);
                autoDetachOnDeath = PlayerPrefs.GetInt("gp_autoDetach", autoDetachOnDeath ? 1 : 0) != 0;
                rageMode = PlayerPrefs.GetInt("gp_rage", rageMode ? 1 : 0) != 0;
                rageModeStatic = rageMode;
                Debug.Log("[GhostPush] 配置已读取 speed=" + speed.ToString("0.#") + " fakeLag=" + fakeLagTicks + " turn=" + turnSpeed.ToString("0"));
            }
            catch (Exception) { }
        }

        private void SaveCfg()
        {
            try
            {
                PlayerPrefs.SetInt("gp_speedIdx", speedIdx);
                PlayerPrefs.SetInt("gp_fakeLag", fakeLagTicks);
                PlayerPrefs.SetInt("gp_hideBody", hideBody ? 1 : 0);
                PlayerPrefs.SetInt("gp_monsterStealth", monsterStealth ? 1 : 0);
                PlayerPrefs.SetFloat("gp_turnSpeed", turnSpeed);
                PlayerPrefs.SetInt("gp_autoDetach", autoDetachOnDeath ? 1 : 0);
                PlayerPrefs.SetInt("gp_rage", rageMode ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        // 广播空消息把提示顶走（所有人可见）
        private void FloodChat(int count)
        {
            try
            {
                HUDManager hud = HUDManager.Instance;
                if (hud == null) { status = "刷屏失败：HUD 还没加载"; return; }
                int ok = 0;
                for (int i = 0; i < count; i++)
                {
                    string pad = "";
                    for (int k = 0; k <= (i % 6); k++) pad += " ";   // 变长，绕开去重
                    string err = TryCall(hud, "AddTextMessageServerRpc", pad);
                    if (err == null) ok++;
                }
                status = "已广播 " + ok + "/" + count + " 条空消息去顶提示";
                Debug.Log("[GhostPush] " + status);
            }
            catch (Exception e) { status = "刷屏失败 " + e.Message; }
        }

        // 供 Pre_StealthPosition / Pre_StealthPosRpc 用：只给本地玩家、且开着隐形时伪造
        private static bool ShouldFakePos(PlayerControllerB p)
        {
            if (!hideFromPlayers || p == null) return false;
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor != null && sor.localPlayerController != null
                    && !object.ReferenceEquals(p, sor.localPlayerController)) return false;
            }
            catch (Exception) { }
            return true;
        }

        private void GhostTick()
        {
            // v9.16：不再每帧搬身体，这里只剩"隐形时把本地模型藏起来"的兜底（StealthTick 已经在做）。
            // 保留空实现是为了不改 Update 里的调用点，省得到处动。
        }

        // ================= F1 作弊面板（v7.67） =================
        // ================= 无头盔（v7.76） =================
        // LethalMenu 的 NoVisor 实现就是这一行：
        //   GameObject go = GameObject.Find("Systems/Rendering/PlayerHUDHelmetModel/");
        //   go.SetActive(!enabled);
        // 这就是玩家第一人称看到头盔/面罩上下遮挡的来源 —— 不是地形，也不是相机穿墙。
        private GameObject helmetGO = null;

        private void ApplyNoHelmet(bool on)
        {
            try
            {
                if (helmetGO == null)
                    helmetGO = GameObject.Find("Systems/Rendering/PlayerHUDHelmetModel/");

                if (helmetGO == null) return;
                helmetGO.SetActive(!on);
            }
            catch (Exception) { }
        }

        // 本体飞行（不附身时用）：关掉玩家的 CharacterController（不再被重力/碰撞束缚），
        // 只留视角控制，逐帧平移 position。
        // v9.20：本体飞行整段删除。
        // 原因：我们的实现是"禁 CharacterController + 每帧写 transform.position"，
        // LethalMenu 的 NoClip / 飞天 也是同一套（改 position + 开关玩家 collider），
        // 两边同时写会互相覆盖、速度翻倍、关掉时把对方的 CC/collider 状态也改坏。
        // 本体飞天统一用 LethalMenu；我们只保留"被附身的怪"的自由模式（freeMode）。

        private void SetAiChase(bool on)
        {
            aiChase = false;
        }

        private void ToggleGod(bool on)
        {
            godBody = on;
            if (on) EnsureGodHook();
            status = "无敌 " + (on ? "开" : "关");
            if (!on)
            {
                // 关的时候把血量还原成正常值，别留一个 100 的假象
                try
                {
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null) Set(lp, "health", 100);
                }
                catch (Exception) { }
            }
        }

        // 找胡桃夹子的 EnemyType：
        //   ① 场上已经有的胡桃夹子（最可靠，直接读它的 enemyType）
        //   ② 当前关卡的刷怪表里名字带 Nutcracker 的条目
        //   ③ 当前附身的那只
        private EnemyType FindNutcrackerType()
        {
            try
            {
                EnemyAI[] all = GetEnemies(false);
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] == null || !(all[i] is NutcrackerEnemyAI)) continue;
                        EnemyType t = Get(all[i], "enemyType") as EnemyType;
                        if (t != null) return t;
                    }
                }
            }
            catch (Exception) { }

            // v0.7：删掉"从关卡刷怪表找 Nutcracker"那段 —— 字段名写错（实际是 enemySpawnChanceThroughoutDay），
            // 而且它是 AnimationCurve 不是数组，反射永远拿不到。场上没有现成胡桃夹子时直接返回空即可。

            try
            {
                if (target != null) return Get(target, "enemyType") as EnemyType;
            }
            catch (Exception) { }
            return null;
        }

        // 刷怪：照 LethalMenu 的 SpawnEnemy —— RoundManager.SpawnEnemyGameObject(pos, yRot, num, type)。
        // 它没有 [ServerRpc]，只有房主调用才会真正联网生成；客机只在本机冒一个不联网的空壳。
        // v0.19：从面板内联代码抽出来，供新 UI 调用（GhostPushUI.cs 需要）
        private void TeleportBodyToTarget()
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp == null || target == null) return;
                lp.transform.position = target.transform.position;
                bodyAnchor = lp.transform.position;
                bodyAnchorRot = lp.transform.rotation;
                hasAnchorRot = true;
                anchorSet = true;
                status = "本体已传送到怪身边";
                Debug.Log("[GhostPush] " + status);
            }
            catch (Exception) { }
        }

        private void SpawnNutcracker()
        {
            try
            {
                RoundManager rm = RoundManager.Instance;
                if (rm == null) { status = "RoundManager 不可用（还没进关卡？）"; return; }

                EnemyType et = FindNutcrackerType();
                if (et == null) { status = "这一关没有胡桃夹子类型（先刷到一次再来）"; return; }

                // v7.87：没附身时也能刷。之前用 FocusPoint()/virtualPos，这两个只有附身时才有值，
                // 未附身会拿到 (0,0,0) → 怪被刷到地图原点，等于没刷出来。
                Vector3 basePos;
                float baseY;
                Vector3 fwd;

                if (attached && target != null)
                {
                    basePos = FocusPoint();
                    baseY = virtualPos.y;
                    fwd = gameCam != null ? gameCam.transform.forward : target.transform.forward;
                }
                else
                {
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null)
                    {
                        basePos = lp.transform.position;
                        baseY = lp.transform.position.y;
                        fwd = lp.transform.forward;
                    }
                    else if (gameCam != null)
                    {
                        basePos = gameCam.transform.position;
                        baseY = basePos.y;
                        fwd = gameCam.transform.forward;
                    }
                    else { status = "找不到玩家或相机，无法确定刷怪位置"; return; }
                }

                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                Vector3 pos = basePos + fwd.normalized * 3.5f;
                pos.y = baseY;

                rm.SpawnEnemyGameObject(pos, faceYaw, 0, et);
                status = "已请求生成胡桃夹子" + (IsHost() ? "" : "（非房主，可能只在本机）");
                Debug.Log("[GhostPush] " + status);
            }
            catch (Exception e) { status = "刷怪失败 " + e.Message; }
        }

        // v7.81：照 LethalMenu 的 EnemyHandler.SyncEnemyPosition 原样实现 ——
        //   写 transform.position → 调 enemy.SyncPositionToClients()
        // 它就是用这两步实现"传送到选择的玩家"的，说明客户端（owner）调
        // SyncPositionToClients 是**有效**的。这个按钮可以直接验证同步通不通：
        // 客机按一下，队友那边怪应该瞬间出现在你面前。
        private void TeleportEnemyToMe()
        {
            try
            {
                if (target == null) { status = "先附身一只怪"; return; }
                PlayerControllerB lp = LocalPlayer();
                if (lp == null) { status = "找不到本地玩家"; return; }

                // v7.89：必须先确认所有权在自己手上。
                // 反编译 EnemyAI.Update 证实：SyncPositionToClients 是在 **IsOwner** 分支里调的，
                // 也就是说"谁拥有这只怪，谁负责上报位置"。如果我们不是 owner，
                // 真正的 owner（通常是房主）每帧都在广播它自己的位置 —— 我们改了也会被弹回去。
                EnsureMyClientId();
                string ownerNow = OwnerId(target);
                // v7.92：0 是房主的合法 clientId，不能拿 myClientId == 0 当"没拿到 id"。
                // 之前这个条件让房主（我=0、owner=0）永远被判成"所有权不在你手上"，
                // 传送逻辑根本没执行过 —— HUD 上那句 owner=0 我=0 就是它自己招供的。
                if (ownerNow != myClientId.ToString())
                {
                    RequestOwnership();
                    status = "所有权不在你手上（owner=" + ownerNow + " 我=" + myClientId
                             + "），已重新申请，等 1 秒再点一次";
                    return;
                }

                // v7.88：目标点改成"本体正前方 2 米"。
                // 之前用相机位置 + 5 米 —— 相机在怪背后，算出来是"怪的前方"，不是"你面前"，
                // 而且相机跟着怪走，画面会跳到别处，看起来像乱飞。
                // 你要的是"把怪拉到我跟前"，那就以本体为基准。
                Vector3 fwd = lp.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                Vector3 pos = lp.transform.position + fwd.normalized * 2f;
                pos.y = lp.transform.position.y;
                virtualPos = pos;
                if (shadowGO != null) { try { shadowGO.transform.position = pos; } catch (Exception) { } }

                Vector3 before = target.transform.position;
                target.transform.position = pos;

                // 把 NavMeshAgent 也钉到新位置 —— 否则它内部还记着旧坐标，
                // 下一帧计算路径就会把怪"拽回"原来的 NavMesh 点，表现就是"一秒后弹回去"。
                try
                {
                    NavMeshAgent na = Get(target, "agent") as NavMeshAgent;
                    if (na != null)
                    {
                        na.enabled = true;
                        na.Warp(pos);
                        if (!aiChase)
                        {
                            na.isStopped = true;
                            na.updatePosition = false;
                            na.updateRotation = false;
                        }
                    }
                }
                catch (Exception) { }

                if (shadowGO != null) { try { shadowGO.transform.position = pos; } catch (Exception) { } }
                moveVel = Vector3.zero;   // 传送后清掉惯性，别让它在原地滑一下
                lastPos = pos;
                tpFreezeUntil = Time.time + 1.0f;   // v7.88：1 秒内完全不写位置，扛过服务器的一次广播

                // 诊断：SyncPositionToClients 只在 Distance(transform, serverPosition) > 0.05 时才发 RPC。
                // 这里直接把差距打出来 —— 如果是 0.00，说明还是被短路了；正常应该是几米。
                float gap = -1f;
                try
                {
                    object sp = Get(target, "serverPosition");
                    if (sp is Vector3) gap = Vector3.Distance(pos, (Vector3)sp);
                }
                catch (Exception) { }

                Call(target, "SyncPositionToClients");
                Call(target, "SyncPositionToClients");
                Debug.Log("[GhostPush] 传送 前=" + before.ToString("0.0") + " 后=" + pos.ToString("0.0")
                          + " 本体=" + lp.transform.position.ToString("0.0")
                          + " 与serverPosition差=" + gap.ToString("0.00")
                          + "（>0.05 才会广播） owner=" + OwnerId(target) + " 我=" + myClientId);

                status = "已把怪传送到面前并广播（看队友那边动不动）";
                Debug.Log("[GhostPush] " + status);
            }
            catch (Exception e) { status = "传送失败 " + e.Message; }
        }

        private void DrawHack(int id)
        {
            bool scrollOpen = false;
            try
            {
                // v9.18：内容多了，包一层滚动条（上下拖动看全部）
                hackScroll = GUILayout.BeginScrollView(hackScroll, false, true,
                                                       GUILayout.Height(556f), GUILayout.Width(524f));
                scrollOpen = true;
                GUILayout.Label("客机可用（抢权后队友可见）；房主态最稳");

                // 状态总览（不用再去看左上角那一行）
                GUILayout.Space(4f);
                GUILayout.Label("当前：" + (attached
                    ? ("已附身 " + (target != null ? target.GetType().Name : "?") + "（" + moveProfileName + "，"
                       + speed.ToString("0.#") + " 速" + (allowJump ? "" : "，禁跳")
                       + (freeMode ? "，自由飞(F10)" : "") + "）")
                    : "未附身"));
                GUILayout.Label("网络：" + (IsHostCached ? "房主（服务器权威）" : netSync));
                GUILayout.Label("隐形：" + (stealthApplied
                    ? (ghostMode ? "开（上报假坐标，队友看不到模型）" : "开（只拦上报）")
                    : "关")
                    + "    假卡：" + (fakeLagTicks > 0 ? (fakeLagTicks + " tick（" + (fakeLagTicks * 50) + "ms）") : "关"));
                GUILayout.Label("对怪隐身：" + (stealthOn ? "开" : "关") + "    转身速度：" + turnSpeed.ToString("0") + "°/s"
                    + "    胡桃夹子狂暴：" + (rageMode ? "开(F11)" : "关(F11)"));
                RefreshTargetInfo();
                if (attached)
                {
                    GUILayout.Label(targetInfoA);
                    if (targetInfoB.Length > 0) GUILayout.Label(targetInfoB);
                    if (targetInfoC.Length > 0) GUILayout.Label(targetInfoC);
                }
                else GUILayout.Label("目标：无");
                GUILayout.Label("本体：" + (followPlayer ? "跟随怪移动" : "钉在原地") + "    低暴露：" + (lowProfile ? "开" : "关")
                    + "    去雾/亮度：" + brightNames[Mathf.Clamp(brightLevel, 0, brightNames.Length - 1)]);
                GUILayout.Space(4f);

                bool g = GUILayout.Toggle(godBody, Tog(godBody) + "无敌（本体不会被杀死）");
                if (g != godBody) ToggleGod(g);


                GUILayout.Space(6f);
                // v9.00：三套幽灵机制合并成一个"隐形"开关。
                // 打开 = 深度隐身（身体移到船底 40 米 + 相机独立 + AI 三路拦截 + 每 0.2 秒清仇恨）；
                // 关闭 = 全部还原（身体回锚点、相机挂回、刚体恢复、钩子守卫失效）。
                // v9.12：隐形 = 一个开关 + 一个子选项（两套旧实现已合并成同一状态机）
                bool ghost = GUILayout.Toggle(ghostWanted, Tog(ghostWanted) + "隐形（玩家和怪物都看不到我）");
                if (ghost != ghostWanted) SetGhostCombo(ghost);

                bool hb = GUILayout.Toggle(hideBody, "    " + Tog(hideBody) + "上报假坐标（别人看不到你的模型）");
                if (hb != hideBody)
                {
                    hideBody = hb;
                    hideBodyStatic = hb;
                    SaveCfg();
                    if (ghostWanted) SetGhostCombo(true);   // 立即按新选项重新应用
                    status = hb ? "开：上报 (0,-5000,0)，别人看不到你；本地照常走动/进设施"
                                : "关：只拦上报，队友会看到你停在原地";
                    Debug.Log("[GhostPush] " + status);
                }

                bool ms = GUILayout.Toggle(monsterStealth, Tog(monsterStealth) + "附身时对怪隐身（默认开；取消控制即失效）");
                if (ms != monsterStealth)
                {
                    monsterStealth = ms;
                    SaveCfg();
                    status = ms ? "附身时对怪隐身：开（怪看不见你，玩家照常看得见）"
                                : "附身时对怪隐身：关";
                    Debug.Log("[GhostPush] " + status);
                }

                GUILayout.BeginHorizontal();
                GUILayout.Label("  怪物转身速度 " + turnSpeed.ToString("0") + "°/s");
                if (GUILayout.Button("-", GUILayout.Width(26f))) { turnSpeed = Mathf.Clamp(turnSpeed - 60f, 120f, 1440f); SaveCfg(); }
                if (GUILayout.Button("+", GUILayout.Width(26f))) { turnSpeed = Mathf.Clamp(turnSpeed + 60f, 120f, 1440f); SaveCfg(); }
                GUILayout.EndHorizontal();

                if (ghostWanted)
                {
                    if (ghostMode)
                    {
                        GUILayout.Label("  已开：上报假坐标，队友看不到你的模型");
                        GUILayout.Label("  身体照常走动：能进设施、能捡东西（输入不再被锁）");
                    }
                    else
                    {
                        GUILayout.Label("  Stealth：身体留在原地不动，别人看你像挂机");
                        GUILayout.Label("  AI 无视 + 位置上报已拦截（零位移，不会暴毙）");
                    }
                }

                bool ad = GUILayout.Toggle(autoDetachOnDeath, Tog(autoDetachOnDeath) + "死亡自动退出附身（观战视角正常）");
                if (ad != autoDetachOnDeath)
                {
                    autoDetachOnDeath = ad;
                    SaveCfg();
                    status = ad ? "死亡时自动退出附身" : "死亡时继续控制怪（观战视角会被接管）";
                    Debug.Log("[GhostPush] " + status);
                }

                GUILayout.Space(6f);
                bool ak = GUILayout.Toggle(autoBlacklist, Tog(autoBlacklist) + "自动拉黑（被踢后记录房主，下次进房提示）");
                if (ak != autoBlacklist)
                {
                    autoBlacklist = ak;
                    status = ak ? "自动拉黑 开" : "自动拉黑 关";
                }

                GUILayout.Space(6f);
                GUILayout.Space(6f);
                GUILayout.Label("生成目标：胡桃夹子（Nutcracker）");
                if (GUILayout.Button("在准星前 3.5 米刷一只胡桃夹子"))
                    SpawnNutcracker();

                if (GUILayout.Button("把怪传送到我面前（验证同步）"))
                    TeleportEnemyToMe();

                if (GUILayout.Button("把本体传送到怪的位置"))
                    TeleportBodyToTarget();

                // ===== 假卡 FakeLag =====
                GUILayout.Space(8f);
                GUILayout.Label("—— 假卡 FakeLag（位置卡住再瞬间补发）——");
                bool fl = GUILayout.Toggle(fakeLagTicks > 0, Tog(fakeLagTicks > 0) + "开启假卡（仅未开隐形时生效）");
                if (fl != (fakeLagTicks > 0))
                {
                    fakeLagTicks = fl ? 5 : 0;
                    fakeLagTicksStatic = fakeLagTicks;
                    SaveCfg();
                    status = fl ? ("假卡 开：" + fakeLagTicks + " tick（" + (fakeLagTicks * 50) + "ms）")
                                : "假卡 关";
                    Debug.Log("[GhostPush] " + status);
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label("  卡住时长 " + fakeLagTicks + " tick ＝ " + (fakeLagTicks * 50) + "ms（1~15）");
                if (GUILayout.Button("-", GUILayout.Width(26f)))
                {
                    fakeLagTicks = Mathf.Clamp(fakeLagTicks - 1, 0, 15);
                    fakeLagTicksStatic = fakeLagTicks;
                    SaveCfg();
                }
                if (GUILayout.Button("+", GUILayout.Width(26f)))
                {
                    fakeLagTicks = Mathf.Clamp(fakeLagTicks + 1, 0, 15);
                    fakeLagTicksStatic = fakeLagTicks;
                    SaveCfg();
                }
                GUILayout.EndHorizontal();

                // ===== 聊天 / 进房提示 =====
                GUILayout.Space(8f);
                GUILayout.Label("—— 聊天 / 进房提示 ——");
                if (GUILayout.Button("刷屏顶掉提示（广播，所有人可见）"))
                    FloodChat(8);

                GUILayout.Space(8f);
                if (GUILayout.Button("关闭面板")) showHack = false;
            }
            catch (Exception) { }
            if (scrollOpen) { try { GUILayout.EndScrollView(); } catch (Exception) { } }
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }

        // ================= 移动权档位（v9.11） =================
        // 只为"我控移动、AI 干别的"服务：这里只决定三件事
        //   ① 影子胶囊多大（能不能过门 / 会不会卡头）
        //   ② 允不允许跳
        //   ③ 要不要回填 agent.velocity（影响脚步与走路动画）
        // 任何"替 AI 决策"的东西都不放进来（朝向、目标、攻击一律不碰）。
        private void ApplyMoveProfile(EnemyAI e)
        {
            moveProfileName = "默认";
            ccRadiusOverride = -1f;
            ccHeightOverride = -1f;
            allowJump = true;
            backfillVelocity = false;
            agentSpeedRef = 0f;
            lastPushedValid = false;

            try
            {
                NavMeshAgent na = Get(e, "agent") as NavMeshAgent;
                if (na != null) agentSpeedRef = na.speed;
            }
            catch (Exception) { }

            string n = e != null ? e.GetType().Name : "";
            try
            {
                if (n == "MaskedPlayerEnemy")
                {
                    // 伪人：人形 1.8 米，用玩家级胶囊；看向靠 lookRig 骨骼约束，速度由位置差自算
                    moveProfileName = "伪人";
                    ccRadiusOverride = 0.30f;
                    ccHeightOverride = 1.80f;
                    allowJump = true;
                    backfillVelocity = false;
                }
                else if (n == "NutcrackerEnemyAI")
                {
                    // 胡桃夹子：三米高但胶囊压到 1.55 才过得了门（头穿模可接受）
                    // 躯干/枪的瞄准是 TurnTorsoToTargetDegrees 本地算的，我们绝对不能碰 rotation
                    moveProfileName = "胡桃夹子";
                    ccRadiusOverride = 0.32f;
                    ccHeightOverride = 1.55f;
                    allowJump = true;                         // v0.9：不再禁跳（原本它自己不会跳，但玩家要能跳）
                    backfillVelocity = true;                  // 脚步/动画读 agent.velocity
                }
            }
            catch (Exception) { }

            Debug.Log("[GhostPush] 移动档位=" + moveProfileName
                      + " 胶囊=" + (ccRadiusOverride > 0f ? ccRadiusOverride.ToString("0.00") : "自动")
                      + "/" + (ccHeightOverride > 0f ? ccHeightOverride.ToString("0.00") : "自动")
                      + " 跳跃=" + (allowJump ? "允许" : "禁止")
                      + " 速度回填=" + (backfillVelocity ? "开" : "关")
                      + " agentSpeed=" + agentSpeedRef.ToString("0.0"));
        }

        // ================= 朝向：按 AI 的意图补，而不是按鼠标（v9.11） =================
        // 为什么需要这一段：
        //   FreezeAgent 里把 agent.updateRotation 关了（否则它会和我们的手动位置抢），
        //   而 IL 扫描确认 伪人 / 胡桃夹子 的 Update / DoAIInterval / LateUpdate 里
        //   **都没有** set_rotation / LookAt 之类自己转身体的动作 —— 也就是说身体朝向本来是由
        //   NavMeshAgent 负责的，agent 一冻，身体就只会平移不会转身（横着滑）。
        // 所以这里只做一件事：把 **AI 自己选的目标**（targetPlayer）或 **AI 自己的移动意图**（我们的位移方向）
        // 换算成身体偏航角，按固定角速度转过去。目标永远是 AI 选的，我们只是"代它执行"。
        // 绝对不读鼠标 yaw —— 这是 v9.11 和旧版最本质的区别。
        private void ApplyAiFacing()
        {
            try
            {
                if (target == null) return;
                // 特殊动画/死亡期间不要插手指向，避免打断击杀动画
                object spe = Get(target, "inSpecialAnimation");
                if (spe is bool && (bool)spe) return;
                object dead = Get(target, "isEnemyDead");
                if (dead is bool && (bool)dead) return;

                Vector3 aim;
                bool hasAim = false;

                object tp = Get(target, "targetPlayer");
                PlayerControllerB tpPlayer = tp as PlayerControllerB;
                if (tpPlayer != null)
                {
                    aim = tpPlayer.transform.position;
                    hasAim = true;
                }
                else
                {
                    // 没有目标：如果 AI 给我们看到"有目的地"（巡逻/追点），朝我们实际移动的方向
                    aim = target.transform.position + moveVel;
                    hasAim = moveVel.sqrMagnitude > 0.04f;
                }
                if (!hasAim) return;

                Vector3 d = aim - target.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < 0.04f) return;

                float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float cur = target.transform.eulerAngles.y;
                // 瞄准中直接对准（让 AimGun 协程立刻收敛）；其余时间用可调角速度转
                object aimingO = Get(target, "aimingGun");
                bool aimingNow = aimingO is bool && (bool)aimingO;
                float next = aimingNow ? want
                                       : Mathf.MoveTowardsAngle(cur, want, turnSpeed * Mathf.Min(Time.deltaTime, 0.08f));
                target.transform.rotation = Quaternion.Euler(0f, next, 0f);
            }
            catch (Exception) { }
        }

        // ================= 影子 CharacterController（v7.66） =================
        // 一个隐藏对象，带真正的胶囊碰撞体；我们只给它水平方向，其余交给 Unity 物理。
        private GameObject shadowGO = null;
        private CharacterController shadowCC = null;

        private void CreateShadow()
        {
            DestroyShadow();
            try
            {
                if (target == null) return;
                shadowGO = new GameObject("GhostPushShadow");
                shadowGO.transform.position = target.transform.position;
                shadowGO.transform.rotation = target.transform.rotation;

                shadowCC = shadowGO.AddComponent<CharacterController>();
                // v7.72：碰撞体尺寸按"能过门"来定，而不是按怪的模型大小。
                // 胡桃夹子三米多高，按模型算出来的胶囊必 3 米 —— 任何门洞都过不去。
                // 游戏自己让这些怪走 NavMesh，压根不吃物理碰撞，所以它们能穿门；
                // 我们给了实体胶囊，就只能把胶囊压到玩家级尺寸（1.5 米高 / 0.3 米半径），
                // 让"能不能过"取决于门洞而不是模型高度。头部穿模无所谓，作者也默许。
                float r = ccRadiusOverride > 0f ? ccRadiusOverride : Mathf.Clamp(bodyRadius * 0.55f, 0.28f, 0.32f);
                float h = ccHeightOverride > 0f ? ccHeightOverride : Mathf.Clamp(focusHeight * 1.7f, 1.2f, 1.5f);
                shadowCC.radius = r;
                shadowCC.height = h;
                shadowCC.center = new Vector3(0f, h * 0.5f, 0f);
                shadowCC.stepOffset = 0.45f;
                shadowCC.slopeLimit = 50f;
                // v7.94：skinWidth 0.04 太薄 —— 贴着台阶/地板缝隙时 CC 会反复"陷入-弹出"，
                // 表现就是移动一顿一顿。0.08 是 Unity 推荐的默认值（半径的 ~10%）。
                shadowCC.skinWidth = 0.08f;
                shadowCC.minMoveDistance = 0.001f;   // 0 会让极小的位移也触发一次碰撞求解，抖

                // 关键：影子正好生成在怪的身体里，不忽略它自己的碰撞体就会被顶住动不了
                Collider[] own = target.GetComponentsInChildren<Collider>(true);
                if (own != null)
                {
                    for (int i = 0; i < own.Length; i++)
                    {
                        if (own[i] == null) continue;
                        try { Physics.IgnoreCollision(shadowCC, own[i], true); } catch (Exception) { }
                    }
                }

                nextPlayerNoPush = 0f;
                RefreshPlayerNoPush();

                Debug.Log("[GhostPush] 影子控制器 半径=" + r.ToString("0.00")
                          + " 高=" + h.ToString("0.00") + " 忽略自身碰撞体 " + (own == null ? 0 : own.Length));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GhostPush] 影子控制器创建失败，退回手写运动学: " + e.Message);
                shadowCC = null;
            }
        }

        // v7.77：影子胶囊忽略所有玩家的碰撞体 —— 控制怪物时可以穿过玩家模型。
        // 玩家会进出/复活，所以每 2 秒重刷一次（IgnoreCollision 是幂等的）。
        private float nextPlayerNoPush = 0f;

        private void RefreshPlayerNoPush()
        {
            if (shadowCC == null) return;
            if (Time.time < nextPlayerNoPush) return;
            nextPlayerNoPush = Time.time + 2f;
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.allPlayerScripts == null) return;
                int n = 0;
                for (int i = 0; i < sor.allPlayerScripts.Length; i++)
                {
                    PlayerControllerB p = sor.allPlayerScripts[i];
                    if (p == null) continue;
                    Collider[] cs = p.GetComponentsInChildren<Collider>(true);
                    if (cs == null) continue;
                    for (int j = 0; j < cs.Length; j++)
                    {
                        if (cs[j] == null) continue;
                        try { Physics.IgnoreCollision(shadowCC, cs[j], true); n++; }
                        catch (Exception) { }
                    }
                }
            }
            catch (Exception) { }
        }

        private void DestroyShadow()
        {
            try { if (shadowGO != null) UnityEngine.Object.Destroy(shadowGO); } catch (Exception) { }
            shadowGO = null;
            shadowCC = null;
        }

        private void SelfModelTick()
        {
            if (selfRenderers.Count == 0)
            {
                if (hideMode != 0) CacheSelfRenderers();
                return;
            }
            if (Time.time < nextSelfModel) return;
            nextSelfModel = Time.time + 0.03f;

            Camera cam = gameCam != null ? gameCam : myCam;

            if (hideMode == 0)
            {
                for (int i = 0; i < selfRenderers.Count; i++) SetRenderVisible(selfRenderers[i], true);
                return;
            }
            if (hideMode == 2)
            {
                for (int i = 0; i < selfRenderers.Count; i++) SetRenderVisible(selfRenderers[i], false);
                return;
            }

            // 贴脸隐藏：只有相机真的快钻进模型才隐藏。
            if (cam == null) return;
            float d;
            try { d = Vector3.Distance(cam.transform.position, FocusPoint()); }
            catch (Exception) { return; }

            bool show = d > Mathf.Clamp(bodyRadius * 0.9f, 1.2f, 2.0f);
            if (camFP || !thirdPerson) show = false;

            // 逐部件：满足任意一条就单独藏这个部件（身体其余部分照常显示）
            //   a) 相机离它 1.2 米以内           —— 贴脸
            //   b) 它挡在"相机→焦点"这条线的前 2 米内 —— 帽子/面具/枪管横在眼前
            // 之前只有 a 且阈值 0.5 米，帽子、面具这种挂在头部的部件经常刚好卡在 0.6~1.5 米，
            // 于是就"挡住了但没触发隐藏"。
            Vector3 cp;
            try { cp = cam.transform.position; } catch (Exception) { cp = Vector3.zero; }
            Vector3 fp2 = FocusPoint();
            Vector3 vv = fp2 - cp;
            float len = vv.magnitude;
            Ray viewRay = len > 0.05f ? new Ray(cp, vv / len) : new Ray(cp, Vector3.forward);

            for (int i = 0; i < selfRenderers.Count; i++)
            {
                Renderer r = selfRenderers[i];
                if (r == null) continue;
                bool keep = show;
                if (keep)
                {
                    try
                    {
                        if (r.bounds.SqrDistance(cp) < 1.44f) keep = false;   // 1.2 米以内
                        else
                        {
                            float enter;
                            if (len > 0.05f && r.bounds.IntersectRay(viewRay, out enter) && enter < 2.0f)
                                keep = false;                                  // 挡住近处视线
                        }
                    }
                    catch (Exception) { }
                }
                SetRenderVisible(r, keep);
            }
        }

        // ================= 无头盔 / 面罩（v7.15） =================
        // LethalMenu 菜单里那个"无头盔"其实是 VisualsTab.NoVisor —— 游戏的 localVisor：
        // HUDManager 上那层贴在镜头前的护目镜/面罩模型。它挂在 HUD 上，不跟相机走，
        // 所以附身以后它照样糊在屏幕四周，第一人称尤其挡视线。
        // 附身时直接把它 SetActive(false)，退出还原。
        private GameObject visorGo = null;
        private bool visorHidden = false;
        private bool visorHackTried = false;   // 是否已尝试走 LethalMenu 的 NoVisor
        private bool visorHackOk = false;      // LethalMenu 那条路是否可用
        private bool visorWeOpened = false;    // 是不是我们打开的（原本是关的）

        // 优先按全名从 LethalMenu 程序集取（避免撞上别的同名类型）
        private static Type FindLethalMenuType(string simple)
        {
            Type t = null;
            try { t = Type.GetType("LethalMenu." + simple + ", LethalMenu"); }
            catch (Exception) { }
            if (t == null) t = FindTypeByName(simple);
            return t;
        }

        // 走 LethalMenu 自己的开关：LethalMenu.Hack.NoVisor + HackExtensions.SetToggle / IsEnabled
        // （菜单里「无头盔」那一项就是这个 Hack 值）
        private static bool SetHackToggle(string hackName, bool on, out bool prev)
        {
            prev = false;
            try
            {
                Type tHack = FindLethalMenuType("Hack");
                if (tHack == null || !tHack.IsEnum) return false;

                object val;
                try { val = Enum.Parse(tHack, hackName); }
                catch (Exception) { return false; }

                prev = HackEnabled(tHack, val);

                Type tExt = FindLethalMenuType("HackExtensions");
                if (tExt == null) return false;

                MethodInfo setT = null;
                MethodInfo[] ms = tExt.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name != "SetToggle") continue;
                    ParameterInfo[] ps = ms[i].GetParameters();
                    if (ps.Length >= 2 && ps[0].ParameterType == tHack && ps[1].ParameterType == typeof(bool))
                    {
                        setT = ms[i];
                        break;
                    }
                }
                if (setT == null) return false;

                ParameterInfo[] pp = setT.GetParameters();
                object[] a = new object[pp.Length];
                a[0] = val;
                a[1] = on;
                for (int i = 2; i < pp.Length; i++) a[i] = Type.Missing;
                setT.Invoke(null, a);
                return true;
            }
            catch (Exception) { return false; }
        }

        // ================= 与 LethalMenu 的冲突自检（v9.14） =================
        // 依据：反编译 LethalMenu.dll（_analysis/LethalMenuAudit5.txt）
        //   EnemyControl  → 每帧抢敌人的所有权 + SyncPositionToClients，和我们的控怪抢同一只
        //   Freecam       → CameraManager.set_ActiveCamera，和我们的相机接管抢
        //   Invisibility  → patch 的正是 PlayerControllerB.UpdatePlayerPositionServerRpc，和我们的隐身同目标
        //   GhostMode     → 它自己的幽灵模式（同样是挪身体 + 拦上报）
        // 这四个同时开没有意义，只会互相盖。其余（GodMode / ESP / UnlimitedStamina / UnlimitedBattery /
        // Movement / NoClip / ThroughWalls）不抢我们改的成员，可以叠加。
        private static readonly string[] LmRisky = new string[] { "EnemyControl", "Freecam", "Invisibility", "GhostMode" };

        private void AuditLethalMenuConflicts(bool force)
        {
            if (!force && Time.time < nextLmAudit) return;
            nextLmAudit = Time.time + 5f;
            string warn = "";
            string hint = "";
            try
            {
                Type tHack = FindLethalMenuType("Hack");
                if (tHack == null || !tHack.IsEnum) { lmWarn = ""; return; }

                List<string> on = new List<string>();
                for (int i = 0; i < LmRisky.Length; i++)
                {
                    object val;
                    try { val = Enum.Parse(tHack, LmRisky[i]); }
                    catch (Exception) { continue; }
                    bool en = false;
                    try { en = HackEnabled(tHack, val); } catch (Exception) { }
                    if (en) on.Add(LmRisky[i]);
                }
                if (on.Count > 0) warn = "⚠ LethalMenu 同时开着：" + string.Join("/", on.ToArray()) + "（会和我们抢，建议关）";

                // 软提示：NoClip / Movement 不冲突，但 GhostPush 锁着本体输入时它们推不动本体
                if (attached || ghostMode)
                {
                    string[] soft = new string[] { "NoClip", "Movement" };
                    List<string> softOn = new List<string>();
                    for (int i = 0; i < soft.Length; i++)
                    {
                        object sv;
                        try { sv = Enum.Parse(tHack, soft[i]); } catch (Exception) { continue; }
                        bool en = false;
                        try { en = HackEnabled(tHack, sv); } catch (Exception) { }
                        if (en) softOn.Add(soft[i]);
                    }
                    if (softOn.Count > 0)
                        hint = "（" + string.Join("/", softOn.ToArray()) + " 推不动本体：输入已由 GhostPush 接管，用 WASD 自由飞）";
                }
            }
            catch (Exception) { }

            if (warn != lmWarn)
            {
                lmWarn = warn;
                if (warn.Length > 0) Debug.LogWarning("[GhostPush] " + warn);
            }
            lmHint = hint;
        }

        private static bool HackEnabled(Type tHack, object val)
        {
            try
            {
                Type tExt = FindLethalMenuType("HackExtensions");
                if (tExt == null) return false;
                MethodInfo[] ms = tExt.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name != "IsEnabled") continue;
                    ParameterInfo[] ps = ms[i].GetParameters();
                    if (ps.Length != 1 || ps[0].ParameterType != tHack) continue;
                    object r = ms[i].Invoke(null, new object[] { val });
                    return (r is bool) && (bool)r;
                }
            }
            catch (Exception) { }
            return false;
        }

        private static GameObject AsGo(object o)
        {
            GameObject g = o as GameObject;
            if (g != null) return g;
            Component c = o as Component;
            if (c != null) return c.gameObject;
            return null;
        }

        private GameObject FindVisor()
        {
            try
            {
                Type hm = FindTypeByName("HUDManager");
                if (hm != null)
                {
                    PropertyInfo pi = hm.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                    object inst = pi != null ? pi.GetValue(null, null) : null;
                    if (inst != null)
                    {
                        GameObject g = AsGo(Get(inst, "localVisor"));
                        if (g != null) return g;

                        Component hmc = inst as Component;
                        if (hmc != null)
                        {
                            Transform[] all = hmc.GetComponentsInChildren<Transform>(true);
                            for (int i = 0; i < all.Length; i++)
                            {
                                if (all[i] == null) continue;
                                if (all[i].gameObject.name.ToLowerInvariant().Contains("visor"))
                                    return all[i].gameObject;
                            }
                        }
                    }
                }

                // 兜底：本地玩家子树里名字带 visor 的
                PlayerControllerB lp = LocalPlayer();
                if (lp != null)
                {
                    Transform[] all = lp.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] == null) continue;
                        if (all[i].gameObject.name.ToLowerInvariant().Contains("visor"))
                            return all[i].gameObject;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        private void SetVisorHidden(bool hide)
        {
            try
            {
                if (hide)
                {
                    // 优先：直接用 LethalMenu 自己的「无头盔」(Hack.NoVisor)，
                    // 它内部怎么处理（patch / 每帧刷新）由它负责，我们只是替用户点一下开关。
                    if (!visorHackTried)
                    {
                        visorHackTried = true;
                        bool prev;
                        if (SetHackToggle("NoVisor", true, out prev))
                        {
                            visorHackOk = true;
                            visorWeOpened = !prev;
                            Debug.Log("[GhostPush] 已启用 LethalMenu NoVisor（菜单里原本=" + (prev ? "开" : "关") + "）");
                        }
                        else
                        {
                            Debug.LogWarning("[GhostPush] 调不到 LethalMenu NoVisor，改用直接隐藏 localVisor");
                        }
                    }
                    else if (visorHackOk)
                    {
                        bool dummy;
                        SetHackToggle("NoVisor", true, out dummy);   // 游戏重载关卡后保证还是开的
                    }

                    if (visorHackOk) return;

                    // 兜底：自己把 localVisor 关掉
                    if (visorGo == null) visorGo = FindVisor();
                    if (visorGo == null) return;
                    if (visorGo.activeSelf)
                    {
                        visorGo.SetActive(false);
                        visorHidden = true;
                        Debug.Log("[GhostPush] 已隐藏面罩(visor): " + visorGo.name);
                    }
                }
                else
                {
                    if (visorHackOk)
                    {
                        // 只有"本来是关的"才关回去，尊重用户自己在菜单里的设置
                        if (visorWeOpened)
                        {
                            bool dummy;
                            SetHackToggle("NoVisor", false, out dummy);
                        }
                        visorHackOk = false;
                        visorHackTried = false;
                        visorWeOpened = false;
                    }

                    if (visorGo != null && visorHidden) visorGo.SetActive(true);
                    visorHidden = false;
                    visorGo = null;
                }
            }
            catch (Exception) { }
        }

        // ================= 相机附近别让别的怪糊住镜头（v7.17） =================
        // 相机的碰撞检测已经不把怪算成障碍（这样镜头不会被推近、不会跳一称），
        // 代价是别的怪贴到镜头前会挡住画面。这里补一手：相机 2.4 米内的怪直接不画。
        private readonly Dictionary<EnemyAI, Renderer[]> nearRenderers = new Dictionary<EnemyAI, Renderer[]>();
        private readonly Dictionary<EnemyAI, bool> nearState = new Dictionary<EnemyAI, bool>();
        // 所有怪的碰撞体集合（每秒重建一次）。相机的遮挡判定直接查这张表，
        // 不再依赖"碰撞体是否挂在 EnemyAI 层级下"这种脆弱假设。
        private readonly HashSet<Collider> enemyCols = new HashSet<Collider>();
        private float nextNearHide = 0f;

        private void CameraClearTick()
        {
            if (Time.time < nextNearHide) return;
            nextNearHide = Time.time + 0.1f;
            try
            {
                Camera cam = gameCam != null ? gameCam : myCam;
                if (cam == null) return;
                Vector3 cp = cam.transform.position;
                EnemyAI[] all = GetEnemies(false);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    EnemyAI e = all[i];
                    if (e == null) continue;
                    if (target != null && e == target) continue;   // 自己那只交给自模逻辑
                    float d = Vector3.Distance(cp, e.transform.position);
                    bool hide = d < 2.4f;
                    bool prev;
                    if (nearState.TryGetValue(e, out prev) && prev == hide) continue;   // 没变就别写属性
                    nearState[e] = hide;
                    SetNearHidden(e, hide);
                }
            }
            catch (Exception) { }
        }

        private void SetNearHidden(EnemyAI e, bool hide)
        {
            try
            {
                Renderer[] rs;
                if (!nearRenderers.TryGetValue(e, out rs) || rs == null || rs.Length == 0)
                {
                    rs = e.GetComponentsInChildren<Renderer>(true);
                    nearRenderers[e] = rs;
                }
                if (rs == null) return;
                for (int i = 0; i < rs.Length; i++) SetRenderVisible(rs[i], !hide);
            }
            catch (Exception) { }
        }

        private void RestoreNearHidden()
        {
            try
            {
                foreach (KeyValuePair<EnemyAI, Renderer[]> kv in nearRenderers)
                {
                    if (kv.Value == null) continue;
                    for (int i = 0; i < kv.Value.Length; i++) SetRenderVisible(kv.Value[i], true);
                }
            }
            catch (Exception) { }
            nearRenderers.Clear();
            nearState.Clear();
        }

        // ================= 客机同步（v7.5） =================
        // 房主：本来就写服务器自己的 transform，什么都不用做。
        // 客机：先抢这只怪的所有权（ChangeEnemyOwnerServerRpc），
        //       之后每 50ms 把虚拟坐标通过 UpdateEnemyPositionRpc 交给服主端。
        //       —— 这两个都是游戏自己做联机同步用的接口，房主收到的是"怪物移动数据"，
        //       和正常玩家操控怪物时发的东西没有区别。
        private static string TryCall(object o, string name, params object[] args)
        {
            try
            {
                MethodInfo mi = M(o.GetType(), name, args == null ? 0 : args.Length);
                if (mi == null) return "缺方法 " + name;
                mi.Invoke(o, args);
                return null;
            }
            catch (Exception e)
            {
                Exception inner = e;
                if (e is TargetInvocationException && e.InnerException != null) inner = e.InnerException;
                return inner.GetType().Name + ": " + inner.Message;
            }
        }

        // 找 NetworkObject：先看自己身上，再沿父链找（有些 prefab 把它挂在父物体上）
        private static Component FindNetworkObject(Component c)
        {
            try
            {
                if (c == null) return null;
                Component[] cs = c.GetComponents<Component>();
                for (int i = 0; i < cs.Length; i++)
                {
                    if (cs[i] == null) continue;
                    if (cs[i].GetType().Name == "NetworkObject") return cs[i];
                }
                Transform p = c.transform.parent;
                int guard = 0;
                while (p != null && guard++ < 6)
                {
                    Component[] ps = p.GetComponents<Component>();
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (ps[i] == null) continue;
                        if (ps[i].GetType().Name == "NetworkObject") return ps[i];
                    }
                    p = p.parent;
                }
            }
            catch (Exception) { }
            return null;
        }

        private string OwnerId(EnemyAI e)
        {
            try
            {
                if (e == null) return "?";
                Component no = FindNetworkObject(e);
                if (no == null) return "无NetworkObject";
                PropertyInfo p = no.GetType().GetProperty("OwnerClientId", BF);
                if (p != null)
                {
                    object v = p.GetValue(no, null);
                    if (v != null) return v.ToString();
                }
            }
            catch (Exception) { }
            return "?";
        }

        // 读一次自己的 clientId（NetworkManager.Singleton.LocalClientId）
        private void EnsureMyClientId()
        {
            if (clientIdOk) return;
            try
            {
                Type nmT = Type.GetType("Unity.Netcode.NetworkManager, Unity.Netcode.Runtime");
                if (nmT == null) return;
                PropertyInfo ps = nmT.GetProperty("Singleton", BindingFlags.Public | BindingFlags.Static);
                object nm = ps != null ? ps.GetValue(null, null) : null;
                object lid = nm != null ? Get(nm, "LocalClientId") : null;
                if (lid is ulong)
                {
                    myClientId = (ulong)lid;
                    clientIdOk = true;
                }
                else if (lid is int)
                {
                    int v = (int)lid;
                    if (v >= 0) { myClientId = (ulong)v; clientIdOk = true; }
                }
            }
            catch (Exception) { }
        }

        private void RequestOwnership()
        {
            nextOwnerTry = Time.time + 0.05f;
            // v7.95：20Hz。日志显示服务器会周期性把 owner 收回 0，得压住
            if (Time.time < releaseGuardUntil) return;   // v9.28：刚放手的怪先让 AI 接管
            try
            {
                if (lowProfile)
                {
                    ownerState = "低暴露：不抢权";
                    return;
                }
                EnsureMyClientId();

                if (target == null) return;
                if (!clientIdOk)
                {
                    netSync = "拿不到自己的 clientId";
                    return;
                }

                string before = OwnerId(target);
                if (before == myClientId.ToString())
                {
                    ownerState = "已归我";
                    return;
                }

                string err = TryCall(target, "ChangeEnemyOwnerServerRpc", myClientId);
                string prev = ownerState;
                if (err == null) ownerState = "已申请";
                else ownerState = "被拒(" + err + ")";
                if (ownerState != prev)
                    Debug.Log("[GhostPush] 抢所有权 owner=" + before + " → 我=" + myClientId + "  " + ownerState);
            }
            catch (Exception e) { ownerState = "异常 " + e.Message; }
        }

        // 8 键：立刻抢这只怪的所有权，0.8 秒后回报结果
        private void ForceTakeOwnership()
        {
            try
            {
                if (target == null) { status = "先附身一只怪"; return; }
                ownerCheckBefore = OwnerId(target);
                nextOwnerTry = 0f;
                RequestOwnership();
                ownerCheckAt = Time.time + 0.8f;
                status = "已请求所有权（原 owner=" + ownerCheckBefore + " 我=" + myClientId + "）";
                Debug.Log("[GhostPush] " + status);
            }
            catch (Exception) { }
        }

        // 9 键：低暴露模式。把"服务器能看出异常"的几项一次掐掉：
        //   本体不跟随（玩家瞬移是房主端最容易抓的特征）
        //   移速锁 7 且禁用 Shift 加速（超速判定）
        //   关闭穿墙（穿过碰撞体在服务器端是 teleport）
        //   不主动抢所有权（ChangeEnemyOwnerServerRpc 的调用方异常）
        //   非所有者时不发朝向 RPC（服务器会记录"非 owner 调了 RPC"）
        // 打开后剩下来的东西，服务器视角和"游戏把这只怪分给了你"完全一样。
        private void ApplyLowProfile()
        {
            if (lowProfile)
            {
                followPlayer = false;
                status = "低暴露 开（只锁本体跟随 + 不抢权 + 非owner不发朝向；飞行/穿墙/移速照旧）";
            }
            else
            {
                status = "低暴露 关（本体也会跟随，风险自负）";
            }
            Debug.Log("[GhostPush] " + status);
        }

        // 附身后自动打三条网络诊断（每 4 秒一条，共 3 条），用来确认位置到底走哪条同步通道：
        //   NetworkObject 在不在自己身上 / NetworkTransform 有没有、IsOwner 是什么 /
        //   serverPosition 与本机 transform 差多少 / EnemyAI 是否被"客户端算 AI"关掉
        private float nextDiagAt = 0f;
        private int diagCount = 0;

        // ================= 全抢所有权（v7.61） =================
        // 接口层面只有一条路：ChangeEnemyOwnerServerRpc(clientId)（RequireOwnership = false）。
        // NGO 的所有权变更入口只有 NetworkObject.ChangeOwnership，而它必须由服务器执行，
        // 所以客户端能做的"最多"就是把这条 RPC 对每一只怪都调一遍 —— 剩下的看服务器拒不拒。
        private void StartGrabAll()
        {
            grabQueue.Clear();
            EnemyAI[] all = GetEnemies(false);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null) grabQueue.Add(all[i]);
            }
            grabTotal = grabQueue.Count;
            nextGrabAt = 0f;
            grabCheckAt = 0f;

            huntList.Clear();
            for (int i = 0; i < grabQueue.Count; i++) huntList.Add(grabQueue[i]);   // 保权目标
            nextHuntAt = 0f;
            status = grabTotal > 0 ? ("开始抢所有权：共 " + grabTotal + " 只") : "附近没有可抢的怪";
            Debug.Log("[GhostPush] " + status);
        }

        private void GrabAllTick()
        {
            try
            {
                if (grabQueue.Count > 0)
                {
                    if (Time.time < nextGrabAt) return;
                    nextGrabAt = Time.time + 0.06f;   // v8.03：0.12 → 0.06，7 只怪从 0.84 秒缩到 0.42 秒

                    EnemyAI e = grabQueue[0];
                    grabQueue.RemoveAt(0);
                    if (e == null) return;

                    EnsureMyClientId();
                    if (!clientIdOk) { grabQueue.Clear(); return; }
                    TryCall(e, "ChangeEnemyOwnerServerRpc", myClientId);
                    if (grabQueue.Count == 0) grabCheckAt = Time.time + 2f;
                    return;
                }

                if (grabCheckAt > 0f && Time.time >= grabCheckAt)
                {
                    grabCheckAt = 0f;
                    EnemyAI[] all = GetEnemies(false);
                    int mine = 0, total = 0;
                    if (all != null)
                    {
                        for (int i = 0; i < all.Length; i++)
                        {
                            if (all[i] == null) continue;
                            total++;
                            if (OwnerId(all[i]) == myClientId.ToString()) mine++;
                        }
                    }
                    status = "全抢结果 " + mine + "/" + total + " 只归我（发起时 " + grabTotal + " 只）";
                    Debug.Log("[GhostPush] " + status);
                }
            }
            catch (Exception) { }
        }

        // ================= 抢状态实时诊断（v7.62，F11 开） =================
        // 每秒把所有"带枪的怪"的弹药/状态打一行，看清到底是谁在让它们无限开火：
        //   shells    = gun.shellsLoaded（弹仓剩几发）
        //   reload    = 是否正在装弹
        //   sinceFire = 距上次开火的时间（归零说明它一直在开火）
        //   state     = AI 当前行为状态序号
        // 受控那只后面会标 <受控>，方便对比"控没控制"的差别。
        private float nextGunDump = 0f;

        private string gunBriefCache = "-";
        private float nextGunBrief = 0f;

        private string GunBrief()
        {
            if (Time.time < nextGunBrief) return gunBriefCache;
            nextGunBrief = Time.time + 0.25f;
            try
            {
                if (target == null) return "-";
                object gun = Get(target, "gun");
                if (gun == null) return "无";
                object sh = Get(gun, "shellsLoaded");
                object rl = Get(target, "reloadingGun");
                object tf = Get(target, "timeSinceFiringGun");
                gunBriefCache = (sh ?? "?") + "/" + (((rl is bool) && (bool)rl) ? "装" : "就")
                                + "/" + (tf == null ? "?" : ((float)tf).ToString("0.0"));
                return gunBriefCache;
            }
            catch (Exception) { return "?"; }
        }

        // ================= 状态快照文件（v7.63） =================
        // 每 2 秒把当前状况覆盖写到 BepInEx/GhostPush_state.txt，
        // 这样出问题时不用你描述，直接读文件就能看到当时的确切数值。
        private float nextStateWrite = 0f;

        private static string F2(float v) { return v.ToString("0.0"); }

        // CJK 皮肤会盖掉 Toggle 的勾选贴图，光看方块分不出开/关，这里用文字兜底
        private static string Tog(bool on) { return on ? "[开] " : "[关] "; }

        private void WriteStateFile()
        {
            if (Time.time < nextStateWrite) return;
            nextStateWrite = Time.time + 2f;
            try
            {
                string path = Application.dataPath + "/../BepInEx/GhostPush_state.txt";
                string t = "v0.23beta t=" + F2(Time.time) + "\n";

                if (!attached || target == null)
                {
                    t += "attached=0\n";
                }
                else
                {
                    object gun = Get(target, "gun");
                    object sh = gun != null ? Get(gun, "shellsLoaded") : null;
                    object rl = Get(target, "reloadingGun");
                    object tf = Get(target, "timeSinceFiringGun");
                    object st = Get(target, "currentBehaviourStateIndex");
                    object tp = Get(target, "targetPlayer");

                    float distBody = -1f;
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null) distBody = Vector3.Distance(lp.transform.position, target.transform.position);

                    string tpInfo = "无";
                    if (tp is PlayerControllerB)
                    {
                        PlayerControllerB pp = (PlayerControllerB)tp;
                        tpInfo = (string.IsNullOrEmpty(pp.playerUsername) ? "玩家" : pp.playerUsername)
                                 + "@" + F2(Vector3.Distance(pp.transform.position, target.transform.position)) + "m";
                    }

                    Vector3 a = target.transform.position;
                    t += "attached=1 target=" + target.GetType().Name + "#" + target.GetInstanceID() + "\n";
                    t += "owner=" + OwnerId(target) + " me=" + myClientId + " host=" + IsHost() + "\n";
                    t += "profile=" + moveProfileName + " speed=" + F2(speed)
                         + " jump=" + allowJump + " velBackfill=" + backfillVelocity
                         + " agentSpeed=" + F2(agentSpeedRef) + "\n";
                    t += "distBody=" + F2(distBody) + " targetPlayer=" + tpInfo + "\n";
                    t += "gun shells=" + (sh ?? "无") + " reload=" + (rl ?? "?")
                         + " sinceFire=" + (tf ?? "?") + " state=" + (st ?? "?") + "\n";
                    t += "cam=" + F2(camDist) + " face=" + F2(faceYaw) + " yaw=" + F2(yaw)
                         + " follow=" + followPlayer + " low=" + lowProfile + "\n";
                    t += "virtual=" + F2(virtualPos.x) + "," + F2(virtualPos.y) + "," + F2(virtualPos.z)
                         + " actual=" + F2(a.x) + "," + F2(a.y) + "," + F2(a.z) + "\n";
                }

                EnemyAI[] all = GetEnemies(false);
                if (all != null)
                {
                    t += "--- guns ---\n";
                    for (int i = 0; i < all.Length; i++)
                    {
                        EnemyAI e = all[i];
                        if (e == null) continue;
                        object g = Get(e, "gun");
                        if (g == null) continue;
                        object gs = Get(g, "shellsLoaded");
                        object gr = Get(e, "reloadingGun");
                        object gt = Get(e, "timeSinceFiringGun");
                        t += e.GetType().Name + "#" + e.GetInstanceID()
                             + " shells=" + (gs ?? "?")
                             + " reload=" + (gr ?? "?")
                             + " sinceFire=" + (gt ?? "?")
                             + (object.ReferenceEquals(e, target) ? " <受控>" : "")
                             + "\n";
                    }
                }

                File.WriteAllText(path, t);
            }
            catch (Exception) { }
        }

        private void GunStateDump()
        {
            if (!debugNet) return;
            if (Time.time < nextGunDump) return;
            nextGunDump = Time.time + 1f;
            try
            {
                EnemyAI[] all = GetEnemies(false);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    EnemyAI e = all[i];
                    if (e == null) continue;
                    object gun = Get(e, "gun");
                    if (gun == null) continue;

                    object sh = Get(gun, "shellsLoaded");
                    object rl = Get(e, "reloadingGun");
                    object tf = Get(e, "timeSinceFiringGun");
                    object st = Get(e, "currentBehaviourStateIndex");

                    Debug.Log("[GhostPush][枪] " + e.GetType().Name + "#" + e.GetInstanceID()
                              + " shells=" + (sh ?? "?")
                              + " reload=" + (rl ?? "?")
                              + " sinceFire=" + (tf ?? "?")
                              + " state=" + (st ?? "?")
                              + (object.ReferenceEquals(e, target) ? " <受控>" : ""));
                }
            }
            catch (Exception) { }
        }

        // v8.03：保权循环。每 0.2 秒挑最多 3 只"不属于我"的怪补申请一次，
        // 把服务器周期性收回所有权的问题压住。名单来自 5 键全抢。
        private void HuntTick()
        {
            if (huntList.Count == 0) return;
            if (Time.time < releaseGuardUntil) return;   // v9.28：保护期内不抢回
            if (Time.time < nextHuntAt) return;
            nextHuntAt = Time.time + 0.2f;
            try
            {
                if (!clientIdOk) return;
                string me = myClientId.ToString();
                int sent = 0;
                for (int i = 0; i < huntList.Count && sent < 3; i++)
                {
                    EnemyAI e = huntList[i];
                    if (e == null) continue;
                    if (OwnerId(e) == me) continue;
                    TryCall(e, "ChangeEnemyOwnerServerRpc", myClientId);
                    sent++;
                }
            }
            catch (Exception) { }
        }

        private void NetDiagAuto()
        {
            if (target == null || diagCount >= 3) return;
            if (Time.time < nextDiagAt) return;
            nextDiagAt = Time.time + 4f;
            diagCount++;
            try
            {
                EnsureMyClientId();
                Vector3 me = target.transform.position;

                Component no = FindNetworkObject(target);
                string noInfo = "无";
                if (no != null)
                {
                    string own = "?";
                    PropertyInfo p = no.GetType().GetProperty("OwnerClientId", BF);
                    if (p != null) { object vv = p.GetValue(no, null); if (vv != null) own = vv.ToString(); }
                    noInfo = no.gameObject.name + " owner=" + own
                             + (no.transform == target.transform ? " 同物体" : (" 在父级:" + no.transform.name));
                }

                string ntInfo = "无";
                Component[] chain = target.GetComponentsInParent<Component>(true);
                for (int i = 0; i < chain.Length; i++)
                {
                    if (chain[i] == null) continue;
                    if (chain[i].GetType().Name != "NetworkTransform") continue;
                    string isOwn = "?";
                    PropertyInfo po = chain[i].GetType().GetProperty("IsOwner", BF);
                    if (po != null) { object vv = po.GetValue(chain[i], null); if (vv != null) isOwn = vv.ToString(); }
                    ntInfo = chain[i].gameObject.name + " IsOwner=" + isOwn;
                    break;
                }

                object sp = Get(target, "serverPosition");
                string spInfo = "无";
                if (sp is Vector3)
                {
                    Vector3 sv = (Vector3)sp;
                    spInfo = string.Format("({0:0.0},{1:0.0},{2:0.0}) 差{3:0.00}",
                                           sv.x, sv.y, sv.z, Vector3.Distance(sv, me));
                }

                Debug.Log("[GhostPush] 网络诊断#" + diagCount + " 我=" + myClientId
                          + " | NetworkObject: " + noInfo
                          + " | NetworkTransform: " + ntInfo
                          + " | serverPosition=" + spInfo
                          + " | EnemyAI.enabled=" + target.enabled
                          + " | 客户端算AI=" + (Get(target, "isClientCalculatingAI") ?? "?"));
            }
            catch (Exception) { }
        }

        // v9.29：重写。以前"客机同步"是 4 键手动开关（netFollow），关着就不抢权、也不发位置，
        // 但 PushEnemy 的位置同步又依赖所有权 —— 等于默认状态下客机控怪别人根本看不见。
        // 现在没有开关：只要附身就持续保权（20Hz），位置由 PushEnemy 走 owner 通道发出去。
        private void NetFollowTick()
        {
            try
            {
                if (target == null) return;
                EnsureMyClientId();

                if (ownerCheckAt > 0f && Time.time >= ownerCheckAt)
                {
                    ownerCheckAt = 0f;
                    string now = OwnerId(target);
                    bool ok = clientIdOk && now == myClientId.ToString();
                    status = ok
                        ? ("抢所有权成功（owner=" + now + " 我=" + myClientId + "）")
                        : ("抢所有权没生效（owner=" + now + " 我=" + myClientId + "）—— 按 6 再试或 F4 换一只");
                    Debug.Log("[GhostPush] " + status);
                }

                // 所有权每 0.25 秒轮询（GetComponents 有分配，不能每帧做）
                if (Time.time >= nextOwnerPoll)
                {
                    nextOwnerPoll = Time.time + 0.25f;
                    ownerCache = OwnerId(target);
                }
                if (Time.time >= nextHostCheck)
                {
                    nextHostCheck = Time.time + 2f;
                    isHostCached = IsHost();
                }

                bool mine = clientIdOk && ownerCache == myClientId.ToString();
                if (isHostCached)
                {
                    netSync = "房主";
                    return;
                }

                netSync = "owner=" + ownerCache + (mine ? " ✅" : " ❌");
                if (!mine) RequestOwnership();          // 客机持续保权，否则位置发不出去
                if (!mine && !warnedNotOwner && ownerCache != "?" && clientIdOk)
                {
                    warnedNotOwner = true;
                    status = "这只怪不是你的（owner=" + ownerCache + "），移动别人看不到；按 6 抢权";
                    Debug.Log("[GhostPush] " + status);
                }
            }
            catch (Exception) { }
        }

        // ================= 房间剔除接管（v7.7） =================
        // 「在设施外控制设施里的怪 → 地形全没」的真凶不是雾、也不是我们的相机，是
        // Assembly-CSharp 里的 AdjacentRoomCullingModified：
        //   它按 targetTransform 所在 tile，只渲染 AdjacentTileDepth 以内的房间，
        //   其余房间的 Renderer 全部关掉。人在设施外时 target 是玩家本体 → 设施整片被剔。
        // 这个类自己就留了 TargetOverride（观战相机、船上监控用），把 target 换成
        // 我们控制的怪，剔除就跟着相机走，房间立刻全部回来。
        private readonly List<Component> roomCullers = new List<Component>();
        private readonly List<object> roomCullerSaved = new List<object>();
        private float nextRoomTick = 0f;
        private bool roomBound = false;
        private Transform roomProbe = null;     // 跟着相机走的探针，喂给 TargetOverride

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>();

        // 按简单名找类型，跨所有已加载程序集（LethalMenu.dll 里的 Hack / HackExtensions 也在这条路上）。
        // 先试全名，再试 LethalMenu.前缀，最后遍历所有类型的 Name。
        private static Type FindTypeByName(string name)
        {
            Type cached;
            if (typeCache.TryGetValue(name, out cached)) return cached;

            Type found = null;
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length && found == null; i++)
                {
                    try { found = all[i].GetType(name, false); } catch (Exception) { }
                    if (found != null) break;
                    try { found = all[i].GetType("LethalMenu." + name, false); } catch (Exception) { }
                    if (found != null) break;
                }
                if (found == null)
                {
                    for (int i = 0; i < all.Length && found == null; i++)
                    {
                        Type[] ts;
                        try { ts = all[i].GetTypes(); } catch (Exception) { continue; }
                        for (int j = 0; j < ts.Length; j++)
                        {
                            if (ts[j] != null && ts[j].Name == name) { found = ts[j]; break; }
                        }
                    }
                }
            }
            catch (Exception) { }

            if (found != null) typeCache[name] = found;
            return found;
        }

        private void BindRoomCulling()
        {
            try
            {
                RestoreRoomCulling();
                Type t = FindTypeByName("AdjacentRoomCullingModified");
                if (t == null)
                {
                    roomBound = false;
                    Debug.LogWarning("[GhostPush] 没找到 AdjacentRoomCullingModified 类型");
                    return;
                }
                if (target == null) { roomBound = false; return; }

                UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(t);
                if (objs == null || objs.Length == 0)
                {
                    // 组件可能挂在未激活的父物体上，退一步用 Resources 全量找（过滤掉预制体资产）
                    List<UnityEngine.Object> live = new List<UnityEngine.Object>();
                    UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(t);
                    if (all != null)
                    {
                        for (int i = 0; i < all.Length; i++)
                        {
                            Component cc = all[i] as Component;
                            if (cc == null || cc.gameObject == null) continue;
                            if (cc.gameObject.scene == null || !cc.gameObject.scene.isLoaded) continue;
                            live.Add(cc);
                        }
                    }
                    objs = live.ToArray();
                }
                if (objs == null || objs.Length == 0)
                {
                    roomBound = false;
                    Debug.LogWarning("[GhostPush] 场景里没有 AdjacentRoomCullingModified 实例（房间剔除没法接管）");
                    return;
                }

                GameObject probe = new GameObject("GhostPush_RoomProbe");
                UnityEngine.Object.DontDestroyOnLoad(probe);
                probe.transform.position = virtualPos;
                roomProbe = probe.transform;

                for (int i = 0; i < objs.Length; i++)
                {
                    Component c = objs[i] as Component;
                    if (c == null) continue;
                    roomCullers.Add(c);
                    roomCullerSaved.Add(Get(c, "TargetOverride"));
                    Set(c, "TargetOverride", roomProbe);
                    Call(c, "RefreshVisibility");
                }
                roomBound = roomCullers.Count > 0;
                Debug.Log("[GhostPush] 房间剔除接管 " + roomCullers.Count + " 个（TargetOverride → " + target.GetType().Name + "）");
            }
            catch (Exception) { roomBound = false; }
        }

        private void RestoreRoomCulling()
        {
            try
            {
                for (int i = 0; i < roomCullers.Count; i++)
                {
                    if (roomCullers[i] == null) continue;
                    object old = i < roomCullerSaved.Count ? roomCullerSaved[i] : null;
                    Set(roomCullers[i], "TargetOverride", old);
                    Call(roomCullers[i], "RefreshVisibility");
                }
            }
            catch (Exception) { }
            roomCullers.Clear();
            roomCullerSaved.Clear();
            roomBound = false;
            try
            {
                if (roomProbe != null) UnityEngine.Object.Destroy(roomProbe.gameObject);
            }
            catch (Exception) { }
            roomProbe = null;
        }

        // 游戏可能会自己把 TargetOverride 抢回去（切观战/上下船），每 0.25 秒压一次
        private void RoomCullTick()
        {
            if (!roomBound || target == null) return;
            if (Time.time < nextRoomTick) return;
            nextRoomTick = Time.time + 0.25f;
            try
            {
                if (roomProbe != null) roomProbe.position = FocusPoint();
            }
            catch (Exception) { }
            for (int i = 0; i < roomCullers.Count; i++)
            {
                Component c = roomCullers[i];
                if (c == null) continue;
                Set(c, "TargetOverride", roomProbe);
                Call(c, "RefreshVisibility");
            }
        }

        // ---- Harmony 反射装载（不新增编译依赖，BepInEx 自带 0Harmony）----
        private void InstallStealthPatches()
        {
            if (harmonyTried && patchOk > 0) return;   // 装成功过就不再装；失败过则允许下次附身重试
            harmonyTried = true;
            try
            {
                Assembly asm = null;
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    try { if (all[i].GetType("HarmonyLib.Harmony", false) != null) { asm = all[i]; break; } }
                    catch (Exception) { }
                }
                if (asm == null)
                {
                    try { asm = Assembly.Load("0Harmony"); } catch (Exception) { }
                }
                if (asm == null)
                {
                    // BepInEx 还没把 0Harmony 载进来时，直接从 core 目录按路径载
                    // （LoadFrom 会以该文件所在目录去找 MonoMod.* 依赖）
                    string core = Application.dataPath + "/../BepInEx/core/0Harmony.dll";
                    try
                    {
                        if (File.Exists(core)) asm = Assembly.LoadFrom(core);
                    }
                    catch (Exception) { }
                }
                if (asm == null)
                {
                    string mg = Application.dataPath + "/Managed/0Harmony.dll";
                    try
                    {
                        if (File.Exists(mg)) asm = Assembly.LoadFrom(mg);
                    }
                    catch (Exception) { }
                }
                if (asm == null)
                {
                    patchLog = "无 0Harmony";
                    Debug.LogWarning("[GhostPush] 找不到 0Harmony，隐身退化成假眼方案");
                    SwapEyeForPhantom(true);
                    return;
                }

                tHarmony = asm.GetType("HarmonyLib.Harmony", false);
                tHarmonyMethod = asm.GetType("HarmonyLib.HarmonyMethod", false);
                if (tHarmony == null || tHarmonyMethod == null) { patchLog = "Harmony 类型缺失"; return; }

                hInst = Activator.CreateInstance(tHarmony, new object[] { "ghostpush.stealth" });

                // HarmonyMethod 的构造函数带一堆可选参数（priority/before/after/debug），
                // 不能按"精确参数个数"去找，只认第一个参数是 MethodInfo 的那个。
                ConstructorInfo[] cts = tHarmonyMethod.GetConstructors();
                for (int i = 0; i < cts.Length; i++)
                {
                    ParameterInfo[] cps = cts[i].GetParameters();
                    if (cps.Length >= 1 && cps[0].ParameterType == typeof(MethodInfo)) { hmCtor = cts[i]; break; }
                }
                if (hmCtor == null) { patchLog = "HarmonyMethod 构造缺失"; return; }

                MethodInfo[] hms = tHarmony.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < hms.Length; i++)
                {
                    if (hms[i].Name != "Patch") continue;
                    ParameterInfo[] ps = hms[i].GetParameters();
                    // 要 (MethodBase, HarmonyMethod, HarmonyMethod, ...) 那个重载，
                    // 不能选 (MethodBase, string, string, ...) 的字符串重载
                    if (ps.Length >= 3 && ps[0].ParameterType == typeof(MethodBase)
                        && ps[1].ParameterType == tHarmonyMethod)
                    {
                        hPatch = hms[i];
                        break;
                    }
                }
                if (hPatch == null) { patchLog = "Harmony.Patch 缺失"; return; }

                List<Type> types = CollectEnemyTypes();
                for (int ti = 0; ti < types.Count; ti++)
                {
                    MethodInfo[] ms;
                    try
                    {
                        ms = types[ti].GetMethods(BindingFlags.Instance | BindingFlags.Public
                                                  | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    }
                    catch (Exception) { continue; }

                    for (int mi = 0; mi < ms.Length; mi++)
                    {
                        MethodInfo m = ms[mi];
                        if (m == null) continue;
                        try
                        {
                            if (m.IsAbstract || m.ContainsGenericParameters) continue;
                        }
                        catch (Exception) { continue; }
                        string post = PostfixFor(m);
                        if (post == null) continue;
                        PatchOne(m, post);
                    }
                }

                // v7.59：一个改 AI 行为的钩子都不挂了（那些会改 AI 的已经全部移除）。
                try
                {
                    // v8.01：隐身时拦掉本地玩家的位置上报。
                    MethodInfo upp = null;
                    MethodInfo[] allp = typeof(PlayerControllerB).GetMethods(BF);
                    for (int i = 0; i < allp.Length; i++)
                    {
                        if (allp[i] != null && allp[i].Name == "UpdatePlayerPositionRpc") { upp = allp[i]; break; }
                    }
                    if (upp != null && PatchPrefix(upp, "Pre_StealthPosition")) patchOk++;
                    // v9.16：改完上报坐标后，方法内部会把 serverPlayerPosition 也写成假坐标；
                    // 这里在方法结束时恢复成真实坐标，免得 PlayerControllerB.Update 的 snap/速度判定被污染
                    // （被污染的表现就是"人突然被拽到地下/一直往下掉，像在飞"）。
                    if (upp != null) { PatchOne(upp, "Post_FakePos"); patchOk++; }
                    if (upp != null && PatchPrefix(upp, "Pre_FakeLag")) patchOk++;

                    // v0.11：瞄准协程（客机生效）：让受控怪永远走"残血快瞄"分支
                    MethodInfo aim = typeof(NutcrackerEnemyAI).GetMethod("AimGun",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (aim != null && PatchPrefix(aim, "Pre_AimGun")) patchOk++;

                    // v0.13：受击前恢复真实 HP（消除"造假窗口内被打就死"的风险）
                    MethodInfo hit = typeof(NutcrackerEnemyAI).GetMethod("HitEnemy",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (hit != null && PatchPrefix(hit, "Pre_HitEnemy")) patchOk++;

                    // v8.05：RPC 本体也拦（LethalMenu 走的就是这条）
                    MethodInfo upr = null;
                    for (int i = 0; i < allp.Length; i++)
                    {
                        if (allp[i] != null && allp[i].Name == "UpdatePlayerPositionServerRpc") { upr = allp[i]; break; }
                    }
                    if (upr != null && PatchPrefix(upr, "Pre_StealthPosRpc")) patchOk++;

                    // v9.01：防踢钩子
                    MethodInfo kickRpc = typeof(StartOfRound).GetMethod("OnClientDisconnectClientRpc", BF);
                    if (kickRpc != null && PatchPrefix(kickRpc, "Pre_KickNotice")) patchOk++;
                    MethodInfo dis = typeof(GameNetworkManager).GetMethod("Disconnect", BF);
                    if (dis != null && PatchPrefix(dis, "Pre_KickDisconnect")) patchOk++;
                }
                catch (Exception) { }

                patchLog = "钩子 " + patchOk + " 成功" + (patchFail > 0 ? (" / " + patchFail + " 跳过") : "");
                Debug.Log("[GhostPush] " + patchLog);
                if (patchOk == 0) SwapEyeForPhantom(true);
            }
            catch (Exception e)
            {
                patchLog = "装载失败 " + e.Message;
                Debug.LogWarning("[GhostPush] Harmony 装载失败: " + e);
                SwapEyeForPhantom(true);
            }
        }

        private static List<Type> CollectEnemyTypes()
        {
            List<Type> list = new List<Type>();
            Type[] ts = null;
            try { ts = typeof(EnemyAI).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { ts = ex.Types; }
            catch (Exception) { ts = null; }
            if (ts == null) return list;
            for (int i = 0; i < ts.Length; i++)
            {
                Type t = ts[i];
                if (t == null) continue;
                try { if (typeof(EnemyAI).IsAssignableFrom(t)) list.Add(t); }
                catch (Exception) { }
            }
            return list;
        }

        // 方法名 → 用哪个后置钩子。返回 null 表示不管它。
        private static string PostfixFor(MethodInfo m)
        {
            string n = m.Name;
            Type r = m.ReturnType;

            if (n == "PlayerIsTargetable" && r == typeof(bool)) return "Post_NotTargetable";
            if (n == "CheckLineOfSightForLocalPlayer" && r == typeof(bool)) return "Post_False";

            if (r == typeof(PlayerControllerB)
                && (n == "CheckLineOfSightForPlayer" || n == "CheckLineOfSightForClosestPlayer"
                    || n == "GetClosestPlayer" || n == "CheckForPlayersInLineOfSight"))
                return "Post_NullPlayer";

            if (r == typeof(PlayerControllerB[])
                && (n == "GetAllPlayersInLineOfSight" || n == "GetAllPlayerBodiesInLineOfSight"))
                return "Post_NullArray";

            if (n == "GetAllPlayersInLineOfSightNonAlloc" && r == typeof(int))
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length > 0 && ps[0].ParameterType == typeof(PlayerControllerB[])) return "Post_NonAlloc";
                return null;
            }

            if (r == typeof(bool)
                && (n == "TargetClosestPlayer" || n == "TargetClosestPlayerCentipede"
                    || n == "TargetClosestPlayerSkiddish"))
                return "Post_ClearTargetBool";

            if (r == typeof(void) && (n == "DetectAndLookAtPlayers" || n == "AvoidClosestPlayer"))
                return "Post_ClearTargetVoid";

            return null;
        }

        // HarmonyMethod(method) 后面那些可选参数一律用 Type.Missing 填
        private static object[] BuildHmArgs(MethodInfo pm)
        {
            ParameterInfo[] ps = hmCtor.GetParameters();
            object[] a = new object[ps.Length];
            a[0] = pm;
            for (int i = 1; i < ps.Length; i++) a[i] = Type.Missing;
            return a;
        }

        private static void PatchOne(MethodInfo target, string postName)
        {
            try
            {
                MethodInfo pm = typeof(GhostPushBehaviour).GetMethod(
                    postName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (pm == null) { patchFail++; return; }

                object hm = hmCtor.Invoke(BuildHmArgs(pm));
                object[] a = new object[hPatch.GetParameters().Length];
                a[0] = target;      // original
                a[1] = null;        // prefix
                a[2] = hm;          // postfix
                hPatch.Invoke(hInst, a);
                patchOk++;
            }
            catch (Exception) { patchFail++; }
        }

        // 挂前置钩子（返回 false 就跳过原方法）
        private static bool PatchPrefix(MethodInfo target, string preName)
        {
            try
            {
                if (target == null) return false;
                MethodInfo pm = typeof(GhostPushBehaviour).GetMethod(
                    preName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (pm == null) return false;

                object hm = hmCtor.Invoke(BuildHmArgs(pm));
                object[] a = new object[hPatch.GetParameters().Length];
                a[0] = target;      // original
                a[1] = hm;          // prefix
                a[2] = null;        // postfix
                hPatch.Invoke(hInst, a);
                return true;
            }
            catch (Exception) { return false; }
        }

        // 无敌钩子按需安装：第一次打开无敌时才 patch KillPlayer。
        // 这样不依赖"有没有附身过"（之前它挂在 InstallStealthPatches 里，
        // 而那个方法只在附身时调用 —— 没附身就开无敌等于没开）。
        private static bool godPatched = false;

        private void EnsureGodHook()
        {
            if (godPatched) return;
            try
            {
                if (hPatch == null) InstallStealthPatches();   // 先把 Harmony 句柄建起来
                if (hPatch == null) return;

                godPatched = true;
                MethodInfo[] kps = typeof(PlayerControllerB).GetMethods(BF);
                int killed = 0, damaged = 0;
                for (int i = 0; i < kps.Length; i++)
                {
                    if (kps[i] == null) continue;
                    if (kps[i].Name == "KillPlayer")
                    {
                        if (PatchPrefix(kps[i], "Pre_GodMode")) killed++;
                    }
                    else if (kps[i].Name == "DamagePlayer")
                    {
                        // v7.73：只拦 KillPlayer 会"死不了但照样掉血"。
                        // 把伤害入口也拦掉，血条就不动了。
                        if (PatchPrefix(kps[i], "Pre_GodMode")) damaged++;
                    }
                }
                Debug.Log("[GhostPush] 无敌钩子 KillPlayer " + killed + " 个 / DamagePlayer " + damaged + " 个");
            }
            catch (Exception) { godPatched = false; }
        }

        // ================= 防踢（v9.01） =================
        // LC 的踢人链路：房主菜单 → StartOfRound.KickPlayer（服务器移除你）
        //   → OnClientDisconnectClientRpc（通知所有客户端"某人走了"）→ GameNetworkManager.Disconnect
        // 我们拦最后那一环：被移除后不要再执行本地断开，画面就能留在世界里。
        // 代价：服务器已经不认你（位置/交互可能失效），所以面板里配了一个"强制断开"按钮。
        // 注意：这个 RPC 是"有客户端断开"时广播给所有人的，无法区分是谁断的。
        // 所以只记时间戳，靠"通知后 2 秒内的 Disconnect 视为被动断开"来判断 ——
        // 正常退出时前面不会有这条通知，不会被误拦。
        public static bool Pre_KickNotice()
        {
            lastDiscNotice = Time.time;
            return true;
        }

        private static void RecordKick(string host)
        {
            try
            {
                if (string.IsNullOrEmpty(host)) return;
                if (string.IsNullOrEmpty(kickFileName)) return;
                string line = host.Trim();
                if (line.Length == 0) return;
                string oldTxt = File.Exists(kickFileName) ? File.ReadAllText(kickFileName) : "";
                if (oldTxt.IndexOf(line, StringComparison.OrdinalIgnoreCase) >= 0) return;
                File.AppendAllText(kickFileName, line + "\n");
            }
            catch (Exception) { }
        }

        public static bool Pre_KickDisconnect()
        {
            try
            {
                // v9.03：不再拦断开 —— 被踢后留在本地没有任何意义（收不到服务器数据、
                // 不能操作、不能控制怪），只剩一具静止的画面。所以这里只负责"记一笔"，
                // 然后照常返回 true，让游戏按它原本的流程断开。
                if (!autoBlacklist) return true;
                if ((Time.time - lastDiscNotice) < 2f) RecordKick(kickHostName);
                return true;
            }
            catch (Exception) { return true; }
        }

        // v8.05：拦 ServerRpc 本体。
        // 游戏自己每帧调的是 UpdatePlayerPositionRpc（本地方法），
        // 但 LethalMenu 的 Invisibility 是用反射直接调 **UpdatePlayerPositionServerRpc**（RPC 本体）。
        // 只拦前者，后者照样把坐标发出去 —— 这就是为什么"幽灵模式开着，别人还是看到我在动"。
        // v9.16：不再"拦掉"上报，而是**改写上报的坐标**。
        // 这样服务器/其他客户端收到的永远是 (0,-5000,0) —— 你的模型被渲染到地底，看不到；
        // 而本地身体一动不动，所以门口能触发、设施能进、东西能捡。
        // 参数名 newPos 必须和 UpdatePlayerPositionRpc(Vector3 newPos, ...) 的形参一致（反射核实过）。
        // 位置上报改完假坐标后，把本地缓存的"服务器位置"恢复成真实位置
        public static void Post_FakePos(PlayerControllerB __instance)
        {
            try
            {
                if (!ShouldFakePos(__instance)) return;
                if (!hideBodyStatic) return;
                Set(__instance, "serverPlayerPosition", __instance.transform.position);
            }
            catch (Exception) { }
        }

        // 每 5 秒把假坐标主动发给服务器一次：
        //   · 其他客户端收到后把你的模型渲染到 (0,-5000,0) —— 看不到你
        //   · 真实位置不再上报（Pre_StealthPosition 拦着），所以模型不会跟着你走
        //   · 本地身体一动不动 → 能走路、能进设施、能捡东西
        private static float nextFakePush = 0f;
        private static bool pushingFake = false;      // 我们主动发假坐标时置 true，prefix 要放行

        private static void PushFakePosition(PlayerControllerB lp)
        {
            if (lp == null || !hideBodyStatic) return;
            if (Time.time < nextFakePush) return;
            nextFakePush = Time.time + 5f;
            try
            {
                MethodInfo mi = M(typeof(PlayerControllerB), "UpdatePlayerPositionRpc", 5);
                if (mi == null) return;
                pushingFake = true;
                try { mi.Invoke(lp, new object[] { GhostFakePos, false, false, false, true }); }
                finally { pushingFake = false; }
            }
            catch (Exception) { }
        }

        public static bool Pre_StealthPosRpc(PlayerControllerB __instance, ref Vector3 newPos)
        {
            try
            {
                if (!ShouldFakePos(__instance)) return true;
                if (hideBodyStatic) newPos = GhostFakePos;
                else return false;                    // 关掉"藏身体"就退回老行为：干脆不报位置
                return true;
            }
            catch (Exception) { return true; }
        }

        // v8.01：隐身时拦掉本地玩家的位置上报 —— 服务器收不到新坐标，
        // 别的客户端就一直显示你最后上报的那个点（看起来"人停在原地"，而你实际已经走远）。
        // 这是纯客机能做到的极限：让"位置信息"消失，而不是让模型消失。
        public static bool Pre_StealthPosition(PlayerControllerB __instance)
        {
            try
            {
                // v9.17：这里是"拦掉"，不是"改参数"。
                // 改参数会把方法内部的 serverPlayerPosition 也写成假坐标，进而污染
                // PlayerControllerB.Update 的位置判定（表现就是人被拽走/像在飞）。
                // 假坐标改为"每 5 秒主动推一次"（PushFakePosition），推完由 Post_FakePos 恢复本地缓存。
                if (pushingFake) return true;          // 这次是我们自己发的假坐标，放行
                if (!ShouldFakePos(__instance)) return true;
                return false;
            }
            catch (Exception) { return true; }
        }

        // 无敌：只拦本地玩家的 KillPlayer
        public static bool Pre_GodMode(PlayerControllerB __instance)
        {
            try
            {
                if (!godBody || __instance == null) return true;
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.localPlayerController == null) return true;
                if (!object.ReferenceEquals(__instance, sor.localPlayerController)) return true;
                return false;
            }
            catch (Exception) { return true; }
        }

        // ------- 后置钩子本体（由 Harmony 反射调用，参数名必须是 Harmony 约定）-------
        // 1) 「这个玩家能不能被选为目标」→ 只要问的是本体，一律 false
        public static void Post_NotTargetable(PlayerControllerB __0, ref bool __result)
        {
            if (!stealthOn || !__result || stealthWho == null || __0 == null) return;
            if (object.ReferenceEquals(__0, stealthWho)) __result = false;
        }

        // 2) 返回"看见了哪个玩家"的几路 → 是本体就抹成 null
        public static void Post_NullPlayer(ref PlayerControllerB __result)
        {
            if (!stealthOn || stealthWho == null || __result == null) return;
            if (object.ReferenceEquals(__result, stealthWho)) __result = null;
        }

        // 3) 返回玩家数组的几路 → 把本体从数组里摘掉
        public static void Post_NullArray(ref PlayerControllerB[] __result)
        {
            if (!stealthOn || stealthWho == null) return;
            PlayerControllerB[] src = __result;
            if (src == null || src.Length == 0) return;

            int keep = 0;
            for (int i = 0; i < src.Length; i++)
                if (!object.ReferenceEquals(src[i], stealthWho)) keep++;
            if (keep == src.Length) return;

            PlayerControllerB[] dst = new PlayerControllerB[keep];
            int k = 0;
            for (int i = 0; i < src.Length; i++)
                if (!object.ReferenceEquals(src[i], stealthWho)) dst[k++] = src[i];
            __result = dst;
        }

        // 4) 布尔判定（如"本地玩家是否被看见"）→ 隐身时一律 false
        public static void Post_False(ref bool __result)
        {
            if (stealthOn) __result = false;
        }

        // 4b) NonAlloc：把本体从调用方给的数组里压掉，并修正返回的个数
        public static void Post_NonAlloc(PlayerControllerB[] __0, ref int __result)
        {
            if (!stealthOn || stealthWho == null || __0 == null || __result <= 0) return;
            int n = 0;
            for (int i = 0; i < __result && i < __0.Length; i++)
            {
                PlayerControllerB p = __0[i];
                if (p != null && object.ReferenceEquals(p, stealthWho)) continue;
                __0[n] = p;
                n++;
            }
            if (n == __result) return;
            for (int i = n; i < __result && i < __0.Length; i++) __0[i] = null;
            __result = n;
        }

        // 5) TargetClosestPlayer 系列：锁到本体身上就当场解掉
        public static void Post_ClearTargetBool(EnemyAI __instance, ref bool __result)
        {
            if (!stealthOn || stealthWho == null || __instance == null) return;
            object tp = Get(__instance, "targetPlayer");
            if (tp == null) return;
            if (!object.ReferenceEquals(tp, stealthWho)) return;
            Set(__instance, "targetPlayer", null);
            __result = false;
        }

        // 6) 无返回值的"看一眼然后决定盯谁"
        public static void Post_ClearTargetVoid(EnemyAI __instance)
        {
            if (!stealthOn || stealthWho == null || __instance == null) return;
            object tp = Get(__instance, "targetPlayer");
            if (tp != null && object.ReferenceEquals(tp, stealthWho))
                Set(__instance, "targetPlayer", null);
        }

        private void NextTarget()
        {
            try
            {
                EnemyAI cur = target;
                EnemyAI[] all = GetEnemies(true);
                PlayerControllerB lp = LocalPlayer();
                if (all == null || lp == null) return;
                EnemyAI best = null; float bestD = float.MaxValue;
                Vector3 me = lp.transform.position;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null || all[i] == cur || EnemyDead(all[i])) continue;
                    float d = Vector3.Distance(me, all[i].transform.position);
                    if (d < bestD) { bestD = d; best = all[i]; }
                }
                if (best == null) { status = "没有其他活着的怪物"; return; }
                AttachTo(best);
            }
            catch (Exception) { }
        }

        // 敌人列表缓存：OnGUI 一帧会重绘多次，不能每次都全场景 FindObjectsOfType
        private EnemyAI[] GetEnemies(bool force)
        {
            try
            {
                if (!force && enemyCache != null && Time.time - enemyCacheTime < 1f) return enemyCache;
                enemyCache = UnityEngine.Object.FindObjectsOfType<EnemyAI>();
                enemyCacheTime = Time.time;
                return enemyCache;
            }
            catch (Exception) { return enemyCache; }
        }

        private EnemyAI FindNearest(PlayerControllerB lp)
        {
            EnemyAI[] all = GetEnemies(true);
            if (all == null || all.Length == 0) return null;
            EnemyAI best = null;
            float bestD = 120f;
            Vector3 me = lp.transform.position;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || EnemyDead(all[i])) continue;
                float d = Vector3.Distance(me, all[i].transform.position);
                if (d < bestD) { bestD = d; best = all[i]; }
            }
            return best;
        }

        private bool IsHostCached
        {
            get { return isHostCached; }
        }

        private bool IsHost()
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null) return false;
                PropertyInfo p = sor.GetType().GetProperty("IsServer", BF);
                if (p != null) return (bool)p.GetValue(sor, null);
                PropertyInfo p2 = sor.GetType().GetProperty("IsHost", BF);
                if (p2 != null) return (bool)p2.GetValue(sor, null);
            }
            catch (Exception) { }
            return false;
        }

        // ---------------- 相机 + 音频 ----------------
        private void MakeCamera()
        {
            try
            {
                if (myCam != null || gameCam != null) return;

                // 优先接管游戏自己的相机：HDRP 只保证它一定渲染正常
                // （材质、cullingMask、后处理、天空、相机附加数据都是游戏配好的）
                Camera g = FindGameCamera();
                if (g != null)
                {
                    gameCam = g;
                    usingGameCam = true;
                    camSavedLocalPos = g.transform.localPosition;
                    camSavedLocalRot = g.transform.localRotation;
                    camPoseSaved = true;

                    // 关键（v7.7）：Umbra 的遮挡剔除是按"相机所在的 portal cell"查 PVS 的。
                    // 我们的相机每帧被瞬移到怪物身上（室外↔设施内跨 cell），Umbra 用旧 cell
                    // 的可见集去剔除 → 设施内部整片被剔掉，只剩天空和远处没被剔的东西。
                    // 表现就是"在设施外控制设施里的怪，地形全没了"。
                    // 附身期间直接关掉遮挡剔除，退出时原样还回去。
                    occlSaved = g.useOcclusionCulling;
                    g.useOcclusionCulling = false;

                    Debug.Log("[GhostPush] 接管游戏相机: " + g.name + " depth=" + g.depth
                              + " 遮挡剔除=" + (occlSaved ? "原开→已关" : "原本就关"));
                    return;
                }

                // 兜底：实在找不到游戏相机才自建（这条路径渲染不出 HDRP 光照，仅保证有事可看）
                Camera reference = FindReferenceCamera();

                GameObject go = new GameObject("GhostPushCam");
                UnityEngine.Object.DontDestroyOnLoad(go);
                myCam = go.AddComponent<Camera>();
                myCam.depth = (reference != null ? reference.depth : 0f) + 50f;
                myCam.fieldOfView = reference != null ? reference.fieldOfView : 75f;
                myCam.nearClipPlane = 0.05f;
                myCam.farClipPlane = reference != null ? reference.farClipPlane : 1200f;
                myCam.useOcclusionCulling = false;
                if (reference != null)
                {
                    myCam.cullingMask = reference.cullingMask;
                    myCam.allowHDR = reference.allowHDR;
                    myCam.allowMSAA = reference.allowMSAA;
                }

                CopyHdCameraData(go, reference);
                ApplyClearMode();

                Debug.LogWarning("[GhostPush] 没找到游戏相机，改用自建相机（画面可能偏黑，请把这条日志发我）");
            }
            catch (Exception e) { status = "相机出错 " + e.Message; }
        }

        // 挑"玩家正在看的那台相机"。按游戏的字段拿最稳：
        //   StartOfRound.activeCamera → (死了)spectateCamera → PlayerControllerB.gameplayCamera
        //   → Camera.main → 挂 AudioListener 的相机 → depth 最高的（排除 UI 相机）
        // 之前的顺序会让 UI 相机/自建相机混进来，导致"画面发黑、物体全黑"。
        private static bool CamUsable(Camera c)
        {
            if (c == null) return false;
            if (!c.enabled) return false;
            if (c.gameObject == null || !c.gameObject.activeInHierarchy) return false;
            return true;
        }

        private Camera FindGameCamera()
        {
            // 1) 游戏自己记录的当前相机
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor != null)
                {
                    Camera c = Get(sor, "activeCamera") as Camera;
                    if (CamUsable(c) && c != myCam) return c;

                    if (LocalDead())
                    {
                        Camera s = Get(sor, "spectateCamera") as Camera;
                        if (CamUsable(s) && s != myCam) return s;
                    }
                }
            }
            catch (Exception) { }

            // 2) 玩家身上的 gameplayCamera
            try
            {
                PlayerControllerB lp = LocalPlayer();
                if (lp != null)
                {
                    Camera c = Get(lp, "gameplayCamera") as Camera;
                    if (CamUsable(c) && c != myCam) return c;
                }
            }
            catch (Exception) { }

            // 3) Camera.main
            try
            {
                Camera m = Camera.main;
                if (CamUsable(m) && m != myCam) return m;
            }
            catch (Exception) { }

            // 4) 挂着 AudioListener 的相机（视角相机一定有 listener）
            try
            {
                AudioListener[] ls = UnityEngine.Object.FindObjectsOfType<AudioListener>();
                for (int i = 0; i < ls.Length; i++)
                {
                    if (ls[i] == null || !ls[i].enabled) continue;
                    Camera c = ls[i].GetComponentInParent<Camera>();
                    if (CamUsable(c) && c != myCam) return c;
                }
            }
            catch (Exception) { }

            // 5) depth 最高，但排除 UI/叠加相机
            try
            {
                Camera best = null;
                Camera[] all = Camera.allCameras;
                for (int i = 0; i < all.Length; i++)
                {
                    Camera c = all[i];
                    if (!CamUsable(c) || c == myCam) continue;
                    string n = c.gameObject.name.ToLowerInvariant();
                    if (n.Contains("ui") || n.Contains("overlay") || n.Contains("console")) continue;
                    if (c.orthographic) continue;
                    if (best == null || c.depth > best.depth) best = c;
                }
                if (best != null) return best;
            }
            catch (Exception) { }

            return null;
        }

        // 兜底自建相机时，把基准相机的 HDRP 相机数据抄过来：
        // 不抄的话没有 volumeLayerMask，HDRP 拿不到天空/环境光 → 物体全黑、背景一片灰。
        private Camera FindReferenceCamera()
        {
            try
            {
                Camera[] all = Camera.allCameras;
                for (int i = 0; i < all.Length; i++)
                {
                    if (!CamUsable(all[i]) || all[i] == myCam) continue;
                    if (all[i].orthographic) continue;
                    return all[i];
                }
            }
            catch (Exception) { }
            return null;
        }

        private void CopyHdCameraData(GameObject go, Camera reference)
        {
            try
            {
                Type hd = Type.GetType("UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData, Unity.RenderPipelines.HighDefinition.Runtime");
                if (hd == null) return;

                if (go.GetComponent(hd) == null) go.AddComponent(hd);
                Component mine = go.GetComponent(hd);
                if (mine == null) return;

                Set(mine, "clearDepth", true);
                Set(mine, "volumeLayerMask", -1);          // 让全局 Volume（天空/曝光）生效

                if (reference == null) return;
                Component refHd = reference.GetComponent(hd);
                if (refHd == null) return;

                string[] copy = new string[] { "clearColorMode", "backgroundColorHDR", "volumeLayerMask", "antialiasing", "volumeAnchorOverride" };
                for (int i = 0; i < copy.Length; i++)
                {
                    object v = Get(refHd, copy[i]);
                    if (v != null) Set(mine, copy[i], v);
                }
            }
            catch (Exception) { }
        }

        // 自己这台相机必须独占整帧，否则没画到的地方会透出游戏主相机（两层画面叠加）
        private void ApplyClearMode()
        {
            if (myCam == null) return;
            try
            {
                if (clearMode == 1) { myCam.clearFlags = CameraClearFlags.SolidColor; myCam.backgroundColor = Color.black; }
                else if (clearMode == 2) { myCam.clearFlags = CameraClearFlags.Depth; }
                else { myCam.clearFlags = CameraClearFlags.Skybox; }
            }
            catch (Exception) { }
        }

        private void KillCamera()
        {
            try
            {
                if (myCam != null)
                {
                    myCam.enabled = false;
                    UnityEngine.Object.Destroy(myCam.gameObject);
                }
            }
            catch (Exception) { }
            myCam = null;
            try
            {
                if (gameCam != null && camPoseSaved)
                {
                    gameCam.transform.localPosition = camSavedLocalPos;
                    gameCam.transform.localRotation = camSavedLocalRot;
                }
                // 遮挡剔除原样还回去（Umbra 在室外/设施内两种 cell 下行为不一样，
                // 不还的话玩家自己走回设施里会看到"空场景"）
                if (gameCam != null)
                {
                    gameCam.useOcclusionCulling = occlSaved;
                }
            }
            catch (Exception) { }
            camPoseSaved = false;
            gameCam = null;
            usingGameCam = false;
        }

        // ---------------- 去雾 / 去黑（F2） ----------------
        // 参考 IcyRelic/LethalMenu 的 NoFog + NightVision 两个 cheat：
        //   1. HDRP 的雾不是 RenderSettings.fog，而是 LocalVolumetricFog 组件 + 全局 Volume
        //      （VolumeMain / StormVolume），必须逐个 enabled = false 才真的去掉；
        //      LethalMenu 还挂在 RoundManager.FinishGeneratingNewLevelClientRpc 上重刷一遍，
        //      我们没 Harmony，改成每 1.5 秒重扫一次，效果一样。
        //   2. 亮度它用的是游戏自带的 PlayerControllerB.nightVision 那盏灯，
        //      比自己 new Light() 更贴合 HDRP（单位/遮罩/cookie 都是游戏配好的）。
        //      这里优先用那盏灯；它没配强度时退回自建点光（死亡后身体不在怪身上时需要这盏）。
        private void ApplyClearView()
        {
            if (!clearView) return;
            try
            {
                if (!fogSaved)
                {
                    savedRenderFog = RenderSettings.fog;
                    savedFogDensity = RenderSettings.fogDensity;
                    savedAmbient = RenderSettings.ambientLight;
                    savedAmbientIntensity = RenderSettings.ambientIntensity;
                    fogSaved = true;
                }
                RenderSettings.fog = false;
                RenderSettings.fogDensity = 0f;
                RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.60f);
                RenderSettings.ambientIntensity = 1.6f;

                KillFog();
                MakeViewLight();   // 自建聚光 + 补光 是主力；游戏那盏 nightVision 只在玩家身上，够不到远处
            }
            catch (Exception) { }
        }

        private void KillFog()
        {
            try
            {
                Type lvf = Type.GetType("UnityEngine.Rendering.HighDefinition.LocalVolumetricFog, Unity.RenderPipelines.HighDefinition.Runtime");
                if (lvf != null) DisableFogObjects(lvf, false);

                Type vol = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
                if (vol != null)
                {
                    DisableFogObjects(vol, true);   // 只关 VolumeMain / StormVolume
                    MuteFogOverrides(vol);          // 其余 Volume 只关掉 Fog 覆盖项
                }
            }
            catch (Exception) { }
        }

        private void DisableFogObjects(Type t, bool onlyMainVolumes)
        {
            UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(t);
            if (objs == null) return;
            for (int i = 0; i < objs.Length; i++)
            {
                Behaviour b = objs[i] as Behaviour;
                if (b == null) continue;
                if (onlyMainVolumes)
                {
                    string n = b.gameObject.name;
                    bool hit = n.Equals("VolumeMain", StringComparison.OrdinalIgnoreCase)
                               || n.Equals("StormVolume", StringComparison.OrdinalIgnoreCase);
                    if (!hit) continue;
                }
                if (fogBehaviours.Contains(b)) continue;
                fogBehaviours.Add(b);
                fogBehaviourStates.Add(b.enabled);
                b.enabled = false;
            }
        }

        // VolumeComponent 是 ScriptableObject（不是 Component），只能走反射改 active
        private void MuteFogOverrides(Type volumeType)
        {
            UnityEngine.Object[] vols = UnityEngine.Object.FindObjectsOfType(volumeType);
            if (vols == null) return;
            for (int i = 0; i < vols.Length; i++)
            {
                if (vols[i] == null) continue;
                object prof = Get(vols[i], "profile");
                if (prof == null) continue;
                object comps = Get(prof, "components");
                System.Collections.IList list = comps as System.Collections.IList;
                if (list == null) continue;
                for (int j = 0; j < list.Count; j++)
                {
                    UnityEngine.Object so = list[j] as UnityEngine.Object;
                    if (so == null) continue;
                    if (so.GetType().Name.IndexOf("Fog", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (fogOverrides.Contains(so)) continue;
                    object act = Get(so, "active");
                    if (!(act is bool)) continue;
                    fogOverrides.Add(so);
                    fogOverrideStates.Add((bool)act);
                    Set(so, "active", false);
                }
            }
        }

        private void MakeViewLight()
        {
            try
            {
                if (viewLight != null) return;
                if (myCam == null && gameCam == null) return;

                if (lightRig == null)
                {
                    lightRig = new GameObject("GhostPushLights");
                    UnityEngine.Object.DontDestroyOnLoad(lightRig);
                }

                // 前向聚光：跟着视角走，室内走廊/开阔地都吃得到。
                // 起点往前挪 0.35 米，避免把自己手臂/贴身物体打出白块。
                GameObject lg = new GameObject("GhostPushLight");
                lg.transform.SetParent(lightRig.transform, false);
                lg.transform.localPosition = new Vector3(0f, -0.10f, 0.35f);
                viewLight = lg.AddComponent<Light>();
                viewLight.type = LightType.Spot;
                viewLight.spotAngle = 125f;
                viewLight.range = 160f;
                viewLight.color = new Color(1f, 0.97f, 0.92f);
                viewLight.shadows = LightShadows.None;    // 不开阴影：省性能，也不会自遮挡
                viewLight.renderMode = LightRenderMode.ForcePixel;
                AddHdLightData(lg);

                // 补光：位置每帧跟着"焦点（怪身体中心）"走，不再挂在相机上。
                // 挂相机上时，离灯 0.3 米的自己手臂会被打到纯白（视频里那几块白斑就是它）。
                GameObject fg = new GameObject("GhostPushFill");
                fg.transform.SetParent(lightRig.transform, false);
                fillLight = fg.AddComponent<Light>();
                fillLight.type = LightType.Point;
                fillLight.range = 5.5f;
                fillLight.color = new Color(0.85f, 0.9f, 1f);
                fillLight.shadows = LightShadows.None;
                fillLight.renderMode = LightRenderMode.ForcePixel;
                AddHdLightData(fg);

                ApplyBrightness();
            }
            catch (Exception) { }
        }

        // HDRP 的点光/聚光也要 HDAdditionalLightData，否则很多参数按默认值走，看起来"灯没效果"
        private void AddHdLightData(GameObject go)
        {
            try
            {
                Type hd = Type.GetType("UnityEngine.Rendering.HighDefinition.HDAdditionalLightData, Unity.RenderPipelines.HighDefinition.Runtime");
                if (hd == null) return;
                if (go.GetComponent(hd) == null) go.AddComponent(hd);
            }
            catch (Exception) { }
        }

        private void ApplyBrightness()
        {
            try
            {
                int lv = Mathf.Clamp(brightLevel, 0, brightLumens.Length - 1);
                float s = brightLumens[lv];
                if (viewLight != null)
                {
                    viewLight.enabled = s > 0f;
                    viewLight.intensity = s;
                }
                if (fillLight != null)
                {
                    fillLight.enabled = s > 0f;
                    fillLight.intensity = s * 0.008f;      // 约 0 / 20 / 96 / 320 流明
                }
            }
            catch (Exception) { }
        }

        private void RestoreClearView()
        {
            try
            {
                if (viewLight != null) UnityEngine.Object.Destroy(viewLight.gameObject);
            }
            catch (Exception) { }
            viewLight = null;
            try
            {
                if (fillLight != null) UnityEngine.Object.Destroy(fillLight.gameObject);
            }
            catch (Exception) { }
            fillLight = null;

            try
            {
                if (lightRig != null) UnityEngine.Object.Destroy(lightRig);
            }
            catch (Exception) { }
            lightRig = null;

            for (int i = 0; i < fogBehaviours.Count; i++)
            {
                try
                {
                    if (fogBehaviours[i] != null) fogBehaviours[i].enabled = fogBehaviourStates[i];
                }
                catch (Exception) { }
            }
            fogBehaviours.Clear();
            fogBehaviourStates.Clear();

            for (int i = 0; i < fogOverrides.Count; i++)
            {
                try
                {
                    if (fogOverrides[i] != null) Set(fogOverrides[i], "active", fogOverrideStates[i]);
                }
                catch (Exception) { }
            }
            fogOverrides.Clear();
            fogOverrideStates.Clear();

            try
            {
                if (fogSaved)
                {
                    RenderSettings.fog = savedRenderFog;
                    RenderSettings.fogDensity = savedFogDensity;
                    RenderSettings.ambientLight = savedAmbient;
                    RenderSettings.ambientIntensity = savedAmbientIntensity;
                    fogSaved = false;
                }
            }
            catch (Exception) { }
        }

        // 声音跟视角：不动 Unity 的 listener 数量，直接把游戏自己那只 listener 所在的物体搬走。
        // 之前"禁掉游戏那只 + 新建一只"会让距离衰减失效（全图声音一起响），所以改成搬。
        private bool followAudio = true;                       // F3：默认开（搬 listener，衰减仍然正确）
        private GameObject movedListenerGo = null;
        private Vector3 lstSavedPos = Vector3.zero;
        private Quaternion lstSavedRot = Quaternion.identity;
        private bool listenerMoved = false;

        private void BindGameAudioListener()
        {
            try
            {
                if (movedListenerGo != null) return;
                AudioListener[] all = UnityEngine.Object.FindObjectsOfType<AudioListener>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null || !all[i].enabled) continue;
                    if (myCam != null && all[i].gameObject == myCam.gameObject) continue;
                    movedListenerGo = all[i].gameObject;
                    lstSavedPos = movedListenerGo.transform.position;
                    lstSavedRot = movedListenerGo.transform.rotation;
                    listenerMoved = true;
                    Debug.Log("[GhostPush] 声音跟随: 接管 " + movedListenerGo.name);
                    return;
                }
            }
            catch (Exception) { }
        }

        private void PoseAudioListener(Vector3 pos, Quaternion rot)
        {
            if (!followAudio || movedListenerGo == null) return;
            try
            {
                movedListenerGo.transform.position = pos;
                movedListenerGo.transform.rotation = rot;
            }
            catch (Exception) { }
        }

        private void RestoreAudioListener()
        {
            try
            {
                if (movedListenerGo != null && listenerMoved)
                {
                    movedListenerGo.transform.position = lstSavedPos;
                    movedListenerGo.transform.rotation = lstSavedRot;
                }
            }
            catch (Exception) { }
            movedListenerGo = null;
            listenerMoved = false;

            // 清理历史版本可能加过的那只自建 listener
            try { if (myListener != null) { myListener.enabled = false; UnityEngine.Object.Destroy(myListener); } } catch (Exception) { }
            myListener = null;
        }

        // ---------------- 移动 ----------------
        private void LateUpdate()
        {
            try
            {
                if (!attached || target == null) return;

                // 选怪窗口 / F1 面板打开时光标是解锁的，此时不许鼠标转视角（否则点按钮的时候镜头一直转）
                // v0.20：原来只判断 showPicker，导致开着 F1 面板拖动鼠标镜头还在转
                if (!showPicker && !showHack)
                {
                    Vector2 md = MouseDelta();
                    yaw += md.x * 0.22f;
                    pitch = Mathf.Clamp(pitch - md.y * 0.22f, -72f, 80f);
                }

                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 fwd = rot * Vector3.forward;
                Vector3 right = rot * Vector3.right;

                float f = 0f, s = 0f;
                if (Held("wKey")) f += 1f;
                if (Held("sKey")) f -= 1f;
                if (Held("dKey")) s += 1f;
                if (Held("aKey")) s -= 1f;

                bool crouch = Held("leftCtrlKey");
                bool sprint = Held("leftShiftKey");
                Vector3 flatDir = fwd * f + right * s;
                bool moving = flatDir.sqrMagnitude > 0.0001f;

                float sp = speed * (sprint ? 2.2f : 1f) * (crouch ? 0.45f : 1f);
                lastPos = virtualPos;
                // dt 必须夹紧：开了 ESP/透视后帧率会抖，卡一帧 dt 能到 0.3s，
                // 一帧位移 1.5 米 —— 直接穿过地板掉进虚空。这是"很容易掉进虚空"的主因。
                float dt = Mathf.Min(Time.deltaTime, 0.08f);

                if (freeMode)
                {
                    // 自由模式：飞行 + 穿墙（唯一允许脱离地面的模式）
                    float u = 0f;
                    if (Held("spaceKey")) u += 1f;
                    if (crouch) u -= 1f;
                    Vector3 d3 = flatDir + Vector3.up * u;
                    if (d3.sqrMagnitude > 0.0001f)
                        virtualPos += d3.normalized * sp * dt;
                    vy = 0f;
                    grounded = false;
                }
                else
                {
                    // ===== v7.66：影子 CharacterController 驱动（方案 A）=====
                    // 和 LethalMenu 的核心一致：用一个真正的 CharacterController 做运动学，
                    // 重力、台阶、斜坡、墙体碰撞全部交给 Unity，我们只负责给它一个水平方向。
                    // 之前手写的"三根射线贴地 + CheckCapsule 水平碰撞"就是卡脚/空气墙的来源。
                    if (shadowCC != null)
                    {
                        // v8.03：加惯性。原来松键立刻归零，起步也是瞬间满速，看着很"硬"。
                        // 现在水平速度以固定加速度逼近目标速度：起步 12 m/s²、停步 20 m/s²，
                        // 0.3~0.5 秒完成过渡，接近 NavMeshAgent 的观感。
                        Vector3 want = moving ? (flatDir.normalized * sp) : Vector3.zero;
                        float acc = moving ? 12f : 20f;
                        moveVel = Vector3.MoveTowards(moveVel, want, acc * dt);
                        Vector3 mv = moveVel * dt;

                        if (allowJump && Held("spaceKey") && shadowCC.isGrounded) vy = 6.0f;
                        vy -= 17f * dt;
                        if (vy < -30f) vy = -30f;
                        mv.y = vy * dt;

                        shadowCC.Move(mv);

                        grounded = shadowCC.isGrounded;
                        if (grounded && vy < 0f) vy = 0f;
                        virtualPos = shadowGO.transform.position;
                    }
                    else
                    {
                    // 地面模式：走路 + 跳跃 + 贴地，禁止穿墙
                    if (moving)
                        virtualPos = ApplyCollision(virtualPos, flatDir.normalized * sp * dt, false);

                    // 跳跃：去掉 0.35 秒冷却，按住空格落地就继续跳
                    if (allowJump && Held("spaceKey") && grounded)
                    {
                        vy = 6.0f;
                        grounded = false;
                    }

                    vy -= 17f * dt;
                    if (vy < -30f) vy = -30f;               // 终端速度，别让一帧的位移失控
                    virtualPos.y += vy * dt;

                    float gy;
                    grounded = false;
                    if (GroundY(virtualPos, out gy) && vy <= 0f)
                    {
                        // 只在下落/静止时吸地（起跳第一帧只升 0.09 米，无条件吸地就跳不起来）
                        float standY = gy + footOffset;
                        // standY 比当前位置高出 1 米以上 = 射线打到了上方的东西（船顶/管道），
                        // 不是脚下地面，忽略；否则会一格一格"走上天"。
                        bool sane = standY <= virtualPos.y + 0.55f;   // 最多抬半个身位（台阶），再高就是打到墙顶了
                        if (sane && virtualPos.y <= standY + 0.08f)
                        {
                            virtualPos.y = standY;
                            vy = 0f;
                            grounded = true;
                        }
                        else if (sane && virtualPos.y <= standY + 0.40f)
                        {
                            grounded = true;     // 贴得很近也算落地，允许再起跳
                        }
                    }

                    }

                    // 飞行模式不走 CC，但影子得跟过去，否则切回地面会瞬移
                    if (shadowCC != null && freeMode)
                    {
                        try { shadowGO.transform.position = virtualPos; } catch (Exception) { }
                    }

                    // 落住了就记一个安全点；一直没落住并且掉得又深又久 → 判定掉虚空，拉回去。
                    if (grounded)
                    {
                        lastSafePos = virtualPos;
                        safeSet = true;
                        fallT = 0f;
                    }
                    else if (vy < -1f)
                    {
                        if (fallT <= 0f) { fallT = Time.time; fallY = virtualPos.y; }
                        else if ((Time.time - fallT > 3.5f) || (fallY - virtualPos.y > 80f))
                        {
                            RescueFromVoid();
                        }
                    }
                    else
                    {
                        fallT = 0f;
                    }

                    // 卡脚自救（v7.13）：明明按着方向键，横向几乎没动 → 认为被船沿/箱子边卡住，
                    // 抬一脚再试。抬完贴地逻辑会把人吸回去，所以最多只是"跨过一个坎"。
                    if (moving && grounded)
                    {
                        Vector3 dh = virtualPos - lastPos;
                        dh.y = 0f;
                        if (dh.magnitude < sp * dt * 0.25f) stuckT += dt;
                        else stuckT = 0f;

                        if (stuckT > 0.35f && Time.time >= nextStepUp)
                        {
                            nextStepUp = Time.time + 0.5f;
                            virtualPos.y += 0.35f;
                            vy = 0f;
                            stuckT = 0f;
                        }
                    }
                    else
                    {
                        stuckT = 0f;
                    }
                }

                // 本体：F7 开 → 跟着走；F7 关 → 钉在锚点（抵消怪物贴上来产生的推挤）
                try
                {
                    PlayerControllerB lp = LocalPlayer();
                    if (lp != null && !LocalDead())
                    {
                        if (godBody) { try { Set(lp, "health", 100); } catch (Exception) { } }
                        Set(lp, "disableMoveInput", true);   // 游戏别自己走，身体只由 F7 驱动
                        Set(lp, "disableLookInput", true);   // 视角也由我们接管
                        if (followPlayer)
                        {
                            if (moving)
                            {
                                Vector3 delta = virtualPos - lastPos;
                                delta.y = 0f;
                                lp.transform.position = lp.transform.position + delta;
                            }
                            bodyAnchor = lp.transform.position;
                            bodyAnchorRot = lp.transform.rotation;
                            hasAnchorRot = true;
                            anchorSet = true;
                        }
                        else if (anchorSet)
                        {
                            // 关跟随时本体完全冻结：位置、朝向都钉死，蹲下状态也强制取消，
                            // 这样 WASD / 蹲 / 跳 / 转视角都不可能再让身体动或转身。
                            if (hasAnchorRot) { try { lp.transform.rotation = bodyAnchorRot; } catch (Exception) { } }
                            try { Set(lp, "isCrouching", false); } catch (Exception) { }

                            Vector3 cur = lp.transform.position;
                            Vector3 drift = cur - bodyAnchor;
                            drift.y = 0f;
                            if (drift.sqrMagnitude > 0.0009f)      // 偏出 3 厘米才纠，避免抖动
                            {
                                if (debugNet && Time.time >= nextNetLog)
                                {
                                    nextNetLog = Time.time + 0.5f;
                                    Debug.Log("[GhostPush] 本体被推走 " + drift.magnitude.ToString("0.00") + " 米，已钉回锚点");
                                }
                                lp.transform.position = bodyAnchor;
                            }
                        }
                    }
                    else
                    {
                        anchorSet = false;      // 死了/换关卡后锚点作废，避免复活时被拽回旧坐标
                    }
                }
                catch (Exception) { }

                // 朝向：只跟鼠标视角（v7.12 修正）
                // 之前是"移动时朝移动方向、静止时朝视角"，按 A/D 侧移怪会横着走。
                // 现在统一按视角 yaw：鼠标一转它就转，WASD 只负责平移（S 就是倒退着走），
                // 这是标准 FPS/第三人称的手感。
                // v7.50：去掉"附近有人就自动让位"的自动交战。
                // 它会让 AI 长期接管朝向 —— 怪一直扭头对着本体/队友，第三人称看到的就是
                // "脸朝镜头、举枪瞄你"，而我们根本不知道它在看谁。朝向现在恒由鼠标决定；
                // 要它打人就左键 / 中键锁定，主动权回到手上。

                // v9.11：朝向交回 AI 之后，faceYaw 只剩两个用途：
                //   ① 手按左键时给"没有目标"的怪一个开枪方向（见下面 FireGun 的 gunForward）；
                //   ② 状态文件里记录鼠标角度，方便对照。
                // 它不再写进 transform.rotation，所以就算跟 AI 的朝向不一致，也不会有视觉冲突。
                faceYaw = Mathf.LerpAngle(faceYaw, yaw, 20f * Mathf.Min(Time.deltaTime, 0.05f));

                // 左键：开 0.8 秒攻击窗口，让这只怪用它自己的 AI 去锁定最近的玩家并出手
                if (MousePressed("leftButton") && !showPicker && !showHack)
                {
                    if (target is NutcrackerEnemyAI)
                    {
                        // 调本地 FireGun(Vector3 gunPosition, Vector3 gunForward)：
                        // 它内部会检查冷却、扣弹、触发装弹 ——
                        // 不像 LethalMenu 直接调 FireGunServerRpc（那样才无限子弹）。
                        // v7.75：之前按无参调用，所以一直报「缺方法 FireGun」。
                        Vector3 gp = target.transform.position + Vector3.up * 1.8f;
                        try
                        {
                            Transform gpt = Get(target, "gunPoint") as Transform;
                            if (gpt != null) gp = gpt.position;
                        }
                        catch (Exception) { }

                        Vector3 gf = Quaternion.Euler(0f, faceYaw + yawOffset, 0f) * Vector3.forward;
                        try
                        {
                            object tp0 = Get(target, "targetPlayer");
                            if (tp0 is PlayerControllerB)
                            {
                                Vector3 aim = ((PlayerControllerB)tp0).transform.position + Vector3.up * 1.2f - gp;
                                if (aim.sqrMagnitude > 0.01f) gf = aim.normalized;
                            }
                        }
                        catch (Exception) { }

                        string ferr = TryCall(target, "FireGun", gp, gf);
                        status = ferr == null ? "开枪" : ("开枪失败 " + ferr);
                    }
                    else
                    {
                        gpAttackUntil = Time.time + 0.8f;
                        status = "攻击（放行 AI 0.8 秒）";
                    }
                }






                // 给 Animator 喂速度，否则禁了 agent 之后模型是"滑行"的
                DriveAnim(moving ? sp : 0f);

                // 朝向：按 AI 自己选的目标补（不是按鼠标），见 ApplyAiFacing 的说明
                ApplyAiFacing();

                if (aiChase)
                {
                    // AI 自己跑，我们只跟着它的位置走（相机/锚点都基于 transform）
                    virtualPos = target.transform.position;
                }
                else if (Time.time < tpFreezeUntil)
                {
                    // 传送后的保护窗口：完全以怪当前坐标为基准，不写位置，
                    // 否则这一帧算出来的运动学结果会把它拉回原地 —— 表现就是"点了没反应"。
                    virtualPos = target.transform.position;
                }
                else if (!freezeWrite) PushEnemy(virtualPos);

                // v7.79：不再按距离清 targetPlayer。
                // 之前 25 米外就清，导致"怪根本不仇恨我、也看不见我" —— 清掉仇恨它当然不追。
                // 现在仇恨完全交给 AI 自己维护（Locked 时由我们指定，其余随它）。
            }
            catch (Exception) { }
        }

        // 掉进虚空/穿过地板时把人拉回来：优先上一个落稳的点，其次从高处重新找地面
        private void RescueFromVoid()
        {
            try
            {
                Vector3 back = safeSet ? lastSafePos : virtualPos;
                float gy;
                if (GroundY(back, out gy)) back.y = gy + footOffset;
                else if (safeSet) back = lastSafePos;

                virtualPos = back;
                lastPos = back;
                vy = 0f;
                grounded = true;
                fallT = 0f;
                status = "掉进虚空，已拉回安全点";
                Debug.Log("[GhostPush] 掉进虚空，已拉回 (" + back.x.ToString("0.0") + ","
                          + back.y.ToString("0.0") + "," + back.z.ToString("0.0") + ")");
            }
            catch (Exception) { }
        }

        private bool GroundY(Vector3 p, out float y)
        {
            y = 0f;
            // 40 米：设施的竖井/楼梯井落差很大，原来 8 米一掉下去就再也打不到地面，
            // 于是自由落体一路到虚空。加长只是"看得更远"，吸地那一侧还有 0.55 米上限，
            // 不会把人从 30 米外瞬吸上来。
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2f, Vector3.down, hitBuf, 40f,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Transform enemyRoot = target != null ? target.transform.root : null;
            Transform meRoot = null;
            PlayerControllerB lp = LocalPlayer();
            if (lp != null) meRoot = lp.transform.root;

            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n && i < hitBuf.Length; i++)
            {
                if (hitBuf[i].collider == null) continue;
                Transform r = hitBuf[i].collider.transform.root;
                if (enemyRoot != null && r == enemyRoot) continue;
                if (meRoot != null && r == meRoot) continue;
                if (hitBuf[i].normal.y < 0.55f) continue;   // 只认朝上的地面，斜面/侧面不当落脚点
                if (hitBuf[i].distance < best) { best = hitBuf[i].distance; found = true; }
            }
            if (!found) return false;
            y = p.y + 2f - best;
            return true;
        }

        private bool Blocked(Vector3 a, Vector3 b, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return false;
            int n = Physics.RaycastNonAlloc(a, d / len, hitBuf, len,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n <= 0) return false;

            Transform enemyRoot = target != null ? target.transform.root : null;
            Transform meRoot = null;
            PlayerControllerB lp = LocalPlayer();
            if (lp != null) meRoot = lp.transform.root;

            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n && i < hitBuf.Length; i++)
            {
                if (hitBuf[i].collider == null) continue;
                Transform r = hitBuf[i].collider.transform.root;
                if (enemyRoot != null && r == enemyRoot) continue;
                if (meRoot != null && r == meRoot) continue;      // 别被自己的身体挡住镜头
                // v7.77：所有玩家的碰撞体都不算障碍（相机可以穿过玩家身体）
                if (hitBuf[i].collider.GetComponentInParent<PlayerControllerB>() != null) continue;
                if (enemyCols.Contains(hitBuf[i].collider)) continue;   // 查表：任何怪的碰撞体都不算障碍
                if (IsEnemyBody(hitBuf[i].collider)) continue;          // 兜底：表还没建好时按层级判断
                if (hitBuf[i].distance < best) { best = hitBuf[i].distance; hit = hitBuf[i]; found = true; }
            }
            return found;
        }

        // 这个碰撞体是不是"某只怪"的身体（相机/走位都不该被它挡住）
        private static bool IsEnemyBody(Collider c)
        {
            if (c == null) return false;
            try { return c.GetComponentInParent<EnemyAI>() != null; }
            catch (Exception) { return false; }
        }

        // 移动碰撞（严格版）：
        //   胸口撞到 → 一定是墙，直接滑；
        //   只有膝盖撞到 → 判断是不是"矮台阶"，够矮就迈上去，否则也当墙；
        //   都没撞 → 放行。
        // 上一版写成"只要胸口不挡就放行"，结果怪能直接走进墙里，再被贴地逻辑顶到墙顶，
        // 看起来就是"穿墙 + 往上升一段高度"。
        private Vector3 ApplyCollision(Vector3 from, Vector3 step, bool vertical)
        {
            Vector3 flat = new Vector3(step.x, 0f, step.z);
            if (flat.sqrMagnitude < 0.000001f) return from + step;

            // 探针高度按体型缩放：胡桃夹子 3 米高，用固定 0.95 米等于只探到小腿
            float probe = Mathf.Clamp(focusHeight / 1.8f, 0.55f, 2.0f);
            Vector3 kneeA = from + Vector3.up * (0.35f * probe);
            Vector3 chestA = from + Vector3.up * (0.95f * probe);

            RaycastHit hk, hc;

            // 关键：雪地/斜坡/台阶面都是"可走面"，不能被当成墙。
            // 之前探针在坡上一打就是"障碍"，人就卡在坡上一点点蹭 —— 这就是卡脚。
            bool chestHit = Blocked(chestA, chestA + flat, out hc);
            if (chestHit && hc.normal.y <= 0.55f) return SlideAlong(from, flat, hc, vertical);

            bool kneeHit = Blocked(kneeA, kneeA + flat, out hk);
            if (kneeHit)
            {
                float stepH = hk.point.y - from.y;      // 障碍顶面相对脚底的高度
                if (hk.normal.y > 0.55f)
                {
                    if (stepH <= 0.02f) return from + step;                 // 平缓坡面/踏面：直接过
                    if (grounded && stepH <= 0.60f)                          // v7.13：飞船/箱子边缘 0.45 太矮
                        return from + flat + Vector3.up * (stepH + 0.02f);  // 矮台阶：迈上去
                }
                return SlideAlong(from, flat, hk, vertical);
            }
            return from + step;
        }

        private Vector3 SlideAlong(Vector3 from, Vector3 flat, RaycastHit hit, bool vertical)
        {
            float keep = Mathf.Max(0f, hit.distance - 0.30f);
            Vector3 np = from + flat.normalized * keep;

            Vector3 tangent = Vector3.Cross(Vector3.up, hit.normal);
            if (tangent.sqrMagnitude > 0.001f)
            {
                Vector3 slide = Vector3.Project(flat.normalized, tangent.normalized) * keep;
                Vector3 tryPos = from + slide;
                RaycastHit h2;
                if (!Blocked(from + Vector3.up * 0.95f, tryPos + Vector3.up * 0.95f, out h2))
                    np = tryPos;
            }
            if (vertical) np.y = from.y + flat.y;
            return np;
        }

        private void PushEnemy(Vector3 pos)
        {
            try
            {
                target.transform.position = pos;
                // ===== v9.11：这里**不再写 rotation** =====
                // 旧版（v7.73~v9.10）在这里每帧写 transform.rotation = 鼠标朝向，效果是：
                //   伪人：lookRig1/lookRig2 骨骼约束还在把头转向目标 → 身体朝鼠标、头朝目标，看着像脖子断了
                //   胡桃夹子：TurnTorsoToTargetDegrees 的躯干角是**相对身体**算的 → 叠加上我们的旋转，枪口指歪
                // 现在朝向完全交回 AI：它自己在 Update 里发 UpdateEnemyRotationServerRpc（IL 已核实），
                // 我们只负责位置。想要"它朝哪边走"就把它推过去，它会自己转向目标。
            }
            catch (Exception) { }

            // ===== v9.11：速度表现 =====
            // 伪人有 CalculateAnimationDirection()，用 previousPosition 差值自算 velX/velZ → 写位置就够，
            // 回填 agent.velocity 反而会和它对冲；胡桃夹子没有这套，脚步/走路动画读 agent.velocity，
            // 不回填就会"人在滑、腿在站"。所以只在 backfillVelocity 的怪上做。
            if (backfillVelocity)
            {
                try
                {
                    NavMeshAgent na = Get(target, "agent") as NavMeshAgent;
                    if (na != null)
                    {
                        Vector3 v = Vector3.zero;
                        if (lastPushedValid)
                        {
                            float dt = Mathf.Max(Time.deltaTime, 0.001f);
                            v = (pos - lastPushedPos) / dt;
                            v.y = 0f;
                        }
                        na.velocity = Vector3.ClampMagnitude(v, 14f);
                    }
                }
                catch (Exception) { }
            }
            lastPushedPos = pos;
            lastPushedValid = true;

            // v7.82：绝对不能再写 serverPosition 之后又「保持相同」——这里只做「造差异 → 发一次 → 复位」。
            // SyncPositionToClients 内部：Distance(transform.position, serverPosition) > 0.05 才发 RPC。
            // v7.95：限流到 20Hz，避免 Reliable 通道堆积导致队友端"像高延迟"。
            Set(target, "serverPosition", pos);

            if (Time.time >= nextHostSync)
            {
                nextHostSync = Time.time + 0.05f;
                bool mineNow = clientIdOk && ownerCache == myClientId.ToString();
                if (IsHost() || mineNow)
                {
                    Set(target, "serverPosition", pos + new Vector3(999f, 0f, 0f));   // 制造差异
                    Call(target, "SyncPositionToClients");                            // 发一次
                    Set(target, "serverPosition", pos);                               // 立刻复位
                }
            }
        }

        private void NetDiag()
        {
            try
            {
                Vector3 actual = target.transform.position;
                float d = Vector3.Distance(actual, virtualPos);
                string owner = "?";
                try
                {
                    Component[] cs = target.GetComponents<Component>();
                    for (int i = 0; i < cs.Length; i++)
                    {
                        if (cs[i] == null) continue;
                        if (cs[i].GetType().Name != "NetworkObject") continue;
                        PropertyInfo p = cs[i].GetType().GetProperty("OwnerClientId", BF);
                        if (p != null) owner = p.GetValue(cs[i], null).ToString();
                        break;
                    }
                }
                catch (Exception) { }

                Debug.Log(string.Format(
                    "[GhostPush] 网络 房主={0} 所有者={1} 同步={2} 目标=({3:0.0},{4:0.0},{5:0.0}) 实际=({6:0.0},{7:0.0},{8:0.0}) 偏差={9:0.00}",
                    IsHost(), owner, netSync, virtualPos.x, virtualPos.y, virtualPos.z,
                    actual.x, actual.y, actual.z, d));
                status = "网络偏差 " + d.ToString("0.00") + "  所有者 " + owner + "  " + netSync;
            }
            catch (Exception) { }
        }

        private void BeforeRender()
        {
            try
            {
                // v9.28：隐形早就不接管相机了（只伪造上报坐标），这个分支是 v9.12 的残留 —— 删掉。
                if (!attached) return;
                if (myCam == null && gameCam == null) return;

                // ===== v9.11：渲染前的两处朝向覆盖已删除 =====
                // 旧版在这里（以及函数末尾）把 transform.rotation 强写成鼠标朝向，本意是压掉 AI 的摆头，
                // 但代价是：伪人的 lookRig 骨骼约束与它打架（脖子断），胡桃夹子的躯干角相对身体被叠了一次（枪指歪）。
                // 朝向现在完全由 AI 决定，这里什么都不做。

                // 接管的相机如果被游戏关掉了（死亡切观战等），重新挑一台
                if (gameCam != null && !gameCam.enabled)
                {
                    Camera g = FindGameCamera();
                    if (g != null && g != gameCam)
                    {
                        gameCam = g;
                        camSavedLocalPos = g.transform.localPosition;
                        camSavedLocalRot = g.transform.localRotation;
                        camPoseSaved = true;
                        occlSaved = g.useOcclusionCulling;
                    }
                }

                // 遮挡剔除每帧压一次：跨 cell 瞬移的相机在 Umbra 眼里会拿到错误的 PVS，
                // 直接把设施内部整片剔掉（天空还在、地形没了）。
                if (gameCam != null)
                {
                    try
                    {
                        if (gameCam.useOcclusionCulling) gameCam.useOcclusionCulling = false;
                    }
                    catch (Exception) { }
                }

                // 游戏每帧会按天气/室内外重写雾，这里每帧压一次
                if (clearView)
                {
                    if (RenderSettings.fog) RenderSettings.fog = false;
                    if (viewLight == null) MakeViewLight();
                    if (viewLight != null && !viewLight.enabled && brightLevel > 0) ApplyBrightness();
                }

                // v9.11：原来这里每帧第三次写朝向（"胡桃夹子摆头会被盖掉"）。已删除 —— 见函数开头说明。

                Vector3 focus = FocusPoint();
                Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 pos = focus;

                if (thirdPerson)
                {
                    Vector3 dir = rot * Vector3.back;

                    // v7.47：过肩视角。相机不再蹲在正后方，而是偏右肩 0.6 米、抬高 0.15 米。
                    // 胡桃夹子的枪举在身体中前方，正后方的视线必然从枪身穿过；
                    // 偏到右肩之后，视线从它肩侧过去，枪自然就不在画面中间了。
                    // 这是 TPS 的标准做法，比"挡到就把枪藏起来"干净得多。
                    Vector3 basePos = focus + rot * Vector3.right * 0.75f + Vector3.up * 0.4f;

                    // 有效距离：只在玩家设的距离不够时才按体型补，不硬性拉远
                    float wantDist = Mathf.Max(camDist, bodyRadius * 1.8f);
                    float allow = wantDist;

                    RaycastHit hit;
                    bool blocked0 = Blocked(basePos, basePos + dir * wantDist, out hit);
                    float allow0 = blocked0 ? Mathf.Clamp(hit.distance - 0.35f, 0.35f, wantDist) : wantDist;

                    // v7.98：贴墙时相机被压到 1 米内，画面就变成一整片墙（视频里那种"贴脸砖墙"）。
                    // 做法：相机退不开就抬高，改成从上方往下看 —— 视野立刻打开，也不会穿进模型。
                    if (allow0 < 1.6f)
                    {
                        Vector3 lifted = basePos + Vector3.up * Mathf.Lerp(0.9f, 0.2f, Mathf.InverseLerp(0.35f, 1.6f, allow0));
                        RaycastHit hit2;
                        float allowLift = wantDist;
                        if (Blocked(lifted, lifted + dir * wantDist, out hit2))
                            allowLift = Mathf.Clamp(hit2.distance - 0.35f, 0.35f, wantDist);
                        if (allowLift > allow0 + 0.1f)
                        {
                            basePos = lifted;
                            allow0 = allowLift;
                            hit = hit2;
                            blocked0 = allowLift < wantDist;
                        }
                    }

                    if (blocked0)
                        // v7.74：最小距离不能大于"墙的距离"。
                        // v7.54 把下限设成 1.6 米，遇到 0.5 米外的墙时会把相机强行放到墙后面
                        // —— 于是看到岩石/天花板的内壁，就是用户说的"上下遮挡"。
                        // 正确做法：贴着墙留 0.35 米，宁可压近也不穿进去；
                        // 压近之后的糊屏由自模的逐部件隐藏（v7.71）兜住。
                        allow = Mathf.Clamp(hit.distance - 0.35f, 0.35f, wantDist);

                    for (int i = 0; i < 6 && InsideGeo(basePos + dir * allow, 0.30f); i++)
                        allow = Mathf.Max(0.35f, allow - 0.6f);

                    // 距离平滑：被挡立刻收，放开时慢慢推远 → 不会每帧在远近之间跳
                    if (allow < camSmooth) camSmooth = allow;
                    else camSmooth = Mathf.Lerp(camSmooth, allow, 4f * Time.deltaTime);

                    // v7.17：彻底去掉"自动切一称"。
                    // 之前只要相机被墙挤到 0.6 米以内（贴墙转身必然发生）就跳一称，
                    // 胡桃夹子一回头、相机绕到墙里就中招。用户要的是"永远别自己切"。
                    // 现在三称恒为三称：相机被挤到多近都留在三称（自模隐藏会接管糊屏），
                    // 想切一称按 F8，或者在墙边用 F9 把视距调小。
                    pos = basePos + dir * camSmooth;
                }
                else
                {
                    pos = FirstPersonPos(rot);   // F8 第一人称
                }

                wantCamPos = pos;
                wantCamRot = rot;
                wantCamValid = true;

                // 套到"正在用的那台相机"上
                if (gameCam != null)
                {
                    gameCam.transform.position = pos;
                    gameCam.transform.rotation = rot;
                }
                else if (myCam != null)
                {
                    myCam.transform.position = pos;
                    myCam.transform.rotation = rot;
                    if (followAudio) PoseAudioListener(pos, rot);
                }

                if (lightRig != null)
                {
                    lightRig.transform.position = pos;
                    lightRig.transform.rotation = rot;
                }
                if (fillLight != null) fillLight.transform.position = focus;   // 补光照怪，不照相机
            }
            catch (Exception) { }
        }

        // 焦心：优先取敌人模型的包围盒中心。写死"脚下 +1.5 米"对蜘蛛这种体型完全不准。
        // 体型半径（水平方向）：取碰撞体包围盒长宽的一半。
        // 蜘蛛这类怪体型很大，固定 6 米相机距离会直接埋进腿里 —— 满屏黑色腿就是这个。
        private float BodyRadius(EnemyAI e)
        {
            try
            {
                if (e == null) return 0.5f;
                Collider c = e.GetComponentInChildren<Collider>();
                if (c != null)
                {
                    Vector3 sz = c.bounds.size;
                    return Mathf.Clamp(Mathf.Max(sz.x, sz.z) * 0.5f, 0.4f, 4f);
                }
                Renderer r = e.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    Vector3 sz = r.bounds.size;
                    return Mathf.Clamp(Mathf.Max(sz.x, sz.z) * 0.45f, 0.4f, 4f);
                }
            }
            catch (Exception) { }
            return 0.5f;
        }

        // 焦点高度：附身时按体型算一次。
        // 之前每帧读 Renderer.bounds.center，蜘蛛这种带动画的蒙皮模型包围盒会随腿摆动/爬墙
        // 剧烈变化，焦点跟着跳 → 镜头就"飞"了。现在固定在我们自己的虚拟坐标上。
        // 相机绕哪个高度转。
        // v7.38：原来取"第一个 Collider 高度的一半"，胡桃夹子的碰撞体是矮胶囊（约 2.2 米），
        // 焦点就算成 1.1 米 —— 相机绕腰转、平视过去，正好被它举在胸前/肩上的枪横着挡死。
        // 现在改成"所有渲染器合并包围盒的 65%"，再夹到 0.9~2.4 米：视线落在胸口以上、枪之上。
        private float FocusHeight(EnemyAI e)
        {
            try
            {
                if (e == null) return 1.0f;
                float baseY = e.transform.position.y;
                bool has = false;
                Bounds b = default(Bounds);

                Renderer[] rs = e.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null) continue;
                    Bounds rb;
                    try { rb = rs[i].bounds; } catch (Exception) { continue; }
                    if (rb.size.y < 0.05f) continue;
                    if (!has) { b = rb; has = true; }
                    else b.Encapsulate(rb);
                }
                if (has && b.size.y > 0.3f)
                    return Mathf.Clamp((b.max.y - baseY) * 0.65f, 0.9f, 2.4f);

                Collider c = e.GetComponentInChildren<Collider>();
                if (c != null && c.bounds.size.y > 0.3f)
                    return Mathf.Clamp(c.bounds.size.y * 0.65f, 0.9f, 2.4f);
            }
            catch (Exception) { }
            return 1.2f;
        }

        private Vector3 FocusPoint()
        {
            return virtualPos + Vector3.up * focusHeight;
        }

        // 一称眼位：抬到身体上部、再沿视线前移一个体型半径，保证镜头在模型外面。
        // 直接放 focus（身体中心）会看到自己模型的内部 —— 视频里那块粉白大块就是它。
        private Vector3 FirstPersonPos(Quaternion rot)
        {
            float up = footOffset + Mathf.Clamp(focusHeight, 0.6f, 1.6f);
            float fwd = Mathf.Clamp(bodyRadius * 1.2f, 0.6f, 3.0f);
            return virtualPos + Vector3.up * up + rot * Vector3.forward * fwd;
        }

        // 这个点是不是已经埋在几何里（忽略被附身的怪和自己的人物，否则永远判"被挡"）
        private bool InsideGeo(Vector3 p, float radius)
        {
            try
            {
                int n = Physics.OverlapSphereNonAlloc(p, radius, colBuf,
                                                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (n <= 0) return false;

                Transform enemyRoot = target != null ? target.transform.root : null;
                Transform meRoot = null;
                PlayerControllerB lp = LocalPlayer();
                if (lp != null) meRoot = lp.transform.root;

                for (int i = 0; i < n && i < colBuf.Length; i++)
                {
                    if (colBuf[i] == null) continue;
                    Transform r = colBuf[i].transform.root;
                    if (enemyRoot != null && r == enemyRoot) continue;
                    if (meRoot != null && r == meRoot) continue;
                    if (colBuf[i].GetComponentInParent<PlayerControllerB>() != null) continue;   // 玩家不算几何体
                    if (enemyCols.Contains(colBuf[i])) continue;   // 查表
                    if (IsEnemyBody(colBuf[i])) continue;          // 兜底
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        // ---------------- UI ----------------
        private void OnGUI()
        {
            try
            {
                EnsureSkin();
                if (cjkSkin != null) GUI.skin = cjkSkin;

                string line1 = "[GhostPush v0.23beta] " + (attached ? "已附身  " : "待机  ") + status
                               + (attached ? ("  ［" + moveProfileName + " " + speed.ToString("0.#") + "速"
                                              + (freeMode ? " 自由" : "")
                                              + (allowJump ? "" : " 禁跳")
                                              + (followPlayer ? " 本体跟随" : "")
                                              + (stealthApplied ? (ghostMode ? " 隐形·假坐标" : " 隐形") : "")
                                              + (stealthOn && !stealthWanted ? " 对怪隐身" : "")
                                              + (lowProfile ? " 低暴露" : "")
                                              + (freezeWrite ? " 冻结" : "")
                                              + (debugNet ? (" 枪:" + GunBrief()) : "")
                                              + "］") : "")
                               + (IsHostCached ? "" : ("  " + netSync));
                // v8.03：按键表默认收起，只留一行状态；按 F2 展开。
                string line2 = showKeyHelp
                    ? "F1 面板   F2 键位   F3 选怪   F4 换一只   F5 附身/退出   F6 本体跟随   F7 视距   F8 怪飞   F9 隐形   F10 网络   F11 胡桃夹子狂暴   F12 冻结     3 移速   4 脱困   5 低暴露   6 抢权   7 全抢     PgUp/PgDn 亮度   END 卸载"
                    : "";

                GUI.color = attached ? Color.green : Color.white;
                GUI.Label(new Rect(10f, 24f, 1800f, 22f), line1);
                if (showKeyHelp)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.65f);
                    GUI.Label(new Rect(10f, 46f, 1800f, 22f), line2);
                }
                GUI.color = Color.white;

                if (showPicker)
                {
                    ApplyCursorState();
                    if (useNewUI) DrawNewPicker();
                    else pickerRect = GUILayout.Window(UiPickerWindowId, pickerRect, DrawPicker, "选怪（F3）");
                }
                if (showHack)
                {
                    ApplyCursorState();
                    if (useNewUI) DrawNewHack();                                    // 新 UI（GhostPushUI.cs）
                    else hackRect = GUILayout.Window(0x9A33, hackRect, DrawHack, "作弊面板（F1）");
                }
            }
            catch (Exception) { }
        }


        private void DrawPicker(int id)
        {
            try
            {
                PlayerControllerB lp = LocalPlayer();
                Vector3 me = lp != null ? lp.transform.position : Vector3.zero;

                GUILayout.Label("点击名字即可附身。当前：" + (target != null ? target.GetType().Name : "无"));
                pickerScroll = GUILayout.BeginScrollView(pickerScroll, GUILayout.Height(380f));

                EnemyAI[] all = GetEnemies(false);
                int shown = 0;
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        EnemyAI e = all[i];
                        if (e == null || EnemyDead(e)) continue;   // 死的不显示
                        shown++;
                        float d = Vector3.Distance(me, e.transform.position);
                        string label = e.GetType().Name + "   " + d.ToString("0") + " 米";
                        if (target == e) label = "＞ " + label;
                        if (GUILayout.Button(label))
                        {
                            AttachTo(e);
                            showPicker = false;
                        }
                    }
                }
                if (shown == 0) GUILayout.Label("本关没有活着的怪物");
                GUILayout.EndScrollView();
                if (GUILayout.Button("关闭")) showPicker = false;
            }
            catch (Exception) { }
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }
    }
}
