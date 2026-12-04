using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DirectBim
{
    /// <summary>DirectBIM : maquette 3D simple, modifiable en direct, avec un curseur par utilisateur (personne ou agent) qui bouge en direct.</summary>
    public partial class Fenetre : Window
    {
        class Curseur
        {
            public string Cle; public Point3D Pos, Cible; public Canvas Visuel; public bool Init, Occupe;
        }

        readonly Profil _moi;
        readonly string _espace, _fichierEvt, _dossierPresence;
        Projet _projet = new Projet();
        string _fichier = "";
        Objet _sel;
        string _dossierSel = "";
        bool _maj, _sale;
        readonly Model3DGroup _scene = new Model3DGroup();
        readonly Dictionary<string, Model3DGroup> _modeles = new Dictionary<string, Model3DGroup>();
        readonly Dictionary<Model3D, Objet> _inverse = new Dictionary<Model3D, Objet>();
        readonly Dictionary<string, Curseur> _curseurs = new Dictionary<string, Curseur>();
        readonly Dictionary<string, Tuple<long, DateTime>> _vus = new Dictionary<string, Tuple<long, DateTime>>();
        readonly Queue<Evenement> _file = new Queue<Evenement>();
        readonly PerspectiveCamera _cam = new PerspectiveCamera { NearPlaneDistance = 0.05, FarPlaneDistance = 2000, FieldOfView = 60 };
        readonly Viewport3D _vp = new Viewport3D();
        readonly Canvas _calque = new Canvas { IsHitTestVisible = false };
        readonly Grid _zone = new Grid();
        readonly TreeView _arbre = new TreeView();
        readonly Proprietes _prop = new Proprietes();
        Item _selItem;
        string _genreSel = "";
        readonly List<Model3DGroup> _liens = new List<Model3DGroup>();
        readonly TextBlock _etat = new TextBlock { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontSize = 11 };
        readonly TextBlock _presents = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontFamily = new FontFamily("Segoe UI, Segoe UI Emoji") };
        Point3D _oeil = new Point3D(6, -9, 5);
        double _lacet = 1.2, _tangage = -0.3;
        Point _souris, _depart; bool _glisse;
        Point3D _monPoint = new Point3D(0, 0, 0), _dernierPoint = new Point3D(1e6, 0, 0);
        DateTime _dernierBattement = DateTime.MinValue, _dernierSurvol = DateTime.MinValue;
        long _position;
        string _reste = "";

        static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        public Fenetre(Profil moi)
        {
            _moi = moi;
            _espace = moi.EnLigne ? moi.Espace : Profil.DossierLocal();
            _fichierEvt = Path.Combine(_espace, "events.jsonl");
            _dossierPresence = Path.Combine(_espace, "presence");
            try { Directory.CreateDirectory(_dossierPresence); } catch { }
            Title = "DirectBIM : " + moi.Icone + " " + moi.Pseudo + (moi.EnLigne ? "  (en ligne)" : "  (hors ligne)");
            Width = 1560; Height = 820; WindowState = WindowState.Maximized;

            var grille = new Grid();
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });

            var gauche = new DockPanel { Margin = new Thickness(8) };
            var barre = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(barre, Dock.Top);
            Action<string, Action> bouton = (t, a) => { var b = new Button { Content = t, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(8, 3, 8, 3) }; b.Click += (s, e) => a(); barre.Children.Add(b); };
            bouton("Nouveau", Nouveau); bouton("Ouvrir", Ouvrir); bouton("Enregistrer", Enregistrer);
            var plus = new Button { Content = "+ Ajouter ▾", Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(8, 3, 8, 3) };
            plus.Click += (s, e) => MenuAjouter(plus);
            barre.Children.Add(plus);
            bouton("Démo agents", Demo);
            gauche.Children.Add(barre);

            DockPanel.SetDock(_etat, Dock.Bottom);
            gauche.Children.Add(_etat);
            DockPanel.SetDock(_presents, Dock.Bottom);
            gauche.Children.Add(_presents);

            _arbre.SelectedItemChanged += (s, e) =>
            {
                if (_maj) return;
                var it = _arbre.SelectedItem as TreeViewItem;
                if (it == null) return;
                ChoixArbre(it.Tag);
            };
            _arbre.PreviewMouseDoubleClick += (s, e) => { var it = _arbre.SelectedItem as TreeViewItem; if (it != null && it.Tag is Item) { OuvrirItem((Item)it.Tag); e.Handled = true; } };
            gauche.Children.Add(_arbre);
            Grid.SetColumn(gauche, 0);

            // vue 3D + curseurs
            var fond = new Border { Background = new LinearGradientBrush(Color.FromRgb(120, 170, 225), Color.FromRgb(225, 235, 245), 90) };
            _vp.Camera = _cam; _vp.ClipToBounds = true;
            var lum = new Model3DGroup();
            lum.Children.Add(new AmbientLight(Color.FromRgb(105, 105, 110)));
            lum.Children.Add(new DirectionalLight(Color.FromRgb(235, 235, 225), new Vector3D(-0.5, -0.4, -1)));
            lum.Children.Add(new DirectionalLight(Color.FromRgb(120, 125, 140), new Vector3D(0.7, 0.5, -0.3)));
            _vp.Children.Add(new ModelVisual3D { Content = lum });
            _vp.Children.Add(new ModelVisual3D { Content = _scene });
            _zone.Children.Add(_vp); _zone.Children.Add(_calque);
            fond.Child = _zone;
            Grid.SetColumn(fond, 1);
            Grid.SetColumn(_prop, 2);
            _prop.Choisi += ChoixFrere;
            grille.Children.Add(gauche); grille.Children.Add(fond); grille.Children.Add(_prop);
            Content = grille;

            // souris et clavier
            fond.MouseLeftButtonDown += (s, e) => { _glisse = true; _souris = e.GetPosition(_vp); _depart = _souris; fond.CaptureMouse(); Focus(); };
            fond.MouseLeftButtonUp += (s, e) =>
            {
                _glisse = false; fond.ReleaseMouseCapture();
                Point p = e.GetPosition(_vp);
                if ((p - _depart).Length < 3) Cliquer(p);
            };
            fond.MouseMove += (s, e) =>
            {
                Point p = e.GetPosition(_vp);
                if (_glisse)
                {
                    _lacet -= (p.X - _souris.X) * 0.005; _tangage -= (p.Y - _souris.Y) * 0.005;
                    _tangage = Math.Max(-1.5, Math.Min(1.5, _tangage));
                    _souris = p; MajCamera();
                }
                else if ((DateTime.UtcNow - _dernierSurvol).TotalMilliseconds > 40)
                {
                    _dernierSurvol = DateTime.UtcNow;
                    Point3D? pt = PointSous(p);
                    if (pt.HasValue) _monPoint = pt.Value;
                }
            };
            fond.MouseWheel += (s, e) => Avancer(e.Delta > 0 ? 1.0 : -1.0, 0, 0);
            PreviewKeyDown += (s, e) =>
            {
                if (Keyboard.FocusedElement is TextBox) return;
                double v = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 2 : 0.5;
                switch (e.Key)
                {
                    case Key.Z: case Key.W: case Key.Up: Avancer(v, 0, 0); e.Handled = true; break;
                    case Key.S: case Key.Down: Avancer(-v, 0, 0); e.Handled = true; break;
                    case Key.Q: case Key.Left: Avancer(0, -v, 0); e.Handled = true; break;
                    case Key.D: case Key.Right: Avancer(0, v, 0); e.Handled = true; break;
                    case Key.A: Avancer(0, 0, v); e.Handled = true; break;
                    case Key.E: Avancer(0, 0, -v); e.Handled = true; break;
                    case Key.Delete: Supprimer(_sel); e.Handled = true; break;
                }
            };

            // projet partagé : en ligne, on reprend le projet de l'espace
            if (_moi.EnLigne)
            {
                _fichier = Path.Combine(_espace, "projet.dbim");
                try { if (File.Exists(_fichier)) _projet = Projet.Charger(_fichier); } catch { }
            }

            MajCamera();
            var anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            anim.Tick += (s, e) => AnimerCurseurs();
            anim.Start();
            var lecture = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            lecture.Tick += (s, e) => { LireEvenements(); LirePresences(); };
            lecture.Start();
            var ecriture = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            ecriture.Tick += (s, e) => EcrirePresence();
            ecriture.Start();
            var sauvegarde = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            sauvegarde.Tick += (s, e) => { if (_sale && _moi.EnLigne && _fichier.Length > 0) { try { _projet.Enregistrer(_fichier); _sale = false; } catch { } } };
            sauvegarde.Start();
            Closed += (s, e) => { try { File.Delete(Path.Combine(_dossierPresence, _moi.Id + ".json")); } catch { } };
            DebutEvenements();
            BoucleEvenements();
            Afficher();
        }

        static string N(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        static double P(string v)
        {
            double r;
            return double.TryParse((v ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out r) ? r : 0;
        }
        static string NormDossier(string v) { return string.Join("/", (v ?? "").Replace('\\', '/').Split('/').Select(x => x.Trim()).Where(x => x.Length > 0)); }

        // ---------- projet
        void Nouveau() { _projet = Schemas.Neuf(); _selItem = null; _fichier = _moi.EnLigne ? Path.Combine(_espace, "projet.dbim") : ""; _sel = null; _dossierSel = ""; _sale = true; Afficher(); }

        void Ouvrir()
        {
            var d = new OpenFileDialog { Filter = "DirectBIM (*.dbim)|*.dbim" };
            if (d.ShowDialog() != true) return;
            try { _projet = Projet.Charger(d.FileName); _fichier = d.FileName; _sel = null; _selItem = null; _dossierSel = ""; Afficher(); Cadrer(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ouvrir"); }
        }

        void Enregistrer()
        {
            if (_fichier.Length == 0)
            {
                var d = new SaveFileDialog { Filter = "DirectBIM (*.dbim)|*.dbim", FileName = _projet.Nom + ".dbim" };
                if (d.ShowDialog() != true) return;
                _fichier = d.FileName;
            }
            try { _projet.Enregistrer(_fichier); _sale = false; _etat.Text = "Enregistré : " + _fichier; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Enregistrer"); }
        }

        string Demander(string titre)
        {
            var f = new Window { Title = titre, Width = 340, Height = 130, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var t = new TextBox { Margin = new Thickness(12, 12, 12, 6) };
            var ok = new Button { Content = "OK", Width = 80, Margin = new Thickness(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) => f.DialogResult = true;
            var p = new StackPanel(); p.Children.Add(t); p.Children.Add(ok);
            f.Content = p;
            t.Focus();
            return f.ShowDialog() == true ? t.Text.Trim() : "";
        }

        void AjouterDossier()
        {
            string nom = Demander("Nom du dossier");
            if (nom.Length == 0) return;
            string chemin = NormDossier((_dossierSel.Length > 0 ? _dossierSel + "/" : "") + nom);
            if (!_projet.Dossiers.Contains(chemin)) _projet.Dossiers.Add(chemin);
            _sale = true; RemplirArbre();
            Emettre(new Evenement { Action = "dossier", Valeur = chemin });
        }

        void Ajouter(string type)
        {
            var o = new Objet { Type = type, Nom = type == "cdc" ? "CDC" : "Équipement", Dossier = _dossierSel };
            o.X = Math.Round(_oeil.X + Math.Cos(_lacet) * 4, 1); o.Y = Math.Round(_oeil.Y + Math.Sin(_lacet) * 4, 1); o.Z = type == "cdc" ? 2.5 : 0;
            if (type == "cdc") { o.X2 = o.X + 3; o.Y2 = o.Y; o.Z2 = o.Z; o.Couleur = "#E8A33D"; }
            _projet.Objets.Add(o);
            Reconstruire(o); Selectionner(o); RemplirArbre(); Diffuser(o);
        }

        void Supprimer(Objet o)
        {
            if (o == null) { SupprimerItem(_selItem); return; }
            string id = o.Id;
            _projet.Objets.Remove(o);
            Reconstruire(o);
            if (_sel == o) _sel = null;
            _sale = true; RemplirArbre(); MajChamps();
            Emettre(new Evenement { Action = "supprimer", Id = id });
        }

        /// <summary>Envoie aux autres l'état complet d'un objet (création, déplacement, modification).</summary>
        void Diffuser(Objet o)
        {
            _sale = true;
            Point3D c = Centre(o);
            Emettre(new Evenement { Action = "objet", Id = o.Id, X = c.X, Y = c.Y, Z = c.Z, Valeur = JsonSerializer.Serialize(o) });
        }

        static Point3D Centre(Objet o)
        {
            return o.EstCdc ? new Point3D((o.X + o.X2) / 2, (o.Y + o.Y2) / 2, (o.Z + o.Z2) / 2) : new Point3D(o.X, o.Y, o.Z + o.LZ / 2);
        }

        // ---------- affichage 3D
        void Afficher()
        {
            _scene.Children.Clear(); _modeles.Clear(); _inverse.Clear();
            _scene.Children.Add(Sol());
            foreach (Objet o in _projet.Objets) Reconstruire(o);
            ReconstruireLiens();
            RemplirArbre();
            MajChamps();
            _etat.Text = _projet.Objets.Count + " objet(s)." + (_moi.EnLigne ? "  Espace partagé : " + _espace : "  Hors ligne.")
                + "\nSouris : regarder · Z Q S D / molette : avancer · A E : monter, descendre · clic : sélectionner · Suppr : supprimer.";
        }

        static Model3D Sol()
        {
            var g = new Model3DGroup();
            var sol = new MeshGeometry3D();
            Boite(sol, new Point3D(-30, -30, -0.05), new Vector3D(60, 0, 0), new Vector3D(0, 60, 0), new Vector3D(0, 0, 0.05));
            g.Children.Add(new GeometryModel3D(sol, new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(214, 216, 210)))));
            var lignes = new MeshGeometry3D();
            for (int i = -30; i <= 30; i++)
            {
                double w = i % 5 == 0 ? 0.04 : 0.015;
                Quad(lignes, new Point3D(i - w, -30, 0.003), new Point3D(i + w, -30, 0.003), new Point3D(i + w, 30, 0.003), new Point3D(i - w, 30, 0.003));
                Quad(lignes, new Point3D(-30, i - w, 0.003), new Point3D(30, i - w, 0.003), new Point3D(30, i + w, 0.003), new Point3D(-30, i + w, 0.003));
            }
            g.Children.Add(new GeometryModel3D(lignes, new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(160, 165, 160)))));
            return g;
        }

        static void Quad(MeshGeometry3D m, Point3D a, Point3D b, Point3D c, Point3D d)
        {
            int k = m.Positions.Count;
            foreach (Point3D p in new[] { a, b, c, d }) { m.Positions.Add(p); m.Normals.Add(new Vector3D(0, 0, 1)); }
            m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 1); m.TriangleIndices.Add(k + 2);
            m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 2); m.TriangleIndices.Add(k + 3);
        }

        void Reconstruire(Objet o)
        {
            Model3DGroup ancien;
            if (_modeles.TryGetValue(o.Id, out ancien))
            {
                _scene.Children.Remove(ancien);
                foreach (Model3D c in ancien.Children) _inverse.Remove(c);
                _modeles.Remove(o.Id);
            }
            if (!_projet.Objets.Contains(o)) return;
            Color c0;
            try { c0 = (Color)ColorConverter.ConvertFromString(o.Couleur); } catch { c0 = Colors.Gray; }
            bool decor = EstDecor(o) && o != _sel;
            if (decor) c0 = Color.FromArgb(46, 175, 182, 192);
            if (o == _sel) c0 = Color.FromRgb(255, 214, 10);
            GeometryModel3D gm = Fabriquer(o, c0, new Vector3D(0, 0, 0));
            var g = new Model3DGroup(); g.Children.Add(gm);
            _scene.Children.Add(g);
            _modeles[o.Id] = g;
            if (!decor) _inverse[gm] = o;
        }

        static readonly string[] MotsDecor = { "sol", "mur", "plafond", "toit", "dalle", "escalier", "fondation", "ossature", "garde-corps", "rampe", "plancher" };

        /// <summary>Gros éléments d'architecture : affichés en transparence, non sélectionnables.</summary>
        static bool EstDecor(Objet o)
        {
            if (o.EstCdc) return false;
            string cat;
            if (o.Params.TryGetValue("Catégorie", out cat))
            {
                string c = cat.ToLowerInvariant();
                if (MotsDecor.Any(m => c.StartsWith(m))) return true;
            }
            return o.LX * o.LY > 25 && o.LZ < 0.8;
        }

        /// <summary>Place la caméra pour voir l'ensemble des objets (hors décor).</summary>
        void Cadrer()
        {
            var pts = _projet.Objets.Where(o => !EstDecor(o)).Select(Centre).ToList();
            if (pts.Count == 0) return;
            Func<IEnumerable<double>, double, double> quant = (v, q) => { var l = v.OrderBy(x => x).ToList(); return l[(int)Math.Min(l.Count - 1, Math.Floor(q * (l.Count - 1)))]; };
            double x0 = quant(pts.Select(p => p.X), 0.02), x1 = quant(pts.Select(p => p.X), 0.98);
            double y0 = quant(pts.Select(p => p.Y), 0.02), y1 = quant(pts.Select(p => p.Y), 0.98);
            double z0 = quant(pts.Select(p => p.Z), 0.02), z1 = quant(pts.Select(p => p.Z), 0.98);
            var centre = new Point3D((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            double rayon = Math.Max(5, Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0) + (z1 - z0) * (z1 - z0)) / 2);
            _lacet = Math.PI / 2 + 0.6; _tangage = -0.5;
            var f = new Vector3D(Math.Cos(_tangage) * Math.Cos(_lacet), Math.Cos(_tangage) * Math.Sin(_lacet), Math.Sin(_tangage));
            _oeil = centre - f * (rayon * 1.6);
            MajCamera();
        }

        /// <summary>Géométrie d'un objet (équipement ou CDC), décalée si besoin (pour les liens).</summary>
        static GeometryModel3D Fabriquer(Objet o, Color couleur, Vector3D decalage)
        {
            var m = new MeshGeometry3D();
            if (o.EstCdc)
            {
                var p1 = new Point3D(o.X, o.Y, o.Z) + decalage; var p2 = new Point3D(o.X2, o.Y2, o.Z2) + decalage;
                Vector3D d = p2 - p1;
                if (d.Length < 0.01) d = new Vector3D(0.01, 0, 0);
                Vector3D cote = Vector3D.CrossProduct(d, new Vector3D(0, 0, 1));
                if (cote.Length < 1e-6) cote = new Vector3D(1, 0, 0);
                cote.Normalize();
                Vector3D haut = Vector3D.CrossProduct(cote, d); haut.Normalize();
                Point3D origine = p1 - cote * (o.Largeur / 2) - haut * (o.Hauteur / 2);
                Boite(m, origine, d, cote * o.Largeur, haut * o.Hauteur);
            }
            else Boite(m, new Point3D(o.X - o.LX / 2, o.Y - o.LY / 2, o.Z) + decalage, new Vector3D(o.LX, 0, 0), new Vector3D(0, o.LY, 0), new Vector3D(0, 0, o.LZ));
            var mat = new DiffuseMaterial(new SolidColorBrush(couleur));
            return new GeometryModel3D(m, mat) { BackMaterial = mat };
        }

        /// <summary>Boîte définie par un coin et trois vecteurs d'arête.</summary>
        static void Boite(MeshGeometry3D m, Point3D o, Vector3D ex, Vector3D ey, Vector3D ez)
        {
            Point3D[] c = new Point3D[8];
            for (int i = 0; i < 8; i++) c[i] = o + ex * (i & 1) + ey * ((i >> 1) & 1) + ez * ((i >> 2) & 1);
            Point3D centre = o + (ex + ey + ez) / 2;
            int[][] faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
            foreach (int[] f in faces)
            {
                Point3D a = c[f[0]], b = c[f[1]], d = c[f[2]], e = c[f[3]];
                Vector3D n = Vector3D.CrossProduct(b - a, e - a);
                if (n.Length < 1e-12) continue;
                n.Normalize();
                Point3D fc = new Point3D((a.X + d.X) / 2, (a.Y + d.Y) / 2, (a.Z + d.Z) / 2);
                bool inverse = Vector3D.DotProduct(n, fc - centre) < 0;
                if (inverse) n = -n;
                int k = m.Positions.Count;
                foreach (Point3D p in new[] { a, b, d, e }) { m.Positions.Add(p); m.Normals.Add(n); }
                if (!inverse) { m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 1); m.TriangleIndices.Add(k + 2); m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 2); m.TriangleIndices.Add(k + 3); }
                else { m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 2); m.TriangleIndices.Add(k + 1); m.TriangleIndices.Add(k); m.TriangleIndices.Add(k + 3); m.TriangleIndices.Add(k + 2); }
            }
        }

        // ---------- sélection
        Point3D? PointSous(Point p)
        {
            Point3D? res = null;
            VisualTreeHelper.HitTest(_vp, null, r =>
            {
                var h = r as RayMeshGeometry3DHitTestResult;
                if (h != null) { res = h.PointHit; return HitTestResultBehavior.Stop; }
                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(p));
            return res;
        }

        void Cliquer(Point p)
        {
            Objet trouve = null;
            VisualTreeHelper.HitTest(_vp, null, r =>
            {
                var h = r as RayMeshGeometry3DHitTestResult;
                Objet o;
                if (h != null && h.ModelHit != null && _inverse.TryGetValue(h.ModelHit, out o)) { trouve = o; return HitTestResultBehavior.Stop; }
                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(p));
            Selectionner(trouve);
            RemplirArbre();
        }

        void Selectionner(Objet o)
        {
            Objet avant = _sel;
            _sel = o;
            if (o != null) _selItem = null;
            if (avant != null) Reconstruire(avant);
            if (o != null) { Reconstruire(o); _dossierSel = o.Dossier ?? ""; }
            MajChamps();
        }

        // ---------- caméra
        void MajCamera()
        {
            var f = new Vector3D(Math.Cos(_tangage) * Math.Cos(_lacet), Math.Cos(_tangage) * Math.Sin(_lacet), Math.Sin(_tangage));
            _cam.Position = _oeil; _cam.LookDirection = f; _cam.UpDirection = new Vector3D(0, 0, 1);
        }

        void Avancer(double avant, double cote, double haut)
        {
            var f = new Vector3D(Math.Cos(_tangage) * Math.Cos(_lacet), Math.Cos(_tangage) * Math.Sin(_lacet), Math.Sin(_tangage));
            var d = new Vector3D(Math.Sin(_lacet), -Math.Cos(_lacet), 0);
            _oeil = new Point3D(_oeil.X + f.X * avant + d.X * cote, _oeil.Y + f.Y * avant + d.Y * cote, _oeil.Z + f.Z * avant + haut);
            MajCamera();
        }

        bool Projeter(Point3D p, out Point ecran)
        {
            ecran = new Point();
            double W = _zone.ActualWidth, H = _zone.ActualHeight;
            if (W < 10 || H < 10) return false;
            var f = new Vector3D(Math.Cos(_tangage) * Math.Cos(_lacet), Math.Cos(_tangage) * Math.Sin(_lacet), Math.Sin(_tangage));
            var droite = new Vector3D(Math.Sin(_lacet), -Math.Cos(_lacet), 0);
            Vector3D haut = Vector3D.CrossProduct(droite, f);
            Vector3D v = p - _oeil;
            double zc = Vector3D.DotProduct(v, f);
            if (zc < 0.1) return false;
            double xc = Vector3D.DotProduct(v, droite), yc = Vector3D.DotProduct(v, haut);
            double t = Math.Tan(_cam.FieldOfView * Math.PI / 360);
            ecran = new Point(W / 2 + xc / (zc * t) * W / 2, H / 2 - yc / (zc * t) * W / 2);
            return true;
        }

        // ---------- curseurs : un par utilisateur, en direct
        Curseur Curs(string cle, string nom, string icone, string couleur)
        {
            Curseur c;
            if (_curseurs.TryGetValue(cle, out c)) return c;
            Color col;
            try { col = (Color)ColorConverter.ConvertFromString(couleur); } catch { col = Colors.Crimson; }
            var visuel = new Canvas { Width = 1, Height = 1, IsHitTestVisible = false };
            var fleche = new System.Windows.Shapes.Polygon { Points = new PointCollection { new Point(0, 0), new Point(0, 18), new Point(5, 14), new Point(9, 22), new Point(12, 20), new Point(8, 13), new Point(14, 13) }, Fill = new SolidColorBrush(col), Stroke = Brushes.White, StrokeThickness = 1 };
            var etiquette = new Border
            {
                Background = new SolidColorBrush(col), CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 1, 8, 2),
                Child = new TextBlock { Text = (icone.Length > 0 ? icone + " " : "") + nom, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Segoe UI, Segoe UI Emoji") }
            };
            Canvas.SetLeft(etiquette, 12); Canvas.SetTop(etiquette, 18);
            visuel.Children.Add(fleche); visuel.Children.Add(etiquette);
            visuel.Visibility = Visibility.Collapsed;
            _calque.Children.Add(visuel);
            c = new Curseur { Cle = cle, Visuel = visuel };
            _curseurs[cle] = c;
            return c;
        }

        void RetirerCurseur(string cle)
        {
            Curseur c;
            if (!_curseurs.TryGetValue(cle, out c)) return;
            _calque.Children.Remove(c.Visuel);
            _curseurs.Remove(cle);
        }

        void AnimerCurseurs()
        {
            foreach (Curseur c in _curseurs.Values)
            {
                if (!c.Init) continue;
                c.Pos = new Point3D(c.Pos.X + (c.Cible.X - c.Pos.X) * 0.25, c.Pos.Y + (c.Cible.Y - c.Pos.Y) * 0.25, c.Pos.Z + (c.Cible.Z - c.Pos.Z) * 0.25);
                Point ecran;
                if (Projeter(c.Pos, out ecran)) { Canvas.SetLeft(c.Visuel, ecran.X); Canvas.SetTop(c.Visuel, ecran.Y); c.Visuel.Visibility = Visibility.Visible; }
                else c.Visuel.Visibility = Visibility.Collapsed;
            }
        }

        // ---------- présence : chacun écrit sa position, tout le monde lit celle des autres
        void EcrirePresence()
        {
            try
            {
                bool bouge = (_monPoint - _dernierPoint).Length > 0.02;
                if (!bouge && (DateTime.UtcNow - _dernierBattement).TotalSeconds < 2) return;
                _dernierPoint = _monPoint; _dernierBattement = DateTime.UtcNow;
                var pr = new Presence { Id = _moi.Id, Qui = _moi.Pseudo, Icone = _moi.Icone, Couleur = _moi.Couleur, X = _monPoint.X, Y = _monPoint.Y, Z = _monPoint.Z, T = DateTime.UtcNow.Ticks };
                string final = Path.Combine(_dossierPresence, _moi.Id + ".json"), tmp = Path.Combine(_dossierPresence, _moi.Id + ".tmp");
                File.WriteAllText(tmp, JsonSerializer.Serialize(pr));
                File.Move(tmp, final, true);
            }
            catch { }
        }

        void LirePresences()
        {
            try
            {
                var actifs = new List<string>();
                if (Directory.Exists(_dossierPresence))
                    foreach (string f in Directory.GetFiles(_dossierPresence, "*.json"))
                    {
                        Presence pr;
                        try { pr = JsonSerializer.Deserialize<Presence>(File.ReadAllText(f), Json); } catch { continue; }
                        if (pr == null || pr.Id == _moi.Id) continue;
                        Tuple<long, DateTime> vu;
                        if (!_vus.TryGetValue(pr.Id, out vu) || vu.Item1 != pr.T) _vus[pr.Id] = Tuple.Create(pr.T, DateTime.UtcNow);
                        if ((DateTime.UtcNow - _vus[pr.Id].Item2).TotalSeconds > 8) continue;   // plus de nouvelles : parti
                        Curseur c = Curs("p:" + pr.Id, pr.Qui, pr.Icone, pr.Couleur);
                        if (!c.Occupe) { c.Cible = new Point3D(pr.X, pr.Y, pr.Z); if (!c.Init) { c.Pos = c.Cible; c.Init = true; } }
                        actifs.Add(pr.Icone + " " + pr.Qui);
                    }
                foreach (string cle in _curseurs.Keys.Where(k => k.StartsWith("p:")).ToList())
                {
                    string id = cle.Substring(2);
                    if (!_vus.ContainsKey(id) || (DateTime.UtcNow - _vus[id].Item2).TotalSeconds > 8) RetirerCurseur(cle);
                }
                _presents.Text = "Présents : " + _moi.Icone + " " + _moi.Pseudo + " (toi)" + (actifs.Count > 0 ? ", " + string.Join(", ", actifs) : "");
            }
            catch { }
        }

        // ---------- événements : chaque action est une ligne JSON dans le fichier de l'espace
        void DebutEvenements()
        {
            try
            {
                Directory.CreateDirectory(_espace);
                _position = File.Exists(_fichierEvt) ? new FileInfo(_fichierEvt).Length : 0;   // on ne rejoue pas l'ancien
                _reste = "";
            }
            catch { }
        }

        void Emettre(Evenement ev)
        {
            try
            {
                ev.Source = _moi.Id; ev.Qui = _moi.Pseudo; ev.Icone = _moi.Icone; ev.Couleur = _moi.Couleur;
                File.AppendAllText(_fichierEvt, JsonSerializer.Serialize(ev) + "\n", new UTF8Encoding(false));
            }
            catch { }
        }

        void LireEvenements()
        {
            try
            {
                if (!File.Exists(_fichierEvt)) return;
                long taille = new FileInfo(_fichierEvt).Length;
                if (taille < _position) { _position = 0; _reste = ""; }
                if (taille == _position) return;
                byte[] octets;
                using (var fs = new FileStream(_fichierEvt, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    fs.Seek(_position, SeekOrigin.Begin);
                    octets = new byte[taille - _position];
                    int lu = fs.Read(octets, 0, octets.Length);
                    _position += lu;
                    if (lu < octets.Length) Array.Resize(ref octets, lu);
                }
                string texte = _reste + Encoding.UTF8.GetString(octets);
                string[] lignes = texte.Split('\n');
                _reste = lignes[lignes.Length - 1];
                for (int i = 0; i < lignes.Length - 1; i++)
                {
                    string l = lignes[i].Trim();
                    if (l.Length == 0) continue;
                    try
                    {
                        var ev = JsonSerializer.Deserialize<Evenement>(l, Json);
                        if (ev != null && ev.Source != _moi.Id) _file.Enqueue(ev);   // nos propres actions sont déjà faites
                    }
                    catch { }
                }
            }
            catch { }
        }

        async void BoucleEvenements()
        {
            while (true)
            {
                if (_file.Count == 0) { await Task.Delay(50); continue; }
                Evenement e = _file.Dequeue();
                try { await Jouer(e); } catch { }
            }
        }

        async Task Jouer(Evenement e)
        {
            string cle = e.Source.Length > 0 ? "p:" + e.Source : "a:" + e.Qui;
            Curseur c = Curs(cle, e.Qui, e.Icone.Length > 0 ? e.Icone : "🤖", e.Couleur);
            Objet o = _projet.Objets.FirstOrDefault(x => x.Id == e.Id);
            Point3D cible = o != null ? Centre(o) : new Point3D(e.X, e.Y, e.Z);
            if (!c.Init) { c.Pos = cible + new Vector3D(2, 2, 1); c.Init = true; }
            c.Occupe = true;
            c.Cible = cible;
            for (int i = 0; i < 40 && (c.Pos - cible).Length > 0.15; i++) await Task.Delay(30);
            await Task.Delay(120);
            Appliquer(e, o);
            await Task.Delay(180);
            c.Occupe = false;
        }

        void Appliquer(Evenement e, Objet o)
        {
            switch (e.Action)
            {
                case "objet":
                    {
                        Objet neuf = null;
                        try { neuf = JsonSerializer.Deserialize<Objet>(e.Valeur, Json); } catch { }
                        if (neuf == null) break;
                        int i = _projet.Objets.FindIndex(x => x.Id == neuf.Id);
                        if (i >= 0)
                        {
                            Objet ancien = _projet.Objets[i];
                            _projet.Objets[i] = neuf;
                            if (_sel == ancien) _sel = neuf;
                            Reconstruire(ancien);
                        }
                        else _projet.Objets.Add(neuf);
                        Reconstruire(neuf); RemplirArbre(); if (neuf == _sel) MajChamps();
                        _sale = true;
                        break;
                    }
                case "item":
                    {
                        Item neuf = null;
                        try { neuf = JsonSerializer.Deserialize<Item>(e.Valeur, Json); } catch { }
                        if (neuf == null) break;
                        int i = _projet.Items.FindIndex(x => x.Id == neuf.Id);
                        if (i >= 0) { if (_selItem != null && _selItem.Id == neuf.Id) _selItem = neuf; _projet.Items[i] = neuf; } else _projet.Items.Add(neuf);
                        RemplirArbre(); MajChamps(); if (neuf.Genre == "lien") ReconstruireLiens();
                        _sale = true;
                        break;
                    }
                case "dossier":
                    if (e.Valeur.Length > 0 && !_projet.Dossiers.Contains(e.Valeur)) { _projet.Dossiers.Add(e.Valeur); RemplirArbre(); _sale = true; }
                    break;
                case "creer":
                    {
                        var n = new Objet { Type = e.Type, Nom = e.Nom.Length > 0 ? e.Nom : (e.Type == "cdc" ? "CDC" : "Équipement"), X = e.X, Y = e.Y, Z = e.Z, X2 = e.X2, Y2 = e.Y2, Z2 = e.Z2 };
                        if (e.Id.Length > 0) n.Id = e.Id;
                        n.Couleur = e.Type == "cdc" ? "#E8A33D" : "#4A90D9";
                        _projet.Objets.Add(n); Reconstruire(n); RemplirArbre(); _sale = true;
                        break;
                    }
                case "deplacer":
                    if (o == null) break;
                    if (o.EstCdc) { o.X2 += e.X - o.X; o.Y2 += e.Y - o.Y; o.Z2 += e.Z - o.Z; }
                    o.X = e.X; o.Y = e.Y; o.Z = e.Z;
                    Reconstruire(o); if (o == _sel) MajChamps();
                    _sale = true;
                    break;
                case "param":
                    if (o == null) break;
                    o.Params[e.Cle] = e.Valeur;
                    if (o == _sel) MajChamps();
                    _sale = true;
                    break;
                case "supprimer":
                    if (o == null && _projet.Items.Any(x => x.Id == e.Id))
                    {
                        Item it = _projet.Items.First(x => x.Id == e.Id);
                        _projet.Items.Remove(it);
                        if (_selItem == it) _selItem = null;
                        RemplirArbre(); MajChamps(); ReconstruireLiens(); _sale = true;
                        break;
                    }
                    if (o != null)
                    {
                        _projet.Objets.Remove(o); Reconstruire(o);
                        if (_sel == o) _sel = null;
                        RemplirArbre(); MajChamps(); _sale = true;
                    }
                    break;
            }
        }

        // ---------- démonstration : trois « agents » écrivent des actions dans le fichier d'événements
        async void Demo()
        {
            try
            {
                Directory.CreateDirectory(_espace);
                var rnd = new Random();
                string id1 = "lum" + rnd.Next(100, 999), id2 = "cdc" + rnd.Next(100, 999), id3 = "arm" + rnd.Next(100, 999);
                var lignes = new List<Evenement>
                {
                    new Evenement { Qui = "Agent Tableaux", Icone = "🤖", Couleur = "#E91E63", Action = "creer", Id = id3, Nom = "Armoire TGBT", Type = "equipement", X = 0, Y = 0, Z = 0 },
                    new Evenement { Qui = "Agent CDC", Icone = "🛠", Couleur = "#00A99D", Action = "creer", Id = id2, Nom = "CDC principal", Type = "cdc", X = 1, Y = 0, Z = 2.5, X2 = 9, Y2 = 0, Z2 = 2.5 },
                    new Evenement { Qui = "Agent Équipements", Icone = "💡", Couleur = "#7B61FF", Action = "creer", Id = id1, Nom = "Luminaire L1", Type = "equipement", X = 9, Y = 1.5, Z = 0 },
                    new Evenement { Qui = "Agent Tableaux", Icone = "🤖", Couleur = "#E91E63", Action = "param", Id = id3, Cle = "Code mire", Valeur = "C120" },
                    new Evenement { Qui = "Agent Équipements", Icone = "💡", Couleur = "#7B61FF", Action = "deplacer", Id = id1, X = 6, Y = 2.5, Z = 0 },
                    new Evenement { Qui = "Agent CDC", Icone = "🛠", Couleur = "#00A99D", Action = "param", Id = id2, Cle = "Nom", Valeur = "CDC-A" },
                    new Evenement { Qui = "Agent Équipements", Icone = "💡", Couleur = "#7B61FF", Action = "param", Id = id1, Cle = "Code mire", Valeur = "C120" }
                };
                foreach (Evenement ev in lignes)
                {
                    File.AppendAllText(_fichierEvt, JsonSerializer.Serialize(ev) + "\n", new UTF8Encoding(false));
                    await Task.Delay(900);
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Démo"); }
        }
    }
}
