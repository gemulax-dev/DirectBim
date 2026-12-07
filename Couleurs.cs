using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Plan de couleurs des pièces. Aide Autodesk « About Color Schemes » : on colore les pièces d'un plan selon la valeur d'un paramètre
    /// (nom, département, occupation…), et une légende indique ce que représente chaque couleur. Ici : par nom ou par département,
    /// choisi dans le paramètre « Schéma de couleurs » de la vue ; la légende est dessinée dans le plan (et dans le PDF).
    /// </summary>
    public partial class Fenetre
    {
        void SchemaCouleurs()
        {
            Item v = _ongletActif;
            if (v == null || v.Genre != "vue" || v.Valeur("Type de vue") != "Plan") { _etat.Text = "Plan de couleurs : ouvre d'abord un plan."; return; }
            string c = Choisir("Plan de couleurs des pièces", new[] { "Aucun", "Nom", "Département" }); if (string.IsNullOrEmpty(c)) return;
            v.Params["Schéma de couleurs"] = c; DiffuserItem(v); _sale = true; OuvrirVue(v);
            _etat.Text = c == "Aucun" ? "Plan de couleurs retiré." : "Pièces colorées par " + c.ToLowerInvariant() + (c == "Département" ? " (renseigne le département avec le bouton Département)." : ".");
        }

        void DepartementPieces()
        {
            var ps = _selIds.Select(Trouver).Where(o => o != null && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces").ToList();
            if (ps.Count == 0) { _etat.Text = "Département : sélectionne d'abord des pièces."; return; }
            string d = Demander("Département des pièces sélectionnées (vide pour l'effacer)"); if (d == null) return;
            DefinirDepartement(ps, d);
        }

        void DefinirDepartement(List<Objet> ps, string d)
        {
            d = (d ?? "").Trim();
            Modifier("Département", ps, o => { if (d.Length == 0) o.Params.Remove("Département"); else o.Params["Département"] = d; }, true);
            _etat.Text = ps.Count + " pièce(s) : département « " + d + " ».";
        }
    }
}
