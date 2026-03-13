using UnityEngine;

public struct MyMeshData
{
    public MyVector3[] localVertices;
    public int[] indices;

    public MyMeshData(MyVector3[] localVertices, int[] indices)
    {
        this.localVertices = localVertices;
        this.indices = indices;
    }

    public int TriangleCount => indices == null ? 0 : indices.Length / 3;
}