using UnityEngine;

public struct MyCameraData
{
    public MyVector3 position;
    public MyVector3 target;
    public MyVector3 up;

    public float fovYRad;
    public float aspect;
    public float nearClip;
    public float farClip;

    public MyCameraData(
        MyVector3 position,
        MyVector3 target,
        MyVector3 up,
        float fovYRad,
        float aspect,
        float nearClip,
        float farClip)
    {
        this.position = position;
        this.target = target;
        this.up = up;
        this.fovYRad = fovYRad;
        this.aspect = aspect;
        this.nearClip = nearClip;
        this.farClip = farClip;
    }
}