using System;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Sous-couche d'un plan (Revit « Underlay », aide Autodesk « Video: Create an Underlay » : groupe de propriétés Underlay avec « Range: Base Level »,
    /// « Range: Top Level » et « Underlay Orientation » Look down / Look up ; la sous-couche s'affiche en demi-teinte). Revit ne détaille pas le reste :
    /// SUPPOSITIONS de DirectBIM : « Aucun » comme niveau supérieur = niveau juste au-dessus du niveau de base (ou sans limite s'il n'y en a pas) ;
    /// sont repris murs, sols, chemins de câbles et conduits dont la hauteur recoupe la plage, jamais ceux déjà dessinés par la plage de la vue ;
    /// « Regarder vers le haut » reprend en plus les contours des plafonds.
    /// </summary>
    public partial class Fenetre
    {
        /// <summary>Plage d'altitudes (haut inclus) de la sous-couche d'une vue : { z0, z1, haut } ou null si « Niveau de base de la sous-couche » vaut Aucun / inconnu.</summary>
        internal object SousCouche(Item vue)
        {
            double[] r = PlageSousCouche(vue);
            return r == null ? null : new { z0 = r[0], z1 = r[1], haut = vue.Valeur("Orientation de la sous-couche", "Regarder vers le bas") == "Regarder vers le haut" };
        }

        internal double[] PlageSousCouche(Item vue)
        {
            if (vue == null) return null;
            string b = vue.Valeur("Niveau de base de la sous-couche", "Aucun");
            if (string.IsNullOrEmpty(b) || b == "Aucun" || !_projet.Items.Any(x => x.Genre == "niveau" && x.Nom == b)) return null;
            double z0 = AltitudeNiveauDecalee(b), z1 = double.PositiveInfinity;
            string t = vue.Valeur("Niveau supérieur de la sous-couche", "Aucun");
            if (!string.IsNullOrEmpty(t) && t != "Aucun" && _projet.Items.Any(x => x.Genre == "niveau" && x.Nom == t))
            {
                double zt = AltitudeNiveauDecalee(t);
                if (zt > z0 + 1e-6) z1 = zt;
            }
            if (double.IsPositiveInfinity(z1))
                foreach (Item n in _projet.Items.Where(x => x.Genre == "niveau"))
                { double z = AltitudeNiveauDecalee(n.Nom); if (z > z0 + 1e-6 && z < z1) z1 = z; }
            if (double.IsPositiveInfinity(z1)) z1 = 1e6;   // aucun niveau au-dessus : pas de limite
            return new[] { z0, z1 };
        }
    }
}
