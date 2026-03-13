using UnityEngine;

public static class MyMeshSource
{
    public static MyMeshData FromMeshFilter(MeshFilter meshFilter)
    {
        if (meshFilter == null || meshFilter.sharedMesh == null)
            return new MyMeshData(null, null);

        return MyMeshConverter.FromUnityMesh(meshFilter.sharedMesh);
    }
}