using UnityEditor;
using UnityEngine;

public class RoundedCardMeshGenerator
{
    [MenuItem("Tools/Создать скруглённый меш карты")]
    public static void CreateMesh()
    {
        float width = 1f;
        float height = 1.5f;
        float radius = 0.1f; // Радиус скругления углов (подкрути под свои карты!)
        int cornerSegments = 8;

        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();

        // Центр карты
        vertices.Add(Vector3.zero);

        Vector2[] centers = {
            new Vector2(width/2 - radius, height/2 - radius),   // Верх-право
            new Vector2(-width/2 + radius, height/2 - radius),  // Верх-лево
            new Vector2(-width/2 + radius, -height/2 + radius), // Низ-лево
            new Vector2(width/2 - radius, -height/2 + radius)   // Низ-право
        };

        for (int c = 0; c < 4; c++)
        {
            float startAngle = c * 90f;
            for (int i = 0; i <= cornerSegments; i++)
            {
                float rad = (startAngle + (90f * i / cornerSegments)) * Mathf.Deg2Rad;
                Vector2 pos = centers[c] + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
                vertices.Add(new Vector3(pos.x, 0f, pos.y));
            }
        }

        for (int i = 1; i < vertices.Count; i++)
        {
            int next = (i + 1 < vertices.Count) ? i + 1 : 1;
            triangles.Add(0);
            triangles.Add(next);
            triangles.Add(i);
        }

        Mesh mesh = new Mesh { name = "RoundedCardMesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();

        AssetDatabase.CreateAsset(mesh, "Assets/RoundedCardMesh.asset");
        AssetDatabase.SaveAssets();
        Debug.Log("Готово! Меш сохранён в Assets/RoundedCardMesh.asset");
    }
}
