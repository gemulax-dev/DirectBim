using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Cote d'altitude (Revit : Spot Elevation, aide « Add a Spot Elevation Dimension » : repère l'altitude d'un point ; option « Display Elevations » = réelle, haut, bas, haut et bas ;
    /// niveau de base relatif ; trait de repère). Ici : on clique un objet puis la position du texte ; l'annotation lit toujours l'altitude actuelle de l'objet visé.
    /// </summary>
    public partial class Fenetre
    {
        internal double AltitudeNiveauDecalee(string nom)
        {
            Item n = _projet.Items.FirstOrDefault(i => i.Genre == "niveau" && i.Nom == nom);
            return n == null ? 0 : P(n.Valeur("Altitude (m)", "0")) + Decalage(n);
        }

        /// <summary>Haut et bas d'un objet en altitude absolue (m) : un chemin de câbles ou un mur est centré sur son axe, un équipement part de son Z.</summary>
        internal static double[] HautBas(Objet o)
        {
            return o.EstCdc ? new[] { Math.Max(o.Z, o.Z2) + o.Hauteur / 2, Math.Min(o.Z, o.Z2) - o.Hauteur / 2 } : new[] { o.Z + o.LZ, o.Z };
        }

        string AltitudeTexte(Objet o, Item a)
        {
            double base0 = a.Valeur("Base relative", "Projet") == "Projet" ? 0 : AltitudeNiveauDecalee(a.Valeur("Base relative")), haut = HautBas(o)[0] - base0, bas = HautBas(o)[1] - base0;
            Func<double, string> f = v => (Math.Abs(v) < 0.005 ? "±0,00" : (v > 0 ? "+" : "-") + Math.Abs(v).ToString("0.00", Inv).Replace('.', ','));
            string rep = a.Valeur("Repère", ""), t;
            switch (a.Valeur("Affichage", "Haut")) { case "Bas": t = f(bas); break; case "Haut et bas": t = f(haut) + " / " + f(bas); break; default: t = f(haut); break; }
            return (rep.Length > 0 ? rep + " " : "") + t;
        }

        void PoserAltitude(string id, double x, double y)
        {
            Objet o = Trouver(id);
            if (_ongletActif == null || _ongletActif.Valeur("Type de vue") == "3D") { _etat.Text = "Les cotes d'altitude se posent dans un plan : ouvre un plan d'abord."; return; }
            if (o == null) { _etat.Text = "Altitude : clique un objet."; return; }
            CreerAltitude(_ongletActif, o, x, y);
            RemplirArbre(); EnvoyerAnnots();
            _etat.Text = "Altitude posée sur " + o.Nom + " : « Affichage » (haut, bas, haut et bas) et « Base relative » se règlent dans ses propriétés.";
        }

        internal Item CreerAltitude(Item vue, Objet o, double x, double y)
        {
            var an = new Item { Genre = "annotation", Nom = "Altitude" };
            an.Params["Type"] = "Altitude"; an.Params["Vue"] = vue.Id; an.Params["Cible"] = o.Id; an.Params["Affichage"] = "Haut"; an.Params["Base relative"] = "Projet"; an.Params["Repère"] = "";
            an.Params["X1"] = x.ToString("0.###", Inv); an.Params["Y1"] = y.ToString("0.###", Inv); an.Params["Texte"] = ""; an.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(an); _sale = true; DiffuserItem(an); _sceneSale = true;
            return an;
        }

        internal string TexteAltitudeDe(Item a) { Objet o = Trouver(a.Valeur("Cible")); return o == null ? "" : AltitudeTexte(o, a); }
    }
}
