using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Murs : type (épaisseur, hauteur) et ligne de justification choisis avant le tracé.
    /// Référence Autodesk (« About the Wall Location Line ») : le plan de référence du mur peut être l'axe du mur ou une face finie ;
    /// quand on dessine un mur de gauche à droite, sa face extérieure est en haut par défaut. Les options « noyau » de Revit se confondent
    /// avec les faces tant qu'un mur n'a qu'une couche, ce qui est le cas des murs de DirectBIM.
    /// </summary>
    public partial class Fenetre
    {
        double _murEp = 0.2, _murH = 2.8;
        string _murJust = "Axe du mur";   // Axe du mur | Face extérieure | Face intérieure

        /// <summary>Dernier mur du tracé en cours et fin de la ligne dessinée (avant décalage) : le coin avec le mur suivant en dépend.</summary>
        Objet _murDernier; double _murBrutX, _murBrutY;

        static string TypeMurNom(double ep) { return "Générique - " + Math.Round(ep * 1000).ToString("0") + " mm"; }

        /// <summary>Épaisseur et hauteur des prochains murs (le « type » de mur).</summary>
        void TypeMur()
        {
            string[] t = { "Cloison 70 mm", "Cloison 100 mm", "Mur 150 mm", "Mur 200 mm", "Mur 250 mm", "Mur 300 mm", "Autre…" };
            string c = Choisir("Type de mur (épaisseur)", t); if (string.IsNullOrEmpty(c)) return;
            double ep = 0;
            if (c == "Autre…") { string a = Demander("Épaisseur en mm"); if (string.IsNullOrWhiteSpace(a) || !double.TryParse(a.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out ep)) return; ep /= 1000; }
            else ep = double.Parse(System.Text.RegularExpressions.Regex.Match(c, "\\d+").Value, Inv) / 1000;
            if (ep < 0.01 || ep > 2) { _etat.Text = "Épaisseur non valable."; return; }
            string h = Demander("Hauteur des murs en m, actuellement " + _murH.ToString("0.##", Inv)); double hv;
            if (!string.IsNullOrWhiteSpace(h) && double.TryParse(h.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out hv) && hv > 0.2 && hv < 100) _murH = hv;
            _murEp = ep; _etat.Text = "Prochains murs : " + TypeMurNom(ep) + ", hauteur " + _murH.ToString("0.##", Inv) + " m, justification : " + _murJust + ".";
        }

        /// <summary>Plan de référence du mur : l'axe ou une de ses faces (face extérieure = à gauche du sens du tracé).</summary>
        void JustificationMur()
        {
            string c = Choisir("Ligne de justification du mur", new[] { "Axe du mur", "Face extérieure", "Face intérieure" }); if (string.IsNullOrEmpty(c)) return;
            _murJust = c; _etat.Text = "Justification des murs : " + c + " (la ligne que tu traces suit cette référence ; face extérieure = côté gauche du sens du tracé).";
        }

        /// <summary>Tracé d'un mur : décale l'axe selon la ligne de justification et raccorde le coin avec le mur précédent du parcours.</summary>
        void TracerMur(double ax, double ay, double bx, double by, double z, string niveau)
        {
            double L = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)); if (L < 1e-4) return;
            double dx = (bx - ax) / L, dy = (by - ay) / L, nx = -dy, ny = dx;          // normale de gauche = côté extérieur
            double s = _murJust == "Face extérieure" ? -_murEp / 2 : _murJust == "Face intérieure" ? _murEp / 2 : 0;   // décalage de l'axe par rapport à la ligne tracée
            double x1 = ax + nx * s, y1 = ay + ny * s, x2 = bx + nx * s, y2 = by + ny * s;
            var pas = new List<Pas>();
            Objet prec = _murDernier;
            bool suite = prec != null && _projet.Objets.Contains(prec) && Math.Abs(_murBrutX - ax) < 0.02 && Math.Abs(_murBrutY - ay) < 0.02;
            if (suite && Math.Abs(s) > 1e-9)
            {
                // coin : intersection des deux axes décalés (sinon les murs se croiseraient ou laisseraient un vide)
                double px = prec.X2 - prec.X, py = prec.Y2 - prec.Y, den = px * (y2 - y1) - py * (x2 - x1);
                if (Math.Abs(den) > 1e-6 * Math.Max(1, L))
                {
                    double t = ((x1 - prec.X) * (y2 - y1) - (y1 - prec.Y) * (x2 - x1)) / den;
                    double jx = prec.X + t * px, jy = prec.Y + t * py;
                    if (Math.Sqrt((jx - x1) * (jx - x1) + (jy - y1) * (jy - y1)) < Math.Max(2, 10 * _murEp))   // angle très aigu : le coin partirait trop loin, on laisse les murs tels quels
                    {
                        AssurerAncre(prec); Objet avant = Cloner(prec);
                        prec.X2 = Math.Round(jx, 4); prec.Y2 = Math.Round(jy, 4);
                        Diffuser(prec); pas.Add(new Pas { Id = prec.Id, Avant = avant, Apres = Cloner(prec) });
                        x1 = prec.X2; y1 = prec.Y2;
                    }
                }
            }
            var o = new Objet { Dossier = _dossierSel };
            o.Type = "cdc"; o.Nom = "Mur"; o.X = x1; o.Y = y1; o.Z = z + _murH / 2; o.X2 = x2; o.Y2 = y2; o.Z2 = z + _murH / 2; o.Largeur = _murEp; o.Hauteur = _murH; o.Couleur = "#C9CED6";
            o.Params["Catégorie"] = "Murs"; o.Params["Famille"] = "Mur de base"; o.Params["Type"] = TypeMurNom(_murEp);
            o.Params["Épaisseur (m)"] = _murEp.ToString("0.###", Inv); o.Params["Hauteur (m)"] = _murH.ToString("0.###", Inv); o.Params["Ligne de justification"] = _murJust;
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            _projet.Objets.Add(o); Diffuser(o); pas.Add(new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) });
            _murDernier = o; _murBrutX = bx; _murBrutY = by;
            _selIds.Clear(); _selIds.Add(o.Id);
            Historiser("Mur", pas);
            FinModification(true, true);
        }

        /// <summary>Un mur = objet « cdc » de catégorie « Murs ».</summary>
        static bool EstMur(Objet o) { string c; return o != null && o.EstCdc && o.Params.TryGetValue("Catégorie", out c) && c == "Murs"; }

        /// <summary>Décalage de base (m) : hauteur du pied du mur au-dessus de son niveau. Source Autodesk « Wall Instance Properties » (Base Offset : hauteur du mur depuis sa contrainte de base).</summary>
        double DecalageBaseMur(Objet o)
        {
            string nv; o.Params.TryGetValue("Niveau", out nv);
            return Math.Round((o.Z - o.Hauteur / 2) - AltitudeNiveauDecalee(nv ?? ""), 4);
        }

        /// <summary>Hauteur non connectée (m) : le pied reste en place, le haut monte ou descend (Autodesk : Unconnected Height, mesurée vers le haut depuis la base).</summary>
        void FixerHauteurMur(Objet o, double h)
        {
            if (h < 0.01 || h > 100) return;
            double pied = o.Z - o.Hauteur / 2; o.Hauteur = h; o.Z = o.Z2 = pied + h / 2;
            o.Params["Hauteur (m)"] = h.ToString("0.###", Inv);
        }

        /// <summary>Décalage de base : le mur garde sa hauteur et glisse verticalement pour que son pied soit à « niveau + décalage ».</summary>
        void FixerDecalageBaseMur(Objet o, double d)
        {
            string nv; o.Params.TryGetValue("Niveau", out nv);
            double pied = AltitudeNiveauDecalee(nv ?? "") + d; o.Z = o.Z2 = pied + o.Hauteur / 2;
            o.Params["Décalage de base (m)"] = d.ToString("0.###", Inv);
        }
    }
}
