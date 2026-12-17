using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace DirectBim
{
    public partial class Fenetre
    {
        /// <summary>Bouton « Importer DXF » : lit un DXF texte et pose ses traits comme lignes de détail sur le niveau de la vue active.</summary>
        void ImporterDxf()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "DXF (*.dxf)|*.dxf" };
            if (TestBoites.Dlg(d) != true) return;
            try { _etat.Text = ImporterDxfTexte(File.ReadAllText(d.FileName)); }
            catch (Exception ex) { _etat.Text = "Import DXF impossible : " + ex.Message; }
        }

        /// <summary>Pose les traits du DXF (une ligne de détail par trait, catégorie « Lignes », paramètre « Calque »). Unité : $INSUNITS du fichier, sinon le millimètre (supposition). Retourne le bilan affiché.</summary>
        string ImporterDxfTexte(string texte)
        {
            var r = DxfLecture.Lire(texte);
            if (r.Binaire) return "Import DXF : le DXF binaire n'est pas géré (enregistre-le en DXF texte).";
            if (r.Traits.Count == 0) return "Import DXF : aucun trait reconnu (" + r.Ignores + " entité(s) ignorée(s)).";
            double ech = r.MetresParUnite > 0 ? r.MetresParUnite : 0.001;
            string niveau = _ongletActif != null ? _ongletActif.Valeur("Niveau") : (_selItem != null && _selItem.Genre == "niveau" ? _selItem.Nom : "");
            double z = 0;
            var nv = _projet.Items.FirstOrDefault(x => x.Genre == "niveau" && x.Nom == niveau);
            if (nv != null) { double a; if (double.TryParse(nv.Valeur("Altitude (m)", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out a)) z = a; }
            var pas = new List<Pas>();
            foreach (var t in r.Traits)
            {
                if (Math.Abs(t.X1 - t.X2) + Math.Abs(t.Y1 - t.Y2) < 1e-6) continue;
                var l = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = "Ligne", X = t.X1 * ech, Y = t.Y1 * ech, Z = z, X2 = t.X2 * ech, Y2 = t.Y2 * ech, Z2 = z, Largeur = 0.03, Hauteur = 0.03, Couleur = "#85858D" };
                l.Params["Catégorie"] = "Lignes"; l.Params["Famille"] = "Ligne de détail"; l.Params["Calque"] = t.Calque;
                if (niveau.Length > 0) l.Params["Niveau"] = niveau;
                AssurerAncre(l);
                _projet.Objets.Add(l); Diffuser(l);
                pas.Add(new Pas { Id = l.Id, Avant = null, Apres = Cloner(l) });
            }
            _selIds.Clear(); _selIds.AddRange(pas.Select(p => p.Id));
            Historiser("Import DXF", pas);
            FinModification(true, true);
            return "Import DXF : " + pas.Count + " trait(s) posé(s) (" + (r.MetresParUnite > 0 ? "unité du fichier" : "unité inconnue : millimètres supposés") + "), " + r.Ignores + " entité(s) ignorée(s) (textes, hachures, blocs, courbes).";
        }
    }
}
