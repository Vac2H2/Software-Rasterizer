using UnityEngine;

public static class MyMeshConverter
{
    public static MyMeshData FromUnityMesh(Mesh mesh)
    {
        if (mesh == null)
            return new MyMeshData(null, null);

        Vector3[] unityVertices = mesh.vertices;
        int[] unityIndices = mesh.triangles;

        MyVector3[] myVertices = new MyVector3[unityVertices.Length];

        for (int i = 0; i < unityVertices.Length; i++)
        {
            Vector3 v = unityVertices[i];
            myVertices[i] = new MyVector3(v.x, v.y, v.z);
        }

        int[] myIndices = new int[unityIndices.Length];
        for (int i = 0; i < unityIndices.Length; i++)
        {
            myIndices[i] = unityIndices[i];
        }

        return new MyMeshData(myVertices, myIndices);
    }
}