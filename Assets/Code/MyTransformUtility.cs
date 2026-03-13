using UnityEngine;

public static class MyTransformUtility
{
    // 1. 模型空间 -> 世界空间
    public static MyVector3 LocalToWorld(MyVector3 localPos, MyMatrix4x4 worldMatrix)
    {
        return worldMatrix.TransformPoint(localPos);
    }

    // 2. 世界空间 -> 相机空间
    public static MyVector3 WorldToView(MyVector3 worldPos, MyMatrix4x4 viewMatrix)
    {
        return viewMatrix.TransformPoint(worldPos);
    }

    // 3. 相机空间 -> 裁剪空间
    public static MyVector4 ViewToClip(MyVector3 viewPos, MyMatrix4x4 projectionMatrix)
    {
        return projectionMatrix * new MyVector4(viewPos.x, viewPos.y, viewPos.z, 1f);
    }

    // 4. 裁剪空间 -> NDC（透视除法）
    public static MyVector3 ClipToNDC(MyVector4 clipPos)
    {
        if (Mathf.Abs(clipPos.w) < 1e-6f)
            return new MyVector3(0, 0, 0);

        return new MyVector3(
            clipPos.x / clipPos.w,
            clipPos.y / clipPos.w,
            clipPos.z / clipPos.w
        );
    }

    // 5. NDC -> 屏幕坐标
    public static MyVector3 NDCToScreen(MyVector3 ndc, int screenWidth, int screenHeight)
    {
        float screenX = (ndc.x * 0.5f + 0.5f) * (screenWidth - 1);
        float screenY = (ndc.y * 0.5f + 0.5f) * (screenHeight - 1);

        // z 可以保留给后面的深度缓冲使用
        return new MyVector3(screenX, screenY, ndc.z);
    }

    // 一整条链：Local -> Screen
    public static MyVector3 LocalToScreen(
        MyVector3 localPos,
        MyMatrix4x4 worldMatrix,
        MyMatrix4x4 viewMatrix,
        MyMatrix4x4 projectionMatrix,
        int screenWidth,
        int screenHeight)
    {
        MyVector3 worldPos = LocalToWorld(localPos, worldMatrix);
        MyVector3 viewPos = WorldToView(worldPos, viewMatrix);
        MyVector4 clipPos = ViewToClip(viewPos, projectionMatrix);
        MyVector3 ndcPos = ClipToNDC(clipPos);
        MyVector3 screenPos = NDCToScreen(ndcPos, screenWidth, screenHeight);

        return screenPos;
    }

    // 同时把中间结果也拿出来，方便你调试作业
    public static void TransformPointFull(
        MyVector3 localPos,
        MyMatrix4x4 worldMatrix,
        MyMatrix4x4 viewMatrix,
        MyMatrix4x4 projectionMatrix,
        int screenWidth,
        int screenHeight,
        out MyVector3 worldPos,
        out MyVector3 viewPos,
        out MyVector4 clipPos,
        out MyVector3 ndcPos,
        out MyVector3 screenPos)
    {
        worldPos = LocalToWorld(localPos, worldMatrix);
        viewPos = WorldToView(worldPos, viewMatrix);
        clipPos = ViewToClip(viewPos, projectionMatrix);
        ndcPos = ClipToNDC(clipPos);
        screenPos = NDCToScreen(ndcPos, screenWidth, screenHeight);
    }
}
