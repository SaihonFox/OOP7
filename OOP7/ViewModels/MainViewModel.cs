using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using OOP7.Models;
using OOP7.Models.Shapes;
using OOP7.Views;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace OOP7.ViewModels;

public partial class MainViewModel : ViewModelBase
{
	private readonly ShapeStorage _storage = new ShapeStorage();
	private readonly ShapeFactory _shapeFactory = new CanvasShapeFactory();

	MainWindow View = default!;

	public IReadOnlyList<Shape> Items => _storage.Items;
	public IReadOnlyList<ShapeArrow> Arrows => _storage.Arrows;
	public IReadOnlyList<Shape> SelectedItems => _storage.SelectedItems;
	public string SelectedItemsText => $"{SelectedItems.Count}/{Items.Count}";
	private Shape? SelectedItem => SelectedItems is [var shape] ? shape : null;

	public string SelectedItemPos => SelectedItem switch
	{
		GroupShape group => $"X: {group.Bounds.X} Y: {group.Bounds.Y}",
		Shape shape => $"X: {shape.X} Y: {shape.Y}",
		_ => ""
	};
	public string SelectedItemSize => SelectedItem switch
	{
		GroupShape group => $"Width: {group.Bounds.Width} Height: {group.Bounds.Height}",
		Shape shape => $"Width: {shape.Width} Height: {shape.Height}",
		_ => ""
	};
	

	public MainViewModel()
	{
		_storage.ListChanged += () =>
		{
			_arrowSource = null;
			Update();
		};
	}

	public void SetView(MainWindow view) => View = view;

	public void SelectFromTree(IEnumerable<Shape> selected, Shape? added)
	{
		// В режиме стрелки новый узел задаёт её конец. В обычном режиме переносим всё выделение.
		if (IsArrow && added != null)
		{
			PickArrowEndpoint(added);
			return;
		}

		_storage.Select(selected);
		Update();
	}

	[RelayCommand]
	void ClearCanvas() => _storage.Clear();

	[RelayCommand]
	void SelectAll()
	{
		_storage.Select(Items);
		Update();
	}

	[RelayCommand]
	void GroupSelected()
	{
		var selected = _storage.SelectedRoots;
		if (selected.Count < 2)
			return;

		List<Shape> shapes = [..Items];
		shapes.RemoveAll(shape => selected.Contains(shape));
		_storage.UnselectAll();
		shapes.Add(new GroupShape(selected) { IsSelected = true });
		_storage.ReplaceAll(shapes);
	}

	[RelayCommand]
	void UngroupSelected()
	{
		List<Shape> shapes = [..Items];
		var selected = _storage.SelectedRoots;
		// Запоминаем детей каждой распущенной группы для переноса её стрелок.
		Dictionary<Shape, IReadOnlyList<Shape>> dissolved = [];
		for (int i = shapes.Count - 1; i >= 0; i--)
		{
			if (shapes[i] is not GroupShape group || !selected.Contains(group))
				continue;

			foreach (var shape in group.Children)
				shape.IsSelected = true;

			shapes.RemoveAt(i);
			shapes.InsertRange(i, group.Children);
			dissolved.Add(group, group.Children);
		}

		if (dissolved.Count > 0)
			_storage.ReplaceAll(shapes, dissolved);
	}


	private static readonly FilePickerFileType OOPFileType = new("OOP") { Patterns = ["*.oop"] };

	[RelayCommand]
	async Task Save()
	{
		try
		{
			var saveFile = await View.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
			{
				DefaultExtension = "oop",
				SuggestedFileName = "shapes.oop",
				SuggestedFileType = OOPFileType,
				FileTypeChoices = [OOPFileType]
			});
			if (saveFile == null)
				return;

			await using var sw = new StreamWriter(await saveFile.OpenWriteAsync());
			await _storage.Save(sw);
		}
		catch {}
	}

	[RelayCommand]
	async Task Load()
	{
		try
		{
			var openFile = await View.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
			{
				AllowMultiple = false,
				FileTypeFilter = [OOPFileType]
			});
			if (openFile.Count == 0)
				return;

			using var sr = new StreamReader(await openFile[0].OpenReadAsync());
			_storage.Load(sr, _shapeFactory);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or OverflowException) {}
	}

	void Update()
	{
		// Обновляем привязанные подписи. Холст и дерево получают изменение через CanvasUpdate ниже.
		OnPropertyChanged(nameof(SelectedItemsText));
		OnPropertyChanged(nameof(SelectedItemPos));
		OnPropertyChanged(nameof(SelectedItemSize));

		CanvasUpdate?.Invoke(this, EventArgs.Empty);
	}

	Size _canvasSize;
	public void SetCanvasSize(Size size)
	{
		_canvasSize = size;

		foreach (var shape in _storage.Items)
			shape.Move(0, 0, _canvasSize);
	}

	void MoveSelected(int dx, int dy)
	{
		_storage.MoveSelected(dx, dy, _canvasSize);
		Update();
	}

	void ResizeSelected(int dWidth, int dHeight)
	{
		_storage.ResizeSelected(dWidth, dHeight, _canvasSize);
		Update();
	}

	[ObservableProperty]
	private Color _defaultColorFill = Colors.Yellow;
	[ObservableProperty]
	private Color _defaultColorBorder = Colors.LimeGreen;

	[RelayCommand]
	void ChangeColorSelected(string color)
	{
		var colors = color.Split(";");
		var fill = SolidColorBrush.Parse(colors[0]);
		var border = SolidColorBrush.Parse(colors[1]);
		foreach (var shape in SelectedItems)
			shape.SetColors(fill, border);
		Update();
	}

	Point? _pointer;
	Shape? _arrowSource;

	private void PickArrowEndpoint(Shape? shape)
	{
		// Повторный выбор источника оставляет выбор цели открытым.
		if (shape != null && shape == _arrowSource)
			return;

		// Первый объект становится источником. Клик по пустому месту сбрасывает источник.
		if (shape == null || _arrowSource == null)
			_arrowSource = shape;
		else
		{
			_storage.AddArrow(_arrowSource, shape);
			_arrowSource = null;
		}

		// Один вызов Select обновляет выделение для обоих этапов создания связи и для отмены.
		_storage.Select(shape == null ? [] : [shape]);
		Update();
	}

	public void PointerPress(Point point, bool ctrlPress = false)
	{
		if (IsArrow)
		{
			PickArrowEndpoint(_storage.HitTest(point));
			return;
		}

		_pointer = point;
		if(ActiveChoose != EChoose.Choose)
		{
			_storage.UnselectAll();
			// AddShape добавляет объект в хранилище, а ListChanged вызывает Update.
			AddShape(point);
			return;
		}

		Shape? shapeHit = _storage.HitTest(point);
		if (!ctrlPress)
			_storage.UnselectAll();

		shapeHit?.IsSelected = ctrlPress ? !shapeHit.IsSelected : true;
		Update();
	}

	public void PointerMove(Point point)
	{
		if (_pointer == null)
			return;

		int dx = (int)(point.X - _pointer.Value.X);
		int dy = (int)(point.Y - _pointer.Value.Y);
		// Запоминаем текущую точку и передаём сдвиг в тот же метод, что и при нажатии стрелки.
		_pointer = point;
		MoveSelected(dx, dy);
	}

	public void PointerRelease()
	{
		_pointer = null;
	}

	void AddShape(Point point)
	{
		int width = 40, height = 40;
		int x = (int)Math.Clamp(point.X - 40 / 2, 0, Math.Max(0, _canvasSize.Width - width));
		int y = (int)Math.Clamp(point.Y - height / 2, 0, Math.Max(0, _canvasSize.Height - height));
		Shape shape = ActiveChoose switch
		{
			EChoose.Circle => new CircleShape(x, y, width, height, new SolidColorBrush(DefaultColorFill), new SolidColorBrush(DefaultColorBorder)),
			EChoose.Ellipse => new EllipseShape(x, y, 60, height, new SolidColorBrush(DefaultColorFill), new SolidColorBrush(DefaultColorBorder)),
			EChoose.Square => new SquareShape(x, y, width, height, new SolidColorBrush(DefaultColorFill), new SolidColorBrush(DefaultColorBorder)),
			EChoose.Rectangle => new RectangleShape(x, y, 60, height, new SolidColorBrush(DefaultColorFill), new SolidColorBrush(DefaultColorBorder)),
			EChoose.Line => new LineShape((int)Math.Clamp(point.X - 60 / 2, 0, Math.Max(0, _canvasSize.Width - 60)), (int)Math.Clamp(point.Y - 1 / 2, 0, Math.Max(0, _canvasSize.Height - height)), 60, new SolidColorBrush(DefaultColorBorder)),
			_ => throw new NotImplementedException(),
		};
		_storage.Add(shape);
	}

	public void HandleKey(Key key, bool shift)
	{
		if (key == Key.Delete)
		{
			_storage.RemoveSelected();
			return;
		}

		(int dx, int dy) = key switch
		{
			Key.Right => (5, 0),
			Key.Left => (-5, 0),
			Key.Up => (0, -5),
			Key.Down => (0, 5),
			_ => (0, 0)
		};

		if (dx == 0 && dy == 0)
			return;

		if (shift)
			ResizeSelected(dx, dy);
		else
			MoveSelected(dx, dy);
	}

	public event EventHandler? CanvasUpdate;



	[ObservableProperty]
	EChoose _activeChoose = EChoose.Choose;
	public enum EChoose
	{
		Choose,
		Circle, Ellipse,
		Square, Rectangle,
		Line, Arrow
	}

	public bool IsChoose => ActiveChoose == EChoose.Choose;
	public bool IsCircle => ActiveChoose == EChoose.Circle;
	public bool IsEllipse => ActiveChoose == EChoose.Ellipse;
	public bool IsSquare => ActiveChoose == EChoose.Square;
	public bool IsRectangle => ActiveChoose == EChoose.Rectangle;
	public bool IsLine => ActiveChoose == EChoose.Line;
	public bool IsArrow => ActiveChoose == EChoose.Arrow;

	[RelayCommand]
	private void ChooseTool(string toolName)
	{
		if (Enum.TryParse<EChoose>(toolName, true, out var tool))
		{
			_arrowSource = null;
			_pointer = null;
			ActiveChoose = tool;
		}
	}
}