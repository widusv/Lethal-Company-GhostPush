// .NET Framework 4.0 系列 csc.exe（C# 5），MG 指向游戏的 Managed 目录。
// 在本目录以 cmd 编译。最后三行额外的模块引用来自宿主 GhostPush.cs。
// csc.exe /nologo /langversion:5 /target:library /codepage:65001 /out:GhostPush.dll ^
//   /r:"%MG%\Assembly-CSharp.dll" /r:"%MG%\UnityEngine.dll" /r:"%MG%\UnityEngine.CoreModule.dll" ^
//   /r:"%MG%\UnityEngine.IMGUIModule.dll" /r:"%MG%\UnityEngine.UIModule.dll" ^
//   /r:"%MG%\UnityEngine.TextRenderingModule.dll" /r:"%MG%\netstandard.dll" ^
//   /r:"%MG%\UnityEngine.InputLegacyModule.dll" /r:"%MG%\UnityEngine.AIModule.dll" ^
//   /r:"%MG%\UnityEngine.PhysicsModule.dll" /r:"%MG%\UnityEngine.AudioModule.dll" ^
//   /r:"%MG%\UnityEngine.AnimationModule.dll" /r:"%MG%\Unity.Netcode.Runtime.dll" GhostPush.cs GhostPushUI.cs

using System.Collections.Generic;
using UnityEngine;

namespace GhostPush
{
    public partial class GhostPushBehaviour
    {
        private const int UiWidth = 600;
        private const int UiHeight = 720;
        private const int UiContentWidth = 556;
        private const int UiGroupGap = 18;
        private const int UiColumnGap = 12;
        private const int UiStatusRowHeight = 26;
        private const int UiStatusPadding = 16;
        private const int UiToggleHeight = 44;
        private const int UiRowGap = 6;
        private const int UiMetricsHeight = 46;
        private const int UiActionHeight = 40;
        private const int UiKeyTableHeight = 212;
        private const string UiPositionX = "gp_uiX";
        private const string UiPositionY = "gp_uiY";

        private static readonly Color UiBorder = new Color32(40, 42, 53, 255);
        private static readonly Color UiBackground = new Color32(15, 17, 22, 255);
        private static readonly Color UiSurface = new Color32(23, 24, 33, 255);
        private static readonly Color UiDivider = new Color32(32, 34, 44, 255);
        private static readonly Color UiControl = new Color32(30, 32, 43, 255);
        private static readonly Color UiText = new Color32(234, 236, 244, 255);
        private static readonly Color UiMuted = new Color32(175, 178, 192, 255);
        private static readonly Color UiAccent = new Color32(118, 151, 255, 255);
        private static readonly Color UiTrackOn = new Color32(77, 119, 246, 255);
        private static readonly Color UiTrackOff = new Color32(13, 16, 23, 255);
        private static readonly Color UiKnobOn = new Color32(248, 250, 255, 255);
        private static readonly Color UiKnobOff = new Color32(139, 148, 160, 255);
        private static readonly Color UiClose = new Color32(52, 38, 47, 255);

        private static readonly string[,] UiKeyBindings =
        {
            { "F1", "面板" }, { "F2", "键位" }, { "F3", "选怪" },
            { "F4", "换一只" }, { "F5", "附身/退出" }, { "F6", "本体跟随" },
            { "F7", "视距" }, { "F8", "怪飞" }, { "F9", "隐形" },
            { "F10", "网络" }, { "F11", "胡桃夹子狂暴" }, { "F12", "冻结" },
            { "3", "移速" }, { "4", "脱困" }, { "5", "低暴露" },
            { "6", "抢权" }, { "7", "全抢" }, { "PgUp/PgDn", "亮度" },
            { "END", "卸载" }
        };

        private Rect uiWindow;
        private Vector2 uiScroll;
        private bool uiPositionDirty;
        private GUI.WindowFunction uiWindowFunction;
        private Texture2D uiTrackTexture;
        private Texture2D uiKnobTexture;
        private GUIStyle uiRoundedStyle;
        private GUIStyle uiTitleStyle;
        private GUIStyle uiCurrentStyle;
        private GUIStyle uiTextStyle;
        private GUIStyle uiMutedStyle;
        private GUIStyle uiCenterStyle;
        private GUIStyle uiValueStyle;
        private GUIStyle uiCloseStyle;
        private GUIStyle uiScrollbarStyle;

        // ===== 开关切换动画（v0.20）=====
        // 圆点位置和颜色共用一个 0..1 的进度值；每帧只在第一次 Repaint 推进一次，
        // 否则 OnGUI 一帧多次调用会让动画速度翻倍。
        private readonly Dictionary<string, float> switchProgress = new Dictionary<string, float>();
        private int lastSwitchRepaintFrame = -1;
        private bool advanceSwitchAnimation;
        private bool syncSwitchAnimation;
        private float switchAnimationStep;

        private float GetSwitchProgress(string key, bool enabled)
        {
            float target = enabled ? 1f : 0f;
            float progress;
            if (!switchProgress.TryGetValue(key, out progress) || syncSwitchAnimation)
                progress = target;                       // 首次出现 / 面板重新打开：直接对齐真实状态，不滑动
            else if (advanceSwitchAnimation)
                progress = Mathf.MoveTowards(progress, target, switchAnimationStep);

            switchProgress[key] = progress;
            return Mathf.SmoothStep(0f, 1f, progress);
        }

        private void DrawNewHack()
        {
            if (uiWindowFunction == null)
                InitializeGhostPushUi();

            // 每帧只在第一次 Repaint 推进一步；帧号不连续（面板刚重新打开）就直接对齐
            int frame = Time.frameCount;
            advanceSwitchAnimation = Event.current.type == EventType.Repaint
                && frame != lastSwitchRepaintFrame;
            syncSwitchAnimation = false;
            if (advanceSwitchAnimation)
            {
                syncSwitchAnimation = frame != lastSwitchRepaintFrame + 1;
                lastSwitchRepaintFrame = frame;
                switchAnimationStep = Time.unscaledDeltaTime * 8f;   // 8 ≈ 125ms 走完
            }

            uiWindow.height = Mathf.Min(UiHeight, Screen.height);
            Vector2 previousPosition = uiWindow.position;
            EventType eventType = Event.current.rawType;
            Color previousColor = GUI.color;
            Color previousBackground = GUI.backgroundColor;
            Color previousContent = GUI.contentColor;
            GUI.color = Color.white;
            GUI.backgroundColor = Color.white;
            GUI.contentColor = Color.white;
            try
            {
                uiWindow = GUI.Window(GetInstanceID(), uiWindow, uiWindowFunction, GUIContent.none, GUIStyle.none);
            }
            finally
            {
                GUI.color = previousColor;
                GUI.backgroundColor = previousBackground;
                GUI.contentColor = previousContent;
            }

            ClampUiWindowPosition();
            if (previousPosition.x != uiWindow.x || previousPosition.y != uiWindow.y)
            {
                PlayerPrefs.SetFloat(UiPositionX, uiWindow.x);
                PlayerPrefs.SetFloat(UiPositionY, uiWindow.y);
                uiPositionDirty = true;
            }
            bool finishedDrag = eventType == EventType.MouseUp
                || (eventType == EventType.Repaint && GUIUtility.hotControl == 0);
            if (uiPositionDirty && finishedDrag)
            {
                PlayerPrefs.Save();
                uiPositionDirty = false;
            }
        }

        private void InitializeGhostPushUi()
        {
            uiWindow = new Rect(PlayerPrefs.GetFloat(UiPositionX, 24), PlayerPrefs.GetFloat(UiPositionY, 24),
                UiWidth, Mathf.Min(UiHeight, Screen.height));
            ClampUiWindowPosition();

            const int cornerRadius = 8;
            uiRoundedStyle = new GUIStyle();
            uiRoundedStyle.normal.background = CreateUiRoundedTexture(32, 32, cornerRadius);
            uiRoundedStyle.border = new RectOffset(cornerRadius, cornerRadius, cornerRadius, cornerRadius);
            uiTrackTexture = CreateUiRoundedTexture(40, 22, 11);
            uiKnobTexture = CreateUiRoundedTexture(32, 32, 16);

            uiTitleStyle = CreateUiLabel(16, UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            uiCurrentStyle = CreateUiLabel(15, UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            uiTextStyle = CreateUiLabel(15, UiText, TextAnchor.MiddleLeft, FontStyle.Normal);
            uiMutedStyle = CreateUiLabel(15, UiMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            uiCenterStyle = CreateUiLabel(15, UiText, TextAnchor.MiddleCenter, FontStyle.Normal);
            uiValueStyle = CreateUiLabel(15, UiAccent, TextAnchor.MiddleCenter, FontStyle.Normal);
            uiCloseStyle = CreateUiLabel(15, new Color32(245, 184, 184, 255), TextAnchor.MiddleCenter, FontStyle.Normal);
            uiScrollbarStyle = new GUIStyle(GUI.skin.verticalScrollbar);
            uiScrollbarStyle.fixedWidth = 14;
            uiScrollbarStyle.margin = new RectOffset(2, 0, 0, 0);
            uiWindowFunction = DrawGhostPushWindow;
        }

        private void ClampUiWindowPosition()
        {
            uiWindow.x = Mathf.Clamp(uiWindow.x, 0, Mathf.Max(0, Screen.width - uiWindow.width));
            uiWindow.y = Mathf.Clamp(uiWindow.y, 0, Mathf.Max(0, Screen.height - uiWindow.height));
        }

        private static Texture2D CreateUiRoundedTexture(int width, int height, int radius)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x + 0.5f - Mathf.Clamp(x + 0.5f, radius, width - radius);
                    float dy = y + 0.5f - Mathf.Clamp(y + 0.5f, radius, height - radius);
                    float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static GUIStyle CreateUiLabel(int size, Color color, TextAnchor alignment, FontStyle weight)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.padding = new RectOffset();
            style.alignment = alignment;
            style.fontSize = size;
            style.fontStyle = weight;
            style.clipping = TextClipping.Clip;
            style.wordWrap = false;
            style.richText = false;
            style.normal.textColor = color;
            return style;
        }

        private void DrawGhostPushWindow(int id)
        {
            DrawUiSurface(new Rect(0, 0, UiWidth, uiWindow.height), UiBorder);
            DrawUiSurface(new Rect(1, 1, UiWidth - 2, uiWindow.height - 2), UiBackground);
            DrawUiTexture(new Rect(16, 14, 3, 20), Texture2D.whiteTexture, UiAccent);
            GUI.Label(new Rect(29, 6, 260, 36), "GhostPush", uiTitleStyle);
            DrawUiTexture(new Rect(1, 47, UiWidth - 2, 1), Texture2D.whiteTexture, UiDivider);

            bool hasTarget = target != null;
            int targetRows = 1;
            if (hasTarget)
            {
                targetRows = 0;
                if (!string.IsNullOrEmpty(targetInfoA)) targetRows++;
                if (!string.IsNullOrEmpty(targetInfoB)) targetRows++;
                if (!string.IsNullOrEmpty(targetInfoC)) targetRows++;
            }
            int statusHeight = UiStatusPadding * 2 + (5 + targetRows) * UiStatusRowHeight;
            int optionsTop = statusHeight + UiGroupGap;
            int metricsTop = optionsTop + 5 * UiToggleHeight + 3 * UiRowGap + UiGroupGap;
            int actionsTop = metricsTop + UiMetricsHeight + UiGroupGap;
            int keysTop = actionsTop + 2 * UiActionHeight + UiRowGap + UiGroupGap;
            bool keysExpanded = showKeyHelp;
            int contentHeight = keysTop + UiActionHeight + (keysExpanded ? UiRowGap + UiKeyTableHeight : 0);

            uiScroll = GUI.BeginScrollView(new Rect(14, 60, UiWidth - 28, Mathf.Max(0, uiWindow.height - 72)),
                uiScroll, new Rect(0, 0, UiContentWidth, contentHeight), false, false, GUIStyle.none, uiScrollbarStyle);
            try
            {
                DrawUiStatus(statusHeight, hasTarget);
                DrawUiOptions(optionsTop);
                DrawUiMetrics(metricsTop);
                DrawUiActions(actionsTop);
                DrawUiKeySheet(keysTop, keysExpanded);
            }
            finally
            {
                GUI.EndScrollView();
            }

            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }

        private void DrawUiStatus(int height, bool hasTarget)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            DrawUiSurface(new Rect(0, 0, UiContentWidth, height), UiSurface);
            int y = UiStatusPadding;
            string current = attached ? "已附身 " + (hasTarget ? target.GetType().Name : "?") : "待机";
            string lag = fakeLagTicks > 0 ? fakeLagTicks + " tick（" + fakeLagTicks * 50 + "ms）" : "关";
            DrawUiStatusLine(ref y, "当前：" + current + "   " + speed.ToString("0.#") + "速   "
                + (freeMode ? "自由飞" : "地面"), uiCurrentStyle);
            DrawUiStatusLine(ref y, "网络：" + (IsHostCached ? "房主（服务器权威）" : netSync), uiTextStyle);
            DrawUiStatusLine(ref y, "隐形：" + (stealthApplied ? "开" : "关") + "   假卡：" + lag, uiTextStyle);
            DrawUiStatusLine(ref y, "对怪隐身：" + (stealthOn ? "开" : "关") + "   转身速度："
                + turnSpeed.ToString("0") + "°/s   胡桃夹子狂暴：" + (rageMode ? "开(F11)" : "关(F11)"), uiTextStyle);
            DrawUiTexture(new Rect(14, y, UiContentWidth - 28, 1), Texture2D.whiteTexture, UiDivider);

            if (hasTarget)
            {
                DrawUiStatusLine(ref y, targetInfoA, uiTextStyle);
                DrawUiStatusLine(ref y, targetInfoB, uiTextStyle);
                DrawUiStatusLine(ref y, targetInfoC, uiTextStyle);
            }
            else
            {
                DrawUiStatusLine(ref y, "目标：无", uiTextStyle);
            }
            DrawUiStatusLine(ref y, "本体：" + (followPlayer ? "跟随怪移动" : "钉在原地")
                + "   低暴露：" + (lowProfile ? "开" : "关"), uiTextStyle);
        }

        private static void DrawUiStatusLine(ref int y, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text))
                return;
            GUI.Label(new Rect(14, y, UiContentWidth - 28, UiStatusRowHeight), text, style);
            y += UiStatusRowHeight;
        }

        private void DrawUiOptions(int top)
        {
            const int width = (UiContentWidth - UiColumnGap) / 2;
            const int right = width + UiColumnGap;
            const int row = UiToggleHeight + UiRowGap;
            if (DrawUiToggle(new Rect(0, top, width, UiToggleHeight), "无敌", godBody))
            {
                godBody = !godBody;
                ToggleGod(godBody);
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top, width, UiToggleHeight), "隐形", ghostWanted))
                SetGhostCombo(!ghostWanted);

            if (DrawUiToggle(new Rect(0, top + row, width, UiToggleHeight), "上报假坐标", hideBody))
            {
                hideBody = !hideBody;
                hideBodyStatic = hideBody;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top + row, width, UiToggleHeight), "附身时对怪隐身", monsterStealth))
            {
                monsterStealth = !monsterStealth;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(0, top + 2 * row, width, UiToggleHeight), "死亡自动退出附身", autoDetachOnDeath))
            {
                autoDetachOnDeath = !autoDetachOnDeath;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top + 2 * row, width, UiToggleHeight), "自动拉黑", autoBlacklist))
            {
                autoBlacklist = !autoBlacklist;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(0, top + 3 * row, width, UiToggleHeight), "胡桃夹子狂暴（F11）", rageMode))
            {
                rageMode = !rageMode;
                rageModeStatic = rageMode;
                SaveCfg();
            }
            DrawUiFakeLag(right, top + 3 * row, width);
        }

        private void DrawUiFakeLag(int x, int y, int width)
        {
            Rect group = new Rect(x, y, width, 2 * UiToggleHeight);
            Rect switchRow = new Rect(x, y, width, UiToggleHeight);
            DrawUiSurface(group, UiSurface);
            if (DrawUiToggleContent(switchRow, "假卡", fakeLagTicks > 0))
            {
                fakeLagTicks = fakeLagTicks > 0 ? 0 : 5;
                fakeLagTicksStatic = fakeLagTicks;
                SaveCfg();
            }

            int durationTop = y + UiToggleHeight;
            DrawUiTexture(new Rect(x + 12, durationTop, width - 24, 1), Texture2D.whiteTexture, UiDivider);
            GUI.Label(new Rect(x + 22, durationTop, 104, UiToggleHeight), "卡住时长", uiMutedStyle);
            int delta = DrawUiStepper(new Rect(x + width - 144, durationTop + 7, 132, 30), fakeLagTicks * 50 + " ms");
            if (delta != 0)
            {
                fakeLagTicks = Mathf.Clamp(fakeLagTicks + delta, 0, 15);
                fakeLagTicksStatic = fakeLagTicks;
                SaveCfg();
            }
        }

        private bool DrawUiToggle(Rect rect, string label, bool enabled)
        {
            DrawUiSurface(rect, UiSurface);
            return DrawUiToggleContent(rect, label, enabled);
        }

        private bool DrawUiToggleContent(Rect rect, string label, bool enabled)
        {
            GUI.Label(new Rect(rect.x + 12, rect.y, rect.width - 72, rect.height), label, uiTextStyle);

            if (Event.current.type == EventType.Repaint)
            {
                float x = rect.xMax - 52;
                float y = rect.y + (rect.height - 22) * 0.5f;
                float t = GetSwitchProgress(label, enabled);
                float knobX = x + Mathf.Lerp(2f, 20f, t);

                DrawUiTexture(new Rect(x, y, 40, 22), uiTrackTexture, Color.Lerp(UiTrackOff, UiTrackOn, t));
                DrawUiTexture(new Rect(knobX, y + 2, 18, 18), uiKnobTexture, Color.Lerp(UiKnobOff, UiKnobOn, t));
            }

            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawUiMetrics(int y)
        {
            int step = DrawUiMetric(new Rect(0, y, 168, UiMetricsHeight), "移速", speed.ToString("0.#"), 98);
            if (step != 0)
            {
                speedIdx = Mathf.Clamp(speedIdx + step, 0, speedSteps.Length - 1);
                speed = speedSteps[speedIdx];
                SaveCfg();
            }
            step = DrawUiMetric(new Rect(180, y, 208, UiMetricsHeight), "转身速度", turnSpeed.ToString("0") + "°/s", 120);
            if (step != 0)
            {
                turnSpeed = Mathf.Clamp(turnSpeed + step * 60, 120f, 1440f);
                SaveCfg();
            }
            step = DrawUiMetric(new Rect(400, y, 156, UiMetricsHeight), "亮度", brightLevel.ToString(), 90);
            if (step != 0)
            {
                brightLevel = Mathf.Clamp(brightLevel + step, 0, 3);
                ApplyBrightness();
                SaveCfg();
            }
        }

        private int DrawUiMetric(Rect rect, string label, string value, int stepperWidth)
        {
            const int rightPadding = 10;
            DrawUiSurface(rect, UiSurface);
            GUI.Label(new Rect(rect.x + 10, rect.y, rect.width - stepperWidth - 24, rect.height), label, uiTextStyle);
            return DrawUiStepper(new Rect(rect.xMax - stepperWidth - rightPadding, rect.y + 8, stepperWidth, 30), value);
        }

        private int DrawUiStepper(Rect rect, string value)
        {
            const int buttonWidth = 27;
            Rect minus = new Rect(rect.x, rect.y, buttonWidth, rect.height);
            Rect plus = new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rect.height);
            bool decrement = DrawUiButton(minus, "−", UiControl, uiCenterStyle);
            bool increment = DrawUiButton(plus, "+", UiControl, uiCenterStyle);
            GUI.Label(new Rect(minus.xMax, rect.y, rect.width - 2 * buttonWidth, rect.height), value, uiValueStyle);
            return decrement ? -1 : (increment ? 1 : 0);
        }

        private void DrawUiActions(int y)
        {
            const int width = (UiContentWidth - 2 * UiColumnGap) / 3;
            const int secondX = width + UiColumnGap;
            const int thirdX = secondX + width + UiColumnGap;
            if (DrawUiButton(new Rect(0, y, width, UiActionHeight), "刷胡桃夹子", UiControl, uiCenterStyle))
                SpawnNutcracker();
            if (DrawUiButton(new Rect(secondX, y, width, UiActionHeight), "传怪到面前", UiControl, uiCenterStyle))
                TeleportEnemyToMe();
            if (DrawUiButton(new Rect(thirdX, y, UiContentWidth - thirdX, UiActionHeight), "传本体到怪", UiControl, uiCenterStyle))
                TeleportBodyToTarget();

            const int halfWidth = (UiContentWidth - UiColumnGap) / 2;
            int lowerY = y + UiActionHeight + UiRowGap;
            if (DrawUiButton(new Rect(0, lowerY, halfWidth, UiActionHeight), "刷屏顶掉提示", UiControl, uiCenterStyle))
                FloodChat(8);
            if (DrawUiButton(new Rect(halfWidth + UiColumnGap, lowerY, halfWidth, UiActionHeight), "关闭面板", UiClose, uiCloseStyle))
            {
                showHack = false;
                ApplyCursorState();
            }
        }

        private bool DrawUiButton(Rect rect, string label, Color fill, GUIStyle style)
        {
            DrawUiSurface(rect, fill);
            GUI.Label(rect, label, style);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawUiKeySheet(int top, bool expanded)
        {
            Rect heading = new Rect(0, top, UiContentWidth, UiActionHeight);
            DrawUiSurface(heading, UiSurface);
            GUI.Label(new Rect(12, top, 130, UiActionHeight), "F2  键位", uiTextStyle);
            GUI.Label(new Rect(UiContentWidth - 34, top, 22, UiActionHeight), expanded ? "−" : "+", uiValueStyle);
            if (GUI.Button(heading, GUIContent.none, GUIStyle.none))
                showKeyHelp = !expanded;

            if (!expanded)
                return;

            int tableTop = top + UiActionHeight + UiRowGap;
            DrawUiSurface(new Rect(0, tableTop, UiContentWidth, UiKeyTableHeight), UiSurface);
            for (int i = 0; i < UiKeyBindings.GetLength(0); i++)
            {
                int x = 10 + i % 3 * 182;
                int y = tableTop + 8 + i / 3 * 28;
                string key = UiKeyBindings[i, 0];
                int keyWidth = key.Length > 3 ? 94 : 78;
                DrawUiSurface(new Rect(x, y + 2, keyWidth, 24), UiControl);
                GUI.Label(new Rect(x, y, keyWidth, 28), key, uiValueStyle);
                GUI.Label(new Rect(x + keyWidth + 6, y, 172 - keyWidth, 28), UiKeyBindings[i, 1], uiMutedStyle);
            }
        }

        private void DrawUiSurface(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            GUI.color = color;
            uiRoundedStyle.Draw(rect, GUIContent.none, false, false, false, false);
            GUI.color = Color.white;
        }

        private static void DrawUiTexture(Rect rect, Texture2D texture, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = Color.white;
        }
    }
}
