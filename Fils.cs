using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Fils électriques : tracé en deux clics entre deux composants (bouton « Fil »).
    /// Source Autodesk (aide « Adding Wire », Revit 2014) : on clique le connecteur du premier composant, puis le suivant ; un fil ne crée pas de circuit et ne fixe pas la section
    /// (renvoi vers « Creating Circuits » et « Wire Sizing ») ; le style des repères (courts traits) est réglé dans les paramètres électriques (« Wire Tick Marks » : hot, neutral, ground).
    /// Un fil est un objet à axe (Type cdc) de catégorie « Fils », fin, au niveau du plan ; chaque extrémité qui tombe à moins de 0,30 m d'un appareil d'éclairage, d'un appareillage
    /// ou d'un tableau s'y raccroche et son extrémité est ramenée sur l'appareil (« Départ » / « Arrivée »).
    /// SUPPOSITIONS (pas de source Autodesk lue) : rayon d'accroche 0,30 m ; fil droit (Revit propose un clic intermédiaire qui courbe le fil : pas fait) ; paramètres « Conducteurs actifs /
    /// Neutre / Terre » = 1 par défaut ; « Circuit » du fil = celui des deux appareils quand ils sont dans le même circuit (information seulement). Pas encore : repères sur le fil, flèche de retour au tableau.
    /// </summary>
    public partial class Fenetre
    {
        const double RayonAccrocheFil = 0.30;
        static readonly string[] CategoriesAppareilsFil = { "Appareils d'éclairage", "Appareillage", "Équipements électriques" };

        /// <summary>Appareil le plus proche (en plan) à moins de RayonAccrocheFil, au niveau demandé ; null si aucun.</summary>
        Objet AppareilProcheFil(double x, double y, string niveau)
        {
            Objet meilleur = null; double dmin = RayonAccrocheFil;
            foreach (var o in _projet.Objets)
            {
                if (o.EstCdc || !o.Params.ContainsKey("Catégorie") || !CategoriesAppareilsFil.Contains(o.Params["Catégorie"])) continue;
                if (niveau.Length > 0 && o.Params.ContainsKey("Niveau") && o.Params["Niveau"] != niveau) continue;
                double d = Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y));
                if (d <= dmin) { dmin = d; meilleur = o; }
            }
            return meilleur;
        }

        /// <summary>Crée le fil (sans l'historiser) ; renvoie null si les deux extrémités sont confondues. Testable sans interface.</summary>
        Objet NouveauFil(double ax, double ay, double bx, double by, double z, string niveau)
        {
            var a = AppareilProcheFil(ax, ay, niveau); var b = AppareilProcheFil(bx, by, niveau);
            if (a != null) { ax = a.X; ay = a.Y; }
            if (b != null) { bx = b.X; by = b.Y; }
            if (Math.Abs(ax - bx) + Math.Abs(ay - by) < 1e-4) return null;
            var f = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = "Fil", X = ax, Y = ay, Z = z, X2 = bx, Y2 = by, Z2 = z, Largeur = 0.02, Hauteur = 0.02, Couleur = "#F00020" };
            f.Params["Catégorie"] = "Fils"; f.Params["Famille"] = "Fil"; f.Params["Type de fil"] = "Cuivre";
            f.Params["Conducteurs actifs"] = "1"; f.Params["Neutre"] = "1"; f.Params["Terre"] = "1";
            f.Params["Longueur (m)"] = Math.Round(Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), 3).ToString("0.###", Inv);
            if (a != null) f.Params["Départ"] = a.Id;
            if (b != null) f.Params["Arrivée"] = b.Id;
            if (a != null && b != null && a.Params.ContainsKey("Circuit") && b.Params.ContainsKey("Circuit") && a.Params["Circuit"] == b.Params["Circuit"]) f.Params["Circuit"] = a.Params["Circuit"];
            if (niveau.Length > 0) f.Params["Niveau"] = niveau;
            AssurerAncre(f);
            return f;
        }

        void TracerFil(double ax, double ay, double bx, double by, double z, string niveau)
        {
            var f = NouveauFil(ax, ay, bx, by, z, niveau);
            if (f == null) return;
            _projet.Objets.Add(f); Diffuser(f);
            _selIds.Clear(); _selIds.Add(f.Id);
            Historiser("Fil", new List<Pas> { new Pas { Id = f.Id, Avant = null, Apres = Cloner(f) } });
            FinModification(true, true);
            _etat.Text = "Fil de " + f.Params["Longueur (m)"] + " m" + (f.Params.ContainsKey("Départ") && f.Params.ContainsKey("Arrivée") ? ", raccordé aux deux appareils." : f.Params.ContainsKey("Départ") || f.Params.ContainsKey("Arrivée") ? ", raccordé à un appareil." : ", sans appareil raccordé.");
        }
    }
}
