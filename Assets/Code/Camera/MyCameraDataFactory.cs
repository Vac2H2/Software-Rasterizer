using UnityEngine;

public static class MyCameraDataFactory
{
    public static MyCameraData FromUnityCamera(Camera cam)
    {
        Vector3 pos = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        Vector3 up = cam.transform.up;

        return new MyCameraData(
            new MyVector3(pos.x, pos.y, pos.z),
            new MyVector3(pos.x + forward.x, pos.y + forward.y, pos.z + forward.z),
            new MyVector3(up.x, up.y, up.z),
            cam.fieldOfView * Mathf.Deg2Rad,
            cam.aspect,
            cam.nearClipPlane,
            cam.farClipPlane
        );
    }
}