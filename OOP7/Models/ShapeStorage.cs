using Avalonia;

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

	// Дерево выделяет конкретные узлы. Для перемещения и изменения размера берём верхнеуровневые
	// фигуры и группы, содержащие выделенные узлы, чтобы сохранять целостность вложенных групп.
	public IReadOnlyList<Shape> SelectedItems => [.._items.SelectMany(Descendants).Where(s => s.IsSelected)];
	public IReadOnlyList<Shape> SelectedRoots => [.._items.Where(root => Descendants(root).Any(s => s.IsSelected))];

	// Обход включает саму фигуру и затем её детей. Этот порядок также задаёт индексы в файле.
	private static IEnumerable<Shape> Descendants(Shape shape)
	{
		yield return shape;
		foreach (var child in shape.Children)
			foreach (var descendant in Descendants(child))
				yield return descendant;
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
		// Обновляем флаги по снимку выделения. Узлы, которых нет в наборе, теряют выделение.
		var selection = selected.ToHashSet();
		foreach (var shape in _items.SelectMany(Descendants))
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
		var selected = SelectedRoots;
		if (selected.Count == 0 || (dx == 0 && dy == 0))
			return;

		// Если стрелка указывает на вложенную фигуру, двигаться будет вся её верхняя группа.
		var owners = _items.SelectMany(root => Descendants(root).Select(shape => (shape, root))).ToDictionary(pair => pair.shape, pair => pair.root);
		// Начинаем с выбранных корней. В очереди ждут обработки объекты, чьи связи ещё не обошли.
		// В наборе moving остаются все найденные корни, чтобы каждый получил Offset один раз.
		var moving = selected.ToHashSet();
		var pending = new Queue<Shape>(selected);
		// linked отмечает, что хотя бы одна связь сработала и нужен общий сдвиг.
		bool linked = false;

		void FollowArrow(Shape target)
		{
			linked = true;
			// Каждый корневой объект попадает в очередь один раз, даже если стрелки образуют цикл.
			if (owners.TryGetValue(target, out var root) && moving.Add(root))
				pending.Enqueue(root);
		}

		// Уведомляем подписчиков корня и каждого ребёнка. Так учитываются связи изнутри группы.
		while (pending.TryDequeue(out var root))
			foreach (var shape in Descendants(root))
				shape.NotifyFollowers(FollowArrow);

		if (!linked)
		{
			// При обычном движении каждая выделенная фигура сама ограничивает свою позицию.
			foreach (var shape in selected)
				shape.Move(dx, dy, area);
			return;
		}

		// Для связанного движения вычисляем одно допустимое смещение по общим границам.
		// Offset применяет его к каждому корню, а группа передаёт его своим детям.
		var bounds = moving.Select(shape => shape.Bounds).Aggregate((a, b) => a.Union(b));
		int x = (int)Math.Clamp(bounds.X + dx, 0, Math.Max(0, area.Width - bounds.Width));
		int y = (int)Math.Clamp(bounds.Y + dy, 0, Math.Max(0, area.Height - bounds.Height));
		foreach (var shape in moving)
			shape.Offset(x - (int)bounds.X, y - (int)bounds.Y);
	}
	public void ResizeSelected(int dWidth, int dHeight, Size area)
	{
		// При выборе вложенного узла изменение размера применяется к его группе целиком.
		foreach (var shape in SelectedRoots)
			shape.ResizeBy(dWidth, dHeight, area);
	}

	public void ReplaceAll(IReadOnlyList<Shape> shapes,
		IReadOnlyDictionary<Shape, IReadOnlyList<Shape>>? dissolved = null)
	{
		var items = shapes.ToArray();
		if (dissolved != null)
			ReconnectArrows(dissolved);

		_items.Clear();
		_items.AddRange(items);
		RemoveMissingArrows();
		ListChanged?.Invoke();
	}

	public void AddArrow(Shape source, Shape target)
	{
		var shapes = _items.SelectMany(Descendants).ToHashSet();
		if (shapes.Contains(source) && shapes.Contains(target))
			Connect(source, target);
	}

	private void Connect(Shape source, Shape target)
	{
		// Пропускаем петлю и уже существующую стрелку в том же направлении.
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
		// Проверяем концы после изменения списка. Перенесённая в группу фигура всё ещё есть в дереве.
		var shapes = _items.SelectMany(Descendants).ToHashSet();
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

		// Нумеруем фигуры с нуля в порядке обхода дерева. Строки Arrow идут после фигур
		// и содержат два индекса, по которым при загрузке можно найти существующие объекты.
		var indices = _items.SelectMany(Descendants).Select((shape, index) => (shape, index)).ToDictionary(pair => pair.shape, pair => pair.index);
		foreach (var arrow in _arrows)
			content.WriteLine(FormattableString.Invariant($"Arrow|{indices[arrow.Source]};{indices[arrow.Target]}"));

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

		// Повторяем порядок обхода из Save и проверяем индексы до замены текущего рисунка.
		var nodes = shapes.SelectMany(Descendants).ToArray();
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