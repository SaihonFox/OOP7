using Avalonia.Controls;
using Avalonia.Input;

using OOP7.Models;
using OOP7.ViewModels;

using System;
using System.Linq;

namespace OOP7.Views;

public partial class MainWindow : Window
{
	MainViewModel ViewModel => (MainViewModel)DataContext!;
	public MainWindow()
	{
		InitializeComponent();
		ShapeTree.SelectionChanged += UpdateCanvasSelection;

		Loaded += (_, _) =>
		{
			ViewModel.SetView(this);
			ViewModel.CanvasUpdate += UpdateTreeSelection;
			UpdateTreeSelection(this, EventArgs.Empty);
		};
		Unloaded += (_, _) => ViewModel.CanvasUpdate -= UpdateTreeSelection;

		Opened += (_, _) =>
		{
			Canvas.Focus();
			ViewModel.SetCanvasSize(Canvas.Bounds.Size);
		};
		SizeChanged += (_, _) =>
		{
			ViewModel.SetCanvasSize(Canvas.Bounds.Size);
		};
	}

	void UpdateTreeSelection(object? sender, EventArgs e)
	{
		var items = ViewModel.Items;
		var selected = ViewModel.SelectedItems;
		bool sameItems = ShapeTree.Items.Cast<Shape>().SequenceEqual(items);
		if (sameItems && ShapeTree.SelectedItems!.Cast<Shape>().ToHashSet().SetEquals(selected))
			return;

		ShapeTree.SelectionChanged -= UpdateCanvasSelection;

		ShapeTree.SelectedItems!.Clear();
		if (!sameItems)
		{
			ShapeTree.Items.Clear();

			foreach (var shape in items)
				ShapeTree.Items.Add(shape);
		}

		foreach (var shape in selected)
			ShapeTree.SelectedItems.Add(shape);

		ShapeTree.SelectionChanged += UpdateCanvasSelection;
	}

	void UpdateCanvasSelection(object? sender, SelectionChangedEventArgs e) =>
		ViewModel?.SelectFromTree(ShapeTree.SelectedItems.Cast<Shape>());

	void Window_KeyDown(object? sender, KeyEventArgs e)
	{
		if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.A)
		{
			ViewModel.SelectAllCommand.Execute(null);
			e.Handled = true;
			return;
		}

		ViewModel.HandleKey(e.Key, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
		e.Handled = true;
	}
}