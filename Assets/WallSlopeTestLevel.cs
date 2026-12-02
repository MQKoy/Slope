using UnityEngine;


public class WallSlopeTestLevel : MonoBehaviour
{
    private Transform player;

    private void Awake()
    {
        Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 6f), Quaternion.identity);
        Box("Wall", new Vector3(6.5f, 6f, 0f), new Vector3(1f, 12f, 6f), Quaternion.identity);

        Ramp("Hill Up", -6f, 30f, 10f, -1);
        Ramp("Hill Down", -6f - 2f * 10f * Mathf.Cos(30f * Mathf.Deg2Rad), 30f, 10f, +1);

        Ramp("Steep 60", -28f, 60f, 10f, -1);

        var p = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        p.name = "Player";
        p.transform.position = new Vector3(0f, 1.05f, 0f);
        p.AddComponent<WallSlopeController>();
        player = p.transform;
    }

    private void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || player == null) return;
        Vector3 target = new Vector3(player.position.x, player.position.y + 2f, -18f);
        cam.transform.position = Vector3.Lerp(cam.transform.position, target, 8f * Time.deltaTime);
        cam.transform.rotation = Quaternion.identity;
    }

    private static GameObject Box(string name, Vector3 pos, Vector3 scale, Quaternion rot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = scale;
        return go;
    }

    private static void Ramp(string name, float startX, float angleDeg, float length, int sign)
    {
        const float thickness = 1f;
        float a = angleDeg * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(sign * Mathf.Cos(a), Mathf.Sin(a), 0f);
        Vector3 up = new Vector3(-sign * Mathf.Sin(a), Mathf.Cos(a), 0f);
        Vector3 topCenter = new Vector3(startX, 0f, 0f) + dir * (length * 0.5f);
        Vector3 center = topCenter - up * (thickness * 0.5f);
        Box(name, center, new Vector3(length, thickness, 6f), Quaternion.Euler(0f, 0f, sign * angleDeg));
    }
}
