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
	private IEnumerable<Shape> AllShapes => _items.SelectMany(GetShapeAndChildren);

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
		RemoveMissingArrows();
		ListChanged?.Invoke();
	}

	public void MoveSelected(int dx, int dy, Size area)
	{
		var moving = SelectedRoots.ToList();
		if (moving.Count == 0 || (dx == 0 && dy == 0))
			return;

		bool hasLinks = false;

		void AddToMovingList(Shape target)
		{
			hasLinks = true;

			// Если цель внутри группы, перемещаем всю внешнюю группу.
			foreach (var root in _items)
			{
				if (!GetShapeAndChildren(root).Contains(target))
					continue;

				// При цикле фигура уже есть в списке и второй раз не добавится.
				if (!moving.Contains(root))
					moving.Add(root);
				return;
			}
		}

		for (int i = 0; i < moving.Count; i++)
			foreach (var shape in GetShapeAndChildren(moving[i]))
				shape.NotifyMoving(AddToMovingList);

		if (!hasLinks)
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

	public void ReplaceAll(IReadOnlyList<Shape> shapes, IReadOnlyDictionary<Shape, IReadOnlyList<Shape>>? dissolved = null)
	{
		if (dissolved != null)
			ReconnectArrows(dissolved);

		if (shapes != _items)
		{
			_items.Clear();
			_items.AddRange(shapes);
		}

		RemoveMissingArrows();
		ListChanged?.Invoke();
	}

	public void AddArrow(Shape source, Shape target)
	{
		var shapes = AllShapes.ToHashSet();
		if (shapes.Contains(source) && shapes.Contains(target))
			Connect(source, target);
	}

	private void Connect(Shape source, Shape target)
	{
		if (source == target || _arrows.Any(arrow => arrow.Source == source && arrow.Target == target))
			return;

		var arrow = new ShapeArrow(source, target);
		_arrows.Add(arrow);
		arrow.Subscribe();
	}

	private void RemoveArrow(ShapeArrow arrow)
	{
		arrow.Unsubscribe();
		_arrows.Remove(arrow);
	}

	private void ReconnectArrows(IReadOnlyDictionary<Shape, IReadOnlyList<Shape>> dissolved)
	{
		// Для распущенной группы берём её непосредственных детей. Если распущены оба конца,
		// создаём связи между каждой парой детей, сохраняя исходное направление.
		foreach (var arrow in _arrows.ToArray())
		{
			if (!dissolved.ContainsKey(arrow.Source) && !dissolved.ContainsKey(arrow.Target))
				continue;

			RemoveArrow(arrow);
			foreach (var source in dissolved.GetValueOrDefault(arrow.Source) ?? [arrow.Source])
				foreach (var target in dissolved.GetValueOrDefault(arrow.Target) ?? [arrow.Target])
					Connect(source, target);
		}
	}

	private void RemoveMissingArrows()
	{
		var shapes = AllShapes.ToHashSet();
		foreach (var arrow in _arrows.ToArray())
			if (!shapes.Contains(arrow.Source) || !shapes.Contains(arrow.Target))
				RemoveArrow(arrow);
	}

	public async Task Save(TextWriter writer)
	{
		using var content = new StringWriter(CultureInfo.InvariantCulture) { NewLine = writer.NewLine };
		content.WriteLine(Count);

		int groupNumber = 0;
		foreach (var shape in _items)
			shape.Save(content, ref groupNumber);

		Dictionary<Shape, int> indexes = [];
		foreach (var shape in AllShapes)
			indexes.Add(shape, indexes.Count);

		foreach (var arrow in _arrows)
			content.WriteLine($"Arrow|{indexes[arrow.Source]};{indexes[arrow.Target]}");

		await writer.WriteAsync(content.ToString());
	}

	public void Load(TextReader reader, ShapeFactory factory)
	{
		List<Shape> shapes = [];
		// Сначала читаем только номера концов. Объекты и подписки создаются после чтения файла.
		List<(int Source, int Target)> arrows = [];
		var line = reader.ReadLine();
		if (int.TryParse(line, out _))
			line = reader.ReadLine();

		while (line != null)
		{
			if (line.StartsWith("Arrow|", StringComparison.OrdinalIgnoreCase))
			{
				var ends = line[6..].Split(';');
				if (ends.Length != 2 || !int.TryParse(ends[0], out int source) || !int.TryParse(ends[1], out int target))
					throw new FormatException();
				arrows.Add((source, target));
			}
			else if (!string.IsNullOrWhiteSpace(line))
				shapes.Add(factory.Load(line, reader));

			line = reader.ReadLine();
		}

		var nodes = shapes.SelectMany(GetShapeAndChildren).ToArray();
		if (arrows.Any(arrow => (uint)arrow.Source >= (uint)nodes.Length ||
			(uint)arrow.Target >= (uint)nodes.Length || arrow.Source == arrow.Target))
			throw new FormatException();

		foreach (var (source, target) in arrows)
			Connect(nodes[source], nodes[target]);
		ReplaceAll(shapes);
	}

	public event Action? ListChanged;

	public Shape? HitTest(Point point) => _items.AsEnumerable().Reverse().FirstOrDefault(x => x.HitTest(point));
}