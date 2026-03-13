using UnityEngine;

public static class MyTransformConverter
{
    public static MyTransformData FromUnityTransform(Transform t)
    {
        Vector3 pos = t.position;
        Vector3 rot = t.eulerAngles;
        Vector3 scl = t.lossyScale;

        return new MyTransformData(
            new MyVector3(pos.x, pos.y, pos.z),
            new MyVector3(rot.x * Mathf.Deg2Rad, rot.y * Mathf.Deg2Rad, rot.z * Mathf.Deg2Rad),
            new MyVector3(scl.x, scl.y, scl.z)
        );
    }
}