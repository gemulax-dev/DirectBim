using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Informations du projet (Revit : Gérer > Paramètres > Informations sur le projet). Source Autodesk, aide « Project Information » :
    /// date d'émission, statut, nom du client, adresse, nom et numéro du projet ; ces champs peuvent servir dans les cartouches des planches.
    /// Un seul élément de genre « infosprojet » par projet ; ses valeurs sont reprises dans le cartouche (écran, PDF, DXF).
    /// SUPPOSITION : l'ordre des lignes et les libellés du cartouche sont mes choix (le cartouche de Revit est une famille libre).
    /// </summary>
    public static class InfosProjet
    {
        public const string Genre = "infosprojet";
        public static readonly string[] Champs = { "Nom du projet", "Numéro du projet", "Client", "Adresse", "Statut du projet", "Date d'émission du projet" };

        public static Item Trouver(Projet p) { return p.Items.FirstOrDefault(i => i.Genre == Genre); }

        /// <summary>Lignes « libellé / valeur » à ajouter au cartouche : seulement les champs renseignés, dans l'ordre de <see cref="Champs"/>.</summary>
        public static List<string[]> Lignes(Projet p)
        {
            var l = new List<string[]>();
            Item it = Trouver(p);
            if (it == null) return l;
            foreach (string c in Champs)
            {
                string v = (it.Valeur(c, "") ?? "").Trim();
                if (v.Length > 0) l.Add(new[] { c, v });
            }
            return l;
        }
    }
}
