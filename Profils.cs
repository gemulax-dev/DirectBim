using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DirectBim
{
    /// <summary>Premier écran : choisir son utilisateur (icône + pseudo) ou en créer un, hors ligne ou en ligne.</summary>
    public class FenetreProfils : Window
    {
        public Profil Choisi;
        readonly List<Profil> _profils = Profil.Charger();
        readonly WrapPanel _cartes = new WrapPanel { Margin = new Thickness(12) };

        public FenetreProfils()
        {
            Title = "DirectBIM : qui es-tu ?";
            Width = 720; Height = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(245, 246, 250));
            var racine = new DockPanel();
            var titre = new TextBlock { Text = "Qui es-tu ?", FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(18, 14, 18, 0) };
            DockPanel.SetDock(titre, Dock.Top);
            var sous = new TextBlock { Text = "Chacun a son icône, son pseudo et son curseur, visible en direct par les autres.", Foreground = Brushes.Gray, Margin = new Thickness(18, 2, 18, 0) };
            DockPanel.SetDock(sous, Dock.Top);
            var nouveau = new Button { Content = "+ Nouveau profil", Margin = new Thickness(18), Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Left };
            DockPanel.SetDock(nouveau, Dock.Bottom);
            nouveau.Click += (s, e) =>
            {
                var d = new FenetreNouveauProfil { Owner = this };
                if (d.ShowDialog() == true) { _profils.Add(d.Resultat); Profil.Enregistrer(_profils); Afficher(); }
            };
            racine.Children.Add(titre); racine.Children.Add(sous); racine.Children.Add(nouveau);
            racine.Children.Add(new ScrollViewer { Content = _cartes, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = racine;
            Afficher();
        }

        void Afficher()
        {
            _cartes.Children.Clear();
            foreach (Profil p in _profils)
            {
                Profil profil = p;
                Color c;
                try { c = (Color)ColorConverter.ConvertFromString(p.Couleur); } catch { c = Colors.Gray; }
                var pile = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                pile.Children.Add(new TextBlock { Text = p.Icone, FontSize = 46, FontFamily = new FontFamily("Segoe UI Emoji"), HorizontalAlignment = HorizontalAlignment.Center });
                pile.Children.Add(new TextBlock { Text = p.Pseudo, FontSize = 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                pile.Children.Add(new TextBlock { Text = p.EnLigne ? "🌐 en ligne" : "💻 hors ligne", FontSize = 11, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = new FontFamily("Segoe UI, Segoe UI Emoji") });
                var carte = new Border
                {
                    Width = 150, Height = 150, Margin = new Thickness(8), CornerRadius = new CornerRadius(14), Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(c), BorderThickness = new Thickness(3), Child = pile, Cursor = Cursors.Hand
                };
                carte.MouseLeftButtonUp += (s, e) => { Choisi = profil; DialogResult = true; };
                var menu = new ContextMenu();
                var sup = new MenuItem { Header = "Supprimer ce profil" };
                sup.Click += (s, e) =>
                {
                    if (MessageBox.Show("Supprimer le profil « " + profil.Pseudo + " » ?", "Profil", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                    _profils.Remove(profil); Profil.Enregistrer(_profils); Afficher();
                };
                menu.Items.Add(sup);
                carte.ContextMenu = menu;
                _cartes.Children.Add(carte);
            }
            if (_profils.Count == 0)
                _cartes.Children.Add(new TextBlock { Text = "Aucun profil pour l'instant : crée le tien.", Foreground = Brushes.Gray, Margin = new Thickness(10) });
        }
    }

    public class FenetreNouveauProfil : Window
    {
        public Profil Resultat;
        static readonly string[] Icones = { "🦊", "🐙", "🦄", "🐸", "🚀", "🔧", "⚡", "🦖", "🐼", "🐯", "🦉", "🐝", "🤖", "👷", "🔥", "🍕" };
        static readonly string[] Couleurs = { "#E91E63", "#00A99D", "#7B61FF", "#F59E0B", "#3B82F6", "#10B981", "#EF4444", "#8B5CF6" };
        readonly TextBox _pseudo = new TextBox { FontSize = 15, Margin = new Thickness(0, 2, 0, 10) };
        readonly TextBox _espace = new TextBox { Margin = new Thickness(0, 0, 6, 0) };
        readonly List<RadioButton> _ri = new List<RadioButton>(), _rc = new List<RadioButton>();
        readonly RadioButton _hors = new RadioButton { Content = "💻 Hors ligne (sur ce PC)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        readonly RadioButton _en = new RadioButton { Content = "🌐 En ligne (dossier partagé, par exemple OneDrive ou un serveur du bureau)", Margin = new Thickness(0, 2, 0, 2) };

        public FenetreNouveauProfil()
        {
            Title = "Nouveau profil";
            Width = 560; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var p = new StackPanel { Margin = new Thickness(18) };
            p.Children.Add(new TextBlock { Text = "Pseudo" });
            p.Children.Add(_pseudo);
            p.Children.Add(new TextBlock { Text = "Icône" });
            var wi = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            foreach (string i in Icones)
            {
                var r = new RadioButton { Content = new TextBlock { Text = i, FontSize = 26, FontFamily = new FontFamily("Segoe UI Emoji") }, GroupName = "icone", Margin = new Thickness(0, 0, 10, 6), Tag = i };
                _ri.Add(r); wi.Children.Add(r);
            }
            _ri[0].IsChecked = true;
            p.Children.Add(wi);
            p.Children.Add(new TextBlock { Text = "Couleur de ton curseur" });
            var wc = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            foreach (string c in Couleurs)
            {
                var r = new RadioButton { Content = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = (Brush)new BrushConverter().ConvertFromString(c) }, GroupName = "couleur", Margin = new Thickness(0, 0, 10, 6), Tag = c };
                _rc.Add(r); wc.Children.Add(r);
            }
            _rc[0].IsChecked = true;
            p.Children.Add(wc);
            p.Children.Add(_hors); p.Children.Add(_en);
            var ligne = new DockPanel { Margin = new Thickness(18, 4, 0, 0) };
            var parc = new Button { Content = "…", Width = 36 };
            DockPanel.SetDock(parc, Dock.Right);
            parc.Click += (s, e) => { var d = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier partagé de l'équipe" }; if (TestBoites.Dlg(d) == true) { _espace.Text = d.FolderName; _en.IsChecked = true; } };
            ligne.Children.Add(parc); ligne.Children.Add(_espace);
            p.Children.Add(ligne);
            p.Children.Add(new TextBlock { Text = "En ligne : tous ceux qui ont le même dossier partagé se voient, avec leurs curseurs, en direct. (Les comptes sur Internet viendront plus tard.)", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray, Margin = new Thickness(0, 8, 0, 12), FontSize = 11 });
            var ok = new Button { Content = "Créer", Padding = new Thickness(18, 5, 18, 5), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) =>
            {
                string pseudo = _pseudo.Text.Trim();
                if (pseudo.Length == 0) { MessageBox.Show("Choisis un pseudo.", "Profil"); return; }
                bool enLigne = _en.IsChecked == true;
                if (enLigne && (_espace.Text.Trim().Length == 0 || !System.IO.Directory.Exists(_espace.Text.Trim()))) { MessageBox.Show("Choisis le dossier partagé (il doit exister).", "Profil"); return; }
                Resultat = new Profil
                {
                    Pseudo = pseudo, EnLigne = enLigne, Espace = enLigne ? _espace.Text.Trim() : "",
                    Icone = Convert.ToString(_ri.First(x => x.IsChecked == true).Tag), Couleur = Convert.ToString(_rc.First(x => x.IsChecked == true).Tag)
                };
                DialogResult = true;
            };
            p.Children.Add(ok);
            Content = p;
        }
    }
}
