using UnityEngine;
using UnityEngine.Rendering;

public struct CpuLightingData
{
    public float ambientIntensity;
    public Color directionalLightColor;
    public float directionalLightIntensity;
    public MyVector3 directionToLight;

    public CpuLightingData(
        float ambientIntensity,
        Color directionalLightColor,
        float directionalLightIntensity,
        MyVector3 directionToLight)
    {
        this.ambientIntensity = ambientIntensity;
        this.directionalLightColor = directionalLightColor;
        this.directionalLightIntensity = directionalLightIntensity;
        this.directionToLight = directionToLight;
    }
}

[RequireComponent(typeof(Camera))]
public class CpuRenderer : MonoBehaviour
{
    [Header("Overlay Texture")]
    public int textureWidth = 512;
    public int textureHeight = 512;

    [Header("Pipeline")]
    public bool renderEveryFrame = true;
    public bool renderWireframe = true;
    public bool renderFragments = true;

    [Header("Style")]
    public Color wireframeColor = Color.white;
    public Color clearColor = new Color(0f, 0f, 0f, 0f);
    [Min(0.25f)] public float wireframeThickness = 1f;

    [Header("Texturing")]
    public bool usePointTextureSampling = true;

    [Header("Logging")]
    [SerializeField] private bool enableLogs = true;
    [SerializeField] private bool logRenderEveryFrame;
    [SerializeField] private bool logMissingData = true;

    private const float NearPlaneEpsilon = 0.0001f;
    private const float ReciprocalEpsilon = 0.000001f;
    private const float AreaEpsilon = 0.0001f;
    private Texture2D _overlayTexture;
    private Color[] _colorBuffer;
    private float[] _depthBuffer;
    private Material _compositeMaterial;
    private Camera _unityCamera;

    private MyVector3[] _vertices;
    private MyVector3[] _normals;
    private Vector2[] _uvs;
    private int[] _indices;
    private Color _materialColor = Color.white;
    private Texture2D _materialTexture;
    private Vector2 _materialTextureScale = Vector2.one;
    private Vector2 _materialTextureOffset = Vector2.zero;
    private MyCameraData _cameraData;
    private MyMatrix4x4 _worldMatrix = MyMatrix4x4.Identity;
    private CpuLightingData _lightingData = new CpuLightingData(0.15f, Color.white, 1f, new MyVector3(0f, 1f, 0f));

    private bool _hasMeshData;
    private bool _hasCameraData;
    private bool _hasLightingData;
    private bool _missingMeshWarningLogged;
    private bool _missingCameraWarningLogged;
    private bool _missingLightingWarningLogged;
    private bool _missingShaderWarningLogged;
    private bool _missingCompositeWarningLogged;
    private bool _srpOverlayPathLogged;
    private bool _hasLoggedFirstRenderSummary;

    public Texture2D OverlayTexture => _overlayTexture;

    private enum RenderTrigger
    {
        Manual,
        LateUpdate
    }

    private struct RasterVertex
    {
        public bool valid;
        public Vector2 screen;
        public Vector2 uv;
        public float reciprocalW;
        public float viewDepth;
        public Color litColor;
    }

    private struct RenderStats
    {
        public int totalTriangles;
        public int transformedVertices;
        public int rejectedVertices;
        public int invalidIndexTriangles;
        public int rejectedTriangles;
        public int shadedTriangles;
        public int shadedFragments;
        public int wireframeFragments;
    }

    public void SetMeshData(
        MyVector3[] vertices,
        MyVector3[] normals,
        Vector2[] uvs,
        int[] indices,
        Color materialColor,
        Texture2D materialTexture,
        Vector2 materialTextureScale,
        Vector2 materialTextureOffset)
    {
        _vertices = vertices;
        _normals = normals;
        _uvs = uvs;
        _indices = indices;
        _materialColor = materialColor;
        _materialTexture = materialTexture;
        _materialTextureScale = materialTextureScale;
        _materialTextureOffset = materialTextureOffset;
        _hasMeshData =
            vertices != null &&
            normals != null &&
            indices != null &&
            vertices.Length > 0 &&
            normals.Length == vertices.Length &&
            indices.Length >= 3;

        _missingMeshWarningLogged = false;
    }

    public void SetCameraData(MyCameraData cameraData)
    {
        _cameraData = cameraData;
        _hasCameraData = true;
        _missingCameraWarningLogged = false;
    }

    public void SetWorldMatrix(MyMatrix4x4 worldMatrix)
    {
        _worldMatrix = worldMatrix;
    }

    public void SetLightingData(CpuLightingData lightingData)
    {
        _lightingData = lightingData;
        _hasLightingData = true;
        _missingLightingWarningLogged = false;
    }

    public void RenderNow()
    {
        RenderNow(RenderTrigger.Manual);
    }

    private void Awake()
    {
        _unityCamera = GetComponent<Camera>();
        EnsureResources();
    }

    private void LateUpdate()
    {
        if (!renderEveryFrame)
            return;

        RenderNow(RenderTrigger.LateUpdate);
    }

    private void OnDestroy()
    {
        if (_overlayTexture != null)
        {
            Destroy(_overlayTexture);
            _overlayTexture = null;
        }

        if (_compositeMaterial != null)
        {
            Destroy(_compositeMaterial);
            _compositeMaterial = null;
        }
    }

    private void RenderNow(RenderTrigger trigger)
    {
        EnsureResources();
        ClearBuffers();

        RenderStats stats = default;
        if (HasRequiredData())
            stats = RenderScene();

        UploadBufferToTexture();
        LogRenderSummary(trigger, stats);
    }

    private bool HasRequiredData()
    {
        if (!_hasMeshData)
        {
            if (!_missingMeshWarningLogged && logMissingData)
            {
                LogWarning("[Bind] Mesh data is missing or incomplete. Expected positions, normals, indices, and material color.");
                _missingMeshWarningLogged = true;
            }

            return false;
        }

        if (!_hasCameraData)
        {
            if (!_missingCameraWarningLogged && logMissingData)
            {
                LogWarning("[Bind] Camera data has not been provided.");
                _missingCameraWarningLogged = true;
            }

            return false;
        }

        if (!_hasLightingData)
        {
            if (!_missingLightingWarningLogged && logMissingData)
            {
                LogWarning("[Bind] Lighting data has not been provided.");
                _missingLightingWarningLogged = true;
            }

            return false;
        }

        return true;
    }

    private RenderStats RenderScene()
    {
        RenderStats stats = new RenderStats
        {
            totalTriangles = _indices.Length / 3
        };

        MyMatrix4x4 view = MyMatrix4x4.LookAtLH(
            _cameraData.position,
            _cameraData.target,
            _cameraData.up
        );

        MyMatrix4x4 proj = MyMatrix4x4.PerspectiveFovLH(
            _cameraData.fovYRad,
            _cameraData.aspect,
            _cameraData.nearClip,
            _cameraData.farClip
        );

        RasterVertex[] rasterVertices = BuildRasterVertices(view, proj, ref stats);

        for (int i = 0; i < _indices.Length; i += 3)
        {
            if (!TryGetTriangleVertices(rasterVertices, i, out RasterVertex v0, out RasterVertex v1, out RasterVertex v2, ref stats))
                continue;

            stats.shadedFragments += RasterizeTriangle(v0, v1, v2, out int wireframeFragments);
            stats.wireframeFragments += wireframeFragments;
            stats.shadedTriangles++;
        }

        return stats;
    }

    private RasterVertex[] BuildRasterVertices(MyMatrix4x4 view, MyMatrix4x4 proj, ref RenderStats stats)
    {
        RasterVertex[] rasterVertices = new RasterVertex[_vertices.Length];
        MyVector3 directionToLight = NormalizeOrFallback(_lightingData.directionToLight, new MyVector3(0f, 1f, 0f));

        for (int i = 0; i < _vertices.Length; i++)
        {
            stats.transformedVertices++;

            MyVector3 worldPos = _worldMatrix.TransformPoint(_vertices[i]);
            MyVector3 viewPos = view.TransformPoint(worldPos);
            if (viewPos.z <= NearPlaneEpsilon || viewPos.z > _cameraData.farClip)
            {
                stats.rejectedVertices++;
                continue;
            }

            MyVector4 clipPos = proj * new MyVector4(viewPos.x, viewPos.y, viewPos.z, 1f);
            if (Mathf.Abs(clipPos.w) < ReciprocalEpsilon)
            {
                stats.rejectedVertices++;
                continue;
            }

            float ndcX = clipPos.x / clipPos.w;
            float ndcY = clipPos.y / clipPos.w;

            Color litColor = ShadeVertex(_materialColor, _normals[i], directionToLight);

            rasterVertices[i] = new RasterVertex
            {
                valid = true,
                screen = new Vector2(
                    (ndcX * 0.5f + 0.5f) * (textureWidth - 1),
                    (ndcY * 0.5f + 0.5f) * (textureHeight - 1)
                ),
                uv = HasValidUvData() ? _uvs[i] : Vector2.zero,
                reciprocalW = 1f / clipPos.w,
                viewDepth = viewPos.z,
                litColor = litColor
            };
        }

        return rasterVertices;
    }

    private Color ShadeVertex(Color materialColor, MyVector3 localNormal, MyVector3 directionToLight)
    {
        MyVector3 worldNormal = NormalizeOrFallback(_worldMatrix.TransformVector(localNormal), new MyVector3(0f, 1f, 0f));
        float diffuseFactor = Mathf.Max(0f, MyVector3.Dot(worldNormal, directionToLight));

        Color ambient = materialColor * Mathf.Max(0f, _lightingData.ambientIntensity);
        Color diffuse = materialColor * _lightingData.directionalLightColor * (Mathf.Max(0f, _lightingData.directionalLightIntensity) * diffuseFactor);
        Color lit = ambient + diffuse;
        lit.a = materialColor.a;
        return ClampColor(lit);
    }

    private bool TryGetTriangleVertices(
        RasterVertex[] rasterVertices,
        int indexOffset,
        out RasterVertex v0,
        out RasterVertex v1,
        out RasterVertex v2,
        ref RenderStats stats,
        bool countInvalids = true)
    {
        v0 = default;
        v1 = default;
        v2 = default;

        int i0 = _indices[indexOffset];
        int i1 = _indices[indexOffset + 1];
        int i2 = _indices[indexOffset + 2];

        if (!IsValidVertexIndex(i0) || !IsValidVertexIndex(i1) || !IsValidVertexIndex(i2))
        {
            if (countInvalids)
                stats.invalidIndexTriangles++;

            return false;
        }

        v0 = rasterVertices[i0];
        v1 = rasterVertices[i1];
        v2 = rasterVertices[i2];

        if (!v0.valid || !v1.valid || !v2.valid)
        {
            if (countInvalids)
                stats.rejectedTriangles++;

            return false;
        }

        return true;
    }

    private int RasterizeTriangle(RasterVertex v0, RasterVertex v1, RasterVertex v2, out int wireframeFragments)
    {
        wireframeFragments = 0;
        float area = Edge(v0.screen, v1.screen, v2.screen);
        if (Mathf.Abs(area) < AreaEpsilon)
            return 0;

        float edgeLength0 = Mathf.Max(Vector2.Distance(v1.screen, v2.screen), AreaEpsilon);
        float edgeLength1 = Mathf.Max(Vector2.Distance(v2.screen, v0.screen), AreaEpsilon);
        float edgeLength2 = Mathf.Max(Vector2.Distance(v0.screen, v1.screen), AreaEpsilon);

        int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(v0.screen.x, Mathf.Min(v1.screen.x, v2.screen.x))), 0, textureWidth - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(v0.screen.x, Mathf.Max(v1.screen.x, v2.screen.x))), 0, textureWidth - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(v0.screen.y, Mathf.Min(v1.screen.y, v2.screen.y))), 0, textureHeight - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(v0.screen.y, Mathf.Max(v1.screen.y, v2.screen.y))), 0, textureHeight - 1);

        int shadedFragments = 0;
        bool isPositiveArea = area > 0f;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 pixelCenter = new Vector2(x + 0.5f, y + 0.5f);
                float w0 = Edge(v1.screen, v2.screen, pixelCenter);
                float w1 = Edge(v2.screen, v0.screen, pixelCenter);
                float w2 = Edge(v0.screen, v1.screen, pixelCenter);

                if (isPositiveArea)
                {
                    if (w0 < 0f || w1 < 0f || w2 < 0f)
                        continue;
                }
                else
                {
                    if (w0 > 0f || w1 > 0f || w2 > 0f)
                        continue;
                }

                float bary0 = w0 / area;
                float bary1 = w1 / area;
                float bary2 = w2 / area;

                if (!TryInterpolateFragment(v0, v1, v2, bary0, bary1, bary2, out float depth, out Color fragmentColor))
                    continue;

                int pixelIndex = y * textureWidth + x;
                if (depth >= _depthBuffer[pixelIndex])
                    continue;

                _depthBuffer[pixelIndex] = depth;
                bool isWirePixel = renderWireframe && IsWireframePixel(w0, w1, w2, edgeLength0, edgeLength1, edgeLength2);
                if (isWirePixel)
                {
                    _colorBuffer[pixelIndex] = wireframeColor;
                    wireframeFragments++;
                }
                else if (renderFragments)
                {
                    _colorBuffer[pixelIndex] = fragmentColor;
                }

                shadedFragments++;
            }
        }

        return shadedFragments;
    }

    private bool TryInterpolateFragment(
        RasterVertex v0,
        RasterVertex v1,
        RasterVertex v2,
        float bary0,
        float bary1,
        float bary2,
        out float depth,
        out Color fragmentColor)
    {
        depth = 0f;
        fragmentColor = clearColor;

        float reciprocalW =
            bary0 * v0.reciprocalW +
            bary1 * v1.reciprocalW +
            bary2 * v2.reciprocalW;

        if (Mathf.Abs(reciprocalW) < ReciprocalEpsilon)
            return false;

        float corrected0 = bary0 * v0.reciprocalW / reciprocalW;
        float corrected1 = bary1 * v1.reciprocalW / reciprocalW;
        float corrected2 = bary2 * v2.reciprocalW / reciprocalW;

        depth =
            corrected0 * v0.viewDepth +
            corrected1 * v1.viewDepth +
            corrected2 * v2.viewDepth;

        if (depth <= _cameraData.nearClip || depth > _cameraData.farClip)
            return false;

        fragmentColor =
            v0.litColor * corrected0 +
            v1.litColor * corrected1 +
            v2.litColor * corrected2;

        if (_materialTexture != null && HasValidUvData())
        {
            Vector2 uv =
                v0.uv * corrected0 +
                v1.uv * corrected1 +
                v2.uv * corrected2;
            Color textureColor = SampleMaterialTexture(uv);
            fragmentColor *= textureColor;
            fragmentColor.a = _materialColor.a * textureColor.a;
        }
        else
        {
            fragmentColor.a = _materialColor.a;
        }

        fragmentColor = ClampColor(fragmentColor);
        return true;
    }

    private void EnsureResources()
    {
        if (_overlayTexture == null || _overlayTexture.width != textureWidth || _overlayTexture.height != textureHeight)
        {
            if (_overlayTexture != null)
                Destroy(_overlayTexture);

            _overlayTexture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false);
            _overlayTexture.filterMode = FilterMode.Point;
            _overlayTexture.wrapMode = TextureWrapMode.Clamp;
        }

        int pixelCount = textureWidth * textureHeight;
        if (_colorBuffer == null || _colorBuffer.Length != pixelCount)
            _colorBuffer = new Color[pixelCount];

        if (_depthBuffer == null || _depthBuffer.Length != pixelCount)
            _depthBuffer = new float[pixelCount];

        if (_compositeMaterial == null)
        {
            Shader shader = Shader.Find("Hidden/CpuWireframeOverlay");
            if (shader != null)
            {
                _compositeMaterial = new Material(shader);
                _missingShaderWarningLogged = false;
            }
            else if (!_missingShaderWarningLogged)
            {
                LogWarning("[Resources] Shader 'Hidden/CpuWireframeOverlay' was not found.");
                _missingShaderWarningLogged = true;
            }
        }
    }

    private void ClearBuffers()
    {
        for (int i = 0; i < _colorBuffer.Length; i++)
        {
            _colorBuffer[i] = clearColor;
            _depthBuffer[i] = float.PositiveInfinity;
        }
    }

    private void UploadBufferToTexture()
    {
        if (_overlayTexture == null)
            return;

        _overlayTexture.SetPixels(_colorBuffer);
        _overlayTexture.Apply(false, false);
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (_compositeMaterial == null || _overlayTexture == null)
        {
            if (!_missingCompositeWarningLogged)
            {
                LogWarning("[Composite] Missing material or overlay texture, falling back to source image.");
                _missingCompositeWarningLogged = true;
            }

            Graphics.Blit(src, dst);
            return;
        }

        _missingCompositeWarningLogged = false;
        _compositeMaterial.SetTexture("_OverlayTex", _overlayTexture);
        Graphics.Blit(src, dst, _compositeMaterial);
    }

    private void OnGUI()
    {
        if (!ShouldDrawOverlayWithOnGui())
            return;

        Event currentEvent = Event.current;
        if (currentEvent == null || currentEvent.type != EventType.Repaint)
            return;

        Rect targetRect = _unityCamera != null
            ? _unityCamera.pixelRect
            : new Rect(0f, 0f, Screen.width, Screen.height);

        GUI.DrawTexture(targetRect, _overlayTexture, ScaleMode.StretchToFill, true);
    }

    private bool ShouldDrawOverlayWithOnGui()
    {
        if (_overlayTexture == null)
            return false;

        if (!enabled || !gameObject.activeInHierarchy)
            return false;

        if (_unityCamera == null || !_unityCamera.enabled)
            return false;

        if (GraphicsSettings.currentRenderPipeline == null)
            return false;

        if (!_srpOverlayPathLogged)
        {
            LogInfo($"[Composite] Using OnGUI overlay because SRP is active ({GraphicsSettings.currentRenderPipeline.GetType().Name}).");
            _srpOverlayPathLogged = true;
        }

        return true;
    }

    private bool IsValidVertexIndex(int index)
    {
        return index >= 0 && index < _vertices.Length;
    }

    private bool IsInsideScreen(int x, int y)
    {
        return x >= 0 && x < textureWidth && y >= 0 && y < textureHeight;
    }

    private bool HasValidUvData()
    {
        return _uvs != null && _uvs.Length == _vertices.Length;
    }

    private bool IsWireframePixel(
        float w0,
        float w1,
        float w2,
        float edgeLength0,
        float edgeLength1,
        float edgeLength2)
    {
        float distance0 = Mathf.Abs(w0) / edgeLength0;
        float distance1 = Mathf.Abs(w1) / edgeLength1;
        float distance2 = Mathf.Abs(w2) / edgeLength2;
        float minDistance = Mathf.Min(distance0, Mathf.Min(distance1, distance2));
        return minDistance <= wireframeThickness;
    }

    private float Edge(Vector2 a, Vector2 b, Vector2 p)
    {
        return (p.x - a.x) * (b.y - a.y) - (p.y - a.y) * (b.x - a.x);
    }

    private Color SampleMaterialTexture(Vector2 uv)
    {
        Vector2 transformedUv = new Vector2(
            uv.x * _materialTextureScale.x + _materialTextureOffset.x,
            uv.y * _materialTextureScale.y + _materialTextureOffset.y
        );

        if (!usePointTextureSampling)
            return _materialTexture.GetPixelBilinear(transformedUv.x, transformedUv.y);

        int x = ResolveTextureCoordinate(transformedUv.x, _materialTexture.width, _materialTexture.wrapModeU);
        int y = ResolveTextureCoordinate(transformedUv.y, _materialTexture.height, _materialTexture.wrapModeV);
        return _materialTexture.GetPixel(x, y);
    }

    private int ResolveTextureCoordinate(float uv, int size, TextureWrapMode wrapMode)
    {
        if (size <= 1)
            return 0;

        float wrappedUv = wrapMode == TextureWrapMode.Clamp
            ? Mathf.Clamp01(uv)
            : Mathf.Repeat(uv, 1f);
        int coordinate = Mathf.FloorToInt(wrappedUv * size);
        return Mathf.Clamp(coordinate, 0, size - 1);
    }

    private MyVector3 NormalizeOrFallback(MyVector3 value, MyVector3 fallback)
    {
        return value.Magnitude() < ReciprocalEpsilon ? fallback : value.Normalized();
    }

    private Color ClampColor(Color color)
    {
        color.r = Mathf.Clamp01(color.r);
        color.g = Mathf.Clamp01(color.g);
        color.b = Mathf.Clamp01(color.b);
        color.a = Mathf.Clamp01(color.a);
        return color;
    }

    private void LogRenderSummary(RenderTrigger trigger, RenderStats stats)
    {
        bool shouldLog = trigger == RenderTrigger.Manual || logRenderEveryFrame || !_hasLoggedFirstRenderSummary;
        if (shouldLog)
        {
            LogInfo(
                $"[Render] trigger={trigger}, frame={Time.frameCount}, tris={stats.totalTriangles}, transformedVerts={stats.transformedVertices}, " +
                $"rejectedVerts={stats.rejectedVertices}, invalidIndexTris={stats.invalidIndexTriangles}, rejectedTris={stats.rejectedTriangles}, " +
                $"shadedTris={stats.shadedTriangles}, shadedFragments={stats.shadedFragments}, wirePixels={stats.wireframeFragments}, " +
                $"wireframe={renderWireframe}, fragments={renderFragments}");
        }

        _hasLoggedFirstRenderSummary = true;
    }

    private void LogInfo(string message)
    {
        if (enableLogs)
            Debug.Log($"[CpuRenderer] {message}", this);
    }

    private void LogWarning(string message)
    {
        Debug.LogWarning($"[CpuRenderer] {message}", this);
    }
}
