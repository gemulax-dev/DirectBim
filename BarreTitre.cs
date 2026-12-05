using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace DirectBim
{
    /// <summary>Barre de titre aux couleurs de DirectBIM (noir, rouge, blanc). Le reste de la fenêtre reste blanc.</summary>
    public partial class Fenetre
    {
        // charte graphique DirectBIM
        static readonly Brush Noir = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0D));
        static readonly Brush Gris = new SolidColorBrush(Color.FromRgb(0xCF, 0xCF, 0xD4));   // gris technique clair
        static readonly Brush Rouge = new SolidColorBrush(Color.FromRgb(0xF0, 0x00, 0x20));
        const double HauteurBarre = 44;
        Border _habillage;

        static BitmapImage Ressource(string nom)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom))
            {
                if (s == null) return null;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
                return b;
            }
        }

        Button BoutonFenetre(string glyphe, Brush survol, RoutedEventHandler clic)
        {
            var t = new TextBlock { Text = glyphe, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Noir, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var fond = new Border { Background = Brushes.Transparent, Width = 46, Child = t };
            var b = new Button { Content = fond, Template = null, Cursor = Cursors.Arrow, Focusable = false };
            b.Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            fond.MouseEnter += (s, e) => fond.Background = survol;
            fond.MouseLeave += (s, e) => fond.Background = Brushes.Transparent;
            b.Click += clic;
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        /// <summary>Remplace la barre de titre Windows par la nôtre et renvoie la barre à poser tout en haut.</summary>
        Border ConstruireBarreTitre()
        {
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = HauteurBarre, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            BitmapImage logo = Ressource("logo.png");
            var ico = Ressource("icone.png");
            if (ico != null) Icon = ico;

            var barre = new Grid { Height = HauteurBarre };
            barre.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barre.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barre.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (logo != null)
            {
                var img = new Image { Source = logo, Height = 36, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                Grid.SetColumn(img, 0); barre.Children.Add(img);
            }
            var titre = new TextBlock { Foreground = Noir, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            titre.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Title") { Source = this });
            Grid.SetColumn(titre, 1); barre.Children.Add(titre);

            var survolGris = new SolidColorBrush(Color.FromRgb(0xB8, 0xB8, 0xBF));
            var boutons = new StackPanel { Orientation = Orientation.Horizontal };
            var btnMax = BoutonFenetre("", survolGris, (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            boutons.Children.Add(BoutonFenetre("", survolGris, (s, e) => WindowState = WindowState.Minimized));
            boutons.Children.Add(btnMax);
            boutons.Children.Add(BoutonFenetre("", Rouge, (s, e) => Close()));
            Grid.SetColumn(boutons, 2); barre.Children.Add(boutons);

            // plein écran : une fenêtre sans bordure déborde de l'écran du épaisseur des bords de redimensionnement
            EventHandler majEtat = (s, e) =>
            {
                bool max = WindowState == WindowState.Maximized;
                if (_habillage != null) _habillage.Margin = max ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 1) : new Thickness(0);
                ((TextBlock)((Border)btnMax.Content).Child).Text = max ? "" : "";
            };

            StateChanged += majEtat;
            Loaded += (s, e) => majEtat(s, e);
            var fond = new Border { Background = Gris, Child = barre, BorderBrush = Rouge, BorderThickness = new Thickness(0, 0, 0, 2) };
            return fond;
        }
    }
}
