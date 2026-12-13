using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Escalier droit (catégorie « Escaliers », comme « Stair » de Revit) : deux clics = début de la volée puis direction.
    /// Source Autodesk (aide « Stair Component Instance Properties » et « Run Component Instance Properties », lues) : niveau de base, niveau supérieur
    /// (par défaut le niveau au-dessus ; sans niveau au-dessus l'escalier est « non connecté » et sa hauteur se règle à la main), « Desired Number of Risers »
    /// calculé d'après la hauteur entre niveaux, « Actual Riser Height » ≤ hauteur de contremarche maximale du type, « Actual Tread Depth » (giron),
    /// « Actual Run Width » (largeur de la volée).
    /// SUPPOSITIONS (pas de référence) : contremarche maximale 0,18 m, giron 0,28 m, largeur 1,00 m (valeurs de départ à moi) ; nombre de contremarches = hauteur / contremarche max arrondi
    /// au supérieur, N - 1 marches (la dernière contremarche arrive au niveau supérieur) ; le deuxième clic ne donne que la direction, la longueur de la volée est (N - 1) x giron ;
    /// le premier clic est l'axe de la volée ; sans niveau au-dessus, hauteur de 3 m ; escalier droit seulement (pas de palier, de volée en L ou en U, de limon, de garde-corps) ;
    /// raccourci ST (non vérifié). Chaque marche est un bloc plein (objet à axe, catégorie « Escaliers ») ; toutes les marches d'un escalier portent le même paramètre « Escalier » ;
    /// l'escalier créé est sélectionné en entier. Export IFC : un seul IfcStairFlight.
    /// </summary>
    public partial class Fenetre
    {
        double _escLarg = 1.0, _escGiron = 0.28, _escContreMax = 0.18;

        static bool EstEscalier(Objet o) { string c; return o != null && o.EstCdc && o.Params.TryGetValue("Catégorie", out c) && c == "Escaliers"; }

        /// <summary>Hauteur entre le niveau de départ et le niveau au-dessus ; 3 m s'il n'y en a pas.</summary>
        double HauteurEscalier(string niveau, double zBase)
        {
            double haut = _projet.Items.Where(i => i.Genre == "niveau").Select(i => AltitudeNiveauDecalee(i.Nom)).Where(a => a > zBase + 0.05).DefaultIfEmpty(zBase + 3.0).Min();
            return Math.Round(haut - zBase, 4);
        }

        /// <summary>Largeur, giron et contremarche maximale des prochains escaliers (mm, séparés par des points-virgules).</summary>
        void ReglagesEscalier()
        {
            string s = Demander("Escalier : largeur ; giron ; contremarche maximale en mm, actuellement " + Math.Round(_escLarg * 1000) + " ; " + Math.Round(_escGiron * 1000) + " ; " + Math.Round(_escContreMax * 1000));
            if (string.IsNullOrWhiteSpace(s)) return;
            var v = s.Replace(',', '.').Split(';').Select(x => x.Trim()).ToArray(); double l, g, c;
            if (v.Length != 3 || !double.TryParse(v[0], System.Globalization.NumberStyles.Float, Inv, out l) || !double.TryParse(v[1], System.Globalization.NumberStyles.Float, Inv, out g) || !double.TryParse(v[2], System.Globalization.NumberStyles.Float, Inv, out c)
                || l < 300 || l > 5000 || g < 100 || g > 1000 || c < 50 || c > 400)
            { _etat.Text = "Escalier : écris par exemple 1000 ; 280 ; 180 (largeur ; giron ; contremarche maximale, en mm)."; return; }
            _escLarg = l / 1000; _escGiron = g / 1000; _escContreMax = c / 1000;
            _etat.Text = "Prochains escaliers : largeur " + Math.Round(l) + " mm, giron " + Math.Round(g) + " mm, contremarche maximale " + Math.Round(c) + " mm.";
        }

        /// <summary>Crée les marches d'un escalier droit : début (ax, ay), direction vers (bx, by), niveau de départ à l'altitude z.</summary>
        void TracerEscalier(double ax, double ay, double bx, double by, double z, string niveau)
        {
            double dx = bx - ax, dy = by - ay, d = Math.Sqrt(dx * dx + dy * dy); if (d < 1e-4) return;
            dx /= d; dy /= d;
            double h = HauteurEscalier(niveau, z);
            int n = Math.Max(2, (int)Math.Ceiling(h / _escContreMax - 1e-9)); double r = h / n;
            string id = Guid.NewGuid().ToString("N").Substring(0, 6);
            var pas = new List<Pas>();
            for (int i = 1; i < n; i++)
            {
                double cx = ax + dx * (i - 0.5) * _escGiron, cy = ay + dy * (i - 0.5) * _escGiron, px = -dy * _escLarg / 2, py = dx * _escLarg / 2, zc = z + i * r / 2;
                var o = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = "Escalier", X = cx - px, Y = cy - py, Z = zc, X2 = cx + px, Y2 = cy + py, Z2 = zc, Largeur = _escGiron, Hauteur = i * r, Couleur = "#B8BEC6" };
                o.Params["Catégorie"] = "Escaliers"; o.Params["Famille"] = "Escalier droit"; o.Params["Type"] = "Escalier droit"; o.Params["Escalier"] = id; o.Params["Marche"] = i.ToString();
                o.Params["Nombre de contremarches"] = n.ToString(); o.Params["Hauteur de contremarche (m)"] = r.ToString("0.####", Inv); o.Params["Giron (m)"] = _escGiron.ToString("0.###", Inv);
                o.Params["Largeur (m)"] = _escLarg.ToString("0.###", Inv); o.Params["Hauteur de l'escalier (m)"] = h.ToString("0.###", Inv);
                if (niveau.Length > 0) o.Params["Niveau"] = niveau;
                _projet.Objets.Add(o); Diffuser(o);
                pas.Add(new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) });
            }
            _selIds.Clear(); _selIds.AddRange(pas.Select(p => p.Id));
            Historiser("Escalier", pas);
            FinModification(true, true);
            _etat.Text = "Escalier : " + n + " contremarches de " + Math.Round(r * 1000) + " mm, giron " + Math.Round(_escGiron * 1000) + " mm, largeur " + Math.Round(_escLarg * 1000) + " mm, hauteur " + h.ToString("0.##", Inv) + " m.";
        }
    }
}
