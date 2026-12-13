using System;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Poteaux (catégorie « Poteaux », comme « Structural Column » de Revit) : un clic = un poteau vertical posé sur le plan de travail,
    /// section largeur x profondeur réglable (« Section poteau »). Un poteau est une instance d'une famille « Poteau L x P » créée à la demande
    /// (paramètres L, P, H) : la pose, le fantôme, la rotation (Espace), l'annulation et l'IFC (IfcColumn) passent par le mécanisme des familles.
    /// Suppositions (pas de référence Autodesk lue) : section de départ 300 x 300 mm, hauteur de départ 3 m (paramètre H modifiable dans les propriétés),
    /// pas de niveau de sommet ni de décalage de sommet, pas de poteau incliné, pas de jonction avec les poutres.
    /// </summary>
    public partial class Fenetre
    {
        double _poteauB = 0.3, _poteauP = 0.3;   // valeurs de départ choisies par moi

        static string NomPoteau(double b, double p) { return "Poteau " + Math.Round(b * 1000).ToString("0") + " x " + Math.Round(p * 1000).ToString("0"); }

        /// <summary>Famille du poteau à la section courante, créée si elle n'existe pas encore.</summary>
        Item FamillePoteau()
        {
            CreerFamillesAuto();
            string nom = NomPoteau(_poteauB, _poteauP);
            Item f = _projet.Items.FirstOrDefault(x => x.Genre == "famille" && x.Nom == nom);
            if (f != null) return f;
            f = new Item { Genre = "famille", Nom = nom };
            f.Params["Catégorie"] = "Poteaux";
            f.Params["Paramètres"] = "L=" + _poteauB.ToString("0.###", Inv) + ";P=" + _poteauP.ToString("0.###", Inv) + ";H=3";
            f.Params["Parties"] = "0|0|0|L|P|H|#9AA3AD";
            _projet.Items.Add(f);
            return f;
        }

        void OutilPoteau() { ChoisirOutil("fam:" + FamillePoteau().Id); }

        /// <summary>Section des prochains poteaux, puis pose.</summary>
        void SectionPoteau()
        {
            string s = Demander("Section du poteau : largeur x profondeur en mm, actuellement " + Math.Round(_poteauB * 1000) + " x " + Math.Round(_poteauP * 1000));
            if (string.IsNullOrWhiteSpace(s)) return;
            var m = System.Text.RegularExpressions.Regex.Match(s.Replace(',', '.'), @"^\s*(\d+(?:\.\d+)?)\s*[xX×*]\s*(\d+(?:\.\d+)?)\s*$");
            double b, p;
            if (!m.Success || !double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, Inv, out b) || !double.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, Inv, out p) || b < 10 || p < 10 || b > 5000 || p > 5000)
            { _etat.Text = "Section non reconnue : écris par exemple 300 x 300 (en mm)."; return; }
            _poteauB = b / 1000; _poteauP = p / 1000;
            OutilPoteau();
        }
    }
}
