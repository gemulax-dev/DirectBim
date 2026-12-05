using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DirectBim
{
    /// <summary>Panneau de propriétés dans le style de celui de Revit : en-tête avec le genre et la liste des éléments, sections repliables, lignes en lecture seule grisées, bouton Appliquer.</summary>
    public class Proprietes : Border
    {
        public event Action<int> Choisi;
        static readonly HashSet<string> Repliees = new HashSet<string> { "Édition en bloc" };
        static readonly HashSet<string> Favoris = ChargerFavoris();
        Action _redessiner;

        static string FichierFavoris() { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "favoris.json"); }
        static HashSet<string> ChargerFavoris()
        {
            try { if (System.IO.File.Exists(FichierFavoris())) return new HashSet<string>(System.Text.Json.JsonSerializer.Deserialize<List<string>>(System.IO.File.ReadAllText(FichierFavoris())) ?? new List<string>()); } catch { }
            return new HashSet<string>();
        }
        static void EnregistrerFavoris()
        {
            try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FichierFavoris())); System.IO.File.WriteAllText(FichierFavoris(), System.Text.Json.JsonSerializer.Serialize(Favoris.OrderBy(x => x).ToList())); } catch { }
        }
        static readonly Brush Fond = new SolidColorBrush(Color.FromRgb(58, 62, 70));
        static readonly Brush FondSection = new SolidColorBrush(Color.FromRgb(34, 37, 43));
        static readonly Brush Texte = new SolidColorBrush(Color.FromRgb(228, 230, 235));
        static readonly Brush Grise = new SolidColorBrush(Color.FromRgb(135, 140, 150));
        static readonly Brush FondChamp = new SolidColorBrush(Color.FromRgb(46, 50, 57));

        readonly StackPanel _corps = new StackPanel();
        readonly TextBlock _icone = new TextBlock { FontSize = 34, FontFamily = new FontFamily("Segoe UI Emoji"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 6, 10, 6) };
        readonly TextBlock _genre = new TextBlock { Foreground = Texte, FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
        readonly ComboBox _freres = new ComboBox { Margin = new Thickness(8, 0, 8, 8) };
        readonly Button _action = new Button { Margin = new Thickness(8, 0, 8, 8), Padding = new Thickness(8, 4, 8, 4), Visibility = Visibility.Collapsed };
        readonly Button _appliquer = new Button { Content = "Appliquer", Margin = new Thickness(8), Padding = new Thickness(14, 3, 14, 3), HorizontalAlignment = HorizontalAlignment.Right };
        readonly List<Tuple<Ligne, Func<string>>> _champs = new List<Tuple<Ligne, Func<string>>>();
        Action _apres;
        RoutedEventHandler _clicAction;
        bool _maj;

        public Proprietes()
        {
            Background = Fond;
            var racine = new DockPanel();
            var entete = new StackPanel();
            var haut = new StackPanel { Orientation = Orientation.Horizontal, Background = FondSection };
            haut.Children.Add(_icone); haut.Children.Add(_genre);
            entete.Children.Add(new TextBlock { Text = "Propriétés", Foreground = Texte, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 6, 8, 4) });
            entete.Children.Add(haut);
            entete.Children.Add(new Border { Height = 6 });
            entete.Children.Add(_freres);
            entete.Children.Add(_action);
            DockPanel.SetDock(entete, Dock.Top);
            DockPanel.SetDock(_appliquer, Dock.Bottom);
            racine.Children.Add(entete);
            racine.Children.Add(_appliquer);
            racine.Children.Add(new ScrollViewer { Content = _corps, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Child = racine;
            _freres.SelectionChanged += (s, e) => { if (!_maj && _freres.SelectedIndex >= 0 && Choisi != null) Choisi(_freres.SelectedIndex); };
            _appliquer.Click += (s, e) => Appliquer();
            Vider();
        }

        public void Vider()
        {
            _maj = true;
            _icone.Text = "▫"; _genre.Text = "Aucune sélection";
            _freres.Items.Clear(); _freres.Visibility = Visibility.Collapsed;
            _action.Visibility = Visibility.Collapsed;
            _corps.Children.Clear(); _champs.Clear();
            _appliquer.IsEnabled = false;
            _maj = false;
        }

        public void Afficher(string icone, string genre, IList<string> freres, int indice, List<Ligne> lignes, Action apres, string actionTexte = null, Action action = null)
        {
            _redessiner = () => Afficher(icone, genre, freres, indice, lignes, apres, actionTexte, action);
            // paramètres favoris : épinglés en haut, par catégorie d'objet
            Func<Ligne, bool> estFavori = l => l.CleFav.Length > 0 && Favoris.Contains(l.CleFav);
            lignes = lignes.Where(estFavori).Select(l => new Ligne { Section = "★ Favoris", Titre = l.Titre, Valeur = l.Valeur, Choix = l.Choix, Lecture = l.Lecture, Multi = l.Multi, Appliquer = l.Appliquer, CleFav = l.CleFav })
                .Concat(lignes.Where(l => !estFavori(l))).ToList();
            _maj = true;
            _action.Visibility = actionTexte == null ? Visibility.Collapsed : Visibility.Visible;
            _action.Content = actionTexte;
            if (_clicAction != null) _action.Click -= _clicAction;
            _clicAction = action == null ? null : (RoutedEventHandler)((s, e) => action());
            if (_clicAction != null) _action.Click += _clicAction;
            _apres = apres;
            _icone.Text = icone; _genre.Text = genre;
            _freres.Items.Clear();
            foreach (string f in freres) _freres.Items.Add(f);
            _freres.SelectedIndex = indice;
            _freres.Visibility = freres.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _corps.Children.Clear(); _champs.Clear();
            foreach (var groupe in lignes.GroupBy(l => l.Section))
            {
                string titre = groupe.Key;
                var rangees = new StackPanel();
                rangees.Visibility = Repliees.Contains(titre) ? Visibility.Collapsed : Visibility.Visible;
                var chevron = new TextBlock { Text = Repliees.Contains(titre) ? "⌄" : "⌃", Foreground = Texte, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
                var tete = new Grid { Background = FondSection, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 0) };
                tete.Children.Add(new TextBlock { Text = titre, Foreground = Texte, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 3, 8, 3) });
                tete.Children.Add(chevron);
                tete.MouseLeftButtonUp += (s, e) =>
                {
                    bool replier = rangees.Visibility == Visibility.Visible;
                    rangees.Visibility = replier ? Visibility.Collapsed : Visibility.Visible;
                    chevron.Text = replier ? "⌄" : "⌃";
                    if (replier) Repliees.Add(titre); else Repliees.Remove(titre);
                };
                _corps.Children.Add(tete);
                _corps.Children.Add(rangees);
                foreach (Ligne l in groupe) rangees.Children.Add(Rangee(l));
            }
            _appliquer.IsEnabled = _champs.Count > 0;
            _maj = false;
        }

        UIElement Rangee(Ligne l)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            var t = new TextBlock { Text = l.Titre, Foreground = l.Lecture ? Grise : Texte, Margin = new Thickness(l.CleFav.Length > 0 ? 24 : 8, 2, 6, 2), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0); g.Children.Add(t);
            if (l.CleFav.Length > 0)
            {
                bool fav = Favoris.Contains(l.CleFav);
                var etoile = new TextBlock { Text = fav ? "★" : "☆", Foreground = fav ? new SolidColorBrush(Color.FromRgb(0xF0, 0x00, 0x20)) : Grise, FontSize = 13, Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = fav ? "Retirer des favoris" : "Épingler en haut" };
                etoile.MouseLeftButtonUp += (s, e) =>
                {
                    Appliquer();
                    if (!Favoris.Remove(l.CleFav)) Favoris.Add(l.CleFav);
                    EnregistrerFavoris();
                    if (_redessiner != null) _redessiner();
                };
                Grid.SetColumn(etoile, 0); g.Children.Add(etoile);
            }
            FrameworkElement champ;
            Func<string> lire;
            if (l.Lecture)
            {
                var tb = new TextBlock { Text = l.Valeur, Foreground = Grise, Margin = new Thickness(4, 2, 8, 2), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                champ = tb; lire = () => l.Valeur;
            }
            else if (l.Choix != null)
            {
                var cb = new ComboBox { Margin = new Thickness(2, 0, 8, 0) };
                foreach (string c in l.Choix) cb.Items.Add(c);
                if (!cb.Items.Contains(l.Valeur)) cb.Items.Add(l.Valeur);
                cb.SelectedItem = l.Valeur;
                champ = cb; lire = () => Convert.ToString(cb.SelectedItem) ?? "";
            }
            else
            {
                var tb = new TextBox { Text = l.Valeur, Margin = new Thickness(2, 0, 8, 0), Background = FondChamp, Foreground = Texte, BorderBrush = FondSection, CaretBrush = Texte };
                if (l.Multi) { tb.AcceptsReturn = true; tb.Height = 64; tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; tb.TextWrapping = TextWrapping.Wrap; }
                else tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Appliquer(); };
                champ = tb; lire = () => tb.Text;
            }
            Grid.SetColumn(champ, 1); g.Children.Add(champ);
            if (!l.Lecture) _champs.Add(Tuple.Create(l, lire));
            return g;
        }

        void Appliquer()
        {
            bool change = false;
            foreach (var c in _champs)
            {
                string v = c.Item2();
                if (v != c.Item1.Valeur && c.Item1.Appliquer != null) { c.Item1.Appliquer(v); change = true; }
            }
            if (change && _apres != null) _apres();
        }
    }
}
