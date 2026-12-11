using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using OOP7.ViewModels;

using System;

namespace OOP7.Views;

public class MyCanvas : Control
{
	MainViewModel? viewModel;

	protected override void OnDataContextChanged(EventArgs e)
	{
		viewModel?.CanvasUpdate -= CanvasInvalidate;
		base.OnDataContextChanged(e);

		viewModel = (MainViewModel?)DataContext;
		viewModel?.CanvasUpdate += CanvasInvalidate;
		InvalidateVisual();
	}

	void CanvasInvalidate(object? sender, EventArgs e) => InvalidateVisual();

	public override void Render(DrawingContext context)
	{
		base.Render(context);
		context.DrawRectangle(Brushes.White, null, new Rect(Bounds.Size));

		foreach(var shape in viewModel?.Items ?? [])
			shape.Draw(context);

		// Помечаем центр цели каждой связи красным кружком поверх фигур.
		foreach (var arrow in viewModel?.Arrows ?? [])
			arrow.Draw(context);
	}

	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		base.OnPointerPressed(e);

		Focus();
		viewModel?.PointerPress(e.GetPosition(this), e.KeyModifiers.HasFlag(KeyModifiers.Control));
		e.Handled = true;
	}

	protected override void OnPointerMoved(PointerEventArgs e)
	{
		base.OnPointerMoved(e);

		viewModel?.PointerMove(e.GetPosition(this));
	}

	protected override void OnPointerReleased(PointerReleasedEventArgs e)
	{
		base.OnPointerReleased(e);
		viewModel?.PointerRelease();
	}
}