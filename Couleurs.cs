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

        void DefinirDepartement(List<Objet> ps, string d) { DefinirParametrePiece(ps, "Département", d); }

        /// <summary>Paramètres d'identité d'une pièce (Occupation, Occupant, finitions, commentaires). Source Autodesk : aide « Room Properties » (Comments, Occupancy, Department, Base Finish, Ceiling Finish, Wall Finish, Floor Finish, Occupant). La traduction des libellés est de DirectBIM.</summary>
        public static readonly string[] ParamsIdentitePiece = { "Occupation", "Occupant", "Plinthe", "Finition du plafond", "Finition des murs", "Finition du sol", "Commentaires" };

        void FinitionsPieces()
        {
            var ps = _selIds.Select(Trouver).Where(o => o != null && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces").ToList();
            if (ps.Count == 0) { _etat.Text = "Finitions : sélectionne d'abord des pièces."; return; }
            string cle = Choisir("Paramètre des pièces sélectionnées", ParamsIdentitePiece); if (string.IsNullOrEmpty(cle)) return;
            string v = Demander(cle + " (vide pour l'effacer)"); if (v == null) return;
            DefinirParametrePiece(ps, cle, v);
        }

        /// <summary>Renseigne (ou efface si vide) un paramètre sur des pièces : un seul pas d'annulation, diffusé en direct.</summary>
        void DefinirParametrePiece(List<Objet> ps, string cle, string v)
        {
            v = (v ?? "").Trim();
            Modifier(cle, ps, o => { if (v.Length == 0) o.Params.Remove(cle); else o.Params[cle] = v; }, true);
            _etat.Text = ps.Count + " pièce(s) : " + cle.ToLowerInvariant() + " « " + v + " ».";
        }
    }
}
