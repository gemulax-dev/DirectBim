using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Poutres (catégorie « Ossature », comme « Structural Framing » de Revit) : deux clics, section largeur x hauteur, décalages de début et de fin
    /// par rapport au niveau de référence, justification Z. Source Autodesk (« Beam Instance Properties ») : « Reference Level » (niveau de la contrainte),
    /// « Start Level Offset » / « End Level Offset » (distance du début / de la fin de la poutre au niveau), « Z Justification » (Origine, Haut, Centre, Bas :
    /// position de la géométrie par rapport à la ligne de référence ; page lue : décrite pour les poutres en acier à justification uniforme).
    /// Suppositions (pas de référence) : section de départ 200 x 400 mm, justification de départ « Haut » (la ligne de référence est le dessus de la poutre),
    /// la justification s'applique à toutes les poutres (pas de y/z indépendants), pas de familles de poutre ni de raccord d'about.
    /// Une poutre est un objet à axe (Type cdc) : Largeur = largeur de la section, Hauteur = hauteur de la section ; son axe est le centre de la section.
    /// </summary>
    public partial class Fenetre
    {
        double _poutreB = 0.2, _poutreH = 0.4;   // valeurs de départ choisies par moi
        string _poutreJust = "Haut";             // Haut | Centre | Bas

        static bool EstPoutre(Objet o) { string c; return o != null && o.EstCdc && o.Params.TryGetValue("Catégorie", out c) && c == "Ossature"; }

        static string TypePoutreNom(double b, double h) { return "Poutre " + Math.Round(b * 1000).ToString("0") + " x " + Math.Round(h * 1000).ToString("0"); }

        /// <summary>Écart entre la ligne de référence et l'axe de la section : Haut = l'axe est sous la ligne, Bas = au-dessus.</summary>
        static double DecalageJustPoutre(string just, double h) { return just == "Haut" ? -h / 2 : just == "Bas" ? h / 2 : 0; }

        string JustPoutre(Objet o) { string j; return o.Params.TryGetValue("Justification Z", out j) && (j == "Haut" || j == "Centre" || j == "Bas") ? j : "Centre"; }

        string NiveauPoutre(Objet o) { string n; o.Params.TryGetValue("Niveau", out n); return n ?? ""; }

        /// <summary>Décalage de départ / de fin (m) : altitude de la ligne de référence au-dessus du niveau (calculé sur la géométrie, donc toujours juste).</summary>
        internal double DecalagePoutre(Objet o, bool debut)
        {
            double zAxe = debut ? o.Z : o.Z2;
            return Math.Round(zAxe - DecalageJustPoutre(JustPoutre(o), o.Hauteur) - AltitudeNiveauDecalee(NiveauPoutre(o)), 4);
        }

        internal void FixerDecalagePoutre(Objet o, bool debut, double d)
        {
            double z = AltitudeNiveauDecalee(NiveauPoutre(o)) + d + DecalageJustPoutre(JustPoutre(o), o.Hauteur);
            if (debut) o.Z = z; else o.Z2 = z;
        }

        /// <summary>Nouvelle justification : la ligne de référence reste en place, la section glisse.</summary>
        internal void FixerJustificationPoutre(Objet o, string just)
        {
            if (just != "Haut" && just != "Centre" && just != "Bas") { _etat.Text = "Justification Z : Haut, Centre ou Bas."; return; }
            double d0 = DecalagePoutre(o, true), d1 = DecalagePoutre(o, false);
            o.Params["Justification Z"] = just;
            FixerDecalagePoutre(o, true, d0); FixerDecalagePoutre(o, false, d1);
        }

        /// <summary>Nouvelle hauteur de section : la ligne de référence reste en place.</summary>
        internal void FixerHauteurPoutre(Objet o, double h)
        {
            if (h < 0.01 || h > 10) return;
            double d0 = DecalagePoutre(o, true), d1 = DecalagePoutre(o, false);
            o.Hauteur = h; o.Params["Type"] = TypePoutreNom(o.Largeur, h);
            FixerDecalagePoutre(o, true, d0); FixerDecalagePoutre(o, false, d1);
        }

        /// <summary>Section et justification des prochaines poutres.</summary>
        void SectionPoutre()
        {
            string s = Demander("Section de la poutre : largeur x hauteur en mm, actuellement " + Math.Round(_poutreB * 1000) + " x " + Math.Round(_poutreH * 1000));
            if (!string.IsNullOrWhiteSpace(s))
            {
                var m = System.Text.RegularExpressions.Regex.Match(s.Replace(',', '.'), @"^\s*(\d+(?:\.\d+)?)\s*[xX×*]\s*(\d+(?:\.\d+)?)\s*$");
                double b, h;
                if (!m.Success || !double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, Inv, out b) || !double.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, Inv, out h) || b < 10 || h < 10 || b > 5000 || h > 5000)
                { _etat.Text = "Section non reconnue : écris par exemple 200 x 400 (en mm)."; return; }
                _poutreB = b / 1000; _poutreH = h / 1000;
            }
            string j = Choisir("Justification Z (ligne de référence)", new[] { "Haut", "Centre", "Bas" }); if (!string.IsNullOrEmpty(j)) _poutreJust = j;
            _etat.Text = "Prochaines poutres : " + TypePoutreNom(_poutreB, _poutreH) + ", justification Z : " + _poutreJust + ".";
        }

        /// <summary>Deux clics = une poutre ; le point d'arrivée devient le départ de la suivante (parcours, comme le mur).</summary>
        void TracerPoutre(double ax, double ay, double bx, double by, double z, string niveau)
        {
            if (Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) < 1e-4) return;
            double zRef = z + DecalageJustPoutre(_poutreJust, _poutreH);
            var o = new Objet { Dossier = _dossierSel };
            o.Type = "cdc"; o.Nom = "Poutre"; o.X = ax; o.Y = ay; o.Z = zRef; o.X2 = bx; o.Y2 = by; o.Z2 = zRef; o.Largeur = _poutreB; o.Hauteur = _poutreH; o.Couleur = "#8C96A3";
            o.Params["Catégorie"] = "Ossature"; o.Params["Famille"] = "Poutre"; o.Params["Type"] = TypePoutreNom(_poutreB, _poutreH);
            o.Params["Largeur (m)"] = _poutreB.ToString("0.###", Inv); o.Params["Hauteur (m)"] = _poutreH.ToString("0.###", Inv); o.Params["Justification Z"] = _poutreJust;
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            _projet.Objets.Add(o); Diffuser(o);
            _selIds.Clear(); _selIds.Add(o.Id);
            Historiser("Poutre", new List<Pas> { new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) } });
            FinModification(true, true);
            _etat.Text = TypePoutreNom(_poutreB, _poutreH) + " · justification Z : " + _poutreJust + " · clic droit ou Échap pour finir.";
        }
    }
}
