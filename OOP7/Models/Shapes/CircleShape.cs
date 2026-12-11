using Avalonia;
using Avalonia.Media;

using System;

namespace OOP7.Models.Shapes;

public class CircleShape(int x, int y, int width = 40, int height = 40, IBrush? fillColor = null, IBrush? borderColor = null) : Shape(x, y, width, height, fillColor, borderColor)
{
	public override ShapeType Type => ShapeType.Circle;

	public override void Draw(DrawingContext context)
	{
		context.DrawEllipse(FillColor, new Pen(BorderColor, 1.5), Bounds);
		DrawSelection(context);
	}

	public override bool CanResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int size = Width + (widthDelta == 0 ? heightDelta : widthDelta);
		return base.CanResizeBy(size - Width, size - Height, area);
	}

	public override void ResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int delta = widthDelta == 0 ? heightDelta : widthDelta;
		int size = (int)Math.Clamp(Width + delta, MinWidth, Math.Max(MinWidth, Math.Min(area.Width - X, area.Height - Y)));
		Width = Height = Math.Clamp(size, MinWidth, (int)area.Width);
	}
}