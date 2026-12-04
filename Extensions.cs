using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace DirectBim
{
    /// <summary>Ce qu'une extension peut faire dans DirectBIM. Les modifications passent par l'historique (annuler / rétablir) et sont diffusées aux autres utilisateurs.</summary>
    public interface IContexte
    {
        Projet Projet { get; }
        string Utilisateur { get; }
        IReadOnlyList<Objet> Selection { get; }
        void Modifier(string nom, IEnumerable<Objet> objets, Action<Objet> changer);
        void Creer(Objet objet);
        void Supprimer(IEnumerable<Objet> objets);
        void Message(string texte);
        void AjouterCommande(string titre, Action action);
    }

    /// <summary>Une extension : une classe publique avec un constructeur sans argument, dans une DLL placée dans %APPDATA%\DirectBIM\extensions.</summary>
    public interface IExtension
    {
        string Nom { get; }
        void Demarrer(IContexte contexte);
    }

    /// <summary>Outils fournis avec DirectBIM, écrits avec la même API que les extensions de l'utilisateur.</summary>
    public class OutilsIntegres : IExtension
    {
        public string Nom { get { return "Outils intégrés"; } }

        public void Demarrer(IContexte c)
        {
            c.AjouterCommande("Aligner la sélection sur la grille (5 cm)", () =>
            {
                if (c.Selection.Count == 0) { c.Message("Sélectionne d'abord des objets."); return; }
                Func<double, double> g = v => Math.Round(v / 0.05) * 0.05;
                c.Modifier("Aligner sur la grille", c.Selection, o =>
                {
                    double dx = g(o.X) - o.X, dy = g(o.Y) - o.Y;
                    o.X += dx; o.Y += dy;
                    if (o.EstCdc) { o.X2 += dx; o.Y2 += dy; }
                });
            });
            c.AjouterCommande("Poser la sélection sur le sol (Z = 0)", () =>
            {
                if (c.Selection.Count == 0) { c.Message("Sélectionne d'abord des objets."); return; }
                c.Modifier("Poser sur le sol", c.Selection, o =>
                {
                    double dz = -o.Z;
                    o.Z += dz;
                    if (o.EstCdc) o.Z2 += dz;
                });
            });
        }
    }

    public static class Extensions
    {
        public static string Dossier()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "extensions");
        }

        /// <summary>Charge les extensions intégrées puis celles de l'utilisateur. Retourne les messages d'erreur éventuels.</summary>
        public static List<string> Charger(IContexte contexte)
        {
            var erreurs = new List<string>();
            var liste = new List<IExtension> { new OutilsIntegres() };
            try
            {
                Directory.CreateDirectory(Dossier());
                foreach (string dll in Directory.GetFiles(Dossier(), "*.dll"))
                {
                    try
                    {
                        Assembly a = Assembly.LoadFrom(dll);
                        foreach (Type t in a.GetTypes().Where(x => typeof(IExtension).IsAssignableFrom(x) && !x.IsAbstract && !x.IsInterface))
                            liste.Add((IExtension)Activator.CreateInstance(t));
                    }
                    catch (Exception ex) { erreurs.Add(Path.GetFileName(dll) + " : " + ex.Message); }
                }
            }
            catch (Exception ex) { erreurs.Add(ex.Message); }
            foreach (IExtension e in liste)
            {
                try { e.Demarrer(contexte); }
                catch (Exception ex) { erreurs.Add(e.Nom + " : " + ex.Message); }
            }
            return erreurs;
        }
    }

    public partial class Fenetre
    {
        readonly List<Tuple<string, Action>> _commandes = new List<Tuple<string, Action>>();

        class Contexte : IContexte
        {
            readonly Fenetre _f;
            public Contexte(Fenetre f) { _f = f; }
            public Projet Projet { get { return _f._projet; } }
            public string Utilisateur { get { return _f._moi.Pseudo; } }
            public IReadOnlyList<Objet> Selection { get { return _f._selIds.Select(_f.Trouver).Where(o => o != null).ToList(); } }
            public void Modifier(string nom, IEnumerable<Objet> objets, Action<Objet> changer) { _f.Modifier(nom, objets, changer); }
            public void Creer(Objet objet) { _f.AjouterObjet(objet); }
            public void Supprimer(IEnumerable<Objet> objets)
            {
                _f._selIds.Clear();
                _f._selIds.AddRange(objets.Select(o => o.Id));
                _f.SupprimerSelection();
            }
            public void Message(string texte) { _f._etat.Text = texte; }
            public void AjouterCommande(string titre, Action action) { _f._commandes.Add(Tuple.Create(titre, action)); }
        }

        void ChargerExtensions()
        {
            List<string> erreurs = Extensions.Charger(new Contexte(this));
            if (erreurs.Count > 0) _etat.Text = "Extensions : " + string.Join(" | ", erreurs);
        }

        void MenuExtensions(Button b)
        {
            var m = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var c in _commandes)
            {
                Action a = c.Item2;
                var mi = new MenuItem { Header = c.Item1 };
                mi.Click += (s, e) => { try { a(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Extension"); } };
                m.Items.Add(mi);
            }
            m.Items.Add(new Separator());
            var dossier = new MenuItem { Header = "Ouvrir le dossier des extensions…" };
            dossier.Click += (s, e) => { try { Directory.CreateDirectory(Extensions.Dossier()); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Extensions.Dossier()) { UseShellExecute = true }); } catch { } };
            m.Items.Add(dossier);
            m.IsOpen = true;
        }
    }
}
