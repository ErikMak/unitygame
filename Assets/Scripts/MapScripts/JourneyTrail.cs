using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class JourneyTrail
{
    private const float SampleSpacing = 0.008f;
    private const float HalfWidth = 0.0045f;
    private const int SegmentsPerChunk = 256;
    private const MeshUpdateFlags UpdateFlags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex
    {
        public Vector3 Position;
        public Vector2 UV;

        public Vertex(Vector2 position)
        {
            Position = position;
            UV = MapCoordinates.ToNormalized(position);
        }
    }

    private static readonly VertexAttributeDescriptor[] Layout =
    {
        new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
        new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
    };

    private static readonly ushort[] Indices = CreateIndices();

    private readonly List<Vector2> points = new();
    private readonly List<Mesh> chunks = new();
    private readonly Vertex[] vertices = new Vertex[4];
    private Mesh activeMesh;
    private int segmentCount;
    private Bounds bounds;

    public IReadOnlyList<Vector2> Points => points;
    public IReadOnlyList<Mesh> Chunks => chunks;

    // Returns a mesh only when the view needs to attach a new chunk.
    public Mesh Append(Vector2 position, bool force = false)
    {
        if (points.Count == 0)
        {
            points.Add(position);
            return null;
        }

        Vector2 previous = points[points.Count - 1];
        Vector2 delta = position - previous;
        float distanceSquared = delta.sqrMagnitude;
        if (distanceSquared == 0f || (!force && distanceSquared <= SampleSpacing * SampleSpacing))
            return null;

        Mesh added = null;
        if (activeMesh == null)
        {
            added = new Mesh { name = $"Travelled route {chunks.Count + 1}" };
            added.MarkDynamic();
            added.SetVertexBufferParams(SegmentsPerChunk * 4, Layout);
            added.SetIndexBufferParams(Indices.Length, IndexFormat.UInt16);
            added.SetIndexBufferData(Indices, 0, 0, Indices.Length, UpdateFlags);
            added.subMeshCount = 1;
            chunks.Add(added);
            activeMesh = added;
            segmentCount = 0;
            bounds = new Bounds(previous, Vector3.zero);
        }

        Vector2 normal = new Vector2(-delta.y, delta.x) * (HalfWidth / Mathf.Sqrt(distanceSquared));
        vertices[0] = new Vertex(previous + normal);
        vertices[1] = new Vertex(position + normal);
        vertices[2] = new Vertex(position - normal);
        vertices[3] = new Vertex(previous - normal);
        foreach (Vertex vertex in vertices)
            bounds.Encapsulate(vertex.Position);

        activeMesh.SetVertexBufferData(vertices, 0, segmentCount * 4, vertices.Length, flags: UpdateFlags);
        segmentCount++;
        activeMesh.SetSubMesh(0, new SubMeshDescriptor(0, segmentCount * 6)
        {
            bounds = bounds,
            vertexCount = segmentCount * 4
        }, UpdateFlags);
        activeMesh.bounds = bounds;
        points.Add(position);

        if (segmentCount == SegmentsPerChunk)
        {
            activeMesh.UploadMeshData(true);
            activeMesh = null;
        }

        return added;
    }

    public void Clear()
    {
        foreach (Mesh mesh in chunks)
            Object.Destroy(mesh);
        chunks.Clear();
        points.Clear();
        activeMesh = null;
    }

    private static ushort[] CreateIndices()
    {
        ushort[] indices = new ushort[SegmentsPerChunk * 6];
        for (int i = 0; i < SegmentsPerChunk; i++)
        {
            int vertex = i * 4;
            int index = i * 6;
            indices[index] = (ushort)vertex;
            indices[index + 1] = (ushort)(vertex + 1);
            indices[index + 2] = (ushort)(vertex + 2);
            indices[index + 3] = (ushort)vertex;
            indices[index + 4] = (ushort)(vertex + 2);
            indices[index + 5] = (ushort)(vertex + 3);
        }

        return indices;
    }
}
