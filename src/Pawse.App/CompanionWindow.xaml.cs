using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Pawse.Core;

namespace Pawse.App;

public partial class CompanionWindow : Window
{
    public Companion Selected { get; private set; }

    public CompanionWindow(Companion current)
    {
        InitializeComponent();
        Selected = current;
        foreach (var pet in Enum.GetValues<Companion>())
        {
            var sitting = Companions.Sprite(pet, DogState.Sit);
            var happy = Companions.Sprite(pet, DogState.Happy);
            var icon = new Image { Width = 148, Height = 135, Source = sitting };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.NearestNeighbor);
            var card = new StackPanel();
            card.Children.Add(icon);
            card.Children.Add(new TextBlock
            {
                Text = pet.ToString(), TextAlignment = TextAlignment.Center,
                FontFamily = new FontFamily("Segoe Print"), FontWeight = FontWeights.Bold,
                FontSize = 21, Margin = new Thickness(0, 8, 0, 0)
            });
            var button = new Button { Content = card };
            System.Windows.Automation.AutomationProperties.SetName(button, pet.ToString());
            button.MouseEnter += (_, _) => icon.Source = happy;
            button.MouseLeave += (_, _) => icon.Source = sitting;
            button.Click += (_, _) => { Selected = pet; DialogResult = true; };
            Choices.Children.Add(button);
            if (pet == current) Loaded += (_, _) => button.Focus();
        }
    }
}
