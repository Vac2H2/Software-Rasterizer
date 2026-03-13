using UnityEngine;

public class MyRasterizer
{
    public int width { get; private set; }
    public int height { get; private set; }

    private Texture2D texture;
    private Color[] colorBuffer;

    public Texture2D Texture => texture;

    public MyRasterizer(int width, int height)
    {
        this.width = width;
        this.height = height;

        texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        colorBuffer = new Color[width * height];
    }

    public void Clear(Color clearColor)
    {
        for (int i = 0; i < colorBuffer.Length; i++)
            colorBuffer[i] = clearColor;
    }

    public void SetPixel(int x, int y, Color color)
    {
        if (x < 0 || x >= width || y < 0 || y >= height)
            return;

        colorBuffer[y * width + x] = color;
    }

    public void Apply()
    {
        texture.SetPixels(colorBuffer);
        texture.Apply();
    }

    public void DrawWireTriangle(MyScreenPoint a, MyScreenPoint b, MyScreenPoint c, Color color)
    {
        MyLine2D.DrawLineDDA(this, a, b, color);
        MyLine2D.DrawLineDDA(this, b, c, color);
        MyLine2D.DrawLineDDA(this, c, a, color);
    }
}