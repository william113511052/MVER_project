using UnityEngine;

public class WarningIndicatorVisual : MonoBehaviour
{
    [Header("子物件參考")]
    public Transform directionBar;
    public GameObject boulderProjection;

    [Header("長條尺寸與邊界設定 (L = 16 -> +-8)")]
    public float barWidth = 2.55f;
    public float barHeight = 0.04f;
    public float barYOffset = 0.05f;
    public float arenaHalfSize = 8f;
    public float wallMargin = 0f;
    public float minLength = 0.5f;

    public void UpdateIndicator(
        Vector3 worldOrigin,
        Vector3 worldDirection,
        bool showDirectionBar,
        bool showProjection = true,
        bool clampToMinLength = true)
    {
        Vector3 flatDir = new Vector3(worldDirection.x, 0f, worldDirection.z);
        if (flatDir.sqrMagnitude < 0.0001f)
        {
            flatDir = Vector3.back;
        }
        flatDir.Normalize();

        transform.position = new Vector3(worldOrigin.x, worldOrigin.y, worldOrigin.z);
        transform.rotation = Quaternion.LookRotation(flatDir, Vector3.up);

        if (boulderProjection != null)
        {
            boulderProjection.SetActive(showDirectionBar && showProjection);
        }

        if (directionBar == null) return;

        if (!showDirectionBar)
        {
            directionBar.gameObject.SetActive(false);
            return;
        }

        float distToEdge = CalculateDistanceToArenaEdge(worldOrigin.x, worldOrigin.z, flatDir);
        float length = distToEdge - wallMargin;

        if (clampToMinLength)
        {
            length = Mathf.Max(minLength, length);
        }
        else if (length <= 0.02f)
        {
            directionBar.gameObject.SetActive(false);
            return;
        }

        directionBar.gameObject.SetActive(true);
        directionBar.localScale = new Vector3(barWidth, barHeight, length);
        directionBar.localPosition = new Vector3(0f, barYOffset, length * 0.5f);
    }

    private float CalculateDistanceToArenaEdge(float startX, float startZ, Vector3 dir)
    {
        float maxBound = arenaHalfSize;
        if (Mathf.Abs(startX) >= maxBound || Mathf.Abs(startZ) >= maxBound)
        {
            return 0f;
        }

        float tX = float.PositiveInfinity;
        float tZ = float.PositiveInfinity;

        if (Mathf.Abs(dir.x) > 0.0001f)
        {
            float targetX = dir.x > 0f ? maxBound : -maxBound;
            tX = (targetX - startX) / dir.x;
        }

        if (Mathf.Abs(dir.z) > 0.0001f)
        {
            float targetZ = dir.z > 0f ? maxBound : -maxBound;
            tZ = (targetZ - startZ) / dir.z;
        }

        float dist = Mathf.Min(tX, tZ);
        return dist > 0f ? dist : 0f;
    }
}