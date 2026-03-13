using UnityEngine;

public class CpuRendererBootstrap : MonoBehaviour
{
    public CpuRenderer rendererTarget;
    public MeshFilter meshFilterSource;
    public MeshRenderer meshRendererSource;
    public Camera cameraSource;
    public Transform objectTransform;

    [Header("Lighting")]
    [Min(0f)] public float ambientIntensity = 0.15f;
    public Color directionalLightColor = Color.white;
    [Min(0f)] public float directionalLightIntensity = 1f;
    public Transform directionalLightTransform;

    [Header("Logging")]
    [SerializeField] private bool enableLogs = true;
    [SerializeField] private bool logSyncEveryFrame;

    private const float PositionEpsilon = 0.0001f;
    private const float ScaleEpsilon = 0.0001f;
    private const float AngleEpsilon = 0.05f;
    private const float FloatEpsilon = 0.0001f;
    private const float ColorEpsilon = 0.0001f;

    private Mesh _lastBoundMesh;
    private Material _lastBoundMaterial;
    private Color _lastMaterialColor;
    private Texture _lastMaterialSourceTexture;
    private Texture2D _lastMaterialTexture;
    private Vector2 _lastMaterialTextureScale = Vector2.one;
    private Vector2 _lastMaterialTextureOffset = Vector2.zero;
    private Vector3 _lastObjectPosition;
    private Quaternion _lastObjectRotation;
    private Vector3 _lastObjectScale;
    private Vector3 _lastCameraPosition;
    private Vector3 _lastCameraForward;
    private Vector3 _lastCameraUp;
    private float _lastCameraFov;
    private float _lastCameraAspect;
    private float _lastNearClip;
    private float _lastFarClip;
    private Vector3 _lastLightForward;
    private Color _lastLightColor;
    private float _lastAmbientIntensity;
    private float _lastDirectionalLightIntensity;
    private bool _missingReferenceWarningLogged;
    private bool _hasLoggedInitialSync;
    private Texture2D _generatedMaterialTextureCopy;

    private void Start()
    {
        SyncAll(forceRender: true);
    }

    private void LateUpdate()
    {
        SyncAll(forceRender: false);
    }

    private void OnDestroy()
    {
        DestroyGeneratedMaterialTextureCopy();
    }

    private void SyncAll(bool forceRender)
    {
        if (!TryValidateReferences(out Mesh mesh, out Material material))
            return;

        SyncMeshDataIfNeeded(mesh, material);
        rendererTarget.SetCameraData(MyCameraDataFactory.FromUnityCamera(cameraSource));
        rendererTarget.SetWorldMatrix(MyMatrix4x4.FromUnityMatrix(objectTransform.localToWorldMatrix));
        rendererTarget.SetLightingData(BuildLightingData());

        bool cameraChanged = HasCameraStateChanged();
        bool objectChanged = HasObjectStateChanged();
        bool lightingChanged = HasLightingStateChanged();

        if (logSyncEveryFrame || !_hasLoggedInitialSync || cameraChanged || objectChanged || lightingChanged)
        {
            LogInfo(
                $"[Sync] frame={Time.frameCount}, changes={BuildChangeLabel(cameraChanged, objectChanged, lightingChanged)}, " +
                $"{FormatCameraState()} | {FormatObjectState()} | {FormatLightingState()}");
            _hasLoggedInitialSync = true;
        }

        CacheState(material);

        if (forceRender)
            rendererTarget.RenderNow();
    }

    private void SyncMeshDataIfNeeded(Mesh mesh, Material material)
    {
        Color materialColor = ResolveMaterialColor(material);
        string texturePropertyName = ResolveMaterialTexturePropertyName(material);
        Texture materialSourceTexture = ResolveMaterialSourceTexture(material, texturePropertyName);
        Vector2 materialTextureScale = ResolveMaterialTextureScale(material, texturePropertyName);
        Vector2 materialTextureOffset = ResolveMaterialTextureOffset(material, texturePropertyName);
        bool meshChanged = mesh != _lastBoundMesh;
        bool materialChanged = material != _lastBoundMaterial;
        bool colorChanged = HasColorChanged(_lastMaterialColor, materialColor);
        bool textureChanged = materialSourceTexture != _lastMaterialSourceTexture;
        bool textureScaleChanged = HasVector2Changed(_lastMaterialTextureScale, materialTextureScale);
        bool textureOffsetChanged = HasVector2Changed(_lastMaterialTextureOffset, materialTextureOffset);

        if (!meshChanged && !materialChanged && !colorChanged && !textureChanged && !textureScaleChanged && !textureOffsetChanged)
            return;

        Texture2D materialTexture = textureChanged
            ? ResolveMaterialTexture(materialSourceTexture, material)
            : _lastMaterialTexture;

        Vector3[] unityVertices = mesh.vertices;
        Vector3[] unityNormals = mesh.normals;
        Vector2[] unityUvs = mesh.uv;
        int[] indices = mesh.triangles;

        MyVector3[] positions = new MyVector3[unityVertices.Length];
        for (int i = 0; i < unityVertices.Length; i++)
        {
            Vector3 vertex = unityVertices[i];
            positions[i] = new MyVector3(vertex.x, vertex.y, vertex.z);
        }

        MyVector3[] normals = new MyVector3[unityVertices.Length];
        bool hasValidNormals = unityNormals != null && unityNormals.Length == unityVertices.Length;
        for (int i = 0; i < normals.Length; i++)
        {
            Vector3 normal = hasValidNormals ? unityNormals[i] : Vector3.up;
            normals[i] = new MyVector3(normal.x, normal.y, normal.z);
        }

        Vector2[] uvs = null;
        bool hasValidUvs = unityUvs != null && unityUvs.Length == unityVertices.Length;
        if (hasValidUvs)
        {
            uvs = new Vector2[unityUvs.Length];
            for (int i = 0; i < unityUvs.Length; i++)
            {
                uvs[i] = unityUvs[i];
            }
        }

        rendererTarget.SetMeshData(
            positions,
            normals,
            uvs,
            indices,
            materialColor,
            materialTexture,
            materialTextureScale,
            materialTextureOffset);
        _lastBoundMesh = mesh;
        _lastBoundMaterial = material;
        _lastMaterialColor = materialColor;
        _lastMaterialSourceTexture = materialSourceTexture;
        _lastMaterialTexture = materialTexture;
        _lastMaterialTextureScale = materialTextureScale;
        _lastMaterialTextureOffset = materialTextureOffset;

        LogInfo(
            $"[Mesh] mesh='{mesh.name}', vertices={unityVertices.Length}, normals={normals.Length}, uvs={(hasValidUvs ? uvs.Length : 0)}, triangles={indices.Length / 3}, materialColor={materialColor}, texture={(materialSourceTexture != null ? materialSourceTexture.name : "none")}");

        if (!hasValidNormals)
            LogWarning($"[Mesh] Mesh '{mesh.name}' does not expose normals. Falling back to Vector3.up.");

        if (materialTexture != null && !hasValidUvs)
            LogWarning($"[Mesh] Mesh '{mesh.name}' does not expose UVs. Texture mapping is disabled for this mesh.");
    }

    private CpuLightingData BuildLightingData()
    {
        Vector3 forward = directionalLightTransform != null ? directionalLightTransform.forward : Vector3.down;
        Vector3 directionToLight = -forward.normalized;
        return new CpuLightingData(
            ambientIntensity,
            directionalLightColor,
            directionalLightIntensity,
            new MyVector3(directionToLight.x, directionToLight.y, directionToLight.z)
        );
    }

    private bool TryValidateReferences(out Mesh mesh, out Material material)
    {
        mesh = null;
        material = null;

        bool hasMissingReference =
            rendererTarget == null ||
            meshFilterSource == null ||
            meshRendererSource == null ||
            cameraSource == null ||
            objectTransform == null;

        if (hasMissingReference)
        {
            if (!_missingReferenceWarningLogged)
            {
                LogWarning(
                    "[Bind] Missing references. " +
                    $"rendererTarget={(rendererTarget != null ? rendererTarget.name : "null")}, " +
                    $"meshFilterSource={(meshFilterSource != null ? meshFilterSource.name : "null")}, " +
                    $"meshRendererSource={(meshRendererSource != null ? meshRendererSource.name : "null")}, " +
                    $"cameraSource={(cameraSource != null ? cameraSource.name : "null")}, " +
                    $"objectTransform={(objectTransform != null ? objectTransform.name : "null")}");
                _missingReferenceWarningLogged = true;
            }

            return false;
        }

        mesh = meshFilterSource.sharedMesh;
        material = meshRendererSource.sharedMaterial;

        if (mesh == null)
        {
            if (!_missingReferenceWarningLogged)
            {
                LogWarning($"[Bind] MeshFilter '{meshFilterSource.name}' has no sharedMesh.");
                _missingReferenceWarningLogged = true;
            }

            return false;
        }

        if (material == null)
        {
            if (!_missingReferenceWarningLogged)
            {
                LogWarning($"[Bind] MeshRenderer '{meshRendererSource.name}' has no sharedMaterial.");
                _missingReferenceWarningLogged = true;
            }

            return false;
        }

        _missingReferenceWarningLogged = false;
        return true;
    }

    private Color ResolveMaterialColor(Material material)
    {
        if (material == null)
            return Color.white;

        if (material.HasProperty("_BaseColor"))
            return material.GetColor("_BaseColor");

        if (material.HasProperty("_Color"))
            return material.GetColor("_Color");

        return Color.white;
    }

    private string ResolveMaterialTexturePropertyName(Material material)
    {
        if (material == null)
            return string.Empty;

        if (material.HasProperty("_BaseMap"))
            return "_BaseMap";

        if (material.HasProperty("_MainTex"))
            return "_MainTex";

        return string.Empty;
    }

    private Texture ResolveMaterialSourceTexture(Material material, string texturePropertyName)
    {
        if (material == null)
            return null;

        if (!string.IsNullOrEmpty(texturePropertyName))
            return material.GetTexture(texturePropertyName);

        return material.mainTexture;
    }

    private Texture2D ResolveMaterialTexture(Texture sourceTexture, Material material, bool logWarnings = true)
    {
        if (sourceTexture == null)
        {
            DestroyGeneratedMaterialTextureCopy();
            return null;
        }

        Texture2D readableTexture = sourceTexture as Texture2D;
        if (readableTexture != null && readableTexture.isReadable)
        {
            DestroyGeneratedMaterialTextureCopy();
            return readableTexture;
        }

        Texture2D generatedCopy = CreateReadableTextureCopy(sourceTexture);
        if (generatedCopy == null)
        {
            if (logWarnings)
                LogWarning($"[Mesh] Material '{material.name}' uses texture '{sourceTexture.name}', but CPU failed to create a readable copy.");
            return null;
        }

        if (logWarnings)
            LogInfo($"[Mesh] Created CPU-readable copy for texture '{sourceTexture.name}'.");

        return generatedCopy;
    }

    private Vector2 ResolveMaterialTextureScale(Material material, string texturePropertyName)
    {
        if (material == null)
            return Vector2.one;

        if (!string.IsNullOrEmpty(texturePropertyName))
            return material.GetTextureScale(texturePropertyName);

        return material.mainTextureScale;
    }

    private Vector2 ResolveMaterialTextureOffset(Material material, string texturePropertyName)
    {
        if (material == null)
            return Vector2.zero;

        if (!string.IsNullOrEmpty(texturePropertyName))
            return material.GetTextureOffset(texturePropertyName);

        return material.mainTextureOffset;
    }

    private bool HasCameraStateChanged()
    {
        if (Vector3.Distance(_lastCameraPosition, cameraSource.transform.position) > PositionEpsilon)
            return true;

        if (Vector3.Angle(_lastCameraForward, cameraSource.transform.forward) > AngleEpsilon)
            return true;

        if (Vector3.Angle(_lastCameraUp, cameraSource.transform.up) > AngleEpsilon)
            return true;

        if (Mathf.Abs(_lastCameraFov - cameraSource.fieldOfView) > FloatEpsilon)
            return true;

        if (Mathf.Abs(_lastCameraAspect - cameraSource.aspect) > FloatEpsilon)
            return true;

        if (Mathf.Abs(_lastNearClip - cameraSource.nearClipPlane) > FloatEpsilon)
            return true;

        return Mathf.Abs(_lastFarClip - cameraSource.farClipPlane) > FloatEpsilon;
    }

    private bool HasObjectStateChanged()
    {
        if (Vector3.Distance(_lastObjectPosition, objectTransform.position) > PositionEpsilon)
            return true;

        if (Quaternion.Angle(_lastObjectRotation, objectTransform.rotation) > AngleEpsilon)
            return true;

        return Vector3.Distance(_lastObjectScale, objectTransform.lossyScale) > ScaleEpsilon;
    }

    private bool HasLightingStateChanged()
    {
        Vector3 currentForward = directionalLightTransform != null ? directionalLightTransform.forward : Vector3.down;
        if (Vector3.Angle(_lastLightForward, currentForward) > AngleEpsilon)
            return true;

        if (HasColorChanged(_lastLightColor, directionalLightColor))
            return true;

        if (Mathf.Abs(_lastAmbientIntensity - ambientIntensity) > FloatEpsilon)
            return true;

        return Mathf.Abs(_lastDirectionalLightIntensity - directionalLightIntensity) > FloatEpsilon;
    }

    private bool HasColorChanged(Color a, Color b)
    {
        return
            Mathf.Abs(a.r - b.r) > ColorEpsilon ||
            Mathf.Abs(a.g - b.g) > ColorEpsilon ||
            Mathf.Abs(a.b - b.b) > ColorEpsilon ||
            Mathf.Abs(a.a - b.a) > ColorEpsilon;
    }

    private bool HasVector2Changed(Vector2 a, Vector2 b)
    {
        return
            Mathf.Abs(a.x - b.x) > FloatEpsilon ||
            Mathf.Abs(a.y - b.y) > FloatEpsilon;
    }

    private void CacheState(Material material)
    {
        _lastObjectPosition = objectTransform.position;
        _lastObjectRotation = objectTransform.rotation;
        _lastObjectScale = objectTransform.lossyScale;
        _lastCameraPosition = cameraSource.transform.position;
        _lastCameraForward = cameraSource.transform.forward;
        _lastCameraUp = cameraSource.transform.up;
        _lastCameraFov = cameraSource.fieldOfView;
        _lastCameraAspect = cameraSource.aspect;
        _lastNearClip = cameraSource.nearClipPlane;
        _lastFarClip = cameraSource.farClipPlane;
        _lastLightForward = directionalLightTransform != null ? directionalLightTransform.forward : Vector3.down;
        _lastLightColor = directionalLightColor;
        _lastAmbientIntensity = ambientIntensity;
        _lastDirectionalLightIntensity = directionalLightIntensity;
        _lastBoundMaterial = material;
        _lastMaterialColor = ResolveMaterialColor(material);
    }

    private Texture2D CreateReadableTextureCopy(Texture sourceTexture)
    {
        if (sourceTexture == null)
            return null;

        DestroyGeneratedMaterialTextureCopy();

        RenderTexture tempTexture = RenderTexture.GetTemporary(
            sourceTexture.width,
            sourceTexture.height,
            0,
            RenderTextureFormat.ARGB32);
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            Graphics.Blit(sourceTexture, tempTexture);
            RenderTexture.active = tempTexture;

            Texture2D readableCopy = new Texture2D(sourceTexture.width, sourceTexture.height, TextureFormat.RGBA32, false);
            readableCopy.ReadPixels(new Rect(0f, 0f, sourceTexture.width, sourceTexture.height), 0, 0);
            readableCopy.Apply(false, false);
            readableCopy.name = $"{sourceTexture.name}_CpuCopy";
            _generatedMaterialTextureCopy = readableCopy;
            return _generatedMaterialTextureCopy;
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(tempTexture);
        }
    }

    private void DestroyGeneratedMaterialTextureCopy()
    {
        if (_generatedMaterialTextureCopy == null)
            return;

        Destroy(_generatedMaterialTextureCopy);
        _generatedMaterialTextureCopy = null;
    }

    private string BuildChangeLabel(bool cameraChanged, bool objectChanged, bool lightingChanged)
    {
        if (!cameraChanged && !objectChanged && !lightingChanged)
            return "none";

        string label = string.Empty;
        if (cameraChanged)
            label = "camera";

        if (objectChanged)
            label = label.Length == 0 ? "object" : $"{label}+object";

        if (lightingChanged)
            label = label.Length == 0 ? "lighting" : $"{label}+lighting";

        return label;
    }

    private string FormatCameraState()
    {
        Vector3 position = cameraSource.transform.position;
        Vector3 target = cameraSource.transform.position + cameraSource.transform.forward;
        Vector3 up = cameraSource.transform.up;

        return
            $"cameraPos=({position.x:F3}, {position.y:F3}, {position.z:F3}), " +
            $"cameraTarget=({target.x:F3}, {target.y:F3}, {target.z:F3}), " +
            $"up=({up.x:F3}, {up.y:F3}, {up.z:F3}), " +
            $"fov={cameraSource.fieldOfView:F1}, aspect={cameraSource.aspect:F3}, " +
            $"near={cameraSource.nearClipPlane:F3}, far={cameraSource.farClipPlane:F3}";
    }

    private string FormatObjectState()
    {
        Vector3 position = objectTransform.position;
        Vector3 euler = objectTransform.eulerAngles;
        Vector3 scale = objectTransform.lossyScale;

        return
            $"objectPos=({position.x:F3}, {position.y:F3}, {position.z:F3}), " +
            $"objectRot=({euler.x:F1}, {euler.y:F1}, {euler.z:F1}), " +
            $"objectScale=({scale.x:F3}, {scale.y:F3}, {scale.z:F3})";
    }

    private string FormatLightingState()
    {
        Vector3 direction = directionalLightTransform != null ? directionalLightTransform.forward : Vector3.down;

        return
            $"ambient={ambientIntensity:F3}, " +
            $"dirLightColor=({directionalLightColor.r:F3}, {directionalLightColor.g:F3}, {directionalLightColor.b:F3}, {directionalLightColor.a:F3}), " +
            $"dirLightIntensity={directionalLightIntensity:F3}, " +
            $"dirForward=({direction.x:F3}, {direction.y:F3}, {direction.z:F3})";
    }

    private void LogInfo(string message)
    {
        if (enableLogs)
            Debug.Log($"[CpuRendererBootstrap] {message}", this);
    }

    private void LogWarning(string message)
    {
        Debug.LogWarning($"[CpuRendererBootstrap] {message}", this);
    }
}
