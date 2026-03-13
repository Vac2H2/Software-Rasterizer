using UnityEngine;

public static class MyLine2D
{
    public static void DrawLineDDA(
        MyRasterizer rasterizer,
        MyScreenPoint p0,
        MyScreenPoint p1,
        Color color)
    {
        float dx = p1.x - p0.x;
        float dy = p1.y - p0.y;

        int steps = Mathf.RoundToInt(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)));

        if (steps == 0)
        {
            rasterizer.SetPixel(p0.x, p0.y, color);
            return;
        }

        float xInc = dx / steps;
        float yInc = dy / steps;

        float x = p0.x;
        float y = p0.y;

        for (int i = 0; i <= steps; i++)
        {
            rasterizer.SetPixel(Mathf.RoundToInt(x), Mathf.RoundToInt(y), color);
            x += xInc;
            y += yInc;
        }
    }
}