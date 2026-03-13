using System;
using UnityEngine;

[Serializable]
public struct MyMatrix4x4
{
    // 行列形式：
    // [ m00 m01 m02 m03 ]
    // [ m10 m11 m12 m13 ]
    // [ m20 m21 m22 m23 ]
    // [ m30 m31 m32 m33 ]

    public float m00, m01, m02, m03;
    public float m10, m11, m12, m13;
    public float m20, m21, m22, m23;
    public float m30, m31, m32, m33;

    public MyMatrix4x4(
        float m00, float m01, float m02, float m03,
        float m10, float m11, float m12, float m13,
        float m20, float m21, float m22, float m23,
        float m30, float m31, float m32, float m33)
    {
        this.m00 = m00; this.m01 = m01; this.m02 = m02; this.m03 = m03;
        this.m10 = m10; this.m11 = m11; this.m12 = m12; this.m13 = m13;
        this.m20 = m20; this.m21 = m21; this.m22 = m22; this.m23 = m23;
        this.m30 = m30; this.m31 = m31; this.m32 = m32; this.m33 = m33;
    }

    public static MyMatrix4x4 Identity => new MyMatrix4x4(
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, 1
    );

    public static MyMatrix4x4 FromUnityMatrix(Matrix4x4 matrix)
    {
        return new MyMatrix4x4(
            matrix.m00, matrix.m01, matrix.m02, matrix.m03,
            matrix.m10, matrix.m11, matrix.m12, matrix.m13,
            matrix.m20, matrix.m21, matrix.m22, matrix.m23,
            matrix.m30, matrix.m31, matrix.m32, matrix.m33
        );
    }

    // ----------------------------
    // 基础变换矩阵
    // ----------------------------

    public static MyMatrix4x4 Translate(MyVector3 t)
    {
        return new MyMatrix4x4(
            1, 0, 0, t.x,
            0, 1, 0, t.y,
            0, 0, 1, t.z,
            0, 0, 0, 1
        );
    }

    public static MyMatrix4x4 Scale(MyVector3 s)
    {
        return new MyMatrix4x4(
            s.x, 0,   0,   0,
            0,   s.y, 0,   0,
            0,   0,   s.z, 0,
            0,   0,   0,   1
        );
    }

    // 左手系，列向量版本
    public static MyMatrix4x4 RotateX(float rad)
    {
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);

        return new MyMatrix4x4(
            1, 0,  0, 0,
            0, c, -s, 0,
            0, s,  c, 0,
            0, 0,  0, 1
        );
    }

    public static MyMatrix4x4 RotateY(float rad)
    {
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);

        return new MyMatrix4x4(
             c, 0, s, 0,
             0, 1, 0, 0,
            -s, 0, c, 0,
             0, 0, 0, 1
        );
    }

    public static MyMatrix4x4 RotateZ(float rad)
    {
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);

        return new MyMatrix4x4(
            c, -s, 0, 0,
            s,  c, 0, 0,
            0,  0, 1, 0,
            0,  0, 0, 1
        );
    }

    // 先绕 X，再绕 Y，再绕 Z
    public static MyMatrix4x4 RotationXYZ(float rx, float ry, float rz)
    {
        return RotateZ(rz) * RotateY(ry) * RotateX(rx);
    }

    // World Matrix 常用
    public static MyMatrix4x4 TRS(MyVector3 t, MyVector3 rRad, MyVector3 s)
    {
        return Translate(t) * RotationXYZ(rRad.x, rRad.y, rRad.z) * Scale(s);
    }

    // ----------------------------
    // View Matrix（左手坐标系）
    // ----------------------------
    public static MyMatrix4x4 LookAtLH(MyVector3 eye, MyVector3 target, MyVector3 worldUp)
    {
        // 左手系：前方是 target - eye
        MyVector3 f = (target - eye).Normalized();
        MyVector3 r = MyVector3.Cross(worldUp, f).Normalized();
        MyVector3 u = MyVector3.Cross(f, r);

        return new MyMatrix4x4(
            r.x, r.y, r.z, -MyVector3.Dot(r, eye),
            u.x, u.y, u.z, -MyVector3.Dot(u, eye),
            f.x, f.y, f.z, -MyVector3.Dot(f, eye),
            0,   0,   0,    1
        );
    }

    // ----------------------------
    // Projection Matrix（左手坐标系）
    // NDC z 范围：[0, 1]
    // ----------------------------
    public static MyMatrix4x4 PerspectiveFovLH(float fovYRad, float aspect, float zNear, float zFar)
    {
        float yScale = 1f / Mathf.Tan(fovYRad * 0.5f);
        float xScale = yScale / aspect;

        return new MyMatrix4x4(
            xScale, 0,      0,                          0,
            0,      yScale, 0,                          0,
            0,      0,      zFar / (zFar - zNear),    -zNear * zFar / (zFar - zNear),
            0,      0,      1,                          0
        );
    }

    // ----------------------------
    // 矩阵乘法
    // ----------------------------
    public static MyMatrix4x4 operator *(MyMatrix4x4 a, MyMatrix4x4 b)
    {
        return new MyMatrix4x4(
            a.m00*b.m00 + a.m01*b.m10 + a.m02*b.m20 + a.m03*b.m30,
            a.m00*b.m01 + a.m01*b.m11 + a.m02*b.m21 + a.m03*b.m31,
            a.m00*b.m02 + a.m01*b.m12 + a.m02*b.m22 + a.m03*b.m32,
            a.m00*b.m03 + a.m01*b.m13 + a.m02*b.m23 + a.m03*b.m33,

            a.m10*b.m00 + a.m11*b.m10 + a.m12*b.m20 + a.m13*b.m30,
            a.m10*b.m01 + a.m11*b.m11 + a.m12*b.m21 + a.m13*b.m31,
            a.m10*b.m02 + a.m11*b.m12 + a.m12*b.m22 + a.m13*b.m32,
            a.m10*b.m03 + a.m11*b.m13 + a.m12*b.m23 + a.m13*b.m33,

            a.m20*b.m00 + a.m21*b.m10 + a.m22*b.m20 + a.m23*b.m30,
            a.m20*b.m01 + a.m21*b.m11 + a.m22*b.m21 + a.m23*b.m31,
            a.m20*b.m02 + a.m21*b.m12 + a.m22*b.m22 + a.m23*b.m32,
            a.m20*b.m03 + a.m21*b.m13 + a.m22*b.m23 + a.m23*b.m33,

            a.m30*b.m00 + a.m31*b.m10 + a.m32*b.m20 + a.m33*b.m30,
            a.m30*b.m01 + a.m31*b.m11 + a.m32*b.m21 + a.m33*b.m31,
            a.m30*b.m02 + a.m31*b.m12 + a.m32*b.m22 + a.m33*b.m32,
            a.m30*b.m03 + a.m31*b.m13 + a.m32*b.m23 + a.m33*b.m33
        );
    }

    // ----------------------------
    // 矩阵 × 齐次向量
    // ----------------------------
    public static MyVector4 operator *(MyMatrix4x4 m, MyVector4 v)
    {
        return new MyVector4(
            m.m00 * v.x + m.m01 * v.y + m.m02 * v.z + m.m03 * v.w,
            m.m10 * v.x + m.m11 * v.y + m.m12 * v.z + m.m13 * v.w,
            m.m20 * v.x + m.m21 * v.y + m.m22 * v.z + m.m23 * v.w,
            m.m30 * v.x + m.m31 * v.y + m.m32 * v.z + m.m33 * v.w
        );
    }

    // 点：w = 1，会受平移影响
    public MyVector3 TransformPoint(MyVector3 p)
    {
        MyVector4 r = this * new MyVector4(p.x, p.y, p.z, 1f);
        return new MyVector3(r.x, r.y, r.z);
    }

    // 向量/方向：w = 0，不受平移影响
    public MyVector3 TransformVector(MyVector3 v)
    {
        MyVector4 r = this * new MyVector4(v.x, v.y, v.z, 0f);
        return new MyVector3(r.x, r.y, r.z);
    }
}
