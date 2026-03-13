using UnityEngine;

public static class MyRenderTransform
{
    public static MyScreenPoint VertexToScreen(
        MyVector3 localPos,
        MyMatrix4x4 world,
        MyMatrix4x4 view,
        MyMatrix4x4 proj,
        int width,
        int height)
    {
        MyVector3 screen = MyTransformUtility.LocalToScreen(
            localPos, world, view, proj, width, height
        );

        return new MyScreenPoint(
            Mathf.RoundToInt(screen.x),
            Mathf.RoundToInt(screen.y),
            screen.z
        );
    }
}