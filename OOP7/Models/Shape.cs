using Avalonia;
using Avalonia.Media;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace OOP7.Models;

public abstract class Shape(int x, int y, int width = 40, int height = 40, IBrush? fillColor = null, IBrush? borderColor = null) : ISaveLoad
{
	public const int MinWidth = 20;
	public const int MaxWidth = 2000;
	public const int MinHeight = 20;
	public const int MaxHeight = 2000;

	public abstract ShapeType Type { get; }
	public string TextType => Type.ToString();

	public virtual IReadOnlyList<Shape> Children => [];

	public int X { get; set; } = x;
	public int Y { get; set; } = y;

	public int Height { get; set; } = height;
	public int Width { get; set; } = width;

	public bool IsSelected { get; set; }

	public event Action<Action<Shape>>? Moving;

	public void NotifyFollowers(Action<Shape> move) => Moving?.Invoke(move);

	public IBrush FillColor { get; set; } = fillColor ?? Brushes.MediumAquamarine;
	public IBrush BorderColor { get; set; } = borderColor ?? Brushes.Blue;

	public virtual Rect Bounds => new Rect(X, Y, Math.Clamp(Width, MinWidth, MaxWidth), Math.Clamp(Height, MinHeight, MaxHeight));

	public abstract void Draw(DrawingContext context);

	protected virtual void DrawSelection(DrawingContext context)
	{
		if (!IsSelected)
			return;
		
		var pen = new Pen(Brushes.Black, 1.5, DashStyle.Dash);
		context.DrawRectangle(null, pen, Bounds.Inflate(3));
	}

	public virtual bool HitTest(Point point) => Bounds.Contains(point);

	public virtual void Move(int dx, int dy, Size area)
	{
		X = (int)Math.Clamp(X + dx, 0, Math.Max(0, area.Width - Width));
		Y = (int)Math.Clamp(Y + dy, 0, Math.Max(0, area.Height - Height));
	}

	public virtual void Offset(int dx, int dy)
	{
		X += dx;
		Y += dy;
	}

	public virtual void SetColors(IBrush fill, IBrush border)
	{
		FillColor = fill;
		BorderColor = border;
	}

	public virtual bool CanResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int width = Width + widthDelta;
		int height = Height + heightDelta;
		return width >= MinWidth && width <= area.Width && width <= area.Width - X &&
			height >= MinHeight && height <= area.Height && height <= area.Height - Y;
	}

	public virtual void ResizeBy(int widthDelta, int heightDelta, Size area)
	{
		int width = (int)Math.Clamp(Width + widthDelta, MinWidth, Math.Min(area.Width, area.Width - X));
		int height = (int)Math.Clamp(Height + heightDelta, MinHeight, Math.Min(area.Height, area.Height - Y));

		Width = Math.Clamp(width, MinWidth, (int)area.Width);
		Height = Math.Clamp(height, MinHeight, (int)area.Height);
	}

	public virtual void Load(string data, TextReader reader, ShapeFactory factory)
	{
		static string ReadValue(string field)
		{
			var parts = field.Split('=');
			return parts[1];
		}

		var values = data.Split(';');
		if (values.Length != 6)
			throw new FormatException();

		X = int.Parse(ReadValue(values[0]), CultureInfo.InvariantCulture);
		Y = int.Parse(ReadValue(values[1]), CultureInfo.InvariantCulture);
		Width = int.Parse(ReadValue(values[2]), CultureInfo.InvariantCulture);
		Height = int.Parse(ReadValue(values[3]), CultureInfo.InvariantCulture);
		FillColor = SolidColorBrush.Parse(ReadValue(values[4]));
		BorderColor = SolidColorBrush.Parse(ReadValue(values[5]));
	}

	public virtual void Save(TextWriter writer, ref int groupNumber) =>
		writer.WriteLine($"{Type}|x={X};y={Y};width={Width};height={Height};FillColor={FillColor};BorderColor={BorderColor}");
}