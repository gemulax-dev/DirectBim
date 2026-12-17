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
            public string Cle, Nom, Icone, Couleur; public Point3D Pos, Cible; public bool Init, Occupe;
        }

        readonly Profil _moi;
        readonly string _espace, _fichierEvt, _dossierPresence;
        Projet _projet = new Projet();
        string _fichier = "";
        Objet _sel;
        string _dossierSel = "";
        bool _maj, _sale;
        readonly Dictionary<string, Curseur> _curseurs = new Dictionary<string, Curseur>();
        readonly Dictionary<string, Tuple<long, DateTime>> _vus = new Dictionary<string, Tuple<long, DateTime>>();
        readonly Queue<Evenement> _file = new Queue<Evenement>();
        readonly TreeView _arbre = new TreeView { }; // défilement horizontal coupé (voir constructeur)
        readonly Proprietes _prop = new Proprietes();
        Item _selItem;
        string _genreSel = "";
        readonly TextBlock _etat = new TextBlock { Foreground = Brushes.DimGray, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 11.5 };
        readonly TextBlock _presents = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontFamily = new FontFamily("Segoe UI, Segoe UI Emoji") };
        Point3D _oeil = new Point3D(6, -9, 5);
        double _lacet = 1.2, _tangage = -0.3;
        Point3D _monPoint = new Point3D(0, 0, 0), _dernierPoint = new Point3D(1e6, 0, 0);
        DateTime _dernierBattement = DateTime.MinValue;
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
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });

            var gauche = new DockPanel { Margin = new Thickness(0) };
            var entete = new TextBlock { Text = "Navigateur de projet", FontWeight = FontWeights.SemiBold, FontSize = 12, Padding = new Thickness(8, 5, 8, 5), Background = new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6)) };
            DockPanel.SetDock(entete, Dock.Top);
            gauche.Children.Add(entete);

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

            // vue 3D (moteur WebGL) : navigation, pointage et curseurs sont dans la page
                        Grid.SetColumn(_prop, 2);
            _prop.Choisi += ChoixFrere;
            var centre = new DockPanel();
            DockPanel.SetDock(_barreOnglets, Dock.Top);
            centre.Children.Add(_barreOnglets); centre.Children.Add(_web);
            Grid.SetColumn(centre, 1);
            grille.Children.Add(gauche); grille.Children.Add(centre); grille.Children.Add(_prop);
            var barreEtat = new Border { Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xEF, 0xF1)), BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 1, 0, 0), Child = _etat, Padding = new Thickness(8, 2, 8, 2) };
            DockPanel.SetDock(barreEtat, Dock.Bottom);
            var racineFenetre = new DockPanel();
            PoserIcone();
            ScrollViewer.SetHorizontalScrollBarVisibility(_arbre, ScrollBarVisibility.Disabled);
            var ruban = ConstruireRuban();
            DockPanel.SetDock(ruban, Dock.Top);
            racineFenetre.Children.Add(ruban); racineFenetre.Children.Add(barreEtat); racineFenetre.Children.Add(grille);
            Content = racineFenetre;
            MajOnglets();
            InitialiserGlisserDeposer();
            Loaded += (s, e) => InitialiserVue();
            PreviewKeyDown += (s, e) =>
            {
                if (Keyboard.FocusedElement is TextBox) return;
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, maj = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                if (Raccourci(e.Key.ToString(), ctrl, maj)) e.Handled = true;
            };

            // projet partagé : en ligne, on reprend le projet de l'espace
            if (_moi.EnLigne)
            {
                _fichier = Path.Combine(_espace, "projet.dbim");
                try { if (File.Exists(_fichier)) _projet = Projet.Charger(_fichier); } catch { }
            }

            var scene = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            scene.Tick += (s, e) => { if (_sceneSale) EnvoyerScene(); else if (_objetsSales.Count > 0) EnvoyerCorrectif(); };
            scene.Start();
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
            Closed += (s, e) => { ViderEvenementsMaintenant(); try { File.Delete(Path.Combine(_dossierPresence, _moi.Id + ".json")); } catch { } };
            ChargerExtensions();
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
        /// <summary>Nouveau projet : on demande le nom, le nombre d'étages et la hauteur d'étage, puis DirectBIM crée la structure logique (niveaux, plans, vue 3D, nomenclature, planche).</summary>
        void Nouveau()
        {
            var f = new Window { Title = "Nouveau projet", Width = 340, Height = 230, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var nom = new TextBox { Text = "Nouveau projet", Margin = new Thickness(12, 4, 12, 4) };
            var et = new TextBox { Text = "2", Margin = new Thickness(12, 4, 12, 4) };
            var ha = new TextBox { Text = "3", Margin = new Thickness(12, 4, 12, 4) };
            var ok = new Button { Content = "Créer", Width = 80, Margin = new Thickness(12, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) => f.DialogResult = true;
            var p = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            p.Children.Add(new TextBlock { Text = "Nom du projet", Margin = new Thickness(12, 0, 12, 0) }); p.Children.Add(nom);
            p.Children.Add(new TextBlock { Text = "Nombre d'étages (RDC compris)", Margin = new Thickness(12, 0, 12, 0) }); p.Children.Add(et);
            p.Children.Add(new TextBlock { Text = "Hauteur d'étage (m)", Margin = new Thickness(12, 0, 12, 0) }); p.Children.Add(ha); p.Children.Add(ok);
            f.Content = p;
            if (f.ShowDialog() != true) return;
            int n; if (!int.TryParse(et.Text.Trim(), out n)) n = 2;
            NouveauProjet(Schemas.NeufLogique(nom.Text.Trim(), n, P(ha.Text.Trim().Replace(',', '.'))));
        }

        void NouveauProjet(Projet neuf) { _projet = neuf; _selItem = null; _fichier = _moi.EnLigne ? Path.Combine(_espace, "projet.dbim") : ""; _sel = null; _dossierSel = ""; _sale = true; Afficher(); }

        void Ouvrir()
        {
            var d = new OpenFileDialog { Filter = "DirectBIM (*.dbim)|*.dbim" };
            if (TestBoites.Dlg(d) != true) return;
            try { _projet = Projet.Charger(d.FileName); _fichier = d.FileName; _sel = null; _selItem = null; _dossierSel = ""; Afficher(); Cadrer(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ouvrir"); }
        }

        void Enregistrer()
        {
            if (_fichier.Length == 0)
            {
                var d = new SaveFileDialog { Filter = "DirectBIM (*.dbim)|*.dbim", FileName = _projet.Nom + ".dbim" };
                if (TestBoites.Dlg(d) != true) return;
                _fichier = d.FileName;
            }
            try { _projet.Enregistrer(_fichier); _sale = false; _etat.Text = "Enregistré : " + _fichier; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Enregistrer"); }
        }

        string Demander(string titre, string defaut = "")
        {
            if (_autoRep) { DialogueVu("saisie : " + titre); return string.IsNullOrEmpty(defaut) ? "1" : defaut; }
            var f = new Window { Title = titre, Width = 340, Height = 130, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var t = new TextBox { Margin = new Thickness(12, 12, 12, 6), Text = defaut };
            var ok = new Button { Content = "OK", Width = 80, Margin = new Thickness(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) => f.DialogResult = true;
            var p = new StackPanel(); p.Children.Add(t); p.Children.Add(ok);
            f.Content = p;
            t.Focus(); t.SelectAll();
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
            AjouterObjet(o);
        }

        void Supprimer(Objet o)
        {
            if (_selIds.Count == 0) { SupprimerItem(_selItem); return; }
            SupprimerSelection();
        }

        /// <summary>Envoie aux autres l'état complet d'un objet (création, déplacement, modification).</summary>
        void Diffuser(Objet o)
        {
            _sale = true; _objetsSales.Add(o.Id);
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
            CreerNiveauxAuto(); CreerFamillesAuto();
            foreach (Objet o in _projet.Objets) AssurerAncre(o);
            _annuler.Clear(); _refaire.Clear(); _selIds.Clear(); _sel = null;
            MajBoutonsHistorique();
            _ouvertes.Clear(); _ongletActif = null; _lentille = null; MajOnglets();
            if (_pret) { EnvoyerGeo(); EnvoyerScene(); }
            RemplirArbre();
            MajChamps();
            _etat.Text = _projet.Objets.Count + " objet(s)." + (_moi.EnLigne ? "  Espace partagé : " + _espace : "  Hors ligne.")
                + "   ·   clic gauche : tourner · clic droit : déplacer · molette : zoom · Z Q S D : avancer · clic : sélectionner · Ctrl+clic : ajouter · Suppr : supprimer";
        }

        // ---------- curseurs : un par utilisateur, en direct
        Curseur Curs(string cle, string nom, string icone, string couleur)
        {
            Curseur c;
            if (_curseurs.TryGetValue(cle, out c)) return c;
            c = new Curseur { Cle = cle, Nom = nom, Icone = icone ?? "", Couleur = couleur };
            _curseurs[cle] = c;
            return c;
        }

        void RetirerCurseur(string cle) { _curseurs.Remove(cle); }

        void AnimerCurseurs()
        {
            foreach (Curseur c in _curseurs.Values)
            {
                if (!c.Init) continue;
                c.Pos = new Point3D(c.Pos.X + (c.Cible.X - c.Pos.X) * 0.25, c.Pos.Y + (c.Cible.Y - c.Pos.Y) * 0.25, c.Pos.Z + (c.Cible.Z - c.Pos.Z) * 0.25);
            }
            if (_pret) EnvoyerCurseurs();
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
                string final = Path.Combine(_dossierPresence, _moi.Id + ".json"), tmp = Path.Combine(_dossierPresence, _moi.Id + ".tmp"), json = JsonSerializer.Serialize(pr);
                if (_ecrPres) return; _ecrPres = true;
                // le disque n'est jamais attendu par l'interface
                Task.Run(() => { try { File.WriteAllText(tmp, json); File.Move(tmp, final, true); } catch { } finally { _ecrPres = false; } });
            }
            catch { }
        }
        bool _ecrPres, _lecPres;
        volatile List<Presence> _presLues;

        void LirePresences()
        {
            try
            {
                var actifs = new List<string>();
                if (!_lecPres)
                {
                    _lecPres = true;   // lecture des fichiers de présence hors du fil de l'interface
                    Task.Run(() =>
                    {
                        var l = new List<Presence>();
                        try
                        {
                            if (Directory.Exists(_dossierPresence))
                                foreach (string f in Directory.GetFiles(_dossierPresence, "*.json"))
                                {
                                    try { var p = JsonSerializer.Deserialize<Presence>(File.ReadAllText(f), Json); if (p != null) l.Add(p); } catch { }
                                }
                        }
                        catch { }
                        _presLues = l; _lecPres = false;
                    });
                }
                var lues = _presLues;
                if (lues != null)
                    foreach (Presence pr in lues)
                    {
                        if (pr.Id == _moi.Id) continue;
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

        readonly Queue<Tuple<string, string>> _fileEvt = new Queue<Tuple<string, string>>();
        bool _ecritureEnCours;

        void VideFileEvenements()
        {
            while (true)
            {
                var lot = new List<Tuple<string, string>>();
                lock (_fileEvt) { if (_fileEvt.Count == 0) { _ecritureEnCours = false; return; } while (_fileEvt.Count > 0) lot.Add(_fileEvt.Dequeue()); }
                foreach (var g in lot.GroupBy(x => x.Item1))
                    try { File.AppendAllText(g.Key, string.Concat(g.Select(x => x.Item2)), new UTF8Encoding(false)); } catch { }
            }
        }

        /// <summary>À la fermeture : écrit ce qui reste en attente.</summary>
        void ViderEvenementsMaintenant()
        {
            List<Tuple<string, string>> lot;
            lock (_fileEvt) { lot = _fileEvt.ToList(); _fileEvt.Clear(); }
            foreach (var g in lot.GroupBy(x => x.Item1))
                try { File.AppendAllText(g.Key, string.Concat(g.Select(x => x.Item2)), new UTF8Encoding(false)); } catch { }
        }

        void Emettre(Evenement ev)
        {
            try
            {
                ev.Source = _moi.Id; ev.Qui = _moi.Pseudo; ev.Icone = _moi.Icone; ev.Couleur = _moi.Couleur; ev.T = DateTime.UtcNow.Ticks;
                // écriture hors du fil de l'interface (le disque et l'antivirus ne doivent jamais ralentir un geste)
                lock (_fileEvt) { _fileEvt.Enqueue(Tuple.Create(_fichierEvt, JsonSerializer.Serialize(ev) + "\n")); if (_ecritureEnCours) return; _ecritureEnCours = true; }
                System.Threading.Tasks.Task.Run(() => VideFileEvenements());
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
                        AssurerAncre(neuf);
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
                        _selIds.Remove(o.Id);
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
