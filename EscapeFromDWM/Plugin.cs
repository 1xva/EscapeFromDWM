using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using uWindowCapture;

namespace EscapeFromDWM
{
    public enum BgHoverMode
    {
        Off,
        OnMove3Px,
        EveryFrame
    }

    [BepInPlugin("com.EscapeFromDWM.spt", "EscapeFromDWM", "0.7.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        internal static bool BlockEftScroll = false;
        internal static bool BlockEftLook = false;
        internal static float BlockEftMouseUntil = 0f;

        private ConfigEntry<KeyCode> _cfgFocusKey;
        private ConfigEntry<KeyCode> _cfgGrabKey;
        private ConfigEntry<KeyCode> _cfgMenuKey;
        private ConfigEntry<KeyCode> _cfgSnapKey;
        private ConfigEntry<bool> _cfgRequireAltScroll;
        private ConfigEntry<KeyCode> _cfgLeftClickKey;
        private ConfigEntry<KeyCode> _cfgRightClickKey;
        private ConfigEntry<KeyCode> _cfgMiddleClickKey;
        private ConfigEntry<KeyCode> _cfgBackMouseKey;
        private ConfigEntry<KeyCode> _cfgForwardMouseKey;
        private ConfigEntry<bool> _cfgBlockEftMouseOnScreen;
        private ConfigEntry<BgHoverMode> _cfgBgHoverMode;
        private ConfigEntry<bool> _cfgEnableMicroClick;
        private ConfigEntry<bool> _cfgMemWatchdog;
        private ConfigEntry<int> _cfgWatchdogIntervalSec;

        private bool _isMicroClickRunning = false;
        private bool _isMicroClickClicking = false;
        private bool _weLockedCenterClip = false;

        private float _guardBgClickUntil = 0f;
        private IntPtr _guardBgClickTarget = IntPtr.Zero;
        private IntPtr _cachedEftHwnd = IntPtr.Zero;
        private WinApi.RECT _cachedEftRect;
        private float _nextEftRectRefresh = 0f;

        private IntPtr _cachedClampHwnd = IntPtr.Zero;
        private int _cachedClampMonitorIdx = -1;
        private WinApi.RECT _cachedClampBounds;
        private float _nextClampBoundsRefresh = 0f;

        private int _exitFocusRetriesRemaining = 0;
        private float _exitFocusNextRetryTime = 0f;

        private bool _uwcInitialized = false;
        private readonly List<SpatialScreen> _screens = new List<SpatialScreen>();
        private int _nextScreenId = 1;
        private int _hiddenLayer = 30;

        private SpatialScreen _activeScreen;
        private SpatialScreen _draggedScreen;
        private SpatialScreen _focusedScreen;
        private SpatialScreen _lookedAtScreen;

        private Vector2 _lastHitUV = new Vector2(0.5f, 0.5f);
        private bool _hasScreenHit = false;

        private bool _showMenu = false;
        private Vector2 _windowScrollPos = Vector2.zero;
        private GUIStyle _bannerStyle;
        private GUIStyle _leftButtonStyle;

        private bool _isFocusMode = false;
        private bool _wasFocusKeyDown = false;
        private IntPtr _eftHwnd = IntPtr.Zero;
        private float _nextWindowWatcherCheck = 0f;

        private CommandBuffer _screenCmd;
        private Camera _cmdCamera;

        private int _wallLayerMask;
        private readonly RaycastHit[] _rayHits = new RaycastHit[16];
        private readonly HashSet<Collider> _ignoredColliders = new HashSet<Collider>();
        private readonly Dictionary<int, bool> _skipCache = new Dictionary<int, bool>(1024);
        private float _nextColliderRefresh = 0f;

        private IntPtr _pressedTargetHwnd = IntPtr.Zero;
        private IntPtr _pressedRightHwnd = IntPtr.Zero;
        private IntPtr _pressedMiddleHwnd = IntPtr.Zero;
        private IntPtr _pressedX1Hwnd = IntPtr.Zero;
        private IntPtr _pressedX2Hwnd = IntPtr.Zero;
        private int _pressedLastX = 0;
        private int _pressedLastY = 0;

        private float _focusEnteredTime = 0f;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;
        private int _lastHoverX = -9999;
        private int _lastHoverY = -9999;

        private IntPtr _pendingSpawnHwnd = IntPtr.Zero;
        private float _pendingSpawnStartTime = 0f;
        private bool _pendingSpawnLogged = false;

        private readonly List<ChildWindowSync> _childSyncCache = new List<ChildWindowSync>(8);
        private readonly HashSet<IntPtr> _preExistingHwnds = new HashSet<IntPtr>();
        private float _lastActivityTime = 0f;
        private List<UwcWindow> _uiCachedWindows = new List<UwcWindow>();

        private float _nextWatchdogTime = 0f;
        private long _wdBasePrivBytes = -1;
        private float _wdBaseTime = 0f;
        private long _wdPrevPrivBytes = 0;

        private int _uiEditScreenId = -1;
        private string _uiStrBrightness = "1";
        private string _uiStrOpacity = "1";
        private string _uiStrGamma = "1";
        private string _uiStrScale = "0.8";

        private string LayoutFilePath => Path.Combine(Path.GetDirectoryName(Info.Location), "hideout_layout.txt");

        private void Awake()
        {
            Log = Logger;

            _cfgFocusKey = Config.Bind("Управление", "Focus Mode (полный ввод)", KeyCode.F7, "Передача фокуса мыши/клавиатуры в выбранный 3D-экран");
            _cfgGrabKey = Config.Bind("Управление", "Взять / Поставить экран", KeyCode.F8, "Включить/выключить перемещение экрана в 3D");
            _cfgMenuKey = Config.Bind("Управление", "Меню экранов и окон", KeyCode.F9, "Открыть/закрыть меню управления экранами");
            _cfgSnapKey = Config.Bind("Управление", "Магнит к стенам (в режиме перемещения)", KeyCode.R, "Примагничивание экрана к поверхностям");
            _cfgRequireAltScroll = Config.Bind("Управление", "Требовать Alt для скролла на экране", false, "Если выключено — колёсико сразу скроллит экран при наведении взгляда");
            _cfgLeftClickKey = Config.Bind("Мышь (без F7)", "ЛКМ по экрану", KeyCode.Mouse0, "Кнопка левого клика / рисования по 3D-экрану");
            _cfgRightClickKey = Config.Bind("Мышь (без F7)", "ПКМ по экрану", KeyCode.Mouse1, "Кнопка правого клика (контекстное меню) по 3D-экрану");
            _cfgMiddleClickKey = Config.Bind("Мышь (без F7)", "СКМ по экрану", KeyCode.Mouse2, "Средний клик (открытие ссылок в новой вкладке)");
            _cfgBackMouseKey = Config.Bind("Мышь (без F7)", "Кнопка Назад", KeyCode.Mouse3, "Боковая кнопка мыши Назад");
            _cfgForwardMouseKey = Config.Bind("Мышь (без F7)", "Кнопка Вперёд", KeyCode.Mouse4, "Боковая кнопка мыши Вперёд");
            _cfgBlockEftMouseOnScreen = Config.Bind("Мышь (без F7)", "Блокировать клики игры на экране", true, "При наведении взгляда на экран ЛКМ/ПКМ не стреляют и не целятся в EFT");
            _cfgBgHoverMode = Config.Bind("Мышь (без F7)", "Режим фонового Hover", BgHoverMode.Off, "EveryFrame = как в старом файле, OnMove3Px = только при сдвиге, Off = выкл");
            _cfgEnableMicroClick = Config.Bind("Мышь (без F7)", "Микро-клик SendInput (меню и дерево Проводника)", false, "Экспериментально: на 40мс переносит реальный курсор для кликов по ПКМ-меню и левому дереву Проводника");
            _cfgMemWatchdog = Config.Bind("Диагностика", "Memory Watchdog (лог в LogOutput)", false, "Раз в N секунд пишет 1 строку со срезом памяти (Mono / Unity / Native) в LogOutput.log");
            _cfgWatchdogIntervalSec = Config.Bind("Диагностика", "Интервал Watchdog (сек)", 30, "Как часто снимать замер памяти (5..600 сек)");

            Shader customShader = LoadScreenShader();
            SpatialScreen.SetCustomShader(customShader);
            _screenCmd = new CommandBuffer { name = "EscapeFromDWM_DrawScreens" };

            int layerTransparentFX = LayerMask.NameToLayer("TransparentFX");
            int skipLayers = (1 << 31) | (1 << 13) | (1 << 4) | (1 << 18) | (1 << 29);
            if (layerTransparentFX != -1) skipLayers |= (1 << layerTransparentFX);
            _wallLayerMask = Physics.DefaultRaycastLayers & ~skipLayers;

            var harmony = new Harmony("com.EscapeFromDWM.spt");
            harmony.PatchAll();

            for (int l = 30; l >= 20; l--)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(l)))
                {
                    _hiddenLayer = l;
                    break;
                }
            }

            WinApi.InstallHotkey(WinApi.KeyCodeToVirtualKey(_cfgFocusKey.Value));
            _lastActivityTime = Time.unscaledTime;
            Log.LogInfo($"EscapeFromDWM 0.7.0 loaded! (Custom shader: {SpatialScreen.HasCustomShader})");
        }

        private Shader LoadScreenShader()
        {
            byte[] bytes = null;
            var asm = typeof(Plugin).Assembly;
            foreach (string resName in asm.GetManifestResourceNames())
            {
                if (resName.EndsWith("EscapeFromDWM.bundle", StringComparison.OrdinalIgnoreCase))
                {
                    using (var s = asm.GetManifestResourceStream(resName))
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        bytes = ms.ToArray();
                    }
                    break;
                }
            }

            AssetBundle bundle = null;
            if (bytes != null)
            {
                bundle = AssetBundle.LoadFromMemory(bytes);
            }
            else
            {
                string diskPath = Path.Combine(Path.GetDirectoryName(Info.Location), "EscapeFromDWM.bundle");
                if (File.Exists(diskPath))
                    bundle = AssetBundle.LoadFromFile(diskPath);
            }

            if (bundle == null)
            {
                Log.LogWarning("EscapeFromDWM.bundle не найден — используется fallback Standard shader.");
                return null;
            }

            Shader shader = bundle.LoadAsset<Shader>("SpatialScreen")
                            ?? bundle.LoadAsset<Shader>("Assets/Shaders/SpatialScreen.shader");
            bundle.Unload(false);

            if (shader == null)
                Log.LogError("Не найден шейдер SpatialScreen внутри EscapeFromDWM.bundle!");
            else
                Log.LogInfo($"Loaded custom shader: {shader.name} (isSupported={shader.isSupported})");

            return shader;
        }

        private void DetachCommandBuffer()
        {
            if (_cmdCamera != null && _screenCmd != null)
            {
                _cmdCamera.RemoveCommandBuffer(CameraEvent.AfterImageEffects, _screenCmd);
            }
            _cmdCamera = null;
        }

        private void OnEnable() => Camera.onPreCull += OnCameraPreCull;

        private void OnDisable()
        {
            ReleaseHeldMouse();
            if (_weLockedCenterClip)
            {
                WinApi.ClearClipCursor();
                _weLockedCenterClip = false;
            }
            Camera.onPreCull -= OnCameraPreCull;
            DetachCommandBuffer();
        }

        private void OnDestroy()
        {
            ReleaseHeldMouse();
            if (_weLockedCenterClip)
            {
                WinApi.ClearClipCursor();
                _weLockedCenterClip = false;
            }
            if (_isFocusMode) ExitFocusMode();
            foreach (var s in _screens) s.Destroy();
            _screens.Clear();
            WinApi.UninstallHotkey();
            DetachCommandBuffer();
            if (_screenCmd != null)
            {
                _screenCmd.Release();
                _screenCmd = null;
            }
        }

        private void ReleaseHeldMouse()
        {
            if (_pressedTargetHwnd != IntPtr.Zero)
            {
                WinApi.SendMouseUpAtPoint(_pressedTargetHwnd, _pressedLastX, _pressedLastY);
                _pressedTargetHwnd = IntPtr.Zero;
            }
            if (_pressedRightHwnd != IntPtr.Zero)
            {
                WinApi.SendRightUpAtPoint(_pressedRightHwnd, _pressedLastX, _pressedLastY);
                _pressedRightHwnd = IntPtr.Zero;
            }
            if (_pressedMiddleHwnd != IntPtr.Zero)
            {
                WinApi.SendMiddleUpAtPoint(_pressedMiddleHwnd, _pressedLastX, _pressedLastY);
                _pressedMiddleHwnd = IntPtr.Zero;
            }
            if (_pressedX1Hwnd != IntPtr.Zero)
            {
                WinApi.SendXButtonUpAtPoint(_pressedX1Hwnd, _pressedLastX, _pressedLastY, 1);
                _pressedX1Hwnd = IntPtr.Zero;
            }
            if (_pressedX2Hwnd != IntPtr.Zero)
            {
                WinApi.SendXButtonUpAtPoint(_pressedX2Hwnd, _pressedLastX, _pressedLastY, 2);
                _pressedX2Hwnd = IntPtr.Zero;
            }
        }

        private void EnsureUwcInitialized()
        {
            if (_uwcInitialized) return;

            var managerObj = new GameObject("EscapeFromDWM_UwcManager");
            DontDestroyOnLoad(managerObj);
            managerObj.AddComponent<UwcManager>();
            _uwcInitialized = true;
        }

        private SpatialScreen CreateNewScreen()
        {
            EnsureUwcInitialized();
            Transform camTf = Camera.main != null ? Camera.main.transform : null;
            var screen = new SpatialScreen(_nextScreenId++, camTf, _hiddenLayer);
            _screens.Add(screen);
            _activeScreen = screen;
            RefreshIgnoredColliders();
            return screen;
        }

        private void RemoveScreen(SpatialScreen screen)
        {
            if (screen == null) return;
            if (_draggedScreen == screen) _draggedScreen = null;
            if (_lookedAtScreen == screen) _lookedAtScreen = null;

            if (_focusedScreen == screen)
            {
                SpatialScreen parent = screen.ParentScreen;
                if (_isFocusMode && parent != null && _screens.Contains(parent) && parent.AttachedHwnd != IntPtr.Zero && WinApi.IsWindow(parent.AttachedHwnd))
                {
                    _screens.Remove(screen);
                    screen.Destroy();
                    if (_activeScreen == screen) _activeScreen = parent;

                    _focusedScreen = parent;
                    _activeScreen = parent;
                    if (WinApi.TryGetVisibleWindowRect(parent.AttachedHwnd, out _))
                    {
                        WinApi.ForceFocusWindow(parent.AttachedHwnd);
                    }
                    RefreshIgnoredColliders();
                    return;
                }
                else
                {
                    ExitFocusMode();
                }
            }

            _screens.Remove(screen);
            screen.Destroy();

            if (_activeScreen == screen)
            {
                _activeScreen = _screens.LastOrDefault();
            }
            RefreshIgnoredColliders();
        }

        private bool CheckFocusKeyPressed()
        {
            if (WinApi.IsHotkeyRegistered)
            {
                return WinApi.ConsumeHotkeyPress();
            }

            int vkFocus = WinApi.KeyCodeToVirtualKey(_cfgFocusKey.Value);
            bool isDown = (WinApi.GetAsyncKeyState(vkFocus) & 0x8000) != 0;
            bool pressed = isDown && !_wasFocusKeyDown;
            _wasFocusKeyDown = isDown;
            return pressed;
        }

        private void Update()
        {
            HandleMemoryWatchdog();

            if (!_isFocusMode && !_isMicroClickRunning && !_showMenu &&
                Time.unscaledTime < _guardBgClickUntil && _cachedEftHwnd != IntPtr.Zero)
            {
                if (WinApi.GetForegroundWindow() == _guardBgClickTarget)
                {
                    WinApi.ForceFocusWindow(_cachedEftHwnd);
                }
            }

            if (_pressedTargetHwnd != IntPtr.Zero && !Input.GetKey(_cfgLeftClickKey.Value))
            {
                WinApi.SendMouseUpAtPoint(_pressedTargetHwnd, _pressedLastX, _pressedLastY);
                _pressedTargetHwnd = IntPtr.Zero;
            }
            if (_pressedRightHwnd != IntPtr.Zero && !Input.GetKey(_cfgRightClickKey.Value))
            {
                WinApi.SendRightUpAtPoint(_pressedRightHwnd, _pressedLastX, _pressedLastY);
                _pressedRightHwnd = IntPtr.Zero;
            }
            if (_pressedMiddleHwnd != IntPtr.Zero && !Input.GetKey(_cfgMiddleClickKey.Value))
            {
                WinApi.SendMiddleUpAtPoint(_pressedMiddleHwnd, _pressedLastX, _pressedLastY);
                _pressedMiddleHwnd = IntPtr.Zero;
            }
            if (_pressedX1Hwnd != IntPtr.Zero && !Input.GetKey(_cfgBackMouseKey.Value))
            {
                WinApi.SendXButtonUpAtPoint(_pressedX1Hwnd, _pressedLastX, _pressedLastY, 1);
                _pressedX1Hwnd = IntPtr.Zero;
            }
            if (_pressedX2Hwnd != IntPtr.Zero && !Input.GetKey(_cfgForwardMouseKey.Value))
            {
                WinApi.SendXButtonUpAtPoint(_pressedX2Hwnd, _pressedLastX, _pressedLastY, 2);
                _pressedX2Hwnd = IntPtr.Zero;
            }

            if (_isMicroClickRunning)
            {
                if (_isMicroClickClicking)
                {
                    BlockEftLook = true;
                    BlockEftScroll = true;
                }
                BlockEftMouseUntil = Time.unscaledTime + 0.1f;
                return;
            }

            if (Input.anyKey || Mathf.Abs(Input.GetAxisRaw("Mouse X")) > 0.01f || Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.01f ||
                Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f || _showMenu || _draggedScreen != null || _isFocusMode)
            {
                _lastActivityTime = Time.unscaledTime;
            }

            int targetCaptureFps = ((!Application.isFocused && !_isFocusMode) || (Time.unscaledTime - _lastActivityTime > 20f)) ? 5 : 60;
            for (int i = 0; i < _screens.Count; i++)
            {
                _screens[i].SetCaptureFrameRate(targetCaptureFps);
            }

            CleanupClosedAutoScreens();

            if (_exitFocusRetriesRemaining > 0 && !Application.isFocused && !_isFocusMode)
            {
                if (Time.unscaledTime >= _exitFocusNextRetryTime)
                {
                    if (_eftHwnd != IntPtr.Zero && WinApi.IsWindow(_eftHwnd))
                    {
                        WinApi.ForceFocusWindow(_eftHwnd);
                    }
                    _exitFocusRetriesRemaining--;
                    _exitFocusNextRetryTime = Time.unscaledTime + 0.04f;
                }
            }
            else if (Application.isFocused)
            {
                _exitFocusRetriesRemaining = 0;
            }

            if (!_isFocusMode && !Application.isFocused)
            {
                ReleaseHeldMouse();
                if (_weLockedCenterClip)
                {
                    WinApi.ClearClipCursor();
                    _weLockedCenterClip = false;
                }
                BlockEftLook = false;
                BlockEftScroll = false;

                if (CheckFocusKeyPressed())
                {
                    IntPtr targetEft = _eftHwnd != IntPtr.Zero ? _eftHwnd : _cachedEftHwnd;
                    if (targetEft != IntPtr.Zero)
                    {
                        WinApi.ForceFocusWindow(targetEft);
                        _exitFocusRetriesRemaining = 10;
                        _exitFocusNextRetryTime = Time.unscaledTime + 0.05f;
                    }
                }
                return;
            }

            MaintainCenterCursorLock();

            if (CheckFocusKeyPressed())
            {
                ToggleFocusMode();
            }

            if (_isFocusMode)
            {
                BlockEftScroll = false;
                BlockEftLook = false;
                HideAllCursors();
                HandleNewWindowSpawning();
                HandleFocusSoftClamp();
                return;
            }

            if (Input.GetKeyDown(_cfgMenuKey.Value))
            {
                ReleaseHeldMouse();
                EnsureUwcInitialized();
                _showMenu = !_showMenu;
                if (_showMenu)
                {
                    if (_weLockedCenterClip)
                    {
                        WinApi.ClearClipCursor();
                        _weLockedCenterClip = false;
                    }
                    _draggedScreen = null;
                    UwcManager.UpdateAltTabWindowTitles();
                    SyncMenuInputStrings();
                }
                else
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    BlockEftMouseUntil = Time.unscaledTime + 0.15f;
                }
            }

            BlockEftLook = _showMenu;
            if (_showMenu)
            {
                BlockEftMouseUntil = Time.unscaledTime + 0.05f;
            }

            if (Input.GetKeyDown(_cfgGrabKey.Value) && !_showMenu)
            {
                ReleaseHeldMouse();
                EnsureUwcInitialized();
                if (_draggedScreen != null)
                {
                    if (Camera.main != null && _draggedScreen.FollowPlayer)
                    {
                        _draggedScreen.SaveLocalOffsetFromCamera(Camera.main.transform);
                    }
                    _draggedScreen = null;
                }
                else
                {
                    if (_lookedAtScreen != null)
                    {
                        _draggedScreen = _lookedAtScreen;
                        _activeScreen = _lookedAtScreen;
                    }
                    else if (_activeScreen != null)
                    {
                        _draggedScreen = _activeScreen;
                    }
                    else if (Camera.main != null)
                    {
                        _draggedScreen = CreateNewScreen();
                    }
                }
            }

            BlockEftScroll = (_draggedScreen != null) || _showMenu;

            if (Camera.main == null || _showMenu)
            {
                HideAllCursors();
                _hasScreenHit = false;
                _lookedAtScreen = null;
                return;
            }

            if (_draggedScreen != null)
            {
                if (Time.time > _nextColliderRefresh)
                {
                    RefreshIgnoredColliders();
                    _nextColliderRefresh = Time.time + 5f;
                }

                HandlePlacingMode(_draggedScreen);
                HideAllCursors();
                _hasScreenHit = false;
            }
            else
            {
                HandleInteractionMode();
                BlockEftScroll = (_draggedScreen != null) || _showMenu || (_hasScreenHit && !_cfgRequireAltScroll.Value);
                if (_hasScreenHit && _cfgBlockEftMouseOnScreen.Value)
                {
                    BlockEftMouseUntil = Time.unscaledTime + 0.05f;
                }
            }
        }

        private void MaintainCenterCursorLock()
        {
            if (_isFocusMode || _isMicroClickRunning || !Application.isFocused) return;

            IntPtr fgHwnd = WinApi.GetForegroundWindow();
            if (fgHwnd == IntPtr.Zero) return;

            if (fgHwnd != _cachedEftHwnd)
            {
                if (WinApi.GetWindowClassName(fgHwnd) != "UnityWndClass") return;
                _cachedEftHwnd = fgHwnd;
                _nextEftRectRefresh = 0f;
            }

            bool shouldCenter = !_showMenu && Cursor.lockState == CursorLockMode.Locked;
            if (!shouldCenter)
            {
                if (_weLockedCenterClip)
                {
                    WinApi.ClearClipCursor();
                    _weLockedCenterClip = false;
                }
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextEftRectRefresh)
            {
                if (!WinApi.TryGetVisibleWindowRect(_cachedEftHwnd, out _cachedEftRect)) return;
                _nextEftRectRefresh = now + 0.5f;
            }

            if (WinApi.EnsureCursorInsideGameRect(_cachedEftRect))
            {
                _weLockedCenterClip = true;
            }
        }

        private void HandleMemoryWatchdog()
        {
            if (!_cfgMemWatchdog.Value)
            {
                _wdBasePrivBytes = -1;
                return;
            }

            float now = Time.unscaledTime;
            if (_wdBasePrivBytes != -1 && now < _nextWatchdogTime) return;

            int interval = Mathf.Clamp(_cfgWatchdogIntervalSec.Value, 5, 600);
            _nextWatchdogTime = now + interval;

            long monoUsed = Profiler.GetMonoUsedSizeLong();
            long monoHeap = Profiler.GetMonoHeapSizeLong();
            long unityAlloc = Profiler.GetTotalAllocatedMemoryLong();
            long unityReserved = Profiler.GetTotalReservedMemoryLong();

            WinApi.TryGetProcessMemory(out long privBytes, out long wsBytes);

            long extNative = privBytes - monoHeap - unityReserved;
            const float MB = 1024f * 1024f;

            if (_wdBasePrivBytes == -1)
            {
                _wdBasePrivBytes = privBytes;
                _wdPrevPrivBytes = privBytes;
                _wdBaseTime = now;

                Log.LogInfo($"[Watchdog BASE] Screens={_screens.Count} | Priv={privBytes / MB:F1}MB WS={wsBytes / MB:F1}MB | Mono={monoUsed / MB:F1}/{monoHeap / MB:F1}MB | Unity={unityAlloc / MB:F1}/{unityReserved / MB:F1}MB | ExtNative~={extNative / MB:F1}MB");
                return;
            }

            float stepDeltaMb = (privBytes - _wdPrevPrivBytes) / MB;
            float totalDeltaMb = (privBytes - _wdBasePrivBytes) / MB;
            float mins = Mathf.Max(0.01f, (now - _wdBaseTime) / 60f);
            float rateMbPerMin = totalDeltaMb / mins;
            _wdPrevPrivBytes = privBytes;

            Log.LogInfo($"[Watchdog +{mins:F1}m] Screens={_screens.Count} | Priv={privBytes / MB:F1}MB ({totalDeltaMb:+0.0;-0.0;0.0}MB, step {stepDeltaMb:+0.0;-0.0;0.0}MB, {rateMbPerMin:+0.0;-0.0;0.0}MB/m) | Mono={monoUsed / MB:F1}/{monoHeap / MB:F1}MB | Unity={unityAlloc / MB:F1}/{unityReserved / MB:F1}MB | ExtNative~={extNative / MB:F1}MB");
        }

        private void HandleFocusSoftClamp()
        {
            IntPtr fg = WinApi.GetRootWindow(WinApi.GetForegroundWindow());

            if (Time.unscaledTime - _focusEnteredTime > 0.25f && fg == _eftHwnd)
            {
                ExitFocusMode();
                return;
            }

            if (_focusedScreen == null) return;

            float now = Time.unscaledTime;
            if (_focusedScreen.IsDesktopMode)
            {
                if (_cachedClampMonitorIdx != _focusedScreen.DesktopIndex || now >= _nextClampBoundsRefresh)
                {
                    if (!WinApi.TryGetMonitorRect(_focusedScreen.DesktopIndex, out _cachedClampBounds)) return;
                    _cachedClampMonitorIdx = _focusedScreen.DesktopIndex;
                    _cachedClampHwnd = IntPtr.Zero;
                    _nextClampBoundsRefresh = now + 0.25f;
                }
            }
            else
            {
                IntPtr clampHwnd = _focusedScreen.AttachedHwnd;
                if (fg != clampHwnd)
                {
                    if (!WinApi.AreSameProcess(fg, clampHwnd)) return;
                    clampHwnd = fg;
                }

                if (_cachedClampHwnd != clampHwnd || now >= _nextClampBoundsRefresh)
                {
                    if (!WinApi.TryGetVisibleWindowRect(clampHwnd, out _cachedClampBounds)) return;
                    _cachedClampHwnd = clampHwnd;
                    _cachedClampMonitorIdx = -1;
                    _nextClampBoundsRefresh = now + 0.25f;
                }
            }

            if (WinApi.GetCursorPos(out WinApi.POINT pt))
            {
                int clampedX = Mathf.Clamp(pt.X, _cachedClampBounds.Left + 1, _cachedClampBounds.Right - 2);
                int clampedY = Mathf.Clamp(pt.Y, _cachedClampBounds.Top + 1, _cachedClampBounds.Bottom - 2);
                if (clampedX != pt.X || clampedY != pt.Y)
                {
                    WinApi.SetCursorPos(clampedX, clampedY);
                }
            }
        }

        private void CleanupClosedAutoScreens()
        {
            for (int i = _screens.Count - 1; i >= 0; i--)
            {
                var s = _screens[i];
                if (s.IsDesktopMode || s.AttachedHwnd == IntPtr.Zero) continue;
                if (Time.unscaledTime - s.AttachedAtTime < 0.5f) continue;

                if (!WinApi.IsWindow(s.AttachedHwnd) || s.Window == null)
                {
                    RemoveScreen(s);
                }
            }
        }

        private void HandleNewWindowSpawning()
        {
            if (_focusedScreen == null || _focusedScreen.IsDesktopMode || !_focusedScreen.SpawnNewWindowsAsScreens)
                return;

            if (Time.unscaledTime < _nextWindowWatcherCheck) return;
            _nextWindowWatcherCheck = Time.unscaledTime + 0.10f;

            IntPtr fgHwnd = WinApi.GetRootWindow(WinApi.GetForegroundWindow());
            if (fgHwnd == IntPtr.Zero || fgHwnd == _eftHwnd || fgHwnd == _focusedScreen.AttachedHwnd)
            {
                _pendingSpawnHwnd = IntPtr.Zero;
                return;
            }

            if (WinApi.AreSameProcess(fgHwnd, _focusedScreen.AttachedHwnd))
            {
                return;
            }

            var existingScreen = _screens.FirstOrDefault(s => !s.IsDesktopMode && s.AttachedHwnd == fgHwnd);
            if (existingScreen != null)
            {
                _pendingSpawnHwnd = IntPtr.Zero;
                if (WinApi.TryGetVisibleWindowRect(fgHwnd, out _))
                {
                    _focusedScreen = existingScreen;
                    _activeScreen = existingScreen;
                }
                return;
            }

            if (_preExistingHwnds.Contains(fgHwnd))
            {
                return;
            }

            if (_pendingSpawnHwnd != fgHwnd)
            {
                _pendingSpawnHwnd = fgHwnd;
                _pendingSpawnStartTime = Time.unscaledTime;
                _pendingSpawnLogged = false;
                UwcManager.UpdateAltTabWindowTitles();
            }

            UwcWindow nextWin = ResolveAltTabWindow(fgHwnd);
            if (nextWin == null)
            {
                if (Time.unscaledTime - _pendingSpawnStartTime < 1.5f)
                {
                    UwcManager.UpdateAltTabWindowTitles();
                    return;
                }
                if (!_pendingSpawnLogged)
                {
                    _pendingSpawnLogged = true;
                    Log.LogWarning($"[Watcher] UwcManager не нашёл окно HWND={fgHwnd} (class={WinApi.GetWindowClassName(fgHwnd)}) за 1.5с");
                }
                return;
            }

            fgHwnd = nextWin.handle;
            if (_preExistingHwnds.Contains(fgHwnd)) return;

            if (!nextWin.isAltTabWindow || string.IsNullOrEmpty(nextWin.title) || nextWin.isMinimized)
            {
                return;
            }

            if (!WinApi.TryGetVisibleWindowRect(fgHwnd, out WinApi.RECT newRect) ||
                (newRect.Right - newRect.Left) < 120 || (newRect.Bottom - newRect.Top) < 120)
            {
                return;
            }

            _pendingSpawnHwnd = IntPtr.Zero;

            if (WinApi.TryGetVisibleWindowRect(_focusedScreen.AttachedHwnd, out WinApi.RECT parentWinRect))
            {
                WinApi.EnsureWindowOutsideEftMonitor(fgHwnd, _eftHwnd, parentWinRect);
            }

            SpatialScreen parent = _focusedScreen;
            SpatialScreen newScreen = CreateNewScreen();
            newScreen.AutoSpawned = true;
            newScreen.ParentScreen = parent;
            newScreen.SpawnNewWindowsAsScreens = true;

            newScreen.IgnoreDepth = parent.IgnoreDepth;
            newScreen.Opacity = parent.Opacity;
            newScreen.Gamma = parent.Gamma;
            newScreen.FlipDepthY = parent.FlipDepthY;
            newScreen.Brightness = parent.Brightness;

            if (parent.WindowTexture != null && newScreen.WindowTexture != null)
            {
                newScreen.WindowTexture.scalePer1000Pixel = parent.WindowTexture.scalePer1000Pixel;
            }

            Transform pTf = parent.Root.transform;
            float sideOffset = Mathf.Max(0.35f, pTf.localScale.x * 0.28f);
            newScreen.Root.transform.position = pTf.position + pTf.right * sideOffset - pTf.forward * 0.15f;
            newScreen.Root.transform.rotation = pTf.rotation;

            if (parent.FollowPlayer && Camera.main != null)
            {
                newScreen.FollowPlayer = true;
                newScreen.SaveLocalOffsetFromCamera(Camera.main.transform);
            }

            newScreen.AttachWindow(nextWin);
            _focusedScreen = newScreen;
            _activeScreen = newScreen;

            Log.LogInfo($"Spawned new 3D screen #{newScreen.Id} for: {nextWin.title}");
        }

        private UwcWindow ResolveAltTabWindow(IntPtr fgHwnd)
        {
            UwcWindow win = UwcManager.Find(fgHwnd);
            if (win != null && win.isAltTabWindow) return win;

            if (WinApi.GetWindowClassName(fgHwnd) == "Windows.UI.Core.CoreWindow" &&
                WinApi.TryGetVisibleWindowRect(fgHwnd, out WinApi.RECT coreRect))
            {
                foreach (var w in UwcManager.windows.Values)
                {
                    if (w == null || !w.isAltTabWindow || w.isMinimized || string.IsNullOrEmpty(w.title)) continue;
                    if (WinApi.GetWindowClassName(w.handle) != "ApplicationFrameWindow") continue;
                    if (!WinApi.TryGetVisibleWindowRect(w.handle, out WinApi.RECT appRect)) continue;

                    if (Mathf.Abs(appRect.Left - coreRect.Left) < 40 && Mathf.Abs(appRect.Bottom - coreRect.Bottom) < 40)
                    {
                        return w;
                    }
                }
            }
            return win;
        }

        private void LateUpdate()
        {
            if (_showMenu)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            for (int i = 0; i < _screens.Count; i++)
            {
                _screens[i].SyncRuntimeState();
            }

            MaintainCenterCursorLock();
        }

        private void OnCameraPreCull(Camera cam)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null || cam != mainCam) return;

            mainCam.cullingMask &= ~(1 << _hiddenLayer);
            Transform camTf = mainCam.transform;
            for (int i = 0; i < _screens.Count; i++)
            {
                _screens[i].UpdateFollowOrBillboard(camTf, _screens[i] == _draggedScreen);
            }

            if (!SpatialScreen.HasCustomShader || _screenCmd == null) return;

            if (_cmdCamera != mainCam)
            {
                DetachCommandBuffer();
                _cmdCamera = mainCam;
                _cmdCamera.depthTextureMode |= DepthTextureMode.Depth;
                _cmdCamera.AddCommandBuffer(CameraEvent.AfterImageEffects, _screenCmd);
            }

            _screenCmd.Clear();
            if (_screens.Count == 0) return;

            bool renderIntoTex = mainCam.targetTexture != null;
            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(mainCam.projectionMatrix, renderIntoTex);
            _screenCmd.SetViewProjectionMatrices(mainCam.worldToCameraMatrix, gpuProj);

            for (int i = 0; i < _screens.Count; i++)
            {
                var s = _screens[i];
                if (s == null || s.Root == null || !s.Root.activeInHierarchy || !s.UsingCustomShader) continue;

                if (s.MeshFilter != null && s.MeshFilter.sharedMesh != null && s.ScreenMaterial != null)
                {
                    _screenCmd.DrawMesh(s.MeshFilter.sharedMesh, s.Root.transform.localToWorldMatrix, s.ScreenMaterial, 0, 0);
                }

                if (s.ShowChildPopups)
                {
                    _childSyncCache.Clear();
                    s.Root.GetComponentsInChildren(false, _childSyncCache);
                    for (int c = 0; c < _childSyncCache.Count; c++)
                    {
                        var ch = _childSyncCache[c];
                        if (ch.MeshFilter != null && ch.MeshFilter.sharedMesh != null && ch.Material != null)
                        {
                            _screenCmd.DrawMesh(ch.MeshFilter.sharedMesh, ch.transform.localToWorldMatrix, ch.Material, 0, 0);
                        }
                    }
                }

                if (s.CursorDot != null && s.CursorDot.activeSelf && s.CursorMeshFilter != null && s.CursorMaterial != null)
                {
                    _screenCmd.DrawMesh(s.CursorMeshFilter.sharedMesh, s.CursorDot.transform.localToWorldMatrix, s.CursorMaterial, 0, 0);
                }
            }
        }

        private void HideAllCursors()
        {
            for (int i = 0; i < _screens.Count; i++)
            {
                _screens[i].SetCursorVisible(false);
            }
        }

        private void HandlePlacingMode(SpatialScreen screen)
        {
            if (Input.GetKeyDown(_cfgSnapKey.Value))
            {
                screen.SnapToSurfaces = !screen.SnapToSurfaces;
                RefreshIgnoredColliders();
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (shift && screen.WindowTexture != null)
                {
                    screen.WindowTexture.scalePer1000Pixel = Mathf.Clamp(screen.WindowTexture.scalePer1000Pixel + scroll * 0.1f, 0.15f, 5.0f);
                }
                else
                {
                    screen.PlaceDistance = Mathf.Clamp(screen.PlaceDistance + scroll * 0.2f, 0.4f, 8.0f);
                }
            }

            Transform camTf = Camera.main.transform;

            if (!screen.FollowPlayer && screen.SnapToSurfaces && TryRaycastRealWall(camTf.position, camTf.forward, 8.0f, out RaycastHit wallHit))
            {
                screen.Root.transform.position = wallHit.point + wallHit.normal * 0.045f;
                Vector3 upRef = Mathf.Abs(wallHit.normal.y) > 0.95f ? camTf.forward : Vector3.up;
                screen.Root.transform.rotation = Quaternion.LookRotation(-wallHit.normal, upRef);
                return;
            }

            Vector3 targetPos = camTf.position + camTf.forward * screen.PlaceDistance;
            screen.Root.transform.position = Vector3.Lerp(screen.Root.transform.position, targetPos, Time.deltaTime * 15f);
            screen.Root.transform.rotation = Quaternion.LookRotation(screen.Root.transform.position - camTf.position);
        }

        private void HandleInteractionMode()
        {
            if (_screens.Count == 0)
            {
                _lookedAtScreen = null;
                _hasScreenHit = false;
                _lastMoveX = -1;
                _lastMoveY = -1;
                return;
            }

            Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            SpatialScreen closestScreen = null;
            RaycastHit closestHit = default;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _screens.Count; i++)
            {
                var s = _screens[i];
                if (s.Collider != null && s.Collider.Raycast(ray, out RaycastHit hit, 10f))
                {
                    if (hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        closestScreen = s;
                        closestHit = hit;
                    }
                }
            }

            if (closestScreen == null)
            {
                HideAllCursors();
                _lookedAtScreen = null;
                _hasScreenHit = false;
                _lastMoveX = -1;
                _lastMoveY = -1;
                return;
            }

            for (int i = 0; i < _screens.Count; i++)
            {
                if (_screens[i] != closestScreen)
                    _screens[i].SetCursorVisible(false);
            }

            _lookedAtScreen = closestScreen;
            _hasScreenHit = true;
            _lastHitUV = closestHit.textureCoord;
            closestScreen.SetCursorVisible(true, closestHit.point + closestHit.normal * 0.005f);

            float scroll = Input.mouseScrollDelta.y;
            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool wantScroll = Mathf.Abs(scroll) > 0.01f && (!_cfgRequireAltScroll.Value || altHeld);

            bool wantAction = wantScroll
                              || Input.GetKeyDown(_cfgLeftClickKey.Value)
                              || Input.GetKeyDown(_cfgRightClickKey.Value)
                              || Input.GetKeyDown(_cfgMiddleClickKey.Value)
                              || Input.GetKeyDown(_cfgBackMouseKey.Value)
                              || Input.GetKeyDown(_cfgForwardMouseKey.Value)
                              || _pressedTargetHwnd != IntPtr.Zero
                              || _pressedRightHwnd != IntPtr.Zero
                              || _pressedMiddleHwnd != IntPtr.Zero
                              || _cfgBgHoverMode.Value != BgHoverMode.Off;

            if (!wantAction) return;

            IntPtr targetRoot = IntPtr.Zero;
            int targetX = 0, targetY = 0;
            bool hasCoords = false;

            if (closestScreen.IsDesktopMode)
            {
                if (WinApi.TryGetMonitorRect(closestScreen.DesktopIndex, out WinApi.RECT monRect) &&
                    WinApi.TryGetPointInRect(monRect, closestHit.textureCoord, out targetX, out targetY))
                {
                    targetRoot = WinApi.GetRootWindowAtPoint(targetX, targetY);
                    hasCoords = targetRoot != IntPtr.Zero;
                }
            }
            else if (closestScreen.Window != null)
            {
                IntPtr baseRoot = closestScreen.Window.handle;
                if (WinApi.TryGetWindowScreenPoint(baseRoot, closestHit.textureCoord, out targetX, out targetY))
                {
                    targetRoot = WinApi.ResolveSameProcessWindowAtPoint(baseRoot, targetX, targetY);
                    hasCoords = targetRoot != IntPtr.Zero;
                }
            }

            if (!hasCoords) return;

            if (!closestScreen.IsDesktopMode && (wantScroll || Input.GetKeyDown(_cfgLeftClickKey.Value) || Input.GetKeyDown(_cfgRightClickKey.Value) || Input.GetKeyDown(_cfgMiddleClickKey.Value)))
            {
                IntPtr fgEft = WinApi.GetForegroundWindow();
                IntPtr topAtPt = WinApi.GetRootWindowAtPoint(targetX, targetY);
                if (topAtPt != IntPtr.Zero && topAtPt != targetRoot && topAtPt != fgEft)
                {
                    WinApi.BringWindowBelowEft(targetRoot, fgEft);
                }
            }

            bool isHoldingLeft = Input.GetKey(_cfgLeftClickKey.Value) && _pressedTargetHwnd == targetRoot;
            bool isHoldingRight = Input.GetKey(_cfgRightClickKey.Value) && _pressedRightHwnd == targetRoot;
            bool isHoldingMiddle = Input.GetKey(_cfgMiddleClickKey.Value) && _pressedMiddleHwnd == targetRoot;
            bool isHoldingAny = isHoldingLeft || isHoldingRight || isHoldingMiddle;

            if (Input.GetKeyDown(_cfgLeftClickKey.Value))
            {
                ReleaseHeldMouse();
                _activeScreen = closestScreen;
                IntPtr baseRoot = (!closestScreen.IsDesktopMode && closestScreen.Window != null) ? closestScreen.Window.handle : targetRoot;
                if (_cfgEnableMicroClick.Value &&
                    WinApi.IsMicroClickTarget(baseRoot, targetRoot, targetX, targetY, out bool needsForceFocus, out string microReason))
                {
                    StartCoroutine(MicroClickCoroutine(targetRoot, targetX, targetY, needsForceFocus, microReason));
                    return;
                }

                _pressedTargetHwnd = targetRoot;
                _pressedLastX = targetX;
                _pressedLastY = targetY;
                _lastMoveX = targetX;
                _lastMoveY = targetY;
                _guardBgClickTarget = targetRoot;
                _guardBgClickUntil = Time.unscaledTime + 0.5f;
                WinApi.SendMouseDownAtPoint(targetRoot, targetX, targetY);
            }
            else if (isHoldingAny)
            {
                if (targetX != _lastMoveX || targetY != _lastMoveY)
                {
                    _lastMoveX = targetX;
                    _lastMoveY = targetY;
                    _pressedLastX = targetX;
                    _pressedLastY = targetY;

                    int mkFlags = 0;
                    if (isHoldingLeft) mkFlags |= WinApi.MK_LBUTTON;
                    if (isHoldingRight) mkFlags |= WinApi.MK_RBUTTON;
                    if (isHoldingMiddle) mkFlags |= WinApi.MK_MBUTTON;

                    WinApi.SendMouseMove(targetRoot, targetX, targetY, mkFlags);
                }
            }
            else if (_cfgBgHoverMode.Value == BgHoverMode.EveryFrame)
            {
                WinApi.SendMouseMove(targetRoot, targetX, targetY, 0);
            }
            else if (_cfgBgHoverMode.Value == BgHoverMode.OnMove3Px)
            {
                if (Mathf.Abs(targetX - _lastHoverX) >= 3 || Mathf.Abs(targetY - _lastHoverY) >= 3)
                {
                    _lastHoverX = targetX;
                    _lastHoverY = targetY;
                    WinApi.SendMouseMove(targetRoot, targetX, targetY, 0);
                }
            }

            if (Input.GetKeyDown(_cfgRightClickKey.Value))
            {
                _activeScreen = closestScreen;
                _pressedRightHwnd = targetRoot;
                _pressedLastX = targetX;
                _pressedLastY = targetY;
                _guardBgClickTarget = targetRoot;
                _guardBgClickUntil = Time.unscaledTime + 0.5f;
                WinApi.SendRightDownAtPoint(targetRoot, targetX, targetY);
            }

            if (Input.GetKeyDown(_cfgMiddleClickKey.Value))
            {
                _activeScreen = closestScreen;
                _pressedMiddleHwnd = targetRoot;
                _pressedLastX = targetX;
                _pressedLastY = targetY;
                _guardBgClickTarget = targetRoot;
                _guardBgClickUntil = Time.unscaledTime + 0.5f;
                WinApi.SendMiddleDownAtPoint(targetRoot, targetX, targetY);
            }

            if (Input.GetKeyDown(_cfgBackMouseKey.Value))
            {
                _activeScreen = closestScreen;
                _pressedX1Hwnd = targetRoot;
                _pressedLastX = targetX;
                _pressedLastY = targetY;
                WinApi.SendXButtonDownAtPoint(targetRoot, targetX, targetY, 1);
            }

            if (Input.GetKeyDown(_cfgForwardMouseKey.Value))
            {
                _activeScreen = closestScreen;
                _pressedX2Hwnd = targetRoot;
                _pressedLastX = targetX;
                _pressedLastY = targetY;
                WinApi.SendXButtonDownAtPoint(targetRoot, targetX, targetY, 2);
            }

            if (wantScroll)
            {
                WinApi.SendMouseWheelAtPoint(targetRoot, targetX, targetY, Mathf.RoundToInt(scroll * 120f));
            }
        }

        private IEnumerator MicroClickCoroutine(IntPtr targetRoot, int sx, int sy, bool needsForceFocus, string reason)
        {
            _isMicroClickRunning = true;
            _isMicroClickClicking = false;
            IntPtr prevFg = WinApi.GetForegroundWindow();
            IntPtr prevAbove = needsForceFocus ? WinApi.GetWindowAbove(targetRoot) : IntPtr.Zero;
            CursorLockMode prevLock = Cursor.lockState;
            Application.runInBackground = true;

            BlockEftMouseUntil = Time.unscaledTime + 0.6f;

            try
            {
                float waitStart = Time.unscaledTime;
                while ((Input.GetKey(_cfgLeftClickKey.Value) || (WinApi.GetAsyncKeyState(0x01) & 0x8000) != 0) &&
                       Time.unscaledTime - waitStart < 0.5f)
                {
                    BlockEftMouseUntil = Time.unscaledTime + 0.25f;
                    yield return null;
                }

                _isMicroClickClicking = true;
                BlockEftLook = true;
                BlockEftScroll = true;

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;

                if (needsForceFocus)
                {
                    WinApi.ForceFocusWindow(targetRoot);
                }

                WinApi.SetCursorPos(sx, sy);
                yield return null;

                WinApi.SetCursorPos(sx, sy);
                WinApi.SendRealLeftDown();
                yield return null;

                WinApi.SetCursorPos(sx, sy);
                WinApi.SendRealLeftUp();

                yield return new WaitForSecondsRealtime(0.015f);
            }
            finally
            {
                if (prevFg != IntPtr.Zero && WinApi.IsWindow(prevFg))
                {
                    WinApi.ForceFocusWindow(prevFg);
                    if (prevAbove != IntPtr.Zero)
                    {
                        WinApi.RestoreZOrderBelow(targetRoot, prevAbove);
                    }
                }

                Cursor.lockState = prevLock;
                Cursor.visible = false;
                BlockEftLook = false;
                BlockEftScroll = false;
                BlockEftMouseUntil = Time.unscaledTime + 0.15f;
                _isMicroClickClicking = false;
                _isMicroClickRunning = false;
            }
        }

        private void SnapshotOpenWindowsForFocus(IntPtr currentFocusedHwnd)
        {
            _preExistingHwnds.Clear();
            _pendingSpawnHwnd = IntPtr.Zero;

            foreach (var w in UwcManager.windows.Values)
            {
                if (w == null || w.handle == IntPtr.Zero || w.handle == currentFocusedHwnd) continue;
                if (w.isAltTabWindow && !w.isMinimized && !string.IsNullOrEmpty(w.title))
                {
                    _preExistingHwnds.Add(w.handle);
                }
            }
        }

        private void ToggleFocusMode()
        {
            if (_isMicroClickRunning) return;
            if (_isFocusMode)
            {
                ExitFocusMode();
                return;
            }

            if (_showMenu || _draggedScreen != null) return;

            ReleaseHeldMouse();
            if (_weLockedCenterClip)
            {
                WinApi.ClearClipCursor();
                _weLockedCenterClip = false;
            }

            SpatialScreen target = _lookedAtScreen;
            if (target == null) return;

            if (target.IsDesktopMode)
            {
                if (!WinApi.TryGetMonitorRect(target.DesktopIndex, out WinApi.RECT monRect)) return;

                _focusedScreen = target;
                _activeScreen = target;
                _eftHwnd = WinApi.GetForegroundWindow();
                Application.runInBackground = true;

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;

                Vector2 targetUV = (_lookedAtScreen == target && _hasScreenHit) ? _lastHitUV : new Vector2(0.5f, 0.5f);
                if (WinApi.TryGetPointInRect(monRect, targetUV, out int sx, out int sy))
                {
                    IntPtr rootUnderCursor = WinApi.GetRootWindowAtPoint(sx, sy);
                    if (rootUnderCursor != IntPtr.Zero && rootUnderCursor != _eftHwnd)
                    {
                        WinApi.ForceFocusWindow(rootUnderCursor);
                    }
                    WinApi.SetCursorPos(sx, sy);
                }

                SnapshotOpenWindowsForFocus(target.AttachedHwnd);
                _nextClampBoundsRefresh = 0f;
                _isFocusMode = true;
                _focusEnteredTime = Time.unscaledTime;
                return;
            }

            if (target.Window == null) return;

            UwcWindow win = target.Window;
            if (win.handle == IntPtr.Zero || win.isMinimized) return;
            if (!WinApi.TryGetVisibleWindowRect(win.handle, out WinApi.RECT winRect)) return;

            _focusedScreen = target;
            _activeScreen = target;
            _eftHwnd = WinApi.GetForegroundWindow();
            Application.runInBackground = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;

            WinApi.ForceFocusWindow(win.handle);

            Vector2 uv = (_lookedAtScreen == target && _hasScreenHit) ? _lastHitUV : new Vector2(0.5f, 0.5f);
            if (WinApi.TryGetPointInRect(winRect, uv, out int wx, out int wy))
            {
                WinApi.SetCursorPos(wx, wy);
            }

            SnapshotOpenWindowsForFocus(target.AttachedHwnd);
            _nextClampBoundsRefresh = 0f;
            _isFocusMode = true;
            _focusEnteredTime = Time.unscaledTime;
        }

        private void ExitFocusMode()
        {
            if (_eftHwnd != IntPtr.Zero)
            {
                WinApi.ForceFocusWindow(_eftHwnd);
                _exitFocusRetriesRemaining = 5;
                _exitFocusNextRetryTime = Time.unscaledTime + 0.08f;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            BlockEftMouseUntil = Time.unscaledTime + 0.2f;
            _isFocusMode = false;
            _focusedScreen = null;
        }

        private void SaveLayout()
        {
            SpatialStorage.Save(LayoutFilePath, _screens);
            Log.LogInfo($"Saved layout to {LayoutFilePath}");
        }

        private void LoadLayout()
        {
            var saved = SpatialStorage.Load(LayoutFilePath);
            if (saved.Count == 0)
            {
                Log.LogWarning("No saved layout found.");
                return;
            }

            foreach (var s in _screens) s.Destroy();
            _screens.Clear();
            UwcManager.UpdateAltTabWindowTitles();

            foreach (var item in saved)
            {
                var screen = CreateNewScreen();
                screen.Root.transform.SetPositionAndRotation(item.Position, item.Rotation);
                if (screen.WindowTexture != null) screen.WindowTexture.scalePer1000Pixel = item.ScalePer1000;
                screen.Brightness = item.Brightness;
                screen.FollowPlayer = item.FollowPlayer;
                screen.Billboard = item.Billboard;
                screen.IgnoreDepth = item.IgnoreDepth;
                screen.Opacity = item.Opacity;
                screen.Gamma = item.Gamma;
                screen.FlipDepthY = item.FlipDepthY;

                if (item.FollowPlayer && Camera.main != null)
                {
                    screen.SaveLocalOffsetFromCamera(Camera.main.transform);
                }

                if (item.IsDesktop)
                {
                    screen.AttachDesktop(item.DesktopIndex);
                }
                else if (!string.IsNullOrEmpty(item.WindowTitleHint))
                {
                    var win = UwcManager.Find(item.WindowTitleHint, true);
                    if (win != null) screen.AttachWindow(win);
                }
            }

            Log.LogInfo($"Loaded {saved.Count} screens from layout.");
            SyncMenuInputStrings();
        }

        private void RefreshIgnoredColliders()
        {
            _ignoredColliders.Clear();
            foreach (var s in _screens)
            {
                if (s.Collider != null) _ignoredColliders.Add(s.Collider);
            }

            if (Singleton<GameWorld>.Instantiated && Singleton<GameWorld>.Instance.MainPlayer != null)
            {
                foreach (var col in Singleton<GameWorld>.Instance.MainPlayer.GetComponentsInChildren<Collider>(true))
                {
                    _ignoredColliders.Add(col);
                }
            }

            if (Camera.main != null)
            {
                foreach (var col in Camera.main.transform.root.GetComponentsInChildren<Collider>(true))
                {
                    _ignoredColliders.Add(col);
                }
            }
        }

        private bool TryRaycastRealWall(Vector3 origin, Vector3 direction, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            int hitCount = Physics.RaycastNonAlloc(origin, direction, _rayHits, maxDist, _wallLayerMask, QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            int validIndex = -1;

            for (int i = 0; i < hitCount; i++)
            {
                ref RaycastHit h = ref _rayHits[i];
                if (h.distance < 0.25f) continue;

                Collider col = h.collider;
                if (col == null || _ignoredColliders.Contains(col)) continue;

                int colId = col.GetInstanceID();
                if (!_skipCache.TryGetValue(colId, out bool skip))
                {
                    if (col.isTrigger)
                    {
                        skip = true;
                    }
                    else
                    {
                        string n = col.gameObject.name;
                        skip = n.IndexOf("spawn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("exp_area", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("trigger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("volume", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("decal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("zone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("portal", StringComparison.OrdinalIgnoreCase) >= 0;
                    }

                    if (_skipCache.Count > 4096) _skipCache.Clear();
                    _skipCache[colId] = skip;
                }

                if (skip) continue;

                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    validIndex = i;
                }
            }

            if (validIndex != -1)
            {
                bestHit = _rayHits[validIndex];
                return true;
            }

            return false;
        }

        private void DrawStatusBanner(string text)
        {
            if (_bannerStyle == null)
            {
                _bannerStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(14, 14, 8, 8),
                    wordWrap = false
                };
                _bannerStyle.normal.textColor = Color.white;
            }

            Vector2 size = _bannerStyle.CalcSize(new GUIContent(text));
            float width = Mathf.Max(460f, size.x + 16f);
            float height = Mathf.Max(36f, size.y + 6f);
            GUI.Box(new Rect(15, 15, width, height), text, _bannerStyle);
        }

        private void SyncMenuInputStrings()
        {
            if (_activeScreen == null)
            {
                _uiEditScreenId = -1;
                return;
            }
            _uiEditScreenId = _activeScreen.Id;
            _uiStrBrightness = _activeScreen.Brightness.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            _uiStrOpacity = _activeScreen.Opacity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            _uiStrGamma = _activeScreen.Gamma.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (_activeScreen.WindowTexture != null)
                _uiStrScale = _activeScreen.WindowTexture.scalePer1000Pixel.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool TryParseFloatFlexible(string s, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string norm = s.Trim().Replace(',', '.');
            return float.TryParse(norm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        private float DrawFloatInput(string label, ref string textBuf, float currentVal, float min, float max, float step)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(135));

            if (GUILayout.Button("-", GUILayout.Width(28)))
            {
                currentVal = Mathf.Clamp(currentVal - step, min, max);
                textBuf = currentVal.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            }

            string nextText = GUILayout.TextField(textBuf, GUILayout.Width(80));
            if (nextText != textBuf)
            {
                textBuf = nextText;
                if (TryParseFloatFlexible(textBuf, out float parsed))
                {
                    currentVal = Mathf.Clamp(parsed, min, max);
                }
            }

            if (GUILayout.Button("+", GUILayout.Width(28)))
            {
                currentVal = Mathf.Clamp(currentVal + step, min, max);
                textBuf = currentVal.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            }

            GUILayout.Label($"({min:0.##}..{max:0.##})", GUILayout.Width(80));
            GUILayout.EndHorizontal();
            return currentVal;
        }

        private void OnGUI()
        {
            if (_isFocusMode && _focusedScreen != null)
            {
                DrawStatusBanner($"[FOCUS MODE] {_focusedScreen.DisplayName}  |  {_cfgFocusKey.Value} — вернуть управление в игру");
            }
            else if (_draggedScreen != null)
            {
                DrawStatusBanner($"[ПЕРЕМЕЩЕНИЕ] Колесо: дистанция  |  Shift+Колесо: размер  |  {_cfgSnapKey.Value}: стены  |  {_cfgGrabKey.Value}: готово");
            }

            if (!_showMenu) return;

            if (_leftButtonStyle == null)
            {
                _leftButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(10, 10, 4, 4),
                    clipping = TextClipping.Clip
                };
            }

            GUILayout.BeginArea(new Rect(20, 62, 620, 700), $"EscapeFromDWM 0.7.0 ({_cfgMenuKey.Value} — закрыть)", GUI.skin.window);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Добавить экран", GUILayout.Height(28)))
            {
                CreateNewScreen();
            }
            if (_activeScreen != null && GUILayout.Button("Удалить", GUILayout.Height(28), GUILayout.Width(90)))
            {
                RemoveScreen(_activeScreen);
            }
            if (GUILayout.Button("Сохранить", GUILayout.Height(28), GUILayout.Width(100)))
            {
                SaveLayout();
            }
            if (GUILayout.Button("Загрузить", GUILayout.Height(28), GUILayout.Width(100)))
            {
                LoadLayout();
            }
            GUILayout.EndHorizontal();

            if (_screens.Count > 0)
            {
                GUILayout.Label("Активные 3D-экраны:");
                for (int i = 0; i < _screens.Count; i++)
                {
                    var s = _screens[i];
                    string tag = (s == _activeScreen) ? $"▶ {s.DisplayName}" : $"   {s.DisplayName}";
                    if (GUILayout.Button(tag, _leftButtonStyle, GUILayout.Width(590)))
                    {
                        _activeScreen = s;
                    }
                }
            }

            if (_activeScreen != null)
            {
                GUILayout.Space(8);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Настройки: {_activeScreen.DisplayName}");

                GUILayout.BeginHorizontal();
                bool newFollow = GUILayout.Toggle(_activeScreen.FollowPlayer, " Носить с собой (HUD)");
                if (newFollow != _activeScreen.FollowPlayer)
                {
                    _activeScreen.FollowPlayer = newFollow;
                    if (newFollow && Camera.main != null)
                    {
                        _activeScreen.SaveLocalOffsetFromCamera(Camera.main.transform);
                    }
                }
                _activeScreen.Billboard = GUILayout.Toggle(_activeScreen.Billboard, " Поворачиваться к игроку");
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                bool newIgnoreDepth = GUILayout.Toggle(_activeScreen.IgnoreDepth, " Поверх стен / HUD (IgnoreDepth)");
                if (newIgnoreDepth != _activeScreen.IgnoreDepth)
                {
                    _activeScreen.IgnoreDepth = newIgnoreDepth;
                }
                if (!_activeScreen.IsDesktopMode)
                {
                    _activeScreen.SpawnNewWindowsAsScreens = GUILayout.Toggle(_activeScreen.SpawnNewWindowsAsScreens, " Новые окна -> в отдельный 3D-экран");
                }
                GUILayout.EndHorizontal();

                if (!_activeScreen.IsDesktopMode)
                {
                    bool newPopups = GUILayout.Toggle(_activeScreen.ShowChildPopups, " Всплывающие меню/диалоги (тест)");
                    if (newPopups != _activeScreen.ShowChildPopups)
                    {
                        _activeScreen.SetShowChildPopups(newPopups);
                    }
                }

                if (_activeScreen.Id != _uiEditScreenId) SyncMenuInputStrings();

                _activeScreen.Brightness = DrawFloatInput("Яркость:", ref _uiStrBrightness, _activeScreen.Brightness, 0.1f, 2.5f, 0.1f);
                _activeScreen.Opacity = DrawFloatInput("Прозрачность:", ref _uiStrOpacity, _activeScreen.Opacity, 0.0f, 1.0f, 0.1f);
                _activeScreen.Gamma = DrawFloatInput("Гамма:", ref _uiStrGamma, _activeScreen.Gamma, 0.2f, 3.0f, 0.1f);

                _activeScreen.FlipDepthY = GUILayout.Toggle(_activeScreen.FlipDepthY, " Flip Depth Y (тест оси глубины)");

                if (_activeScreen.WindowTexture != null)
                {
                    _activeScreen.WindowTexture.scalePer1000Pixel = DrawFloatInput("Размер:", ref _uiStrScale, _activeScreen.WindowTexture.scalePer1000Pixel, 0.15f, 5.0f, 0.1f);
                }

                GUILayout.EndVertical();
            }

            GUILayout.Space(8);

            int deskCount = UwcManager.desktopCount;
            if (deskCount > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Весь рабочий стол:", GUILayout.Width(140));
                for (int d = 0; d < deskCount; d++)
                {
                    if (GUILayout.Button($"Монитор #{d + 1}"))
                    {
                        if (_activeScreen == null) CreateNewScreen();
                        _activeScreen.AttachDesktop(d);
                        _showMenu = false;
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                        BlockEftMouseUntil = Time.unscaledTime + 0.15f;
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Выбрать окно Windows (клик слева):");
            if (GUILayout.Button("Обновить", GUILayout.Width(100)))
            {
                UwcManager.UpdateAltTabWindowTitles();
            }
            GUILayout.EndHorizontal();

            _windowScrollPos = GUILayout.BeginScrollView(_windowScrollPos, false, true);

            if (Event.current.type == EventType.Layout)
            {
                _uiCachedWindows = UwcManager.windows.Values
                    .Where(w => w != null && w.isAltTabWindow && !string.IsNullOrEmpty(w.title))
                    .ToList();
            }

            foreach (var win in _uiCachedWindows)
            {
                string label = $"{win.title}  [{win.width}x{win.height}]";
                if (win.isMinimized) label = "[СВЕРНУТО] " + label;

                if (GUILayout.Button(label, _leftButtonStyle, GUILayout.Width(570)))
                {
                    if (_activeScreen == null) CreateNewScreen();
                    _activeScreen.AttachWindow(win);
                    _showMenu = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    BlockEftMouseUntil = Time.unscaledTime + 0.15f;
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetAxis))]
    internal static class BlockAxisPatch
    {
        static void Postfix(string axisName, ref float __result)
        {
            if (Plugin.BlockEftLook && (axisName == "Mouse X" || axisName == "Mouse Y" || axisName == "Mouse ScrollWheel"))
            {
                __result = 0f;
            }
            else if (Plugin.BlockEftScroll && axisName == "Mouse ScrollWheel")
            {
                __result = 0f;
            }
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetAxisRaw))]
    internal static class BlockAxisRawPatch
    {
        static void Postfix(string axisName, ref float __result)
        {
            if (Plugin.BlockEftLook && (axisName == "Mouse X" || axisName == "Mouse Y" || axisName == "Mouse ScrollWheel"))
            {
                __result = 0f;
            }
            else if (Plugin.BlockEftScroll && axisName == "Mouse ScrollWheel")
            {
                __result = 0f;
            }
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetMouseButton))]
    internal static class BlockMouseButtonPatch
    {
        static void Postfix(ref bool __result)
        {
            if (Time.unscaledTime < Plugin.BlockEftMouseUntil) __result = false;
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetMouseButtonDown))]
    internal static class BlockMouseButtonDownPatch
    {
        static void Postfix(ref bool __result)
        {
            if (Time.unscaledTime < Plugin.BlockEftMouseUntil) __result = false;
        }
    }

    [HarmonyPatch(typeof(Input), nameof(Input.GetMouseButtonUp))]
    internal static class BlockMouseButtonUpPatch
    {
        static void Postfix(ref bool __result)
        {
            if (Time.unscaledTime < Plugin.BlockEftMouseUntil) __result = false;
        }
    }
}