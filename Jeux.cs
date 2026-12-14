using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DirectBim
{
    /// <summary>
    /// Jeux de planches enregistrés pour l'export PDF (genre « jeu »). Source Autodesk : « Work with View/Sheet Sets for Export » (créer, renommer,
    /// supprimer, dupliquer un jeu ; cocher les vues et planches à y mettre ; le jeu se réutilise ensuite à l'export).
    /// SUPPOSITIONS : le jeu ne contient que des planches (pas de vues) ; il les liste par numéro (à défaut par nom) dans le paramètre « Planches »,
    /// séparés par « ; » ; l'ordre du texte est l'ordre des pages du PDF (l'aide consultée ne décrit pas l'ordre d'impression) ; une planche renommée
    /// ou supprimée est ignorée sans message ; pas de jeu « en cours » (&lt;in-session&gt;).
    /// </summary>
    public partial class Fenetre
    {
        internal const string GenreJeu = "jeu";

        /// <summary>Planches d'un jeu, dans l'ordre du texte ; une entrée inconnue ou déjà vue est ignorée.</summary>
        internal static List<Item> PlanchesDuJeu(IEnumerable<Item> items, Item jeu)
        {
            var planches = items.Where(i => i.Genre == "planche").ToList();
            var res = new List<Item>();
            foreach (string brut in (jeu.Valeur("Planches", "") ?? "").Split(';'))
            {
                string cle = brut.Trim(); if (cle.Length == 0) continue;
                Item p = planches.FirstOrDefault(x => string.Equals((x.Valeur("Numéro", "") ?? "").Trim(), cle, StringComparison.OrdinalIgnoreCase))
                      ?? planches.FirstOrDefault(x => string.Equals(x.Nom, cle, StringComparison.OrdinalIgnoreCase));
                if (p != null && !res.Contains(p)) res.Add(p);
            }
            return res;
        }

        static string CleDePlanche(Item p) { string n = (p.Valeur("Numéro", "") ?? "").Trim(); return n.Length > 0 ? n : p.Nom; }

        /// <summary>Bouton « Nouveau jeu » : nom, puis cases à cocher des planches (dans l'ordre des numéros).</summary>
        void NouveauJeu()
        {
            var planches = _projet.Items.Where(i => i.Genre == "planche").OrderBy(i => i.Valeur("Numéro", ""), new Naturel()).ThenBy(i => i.Nom, new Naturel()).ToList();
            if (planches.Count == 0) { _etat.Text = "Aucune planche à mettre dans un jeu."; return; }
            string nom = Demander(Lexique.De(GenreJeu).Singulier + " : nom");
            if (nom.Length == 0) return;
            var f = new Window { Title = nom, Width = 380, Height = 420, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var liste = new StackPanel { Margin = new Thickness(12) };
            var cases = planches.Select(p => new CheckBox { Content = CleDePlanche(p) + (CleDePlanche(p) == p.Nom ? "" : " - " + p.Nom), IsChecked = true, Margin = new Thickness(0, 2, 0, 2) }).ToList();
            foreach (var c in cases) liste.Children.Add(c);
            var ok = new Button { Content = "OK", Width = 80, Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) => f.DialogResult = true;
            var dock = new DockPanel(); DockPanel.SetDock(ok, Dock.Bottom); dock.Children.Add(ok);
            dock.Children.Add(new ScrollViewer { Content = liste });
            f.Content = dock;
            if (f.ShowDialog() != true) return;
            var it = new Item { Genre = GenreJeu, Nom = nom };
            it.Params["Planches"] = string.Join(";", planches.Where((p, i) => cases[i].IsChecked == true).Select(CleDePlanche));
            FinAjoutItem(it);
        }
    }
}
