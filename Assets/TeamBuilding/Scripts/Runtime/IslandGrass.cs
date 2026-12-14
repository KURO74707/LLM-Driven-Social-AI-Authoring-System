using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One mesh for both verges. No colliders, navigation changes or gameplay RNG.
internal sealed class IslandGrass
{
    private readonly Mesh mesh = new() { name = "Camp grass" };
    private readonly Material material;
    private readonly GameObject patch;

    public IslandGrass(ArtStyleSettings style, Transform camp, Transform trail)
    {
        var random = new System.Random(724);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i < style.grassClumps; i++)
        {
            bool onTrail = i % 2 == 0;
            Transform ground = onTrail ? trail : camp;
            float side = i % 4 < 2 ? 1 : -1;
            float x = side * (onTrail ? Range(.54f, .9f) : Range(.17f, .49f));
            Vector3 center = ground.TransformPoint(x, .5f, Range(-.49f, .49f));
            // Plant outside the trail on the beach, one paving thickness down.
            if (onTrail) center.y -= ground.lossyScale.y;
            for (int blade = 0; blade < 9; blade++)
            {
                var root = center + new Vector3(Range(-.2f, .2f), -.04f, Range(-.2f, .2f));
                var across = Quaternion.Euler(0, Range(0, 360), 0) * Vector3.right;
                float height = style.grassHeight * Range(.45f, 1);
                var tip = root + (Vector3.up + across * Range(-.55f, .55f)) * height;
                int first = vertices.Count;
                vertices.Add(root - across * .045f);
                vertices.Add(root + across * .045f);
                vertices.Add(tip);
                var normal = (Vector3.up + Vector3.Cross(across, Vector3.up)).normalized;
                normals.Add(normal);
                normals.Add(normal);
                normals.Add(normal);
                uv.Add(Vector2.zero);
                uv.Add(Vector2.zero);
                uv.Add(Vector2.up);
                // Double sided, without disabling backface culling on scene props.
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
                triangles.Add(first);
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        material = new Material(style.toonShader);
        material.SetColor("_BaseColor", style.grassColor);
        material.SetFloat("_Sway", style.sway);
        patch = new GameObject("Camp grass", typeof(MeshFilter), typeof(MeshRenderer));
        patch.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = patch.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    public void Release()
    {
        if (patch) patch.SetActive(false);
        Object.Destroy(patch);
        Object.Destroy(material);
        Object.Destroy(mesh);
    }
}
