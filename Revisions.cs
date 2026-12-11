using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Révisions (Revit : Sheet Issues/Revisions). Une révision a un numéro, une date, une description, « émise à / par » et un état émise ou non.
    /// Le nuage de révision est une annotation propre à une vue, rattachée à une révision ; le tableau de révisions de la planche liste par défaut
    /// les révisions des nuages placés dans les vues de la planche (aide Autodesk « Revisions on Sheet »), plus d'autres au choix.
    /// Hypothèses (BESOINS.md) : numérotation par projet, nuage rattaché à la dernière révision non émise, une planche = « Révisions affichées ».
    /// </summary>
    public partial class Fenetre
    {
        static int NumRev(Item r) { int n; return int.TryParse(r.Valeur("Numéro"), out n) ? n : 0; }

        internal List<Item> Revisions() { return _projet.Items.Where(i => i.Genre == "revision").OrderBy(NumRev).ToList(); }

        /// <summary>La révision en cours : la dernière qui n'est pas encore émise (les nuages se posent dessus).</summary>
        internal Item RevisionCourante() { return Revisions().LastOrDefault(r => r.Valeur("Émise", "Non") != "Oui"); }

        internal Item CreerRevision(string description)
        {
            int n = Revisions().Select(NumRev).DefaultIfEmpty(0).Max() + 1;
            var it = new Item { Genre = "revision", Nom = "Révision " + n.ToString("00") };
            it.Params["Numéro"] = n.ToString(); it.Params["Date"] = DateTime.Now.ToString("dd/MM/yyyy"); it.Params["Description"] = description ?? "";
            it.Params["Émise"] = "Non"; it.Params["Émise à"] = ""; it.Params["Émise par"] = _moi.Pseudo; it.Params["Affichage"] = "Nuage et repère";
            FinAjoutItem(it);
            _etat.Text = "Révision " + n + " créée : les nuages de révision se posent dessus tant qu'elle n'est pas émise.";
            return it;
        }

        void AjouterRevision()
        {
            string d = Demander("Description de la révision"); if (d == null) return;
            CreerRevision(d.Trim());
        }

        /// <summary>Émettre : toutes les révisions en cours passent à « émise » (la date du jour est enregistrée) ; la suivante repart d'un numéro neuf.</summary>
        internal int EmettreRevisions()
        {
            var en = Revisions().Where(r => r.Valeur("Émise", "Non") != "Oui").ToList();
            foreach (Item r in en) { r.Params["Émise"] = "Oui"; r.Params["Date"] = DateTime.Now.ToString("dd/MM/yyyy"); r.Params["Modifié par"] = _moi.Pseudo; DiffuserItem(r); }
            if (en.Count > 0) { _sale = true; RemplirArbre(); MajChamps(); }
            _etat.Text = en.Count == 0 ? "Aucune révision en cours à émettre." : en.Count + " révision(s) émise(s) : un nouveau nuage demandera une nouvelle révision.";
            return en.Count;
        }

        /// <summary>Nuage de révision dans la vue donnée : rectangle (deux coins), rattaché à la révision en cours.</summary>
        internal Item CreerNuage(Item vue, double ax, double ay, double bx, double by)
        {
            Item rev = RevisionCourante();
            if (rev == null) { _etat.Text = "Nuage de révision : crée d'abord une révision (bouton Révision), ou rouvre la dernière émise."; return null; }
            if (vue == null || vue.Valeur("Type de vue") == "3D") { _etat.Text = "Les nuages de révision se posent dans un plan : ouvre un plan d'abord."; return null; }
            var an = new Item { Genre = "annotation", Nom = "Nuage de révision" };
            an.Params["Type"] = "Nuage"; an.Params["Vue"] = vue.Id; an.Params["Révision"] = rev.Valeur("Numéro");
            an.Params["X1"] = Math.Min(ax, bx).ToString("0.###", Inv); an.Params["Y1"] = Math.Min(ay, by).ToString("0.###", Inv);
            an.Params["X2"] = Math.Max(ax, bx).ToString("0.###", Inv); an.Params["Y2"] = Math.Max(ay, by).ToString("0.###", Inv);
            an.Params["Texte"] = ""; an.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(an); _sale = true; DiffuserItem(an); RemplirArbre(); _sceneSale = true;
            _etat.Text = "Nuage posé sur la révision " + rev.Valeur("Numéro") + " (" + rev.Valeur("Description") + ").";
            return an;
        }

        /// <summary>Lignes du tableau de révisions d'une planche : numéro, date, description. Par défaut les révisions des nuages placés dans les vues de la planche.</summary>
        internal List<string[]> LignesRevisions(Item planche) { return LignesRevisionsDe(_projet, planche); }

        internal static List<string[]> LignesRevisionsDe(Projet pr, Item planche)
        {
            string mode = planche.Valeur("Révisions affichées", "Nuages des vues");
            var res = new List<string[]>();
            if (mode == "Aucune") return res;
            var revs = pr.Items.Where(i => i.Genre == "revision").OrderBy(NumRev).ToList();
            IEnumerable<Item> sel = revs;
            if (mode != "Toutes")
            {
                var vues = new HashSet<string>(planche.Valeur("Vues placées (id|x|y|largeur|hauteur en mm)").Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim().Split('|')[0]));
                var nums = new HashSet<string>(pr.Items.Where(a => a.Genre == "annotation" && a.Valeur("Type") == "Nuage" && vues.Contains(a.Valeur("Vue"))).Select(a => a.Valeur("Révision")));
                sel = revs.Where(r => nums.Contains(r.Valeur("Numéro")));
            }
            foreach (Item r in sel) res.Add(new[] { r.Valeur("Numéro"), r.Valeur("Date"), r.Valeur("Description") });
            return res;
        }

        /// <summary>La liste des planches : une ligne par planche (hypothèse : colonnes de la liste de planches de Revit — numéro, nom, révision courante).</summary>
        internal static List<Objet> PlanchesEnObjets(Projet pr)
        {
            var res = new List<Objet>();
            foreach (Item p in pr.Items.Where(i => i.Genre == "planche" && i.Valeur("Dans la liste des planches", "Oui") != "Non"))   // « Appears In Sheet List » décoché = planche omise (aide Autodesk « Omit Sheets from a Sheet List »)
            {
                var o = new Objet { Id = p.Id, Nom = p.Nom };
                foreach (var kv in p.Params) o.Params[kv.Key] = kv.Value;
                foreach (Def d in Schemas.Pour("planche")) if (!o.Params.ContainsKey(d.Cle)) o.Params[d.Cle] = d.Defaut;   // valeurs par défaut du schéma (Format A3, Indice A…)
                var vues = p.Valeur("Vues placées (id|x|y|largeur|hauteur en mm)").Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
                var rv = LignesRevisionsDe(pr, p);
                o.Params["Vues"] = vues.ToString();
                o.Params["Dernière révision"] = rv.Count > 0 ? rv[rv.Count - 1][0] : "";
                o.Params["Date de la dernière révision"] = rv.Count > 0 ? rv[rv.Count - 1][1] : "";
                o.Params["Description de la dernière révision"] = rv.Count > 0 ? rv[rv.Count - 1][2] : "";
                res.Add(o);
            }
            return res;
        }

        /// <summary>Tableau de répartition : une ligne par circuit (colonnes = paramètres du circuit). Colonnes de départ par SUPPOSITION (non relevées dans Revit).</summary>
        internal static List<Objet> CircuitsEnObjets(Projet pr)
        {
            var res = new List<Objet>();
            foreach (Item c in pr.Items.Where(i => i.Genre == "circuit"))
            {
                var o = new Objet { Id = c.Id, Nom = c.Nom };
                foreach (var kv in c.Params) o.Params[kv.Key] = kv.Value;
                foreach (Def d in Schemas.Pour("circuit")) if (!o.Params.ContainsKey(d.Cle)) o.Params[d.Cle] = d.Defaut;
                res.Add(o);
            }
            return res;
        }
    }
}
