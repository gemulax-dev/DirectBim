using System;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Semelles isolées (catégorie « Fondations », comme « Isolated Foundation » de Revit) : un clic = une semelle, section et épaisseur réglables
    /// (« Réglages semelle »). Une semelle est une instance d'une famille « Semelle L x P x H » créée à la demande (paramètres L, P, H) :
    /// pose, fantôme, rotation (Espace), annulation et IFC (IfcFooting PAD_FOOTING) passent par le mécanisme des familles.
    /// Source Autodesk : aide « Create an Isolated Foundation » (un clic dans un plan ou en 3D avec le type choisi ; « Aux quadrillages » et « Aux poteaux »
    /// pour en poser plusieurs d'un coup : PAS fait). Suppositions (l'aide ne les donne pas) : 1,2 x 1,2 m et 0,5 m d'épaisseur au départ,
    /// dessus de la semelle au niveau du plan de travail (elle descend dessous).
    /// </summary>
    public partial class Fenetre
    {
        double _semelleB = 1.2, _semelleP = 1.2, _semelleH = 0.5;

        static string NomSemelle(double b, double p, double h) { return "Semelle " + Math.Round(b * 1000).ToString("0") + " x " + Math.Round(p * 1000).ToString("0") + " x " + Math.Round(h * 1000).ToString("0"); }

        /// <summary>Famille de la semelle aux dimensions courantes, créée si elle n'existe pas encore.</summary>
        Item FamilleSemelle()
        {
            CreerFamillesAuto();
            string nom = NomSemelle(_semelleB, _semelleP, _semelleH);
            Item f = _projet.Items.FirstOrDefault(x => x.Genre == "famille" && x.Nom == nom);
            if (f != null) return f;
            f = new Item { Genre = "famille", Nom = nom };
            f.Params["Catégorie"] = "Fondations";
            f.Params["Paramètres"] = "L=" + _semelleB.ToString("0.###", Inv) + ";P=" + _semelleP.ToString("0.###", Inv) + ";H=" + _semelleH.ToString("0.###", Inv);
            f.Params["Parties"] = "0|0|-H|L|P|H|#8C8C8C";
            _projet.Items.Add(f);
            return f;
        }

        void OutilSemelle() { ChoisirOutil("fam:" + FamilleSemelle().Id); }

        /// <summary>Dimensions des prochaines semelles (largeur x profondeur x épaisseur, en mm), puis pose.</summary>
        void ReglagesSemelle()
        {
            string s = Demander("Semelle : largeur x profondeur x épaisseur en mm, actuellement " + Math.Round(_semelleB * 1000) + " x " + Math.Round(_semelleP * 1000) + " x " + Math.Round(_semelleH * 1000));
            if (string.IsNullOrWhiteSpace(s)) return;
            var m = System.Text.RegularExpressions.Regex.Match(s.Replace(',', '.'), @"^\s*(\d+(?:\.\d+)?)\s*[xX×*]\s*(\d+(?:\.\d+)?)\s*[xX×*]\s*(\d+(?:\.\d+)?)\s*$");
            double b, p, h; var st = System.Globalization.NumberStyles.Float;
            if (!m.Success || !double.TryParse(m.Groups[1].Value, st, Inv, out b) || !double.TryParse(m.Groups[2].Value, st, Inv, out p) || !double.TryParse(m.Groups[3].Value, st, Inv, out h)
                || b < 100 || p < 100 || h < 50 || b > 10000 || p > 10000 || h > 5000)
            { _etat.Text = "Dimensions non reconnues : écris par exemple 1200 x 1200 x 500 (en mm)."; return; }
            _semelleB = b / 1000; _semelleP = p / 1000; _semelleH = h / 1000;
            OutilSemelle();
        }
    }
}
