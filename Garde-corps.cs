using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Garde-corps (catégorie « Garde-corps », comme « Railing » de Revit) : parcours en deux clics ou plus, comme le mur et la poutre.
    /// Source Autodesk (aide « Railing System Type Properties », lue) : « Railing Height » = hauteur de la lisse la plus haute du garde-corps ;
    /// « Top Rail » a sa propre hauteur et son type ; les balustres sont réglés par « Baluster Placement » (non repris ici).
    /// SUPPOSITIONS (pas de référence) : hauteur de départ 1,00 m, épaisseur 50 mm (valeurs de départ à moi) ; le garde-corps est un seul bloc plein
    /// (pas de lisse ni de balustres séparés, pas de motif de balustres, pas de pose sur un escalier ou une dalle) ; le segment part du niveau de travail ;
    /// pas de raccourci clavier (aucune référence). Objet à axe (Type cdc) : Largeur = épaisseur, Hauteur = hauteur du garde-corps.
    /// Export IFC : IfcRailing, PredefinedType GUARDRAIL (énumération IFC4 de ma connaissance, page buildingSMART non lue).
    /// </summary>
    public partial class Fenetre
    {
        double _gardeH = 1.0, _gardeE = 0.05;

        static bool EstGardeCorps(Objet o) { string c; return o != null && o.EstCdc && o.Params.TryGetValue("Catégorie", out c) && c == "Garde-corps"; }

        /// <summary>Hauteur et épaisseur des prochains garde-corps (mm, séparées par un point-virgule).</summary>
        void ReglagesGardeCorps()
        {
            string s = Demander("Garde-corps : hauteur ; épaisseur en mm, actuellement " + Math.Round(_gardeH * 1000) + " ; " + Math.Round(_gardeE * 1000));
            if (string.IsNullOrWhiteSpace(s)) return;
            var v = s.Replace(',', '.').Split(';').Select(x => x.Trim()).ToArray(); double h, e;
            if (v.Length != 2 || !double.TryParse(v[0], System.Globalization.NumberStyles.Float, Inv, out h) || !double.TryParse(v[1], System.Globalization.NumberStyles.Float, Inv, out e) || h < 200 || h > 3000 || e < 10 || e > 500)
            { _etat.Text = "Garde-corps : écris par exemple 1000 ; 50 (hauteur ; épaisseur, en mm)."; return; }
            _gardeH = h / 1000; _gardeE = e / 1000;
            _etat.Text = "Prochains garde-corps : hauteur " + Math.Round(h) + " mm, épaisseur " + Math.Round(e) + " mm.";
        }

        /// <summary>Un segment de garde-corps ; le point d'arrivée devient le départ du suivant (parcours).</summary>
        void TracerGardeCorps(double ax, double ay, double bx, double by, double z, string niveau)
        {
            if (Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) < 1e-4) return;
            var o = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = "Garde-corps", X = ax, Y = ay, Z = z + _gardeH / 2, X2 = bx, Y2 = by, Z2 = z + _gardeH / 2, Largeur = _gardeE, Hauteur = _gardeH, Couleur = "#6E7681" };
            o.Params["Catégorie"] = "Garde-corps"; o.Params["Famille"] = "Garde-corps"; o.Params["Type"] = "Garde-corps " + Math.Round(_gardeH * 1000) + " mm";
            o.Params["Hauteur (m)"] = _gardeH.ToString("0.###", Inv); o.Params["Épaisseur (m)"] = _gardeE.ToString("0.###", Inv);
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            _projet.Objets.Add(o); Diffuser(o);
            _selIds.Clear(); _selIds.Add(o.Id);
            Historiser("Garde-corps", new List<Pas> { new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) } });
            FinModification(true, true);
            _etat.Text = "Garde-corps de " + Math.Round(_gardeH * 1000) + " mm · clic droit ou Échap pour finir.";
        }
    }
}
