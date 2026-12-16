using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace DirectBim
{
    /// <summary>Ce que DirectBIM fait autrement que Revit : recherche unique, lentilles, commentaires épinglés, historique d'un objet, nomenclature vivante, dossiers par glisser-déposer.</summary>
    public partial class Fenetre
    {
        static readonly Brush Rec = new SolidColorBrush(Color.FromRgb(0xF0, 0x00, 0x20));
        static readonly Brush GrisTech = new SolidColorBrush(Color.FromRgb(0x85, 0x85, 0x8D));

        // =====================================================================  Recherche unique (Ctrl+K)
        Window _palette;

        class Resultat { public string Texte; public Action Aller; public override string ToString() { return Texte; } }

        bool _test;

        void OuvrirRecherche(string initial = null)
        {
            if (_palette != null) { _palette.Close(); return; }
            var f = new Window
            {
                Owner = this, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Width = 600, SizeToContent = SizeToContent.Height,
                Background = Brushes.White, BorderBrush = GrisTech, BorderThickness = new Thickness(1), WindowStartupLocation = WindowStartupLocation.Manual
            };
            f.Left = Left + Math.Max(0, (ActualWidth - 600) / 2) + (WindowState == WindowState.Maximized ? 0 : 0);
            f.Top = Top + 70;
            var champ = new TextBox { FontSize = 16, Padding = new Thickness(10, 8, 10, 8), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Rec };
            var liste = new ListBox { BorderThickness = new Thickness(0), MaxHeight = 360, FontSize = 13 };
            var pied = new TextBlock { Foreground = GrisTech, FontSize = 11, Margin = new Thickness(10, 4, 10, 4) };
            var p = new DockPanel();
            DockPanel.SetDock(champ, Dock.Top); DockPanel.SetDock(pied, Dock.Bottom);
            p.Children.Add(champ); p.Children.Add(pied); p.Children.Add(liste);
            f.Content = p;
            Action filtrer = () =>
            {
                var r = Chercher(champ.Text);
                liste.ItemsSource = r;
                if (r.Count > 0) liste.SelectedIndex = 0;
                pied.Text = champ.Text.Trim().Length == 0 ? "Tape un nom de vue, de liste, de planche, un objet, une famille, un numéro… · Entrée pour aller · Échap pour fermer" : r.Count + " résultat(s)";
            };
            champ.TextChanged += (s, e) => filtrer();
            Action valider = () =>
            {
                var r = liste.SelectedItem as Resultat;
                f.Close();
                if (r != null) r.Aller();
            };
            champ.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Down) { liste.SelectedIndex = Math.Min(liste.Items.Count - 1, liste.SelectedIndex + 1); liste.ScrollIntoView(liste.SelectedItem); e.Handled = true; }
                else if (e.Key == Key.Up) { liste.SelectedIndex = Math.Max(0, liste.SelectedIndex - 1); liste.ScrollIntoView(liste.SelectedItem); e.Handled = true; }
                else if (e.Key == Key.Enter) { valider(); e.Handled = true; }
                else if (e.Key == Key.Escape) { f.Close(); e.Handled = true; }
            };
            liste.MouseDoubleClick += (s, e) => valider();
            f.Deactivated += (s, e) => { if (!_test) { try { f.Close(); } catch { } } };
            f.Closed += (s, e) => _palette = null;
            _palette = f;
            if (initial != null) champ.Text = initial;
            filtrer();
            f.Show();
            champ.Focus();
        }

        /// <summary>Cherche dans les éléments du projet (vues, listes, planches, niveaux, blocs…) puis dans les objets.</summary>
        List<Resultat> Chercher(string requete)
        {
            var res = new List<Resultat>();
            string[] mots = (requete ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (mots.Length == 0)
            {
                foreach (Item it in _ongletsRecents().Take(8)) { Item x = it; res.Add(new Resultat { Texte = Lexique.De(x.Genre).Icone + "  " + x.Nom + "   (ouvert)", Aller = () => AllerA(x) }); }
                return res;
            }
            Func<string, bool> tous = t => { string b = t.ToLowerInvariant(); return mots.All(m => b.Contains(m)); };
            var trouvesItems = new List<KeyValuePair<int, Resultat>>();
            foreach (Item it in _projet.Items)
            {
                if (it.Genre == "lentille" && false) continue;
                string base1 = it.Nom + " " + it.Valeur("Type de vue") + " " + it.Valeur("Dossier d'arborescence") + " " + it.Valeur("Numéro") + " " + it.Valeur("Niveau") + " " + it.Valeur("Texte");
                if (!tous(base1)) continue;
                Item x = it; Mot mot = Lexique.De(it.Genre);
                string detail = it.Genre == "vue" ? it.Valeur("Type de vue") : it.Genre == "planche" ? "n° " + it.Valeur("Numéro") : "";
                int rang = it.Nom.ToLowerInvariant().StartsWith(mots[0]) ? 0 : 1;
                trouvesItems.Add(new KeyValuePair<int, Resultat>(rang, new Resultat { Texte = mot.Icone + "  " + it.Nom + "   " + mot.Singulier.ToLowerInvariant() + (detail.Length > 0 ? " · " + detail : ""), Aller = () => AllerA(x) }));
            }
            res.AddRange(trouvesItems.OrderBy(k => k.Key).Select(k => k.Value).Take(8));
            int reste = 14 - res.Count;
            foreach (Objet o in _projet.Objets)
            {
                if (reste <= 0) break;
                if (Parasite(o)) continue;
                string b = o.Nom + " " + o.Id + " " + Param(o, "Famille") + " " + Param(o, "Type") + " " + Param(o, "Catégorie") + " " + Param(o, "Niveau") + " " + Param(o, "Id Revit") + " " + Param(o, "Commentaires") + " " + Param(o, "Identifiant");
                if (!tous(b)) continue;
                Objet x = o;
                string fam = Param(o, "Famille");
                res.Add(new Resultat { Texte = (o.EstCdc ? "▬" : "▪") + "  " + (o.Nom.Length > 0 ? o.Nom : fam) + "   " + (fam.Length > 0 && fam != o.Nom ? fam + " · " : "") + Param(o, "Niveau"), Aller = () => SelectionnerEtCadrer(x) });
                reste--;
            }
            return res;
        }

        IEnumerable<Item> _ongletsRecents() { return Enumerable.Reverse(_ouvertes); }
        static string Param(Objet o, string cle) { string v; return o.Params.TryGetValue(cle, out v) ? v : ""; }

        void AllerA(Item it)
        {
            switch (it.Genre)
            {
                case "vue": case "liste": OuvrirItem(it); Selectionner(null); _selItem = it; _genreSel = it.Genre; RemplirArbre(); MajChamps(); break;
                case "commentaire": OuvrirCommentaire(it); break;
                default: Selectionner(null); _selItem = it; _genreSel = it.Genre; RemplirArbre(); MajChamps(); break;
            }
        }

        /// <summary>Sélectionne un objet et amène la caméra dessus (3D ou plan).</summary>
        internal void SelectionnerEtCadrer(Objet o)
        {
            if (o == null) return;
            Selectionner(o);
            RemplirArbre();
            Focaliser(Centre(o));
        }

        void Focaliser(Point3D p) { Envoyer(JsonSerializer.Serialize(new { t = "focus", x = p.X, y = p.Y, z = p.Z })); }

        /// <summary>Modifie un paramètre depuis un tableau (annulable, diffusé aux autres).</summary>
        internal void ModifierParametre(Objet o, string cle, string valeur)
        {
            if (o == null) return;
            Modifier("Modifier " + cle, new[] { o }, x => { if (cle == "Nom") x.Nom = valeur; else x.Params[cle] = valeur; }, true);
        }

        // =====================================================================  Lentilles (visibilité nommée)
        Item _lentille;

        /// <summary>Fonction qui dit si un objet est visible : catégories masquées par la vue ouverte et par la lentille active.</summary>
        Func<Objet, bool> FiltreVisibilite()
        {
            // Revit « Display Model » (aide Autodesk « View Properties ») : « Ne pas afficher » masque le modèle de la vue ; les annotations restent.
            if (_ongletActif != null && _ongletActif.Valeur("Afficher le modèle", "Normal") == "Ne pas afficher") return o => false;
            var masquees = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            HashSet<string> seules = null;
            Action<string> ajouterMasquees = t => { foreach (string c in (t ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) masquees.Add(c.Trim()); };
            if (_ongletActif != null) ajouterMasquees(_ongletActif.Valeur("Catégories masquées"));
            if (_lentille != null)
            {
                ajouterMasquees(_lentille.Valeur("Catégories masquées"));
                string v = _lentille.Valeur("Catégories visibles");
                if (v.Trim().Length > 0) seules = new HashSet<string>(v.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.CurrentCultureIgnoreCase);
            }
            if (masquees.Count == 0 && seules == null) return o => true;
            return o => { string c = Cat(o); return !masquees.Contains(c) && (seules == null || seules.Contains(c)); };
        }

        Window _fenLentilles;

        /// <summary>Fenêtre des lentilles : chaque case cochée ou décochée agit tout de suite sur la vue.</summary>
        void OuvrirLentilles()
        {
            if (_fenLentilles != null) { _fenLentilles.Activate(); return; }
            var cats = _projet.Objets.Where(o => !Parasite(o)).GroupBy(Cat).Where(g => g.Key.Length > 0).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
            var f = new Window { Title = "Lentilles", Owner = this, Width = 420, Height = 600, WindowStartupLocation = WindowStartupLocation.Manual };
            f.Left = Left + Math.Max(0, ActualWidth - 440 - 360); f.Top = Top + 150;
            var nom = new TextBox { Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(4) };
            var choix = new ComboBox { Margin = new Thickness(0, 0, 0, 6) };
            var compte = new TextBlock { Foreground = Rec, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 4) };
            var cases = new List<CheckBox>();
            var panneau = new StackPanel();
            bool maj = false;
            var lentilles = _projet.Items.Where(x => x.Genre == "lentille").ToList();

            // lentille en cours (non enregistrée) construite depuis les cases
            Action appliquerCases = () =>
            {
                if (maj) return;
                var cachees = cases.Where(c => c.IsChecked != true).Select(c => (string)c.Tag).ToList();
                if (cachees.Count == 0) _lentille = null;
                else
                {
                    var tmp = new Item { Genre = "lentille", Nom = nom.Text.Trim().Length > 0 ? nom.Text.Trim() : "en cours" };
                    tmp.Params["Catégories masquées"] = string.Join(";", cachees);
                    _lentille = tmp;
                }
                _sceneSale = true;
                int visibles = cats.Where(g => cases.First(c => (string)c.Tag == g.Key).IsChecked == true).Sum(g => g.Count());
                compte.Text = visibles + " objet(s) visibles sur " + cats.Sum(g => g.Count()) + (cachees.Count > 0 ? "  ·  " + cachees.Count + " catégorie(s) masquée(s)" : "");
            };
            foreach (var g in cats)
            {
                var c = new CheckBox { Content = g.Key + "   (" + g.Count() + ")", Tag = g.Key, IsChecked = true, Margin = new Thickness(2, 3, 2, 3) };
                c.Checked += (s, e) => appliquerCases(); c.Unchecked += (s, e) => appliquerCases();
                cases.Add(c); panneau.Children.Add(c);
            }
            Action<Item> charger = it =>
            {
                maj = true;
                nom.Text = it == null ? "" : it.Nom;
                HashSet<string> vis = null, mas = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
                if (it != null)
                {
                    string v = it.Valeur("Catégories visibles"); if (v.Trim().Length > 0) vis = new HashSet<string>(v.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.CurrentCultureIgnoreCase);
                    foreach (string m in it.Valeur("Catégories masquées").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) mas.Add(m.Trim());
                }
                foreach (var c in cases) { string k = (string)c.Tag; c.IsChecked = !mas.Contains(k) && (vis == null || vis.Contains(k)); }
                maj = false;
                appliquerCases();
                if (it != null) { _lentille = it; _sceneSale = true; }
            };
            Action rafraichir = () =>
            {
                lentilles = _projet.Items.Where(x => x.Genre == "lentille").ToList();
                maj = true;
                choix.Items.Clear(); choix.Items.Add("<Nouvelle lentille>");
                foreach (Item l in lentilles) choix.Items.Add(l.Nom);
                choix.SelectedIndex = 0;
                maj = false;
            };
            choix.SelectionChanged += (s, e) => { if (maj) return; int i = choix.SelectedIndex; if (i >= 0) charger(i == 0 ? null : lentilles[i - 1]); };
            rafraichir();
            if (_lentille != null)
            {
                int pos = lentilles.IndexOf(_lentille);
                charger(_lentille);
                if (pos >= 0) { maj = true; choix.SelectedIndex = pos + 1; maj = false; }
            }
            else appliquerCases();

            var bEnr = new Button { Content = "Enregistrer sous ce nom", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bTout = new Button { Content = "Tout voir", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bSup = new Button { Content = "Supprimer", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bFer = new Button { Content = "Fermer", Padding = new Thickness(10, 3, 10, 3) };
            var bTous = new Button { Content = "Tout cocher", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 0) };
            var bAucun = new Button { Content = "Tout décocher", Padding = new Thickness(8, 2, 8, 2) };
            bEnr.Click += (s, e) =>
            {
                string n = nom.Text.Trim();
                if (n.Length == 0) { compte.Text = "Donne un nom à la lentille pour l'enregistrer."; return; }
                Item it = lentilles.FirstOrDefault(x => x.Nom == n);
                if (it == null) { it = new Item { Genre = "lentille", Nom = n }; _projet.Items.Add(it); }
                var visibles = cases.Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
                var cachees = cases.Where(c => c.IsChecked != true).Select(c => (string)c.Tag).ToList();
                if (cachees.Count == 0) { it.Params["Catégories visibles"] = ""; it.Params["Catégories masquées"] = ""; }
                else if (visibles.Count <= cachees.Count) { it.Params["Catégories visibles"] = string.Join(";", visibles); it.Params["Catégories masquées"] = ""; }
                else { it.Params["Catégories visibles"] = ""; it.Params["Catégories masquées"] = string.Join(";", cachees); }
                it.Params["Modifié par"] = _moi.Pseudo;
                DiffuserItem(it); RemplirArbre();
                _lentille = it; _sceneSale = true;
                rafraichir();
                maj = true; choix.SelectedIndex = lentilles.IndexOf(it) + 1; maj = false;
                compte.Text = "Lentille « " + n + " » enregistrée.";
                _etat.Text = "Lentille « " + n + " » enregistrée et appliquée.";
            };
            bTout.Click += (s, e) => { maj = true; foreach (var c in cases) c.IsChecked = true; maj = false; appliquerCases(); _lentille = null; _sceneSale = true; };
            bTous.Click += (s, e) => { maj = true; foreach (var c in cases) c.IsChecked = true; maj = false; appliquerCases(); };
            bAucun.Click += (s, e) => { maj = true; foreach (var c in cases) c.IsChecked = false; maj = false; appliquerCases(); };
            bSup.Click += (s, e) =>
            {
                int i = choix.SelectedIndex;
                if (i <= 0) return;
                Item it = lentilles[i - 1];
                _projet.Items.Remove(it); _sale = true; Emettre(new Evenement { Action = "supprimer", Id = it.Id });
                RemplirArbre(); rafraichir(); charger(null);
            };
            bFer.Click += (s, e) => f.Close();
            f.Closed += (s, e) => _fenLentilles = null;
            var haut = new StackPanel { Margin = new Thickness(10) };
            haut.Children.Add(new TextBlock { Text = "Décoche les catégories à cacher : la vue change tout de suite. Enregistre pour réutiliser la lentille dans n'importe quelle vue.", TextWrapping = TextWrapping.Wrap, Foreground = GrisTech, Margin = new Thickness(0, 0, 0, 8) });
            haut.Children.Add(choix); haut.Children.Add(nom);
            var lot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) }; lot.Children.Add(bTous); lot.Children.Add(bAucun); haut.Children.Add(lot); haut.Children.Add(compte);
            var bas = new WrapPanel { Margin = new Thickness(10) };
            bas.Children.Add(bEnr); bas.Children.Add(bTout); bas.Children.Add(bSup); bas.Children.Add(bFer);
            var racine = new DockPanel();
            DockPanel.SetDock(haut, Dock.Top); DockPanel.SetDock(bas, Dock.Bottom);
            racine.Children.Add(haut); racine.Children.Add(bas);
            racine.Children.Add(new ScrollViewer { Content = panneau, Margin = new Thickness(10, 0, 10, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            f.Content = racine;
            _fenLentilles = f;
            f.Show();
        }

        void AppliquerLentille(Item it)
        {
            _lentille = it; _sceneSale = true;
            if (_fenLentilles != null && it == null) { }
            _etat.Text = it == null ? "Toutes les catégories sont visibles." : "Lentille « " + it.Nom + " » appliquée.";
        }

        // =====================================================================  Commentaires épinglés
        void NouveauCommentaire(string texte = null)
        {
            if (texte == null) texte = Demander("Commentaire");
            if (texte.Length == 0) return;
            Point3D pos; string cible = "";
            if (_sel != null) { pos = Centre(_sel); cible = _sel.Id; }
            else if (_ongletActif != null && Math.Abs(_monPoint.X) + Math.Abs(_monPoint.Y) > 0) pos = _monPoint;
            else pos = _monPoint.X != 0 || _monPoint.Y != 0 ? _monPoint : new Point3D(_oeil.X + Math.Cos(_lacet) * 4, _oeil.Y + Math.Sin(_lacet) * 4, _oeil.Z);
            var it = new Item { Genre = "commentaire", Nom = texte.Length > 40 ? texte.Substring(0, 40) + "…" : texte };
            it.Params["Texte"] = texte; it.Params["Statut"] = "Ouvert"; it.Params["Auteur"] = _moi.Icone + " " + _moi.Pseudo; it.Params["Couleur"] = _moi.Couleur;
            it.Params["Cible"] = cible; it.Params["Date"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            it.Params["Position X (m)"] = N(pos.X); it.Params["Position Y (m)"] = N(pos.Y); it.Params["Position Z (m)"] = N(pos.Z);
            if (_ongletActif != null) it.Params["Vue"] = _ongletActif.Nom;
            FinAjoutItem(it);
            _sceneSale = true;
            _etat.Text = "Commentaire épinglé : visible par toute l'équipe.";
        }

        Point3D PositionCommentaire(Item c)
        {
            string cible = c.Valeur("Cible");
            Objet o = cible.Length > 0 ? Trouver(cible) : null;
            if (o != null) { Point3D p = Centre(o); return o.EstCdc ? p : new Point3D(p.X, p.Y, o.Z + o.LZ); }
            return new Point3D(P(c.Valeur("Position X (m)", "0")), P(c.Valeur("Position Y (m)", "0")), P(c.Valeur("Position Z (m)", "0")));
        }

        void OuvrirCommentaire(Item c)
        {
            Selectionner(null); _selItem = c; _genreSel = c.Genre;
            RemplirArbre(); MajChamps();
            Focaliser(PositionCommentaire(c));
        }

        void EnvoyerPins()
        {
            var l = _projet.Items.Where(x => x.Genre == "commentaire").Select(c =>
            {
                Point3D p = PositionCommentaire(c);
                return new { id = c.Id, x = p.X, y = p.Y, z = p.Z, txt = c.Valeur("Texte"), who = c.Valeur("Auteur"), col = c.Valeur("Couleur", "#F00020"), res = c.Valeur("Statut", "Ouvert") == "Résolu" };
            }).ToList();
            Envoyer(JsonSerializer.Serialize(new { t = "pins", l }));
        }

        // =====================================================================  Historique d'un objet
        void OuvrirHistorique()
        {
            if (_sel == null) { _etat.Text = "Sélectionne d'abord un objet pour voir son historique."; return; }
            new FenetreHistorique(this, _sel, _fichierEvt).Show();
        }

        /// <summary>Remet un objet dans un état passé (annulable, diffusé).</summary>
        internal void RestaurerEtat(Objet cible, Objet etat)
        {
            Modifier("Revenir à une version de " + cible.Nom, new[] { cible }, x =>
            {
                x.Nom = etat.Nom; x.Type = etat.Type; x.X = etat.X; x.Y = etat.Y; x.Z = etat.Z; x.LX = etat.LX; x.LY = etat.LY; x.LZ = etat.LZ;
                x.X2 = etat.X2; x.Y2 = etat.Y2; x.Z2 = etat.Z2; x.Largeur = etat.Largeur; x.Hauteur = etat.Hauteur; x.Couleur = etat.Couleur;
                x.Bloc = etat.Bloc; x.Ensemble = etat.Ensemble; x.Dossier = etat.Dossier; x.Params = new Dictionary<string, string>(etat.Params);
            });
        }

        // =====================================================================  Dossiers par glisser-déposer
        Point _dndDebut; Item _dndItem;

        TreeViewItem _dndSurvol; DateTime _dndHeure;

        void InitialiserGlisserDeposer()
        {
            _arbre.AllowDrop = true;
            _arbre.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _dndDebut = e.GetPosition(null);
                _dndItem = NoeudSous(e.OriginalSource as DependencyObject)?.Tag as Item;
            };
            _arbre.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _dndItem == null) return;
                Point p = e.GetPosition(null);
                if (Math.Abs(p.X - _dndDebut.X) < 8 && Math.Abs(p.Y - _dndDebut.Y) < 8) return;
                Item it = _dndItem; _dndItem = null;
                DragDrop.DoDragDrop(_arbre, new DataObject("DBItem", it.Id), DragDropEffects.Move);
            };
            _arbre.DragOver += (s, e) =>
            {
                e.Effects = CibleDepot(e) != null || PlancheVisee(e) != null ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
                // survol prolongé d'un dossier fermé : on l'ouvre pour atteindre ce qu'il contient
                TreeViewItem n = NoeudSous(e.OriginalSource as DependencyObject);
                if (n != _dndSurvol) { _dndSurvol = n; _dndHeure = DateTime.UtcNow; }
                else if (n != null && !n.IsExpanded && n.HasItems && (DateTime.UtcNow - _dndHeure).TotalMilliseconds > 600) n.IsExpanded = true;
                // défilement automatique près des bords de l'arbre
                var sv = _arbre.Template.FindName("_tv_scrollviewer_", _arbre) as ScrollViewer;
                if (sv != null) { double y = e.GetPosition(_arbre).Y; if (y < 24) sv.ScrollToVerticalOffset(sv.VerticalOffset - 12); else if (y > _arbre.ActualHeight - 24) sv.ScrollToVerticalOffset(sv.VerticalOffset + 12); }
            };
            _arbre.Drop += (s, e) =>
            {
                Item it = _projet.Items.FirstOrDefault(x => x.Id == Convert.ToString(e.Data.GetData("DBItem")));
                if (it == null) return;
                e.Handled = true;
                Item planche = PlancheVisee(e);
                if (planche != null) { PlacerSurPlanche(it, planche); return; }
                string chemin = CibleDepot(e);
                if (chemin == null) { _etat.Text = "Dépôt impossible : un élément se range dans un dossier de son propre genre (une vue dans un dossier de Vues), ou une vue sur une planche."; return; }
                RangerItem(it, chemin);
            };
        }

        static TreeViewItem NoeudSous(DependencyObject d)
        {
            while (d != null && !(d is TreeViewItem)) d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as TreeViewItem;
        }

        /// <summary>Dossier visé par un dépôt (« » = racine du genre), ou null si le dépôt n'est pas possible.</summary>
        string CibleDepot(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent("DBItem")) return null;
            Item it = _projet.Items.FirstOrDefault(x => x.Id == Convert.ToString(e.Data.GetData("DBItem")));
            TreeViewItem n = NoeudSous(e.OriginalSource as DependencyObject);
            if (it == null || n == null) return null;
            string tag = Convert.ToString(n.Tag) ?? "";
            if (n.Tag is Item) { var parent = n.Parent as TreeViewItem; tag = parent == null ? "" : Convert.ToString(parent.Tag) ?? ""; }
            if (tag.StartsWith("genre:")) return tag.Substring(6) == it.Genre ? "" : null;
            if (tag.StartsWith("@dossier:"))
            {
                string[] p = tag.Split(new[] { ':' }, 3);
                return p.Length == 3 && p[1] == it.Genre ? p[2] : null;
            }
            return null;
        }

        /// <summary>Planche visée par un dépôt (on dépose une vue sur une planche, comme dans Revit).</summary>
        Item PlancheVisee(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent("DBItem")) return null;
            Item it = _projet.Items.FirstOrDefault(x => x.Id == Convert.ToString(e.Data.GetData("DBItem")));
            TreeViewItem n = NoeudSous(e.OriginalSource as DependencyObject);
            Item cible = n == null ? null : n.Tag as Item;
            return it != null && it.Genre == "vue" && cible != null && cible.Genre == "planche" ? cible : null;
        }

        List<Placement> PlacementsAvec(Item planche, Item vue)
        {
            var l = Placements(planche);
            if (!l.Any(r => r.Id == vue.Id)) { planche.Params["Vues placées"] = planche.Valeur("Vues placées") + (planche.Valeur("Vues placées").Length > 0 ? ", " : "") + vue.Nom; l = Placements(planche); }
            return l;
        }

        void PlacerSurPlanche(Item vue, Item planche)
        {
            var noms = planche.Valeur("Vues placées").Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
            if (noms.Contains(vue.Nom)) { _etat.Text = "« " + vue.Nom + " » est déjà sur la planche « " + planche.Nom + " »."; return; }
            noms.Add(vue.Nom);
            planche.Params["Vues placées"] = string.Join(", ", noms);
            planche.Params["Vues placées (id|x|y|largeur|hauteur en mm)"] = string.Join(";", PlacementsAvec(planche, vue).Select(r => r.Id + "|" + r.X.ToString("0.#", Inv) + "|" + r.Y.ToString("0.#", Inv) + "|" + r.L.ToString("0.#", Inv) + "|" + r.H.ToString("0.#", Inv)));
            planche.Params["Modifié par"] = _moi.Pseudo;
            DiffuserItem(planche); RemplirArbre(); MajChamps();
            _etat.Text = "« " + vue.Nom + " » placée sur la planche « " + planche.Nom + " ».";
        }

        void RangerItem(Item it, string chemin)
        {
            it.Params["Dossier d'arborescence"] = chemin;
            it.Params["Modifié par"] = _moi.Pseudo;
            DiffuserItem(it); RemplirArbre(); MajChamps();
            _etat.Text = "« " + it.Nom + " » rangé dans " + (chemin.Length == 0 ? "la racine" : chemin) + ".";
        }

        ContextMenu MenuRanger(Item it)
        {
            var m = new ContextMenu();
            var mi = new MenuItem { Header = "Ranger dans un nouveau dossier…" };
            mi.Click += (s, e) =>
            {
                string nom = Demander("Nom du dossier");
                if (nom.Length == 0) return;
                string actuel = it.Valeur("Dossier d'arborescence", "").Trim('/', ' ');
                RangerItem(it, NormDossier((actuel.Length > 0 ? actuel + "/" : "") + nom));
            };
            m.Items.Add(mi);
            var mr = new MenuItem { Header = "Sortir du dossier" };
            mr.Click += (s, e) => RangerItem(it, "");
            m.Items.Add(mr);
            if (it.Genre == "vue")
            {
                var mp = new MenuItem { Header = "Placer sur la planche" };
                foreach (Item p in _projet.Items.Where(x => x.Genre == "planche").OrderBy(x => x.Nom, StringComparer.CurrentCultureIgnoreCase))
                {
                    Item pl = p;
                    var sub = new MenuItem { Header = pl.Nom };
                    sub.Click += (s, e) => PlacerSurPlanche(it, pl);
                    mp.Items.Add(sub);
                }
                if (mp.Items.Count == 0) mp.IsEnabled = false;
                m.Items.Insert(0, mp);
            }
            return m;
        }
    }

    /// <summary>Historique d'un objet : toutes ses versions enregistrées dans le journal, avec retour à une version.</summary>
    public class FenetreHistorique : Window
    {
        class Version { public Objet Etat; public string Qui, Quand, Resume; public bool Supprime; public override string ToString() { return Quand + "  ·  " + Qui + "  ·  " + Resume; } }

        readonly Fenetre _fen; readonly Objet _objet;
        readonly List<Version> _versions = new List<Version>();
        readonly ListBox _liste = new ListBox { FontSize = 12 };
        readonly Slider _barre = new Slider { Margin = new Thickness(10, 6, 10, 2), TickFrequency = 1, IsSnapToTickEnabled = true, Minimum = 0 };
        readonly TextBlock _detail = new TextBlock { Margin = new Thickness(10), TextWrapping = TextWrapping.Wrap };
        readonly Button _revenir = new Button { Content = "Revenir à cet état", Margin = new Thickness(10), Padding = new Thickness(12, 4, 12, 4), HorizontalAlignment = HorizontalAlignment.Left };
        bool _maj;

        public FenetreHistorique(Fenetre fen, Objet objet, string journal)
        {
            _fen = fen; _objet = objet;
            Title = "Historique : " + (objet.Nom.Length > 0 ? objet.Nom : objet.Id);
            Width = 620; Height = 460; Owner = fen; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Charger(journal);
            var haut = new StackPanel();
            haut.Children.Add(new TextBlock { Text = "Chaque modification de cet objet est gardée dans le journal. Fais glisser la barre pour remonter dans le temps.", Foreground = Brushes.Gray, Margin = new Thickness(10, 8, 10, 0), TextWrapping = TextWrapping.Wrap });
            haut.Children.Add(_barre);
            var bas = new StackPanel(); bas.Children.Add(_detail); bas.Children.Add(_revenir);
            var racine = new DockPanel();
            DockPanel.SetDock(haut, Dock.Top); DockPanel.SetDock(bas, Dock.Bottom);
            racine.Children.Add(haut); racine.Children.Add(bas); racine.Children.Add(_liste);
            Content = racine;
            _liste.ItemsSource = _versions;
            _barre.Maximum = Math.Max(0, _versions.Count - 1);
            _barre.ValueChanged += (s, e) => { if (!_maj) { _liste.SelectedIndex = (int)_barre.Value; } };
            _liste.SelectionChanged += (s, e) => Montrer();
            _revenir.Click += (s, e) =>
            {
                int i = _liste.SelectedIndex;
                if (i < 0 || _versions[i].Etat == null) return;
                _fen.RestaurerEtat(_objet, _versions[i].Etat);
                Close();
            };
            if (_versions.Count > 0) _liste.SelectedIndex = _versions.Count - 1;
            else { _detail.Text = "Aucune modification enregistrée pour cet objet dans ce journal."; _revenir.IsEnabled = false; }
        }

        void Charger(string journal)
        {
            Objet precedent = null;
            try
            {
                if (File.Exists(journal))
                    using (var fs = new FileStream(journal, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var sr = new StreamReader(fs))
                    {
                        string l;
                        while ((l = sr.ReadLine()) != null)
                        {
                            if (l.IndexOf(_objet.Id, StringComparison.Ordinal) < 0) continue;
                            Evenement e;
                            try { e = JsonSerializer.Deserialize<Evenement>(l, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); } catch { continue; }
                            if (e == null || e.Id != _objet.Id) continue;
                            string quand = e.T > 0 ? new DateTime(e.T, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM HH:mm:ss") : "—";
                            string qui = (e.Icone.Length > 0 ? e.Icone + " " : "") + e.Qui;
                            if (e.Action == "supprimer") { _versions.Add(new Version { Quand = quand, Qui = qui, Resume = "supprimé", Supprime = true }); continue; }
                            if (e.Action != "objet") continue;
                            Objet o;
                            try { o = JsonSerializer.Deserialize<Objet>(e.Valeur, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); } catch { continue; }
                            if (o == null) continue;
                            _versions.Add(new Version { Quand = quand, Qui = qui, Etat = o, Resume = Resumer(precedent, o) });
                            precedent = o;
                        }
                    }
            }
            catch { }
        }

        static string Resumer(Objet a, Objet b)
        {
            if (a == null) return "première version enregistrée";
            var l = new List<string>();
            double d = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2) + Math.Pow(b.Z - a.Z, 2));
            if (d > 0.0005) l.Add("déplacé de " + d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " m");
            if (a.Nom != b.Nom) l.Add("renommé « " + b.Nom + " »");
            if (a.Couleur != b.Couleur) l.Add("couleur " + b.Couleur);
            if (a.Dossier != b.Dossier) l.Add("dossier " + b.Dossier);
            if (a.LX != b.LX || a.LY != b.LY || a.LZ != b.LZ || a.Largeur != b.Largeur || a.Hauteur != b.Hauteur) l.Add("dimensions");
            foreach (var k in b.Params) { string v; if (!a.Params.TryGetValue(k.Key, out v) || v != k.Value) l.Add(k.Key + " : " + (v ?? "—") + " → " + k.Value); }
            return l.Count == 0 ? "modification sans changement visible" : string.Join(" · ", l.Take(3)) + (l.Count > 3 ? " …" : "");
        }

        void Montrer()
        {
            int i = _liste.SelectedIndex;
            _maj = true; if (i >= 0) _barre.Value = i; _maj = false;
            if (i < 0) return;
            Version v = _versions[i];
            _revenir.IsEnabled = v.Etat != null;
            _detail.Text = v.Etat == null ? "Cet objet a été supprimé à ce moment." :
                "Position : " + v.Etat.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " ; " + v.Etat.Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " ; " + v.Etat.Z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + "\nNom : " + v.Etat.Nom + "   ·   " + v.Etat.Params.Count + " paramètre(s)";
        }
    }
}
