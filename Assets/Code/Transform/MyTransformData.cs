using UnityEngine;

public struct MyTransformData
{
    public MyVector3 position;
    public MyVector3 rotationEulerRad;
    public MyVector3 scale;

    public MyTransformData(MyVector3 position, MyVector3 rotationEulerRad, MyVector3 scale)
    {
        this.position = position;
        this.rotationEulerRad = rotationEulerRad;
        this.scale = scale;
    }
}