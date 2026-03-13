public struct Vertex
{
    public MyVector3 position;
    public MyVector3 color;

    public Vertex(MyVector3 position)
    {
        this.position = position;
        this.color = new MyVector3(1, 1, 1);
    }

    public Vertex(MyVector3 position, MyVector3 color)
    {
        this.position = position;
        this.color = color;
    }
}