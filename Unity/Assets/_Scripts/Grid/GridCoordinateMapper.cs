using UnityEngine;

public class GridCoordinateMapper : MonoBehaviour
{
    [Header("競技場尺寸設定")]
    public float arenaSize = 16f;
    public Vector3 arenaCenter = Vector3.zero;

    public float MinX => arenaCenter.x - arenaSize * 0.5f;
    public float MaxX => arenaCenter.x + arenaSize * 0.5f;
    public float MinZ => arenaCenter.z - arenaSize * 0.5f;
    public float MaxZ => arenaCenter.z + arenaSize * 0.5f;

    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        float u = Mathf.InverseLerp(MinX, MaxX, worldPos.x);
        float v = Mathf.InverseLerp(MinZ, MaxZ, worldPos.z);

        int gx = Mathf.Clamp(Mathf.FloorToInt(u * 8f), 0, 7);
        int gy = Mathf.Clamp(7 - Mathf.FloorToInt(v * 8f), 0, 7); // 反轉 Z 軸使 LED 上方對應 VR 前方

        return new Vector2Int(gx, gy);
    }

    public Vector3 GridToWorldCenter(int gx, int gy, float yHeight = 0f)
    {
        gx = Mathf.Clamp(gx, 0, 7);
        gy = Mathf.Clamp(gy, 0, 7);

        float cellSize = arenaSize / 8f;
        float x = MinX + (gx + 0.5f) * cellSize;
        float z = MaxZ - (gy + 0.5f) * cellSize;

        return new Vector3(x, yHeight, z);
    }

    public Vector3 ZoneIndexToWorldCenter(int zoneIndex, float yHeight = 0f)
    {
        zoneIndex = Mathf.Clamp(zoneIndex, 0, 15);
        int zoneRow = zoneIndex / 4;
        int zoneCol = zoneIndex % 4;

        float zoneSize = arenaSize / 4f;
        float x = MinX + (zoneCol + 0.5f) * zoneSize;
        float z = MaxZ - (zoneRow + 0.5f) * zoneSize;

        return new Vector3(x, yHeight, z);
    }
}