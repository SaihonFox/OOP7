using OOP7.Models.Shapes;

using System;
using System.IO;

namespace OOP7.Models;

public abstract class ShapeFactory
{
	public Shape Load(string line, TextReader reader)
	{
		bool isGroup = line.StartsWith("Group ", StringComparison.OrdinalIgnoreCase);
		var parts = isGroup
			? line.Split(' ', 2)
			: line.Split('|', 2);
		if (parts.Length != 2 || (!isGroup && parts[0].Equals("Group", StringComparison.OrdinalIgnoreCase)))
			throw new FormatException();

		var shape = CreateShape(parts[0]);
		shape.Load(parts[1], reader, this);
		return shape;
	}

	protected abstract Shape CreateShape(string type);
}

public class CanvasShapeFactory : ShapeFactory
{
	protected override Shape CreateShape(string type) => type.ToLowerInvariant() switch
	{
		"circle" => new CircleShape(0, 0),
		"ellipse" => new EllipseShape(0, 0),
		"square" => new SquareShape(0, 0),
		"rectangle" => new RectangleShape(0, 0),
		"line" => new LineShape(0, 0),
		"group" => new GroupShape([]),
		_ => throw new FormatException()
	};
}