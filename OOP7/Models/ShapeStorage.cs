using Avalonia;

using OOP7.Models.Shapes;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace OOP7.Models;

public class ShapeStorage
{
	private readonly List<Shape> _items = [];
	private readonly List<ShapeArrow> _arrows = [];
	public IReadOnlyList<Shape> Items => _items;
	public IReadOnlyList<ShapeArrow> Arrows => _arrows;

	public int Count => _items.Count;
	private IEnumerable<Shape> AllShapes => _items.SelectMany(GetShapeAndChildren).ToHashSet();

	public IReadOnlyList<Shape> SelectedItems => [..AllShapes.Where(s => s.IsSelected)];
	public IReadOnlyList<Shape> SelectedRoots => [.._items.Where(root => GetShapeAndChildren(root).Any(s => s.IsSelected))];

	private static IEnumerable<Shape> GetShapeAndChildren(Shape shape)
	{
		yield return shape;
		foreach (var child in shape.Children)
			foreach (var nestedShape in GetShapeAndChildren(child))
				yield return nestedShape;
	}

	public void Add(Shape shape)
	{
		_items.Add(shape);
		ListChanged?.Invoke();
	}

	public void Remove(Shape shape) => RemoveItems([shape]);

	public void Clear() => ReplaceAll([]);

	public void UnselectAll() => Select([]);

	public void Select(IEnumerable<Shape> selected)
	{
		var selection = selected.ToHashSet();
		foreach (var shape in AllShapes)
			shape.IsSelected = selection.Contains(shape);
	}

	public void RemoveSelected() => RemoveItems(SelectedRoots);

	private void RemoveItems(IReadOnlyList<Shape> shapes)
	{
		foreach (var shape in shapes)
			_items.Remove(shape);

		UpdateArrows();
		ListChanged?.Invoke();
	}

	public void MoveSelected(int dx, int dy, Size area)
	{
		var moving = SelectedRoots.ToList();
		if (moving.Count == 0 || (dx == 0 && dy == 0))
			return;

		List<Shape> targets = [];
		bool hasArrows = false;

		for (int i = 0; i < moving.Count; i++)
		{
			targets.Clear();
			foreach (var shape in GetShapeAndChildren(moving[i]))
				Moving?.Invoke(shape, targets);

			foreach (var target in targets)
			{
				hasArrows = true;
				var root = _items.FirstOrDefault(item => GetShapeAndChildren(item).Contains(target));
				if (root != null && !moving.Contains(root))
					moving.Add(root);
			}
		}

		if (!hasArrows)
		{
			foreach (var shape in moving)
				shape.Move(dx, dy, area);
			return;
		}

		var bounds = moving[0].Bounds;
		foreach (var shape in moving)
			bounds = bounds.Union(shape.Bounds);

		int x = (int)Math.Clamp(bounds.X + dx, 0, Math.Max(0, area.Width - bounds.Width));
		int y = (int)Math.Clamp(bounds.Y + dy, 0, Math.Max(0, area.Height - bounds.Height));
		foreach (var shape in moving)
			shape.Offset(x - (int)bounds.X, y - (int)bounds.Y);
	}

	public void ResizeSelected(int dWidth, int dHeight, Size area)
	{
		foreach (var shape in SelectedRoots)
			shape.ResizeBy(dWidth, dHeight, area);
	}

	public void ReplaceAll(IReadOnlyList<Shape> shapes, IReadOnlyDictionary<Shape, IReadOnlyList<Shape>>? ungroupedGroups = null)
	{
		if (shapes != _items)
		{
			_items.Clear();
			_items.AddRange(shapes);
		}

		UpdateArrows(ungroupedGroups);
		ListChanged?.Invoke();
	}

	public void AddArrow(Shape source, Shape target)
	{
		Connect(source, target);
	}

	private void Connect(Shape source, Shape target)
	{
		if (source == target || _arrows.Any(arrow => arrow.Source == source && arrow.Target == target))
			return;

		var arrow = new ShapeArrow(source, target);
		_arrows.Add(arrow);
		Moving += arrow.Follow;
	}

	private void RemoveArrow(ShapeArrow arrow)
	{
		Moving -= arrow.Follow;
		_arrows.Remove(arrow);
	}

	private void UpdateArrows(IReadOnlyDictionary<Shape, IReadOnlyList<Shape>>? ungroupedGroups = null)
	{
		foreach (var arrow in _arrows.ToArray())
		{
			if (AllShapes.Contains(arrow.Source) && AllShapes.Contains(arrow.Target))
				continue;

			RemoveArrow(arrow);
			if (ungroupedGroups == null)
				continue;

			var sources = ungroupedGroups.GetValueOrDefault(arrow.Source, [arrow.Source]);
			var targets = ungroupedGroups.GetValueOrDefault(arrow.Target, [arrow.Target]);

			foreach (var source in sources)
				foreach (var target in targets)
					if (AllShapes.Contains(source) && AllShapes.Contains(target))
						Connect(source, target);
		}
	}

	public async Task Save(TextWriter writer)
	{
		using var content = new StringWriter(CultureInfo.InvariantCulture) { NewLine = writer.NewLine };
		content.WriteLine(Count);

		int groupNumber = 0;
		foreach (var shape in _items)
			shape.Save(content, ref groupNumber);

		var shapes = AllShapes.ToList();
		foreach (var arrow in _arrows)
			content.WriteLine($"Arrow|{shapes.IndexOf(arrow.Source)};{shapes.IndexOf(arrow.Target)}");

		await writer.WriteAsync(content.ToString());
	}

	public void Load(TextReader reader, ShapeFactory factory)
	{
		if (!int.TryParse(reader.ReadLine(), out int count) || count < 0)
			throw new FormatException();

		List<Shape> shapes = [];
		while (shapes.Count < count)
		{
			var line = reader.ReadLine() ?? throw new FormatException();
			if (!string.IsNullOrWhiteSpace(line))
				shapes.Add(factory.Load(line, reader));
		}

		var allShapes = shapes.SelectMany(GetShapeAndChildren).ToArray();
		List<(Shape Source, Shape Target)> arrows = [];

		while (reader.ReadLine() is { } line)
		{
			if (string.IsNullOrWhiteSpace(line))
				continue;

			var parts = line.Split(';');
			if (parts.Length != 2 || !line.StartsWith("Arrow|", StringComparison.OrdinalIgnoreCase))
				throw new FormatException();

			var source = allShapes.ElementAt(int.Parse(parts[0][6..]));
			var target = allShapes.ElementAt(int.Parse(parts[1]));

			arrows.Add((source, target));
		}

		foreach (var (source, target) in arrows)
			Connect(source, target);

		ReplaceAll(shapes);
	}

	private event Action<Shape, List<Shape>>? Moving;
	public event Action? ListChanged;

	public Shape? HitTest(Point point) => _items.AsEnumerable().Reverse().FirstOrDefault(x => x.HitTest(point));
}