using System.Drawing.Drawing2D;

internal static class TypingArms
{
    private static readonly Color Ink = Color.FromArgb(43, 32, 35);
    private static readonly Color Skin = Color.FromArgb(249, 211, 168);
    private static readonly Color Shirt = Color.FromArgb(231, 2, 49);

    public static void Draw(Graphics g, int side, Point? key, float contact, float breath)
    {
        float f = contact * contact * (3 - 2 * contact);
        var shoulder = new PointF(side < 0 ? 180 : 318, 248 + breath);
        var wrist = new PointF(side < 0 ? 163 : 348, 279 + breath);
        if (key is Point target)
        {
            wrist.X += (target.X + side * 7 - wrist.X) * f;
            wrist.Y += (target.Y - 29 - wrist.Y) * f;
        }
        var elbow = new PointF(shoulder.X + .52f * (wrist.X - shoulder.X) + side * (9 + 9 * f),
                              shoulder.Y + .55f * (wrist.Y - shoulder.Y) + 2 + 5 * f);
        using var arm = new GraphicsPath();
        arm.AddBezier(shoulder, new PointF(shoulder.X + side * 12, shoulder.Y + 22), elbow, wrist);
        Stroke(g, arm, Ink, 23);
        Stroke(g, arm, Skin, 19.2f);
        DrawSleeve(g, shoulder, elbow, side);

        var state = g.Save();
        g.TranslateTransform(wrist.X, wrist.Y);
        g.ScaleTransform(-side, 1);
        g.RotateTransform(-18 * (1-f));
        float extension = 6 * f;
        using var hand = new GraphicsPath();
        hand.AddBezier(-7,-3,-10,1,-12,6,-11,11);
        hand.AddBezier(-11,11,-13,15,-10,20,-7,19);
        hand.AddBezier(-7,19,-5,23,-2,23,0,20);
        hand.AddBezier(0,20,2,22,4,20,4,18);
        hand.AddBezier(4,18,4,19+extension,4,20+extension,7,20+extension+3*f);
        hand.AddBezier(7,20+extension+3*f,11,21+extension,11,17+extension,10,15);
        hand.AddBezier(10,15,15,16,16,12,13,9);
        hand.AddBezier(13,9,12,6,10,5,9,2);
        hand.AddBezier(9,2,8,-1,7,-3,6,-4);
        hand.AddBezier(6,-4,2,-6,-4,-6,-7,-3);
        hand.CloseFigure();
        using var fill = new SolidBrush(Skin);
        using var outline = new Pen(Ink, 2.05f) { LineJoin = LineJoin.Round };
        g.FillPath(fill, hand);
        g.DrawPath(outline, hand);
        using var crease = new Pen(Ink, 1.18f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(crease, -7,19,-8,17,-7,15,-6,14);
        g.DrawBezier(crease, 0,20,-1,18,-1,16,0,15);
        g.DrawBezier(crease, 10,15,8,13,7,12,7,10);
        g.Restore(state);
    }

    private static void DrawSleeve(Graphics g, PointF shoulder, PointF elbow, int side)
    {
        var state = g.Save();
        g.TranslateTransform(shoulder.X, shoulder.Y);
        g.RotateTransform((float)(Math.Atan2(shoulder.X-elbow.X, elbow.Y-shoulder.Y)*180 / Math.PI));
        g.ScaleTransform(side, 1);
        using var shape = new GraphicsPath();
        shape.AddBezier(-19,-11,-7,-13,6,-14,12,-8);
        shape.AddBezier(12,-8,15,-6,15,4,20,16);
        shape.AddBezier(20,16,21,19,19,21,16,21);
        shape.AddLine(16,21,-15,23);
        shape.AddBezier(-15,23,-18,23,-18,21,-18,19);
        shape.AddBezier(-18,19,-17,9,-16,2,-19,-11);
        shape.CloseFigure();
        using var shirt = new SolidBrush(Shirt);
        g.FillPath(shirt, shape);
        using var hem = new GraphicsPath();
        hem.AddBezier(3,-11,8,-11,11,-9,13,-5);
        hem.AddBezier(13,-5,15,-1,15,5,20,16);
        hem.AddBezier(20,16,21,19,19,21,16,21);
        hem.AddLine(16,21,-15,23);
        hem.AddBezier(-15,23,-19,23,-18,19,-17,14);
        Stroke(g, hem, Ink, 2.1f);
        g.Restore(state);
    }

    private static void Stroke(Graphics g, GraphicsPath path, Color color, float width)
    {
        using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawPath(pen, path);
    }
}
