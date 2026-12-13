using Avalonia.Media;

using System;

namespace OOP7.Models.Shapes;

public class ShapeArrow(Shape source, Shape target)
{
	public Shape Source { get; } = source;
	public Shape Target { get; } = target;

	public void Subscribe() => Source.Moving += Follow;
	public void Unsubscribe() => Source.Moving -= Follow;

	private void Follow(Action<Shape> move) => move(Target);

	public void Draw(DrawingContext context)
	{
		var target = Target.Bounds.Center;
		context.DrawLine(new Pen(Brushes.Red, 1), Source.Bounds.Center, target);
		context.DrawEllipse(Brushes.Red, null, target, 4, 4);
	}
}