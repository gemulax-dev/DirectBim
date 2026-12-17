using System;
using System.Globalization;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Limites verticales d'une pièce. Source Autodesk « About Room Height » : « Level » + « Base Offset » définissent la limite inférieure,
    /// « Upper Limit » + « Limit Offset » la limite supérieure ; Revit calcule le volume avec cette hauteur ; « Unbounded Height » est la hauteur maximale
    /// d'après ces seuls paramètres (la page ne donne ni valeurs de départ ni formule de volume : SUPPOSITIONS : sans « Limite supérieure » on garde la hauteur
    /// unique « Hauteur (m) » de DirectBIM (2,70 m), le décalage de base ne sert alors qu'à placer l'IfcSpace ; les planchers / toits intermédiaires ne bornent pas).
    /// </summary>
    public partial class Fenetre
    {
        internal const string ParamLimiteSup = "Limite supérieure", ParamDecalageLimite = "Décalage de limite (m)", ParamDecalageBasePiece = "Décalage de base (m)";

        static double Nb(string s, double defaut)
        {
            double v; return s != null && double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : defaut;
        }

        /// <summary>Décalage de base (m) d'une pièce par rapport à son niveau (0 par défaut).</summary>
        internal static double DecalageBasePiece(Objet o)
        {
            string s; return o.Params.TryGetValue(ParamDecalageBasePiece, out s) ? Nb(s, 0) : 0;
        }

        /// <summary>« Hauteur non bornée » (m) : (limite supérieure + décalage de limite) − (niveau + décalage de base) ; sans limite supérieure valide, « Hauteur (m) » (2,70 par défaut).</summary>
        internal static double HauteurPiece(Projet p, Objet o)
        {
            string hs; double h = o.Params.TryGetValue("Hauteur (m)", out hs) ? Nb(hs, 2.7) : 2.7;
            string sup, nv;
            if (p == null || !o.Params.TryGetValue(ParamLimiteSup, out sup) || sup.Length == 0 || sup == "Aucune" || !o.Params.TryGetValue("Niveau", out nv)) return h;
            Item n = p.Items.FirstOrDefault(i => i.Genre == "niveau" && i.Nom == nv), s = p.Items.FirstOrDefault(i => i.Genre == "niveau" && i.Nom == sup);
            if (n == null || s == null) return h;
            string dl; o.Params.TryGetValue(ParamDecalageLimite, out dl);
            return Math.Round(Nb(s.Valeur("Altitude (m)", "0"), 0) + Nb(dl, 0) - (Nb(n.Valeur("Altitude (m)", "0"), 0) + DecalageBasePiece(o)), 6);
        }
    }
}
