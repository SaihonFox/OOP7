using Avalonia;
using Avalonia.Media;

using System;

namespace OOP7.Models.Shapes;

public class LineShape(int x, int y, int width = 60, IBrush? borderColor = null) : Shape(x, y, width, 1, borderColor: borderColor)
{
	public override ShapeType Type => ShapeType.Line;

	public override Rect Bounds => new Rect(X, Y, Width, Height);

	public override void Draw(DrawingContext context)
	{
		context.DrawLine(new Pen(BorderColor), new Point(X, Y), new Point(X + Width, Y));
		DrawSelection(context);
	}

	protected override void DrawSelection(DrawingContext context)
	{
		if (!IsSelected)
			return;

		var pen = new Pen(Brushes.Black, 1.5, DashStyle.Dash);
		context.DrawRectangle(null, pen, Bounds.Inflate(5));
	}

	public override bool HitTest(Point point) => Bounds.Inflate(5).Contains(point);

	public override bool CanResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int width = Width + (widthDelta == 0 ? heightDelta : widthDelta);
		return width >= MinWidth && width <= area.Width && width <= area.Width - X;
	}

	public override void ResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int delta = widthDelta == 0 ? heightDelta : widthDelta;
		int size = (int)Math.Clamp(Width + delta, MinWidth, Math.Min(area.Width, area.Width - X));
		Width = Math.Clamp(size, MinWidth, (int)area.Width);
	}
}