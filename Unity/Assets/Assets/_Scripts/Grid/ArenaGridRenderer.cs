using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ArenaGridRenderer : MonoBehaviour
{
    [Header("場地與格線尺寸 (L = 16, 8x8)")]
    public float arenaSize = 16f;
    public int gridCount = 8;
    public float yOffset = 0.012f;        // 浮在地板上方，並低於預警條 (0.05)

    [Header("線條外觀")]
    public float lineWidth = 0.05f;       // 一般 8x8 格線寬度（公尺）
    public bool highlight4x4Zones = true; // 是否將 4x4 投放區塊與外框加粗
    public float majorLineWidth = 0.11f;  // 4x4 區塊線與外框懸崖線寬度
    public Color lineColor = new Color(1f, 0.85f, 0.25f, 1f); // 金黃色（接近企劃概念圖）

    [Header("自訂材質（留空會自動使用 URP Unlit）")]
    public Material customLineMaterial;

    private Mesh _mesh;
    private Material _runtimeMat;
    private bool _needsRebuild;

    private void OnEnable()
    {
        RebuildGrid();
    }

    private void OnValidate()
    {
        arenaSize = Mathf.Max(1f, arenaSize);
        gridCount = Mathf.Clamp(gridCount, 1, 32);
        lineWidth = Mathf.Clamp(lineWidth, 0.005f, 0.5f);
        majorLineWidth = Mathf.Clamp(majorLineWidth, lineWidth, 0.8f);
        _needsRebuild = true;
    }

    private void Update()
    {
        if (_needsRebuild)
        {
            _needsRebuild = false;
            RebuildGrid();
        }
    }

    [ContextMenu("重新產生 8x8 格線")]
    public void RebuildGrid()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        MeshRenderer mr = GetComponent<MeshRenderer>();

        if (_mesh == null)
        {
            _mesh = new Mesh { name = "ArenaGrid8x8Mesh" };
            _mesh.hideFlags = HideFlags.DontSave;
        }
        _mesh.Clear();

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        List<Vector3> normals = new List<Vector3>();

        float half = arenaSize * 0.5f;
        float step = arenaSize / gridCount;

        for (int i = 0; i <= gridCount; i++)
        {
            float coord = -half + i * step;
            bool isMajor = highlight4x4Zones && (i == 0 || i == gridCount || i % 2 == 0);
            float hw = (isMajor ? majorLineWidth : lineWidth) * 0.5f;

            // 橫線（沿 X 軸）
            float zMin = Mathf.Max(-half, coord - hw);
            float zMax = Mathf.Min(half, coord + hw);
            AddQuad(vertices, triangles, normals, -half, half, zMin, zMax, yOffset);

            // 直線（沿 Z 軸）
            float xMin = Mathf.Max(-half, coord - hw);
            float xMax = Mathf.Min(half, coord + hw);
            AddQuad(vertices, triangles, normals, xMin, xMax, -half, half, yOffset);
        }

        _mesh.SetVertices(vertices);
        _mesh.SetTriangles(triangles, 0);
        _mesh.SetNormals(normals);
        _mesh.RecalculateBounds();
        mf.sharedMesh = _mesh;

        // 套用材質（預設自動使用 URP Unlit，無需手動建立材質）
        if (customLineMaterial != null)
        {
            mr.sharedMaterial = customLineMaterial;
        }
        else
        {
            if (_runtimeMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                _runtimeMat = new Material(shader) { hideFlags = HideFlags.DontSave };
            }

            _runtimeMat.color = lineColor;
            if (_runtimeMat.HasProperty("_BaseColor"))
            {
                _runtimeMat.SetColor("_BaseColor", lineColor);
            }
            mr.sharedMaterial = _runtimeMat;
        }

        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private void AddQuad(
        List<Vector3> verts,
        List<int> tris,
        List<Vector3> norms,
        float xMin,
        float xMax,
        float zMin,
        float zMax,
        float y)
    {
        int start = verts.Count;
        verts.Add(new Vector3(xMin, y, zMin));
        verts.Add(new Vector3(xMin, y, zMax));
        verts.Add(new Vector3(xMax, y, zMax));
        verts.Add(new Vector3(xMax, y, zMin));

        norms.Add(Vector3.up);
        norms.Add(Vector3.up);
        norms.Add(Vector3.up);
        norms.Add(Vector3.up);

        tris.Add(start);
        tris.Add(start + 1);
        tris.Add(start + 2);

        tris.Add(start);
        tris.Add(start + 2);
        tris.Add(start + 3);
    }

    private void OnDestroy()
    {
        if (_mesh != null)
        {
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }

        if (_runtimeMat != null)
        {
            if (Application.isPlaying) Destroy(_runtimeMat);
            else DestroyImmediate(_runtimeMat);
        }
    }
}