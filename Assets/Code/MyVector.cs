using UnityEngine;

public struct MyVector3
{
    public float x;
    public float y;
    public float z;

    public MyVector3(float x, float y, float z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    // 向量加法
    public static MyVector3 operator +(MyVector3 a, MyVector3 b)
    {
        return new MyVector3(
            a.x + b.x,
            a.y + b.y,
            a.z + b.z
        );
    }

    // 向量减法
    public static MyVector3 operator -(MyVector3 a, MyVector3 b)
    {
        return new MyVector3(
            a.x - b.x,
            a.y - b.y,
            a.z - b.z
        );
    }

    // 标量乘法
    public static MyVector3 operator *(MyVector3 v, float s)
    {
        return new MyVector3(
            v.x * s,
            v.y * s,
            v.z * s
        );
    }

    public static MyVector3 operator /(MyVector3 v, float s)
    {
        return new MyVector3(
            v.x / s,
            v.y / s,
            v.z / s
        );
    }

    // 点积
    public static float Dot(MyVector3 a, MyVector3 b)
    {
        return a.x * b.x + a.y * b.y + a.z * b.z;
    }

    // 叉积
    public static MyVector3 Cross(MyVector3 a, MyVector3 b)
    {
        return new MyVector3(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x
        );
    }

    public float Magnitude()
    {
        return Mathf.Sqrt(x * x + y * y + z * z);
    }

    public MyVector3 Normalized()
    {
        float mag = Magnitude();
        if (mag < 1e-6f)
            return new MyVector3(0, 0, 0);

        return this / mag;
    }

    public override string ToString()
    {
        return $"({x}, {y}, {z})";
    }
}

public struct MyVector4
{
    public float x;
    public float y;
    public float z;
    public float w;

    public MyVector4(float x, float y, float z, float w)
    {
        this.x = x;
        this.y = y;
        this.z = z;
        this.w = w;
    }

    // 向量加法
    public static MyVector4 operator +(MyVector4 a, MyVector4 b)
    {
        return new MyVector4(
            a.x + b.x,
            a.y + b.y,
            a.z + b.z,
            a.w + b.w
        );
    }

    // 向量减法
    public static MyVector4 operator -(MyVector4 a, MyVector4 b)
    {
        return new MyVector4(
            a.x - b.x,
            a.y - b.y,
            a.z - b.z,
            a.w - b.w
        );
    }

    // 标量乘法
    public static MyVector4 operator *(MyVector4 v, float s)
    {
        return new MyVector4(
            v.x * s,
            v.y * s,
            v.z * s,
            v.w * s
        );
    }

    public static MyVector4 operator /(MyVector4 v, float s)
    {
        return new MyVector4(
            v.x / s,
            v.y / s,
            v.z / s,
            v.w / s
        );
    }

    // 点积
    public static float Dot(MyVector4 a, MyVector4 b)
    {
        return a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
    }

    public float Magnitude()
    {
        return Mathf.Sqrt(x * x + y * y + z * z + w * w);
    }

    public MyVector4 Normalized()
    {
        float mag = Magnitude();
        if (mag < 1e-6f)
            return new MyVector4(0, 0, 0, 0);

        return this / mag;
    }

    public override string ToString()
    {
        return $"({x}, {y}, {z}, {w})";
    }
}