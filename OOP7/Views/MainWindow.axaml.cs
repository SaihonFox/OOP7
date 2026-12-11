using Avalonia.Controls;
using Avalonia.Input;

using OOP7.Models;
using OOP7.ViewModels;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace OOP7.Views;

public partial class MainWindow : Window
{
	MainViewModel ViewModel => (MainViewModel)DataContext!;
	public MainWindow()
	{
		InitializeComponent();
		ShapeTree.SelectionChanged += ShapeTree_SelectionChanged;

		Loaded += (_, _) =>
		{
			ViewModel.SetView(this);
			ViewModel.CanvasUpdate += SyncTreeSelection;
			SyncTreeSelection(this, EventArgs.Empty);
		};
		Unloaded += (_, _) => ViewModel.CanvasUpdate -= SyncTreeSelection;
		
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

	void SyncTreeSelection(object? sender, EventArgs e)
	{
		var items = ViewModel.Items;
		var selected = ViewModel.SelectedItems;
		bool sameItems = ShapeTree.Items.Cast<Shape>().SequenceEqual(items);
		if (sameItems && ShapeTree.SelectedItems!.Cast<Shape>().ToHashSet().SetEquals(selected))
			return;

		// Обновляем узлы и выделение после ListChanged, временно сняв обратный обработчик.
		ShapeTree.SelectionChanged -= ShapeTree_SelectionChanged;
		try
		{
			if (!sameItems)
			{
				// Снимаем выделение со старых узлов до их удаления и затем восстанавливаем из модели.
				ShapeTree.SelectedItems!.Clear();
				SyncTreeItems(items);
			}
			ShapeTree.SelectedItems = new ObservableCollection<Shape>(selected);
		}
		finally
		{
			ShapeTree.SelectionChanged += ShapeTree_SelectionChanged;
		}
	}

	private void SyncTreeItems(IReadOnlyList<Shape> items)
	{
		var treeItems = ShapeTree.Items;
		var current = items.ToHashSet();
		for (int i = treeItems.Count - 1; i >= 0; i--)
			if (!current.Contains((Shape)treeItems[i]!))
				treeItems.RemoveAt(i);

		// Сохраняем существующие узлы на своих местах, чтобы не закрывать раскрытые группы.
		for (int i = 0; i < items.Count; i++)
		{
			var shape = items[i];
			int index = treeItems.IndexOf(shape);
			if (index == i)
				continue;
			if (index >= 0)
				treeItems.RemoveAt(index);
			treeItems.Insert(i, shape);
		}
	}

	void ShapeTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (DataContext is not MainViewModel vm)
			return;

		// Передаём всё выделение и последний добавленный узел для инструмента «Стрелка».
		vm.SelectFromTree(ShapeTree.SelectedItems.Cast<Shape>(), e.AddedItems.OfType<Shape>().LastOrDefault());
	}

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