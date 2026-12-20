using System;
using UnityEngine;
using uWindowCapture;

namespace EscapeFromDWM
{
    public class SpatialScreen
    {
        private static GameObject _childWindowPrefab;
        private static Shader _customShader;

        public static void SetCustomShader(Shader shader)
        {
            _customShader = shader;
        }

        public static bool HasCustomShader => _customShader != null;

        public int Id { get; }
        public GameObject Root { get; private set; }
        public MeshFilter MeshFilter { get; private set; }
        public MeshCollider Collider { get; private set; }
        public MeshRenderer Renderer { get; private set; }
        public Material ScreenMaterial { get; private set; }
        public UwcWindowTexture WindowTexture { get; private set; }

        public GameObject CursorDot { get; private set; }
        public MeshFilter CursorMeshFilter { get; private set; }
        public MeshRenderer CursorRenderer { get; private set; }
        public Material CursorMaterial { get; private set; }

        public bool UsingCustomShader { get; private set; }

        public bool IsDesktopMode { get; private set; } = false;
        public int DesktopIndex { get; private set; } = 0;

        public bool SpawnNewWindowsAsScreens { get; set; } = true;
        public bool AutoSpawned { get; set; } = false;
        public SpatialScreen ParentScreen { get; set; } = null;
        public IntPtr AttachedHwnd { get; private set; } = IntPtr.Zero;

        public bool FollowPlayer { get; set; } = false;
        public bool Billboard { get; set; } = false;
        public bool SnapToSurfaces { get; set; } = false;
        public float PlaceDistance { get; set; } = 1.6f;

        public float AttachedAtTime { get; private set; } = 0f;
        public bool ShowChildPopups { get; private set; } = false;

        private bool _ignoreDepth = false;
        public bool IgnoreDepth
        {
            get => _ignoreDepth;
            set
            {
                _ignoreDepth = value;
                ApplyShaderParams();
            }
        }

        private float _brightness = 1.0f;
        public float Brightness
        {
            get => _brightness;
            set
            {
                _brightness = Mathf.Clamp(value, 0.1f, 2.5f);
                ApplyShaderParams();
            }
        }

        private float _opacity = 1.0f;
        public float Opacity
        {
            get => _opacity;
            set
            {
                _opacity = Mathf.Clamp01(value);
                ApplyShaderParams();
            }
        }

        private float _gamma = 1.0f;
        public float Gamma
        {
            get => _gamma;
            set
            {
                _gamma = Mathf.Clamp(value, 0.2f, 3.0f);
                ApplyShaderParams();
            }
        }

        private bool _flipDepthY = false;
        public bool FlipDepthY
        {
            get => _flipDepthY;
            set
            {
                _flipDepthY = value;
                ApplyShaderParams();
            }
        }

        private Vector4 _cropRect = new Vector4(0f, 0f, 1f, 1f);
        public Vector4 CropRect
        {
            get => _cropRect;
            set
            {
                _cropRect = value;
                ApplyShaderParams();
            }
        }

        public Vector3 LocalOffsetToCam { get; set; } = new Vector3(0.55f, -0.15f, 1.1f);
        public Quaternion LocalRotToCam { get; set; } = Quaternion.identity;

        private Texture _lastTex;
        private readonly int _hiddenLayer;

        public UwcWindow Window => WindowTexture != null ? WindowTexture.window : null;

        public string DisplayName
        {
            get
            {
                if (IsDesktopMode)
                    return $"Экран #{Id} [Монитор #{DesktopIndex + 1}]";

                string wTitle = Window != null && !string.IsNullOrEmpty(Window.title)
                    ? Window.title
                    : "Нет окна";
                if (wTitle.Length > 26) wTitle = wTitle.Substring(0, 26) + "...";
                return AutoSpawned ? $"Экран #{Id}* [{wTitle}]" : $"Экран #{Id} [{wTitle}]";
            }
        }

        public SpatialScreen(int id, Transform camTransform, int hiddenLayer)
        {
            Id = id;
            _hiddenLayer = hiddenLayer;
            CreateObjects(camTransform);
        }

        private static GameObject GetChildWindowPrefab()
        {
            if (_childWindowPrefab != null) return _childWindowPrefab;

            _childWindowPrefab = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _childWindowPrefab.name = "EscapeFromDWM_ChildPrefab";
            UnityEngine.Object.DontDestroyOnLoad(_childWindowPrefab);
            UnityEngine.Object.Destroy(_childWindowPrefab.GetComponent<Collider>());

            var mf = _childWindowPrefab.GetComponent<MeshFilter>();
            var mesh = mf.mesh;
            var uvs = mesh.uv;
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = new Vector2(uvs[i].x, 1f - uvs[i].y);
            mesh.uv = uvs;

            var mr = _childWindowPrefab.GetComponent<MeshRenderer>();
            mr.enabled = false;
            mr.sharedMaterial = CreateScreenMaterial(_customShader, Color.white);

            var childTex = _childWindowPrefab.AddComponent<UwcWindowTexture>();
            childTex.enabled = false;
            childTex.partialWindowTitle = "";
            childTex.type = WindowTextureType.Child;
            childTex.captureMode = CaptureMode.PrintWindow;
            childTex.captureRequestTiming = WindowTextureCaptureTiming.EveryFrame;
            childTex.captureFrameRate = 30;
            childTex.drawCursor = false;

            _childWindowPrefab.AddComponent<ChildWindowSync>();
            return _childWindowPrefab;
        }

        private static Material CreateScreenMaterial(Shader customShader, Color tint)
        {
            if (customShader != null)
            {
                var mat = new Material(customShader);
                mat.SetColor("_Color", tint);
                mat.SetFloat("_Brightness", 1.0f);
                mat.SetFloat("_Alpha", 1.0f);
                mat.SetFloat("_Gamma", 1.0f);
                mat.SetFloat("_UseDepthTest", 1.0f);
                mat.SetFloat("_DepthBias", 0.05f);
                mat.SetFloat("_FlipDepthY", 0.0f);
                mat.SetVector("_CropRect", new Vector4(0f, 0f, 1f, 1f));
                mat.SetFloat("_CullMode", 2.0f);
                mat.mainTexture = Texture2D.blackTexture;
                return mat;
            }

            var stdShader = Shader.Find("Standard");
            var fallback = new Material(stdShader);
            fallback.SetFloat("_Mode", 0f);
            fallback.color = Color.black;
            fallback.SetFloat("_Glossiness", 0f);
            fallback.SetFloat("_Metallic", 0f);
            fallback.EnableKeyword("_EMISSION");
            fallback.SetColor("_EmissionColor", tint);
            return fallback;
        }

        private void CreateObjects(Transform camTf)
        {
            UsingCustomShader = (_customShader != null);
            int targetLayer = UsingCustomShader ? _hiddenLayer : 0;

            Root = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Root.name = $"EscapeFromDWM_Screen_{Id}";
            Root.layer = targetLayer;

            MeshFilter = Root.GetComponent<MeshFilter>();
            Collider = Root.GetComponent<MeshCollider>();
            Renderer = Root.GetComponent<MeshRenderer>();

            var mesh = MeshFilter.mesh;
            var uvs = mesh.uv;
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = new Vector2(uvs[i].x, 1f - uvs[i].y);
            mesh.uv = uvs;
            Collider.sharedMesh = mesh;

            var baseMat = CreateScreenMaterial(_customShader, Color.white);
            Renderer.sharedMaterial = baseMat;
            ScreenMaterial = Renderer.material;
            if (ScreenMaterial != baseMat) UnityEngine.Object.Destroy(baseMat);

            WindowTexture = Root.AddComponent<UwcWindowTexture>();
            WindowTexture.enabled = false;
            WindowTexture.partialWindowTitle = "";
            WindowTexture.type = WindowTextureType.Window;
            WindowTexture.captureMode = CaptureMode.Auto;
            WindowTexture.captureRequestTiming = WindowTextureCaptureTiming.EveryFrame;
            WindowTexture.captureFrameRate = 60;

            WindowTexture.createChildWindows = false;
            WindowTexture.childWindowPrefab = null;
            WindowTexture.childWindowZDistance = 0.002f;

            WindowTexture.drawCursor = true;
            WindowTexture.scaleControlType = WindowTextureScaleControlType.BaseScale;
            WindowTexture.scalePer1000Pixel = 0.8f;

            Root.transform.localScale = new Vector3(1.6f, 0.9f, 1f);

            if (camTf != null)
            {
                Root.transform.position = camTf.position + camTf.forward * PlaceDistance;
                Root.transform.rotation = Quaternion.LookRotation(Root.transform.position - camTf.position);
                SaveLocalOffsetFromCamera(camTf);
            }

            CursorDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            CursorDot.name = $"EscapeFromDWM_CursorDot_{Id}";
            CursorDot.layer = targetLayer;
            UnityEngine.Object.Destroy(CursorDot.GetComponent<Collider>());
            CursorDot.transform.localScale = Vector3.one * 0.025f;

            CursorMeshFilter = CursorDot.GetComponent<MeshFilter>();
            CursorRenderer = CursorDot.GetComponent<MeshRenderer>();
            var baseDotMat = CreateScreenMaterial(_customShader, Color.green);
            CursorRenderer.sharedMaterial = baseDotMat;
            CursorMaterial = CursorRenderer.material;
            if (CursorMaterial != baseDotMat) UnityEngine.Object.Destroy(baseDotMat);

            if (UsingCustomShader)
            {
                CursorMaterial.mainTexture = Texture2D.whiteTexture;
                CursorMaterial.SetFloat("_DepthBias", 0.06f);
            }
            CursorDot.SetActive(false);

            ApplyShaderParams();
        }

        private void ApplyShaderParams()
        {
            if (ScreenMaterial == null) return;

            if (UsingCustomShader)
            {
                ScreenMaterial.SetFloat("_Brightness", _brightness);
                ScreenMaterial.SetFloat("_Alpha", _opacity);
                ScreenMaterial.SetFloat("_Gamma", _gamma);
                ScreenMaterial.SetFloat("_UseDepthTest", _ignoreDepth ? 0f : 1f);
                ScreenMaterial.SetFloat("_FlipDepthY", _flipDepthY ? 1f : 0f);
                ScreenMaterial.SetVector("_CropRect", _cropRect);

                if (CursorMaterial != null)
                {
                    CursorMaterial.SetFloat("_UseDepthTest", _ignoreDepth ? 0f : 1f);
                    CursorMaterial.SetFloat("_FlipDepthY", _flipDepthY ? 1f : 0f);
                    CursorMaterial.SetFloat("_Gamma", _gamma);
                }
            }
            else if (ScreenMaterial.HasProperty("_EmissionColor"))
            {
                ScreenMaterial.SetColor("_EmissionColor", Color.white * _brightness);
            }
        }

        public void SetShowChildPopups(bool enabled)
        {
            ShowChildPopups = enabled;
            if (WindowTexture != null)
            {
                WindowTexture.createChildWindows = enabled;
                WindowTexture.childWindowPrefab = enabled ? GetChildWindowPrefab() : null;
            }
        }

        public void AttachWindow(UwcWindow win)
        {
            if (WindowTexture == null || win == null) return;

            IsDesktopMode = false;
            AttachedHwnd = win.handle;
            AttachedAtTime = Time.unscaledTime;
            WindowTexture.type = WindowTextureType.Window;
            WindowTexture.partialWindowTitle = win.title ?? "";
            WindowTexture.window = win;
            WindowTexture.enabled = true;
            WindowTexture.RequestCapture();
            _lastTex = null;
        }

        public void AttachDesktop(int desktopIndex)
        {
            if (WindowTexture == null) return;

            IsDesktopMode = true;
            DesktopIndex = desktopIndex;
            AttachedHwnd = IntPtr.Zero;
            WindowTexture.partialWindowTitle = "";
            WindowTexture.window = null;
            WindowTexture.type = WindowTextureType.Desktop;
            WindowTexture.desktopIndex = desktopIndex;
            WindowTexture.enabled = true;
            WindowTexture.RequestCapture();
            _lastTex = null;
        }

        public void SaveLocalOffsetFromCamera(Transform camTf)
        {
            if (camTf == null || Root == null) return;
            LocalOffsetToCam = camTf.InverseTransformPoint(Root.transform.position);
            LocalRotToCam = Quaternion.Inverse(camTf.rotation) * Root.transform.rotation;
        }

        public void UpdateFollowOrBillboard(Transform camTf, bool isBeingDragged)
        {
            if (Root == null || camTf == null || isBeingDragged) return;

            if (FollowPlayer)
            {
                Root.transform.position = camTf.TransformPoint(LocalOffsetToCam);
                Root.transform.rotation = camTf.rotation * LocalRotToCam;
            }
            else if (Billboard)
            {
                Root.transform.rotation = Quaternion.LookRotation(Root.transform.position - camTf.position);
            }
        }

        public void SyncRuntimeState()
        {
            if (Renderer != null && Renderer.sharedMaterial != null && Renderer.sharedMaterial != ScreenMaterial)
            {
                ScreenMaterial = Renderer.sharedMaterial;
                ApplyShaderParams();
            }

            if (UsingCustomShader || ScreenMaterial == null) return;

            Texture currentTex = ScreenMaterial.mainTexture;
            if (currentTex != null && currentTex != _lastTex)
            {
                _lastTex = currentTex;
                if (ScreenMaterial.HasProperty("_EmissionMap"))
                    ScreenMaterial.SetTexture("_EmissionMap", currentTex);
            }
        }

        public void SetCaptureFrameRate(int fps)
        {
            if (WindowTexture != null && WindowTexture.captureFrameRate != fps)
            {
                WindowTexture.captureFrameRate = fps;
            }
        }

        public void SetCursorVisible(bool visible, Vector3 worldPos = default)
        {
            if (CursorDot == null) return;
            if (visible)
            {
                CursorDot.SetActive(true);
                CursorDot.transform.position = worldPos;
            }
            else if (CursorDot.activeSelf)
            {
                CursorDot.SetActive(false);
            }
        }

        public void Destroy()
        {
            if (CursorMaterial != null) UnityEngine.Object.Destroy(CursorMaterial);
            if (ScreenMaterial != null) UnityEngine.Object.Destroy(ScreenMaterial);
            if (CursorDot != null) UnityEngine.Object.Destroy(CursorDot);
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }
    }

    internal class ChildWindowSync : MonoBehaviour
    {
        public MeshFilter MeshFilter { get; private set; }
        public Material Material { get; private set; }

        private MeshRenderer _renderer;
        private MeshRenderer _parentRenderer;
        private Texture _lastTex;

        private void Awake()
        {
            if (transform.parent != null)
            {
                var uwcTex = GetComponent<UwcWindowTexture>();
                if (uwcTex != null) uwcTex.enabled = true;
            }
        }

        private void Start()
        {
            MeshFilter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                _renderer.enabled = true;
                Material = _renderer.material;
            }
            if (transform.parent != null)
            {
                _parentRenderer = transform.parent.GetComponent<MeshRenderer>();
                gameObject.layer = transform.parent.gameObject.layer;
            }
        }

        private void LateUpdate()
        {
            if (_renderer == null) return;
            if (_renderer.sharedMaterial != null && _renderer.sharedMaterial != Material)
                Material = _renderer.sharedMaterial;

            if (Material == null) return;

            if (transform.parent != null && gameObject.layer != transform.parent.gameObject.layer)
                gameObject.layer = transform.parent.gameObject.layer;

            if (SpatialScreen.HasCustomShader)
            {
                if (_parentRenderer != null && _parentRenderer.sharedMaterial != null)
                {
                    var pm = _parentRenderer.sharedMaterial;
                    Material.SetFloat("_Brightness", pm.GetFloat("_Brightness"));
                    Material.SetFloat("_Alpha", pm.GetFloat("_Alpha"));
                    Material.SetFloat("_Gamma", pm.GetFloat("_Gamma"));
                    Material.SetFloat("_UseDepthTest", pm.GetFloat("_UseDepthTest"));
                    Material.SetFloat("_FlipDepthY", pm.GetFloat("_FlipDepthY"));
                }
            }
            else
            {
                Texture tex = Material.mainTexture;
                if (tex != null && tex != _lastTex)
                {
                    _lastTex = tex;
                    if (Material.HasProperty("_EmissionMap"))
                        Material.SetTexture("_EmissionMap", tex);
                }

                if (_parentRenderer != null && _parentRenderer.sharedMaterial != null && _parentRenderer.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    Material.SetColor("_EmissionColor", _parentRenderer.sharedMaterial.GetColor("_EmissionColor"));
                }
            }
        }

        private void OnDestroy()
        {
            if (Material != null)
            {
                UnityEngine.Object.Destroy(Material);
                Material = null;
            }
        }
    }
}