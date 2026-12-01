// .NET Framework 4.0 系列 csc.exe（C# 5），MG 指向游戏的 Managed 目录。
// 在本目录以 cmd 编译。最后三行额外的模块引用来自宿主 GhostPush.cs。
// 宿主在处理快捷键时写入 lastHotkeyName 和基于 Time.unscaledTime 的 lastHotkeyTime。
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
        private const int UiGroupTitleHeight = 24;
        private const int UiScrollbarWidth = 4;
        private const int UiPickerWindowId = 0x9A31;
        private const int UiPickerWidth = 420;
        private const int UiPickerHeight = 500;
        private const int UiPickerPadding = 14;
        private const float UiHotkeyDuration = 0.3f;
        private const float UiValueFlashDuration = 0.25f;
        private const float UiFadeDuration = 0.15f;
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
        private const string UiSizePreference = "gp_uiSizeV2";
        private const int UiDefaultSize = 0;
        private const int UiLargeSize = 2;
        private const float UiLargeWidthRatio = 0.51f;
        private const float UiLargeHeightRatio = 0.69f;
        private const int UiSizeButtonWidth = 52;
        private const int UiSizeButtonGap = 4;
        private static readonly string[] UiSizeLabels = { "100%", "中", "大" };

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
        private int uiSize;
        private float uiPanelScale;
        private float uiLayoutScale = 1f;
        private int uiContentWidth;
        private readonly Dictionary<GUIStyle, GUIStyle> uiScaledLabels = new Dictionary<GUIStyle, GUIStyle>();
        private Vector2 uiScroll;
        private bool uiPositionDirty;
        private GUI.WindowFunction uiWindowFunction;
        private GUI.WindowFunction uiPickerWindowFunction;
        private readonly List<EnemyAI> uiPickerEnemies = new List<EnemyAI>();
        private EnemyAI uiPickerPressedEnemy;
        private int uiPickerListFrame = -1;
        private int uiPickerLastDrawFrame = -1;
        private float uiPickerOpenedAt;
        private bool uiPickerBringToFront;
        private Texture2D uiTrackTexture;
        private Texture2D uiTrackOutlineTexture;
        private Texture2D uiKnobTexture;
        private GUIStyle uiRoundedStyle;
        private GUIStyle uiTitleStyle;
        private GUIStyle uiCurrentStyle;
        private GUIStyle uiTextStyle;
        private GUIStyle uiMutedStyle;
        private GUIStyle uiMutedRightStyle;
        private GUIStyle uiCenterStyle;
        private GUIStyle uiValueStyle;
        private GUIStyle uiCloseStyle;
        private GUIStyle uiFlashingValueStyle;
        private GUIStyle uiKeyStyle;
        private GUIStyle uiScrollbarStyle;
        private GUIStyle uiScrollbarThumbStyle;
        private Texture2D uiScrollbarThumb;
        private Texture2D uiScrollbarThumbHover;
        private Rect uiPressedButton;
        private int uiPressedControl;
        private int uiLastDrawFrame = -1;
        private float uiOpenedAt;
        private float uiAlpha;
        private string uiHotkey;
        private float uiHotkeyTime;
        private float uiHotkeyAlpha;
        private bool uiScrollToHotkey;
        private readonly Dictionary<string, float> uiValueFlashTimes = new Dictionary<string, float>();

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
            UpdateUiFeedback(frame);
            advanceSwitchAnimation = Event.current.type == EventType.Repaint
                && frame != lastSwitchRepaintFrame;
            syncSwitchAnimation = false;
            if (advanceSwitchAnimation)
            {
                syncSwitchAnimation = frame != lastSwitchRepaintFrame + 1;
                lastSwitchRepaintFrame = frame;
                switchAnimationStep = Time.unscaledDeltaTime * 8f;   // 8 ≈ 125ms 走完
            }

            Vector2 previousPosition = uiWindow.position;
            uiWindow.size = GetUiWindowSize(Screen.width, Screen.height, uiSize, out uiPanelScale);
            ClampUiWindowPosition(ref uiWindow);
            EventType eventType = Event.current.rawType;
            uiWindow = DrawUiWindow(GetInstanceID(), uiWindow, uiWindowFunction);
            ClampUiWindowPosition(ref uiWindow);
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

        private static Vector2 GetUiWindowSize(int screenWidth, int screenHeight, int size, out float scale)
        {
            float baseWidth = Mathf.Min(UiWidth, screenWidth);
            float baseScale = baseWidth / UiWidth;
            float baseHeight = Mathf.Min(UiHeight * baseScale, screenHeight);
            float largeWidth = Mathf.Max(baseWidth, Mathf.Round(screenWidth * UiLargeWidthRatio));
            float largeHeight = Mathf.Max(baseHeight, Mathf.Round(screenHeight * UiLargeHeightRatio));
            float step = (float)size / UiLargeSize;
            float width = Mathf.Round(Mathf.Lerp(baseWidth, largeWidth, step));
            float height = Mathf.Round(Mathf.Lerp(baseHeight, largeHeight, step));
            scale = Mathf.Max(baseScale, Mathf.Min(width / UiWidth, height / UiHeight));
            return new Vector2(width, height);
        }

        private void DrawNewPicker()
        {
            if (uiPickerWindowFunction == null)
                InitializeGhostPushUi();

            int frame = Time.frameCount;
            if (uiPickerLastDrawFrame < 0 || frame > uiPickerLastDrawFrame + 1)
            {
                uiPickerOpenedAt = Time.unscaledTime;
                uiPickerBringToFront = true;
                uiPickerPressedEnemy = null;
            }
            uiPickerLastDrawFrame = frame;

            pickerRect.width = Mathf.Min(UiPickerWidth, Screen.width);
            pickerRect.height = Mathf.Min(UiPickerHeight, Screen.height);
            ClampUiWindowPosition(ref pickerRect);
            pickerRect = DrawUiWindow(UiPickerWindowId, pickerRect, uiPickerWindowFunction);
            ClampUiWindowPosition(ref pickerRect);
            if (uiPickerBringToFront && Event.current.type == EventType.Repaint)
            {
                GUI.BringWindowToFront(UiPickerWindowId);
                uiPickerBringToFront = false;
            }
        }

        private static Rect DrawUiWindow(int id, Rect rect, GUI.WindowFunction draw)
        {
            Color previousColor = GUI.color;
            Color previousBackground = GUI.backgroundColor;
            Color previousContent = GUI.contentColor;
            GUI.color = Color.white;
            GUI.backgroundColor = Color.white;
            GUI.contentColor = Color.white;
            try
            {
                return GUI.Window(id, rect, draw, GUIContent.none, GUIStyle.none);
            }
            finally
            {
                GUI.color = previousColor;
                GUI.backgroundColor = previousBackground;
                GUI.contentColor = previousContent;
            }
        }

        private void UpdateUiFeedback(int frame)
        {
            float now = Time.unscaledTime;
            bool newHotkey = uiHotkey != lastHotkeyName || uiHotkeyTime != lastHotkeyTime;
            if (uiLastDrawFrame < 0 || frame > uiLastDrawFrame + 1
                || (newHotkey && lastHotkeyName == "F1" && now - lastHotkeyTime < UiHotkeyDuration))
            {
                uiOpenedAt = now;
                uiPressedControl = 0;
            }
            uiLastDrawFrame = frame;
            uiAlpha = Mathf.Clamp01((now - uiOpenedAt) / UiFadeDuration);

            if (newHotkey)
            {
                uiHotkey = lastHotkeyName;
                uiHotkeyTime = lastHotkeyTime;
                uiScrollToHotkey = true;
                if (uiHotkey == "3")
                    uiValueFlashTimes["移速"] = uiHotkeyTime;
                if (uiHotkey == "PgUp" || uiHotkey == "PgDn")
                    uiValueFlashTimes["亮度"] = uiHotkeyTime;
            }
            uiHotkeyAlpha = string.IsNullOrEmpty(uiHotkey)
                ? 0f : Mathf.Clamp01(1f - (now - uiHotkeyTime) / UiHotkeyDuration);
        }

        private void InitializeGhostPushUi()
        {
            uiWindow = new Rect(PlayerPrefs.GetFloat(UiPositionX, 24), PlayerPrefs.GetFloat(UiPositionY, 24), 0, 0);
            int previousSize = PlayerPrefs.GetInt("gp_uiSize", 1);
            uiSize = PlayerPrefs.GetInt(UiSizePreference, previousSize == 2 ? UiLargeSize : UiDefaultSize);
            if (uiSize < UiDefaultSize || uiSize > UiLargeSize)
                uiSize = UiDefaultSize;

            const int cornerRadius = 8;
            uiRoundedStyle = new GUIStyle();
            uiRoundedStyle.normal.background = CreateUiRoundedTexture(32, 32, cornerRadius);
            uiRoundedStyle.border = new RectOffset(cornerRadius, cornerRadius, cornerRadius, cornerRadius);
            uiTrackTexture = CreateUiRoundedTexture(40, 22, 11);
            uiTrackOutlineTexture = CreateUiRoundedTexture(42, 24, 12, Color.white, true);
            uiKnobTexture = CreateUiRoundedTexture(32, 32, 16);

            uiTitleStyle = CreateUiLabel(16, UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            uiCurrentStyle = CreateUiLabel(15, UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            uiTextStyle = CreateUiLabel(15, UiText, TextAnchor.MiddleLeft, FontStyle.Normal);
            uiMutedStyle = CreateUiLabel(15, UiMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            uiMutedRightStyle = CreateUiLabel(15, UiMuted, TextAnchor.MiddleRight, FontStyle.Normal);
            uiCenterStyle = CreateUiLabel(15, UiText, TextAnchor.MiddleCenter, FontStyle.Normal);
            uiValueStyle = CreateUiLabel(15, UiText, TextAnchor.MiddleRight, FontStyle.Normal);
            uiFlashingValueStyle = CreateUiLabel(15, UiAccent, TextAnchor.MiddleRight, FontStyle.Normal);
            uiKeyStyle = CreateUiLabel(15, UiAccent, TextAnchor.MiddleCenter, FontStyle.Normal);
            uiCloseStyle = CreateUiLabel(15, new Color32(245, 184, 184, 255), TextAnchor.MiddleCenter, FontStyle.Normal);
            uiScrollbarStyle = new GUIStyle();
            uiScrollbarStyle.normal.background = CreateUiRoundedTexture(4, 8, 2, UiSurface);
            uiScrollbarStyle.border = new RectOffset(2, 2, 2, 2);
            uiScrollbarThumbStyle = new GUIStyle();
            uiScrollbarThumbStyle.border = new RectOffset(2, 2, 2, 2);
            uiScrollbarThumb = CreateUiRoundedTexture(4, 8, 2, UiDivider);
            uiScrollbarThumbHover = CreateUiRoundedTexture(4, 8, 2, UiMuted);
            uiWindowFunction = DrawGhostPushWindow;
            uiPickerWindowFunction = DrawGhostPushPicker;
        }

        private static void ClampUiWindowPosition(ref Rect window)
        {
            window.x = Mathf.Clamp(window.x, 0, Mathf.Max(0, Screen.width - window.width));
            window.y = Mathf.Clamp(window.y, 0, Mathf.Max(0, Screen.height - window.height));
        }

        private static Texture2D CreateUiRoundedTexture(int width, int height, int radius)
        {
            return CreateUiRoundedTexture(width, height, radius, Color.white);
        }

        private static Texture2D CreateUiRoundedTexture(int width, int height, int radius, Color32 color, bool outline = false)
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
                    float edge = radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(edge);
                    if (outline)
                        alpha -= Mathf.Clamp01(edge - 1f);
                    pixels[y * width + x] = new Color32(color.r, color.g, color.b, (byte)(alpha * color.a));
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
            Color previousColor = GUI.color;
            float previousScale = uiLayoutScale;
            GUI.color = new Color(1f, 1f, 1f, uiAlpha);
            uiLayoutScale = uiPanelScale;
            try
            {
                float width = uiWindow.width / uiLayoutScale;
                float height = uiWindow.height / uiLayoutScale;
                float selectorLeft = width - 14 - UiSizeLabels.Length * UiSizeButtonWidth
                    - (UiSizeLabels.Length - 1) * UiSizeButtonGap;
                uiContentWidth = Mathf.RoundToInt(width) - (UiWidth - UiContentWidth);
                DrawUiWindowContents(width, height, selectorLeft);
                GUI.DragWindow(ScaleUiRect(new Rect(0, 0, selectorLeft - 4, 47)));
            }
            finally
            {
                uiLayoutScale = previousScale;
                GUI.color = previousColor;
            }
        }

        private Rect ScaleUiRect(Rect rect)
        {
            return new Rect(rect.x * uiLayoutScale, rect.y * uiLayoutScale,
                rect.width * uiLayoutScale, rect.height * uiLayoutScale);
        }

        private void DrawUiLabel(Rect rect, string text, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            if (uiLayoutScale != 1f)
            {
                GUIStyle scaled;
                if (!uiScaledLabels.TryGetValue(style, out scaled))
                {
                    scaled = new GUIStyle(style);
                    uiScaledLabels.Add(style, scaled);
                }
                int size = Mathf.Max(1, Mathf.RoundToInt(style.fontSize * uiLayoutScale));
                if (scaled.fontSize != size)
                    scaled.fontSize = size;
                style = scaled;
            }
            GUI.Label(ScaleUiRect(rect), text, style);
        }

        private void DrawUiWindowContents(float width, float height, float selectorLeft)
        {
            DrawUiWindowHeader(width, height, "GhostPush");
            if (IsUiHotkey("F1"))
                DrawUiHotkeyMark(new Rect(3, 6, 260, 36));
            DrawUiSizeSelector(selectorLeft);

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
            int statusTop = UiGroupTitleHeight;
            int optionsTop = statusTop + statusHeight + UiGroupGap + UiGroupTitleHeight;
            int metricsTop = optionsTop + 5 * UiToggleHeight + 3 * UiRowGap + UiGroupGap + UiGroupTitleHeight;
            int actionsTop = metricsTop + UiMetricsHeight + UiGroupGap + UiGroupTitleHeight;
            int keysTop = actionsTop + 2 * UiActionHeight + UiRowGap + UiGroupGap;
            bool keysExpanded = showKeyHelp;
            int contentHeight = keysTop + UiActionHeight + (keysExpanded ? UiRowGap + UiKeyTableHeight : 0);

            Rect viewport = new Rect(14, 60, width - 28, Mathf.Max(0, height - 72));
            Rect scrollbar;
            uiScroll = BeginUiScrollView(viewport, uiScroll, uiContentWidth, contentHeight, out scrollbar);
            try
            {
                DrawUiGroupTitle(statusTop, "状态");
                DrawUiStatus(statusTop, statusHeight, hasTarget);
                DrawUiGroupTitle(optionsTop, "开关");
                DrawUiOptions(optionsTop);
                DrawUiGroupTitle(metricsTop, "数值");
                DrawUiMetrics(metricsTop);
                DrawUiGroupTitle(actionsTop, "操作");
                DrawUiActions(actionsTop);
                DrawUiKeySheet(keysTop, keysExpanded);
            }
            finally
            {
                GUI.EndScrollView();
            }

            uiScroll.y = DrawUiScrollbar(scrollbar, contentHeight, uiScroll.y);
        }

        private void DrawUiSizeSelector(float left)
        {
            for (int i = 0; i < UiSizeLabels.Length; i++)
            {
                bool selected = i == uiSize;
                float x = left + i * (UiSizeButtonWidth + UiSizeButtonGap);
                Rect button = new Rect(x, 10, UiSizeButtonWidth, 28);
                if (DrawUiButton(button, UiSizeLabels[i], selected ? UiSurface : UiControl,
                    selected ? uiKeyStyle : uiCenterStyle) && !selected)
                {
                    uiSize = i;
                    PlayerPrefs.SetInt(UiSizePreference, uiSize);
                    PlayerPrefs.Save();
                }
            }
        }

        private void DrawUiWindowHeader(float width, float height, string title)
        {
            DrawUiSurface(new Rect(0, 0, width, height), UiBorder);
            DrawUiSurface(new Rect(1, 1, width - 2, height - 2), UiBackground);
            DrawUiTexture(new Rect(16, 14, 3, 20), Texture2D.whiteTexture, UiAccent);
            DrawUiLabel(new Rect(29, 6, Mathf.Min(260, width - 29), 36), title, uiTitleStyle);
            DrawUiTexture(new Rect(1, 47, width - 2, 1), Texture2D.whiteTexture, UiDivider);
        }

        private void DrawGhostPushPicker(int id)
        {
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Time.unscaledTime - uiPickerOpenedAt) / UiFadeDuration));
            try
            {
                DrawUiPickerContents();
            }
            finally
            {
                GUI.color = previousColor;
            }
        }

        private void DrawUiPickerContents()
        {
            DrawUiWindowHeader(pickerRect.width, pickerRect.height, "选怪（F3）");
            float width = Mathf.Max(0, pickerRect.width - 2 * UiPickerPadding);
            Rect current = new Rect(UiPickerPadding, 58, width, UiActionHeight);
            DrawUiSurface(current, UiSurface);
            if (Event.current.type == EventType.Repaint)
            {
                string name = target != null ? target.GetType().Name : "无";
                DrawUiLabel(new Rect(current.x + 12, current.y, current.width - 24, current.height),
                    "当前：" + name, uiCurrentStyle);
            }

            const float listTop = 126f;
            float closeTop = pickerRect.height - UiPickerPadding - UiActionHeight;
            float listHeight = Mathf.Max(0f, closeTop - listTop - 12f);
            float listWidth = Mathf.Max(0f, width - UiScrollbarWidth - UiRowGap);
            DrawUiLabel(new Rect(UiPickerPadding + 12, 100, listWidth - 24, 24), "怪物", uiMutedStyle);
            DrawUiLabel(new Rect(UiPickerPadding + 12, 100, listWidth - 24, 24), "距离", uiMutedRightStyle);

            UpdateUiPickerEnemies();
            int contentHeight = UiActionHeight + Mathf.Max(0, uiPickerEnemies.Count - 1) * (UiActionHeight + UiRowGap);
            Rect viewport = new Rect(UiPickerPadding, listTop, width, listHeight);
            Rect scrollbar;
            pickerScroll = BeginUiScrollView(viewport, pickerScroll, listWidth, contentHeight, out scrollbar);
            EnemyAI selected = null;
            try
            {
                if (uiPickerEnemies.Count == 0)
                {
                    Rect empty = new Rect(0, 0, listWidth, UiActionHeight);
                    DrawUiSurface(empty, UiSurface);
                    DrawUiLabel(new Rect(12, 0, listWidth - 24, UiActionHeight), "本关没有活着的怪物", uiMutedStyle);
                }
                else
                {
                    selected = DrawUiPickerRows(listWidth);
                }
            }
            finally
            {
                GUI.EndScrollView();
            }

            pickerScroll.y = DrawUiScrollbar(scrollbar, contentHeight, pickerScroll.y);
            Rect close = new Rect(UiPickerPadding, closeTop, width, UiActionHeight);
            bool closeClicked = DrawUiButton(close, "关闭", UiClose, uiCloseStyle);
            if (selected != null)
                AttachTo(selected);
            if (selected != null || closeClicked)
            {
                showPicker = false;
                uiPickerLastDrawFrame = -1;
                uiPickerPressedEnemy = null;
                ApplyCursorState();
            }
            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }

        private void UpdateUiPickerEnemies()
        {
            int frame = Time.frameCount;
            if (frame == uiPickerListFrame)
                return;
            uiPickerListFrame = frame;
            uiPickerEnemies.Clear();
            EnemyAI[] enemies = GetEnemies(false);
            if (enemies == null)
                return;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyAI enemy = enemies[i];
                if (enemy != null && !EnemyDead(enemy))
                    uiPickerEnemies.Add(enemy);
            }
        }

        private EnemyAI DrawUiPickerRows(float width)
        {
            EventType type = Event.current.rawType;
            bool repaint = Event.current.type == EventType.Repaint;
            Vector3 playerPosition = Vector3.zero;
            if (repaint)
            {
                GameNetcodeStuff.PlayerControllerB player = LocalPlayer();
                if (player != null)
                    playerPosition = player.transform.position;
            }

            EnemyAI selected = null;
            for (int i = 0; i < uiPickerEnemies.Count; i++)
            {
                EnemyAI enemy = uiPickerEnemies[i];
                Rect row = new Rect(0, i * (UiActionHeight + UiRowGap), width, UiActionHeight);
                bool current = enemy != null && enemy == target;
                int previousControl = GUIUtility.hotControl;
                float offset;
                bool clicked = DrawUiButtonBackground(row, current ? UiSurface : UiControl, out offset);
                if (type == EventType.MouseDown && GUIUtility.hotControl != 0 && GUIUtility.hotControl != previousControl)
                    uiPickerPressedEnemy = enemy;
                if (clicked && enemy != null && enemy == uiPickerPressedEnemy && !EnemyDead(enemy))
                    selected = enemy;
                if (!repaint || enemy == null)
                    continue;

                if (current)
                    DrawUiTexture(new Rect(0, row.y + 5, 3, row.height - 10), Texture2D.whiteTexture, UiAccent);
                DrawUiLabel(new Rect(12, row.y + offset, width - 108, row.height), enemy.GetType().Name,
                    current ? uiCurrentStyle : uiTextStyle);
                string distance = Vector3.Distance(playerPosition, enemy.transform.position).ToString("0") + " 米";
                DrawUiLabel(new Rect(width - 88, row.y + offset, 76, row.height), distance, uiMutedRightStyle);
            }
            if (type == EventType.MouseUp)
                uiPickerPressedEnemy = null;
            return selected;
        }

        private void DrawUiGroupTitle(int contentTop, string title)
        {
            int top = contentTop - UiGroupTitleHeight;
            DrawUiLabel(new Rect(0, top, 32, UiGroupTitleHeight), title, uiMutedStyle);
            DrawUiTexture(new Rect(42, top + UiGroupTitleHeight / 2, uiContentWidth - 42, 1),
                Texture2D.whiteTexture, UiDivider);
        }

        private Vector2 BeginUiScrollView(Rect viewport, Vector2 scroll, float contentWidth, float contentHeight,
            out Rect scrollbar)
        {
            scrollbar = new Rect(viewport.xMax - UiScrollbarWidth, viewport.y, UiScrollbarWidth, viewport.height);
            viewport.width = Mathf.Max(0f, viewport.width - UiScrollbarWidth);
            scroll.y = Mathf.Clamp(scroll.y, 0f, Mathf.Max(0f, contentHeight - viewport.height));
            Rect content = ScaleUiRect(new Rect(0, 0, contentWidth, contentHeight));
            return GUI.BeginScrollView(ScaleUiRect(viewport), scroll * uiLayoutScale, content,
                false, false, GUIStyle.none, GUIStyle.none) / uiLayoutScale;
        }

        private float DrawUiScrollbar(Rect rect, float contentHeight, float scrollY)
        {
            float range = contentHeight - rect.height;
            if (range <= 0f || rect.height <= 0f)
                return scrollY;

            float thumbHeight = Mathf.Min(rect.height, Mathf.Max(12f, rect.height * rect.height / contentHeight));
            Rect thumb = new Rect(rect.x, rect.y + scrollY / range * (rect.height - thumbHeight), rect.width, thumbHeight);
            uiScrollbarThumbStyle.fixedHeight = thumbHeight * uiLayoutScale;
            uiScrollbarThumbStyle.normal.background = ScaleUiRect(thumb).Contains(Event.current.mousePosition)
                ? uiScrollbarThumbHover : uiScrollbarThumb;
            return GUI.VerticalSlider(ScaleUiRect(rect), scrollY, 0f, range, uiScrollbarStyle, uiScrollbarThumbStyle);
        }

        private bool IsUiHotkey(string key)
        {
            return uiHotkeyAlpha > 0f && uiHotkey == key;
        }

        private void DrawUiHotkeyMark(Rect rect)
        {
            Color accent = UiAccent;
            accent.a *= uiHotkeyAlpha;
            DrawUiTexture(new Rect(rect.x, rect.y + 4, 3, rect.height - 8), Texture2D.whiteTexture, accent);
        }

        private void DrawUiRowFeedback(Rect rect)
        {
            DrawUiHotkeyMark(rect);
            if (uiScrollToHotkey)
            {
                GUI.ScrollTo(ScaleUiRect(rect));
                uiScrollToHotkey = false;
            }
        }

        private void DrawUiStatus(int top, int height, bool hasTarget)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            DrawUiSurface(new Rect(0, top, uiContentWidth, height), UiSurface);
            int y = top + UiStatusPadding;
            string current = attached ? "已附身 " + (hasTarget ? target.GetType().Name : "?") : "待机";
            string lag = fakeLagTicks > 0 ? fakeLagTicks + " tick（" + fakeLagTicks * 50 + "ms）" : "关";
            if (IsUiHotkey("F3") || IsUiHotkey("F4") || IsUiHotkey("F5") || IsUiHotkey("F7")
                || IsUiHotkey("F8") || IsUiHotkey("F12") || IsUiHotkey("4"))
                DrawUiRowFeedback(new Rect(3, y, uiContentWidth - 6, UiStatusRowHeight));
            DrawUiStatusLine(ref y, "当前：" + current + "   " + speed.ToString("0.#") + "速   "
                + (freeMode ? "自由飞" : "地面"), uiCurrentStyle);
            if (IsUiHotkey("F10") || IsUiHotkey("6") || IsUiHotkey("7"))
                DrawUiRowFeedback(new Rect(3, y, uiContentWidth - 6, UiStatusRowHeight));
            DrawUiStatusLine(ref y, "网络：" + (IsHostCached ? "房主（服务器权威）" : netSync), uiTextStyle);
            DrawUiStatusLine(ref y, "隐形：" + (stealthApplied ? "开" : "关") + "   假卡：" + lag, uiTextStyle);
            DrawUiStatusLine(ref y, "对怪隐身：" + (stealthOn ? "开" : "关") + "   转身速度："
                + turnSpeed.ToString("0") + "°/s   胡桃夹子狂暴：" + (rageMode ? "开(F11)" : "关(F11)"), uiTextStyle);
            DrawUiTexture(new Rect(14, y, uiContentWidth - 28, 1), Texture2D.whiteTexture, UiDivider);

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
            if (IsUiHotkey("F6") || IsUiHotkey("5"))
                DrawUiRowFeedback(new Rect(3, y, uiContentWidth - 6, UiStatusRowHeight));
            DrawUiStatusLine(ref y, "本体：" + (followPlayer ? "跟随怪移动" : "钉在原地")
                + "   低暴露：" + (lowProfile ? "开" : "关"), uiTextStyle);
        }

        private void DrawUiStatusLine(ref int y, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text))
                return;
            DrawUiLabel(new Rect(14, y, uiContentWidth - 28, UiStatusRowHeight), text, style);
            y += UiStatusRowHeight;
        }

        private void DrawUiOptions(int top)
        {
            int width = (uiContentWidth - UiColumnGap) / 2;
            int right = width + UiColumnGap;
            int rightWidth = uiContentWidth - right;
            const int row = UiToggleHeight + UiRowGap;
            if (DrawUiToggle(new Rect(0, top, width, UiToggleHeight), "无敌", godBody))
            {
                godBody = !godBody;
                ToggleGod(godBody);
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top, rightWidth, UiToggleHeight), "隐形", ghostWanted, "F9"))
                SetGhostCombo(!ghostWanted);

            if (DrawUiToggle(new Rect(0, top + row, width, UiToggleHeight), "上报假坐标", hideBody))
            {
                hideBody = !hideBody;
                hideBodyStatic = hideBody;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top + row, rightWidth, UiToggleHeight), "附身时对怪隐身", monsterStealth))
            {
                monsterStealth = !monsterStealth;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(0, top + 2 * row, width, UiToggleHeight), "死亡自动退出附身", autoDetachOnDeath))
            {
                autoDetachOnDeath = !autoDetachOnDeath;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(right, top + 2 * row, rightWidth, UiToggleHeight), "自动拉黑", autoBlacklist))
            {
                autoBlacklist = !autoBlacklist;
                SaveCfg();
            }
            if (DrawUiToggle(new Rect(0, top + 3 * row, width, UiToggleHeight), "胡桃夹子狂暴（F11）", rageMode, "F11"))
            {
                rageMode = !rageMode;
                rageModeStatic = rageMode;
                SaveCfg();
            }
            DrawUiFakeLag(right, top + 3 * row, rightWidth);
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
            DrawUiLabel(new Rect(x + 22, durationTop, 104, UiToggleHeight), "卡住时长", uiMutedStyle);
            int delta = DrawUiStepper(new Rect(x + width - 144, durationTop + 7, 132, 30),
                "卡住时长", fakeLagTicks * 50 + " ms");
            if (delta != 0)
            {
                int previous = fakeLagTicks;
                fakeLagTicks = Mathf.Clamp(fakeLagTicks + delta, 0, 15);
                if (fakeLagTicks != previous)
                    uiValueFlashTimes["卡住时长"] = Time.unscaledTime;
                fakeLagTicksStatic = fakeLagTicks;
                SaveCfg();
            }
        }

        private bool DrawUiToggle(Rect rect, string label, bool enabled, string hotkey = null)
        {
            DrawUiSurface(rect, UiSurface);
            bool clicked = DrawUiToggleContent(rect, label, enabled);
            if (Event.current.type == EventType.Repaint && hotkey != null && IsUiHotkey(hotkey))
            {
                DrawUiRowFeedback(rect);
                Color edge = UiAccent;
                edge.a *= uiHotkeyAlpha;
                Rect trackBorder = new Rect(rect.xMax - 53, rect.y + (rect.height - 24) * 0.5f, 42, 24);
                DrawUiTexture(trackBorder, uiTrackOutlineTexture, edge);
            }
            return clicked;
        }

        private bool DrawUiToggleContent(Rect rect, string label, bool enabled)
        {
            DrawUiLabel(new Rect(rect.x + 12, rect.y, rect.width - 72, rect.height), label, uiTextStyle);

            if (Event.current.type == EventType.Repaint)
            {
                float x = rect.xMax - 52;
                float y = rect.y + (rect.height - 22) * 0.5f;
                float t = GetSwitchProgress(label, enabled);
                float knobX = x + Mathf.Lerp(2f, 20f, t);

                DrawUiTexture(new Rect(x, y, 40, 22), uiTrackTexture, Color.Lerp(UiTrackOff, UiTrackOn, t));
                DrawUiTexture(new Rect(knobX, y + 2, 18, 18), uiKnobTexture, Color.Lerp(UiKnobOff, UiKnobOn, t));
            }

            return GUI.Button(ScaleUiRect(rect), GUIContent.none, GUIStyle.none);
        }

        private void DrawUiMetrics(int y)
        {
            int extraWidth = (uiContentWidth - UiContentWidth) / 3;
            int speedWidth = 168 + extraWidth;
            int turnX = speedWidth + UiColumnGap;
            int turnWidth = 208 + extraWidth;
            int brightnessX = turnX + turnWidth + UiColumnGap;
            int step = DrawUiMetric(new Rect(0, y, speedWidth, UiMetricsHeight), "移速", speed.ToString("0.#"), 98, IsUiHotkey("3"));
            if (step != 0)
            {
                int previous = speedIdx;
                speedIdx = Mathf.Clamp(speedIdx + step, 0, speedSteps.Length - 1);
                speed = speedSteps[speedIdx];
                if (speedIdx != previous)
                    uiValueFlashTimes["移速"] = Time.unscaledTime;
                SaveCfg();
            }
            step = DrawUiMetric(new Rect(turnX, y, turnWidth, UiMetricsHeight), "转身速度", turnSpeed.ToString("0") + "°/s", 120);
            if (step != 0)
            {
                float previous = turnSpeed;
                turnSpeed = Mathf.Clamp(turnSpeed + step * 60, 120f, 1440f);
                if (turnSpeed != previous)
                    uiValueFlashTimes["转身速度"] = Time.unscaledTime;
                SaveCfg();
            }
            step = DrawUiMetric(new Rect(brightnessX, y, uiContentWidth - brightnessX, UiMetricsHeight), "亮度", brightLevel.ToString(), 90,
                IsUiHotkey("PgUp") || IsUiHotkey("PgDn"));
            if (step != 0)
            {
                int previous = brightLevel;
                brightLevel = Mathf.Clamp(brightLevel + step, 0, 3);
                if (brightLevel != previous)
                    uiValueFlashTimes["亮度"] = Time.unscaledTime;
                ApplyBrightness();
                SaveCfg();
            }
        }

        private int DrawUiMetric(Rect rect, string label, string value, int stepperWidth, bool highlighted = false)
        {
            const int rightPadding = 10;
            DrawUiSurface(rect, UiSurface);
            if (highlighted && Event.current.type == EventType.Repaint)
                DrawUiRowFeedback(rect);
            float textY = rect.y + 8;
            DrawUiLabel(new Rect(rect.x + 10, textY, rect.width - stepperWidth - 24, 30), label, uiTextStyle);
            return DrawUiStepper(new Rect(rect.xMax - stepperWidth - rightPadding, textY, stepperWidth, 30), label, value);
        }

        private int DrawUiStepper(Rect rect, string label, string value)
        {
            const int buttonWidth = 27;
            Rect minus = new Rect(rect.x, rect.y, buttonWidth, rect.height);
            Rect plus = new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rect.height);
            bool decrement = DrawUiButton(minus, "−", UiControl, uiCenterStyle);
            bool increment = DrawUiButton(plus, "+", UiControl, uiCenterStyle);
            float changedAt;
            bool flashing = uiValueFlashTimes.TryGetValue(label, out changedAt)
                && Time.unscaledTime - changedAt < UiValueFlashDuration;
            DrawUiLabel(new Rect(minus.xMax, rect.y, rect.width - 2 * buttonWidth - 4, rect.height),
                value, flashing ? uiFlashingValueStyle : uiValueStyle);
            return decrement ? -1 : (increment ? 1 : 0);
        }

        private void DrawUiActions(int y)
        {
            int width = (uiContentWidth - 2 * UiColumnGap) / 3;
            int secondX = width + UiColumnGap;
            int thirdX = secondX + width + UiColumnGap;
            if (DrawUiButton(new Rect(0, y, width, UiActionHeight), "刷胡桃夹子", UiControl, uiCenterStyle))
                SpawnNutcracker();
            if (DrawUiButton(new Rect(secondX, y, width, UiActionHeight), "传怪到面前", UiControl, uiCenterStyle))
                TeleportEnemyToMe();
            if (DrawUiButton(new Rect(thirdX, y, uiContentWidth - thirdX, UiActionHeight), "传本体到怪", UiControl, uiCenterStyle))
                TeleportBodyToTarget();

            int halfWidth = (uiContentWidth - UiColumnGap) / 2;
            int rightX = halfWidth + UiColumnGap;
            int lowerY = y + UiActionHeight + UiRowGap;
            if (DrawUiButton(new Rect(0, lowerY, halfWidth, UiActionHeight), "刷屏顶掉提示", UiControl, uiCenterStyle))
                FloodChat(8);
            if (DrawUiButton(new Rect(rightX, lowerY, uiContentWidth - rightX, UiActionHeight), "关闭面板", UiClose, uiCloseStyle))
            {
                showHack = false;
                uiLastDrawFrame = -1;
                ApplyCursorState();
            }
        }

        private bool DrawUiButton(Rect rect, string label, Color fill, GUIStyle style)
        {
            float offset;
            bool clicked = DrawUiButtonBackground(rect, fill, out offset);
            rect.y += offset;
            DrawUiLabel(rect, label, style);
            return clicked;
        }

        private bool DrawUiButtonBackground(Rect rect, Color fill, out float textOffset)
        {
            Event evt = Event.current;
            Rect hitRect = ScaleUiRect(rect);
            bool hovered = hitRect.Contains(evt.mousePosition);
            bool mouseDown = evt.type == EventType.MouseDown && evt.button == 0 && hovered;
            int previousControl = GUIUtility.hotControl;
            bool clicked = GUI.Button(hitRect, GUIContent.none, GUIStyle.none);
            int control = GUIUtility.hotControl;
            if (mouseDown && control != 0 && control != previousControl)
            {
                uiPressedControl = control;
                uiPressedButton = rect;
            }

            bool pressed = hovered && control != 0 && control == uiPressedControl && uiPressedButton == rect;
            if (pressed)
                fill = Color.Lerp(fill, Color.black, 0.15f);
            else if (hovered)
                fill = Color.Lerp(fill, Color.white, 0.08f);
            DrawUiSurface(rect, fill);
            textOffset = pressed ? 1f : 0f;
            return clicked;
        }

        private void DrawUiKeySheet(int top, bool expanded)
        {
            Rect heading = new Rect(0, top, uiContentWidth, UiActionHeight);
            float offset;
            bool clicked = DrawUiButtonBackground(heading, UiSurface, out offset);
            DrawUiLabel(new Rect(12, top + offset, 130, UiActionHeight), "F2  键位", uiTextStyle);
            DrawUiLabel(new Rect(uiContentWidth - 34, top + offset, 22, UiActionHeight), expanded ? "−" : "+", uiKeyStyle);
            if (Event.current.type == EventType.Repaint && IsUiHotkey("F2"))
                DrawUiRowFeedback(heading);
            if (clicked)
                showKeyHelp = !expanded;

            if (!expanded)
                return;

            int tableTop = top + UiActionHeight + UiRowGap;
            DrawUiSurface(new Rect(0, tableTop, uiContentWidth, UiKeyTableHeight), UiSurface);
            int columnWidth = (uiContentWidth - 10) / 3;
            for (int i = 0; i < UiKeyBindings.GetLength(0); i++)
            {
                int x = 10 + i % 3 * columnWidth;
                int y = tableTop + 8 + i / 3 * 28;
                string key = UiKeyBindings[i, 0];
                int keyWidth = key.Length > 3 ? 94 : 78;
                DrawUiSurface(new Rect(x, y + 2, keyWidth, 24), UiControl);
                DrawUiLabel(new Rect(x, y, keyWidth, 28), key, uiKeyStyle);
                DrawUiLabel(new Rect(x + keyWidth + 6, y, columnWidth - 10 - keyWidth, 28), UiKeyBindings[i, 1], uiMutedStyle);
            }
        }

        private void DrawUiSurface(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Color previousColor = GUI.color;
            color.a *= previousColor.a;
            GUI.color = color;
            uiRoundedStyle.Draw(ScaleUiRect(rect), GUIContent.none, false, false, false, false);
            GUI.color = previousColor;
        }

        private void DrawUiTexture(Rect rect, Texture2D texture, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Color previousColor = GUI.color;
            color.a *= previousColor.a;
            GUI.color = color;
            GUI.DrawTexture(ScaleUiRect(rect), texture);
            GUI.color = previousColor;
        }
    }
}
