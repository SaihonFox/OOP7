using Avalonia.Controls;

namespace OOP7.Views;

public partial class TestWindow : Window
{
	public int I { get; set; }

	public TestWindow()
	{
		InitializeComponent();

		Content = I.ToString();
	}
}