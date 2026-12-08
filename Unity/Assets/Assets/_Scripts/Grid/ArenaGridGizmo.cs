using UnityEngine;

public class ArenaGridGizmo : MonoBehaviour
{
    public float arenaSize = 16f;
    public int gridCount = 8;

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        float half = arenaSize * 0.5f;
        float step = arenaSize / gridCount;

        for (int i = 0; i <= gridCount; i++)
        {
            float offset = -half + i * step;
            Gizmos.DrawLine(new Vector3(offset, 0.05f, -half), new Vector3(offset, 0.05f, half));
            Gizmos.DrawLine(new Vector3(-half, 0.05f, offset), new Vector3(half, 0.05f, offset));
        }
    }
}