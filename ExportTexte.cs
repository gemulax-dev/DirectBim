using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace DirectBim
{
    /// <summary>Export d'un tableau en texte délimité, avec les options de la boîte « Exporter la nomenclature » de Revit : séparateur de champs (tabulation, espace, virgule, point-virgule) et qualificatif de texte (aucun, apostrophe, guillemet).</summary>
    public static class ExportTexte
    {
        public static readonly string[] Separateurs = { "Point-virgule", "Virgule", "Tabulation", "Espace" };
        public static readonly string[] Qualificatifs = { "Guillemet", "Apostrophe", "Aucun" };

        static string Sep(string s) { return s == "Virgule" ? "," : s == "Tabulation" ? "\t" : s == "Espace" ? " " : ";"; }
        static string Qual(string q) { return q == "Apostrophe" ? "'" : q == "Aucun" ? "" : "\""; }

        public static string Ecrire(IEnumerable<string[]> lignes, string separateur, string qualificatif)
        {
            string sep = Sep(separateur), q = Qual(qualificatif);
            var sb = new StringBuilder();
            foreach (var l in lignes)
                sb.Append(string.Join(sep, l.Select(c => q.Length == 0 ? (c ?? "").Replace("\r", " ").Replace("\n", " ") : q + (c ?? "").Replace(q, q + q).Replace("\r", " ").Replace("\n", " ") + q))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Petite boîte à deux listes ; retourne null si annulée.</summary>
        public static string[] Demander(Window parent)
        {
            string[] res = null;
            var w = new Window { Title = "Exporter la nomenclature", Width = 320, SizeToContent = SizeToContent.Height, Owner = parent, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var cs = new ComboBox { ItemsSource = Separateurs, SelectedIndex = 0, Margin = new Thickness(0, 2, 0, 8) };
            var cq = new ComboBox { ItemsSource = Qualificatifs, SelectedIndex = 0, Margin = new Thickness(0, 2, 0, 8) };
            var ok = new Button { Content = "OK", IsDefault = true, Padding = new Thickness(16, 3, 16, 3), HorizontalAlignment = HorizontalAlignment.Right };
            ok.Click += (s, e) => { res = new[] { (string)cs.SelectedItem, (string)cq.SelectedItem }; w.Close(); };
            var p = new StackPanel { Margin = new Thickness(12) };
            p.Children.Add(new TextBlock { Text = "Séparateur de champs" }); p.Children.Add(cs);
            p.Children.Add(new TextBlock { Text = "Qualificatif de texte" }); p.Children.Add(cq); p.Children.Add(ok);
            w.Content = p; w.ShowDialog();
            return res;
        }
    }
}
