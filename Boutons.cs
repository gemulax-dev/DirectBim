using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace DirectBim
{
    /// <summary>En mode test des boutons, les boîtes « ouvrir / enregistrer / dossier » ne s'ouvrent pas : on note leur titre et on répond « annulé ».</summary>
    static class TestBoites
    {
        public static bool Actif;
        public static readonly List<string> Vus = new List<string>();
        public static bool? Dlg(Microsoft.Win32.CommonDialog d)
        {
            if (!Actif) return d.ShowDialog();
            string titre = (d as Microsoft.Win32.FileDialog) != null ? ((Microsoft.Win32.FileDialog)d).Title : (d as Microsoft.Win32.OpenFolderDialog) != null ? ((Microsoft.Win32.OpenFolderDialog)d).Title : "";
            Vus.Add("boîte fichier : " + titre);
            return false;
        }
    }

    /// <summary>Fonctions Windows pour le test des boutons : vrai clic de souris et fermeture des boîtes de dialogue système (ouvrir, enregistrer, MessageBox).</summary>
    static class NatifBoutons
    {
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, StringBuilder l, uint flags, uint ms, out IntPtr res);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

        static string Classe(IntPtr h) { var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
        // texte lu par WM_GETTEXT avec délai : ne bloque pas si la fenêtre (autre fil) est occupée ou en train de se fermer
        static string Texte(IntPtr h) { var sb = new StringBuilder(1024); IntPtr r; SendMessageTimeout(h, 0x000D, (IntPtr)1024, sb, 0x0002, 150, out r); return sb.ToString(); }

        /// <summary>Boîtes de dialogue système (classe #32770) visibles de ce processus : titre et texte.</summary>
        public static List<Tuple<IntPtr, string>> Dialogues()
        {
            var res = new List<Tuple<IntPtr, string>>();
            uint moi = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows((h, p) =>
            {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid != moi || !IsWindowVisible(h) || Classe(h) != "#32770") return true;
                var txt = new StringBuilder(Texte(h));
                uint pid2; uint tid = GetWindowThreadProcessId(h, out pid2);
                EnumChildWindows(h, (c, q) => { if (Classe(c) == "Static" && GetWindowThreadProcessId(c, out pid2) == tid) { string s = Texte(c); if (s.Length > 0) txt.Append(" / ").Append(s); } return true; }, IntPtr.Zero);
                res.Add(Tuple.Create(h, txt.ToString()));
                return true;
            }, IntPtr.Zero);
            return res;
        }

        /// <summary>Ferme la boîte : fermeture normale, sinon « Non » (Oui / Non) puis « Annuler ». Jamais « Oui ».</summary>
        public static void Fermer(IntPtr h, int essai, bool fichier)
        {
            PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);                                        // WM_CLOSE
            if (essai >= 1) { PostMessage(h, 0x0111, (IntPtr)7, IntPtr.Zero); PostMessage(h, 0x0111, (IntPtr)2, IntPtr.Zero); }   // IDNO puis IDCANCEL
            if (essai >= 3 && !fichier) PostMessage(h, 0x0111, (IntPtr)1, IntPtr.Zero);              // IDOK : seulement pour une MessageBox à un bouton, JAMAIS pour ouvrir / enregistrer (ce serait valider)
        }

        /// <summary>Vraie touche Échap.</summary>
        public static void Echap() { keybd_event(0x1B, 0, 0, UIntPtr.Zero); keybd_event(0x1B, 0, 0x0002, UIntPtr.Zero); }

        /// <summary>Vrai clic gauche de la souris à un point de l'écran (pixels).</summary>
        public static void Clic(int x, int y)
        {
            SetCursorPos(x, y);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);   // bouton gauche enfoncé
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);   // relâché
        }
    }

    /// <summary>Passe « chaque bouton » (« DirectBIM.exe --test projet.dbim dossier boutons ») : pour chaque bouton du ruban, vérifie qu'il est visible et qu'un clic de souris l'atteint (rien ne le couvre),
    /// fait un VRAI clic de souris, puis dit ce qui s'est passé : exception, boîte ouverte, changement d'état, ou rien. Les boîtes de saisie répondent seules ; les boîtes système sont fermées ;
    /// les boutons des fenêtres ouvertes sont cliqués à leur tour. Résultat : boutons.txt (une ligne par bouton).</summary>
    public partial class Fenetre
    {
        internal bool _autoRep;
        internal int _nbEnvois;
        readonly List<string> _dlgVus = TestBoites.Vus, _exAsync = new List<string>();
        readonly HashSet<Window> _fenTraitees = new HashSet<Window>();
        readonly HashSet<string> _fenExplorees = new HashSet<string>();
        readonly HashSet<IntPtr> _natifsVus = new HashSet<IntPtr>();
        readonly Dictionary<IntPtr, int> _essaisNatifs = new Dictionary<IntPtr, int>();
        TabControl _rubanCtl;
        List<string> _lignesBoutons = new List<string>();
        bool _explorer;
        volatile string _etapeB = ""; long _pasB;
        void PasB(string s) { _etapeB = s; _pasB = Environment.TickCount64; }

        void DialogueVu(string s) { _dlgVus.Add(s); }

        string Instantane()
        {
            return string.Join("|", _projet.Objets.Count, _projet.Items.Count, _etat.Text, _selIds.Count, _annuler.Count, _refaire.Count, _nbEnvois, _ongletActif == null ? "" : _ongletActif.Id, OwnedWindows.Count, _projet.GetHashCode());
        }

        static string Libelle(Button b)
        {
            if (b.ToolTip is string s && s.Length > 0) return s;
            string dernier = "";
            Action<object> parcours = null;
            parcours = o => { if (o is TextBlock tb && tb.Text.Length > 0) dernier = tb.Text; if (o is DependencyObject d) foreach (object c in LogicalTreeHelper.GetChildren(d)) parcours(c); };
            parcours(b.Content ?? "");
            if (dernier.Length == 0 && b.Content is string cs) dernier = cs;
            return dernier;
        }

        static IEnumerable<Button> Boutons(DependencyObject racine)
        {
            foreach (object c in LogicalTreeHelper.GetChildren(racine))
            {
                if (c is Button b) yield return b;
                else if (c is DependencyObject d) foreach (Button x in Boutons(d)) yield return x;
            }
        }

        /// <summary>Appelée toutes les 250 ms : ferme les boîtes système, répond aux fenêtres WPF (en cliquant d'abord leurs boutons) et note ce qui s'est ouvert.</summary>
        void GardeDialogues()
        {
            foreach (var d in NatifBoutons.Dialogues())
            {
                if (_natifsVus.Add(d.Item1)) _dlgVus.Add("boîte système : " + d.Item2);
                int essai; _essaisNatifs.TryGetValue(d.Item1, out essai); _essaisNatifs[d.Item1] = essai + 1;
                NatifBoutons.Fermer(d.Item1, essai, d.Item2.Contains("Namespace Tree Control") || d.Item2.Contains("&name"));
            }
            foreach (Window w in Application.Current.Windows.Cast<Window>().ToList())
            {
                if (w == this || !w.IsVisible || !_fenTraitees.Add(w)) continue;
                string cle = w.GetType().Name + " « " + w.Title + " »";
                _dlgVus.Add("fenêtre : " + cle);
                if (_explorer && _fenExplorees.Add(cle))
                {
                    var tous = Boutons(w).Where(b => b.IsEnabled).Take(40).ToList();
                    foreach (Button b in tous)
                    {
                        string lib = Libelle(b);
                        if (new[] { "OK", "Annuler", "Fermer", "✕", "Cancel" }.Contains(lib)) continue;
                        string avant = Instantane(); int nd = _dlgVus.Count;
                        string res;
                        try { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b)); res = (Instantane() != avant || _dlgVus.Count != nd) ? "OK" : "SANS EFFET"; }
                        catch (Exception ex) { res = "EXCEPTION " + ex.GetType().Name + " " + ex.Message.Replace("\n", " "); }
                        _lignesBoutons.Add(res + " | fenêtre « " + w.Title + " » | " + lib);
                    }
                }
                try { w.DialogResult = false; } catch { try { w.Close(); } catch { } }
            }
        }

        public void AutotestBoutons(string dbim, string sortie)
        {
            Directory.CreateDirectory(sortie);
            var rapport = new StringBuilder();
            Action<string> note = t => { rapport.AppendLine(DateTime.Now.ToString("HH:mm:ss") + "  " + t); try { File.WriteAllText(Path.Combine(sortie, "rapport.txt"), rapport.ToString()); } catch { } };
            NoteTest = note;
            _test = true; _autoRep = true; _explorer = true; TestBoites.Actif = true;
            Application.Current.DispatcherUnhandledException += (s, e) => { _exAsync.Add(e.Exception.GetType().Name + " " + e.Exception.Message.Replace("\n", " ")); };
            var garde = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            garde.Tick += (s, e) => { try { GardeDialogues(); } catch (Exception ex) { note("garde : " + ex.Message); } };
            garde.Start();
            PasB("démarrage");
            var veille = new System.Threading.Thread(() =>
            {
                while (true)
                {
                    System.Threading.Thread.Sleep(3000);
                    if (Environment.TickCount64 - _pasB > 240000)
                    {
                        try { File.WriteAllText(Path.Combine(sortie, "bloque.txt"), "BLOQUÉ depuis plus de 240 s à l'étape : " + _etapeB + "\n" + string.Join("\n", _lignesBoutons.ToArray())); } catch { }
                        try { File.WriteAllText(Path.Combine(sortie, "etape-999-bloque.txt"), "x"); } catch { }
                        System.Threading.Thread.Sleep(5000);   // laisse la CI prendre une capture de l'écran bloqué
                        Environment.Exit(3);
                    }
                }
            }) { IsBackground = true };
            veille.Start();

            int etat = 0, i = 0, reels = 0, repli = 0, j = 0, pointVue = 0; bool occupe = false, attente = false, clicRecu = false, calme = false;
            var outils = new List<int>(); string avantEtat = ""; int a0 = 0, o0 = 0, it0 = 0; Item planTest = null;
            DateTime debut = DateTime.Now, depuis = DateTime.Now, clicA = DateTime.Now;
            var liste = new List<Tuple<TabItem, Button, string>>();
            string avant = "", tab = ""; Projet base0 = null; bool repliFait = false;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            Action<string, string, string> ecrire = (statut, lib, detail) =>
            {
                string l = statut + " | " + tab + " | " + lib + (detail.Length > 0 ? " | " + detail : "");
                _lignesBoutons.Add(l); note(l);
            };
            Action charger = () =>
            {
                PasB("charger : Projet.Charger"); _projet = Projet.Charger(dbim); _fichier = dbim; base0 = _projet; _sel = null; _selItem = null; _dossierSel = "";
                PasB("charger : niveaux et ancres"); CreerNiveauxAuto(); foreach (Objet oo in _projet.Objets) AssurerAncre(oo);
                _annuler.Clear(); _refaire.Clear(); _selIds.Clear();
                PasB("charger : EnvoyerGeo"); EnvoyerGeo(); PasB("charger : EnvoyerScene"); EnvoyerScene(); PasB("charger : RemplirArbre"); RemplirArbre(); PasB("charger : MajChamps"); MajChamps(); PasB("charger : Cadrer"); Cadrer();
            };
            t.Tick += (s, e) =>
            {
                if (occupe) return;
                occupe = true; PasB("tick");
                try
                {
                    double sec = (DateTime.Now - depuis).TotalSeconds;
                    if ((DateTime.Now - debut).TotalSeconds > 1400) { note("DELAI DEPASSE"); etat = 9; }
                    if (etat == 0 && !_pret) PasB("attente de la page 3D (_pret faux)");
                    if (etat == 0 && _pret)
                    {
                        charger();
                        note("projet ouvert : " + _projet.Objets.Count + " objets");
                        etat = 1; depuis = DateTime.Now;
                    }
                    else if (etat == 1 && sec > 8)
                    {
                        foreach (TabItem ti in _rubanCtl.Items.OfType<TabItem>())
                            foreach (Button b in Boutons((DependencyObject)ti.Content)) liste.Add(Tuple.Create(ti, b, Libelle(b)));
                        note("boutons du ruban : " + liste.Count);
                        etat = 2; depuis = DateTime.Now;
                    }
                    else if (etat == 2)
                    {
                        if (attente)
                        {
                            double ms = (DateTime.Now - clicA).TotalMilliseconds;
                            if (ms < 1300 || (!calme && ms < 6000)) return;   // l'interface répond lentement : on attend qu'elle soit au repos
                            var cur = liste[i]; string lib = cur.Item3;
                            if (!clicRecu && !repliFait)
                            {
                                // le vrai clic n'a rien déclenché : on le dit, puis on appelle quand même le gestionnaire pour tester ce qu'il fait
                                repliFait = true; repli++;
                                try { cur.Item2.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, cur.Item2)); } catch (Exception ex) { _exAsync.Add(ex.GetType().Name + " " + ex.Message.Replace("\n", " ")); }
                                clicA = DateTime.Now; return;
                            }
                            PasB("mesure après " + lib); string apres = Instantane(); bool change = apres != avant || _dlgVus.Count > 0;
                            string det = (_dlgVus.Count > 0 ? "ouvre : " + string.Join(" ; ", _dlgVus.Distinct()) : "") + (change && _dlgVus.Count == 0 ? "état modifié : " + _etat.Text.Replace("\n", " ") : "");
                            if (!clicRecu) det = "CLIC SOURIS NON REÇU (gestionnaire appelé à la main) ; " + det; else reels++;
                            if (det.Contains("clique dans la vue") || det.Contains("Pose :")) outils.Add(i);
                            string statut = _exAsync.Count > 0 ? "EXCEPTION" : !clicRecu ? "CLIC MORT" : change ? "OK" : "SANS EFFET";
                            if (_exAsync.Count > 0) det += " ; " + string.Join(" ; ", _exAsync);
                            ecrire(statut, lib, det);
                            if (statut != "OK") { try { File.WriteAllText(Path.Combine(sortie, "etape-" + (i + 100) + "-" + statut.Replace(' ', '-') + ".txt"), lib); } catch { } }
                            attente = false; i++; return;
                        }
                        if (i >= liste.Count) { etat = outils.Count > 0 ? 3 : 9; j = 0; depuis = DateTime.Now; note("outils à essayer dans la vue : " + outils.Count); }
                        else
                        {
                            var cur = liste[i]; Button b = cur.Item2; string lib = cur.Item3;
                            tab = Convert.ToString(cur.Item1.Header); PasB("préparation de " + tab + " / " + lib);
                            if (_projet != base0 || _projet.Objets.Count == 0) { note("rechargement du projet de départ"); charger(); }
                            PasB("ActiverOnglet(null) avant " + lib); ActiverOnglet(null);
                            Objet o = _projet.Objets.FirstOrDefault(x => !Parasite(x));
                            PasB("Selectionner avant " + lib); if (o != null) Selectionner(o);
                            _dlgVus.Clear(); _exAsync.Clear(); _natifsVus.Clear(); _fenTraitees.Clear(); repliFait = false; clicRecu = false;
                            PasB("mise en page avant " + lib); _rubanCtl.SelectedItem = cur.Item1; UpdateLayout(); b.BringIntoView(); UpdateLayout();
                            // un clic de souris atteint-il vraiment ce bouton ?
                            string probleme = "";
                            if (!b.IsEnabled) probleme = "bouton grisé";
                            else if (!b.IsVisible || b.ActualWidth < 4 || b.ActualHeight < 4) probleme = "bouton invisible ou de taille nulle";
                            else
                            {
                                var centre = new Point(b.ActualWidth / 2, b.ActualHeight / 2);
                                Point pf = b.TranslatePoint(centre, this);
                                var r = VisualTreeHelper.HitTest(this, pf);
                                DependencyObject v = r == null ? null : r.VisualHit;
                                var parent = v; while (parent != null && parent != b) parent = (parent is Visual || parent is System.Windows.Media.Media3D.Visual3D) ? VisualTreeHelper.GetParent(parent) : LogicalTreeHelper.GetParent(parent);
                                if (r == null) probleme = "hors de la fenêtre (point " + (int)pf.X + "," + (int)pf.Y + ")";
                                else if (parent != b) probleme = "COUVERT par " + v.GetType().Name;
                            }
                            if (probleme.Length > 0) { ecrire("INCLIQUABLE", lib, probleme); i++; return; }
                            RoutedEventHandler marque = null; marque = (x, y) => { clicRecu = true; };
                            b.Click += marque;
                            avant = Instantane();
                            Activate();
                            Point ecran = b.PointToScreen(new Point(b.ActualWidth / 2, b.ActualHeight / 2));
                            note("-> clic : " + tab + " / " + lib); PasB("clic sur " + lib);
                            calme = false; Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => { calme = true; }));
                            NatifBoutons.Clic((int)ecran.X, (int)ecran.Y);
                            clicA = DateTime.Now; attente = true;
                        }
                    }
                    else if (etat == 3)
                    {
                        // outils de pose : on active l'outil avec un vrai clic, puis on clique 3 fois dans le plan, comme un utilisateur
                        if (j >= outils.Count) etat = 9;
                        else
                        {
                            var cur = liste[outils[j]]; Button b = cur.Item2; tab = Convert.ToString(cur.Item1.Header); PasB("outil " + cur.Item3);
                            if (_projet != base0 || _projet.Objets.Count == 0) { charger(); }
                            planTest = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D") == "Plan" && x.Nom.Contains("PlanNiveauPasserelle")) ?? _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D") == "Plan");
                            if (planTest != null && _ongletActif != planTest) OuvrirVue(planTest);
                            Objet o = _projet.Objets.FirstOrDefault(x => !Parasite(x));
                            if (o != null) Selectionner(o);
                            _dlgVus.Clear(); _exAsync.Clear(); _fenTraitees.Clear();
                            _rubanCtl.SelectedItem = cur.Item1; UpdateLayout(); b.BringIntoView(); UpdateLayout();
                            Activate(); Point ec = b.PointToScreen(new Point(b.ActualWidth / 2, b.ActualHeight / 2));
                            note("-> outil : " + tab + " / " + cur.Item3); NatifBoutons.Clic((int)ec.X, (int)ec.Y);
                            clicA = DateTime.Now; pointVue = 0; etat = 4;
                        }
                    }
                    else if (etat == 4)
                    {
                        double ms = (DateTime.Now - clicA).TotalMilliseconds;
                        if (ms < 1500) return;
                        if (pointVue == 0) { avantEtat = _etat.Text; a0 = _annuler.Count; o0 = _projet.Objets.Count; it0 = _projet.Items.Count; }
                        if (pointVue < 3)
                        {
                            Point c0 = _web.PointToScreen(new Point(_web.ActualWidth / 2, _web.ActualHeight / 2));
                            int[,] dec = { { -90, -40 }, { 90, -40 }, { 90, 50 } };
                            Activate(); NatifBoutons.Clic((int)c0.X + dec[pointVue, 0], (int)c0.Y + dec[pointVue, 1]);
                            pointVue++; clicA = DateTime.Now.AddMilliseconds(800); return;
                        }
                        // laisse l'interface finir, puis mesure
                        etat = 5; clicA = DateTime.Now;
                    }
                    else if (etat == 5)
                    {
                        if ((DateTime.Now - clicA).TotalMilliseconds < 2000) return;
                        var cur = liste[outils[j]];
                        int da = _annuler.Count - a0, dobj = _projet.Objets.Count - o0, dit = _projet.Items.Count - it0;
                        string statut = da > 0 || dobj != 0 || dit != 0 ? "POSE OK" : "VUE SANS EFFET";
                        string det = "modifications annulables +" + da + ", objets " + (dobj >= 0 ? "+" : "") + dobj + ", éléments " + (dit >= 0 ? "+" : "") + dit + " ; état avant « " + avantEtat.Replace("\n", " ") + " », après « " + _etat.Text.Replace("\n", " ") + " »" + (_exAsync.Count > 0 ? " ; EXCEPTION " + string.Join(" ; ", _exAsync) : "");
                        if (_exAsync.Count > 0) statut = "EXCEPTION";
                        ecrire(statut, cur.Item3, det);
                        if (statut != "POSE OK") { try { File.WriteAllText(Path.Combine(sortie, "etape-" + (j + 300) + "-" + statut.Replace(' ', '-') + ".txt"), cur.Item3); } catch { } }
                        NatifBoutons.Echap();
                        j++; etat = 3;
                    }
                    if (etat == 9)
                    {
                        t.Stop(); garde.Stop();
                        var res = new StringBuilder();
                        foreach (var g in _lignesBoutons.GroupBy(l => l.Split('|')[0].Trim()).OrderBy(g => g.Key)) res.AppendLine(g.Key + " : " + g.Count());
                        res.AppendLine("clics de souris reçus : " + reels + " ; replis (clic non reçu) : " + repli);
                        res.AppendLine();
                        foreach (string l in _lignesBoutons.OrderBy(l => l.StartsWith("OK") ? 1 : 0)) res.AppendLine(l);
                        try { File.WriteAllText(Path.Combine(sortie, "boutons.txt"), res.ToString()); } catch { }
                        note("FIN : " + res.ToString().Split('\n')[0]);
                        Fin(t);
                        etat = 10;
                    }
                }
                catch (Exception ex) { note("ECHEC passe boutons : " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace); etat = 9; }
                finally { occupe = false; }
            };
            t.Start();
        }
    }
}
