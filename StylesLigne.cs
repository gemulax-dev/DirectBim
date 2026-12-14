using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Style de ligne des lignes de détail (catégorie « Lignes »). Source Autodesk (aide « Video: Control, Create, and Use Line Styles ») : le style d'une ligne de détail
    /// se choisit dans la liste de l'onglet contextuel avant ou pendant le tracé, et se change plus tard sur la ligne sélectionnée ; un style porte l'épaisseur, la couleur
    /// et le motif (tirets, points, espaces). Noms de départ d'après des pages non officielles (Thin / Medium / Wide / Hidden Lines, Centerline) : SUPPOSITION.
    /// SUPPOSITIONS (pas de référence Autodesk) : épaisseurs de plume 0,13 / 0,25 / 0,50 / 0,18 / 0,18 mm, tirets « cachée » 3 mm + 1,5 mm de vide sur le papier,
    /// « axe » = trait 12 mm, vide 2 mm, point 1 mm, vide 2 mm ; la couleur du style n'est pas reprise (noir à l'impression) ; pas de styles personnalisés.
    /// Le style est le paramètre « Style de ligne » de l'objet (absent = « Lignes moyennes », l'épaisseur d'avant). Il est dessiné dans les plans vectoriels
    /// (planches, PDF) ; la vue 3D / plan à l'écran garde le trait plein fin.
    /// </summary>
    public partial class Fenetre
    {
        internal static readonly string[] StylesLigne = { "Lignes fines", "Lignes moyennes", "Lignes larges", "Lignes cachées", "Axe" };
        internal const string StyleLigneDefaut = "Lignes moyennes";
        string _styleLigne = StyleLigneDefaut;   // style des prochaines lignes tracées

        static bool EstLigneDetail(Objet o) { string c; return o != null && o.EstCdc && o.Params.TryGetValue("Catégorie", out c) && c == "Lignes"; }

        /// <summary>Style d'une ligne de détail (valeur inconnue ou absente : style par défaut).</summary>
        internal static string StyleDeLigne(Objet o)
        {
            string s; return o != null && o.Params.TryGetValue("Style de ligne", out s) && StylesLigne.Contains(s) ? s : StyleLigneDefaut;
        }

        /// <summary>Bouton « Style de ligne » : choisit le style des prochaines lignes et l'applique aux lignes de détail déjà sélectionnées.</summary>
        void ChoisirStyleLigne()
        {
            string s = Choisir("Style de ligne", StylesLigne); if (string.IsNullOrEmpty(s)) return;
            _styleLigne = s;
            var lignes = _selIds.Select(Trouver).Where(o => EstLigneDetail(o) && !Epingle(o)).ToList();
            if (lignes.Count > 0)
            {
                Modifier("Style de ligne", lignes, o => o.Params["Style de ligne"] = s, true);
                _etat.Text = "Style de ligne « " + s + " » : " + lignes.Count + " ligne(s) modifiée(s) ; les prochaines lignes l'utiliseront aussi.";
            }
            else _etat.Text = "Style de ligne « " + s + " » pour les prochaines lignes (sélectionne des lignes de détail pour changer les existantes).";
        }
    }
}
