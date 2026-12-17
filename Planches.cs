using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DirectBim
{
    /// <summary>Une vue posée sur une planche : centre (x, y) en mm depuis le coin bas-gauche, taille en mm.</summary>
    public class Placement { public string Id; public double X, Y, L, H; }

    public partial class Fenetre
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string ClePlacements = "Vues placées (id|x|y|largeur|hauteur en mm)";

        /// <summary>Dimensions de la feuille en mm : largeur puis hauteur (paysage par défaut, portrait si le paramètre « Orientation » le demande).</summary>
        static double[] FormatPlanche(Item p)
        {
            double[] d = FormatPapier(p);
            bool portrait = string.Equals((p.Valeur("Orientation", "Paysage") ?? "").Trim(), "Portrait", StringComparison.OrdinalIgnoreCase);
            return portrait ? new[] { d[1], d[0] } : d;
        }

        /// <summary>Pas du quadrillage de guidage d'une planche en mm, 0 = aucun (aide Autodesk « Align Views on a Sheet » : Guide Spacing). Suppositions : valeur numérique en mm, bornée de 5 à 500 mm, grille ancrée dans le coin bas-gauche de la feuille.</summary>
        internal static double PasGuidage(Item p)
        {
            double v = P(p.Valeur("Quadrillage de guidage (mm)", "0") ?? "0");
            return v <= 0 || double.IsNaN(v) ? 0 : Math.Max(5, Math.Min(500, v));
        }

        static double[] FormatPapier(Item p)
        {
            string f = p.Valeur("Format (mm)", "");
            var m = System.Text.RegularExpressions.Regex.Match(f, @"^\s*([\d.,]+)\s*[x×]\s*([\d.,]+)\s*$");
            if (m.Success) { double a = P(m.Groups[1].Value), b = P(m.Groups[2].Value); if (a > 50 && b > 50) return new[] { Math.Max(a, b), Math.Min(a, b) }; }
            switch ((p.Valeur("Format", "A3") ?? "A3").Trim().ToUpperInvariant())
            {
                case "A0": return new[] { 1189.0, 841.0 };
                case "A1": return new[] { 841.0, 594.0 };
                case "A2": return new[] { 594.0, 420.0 };
                case "A4": return new[] { 297.0, 210.0 };
                default: return new[] { 420.0, 297.0 };
            }
        }

        /// <summary>Vues placées d'une planche. Celles qui sortent de la feuille ou qui n'ont pas de position sont rangées en grille.</summary>
        List<Placement> Placements(Item p)
        {
            double[] f = FormatPlanche(p);
            var res = new List<Placement>();
            foreach (string e in p.Valeur(ClePlacements).Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] c = e.Trim().Split('|');
                if (c.Length < 5 || !_projet.Items.Any(x => (x.Genre == "vue" || x.Genre == "liste") && x.Id == c[0])) continue;
                res.Add(new Placement { Id = c[0], X = P(c[1]), Y = P(c[2]), L = P(c[3]), H = P(c[4]) });
            }
            foreach (string nom in p.Valeur("Vues placées").Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()))
            {
                Item v = _projet.Items.FirstOrDefault(x => (x.Genre == "vue" || x.Genre == "liste") && x.Nom == nom);
                if (v != null && !res.Any(r => r.Id == v.Id)) res.Add(new Placement { Id = v.Id, X = -1e9, Y = -1e9, L = 0, H = 0 });
            }
            // positions venant d'un autre repère (import) : on recentre et réduit l'ensemble pour qu'il tienne sur la feuille
            var posees = res.Where(r => r.L > 5 && r.H > 5).ToList();
            if (posees.Count > 0 && posees.Any(r => r.X - r.L / 2 < -1 || r.X + r.L / 2 > f[0] + 1 || r.Y - r.H / 2 < -1 || r.Y + r.H / 2 > f[1] + 1))
            {
                double x0 = posees.Min(r => r.X - r.L / 2), x1 = posees.Max(r => r.X + r.L / 2), y0 = posees.Min(r => r.Y - r.H / 2), y1 = posees.Max(r => r.Y + r.H / 2);
                double k = Math.Min(1.0, Math.Min((f[0] - 30) / (x1 - x0), (f[1] - 50) / (y1 - y0)));
                double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
                foreach (Placement r in posees) { r.X = f[0] / 2 + (r.X - cx) * k; r.Y = (f[1] + 25) / 2 + (r.Y - cy) * k; r.L *= k; r.H *= k; }
            }
            // rangement automatique de ce qui n'a pas de position
            int n = 0;
            foreach (Placement r in res)
            {
                bool dedans = r.L > 5 && r.H > 5 && r.X - r.L / 2 >= -1 && r.X + r.L / 2 <= f[0] + 1 && r.Y - r.H / 2 >= -1 && r.Y + r.H / 2 <= f[1] + 1;
                if (dedans) continue;
                double l = Math.Min(f[0] * 0.44, 200), h = Math.Min(f[1] * 0.42, 140);
                int col = n % 2, lig = n / 2; n++;
                r.L = l; r.H = h;
                r.X = 15 + l / 2 + col * (l + 10);
                r.Y = f[1] - 15 - h / 2 - lig * (h + 10);
            }
            return res;
        }

        void SauverPlacements(Item p, List<Placement> l)
        {
            p.Params[ClePlacements] = string.Join(";", l.Select(r => r.Id + "|" + r.X.ToString("0.#", Inv) + "|" + r.Y.ToString("0.#", Inv) + "|" + r.L.ToString("0.#", Inv) + "|" + r.H.ToString("0.#", Inv)));
            p.Params["Modifié par"] = _moi.Pseudo;
            DiffuserItem(p);
        }

        /// <summary>Crée une vue Coupe à partir d'une ligne tracée dans un plan : elle regarde vers la gauche de A → B.</summary>
        void TracerCoupe(double ax, double ay, double bx, double by, double zPlan, double profondeur = 15, string nomVue = null, bool ouvrir = true)
        {
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (len < 0.2) return;
            double rx = (bx - ax) / len, ry = (by - ay) / len;
            double dx = ry, dy = -rx;           // vers le spectateur = opposé du regard (gauche de A → B)
            var os = _projet.Objets.Where(o => !Parasite(o)).ToList();
            double zmin = os.Count > 0 ? os.Min(o => o.Z) - 1 : zPlan - 3, zmax = os.Count > 0 ? os.Max(o => o.Z + Math.Max(0, o.LZ)) + 1 : zPlan + 5;
            Func<double, string> f = v => Math.Round(v, 3).ToString("0.###", Inv);
            int n = 1; while (_projet.Items.Any(x => x.Genre == "vue" && x.Nom == "Coupe " + n)) n++;
            var it = new Item { Genre = "vue", Nom = nomVue ?? "Coupe " + n };
            it.Params["Type de vue"] = "Coupe";
            it.Params["Échelle de la vue"] = "1:100";
            it.Params["Style d'affichage"] = "Lignes cachées";
            it.Params["Niveau de détail"] = "Élevé";
            it.Params["Modifié par"] = _moi.Pseudo;
            it.Params["Plan de coupe (origine ; droite ; haut ; regard ; largeur min,max ; hauteur min,max ; profondeur min,max en m)"] =
                f(ax) + "," + f(ay) + "," + f(zPlan) + " ; " + f(rx) + "," + f(ry) + ",0 ; 0,0,1 ; " + f(dx) + "," + f(dy) + ",0 ; 0," + f(len) + " ; " + f(zmin - zPlan) + "," + f(zmax - zPlan) + " ; -" + f(profondeur) + ",0";
            _projet.Items.Add(it); _sale = true;
            DiffuserItem(it); RemplirArbre();
            EnvoyerAnnots();
            if (ouvrir) OuvrirItem(it);
            _etat.Text = it.Nom + " créée : modifie « Plan de coupe » dans les propriétés pour changer sa profondeur ou sa hauteur.";
        }

        /// <summary>
        /// Bulle de détail (Revit : « Callout », rectangle tracé dans une vue parente ; aide Autodesk « Create a Rectangular Callout View » et « About Callout Views »).
        /// Crée une vue du même type que la vue parente, rognée sur le rectangle (« Zone cadrée »), à une échelle plus fine ; supprimer la vue parente supprime la bulle.
        /// Le nom « Détail n » et la copie des autres paramètres de la vue parente sont des suppositions (l'aide ne les décrit pas).
        /// </summary>
        internal Item TracerDetail(double x1, double y1, double x2, double y2, Item parent = null, bool ouvrir = true)
        {
            parent = parent ?? _ongletActif;
            if (parent == null || parent.Genre != "vue" || parent.Valeur("Type de vue") != "Plan" && parent.Valeur("Type de vue") != "Plan de plafond") return null;
            double xa = Math.Min(x1, x2), xb = Math.Max(x1, x2), ya = Math.Min(y1, y2), yb = Math.Max(y1, y2);
            if (xb - xa < 0.2 || yb - ya < 0.2) return null;
            Func<double, string> f = v => Math.Round(v, 3).ToString("0.###", Inv);
            int n = 1; while (_projet.Items.Any(x => x.Genre == "vue" && x.Nom == "Détail " + n)) n++;
            var it = new Item { Genre = "vue", Nom = "Détail " + n };
            foreach (var kv in parent.Params) if (kv.Key != "Planche" && kv.Key != "Numéro de la planche" && kv.Key != "Numéro de détail" && kv.Key != "Titre sur la planche" && kv.Key != "Gabarit de vue") it.Params[kv.Key] = kv.Value;
            it.Params["Échelle de la vue"] = Schemas.EchelleDetail(parent);
            it.Params.Remove("Rapport de l'échelle personnalisée");
            it.Params["Rogner la vue"] = "Oui";
            it.Params["Zone cadrée (m)"] = f(xa) + "," + f(ya) + "," + f(xb) + "," + f(yb);
            it.Params["Vue parente"] = parent.Id;
            it.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(it); _sale = true;
            DiffuserItem(it); RemplirArbre(); EnvoyerAnnots();
            if (ouvrir) OuvrirItem(it);
            _etat.Text = it.Nom + " créée (échelle " + it.Valeur("Échelle de la vue") + ") : modifie « Zone cadrée » dans les propriétés pour changer son étendue.";
            return it;
        }

        /// <summary>Bulles de détail à dessiner dans une vue : rectangle (zone cadrée du détail) + numéro de détail / planche comme les repères de coupe.</summary>
        List<object> BullesDetail(Item parent)
        {
            var r = new List<object>();
            if (parent == null) return r;
            foreach (var v in _projet.Items.Where(x => x.Genre == "vue" && x.Valeur("Vue parente") == parent.Id))
            {
                string[] p = v.Valeur("Zone cadrée (m)", "").Split(',');
                if (p.Length != 4) continue;
                Item pl = PlancheDe(v); string det = pl == null ? "" : NumeroDetail(pl, v), fol = pl == null ? "" : (pl.Valeur("Numéro").Length > 0 ? pl.Valeur("Numéro") : pl.Nom);
                var num = System.Text.RegularExpressions.Regex.Match(v.Nom, @"\d+\s*$");
                r.Add(new { id = v.Id, nom = v.Nom, det, fol, num = num.Success ? num.Value.Trim() : v.Nom.Substring(0, Math.Min(1, v.Nom.Length)), x1 = P(p[0]), y1 = P(p[1]), x2 = P(p[2]), y2 = P(p[3]) });
            }
            return r;
        }

        /// <summary>
        /// Retourne une coupe (Revit : la commande de retournement posée sur le repère de coupe inverse le sens de regard). Droite et regard sont inversés, la plage de
        /// largeur est symétrisée : A et B s'échangent, le repère montre l'autre côté. Retourner deux fois redonne la coupe d'origine. Renvoie faux si ce n'est pas une coupe.
        /// </summary>
        internal bool RetournerCoupe(Item v)
        {
            if (v == null || v.Genre != "vue" || v.Valeur("Type de vue") != "Coupe") return false;
            string cle = v.Params.Keys.FirstOrDefault(k => k.StartsWith("Plan de coupe")); if (cle == null) return false;
            string[] g = v.Params[cle].Split(';'); if (g.Length != 7) return false;
            try
            {
                Func<string, double[]> lire = t => t.Split(',').Select(c => P(c.Trim())).ToArray();
                Func<double, string> f = x => (Math.Round(x, 3) + 0.0).ToString("0.###", Inv);
                double[] r = lire(g[1]), d = lire(g[3]), w = lire(g[4]);
                if (r.Length != 3 || d.Length != 3 || w.Length != 2) return false;
                g[1] = " " + string.Join(",", r.Select(x => f(-x))) + " ";
                g[3] = " " + string.Join(",", d.Select(x => f(-x))) + " ";
                g[4] = " " + f(-w[1]) + "," + f(-w[0]) + " ";
                v.Params[cle] = string.Join(";", g).Trim();
            }
            catch { return false; }
            v.Params["Modifié par"] = _moi.Pseudo;
            DiffuserItem(v);
            return true;
        }

        /// <summary>Commande « Retourner la coupe » : la vue active (ou la sélection) si c'est une coupe.</summary>
        void RetournerCoupeActive()
        {
            Item v = _ongletActif ?? _selItem;
            if (v == null || v.Genre != "vue" || v.Valeur("Type de vue") != "Coupe") { _etat.Text = "Ouvre ou sélectionne une coupe à retourner."; return; }
            if (!RetournerCoupe(v)) { _etat.Text = "« " + v.Nom + " » n'a pas de plan de coupe lisible."; return; }
            _sale = true; EnvoyerAnnots();
            if (_ongletActif == v) OuvrirItem(v);
            _etat.Text = v.Nom + " retournée : elle regarde de l'autre côté.";
        }

        /// <summary>Crée les quatre élévations (Nord, Sud, Est, Ouest) autour de l'emprise du modèle : chaque vue regarde la façade du côté indiqué, depuis l'extérieur (hypothèse : le nom est celui de la façade montrée).</summary>
        internal int CreerElevations()
        {
            var os = _projet.Objets.Where(o => !Parasite(o)).ToList(); if (os.Count == 0) { _etat.Text = "Rien à montrer : le projet est vide."; return 0; }
            double x0 = os.Min(o => Math.Min(o.X, o.EstCdc ? o.X2 : o.X)), x1 = os.Max(o => Math.Max(o.X, o.EstCdc ? o.X2 : o.X)), y0 = os.Min(o => Math.Min(o.Y, o.EstCdc ? o.Y2 : o.Y)), y1 = os.Max(o => Math.Max(o.Y, o.EstCdc ? o.Y2 : o.Y)), m = 1, z = ZTravail();
            double lx = x1 - x0 + 2 * m, ly = y1 - y0 + 2 * m; int n = 0;
            Action<string, double, double, double, double, double> faire = (nom, ax, ay, bx, by, prof) => { if (_projet.Items.Any(i => i.Genre == "vue" && i.Nom == nom)) return; TracerCoupe(ax, ay, bx, by, z, prof, nom, false); n++; };
            faire("Élévation Nord", x1 + m, y1 + m, x0 - m, y1 + m, ly);
            faire("Élévation Sud", x0 - m, y0 - m, x1 + m, y0 - m, ly);
            faire("Élévation Est", x1 + m, y0 - m, x1 + m, y1 + m, lx);
            faire("Élévation Ouest", x0 - m, y1 + m, x0 - m, y0 - m, lx);
            _etat.Text = n + " élévation(s) créée(s) autour du modèle."; return n;
        }

        // ---------- modélisation native : mur, dalle, chemin de câbles tracés à la souris
        double ZTravail()
        {
            Item niv = _selItem != null && _selItem.Genre == "niveau" ? _selItem : null;
            if (niv == null && _ongletActif != null) { string n = _ongletActif.Valeur("Niveau"); niv = _projet.Items.FirstOrDefault(x => x.Genre == "niveau" && x.Nom == n); }
            return niv == null ? 0 : P(niv.Valeur("Altitude (m)", "0")) + Decalage(niv);
        }

        void ChoisirOutil(string k)
        {
            _cdcDernier = null; _murDernier = null; _conduitDernier = null;
            if (k == "nuage" && RevisionCourante() == null)
            {
                // Revit : un projet a toujours au moins une révision ; sans aucune, on en crée une. Si toutes sont émises, une nouvelle est nécessaire (bouton Révision).
                if (Revisions().Count == 0) CreerRevision("Révision 1");
                else { _etat.Text = "Nuage de révision : toutes les révisions sont émises, crée une nouvelle révision (bouton Révision)."; return; }
            }
            try { _web.Focus(); } catch { }
            if (k.StartsWith("fam:"))
            {
                Item fam = _projet.Items.FirstOrDefault(i => i.Genre == "famille" && i.Id == k.Substring(4));
                if (fam != null)
                {
                    var parts = PartiesFamille(fam, null).Select(p => new { x = p.X, y = p.Y, z = p.Z, lx = p.LX, ly = p.LY, lz = p.LZ }).ToList();
                    Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "outil", k, z = ZTravail(), nom = fam.Nom, parts }));
                    _etat.Text = "Pose : " + fam.Nom + " · Espace tourne · Échap termine.";
                    return;
                }
            }
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "outil", k, z = ZTravail() }));
            _etat.Text = (k == "separateur" ? "Séparateur de pièces" : k == "ligne" ? "Ligne" : k == "rect" ? "Rectangle" : k == "cercle" ? "Cercle" : k == "piece" ? "Pièce" : k == "plafondAuto" ? "Plafond automatique" : k == "solAuto" ? "Sol automatique" : k == "grille" ? "Quadrillage" : k == "etiquette" ? "Étiquette" : k == "conduit" ? "Conduit" : k == "poutre" ? "Poutre" : k == "escalier" ? "Escalier" : k == "garde" ? "Garde-corps" : k == "fil" ? "Fil" : k == "mesure" ? "Mesurer" : k == "miroir" ? "Miroir" : k == "aligner" ? "Aligner" : k == "decaler" ? "Décalage" : k == "coin1" ? "Couper/Prolonger un élément" : k == "coin" ? "Couper/Prolonger" : k == "fractionner" ? "Fractionner" : k == "fractionnerG" ? "Fractionner avec espace" : k == "reseau" ? "Réseau" : k == "reseauR" ? "Réseau radial" : k == "echelle" ? "Échelle" : k == "pivoter" ? "Pivoter" : k == "altitude" ? "Cote d'altitude" : k == "nuage" ? "Nuage de révision" : k == "reproduire" ? "Reproduire le type" : k == "deplacer" ? "Déplacer" : k == "mur" ? "Mur" : k == "dalle" ? "Dalle" : k == "plafond" ? "Plafond" : k == "toit" ? "Toit" : k == "cote" ? "Cote" : k == "texte" ? "Texte" : "Chemin de câbles") + " : clique dans la vue. Échap termine.";
        }

        /// <summary>Repères de coupe à dessiner dans les plans : une ligne A → B par vue Coupe (lue dans « Plan de coupe »), avec son numéro.</summary>
        /// <summary>
        /// Numéro de détail d'une vue sur une planche (Revit : « Detail Number », unique par planche, numéro de la vue sur la planche ; par défaut l'ordre de pose). Le
        /// repère de coupe affiche numéro de détail et numéro de planche quand la vue est sur une planche (aide Autodesk « Setting Parameters for the Section Head »).
        /// </summary>
        internal string NumeroDetail(Item planche, Item vue)
        {
            string n = vue.Valeur("Numéro de détail", ""); if (n.Length > 0) return n;
            var ids = Placements(planche).Select(r => r.Id).Where(id => _projet.Items.Any(i => i.Id == id && i.Genre == "vue")).ToList();
            int k = ids.IndexOf(vue.Id); return k < 0 ? "" : (k + 1).ToString();
        }

        /// <summary>La planche qui porte une vue (la première), ou null.</summary>
        internal Item PlancheDe(Item vue)
        {
            return _projet.Items.FirstOrDefault(p => p.Genre == "planche" && p.Valeur(ClePlacements).Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Any(e => e.Trim().StartsWith(vue.Id + "|")));
        }

        /// <summary>Export PDF en cours avec « Masquer les repères non référencés » : un repère dont la vue n'est sur aucune planche n'est pas tracé (Revit : option « Hide unreferenced view tags » de l'export PDF ; SUPPOSITION : « non référencé » = vue absente de toute planche, l'aide lue ne le définit pas).</summary>
        internal bool MasquerReperesNonRef;

        /// <summary>Export PDF en cours avec « Remplacer la demi-teinte par des lignes fines » (Revit : PDFExportOptions.ReplaceHalftoneWithThinLines, « Whether to replace halftone with thin lines » : seule phrase de l'aide).
        /// SUPPOSITION : un trait en demi-teinte (sous-couche) est alors tracé noir au trait le plus fin (0,09 mm, plume des murs minces) au lieu du gris ; l'aide ne donne ni épaisseur ni couleur.</summary>
        internal static bool DemiEnLignesFines;

        /// <summary>Export PDF en cours avec « Masquer les limites de cadrage » (Revit : PDFExportOptions.HideCropBoundaries, « Whether to hide crop boundaries » : seule phrase de l'aide). SUPPOSITION : la zone de cadrage visible n'est alors pas tracée dans le PDF, même si la vue la montre à l'écran.</summary>
        internal static bool MasquerCadres;

        /// <summary>Plume et gris d'un trait : (plume en mm, gris ou -1 = noir). Un trait en demi-teinte devient noir fin quand l'option est active.</summary>
        internal static double[] StyleTrait(bool demi, double plume)
        {
            if (!demi) return new[] { plume, -1 };
            return DemiEnLignesFines ? new[] { Math.Min(plume, 0.09), -1 } : new[] { plume, 0.66 };
        }

        /// <summary>Repères de coupe à tracer. denVue &gt; 0 : échelle de la vue qui les affiche ; un repère disparaît quand cette échelle est plus grossière (dénominateur plus grand) que son paramètre
        /// « Masquer aux échelles plus grossières que » (Revit : « Hide at scales coarser than », défaut 1:100 ; sources : article Autodesk « Section Line disappears when changing the plan view scale » et cad-notes.com, aide officielle illisible ici).
        /// SUPPOSITION : la propriété est lue sur la vue de coupe ; égalité = visible.</summary>
        List<object> Reperes(double denVue = 0)
        {
            var r = new List<object>();
            foreach (var v in _projet.Items.Where(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe"))
            {
                if (MasquerReperesNonRef && PlancheDe(v) == null) continue;
                if (denVue > 0) { var mh = System.Text.RegularExpressions.Regex.Match(v.Valeur("Masquer aux échelles plus grossières que", "1:100"), @"^\s*1\s*:\s*(\d+(?:[.,]\d+)?)\s*$"); double dh; if (mh.Success && double.TryParse(mh.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out dh) && denVue > dh) continue; }
                string cle = v.Params.Keys.FirstOrDefault(k => k.StartsWith("Plan de coupe"));
                string[] g = cle == null ? new string[0] : v.Params[cle].Split(';');
                if (g.Length != 7) continue;
                try
                {
                    Item pl = PlancheDe(v); string det = pl == null ? "" : NumeroDetail(pl, v), fol = pl == null ? "" : (pl.Valeur("Numéro").Length > 0 ? pl.Valeur("Numéro") : pl.Nom);
                    double[] o = g[0].Split(',').Select(c => P(c.Trim())).ToArray(), d = g[1].Split(',').Select(c => P(c.Trim())).ToArray(), w = g[4].Split(',').Select(c => P(c.Trim())).ToArray();
                    var num = System.Text.RegularExpressions.Regex.Match(v.Nom, @"\d+\s*$");
                    r.Add(new { id = v.Id, nom = v.Nom, det, fol, num = num.Success ? num.Value.Trim() : v.Nom.Substring(0, Math.Min(1, v.Nom.Length)),
                        ax = o[0] + d[0] * w[0], ay = o[1] + d[1] * w[0], bx = o[0] + d[0] * w[1], by = o[1] + d[1] * w[1] });
                }
                catch { }
            }
            return r;
        }

        void EnvoyerAnnots()
        {
            Item v = _ongletActif;
            var l = v == null ? new List<object>() : _projet.Items.Where(x => x.Genre == "annotation" && x.Valeur("Vue") == v.Id).Select(a =>
            {
                if (a.Valeur("Type") == "Nuage")
                {
                    Item rv = Revisions().FirstOrDefault(r => r.Valeur("Numéro") == a.Valeur("Révision"));
                    return (object)new { id = a.Id, k = "nuage", x1 = P(a.Valeur("X1")), y1 = P(a.Valeur("Y1")), x2 = P(a.Valeur("X2")), y2 = P(a.Valeur("Y2")), txt = a.Valeur("Révision"), sens = a.Valeur("Sens des arcs", "Extérieur"), aff = rv == null ? "Nuage et repère" : rv.Valeur("Affichage", "Nuage et repère") };
                }
                if (a.Valeur("Type") == "Altitude")
                {
                    Objet cb = Trouver(a.Valeur("Cible")); if (cb == null) return null;
                    return (object)new { id = a.Id, k = "alt", x1 = P(a.Valeur("X1")), y1 = P(a.Valeur("Y1")), x2 = cb.EstCdc ? (cb.X + cb.X2) / 2 : cb.X, y2 = cb.EstCdc ? (cb.Y + cb.Y2) / 2 : cb.Y, txt = AltitudeTexte(cb, a) };
                }
                if (a.Valeur("Type") != "Étiquette") return (object)new
                {
                    id = a.Id, k = a.Valeur("Type") == "Cote" ? "cote" : "texte",
                    x1 = P(a.Valeur("X1")), y1 = P(a.Valeur("Y1")), x2 = P(a.Valeur("X2")), y2 = P(a.Valeur("Y2")), txt = a.Valeur("Texte")
                };
                // étiquette : le texte est lu dans le paramètre de l'objet visé, donc toujours à jour
                Objet cible = Trouver(a.Valeur("Cible"));
                if (cible == null) return null;
                double cx = cible.EstCdc ? (cible.X + cible.X2) / 2 : cible.X, cy = cible.EstCdc ? (cible.Y + cible.Y2) / 2 : cible.Y;
                return (object)new { id = a.Id, k = "etiq", x1 = P(a.Valeur("X1")), y1 = P(a.Valeur("Y1")), x2 = cx, y2 = cy, txt = ValeurEtiquette(cible, a.Valeur("Paramètre affiché")) };
            }).Where(x => x != null).ToList();
            double den = 100;
            { double dv = Schemas.DenomEchelle(v); if (dv > 0) den = dv; }
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "annots", den, l, rep = Reperes(den), bul = BullesDetail(v), cadre = CadreVisible(v) }));
        }

        /// <summary>Rectangle de la zone de cadrage (x min, y min, x max, y max) à tracer dans la vue : seulement si « Zone de cadrage visible » vaut Oui (Revit : « Crop Region Visible », défaut Non) ; indépendant de « Rogner la vue ».</summary>
        internal static double[] CadreVisible(Item v)
        {
            if (v == null || MasquerCadres || v.Valeur("Zone de cadrage visible", "Non") != "Oui") return null;
            string[] p = v.Valeur("Zone cadrée (m)", "").Split(',');
            if (p.Length != 4) return null;
            var z = new double[4];
            for (int i = 0; i < 4; i++) z[i] = P(p[i]);
            return z[2] > z[0] && z[3] > z[1] ? z : null;
        }

        static string ValeurEtiquette(Objet o, string param)
        {
            if (string.IsNullOrEmpty(param) || param == "Nom") return o.Nom;
            string v; return o.Params.TryGetValue(param, out v) ? v : "";
        }

        /// <summary>Étiquette (comme « Étiqueter par catégorie » de Revit) : un texte lié à un objet, qui affiche l'un de ses paramètres, relié à l'objet par un trait.</summary>
        Item CreerEtiquette(Objet cible, double x, double y, string param)
        {
            var an = new Item { Genre = "annotation", Nom = "Étiquette" };
            if (string.IsNullOrEmpty(param)) param = cible.Params.ContainsKey("Circuit") ? "Circuit" : "Nom";
            an.Params["Type"] = "Étiquette"; an.Params["Vue"] = _ongletActif.Id; an.Params["Cible"] = cible.Id; an.Params["Paramètre affiché"] = param;
            an.Params["X1"] = x.ToString("0.###", Inv); an.Params["Y1"] = y.ToString("0.###", Inv); an.Params["X2"] = ""; an.Params["Y2"] = ""; an.Params["Texte"] = ""; an.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(an); DiffuserItem(an); return an;
        }

        void Etiqueter(string id, double x, double y)
        {
            Objet o = Trouver(id);
            if (_ongletActif == null || _ongletActif.Valeur("Type de vue") == "3D") { _etat.Text = "Les étiquettes se posent dans un plan : ouvre un plan d'abord."; return; }
            if (o == null) { _etat.Text = "Étiquette : clique un objet."; return; }
            CreerEtiquette(o, x, y, null); RemplirArbre(); EnvoyerAnnots();
            _etat.Text = "Étiquette posée sur " + o.Nom + " (paramètre « " + (o.Params.ContainsKey("Circuit") ? "Circuit" : "Nom") + " ») ; change « Paramètre affiché » dans ses propriétés.";
        }

        /// <summary>Étiqueter tout (comme « Tag All Not Tagged ») : une étiquette sur chaque objet du niveau du plan qui porte le paramètre choisi et n'en a pas encore.</summary>
        void EtiqueterTout()
        {
            if (_ongletActif == null || _ongletActif.Valeur("Type de vue") == "3D") { _etat.Text = "Étiqueter tout : ouvre un plan d'abord."; return; }
            string param = Choisir("Paramètre à afficher", new[] { "Circuit", "Tableau", "Famille", "Nom" }); if (string.IsNullOrEmpty(param)) return;
            int n = EtiqueterObjets(param);
            RemplirArbre(); EnvoyerAnnots(); _etat.Text = n + " étiquette(s) posée(s).";
        }

        int EtiqueterObjets(string param)
        {
            string niveau = _ongletActif.Valeur("Niveau");
            var deja = new HashSet<string>(_projet.Items.Where(i => i.Genre == "annotation" && i.Valeur("Type") == "Étiquette" && i.Valeur("Vue") == _ongletActif.Id).Select(i => i.Valeur("Cible")));
            int n = 0;
            foreach (Objet o in _projet.Objets.ToList())
            {
                if (o.EstCdc && o.Params.ContainsKey("Catégorie") && (o.Params["Catégorie"] == "Lignes" || o.Params["Catégorie"] == "Quadrillages" || o.Params["Catégorie"] == "Séparateurs de pièces")) continue;
                if (deja.Contains(o.Id) || ValeurEtiquette(o, param).Length == 0) continue;
                if (niveau.Length > 0 && o.Params.ContainsKey("Niveau") && o.Params["Niveau"] != niveau) continue;
                if (param != "Nom" && !o.Params.ContainsKey(param)) continue;
                double cx = o.EstCdc ? (o.X + o.X2) / 2 : o.X, cy = o.EstCdc ? (o.Y + o.Y2) / 2 : o.Y;
                CreerEtiquette(o, cx + 0.3, cy + 0.3, param); n++;
            }
            return n;
        }

        /// <summary>Pièce (comme « Room » de Revit) : région fermée par les murs du plan. Surface calculée sur la grille de remplissage (précision ≈ 1 %) ; nom et numéro à renommer.</summary>
        void CreerPiece(List<double[]> contour, double aire, double z)
        {
            if (contour.Count < 3) { _etat.Text = "Pièce : contour invalide."; return; }
            int n = 1; var numeros = new HashSet<string>(_projet.Objets.Where(o => o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces").Select(o => o.Params.ContainsKey("Numéro") ? o.Params["Numéro"] : ""));
            while (numeros.Contains(n.ToString())) n++;
            double x0 = contour.Min(c => c[0]), x1 = contour.Max(c => c[0]), y0 = contour.Min(c => c[1]), y1 = contour.Max(c => c[1]), per = 0;
            for (int i = 0; i < contour.Count; i++) { var a = contour[i]; var b = contour[(i + 1) % contour.Count]; per += Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1])); }
            string niveau = _ongletActif != null ? _ongletActif.Valeur("Niveau") : "";
            // le centre d'étiquette : centre de l'emprise
            var o2 = new Objet { Dossier = _dossierSel, Type = "equipement", Nom = "Pièce", X = (x0 + x1) / 2, Y = (y0 + y1) / 2, Z = z, LX = x1 - x0, LY = y1 - y0, LZ = 0.01, Couleur = "#DDE1E6" };
            o2.Params["Catégorie"] = "Pièces"; o2.Params["Famille"] = "Pièce"; o2.Params["Numéro"] = n.ToString(); o2.Params["Surface (m²)"] = aire.ToString("0.##", Inv); o2.Params["Périmètre (m)"] = per.ToString("0.##", Inv); o2.Params["Hauteur (m)"] = "2.7";
            o2.Params["Contour"] = string.Join(";", contour.Select(c => c[0].ToString("0.###", Inv) + "," + c[1].ToString("0.###", Inv)));
            if (niveau.Length > 0) o2.Params["Niveau"] = niveau;
            AssurerAncre(o2); _projet.Objets.Add(o2); Diffuser(o2);
            _selIds.Clear(); _selIds.Add(o2.Id);
            Historiser("Pièce", new List<Pas> { new Pas { Id = o2.Id, Avant = null, Apres = Cloner(o2) } });
            FinModification(true, true);
            _etat.Text = "Pièce " + n + " : " + aire.ToString("0.##", Inv).Replace('.', ',') + " m², périmètre " + per.ToString("0.##", Inv).Replace('.', ',') + " m. Renomme-la dans ses propriétés.";
        }

        /// <summary>Sol automatique (paramètre sol) : même mécanique, dalle de 20 cm sous le niveau (comme la dalle tracée), catégorie Sols ; source Autodesk « Create a Floor » (Pick Walls), titre seul relu : les détails (retrait, jonction) sont des SUPPOSITIONS.
        /// Plafond automatique (comme « Automatic Ceiling » de Revit) : un clic à l'intérieur de murs qui forment une boucle fermée pose un plafond dans ces limites ; les séparateurs de pièces sont ignorés.
        /// Source Autodesk : aide « Create a Ceiling » (Automatic Ceiling actif par défaut). SUPPOSITIONS : même altitude (2,70 m au-dessus du niveau) et même épaisseur (2 cm) que le plafond tracé à la main ; le moteur n'a pas de volume à contour libre :
        /// le plafond est un parallélépipède sur l'emprise du contour (exact pour une pièce rectangulaire), le contour réel est gardé dans le paramètre « Contour ».</summary>
        void CreerPlafondAuto(List<double[]> contour, double aire, double z, bool sol = false)
        {
            if (contour.Count < 3) { _etat.Text = (sol ? "Sol" : "Plafond") + " : contour invalide."; return; }
            double x0 = contour.Min(c => c[0]), x1 = contour.Max(c => c[0]), y0 = contour.Min(c => c[1]), y1 = contour.Max(c => c[1]), ep = sol ? 0.2 : 0.02;
            string niveau = _ongletActif != null ? _ongletActif.Valeur("Niveau") : "";
            var o = new Objet { Dossier = _dossierSel, Type = "equipement", Nom = sol ? "Dalle" : "Plafond", X = (x0 + x1) / 2, Y = (y0 + y1) / 2, Z = sol ? z - ep : z + 2.7 - ep, LX = x1 - x0, LY = y1 - y0, LZ = ep, Couleur = sol ? "#9AA3AD" : "#E9ECF0" };
            o.Params["Catégorie"] = sol ? "Sols" : "Plafonds"; o.Params["Famille"] = sol ? "Dalle" : "Plafond"; o.Params["Épaisseur (m)"] = ep.ToString("0.##", Inv); o.Params["Surface (m²)"] = aire.ToString("0.##", Inv);
            o.Params["Contour"] = string.Join(";", contour.Select(c => c[0].ToString("0.###", Inv) + "," + c[1].ToString("0.###", Inv)));
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            AssurerAncre(o); _projet.Objets.Add(o); Diffuser(o);
            _selIds.Clear(); _selIds.Add(o.Id);
            Historiser(sol ? "Sol automatique" : "Plafond automatique", new List<Pas> { new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) } });
            FinModification(true, true);
            _etat.Text = (sol ? "Sol automatique : " : "Plafond automatique : ") + aire.ToString("0.##", Inv).Replace('.', ',') + " m².";
        }

        /// <summary>Quadrillage : ligne de repère nommée, visible dans tous les plans. Nom suivant = incrément du dernier (1→2, A→B), à renommer au besoin.</summary>
        string ProchainQuadrillage()
        {
            var noms = _projet.Objets.Where(o => o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Quadrillages").Select(o => o.Nom).ToList();
            if (noms.Count == 0) return "1";
            string d = noms[noms.Count - 1]; int n;
            if (int.TryParse(d, out n)) { while (noms.Contains(n.ToString())) n++; return (n + (noms.Contains(n.ToString()) ? 1 : 0)).ToString(); }
            if (d.Length == 1 && char.IsLetter(d[0])) { char c = d[0]; do { c++; } while (noms.Contains(c.ToString()) && c < 'Z'); return c.ToString(); }
            return d + "1";
        }

        /// <summary>Cercle de détail : 48 segments de ligne (le moteur n'a pas encore d'arc).</summary>
        static double[][] Cercle(double cx, double cy, double r)
        {
            var t = new List<double[]>(); const int n = 48;
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, b = 2 * Math.PI * (i + 1) / n;
                t.Add(new[] { cx + r * Math.Cos(a), cy + r * Math.Sin(a), cx + r * Math.Cos(b), cy + r * Math.Sin(b) });
            }
            return t.ToArray();
        }

        /// <summary>Nom de fichier PDF d'une planche d'après sa règle « Nom du fichier PDF » : <Numéro>, <Nom>, <Format>, <Indice>, <Statut>, <Date>, <Émetteur> sont remplacés par les valeurs de la planche (l'aide Autodesk « Export a PDF File » donne l'exemple <SheetNumber>-<SheetName>) ; caractères interdits remplacés par « - », « planche » si le résultat est vide. Règle vide ou illisible : « <Numéro>-<Nom> ».</summary>
        internal static string NomFichierPlanche(Item p)
        {
            string regle = (p.Valeur("Nom du fichier PDF", "") ?? "").Trim(); if (regle.Length == 0) regle = "<Numéro>-<Nom>";
            string num = (p.Valeur("Numéro", "") ?? "").Trim();
            string r = regle.Replace("<Numéro>", num).Replace("<Nom>", p.Nom).Replace("<Format>", p.Valeur("Format", "")).Replace("<Indice>", p.Valeur("Indice", "")).Replace("<Statut>", p.Valeur("Statut", "")).Replace("<Date>", p.Valeur("Date", "")).Replace("<Émetteur>", p.Valeur("Émetteur", ""));
            if (regle == "<Numéro>-<Nom>" && num.Length == 0) r = p.Nom;   // pas de numéro : pas de tiret orphelin
            string nom = string.Concat(r.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim().Trim('-', ' ').Trim();
            return nom.Length == 0 ? "planche" : nom;
        }

        /// <summary>Exporte toutes les planches du projet en PDF dans un dossier (un fichier par planche, nommé d'après la planche) ; rend le nombre de fichiers écrits.</summary>
        internal async Task<int> ExporterToutesPlanches(string dossier, Item jeu = null)
        {
            int n = 0; Directory.CreateDirectory(dossier);
            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AppliquerOptionsJeu(jeu);
            try {
            foreach (Item p in jeu != null ? PlanchesDuJeu(_projet.Items, jeu) : _projet.Items.Where(i => i.Genre == "planche").ToList())
            {
                try
                {
                    string nom = NomFichierPlanche(p);
                    if (nom.Length == 0) nom = "planche"; string base_ = nom; int k = 2; while (!vus.Add(nom)) nom = base_ + " (" + (k++) + ")";
                    string chemin = System.IO.Path.Combine(dossier, nom + ".pdf");
                    if (File.Exists(chemin)) File.Delete(chemin);
                    var w = new FenetrePlanche(this, p); await w.Actualiser(); w.ExporterPour(chemin, jeu); w.Close();
                    if (File.Exists(chemin)) n++;
                }
                catch (Exception ex) { _etat.Text = "Export de « " + p.Nom + " » impossible : " + ex.Message; }
            }
            return n;
            } finally { MasquerReperesNonRef = false; DemiEnLignesFines = false; MasquerCadres = false; EnvoyerAnnots(); }
        }

        /// <summary>Options d'un jeu de planches qui agissent sur le dessin (repères non référencés, demi-teinte, limites de cadrage).</summary>
        void AppliquerOptionsJeu(Item jeu)
        {
            MasquerReperesNonRef = jeu != null && jeu.Valeur("Masquer les repères non référencés", "Non") == "Oui";
            DemiEnLignesFines = jeu != null && jeu.Valeur("Remplacer la demi-teinte par des lignes fines", "Non") == "Oui";
            MasquerCadres = jeu != null && jeu.Valeur("Masquer les limites de cadrage", "Non") == "Oui";
        }

        /// <summary>Jeu de planches « Combiner en un seul PDF » = Non : un fichier par planche dans un dossier.</summary>
        internal static bool JeuEnFichiersSepares(Item jeu) { return jeu != null && jeu.Valeur("Combiner en un seul PDF", "Oui") == "Non"; }

        /// <summary>Jeu de planches en un seul PDF (une page par planche, dans l'ordre des numéros) ; rend le nombre de pages.</summary>
        internal async Task<int> ExporterJeuPdf(string chemin, Item jeu = null)
        {
            PdfMini pdf = null; int n = 0;
            AppliquerOptionsJeu(jeu);
            try {
            var aExporter = jeu != null ? PlanchesDuJeu(_projet.Items, jeu) : _projet.Items.Where(i => i.Genre == "planche").OrderBy(i => i.Valeur("Numéro", ""), new Naturel()).ThenBy(i => i.Nom, new Naturel()).ToList();
            foreach (Item p in aExporter)
            {
                try
                {
                    var w = new FenetrePlanche(this, p); await w.Actualiser();
                    double[] f = FormatPlanche(p);
                    if (pdf == null) pdf = new PdfMini(f[0], f[1]) { LiensBleus = jeu != null && jeu.Valeur("Liens de vue en bleu", "Non") == "Oui", MasquerCoincidentes = jeu != null && jeu.Valeur("Masquer les lignes coïncidentes", "Non") == "Oui" }; else pdf.NouvellePage(f[0], f[1]);
                    pdf.NomPage(p.Valeur("Numéro").Length > 0 ? p.Valeur("Numéro") : p.Nom);   // même clé que « fol » des repères de coupe
                    string num = p.Valeur("Numéro", "").Trim();
                    pdf.Signet(num.Length > 0 ? num + " - " + p.Nom : p.Nom);   // signet par planche (supposition : l'aide Autodesk consultée ne décrit pas de signets)
                    w.DessinerPdf(pdf); w.Close(); n++;
                }
                catch (Exception ex) { _etat.Text = "Planche « " + p.Nom + " » ignorée : " + ex.Message; }
            }
            if (pdf != null) File.WriteAllBytes(chemin, pdf.Octets());
            return n;
            } finally { MasquerReperesNonRef = false; DemiEnLignesFines = false; MasquerCadres = false; EnvoyerAnnots(); }
        }

        /// <summary>
        /// Export PDF d'une seule vue (Revit : « Current Window » de « Export a PDF File » : le contenu de la fenêtre active, sans planche). La vue remplit
        /// une page au format et à l'orientation choisis (A3 paysage par défaut), sans cartouche ni tableau de révisions.
        /// </summary>
        internal async Task<bool> ExporterVuePdf(Item vue, string chemin, string format = "A3", string orientation = "Paysage")
        {
            try
            {
                var tmp = new Item { Genre = "planche", Nom = vue.Nom };
                tmp.Params["Format"] = format; tmp.Params["Orientation"] = orientation;
                double[] f = FormatPlanche(tmp);
                tmp.Params[ClePlacements] = vue.Id + "|" + (f[0] / 2).ToString("0.#", Inv) + "|" + (f[1] / 2).ToString("0.#", Inv) + "|" + (f[0] - 10).ToString("0.#", Inv) + "|" + (f[1] - 10).ToString("0.#", Inv);
                var w = new FenetrePlanche(this, tmp) { SansCartouche = true };
                await w.Actualiser();
                if (File.Exists(chemin)) File.Delete(chemin);
                w.ExporterPour(chemin); w.Close();
                return File.Exists(chemin);
            }
            catch (Exception ex) { _etat.Text = "Export de la vue impossible : " + ex.Message; return false; }
        }

        async void ExporterVue()
        {
            Item v = _ongletActif;
            if (v == null || v.Genre != "vue") { _etat.Text = "Exporter la vue : ouvre d'abord une vue."; return; }
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "PDF|*.pdf", FileName = v.Nom.Replace(':', '-').Replace('/', '-') + ".pdf" }; if (TestBoites.Dlg(d) != true) return;
            string fmt = Choisir("Format du papier", new[] { "A3", "A4", "A2", "A1", "A0" }); if (string.IsNullOrEmpty(fmt)) return;
            string ori = Choisir("Orientation", new[] { "Paysage", "Portrait" }); if (string.IsNullOrEmpty(ori)) return;
            _etat.Text = "Export de la vue en cours…";
            bool ok = await ExporterVuePdf(v, d.FileName, fmt, ori);
            if (ok) _etat.Text = "Vue exportée : " + d.FileName;
        }

        async void ExporterJeu()
        {
            if (!_projet.Items.Any(i => i.Genre == "planche")) { _etat.Text = "Aucune planche à exporter."; return; }
            Item jeu = null;
            var jeux = _projet.Items.Where(i => i.Genre == GenreJeu).OrderBy(i => i.Nom, new Naturel()).ToList();
            if (jeux.Count > 0)
            {
                const string tout = "(toutes les planches)";
                string choix = Choisir("Jeu de planches à exporter", new[] { tout }.Concat(jeux.Select(j => j.Nom)).ToArray()); if (string.IsNullOrEmpty(choix)) return;
                jeu = jeux.FirstOrDefault(j => j.Nom == choix);
            }
            if (JeuEnFichiersSepares(jeu))
            {
                var df = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier d'export du jeu de planches (un PDF par planche)" }; if (TestBoites.Dlg(df) != true) return;
                _etat.Text = "Export du jeu de planches en cours…";
                int nf = await ExporterToutesPlanches(df.FolderName, jeu);
                _etat.Text = nf + " planche(s) exportée(s), un fichier chacune, dans " + df.FolderName;
                return;
            }
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "PDF|*.pdf", FileName = _projet.Nom.Replace(':', '-').Replace('/', '-') + " - planches.pdf" }; if (TestBoites.Dlg(d) != true) return;
            _etat.Text = "Export du jeu de planches en cours…";
            int n = await ExporterJeuPdf(d.FileName, jeu);
            _etat.Text = n + " planche(s) dans un seul PDF : " + d.FileName;
        }

        async void ExporterPlanches()
        {
            if (!_projet.Items.Any(i => i.Genre == "planche")) { _etat.Text = "Aucune planche à exporter."; return; }
            var d = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier d'export des planches (PDF)" }; if (TestBoites.Dlg(d) != true) return;
            _etat.Text = "Export des planches en cours…";
            int n = await ExporterToutesPlanches(d.FolderName);
            _etat.Text = n + " planche(s) exportée(s) dans " + d.FolderName;
        }

        // Section et altitude des prochains chemins de câbles (équivalent de la barre d'options de Revit : largeur, hauteur, altitude).
        double _cdcL = 0.3, _cdcH = 0.06, _cdcAlt = 2.5;

        void SectionCdc()
        {
            string[] tailles = { "100 x 50", "200 x 60", "300 x 60", "400 x 60", "500 x 100", "600 x 100", "Autre…" };
            string c = Choisir("Section du chemin de câbles (largeur x hauteur, mm)", tailles); if (string.IsNullOrEmpty(c)) return;
            if (c == "Autre…") c = Demander("Section en mm (largeur x hauteur), ex. 300 x 80"); if (string.IsNullOrWhiteSpace(c)) return;
            var m = System.Text.RegularExpressions.Regex.Match(c, @"(\d+(?:[.,]\d+)?)\s*[x×]\s*(\d+(?:[.,]\d+)?)");
            if (!m.Success) { _etat.Text = "Section non reconnue : écris par exemple 300 x 60."; return; }
            double l = double.Parse(m.Groups[1].Value.Replace(',', '.'), Inv) / 1000, h = double.Parse(m.Groups[2].Value.Replace(',', '.'), Inv) / 1000;
            string a = Demander("Altitude du centre au-dessus du niveau (m), actuellement " + _cdcAlt.ToString("0.##", Inv)); double alt;
            if (!string.IsNullOrWhiteSpace(a) && double.TryParse(a.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out alt)) _cdcAlt = alt;
            _cdcL = l; _cdcH = h;
            _etat.Text = "Prochains chemins de câbles : " + (l * 1000).ToString("0") + " x " + (h * 1000).ToString("0") + " mm à " + _cdcAlt.ToString("0.##", Inv) + " m.";
        }

        /// <summary>Filtrer la sélection (comme le bouton « Filtre » de Revit) : ne garde dans la sélection que les objets d'une catégorie, choisie parmi celles présentes.</summary>
        void FiltrerSelection()
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (objs.Count == 0) { _etat.Text = "Sélectionne d'abord des objets."; return; }
            Func<Objet, string> cat = o => o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"].Length > 0 ? o.Params["Catégorie"] : (o.EstCdc ? "CDC" : "Équipement");
            var groupes = objs.GroupBy(cat).OrderByDescending(g => g.Count()).ToList();
            string choix = Choisir("Garder la catégorie", groupes.Select(g => g.Key + " (" + g.Count() + ")").ToArray()); if (string.IsNullOrEmpty(choix)) return;
            var gar = groupes.First(g => choix.StartsWith(g.Key + " (")).Select(o => o.Id).ToList();
            _selIds.Clear(); _selIds.AddRange(gar);
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "sel", ids = gar }));
            _etat.Text = gar.Count + " objet(s) gardé(s).";
        }

        /// <summary>Sélectionner similaires : tous les objets de même catégorie et même famille que la sélection.</summary>
        void SelectionnerSimilaires()
        {
            var base_ = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (base_.Count == 0) { _etat.Text = "Sélectionne d'abord un objet."; return; }
            var cles = new HashSet<string>(base_.Select(o => (o.Params.ContainsKey("Catégorie") ? o.Params["Catégorie"] : "") + "|" + (o.Params.ContainsKey("Famille") ? o.Params["Famille"] : o.Nom)));
            var ids = _projet.Objets.Where(o => cles.Contains((o.Params.ContainsKey("Catégorie") ? o.Params["Catégorie"] : "") + "|" + (o.Params.ContainsKey("Famille") ? o.Params["Famille"] : o.Nom))).Select(o => o.Id).ToList();
            _selIds.Clear(); _selIds.AddRange(ids);
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "sel", ids }));
            _etat.Text = ids.Count + " objet(s) similaire(s) sélectionné(s).";
        }

        void Tracer(string k, double ax, double ay, double bx, double by, double z, string texte = null, int rot = 0)
        {
            if (k.StartsWith("fam:")) { PlacerFamille(k.Substring(4), ax, ay, z, rot); return; }
            if (k == "nuage") { CreerNuage(_ongletActif, ax, ay, bx, by); return; }
            if (k == "cote" || k == "texte")
            {
                if (_ongletActif == null || _ongletActif.Valeur("Type de vue") == "3D") { _etat.Text = "Les annotations se posent dans un plan : ouvre un plan d'abord."; return; }
                if (k == "texte") { if (texte == null) texte = Demander("Texte"); if (string.IsNullOrWhiteSpace(texte)) return; }
                var an = new Item { Genre = "annotation", Nom = k == "cote" ? "Cote" : "Texte" };
                an.Params["Type"] = k == "cote" ? "Cote" : "Texte"; an.Params["Vue"] = _ongletActif.Id;
                an.Params["X1"] = ax.ToString("0.###", Inv); an.Params["Y1"] = ay.ToString("0.###", Inv); an.Params["X2"] = bx.ToString("0.###", Inv); an.Params["Y2"] = by.ToString("0.###", Inv);
                an.Params["Texte"] = k == "texte" ? texte : ""; an.Params["Modifié par"] = _moi.Pseudo;
                _projet.Items.Add(an); _sale = true; DiffuserItem(an); RemplirArbre(); _sceneSale = true;
                return;
            }
            var o = new Objet { Dossier = _dossierSel };
            string niveau = _ongletActif != null ? _ongletActif.Valeur("Niveau") : (_selItem != null && _selItem.Genre == "niveau" ? _selItem.Nom : "");
            if (k == "dalle" || k == "plafond" || k == "toit")
            {
                // dalle : sous le niveau ; plafond : à 2,70 m au-dessus du niveau (valeur de départ, mon choix) ; toit plat : au-dessus des murs (2,80 m)
                double x0 = Math.Min(ax, bx), x1 = Math.Max(ax, bx), y0 = Math.Min(ay, by), y1 = Math.Max(ay, by), ep = k == "plafond" ? 0.02 : 0.2, zb = k == "dalle" ? z - ep : k == "plafond" ? z + 2.7 - ep : z + 2.8;
                string cat = k == "dalle" ? "Sols" : k == "plafond" ? "Plafonds" : "Toits", nom = k == "dalle" ? "Dalle" : k == "plafond" ? "Plafond" : "Toit";
                o.Type = "equipement"; o.Nom = nom; o.X = (x0 + x1) / 2; o.Y = (y0 + y1) / 2; o.Z = zb; o.LX = x1 - x0; o.LY = y1 - y0; o.LZ = ep; o.Couleur = k == "dalle" ? "#9AA3AD" : k == "plafond" ? "#E9ECF0" : "#B07B6B";
                o.Params["Catégorie"] = cat; o.Params["Famille"] = nom; o.Params["Épaisseur (m)"] = ep.ToString("0.##", Inv);
            }
            else if (k == "ligne" || k == "separateur" || k == "rect" || k == "cercle")
            {
                var traits = k == "ligne" || k == "separateur" ? new[] { new[] { ax, ay, bx, by } } : k == "cercle" ? Cercle(ax, ay, Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)))
                    : new[] { new[] { ax, ay, bx, ay }, new[] { bx, ay, bx, by }, new[] { bx, by, ax, by }, new[] { ax, by, ax, ay } };
                var pas = new List<Pas>();
                foreach (var t in traits)
                {
                    if (Math.Abs(t[0] - t[2]) + Math.Abs(t[1] - t[3]) < 1e-4) continue;
                    var l = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = k == "separateur" ? "Séparateur de pièces" : "Ligne", X = t[0], Y = t[1], Z = z, X2 = t[2], Y2 = t[3], Z2 = z, Largeur = 0.03, Hauteur = 0.03, Couleur = k == "separateur" ? "#F00020" : "#0B0B0D" };
                    l.Params["Catégorie"] = k == "separateur" ? "Séparateurs de pièces" : "Lignes"; l.Params["Famille"] = k == "separateur" ? "Séparateur de pièces" : "Ligne de détail";
                    if (k != "separateur") l.Params["Style de ligne"] = _styleLigne;
                    if (niveau.Length > 0) l.Params["Niveau"] = niveau;
                    AssurerAncre(l);
                    _projet.Objets.Add(l); Diffuser(l);
                    pas.Add(new Pas { Id = l.Id, Avant = null, Apres = Cloner(l) });
                }
                if (pas.Count == 0) return;
                _selIds.Clear(); _selIds.AddRange(pas.Select(p => p.Id));
                Historiser(k == "separateur" ? "Séparateur de pièces" : k == "ligne" ? "Ligne" : k == "cercle" ? "Cercle" : "Rectangle", pas);
                FinModification(true, true);
                return;
            }
            else if (k == "grille")
            {
                if (Math.Abs(ax - bx) + Math.Abs(ay - by) < 1e-3) return;
                var g = new Objet { Dossier = _dossierSel, Type = "cdc", Nom = ProchainQuadrillage(), X = ax, Y = ay, Z = z, X2 = bx, Y2 = by, Z2 = z, Largeur = 0.02, Hauteur = 0.02, Couleur = "#85858D" };
                g.Params["Catégorie"] = "Quadrillages"; g.Params["Famille"] = "Quadrillage";
                AssurerAncre(g); _projet.Objets.Add(g); Diffuser(g);
                _selIds.Clear(); _selIds.Add(g.Id);
                Historiser("Quadrillage", new List<Pas> { new Pas { Id = g.Id, Avant = null, Apres = Cloner(g) } });
                FinModification(true, true);
                _etat.Text = "Quadrillage " + g.Nom + " créé : renomme-le dans ses propriétés si besoin.";
                return;
            }
            else if (k == "mur") { TracerMur(ax, ay, bx, by, z, niveau); return; }
            else if (k == "conduit") { TracerConduit(ax, ay, bx, by, z, niveau); return; }
            else if (k == "poutre") { TracerPoutre(ax, ay, bx, by, z, niveau); return; }
            else if (k == "garde") { TracerGardeCorps(ax, ay, bx, by, z, niveau); return; }
            else if (k == "escalier") { TracerEscalier(ax, ay, bx, by, z, niveau); return; }
            else if (k == "fil") { TracerFil(ax, ay, bx, by, z, niveau); return; }
            else { TracerCdc(ax, ay, bx, by, z, niveau); return; }
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            AjouterObjet(o);
        }

        void OuvrirPlanche(Item p) { new FenetrePlanche(this, p) { Owner = this }.Show(); }

        /// <summary>Ouvre une vue dans le moteur, attend son rendu, et en rapporte l'image (sans interface).</summary>
        internal string VecteurCapture;
        internal async Task<byte[]> CapturerVue(Item vue, int attenteMs, double format)
        {
            if (_web.CoreWebView2 == null) return null;
            double ww = Math.Max(200, _web.ActualWidth), wh = Math.Max(200, _web.ActualHeight - 30);
            double w = ww, h = w / format;
            if (h > wh) { h = wh; w = h * format; }
            w = Math.Floor(w); h = Math.Floor(h);
            VecteurCapture = null;
            await _web.CoreWebView2.ExecuteScriptAsync("document.body.classList.add('cap'); window.__capSize(" + w.ToString("0", Inv) + "," + h.ToString("0", Inv) + ")");
            await Task.Delay(500);
            OuvrirVue(vue);
            await Task.Delay(attenteMs);
            try
            {
                string vj = await _web.CoreWebView2.ExecuteScriptAsync("window.__vecteur()");
                string txt = System.Text.Json.JsonSerializer.Deserialize<string>(vj);
                if (!string.IsNullOrEmpty(txt)) VecteurCapture = txt;
                await _web.CoreWebView2.ExecuteScriptAsync("window.__vecHide(true)");
                await Task.Delay(400);
            }
            catch { }
            byte[] brut;
            using (var ms = new MemoryStream())
            {
                await _web.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, ms);
                brut = ms.ToArray();
            }
            await _web.CoreWebView2.ExecuteScriptAsync("window.__vecHide(false); window.__capReset(); document.body.classList.remove('cap')");
            // on ne garde que la zone de dessin
            var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(brut); b.EndInit();
            double k = b.PixelWidth / ww;
            int cw = (int)Math.Min(b.PixelWidth, Math.Round(w * k)), ch = (int)Math.Min(b.PixelHeight, Math.Round(h * k));
            var rogne = new System.Windows.Media.Imaging.CroppedBitmap(b, new Int32Rect(0, 0, Math.Max(1, cw), Math.Max(1, ch)));
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rogne));
            using (var o = new MemoryStream()) { enc.Save(o); return o.ToArray(); }
        }

        internal void RevenirVue(Item avant) { ActiverOnglet(avant); }
        internal Item VueActive() { return _ongletActif; }
        internal int[] AlignementsListe(Item l, string[] entetes) { return FenetreListe.Alignements(l, entetes); }
        internal List<string[]> TableauListe(Item l) { var w = new FenetreListe(_projet, l); return w.Tableau(); }

        /// <summary>Largeurs relatives des colonnes d'un tableau (selon la longueur du texte), pour la feuille et le PDF.</summary>
        internal static double[] LargeursColonnes(List<string[]> t)
        {
            int n = t[0].Length; var w = new double[n];
            for (int c = 0; c < n; c++) w[c] = Math.Max(4, t.Max(r => c < r.Length ? (r[c] ?? "").Length : 0)) + 2;
            double s = w.Sum(); for (int c = 0; c < n; c++) w[c] /= s; return w;
        }

        /// <summary>Placer sur une planche (nomenclature) : ajoute la liste aux vues de la planche choisie.</summary>
        internal void PlacerListeSurPlanche(Item liste)
        {
            var planches = _projet.Items.Where(i => i.Genre == "planche").Select(i => i.Nom).ToArray();
            if (planches.Length == 0) { _etat.Text = "Aucune planche : crée d'abord une planche."; return; }
            string nom = planches.Length == 1 ? planches[0] : Choisir("Planche", planches); if (string.IsNullOrEmpty(nom)) return;
            Item p = _projet.Items.First(i => i.Genre == "planche" && i.Nom == nom);
            var noms = p.Valeur("Vues placées").Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
            if (!noms.Contains(liste.Nom)) noms.Add(liste.Nom);
            p.Params["Vues placées"] = string.Join(", ", noms);
            DiffuserItem(p); _etat.Text = liste.Nom + " placée sur " + nom + ".";
        }

        /// <summary>
        /// Dupliquer la planche. Source Autodesk « Duplicate a Sheet » : « Duplicate Empty Sheet » (cartouche et ses paramètres seulement), « Duplicate with Sheet Detailing » (en plus nomenclatures, légendes, annotations),
        /// « Duplicate with Views » (en plus les vues, copiées par « Duplicate » = éléments du modèle, ou « Duplicate with detailing » = avec annotations). Modes de DirectBIM : « Planche vide », « Avec détails »,
        /// « Avec vues », « Avec vues et détails ». SUPPOSITIONS : la page ne dit rien du nom ni du numéro de la copie (nom = « nom - Copie n », numéro = premier numéro libre) ; « dupliquer en dépendante » n'existe pas
        /// encore (pas de vues dépendantes) ; les nomenclatures et légendes sont placées telles quelles (mêmes éléments), non copiées.
        /// </summary>
        internal Item DupliquerPlancheItem(Item p, string mode)
        {
            bool vues = mode == "Avec vues" || mode == "Avec vues et détails", details = mode == "Avec détails" || mode == "Avec vues et détails";
            int n = 1; while (_projet.Items.Any(x => x.Genre == "planche" && x.Nom == p.Nom + " - Copie " + n)) n++;
            var c = new Item { Genre = "planche", Nom = p.Nom + " - Copie " + n };
            foreach (var kv in p.Params) if (kv.Key != "Numéro" && kv.Key != "Modifié par" && kv.Key != ClePlacements && kv.Key != "Vues placées") c.Params[kv.Key] = kv.Value;
            c.Params["Numéro"] = Schemas.NumeroPlancheLibre(_projet.Items);
            c.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(c); DiffuserItem(c);
            if (vues || details)
            {
                var res = new List<Placement>();
                foreach (Placement r in Placements(p))
                {
                    Item src = _projet.Items.FirstOrDefault(x => x.Id == r.Id); if (src == null) continue;
                    if (src.Genre == "vue") { if (!vues) continue; src = CopierVue(src, mode == "Avec vues et détails", false); }
                    else if (!details) continue;
                    res.Add(new Placement { Id = src.Id, X = r.X, Y = r.Y, L = r.L, H = r.H });
                }
                if (res.Count > 0) SauverPlacements(c, res);
            }
            RemplirArbre();
            return c;
        }

        void DupliquerPlanche()
        {
            Item p = _selItem != null && _selItem.Genre == "planche" ? _selItem : null;
            if (p == null) { _etat.Text = "Sélectionne une planche à dupliquer."; return; }
            string mode = Choisir("Dupliquer la planche", new[] { "Planche vide", "Avec détails", "Avec vues", "Avec vues et détails" }); if (string.IsNullOrEmpty(mode)) return;
            Item c = DupliquerPlancheItem(p, mode);
            Selectionner(null); _selItem = c; _genreSel = "planche"; RemplirArbre(); MajChamps();
            _etat.Text = "Planche « " + c.Nom + " » (numéro " + c.Valeur("Numéro") + ") créée : " + mode.ToLowerInvariant() + ".";
        }

        internal Projet ProjetCourant { get { return _projet; } }
        internal Item ItemParId(string id) { return _projet.Items.FirstOrDefault(x => x.Id == id); }
        internal List<Placement> PlacementsDe(Item p) { return Placements(p); }
        internal void EnregistrerPlacements(Item p, List<Placement> l) { SauverPlacements(p, l); }
        internal double[] FormatDe(Item p) { return FormatPlanche(p); }
    }

    /// <summary>La feuille : format, cartouche, vues placées que l'on déplace à la souris ; export PDF.</summary>
    public class FenetrePlanche : Window
    {
        readonly Fenetre _f; readonly Item _p;
        readonly Canvas _feuille = new Canvas();
        readonly TextBlock _etat = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x85, 0x85, 0x8D)), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        List<Placement> _pl; double[] _fmt;
        readonly Dictionary<string, byte[]> _images = new Dictionary<string, byte[]>();
        public static string BilanVecteurs = "";
        readonly Dictionary<string, string> _vecteurs = new Dictionary<string, string>();
        static readonly Brush Rec = new SolidColorBrush(Color.FromRgb(0xF0, 0x00, 0x20));
        public static string DossierTest;
        /// <summary>Export d'une vue seule : ni cadre de planche, ni cartouche, ni tableau de révisions, ni titre.</summary>
        public bool SansCartouche;

        public FenetrePlanche(Fenetre f, Item p)
        {
            _f = f; _p = p;
            Title = "Planche : " + p.Nom; Width = 1100; Height = 760; Background = new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6));
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8) };
            var bAct = new Button { Content = "Actualiser les images", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bPdf = new Button { Content = "Exporter en PDF", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bDxf = new Button { Content = "Exporter en DXF", Padding = new Thickness(10, 3, 10, 3) };
            bDxf.Click += (s, e) =>
            {
                var d = new Microsoft.Win32.SaveFileDialog { Filter = "DXF|*.dxf", FileName = _p.Nom.Replace(':', '-').Replace('/', '-') + ".dxf" };
                if (TestBoites.Dlg(d) != true) return;
                try { int n = EcrireDxf(d.FileName); _etat.Text = "DXF écrit (" + n + " vue(s) vectorielle(s)) : " + d.FileName; }
                catch (Exception ex) { _etat.Text = "Export DXF impossible : " + ex.Message; }
            };
            bAct.Click += async (s, e) => await Actualiser();
            bPdf.Click += (s, e) => ExporterPdf(null);
            bar.Children.Add(bAct); bar.Children.Add(bPdf); bar.Children.Add(bDxf); bar.Children.Add(_etat);
            var vb = new Viewbox { Stretch = Stretch.Uniform, Margin = new Thickness(12), Child = _feuille };
            var dock = new DockPanel();
            DockPanel.SetDock(bar, Dock.Top); dock.Children.Add(bar); dock.Children.Add(vb);
            Content = dock;
            Dessiner();
            Loaded += async (s, e) => await Actualiser();
        }

        void Dessiner()
        {
            _fmt = _f.FormatDe(_p); _pl = _f.PlacementsDe(_p);
            _feuille.Children.Clear();
            _feuille.Width = _fmt[0]; _feuille.Height = _fmt[1];
            _feuille.Background = Brushes.White;
            var cadre = new Rectangle { Width = _fmt[0] - 10, Height = _fmt[1] - 10, Stroke = Brushes.Black, StrokeThickness = 0.5 };
            Canvas.SetLeft(cadre, 5); Canvas.SetTop(cadre, 5); _feuille.Children.Add(cadre);
            TracerQuadrillage();
            foreach (Placement r in _pl)
            {
                Item v = _f.ItemParId(r.Id);
                if (v != null && v.Genre == "liste")
                {
                    var tb = _f.TableauListe(v); var lg = Fenetre.LargeursColonnes(tb); var al = _f.AlignementsListe(v, tb[0]); bool aTitre, aEnt; var gr = FenetreListe.GroupesEntetes(v, tb[0]); var tbBrut = tb; tb = FenetreListe.PourPlanche(v, tb, out aTitre, out aEnt); int dt = aTitre ? 1 : 0; int ne = !aEnt ? 0 : gr != null ? 2 : 1; var fonds = FenetreListe.FondsPlanche(v, tbBrut, ne, tb.Count);
                    var g = new Grid { Width = r.L, Height = r.H, Background = Brushes.White, Tag = r, Cursor = Cursors.SizeAll };
                    foreach (double w in lg) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
                    for (int i = 0; i < tb.Count + dt; i++) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    g.Children.Add(new Rectangle { Stroke = Brushes.Black, StrokeThickness = 0.35 }); Grid.SetColumnSpan(g.Children[0], lg.Length); Grid.SetRowSpan(g.Children[0], Math.Max(1, tb.Count + dt));
                    var ti = new TextBlock { Text = v.Nom, FontSize = 3.2, FontWeight = FontWeights.Bold, Margin = new Thickness(1, 0, 0, 0) }; Grid.SetColumnSpan(ti, lg.Length); if (aTitre) g.Children.Add(ti);
                    for (int i = 0; i < tb.Count; i++) for (int c = 0; c < lg.Length; c++)
                    {
                        bool lgG = gr != null && i == 0 && ne == 2; if (lgG && gr.Item1[c] == 0) continue;
                        var t = new TextBlock { Text = c < tb[i].Length ? tb[i][c] : "", FontSize = Math.Min(3, Math.Max(1.2, r.H / (tb.Count + dt) * 0.7)), FontWeight = i < ne ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(1, 0, 0, 0), TextAlignment = lgG ? TextAlignment.Center : i >= ne && c < al.Length && al[c] > 0 ? (al[c] == 2 ? TextAlignment.Right : TextAlignment.Center) : TextAlignment.Left, TextTrimming = TextTrimming.CharacterEllipsis, Background = i < ne ? new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6)) : fonds != null && fonds[i] != null && fonds[i][c] != null ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(fonds[i][c])) : Brushes.Transparent };
                        if (lgG && gr.Item1[c] > 1) Grid.SetColumnSpan(t, gr.Item1[c]);
                         Grid.SetRow(t, i + dt); Grid.SetColumn(t, c); g.Children.Add(t);
                    }
                    Canvas.SetLeft(g, r.X - r.L / 2); Canvas.SetTop(g, _fmt[1] - r.Y - r.H / 2);
                    Deplacable(g, r); _feuille.Children.Add(g); continue;
                }
                var cadreV = new Grid { Width = r.L, Height = r.H, Background = Brushes.White, Cursor = Cursors.SizeAll, Tag = r };
                cadreV.Children.Add(new Rectangle { Stroke = Brushes.Black, StrokeThickness = 0.35 });
                byte[] png;
                if (_images.TryGetValue(r.Id, out png)) { int rv = RotationVue(v); var im = new Image { Source = Charger(png), Stretch = Stretch.Uniform, Margin = new Thickness(0.5) }; if (rv != 0) im.LayoutTransform = new RotateTransform(rv == 1 ? 90 : -90); cadreV.Children.Add(im); }
                else cadreV.Children.Add(new TextBlock { Text = v == null ? r.Id : v.Nom, FontSize = 5, Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
                bool montrer = TitreVisible(v, _pl.Count);
                var titre = new TextBlock { Text = v == null || !montrer ? "" : TitreVue(v, _f.NumeroDetail(_p, v)), FontSize = 3.6, Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(1.5, 0.5, 1.5, 0.5) };
                cadreV.Children.Add(titre);
                if (montrer && v != null && v.Valeur("Ligne sous le titre") == "Oui") cadreV.Children.Add(new Rectangle { Height = 0.35, Fill = Brushes.Black, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 0) });
                Canvas.SetLeft(cadreV, r.X - r.L / 2); Canvas.SetTop(cadreV, _fmt[1] - r.Y - r.H / 2);
                Deplacable(cadreV, r);
                _feuille.Children.Add(cadreV);
            }
            Cartouche(); TableauRevisions();
            _etat.Text = _fmt[0].ToString("0") + " × " + _fmt[1].ToString("0") + " mm  ·  " + _pl.Count + " vue(s) placée(s)  ·  glisse une vue pour la déplacer, Ctrl + molette pour la redimensionner";
        }

        // Titre de vue : « Afficher le titre » Oui / Non / Si plusieurs vues, « Ligne sous le titre » (aide Autodesk « Viewport Type Properties » : Show Title, trait horizontal sous le titre)
        internal static bool TitreVisible(Item v, int nbVues)
        {
            if (v == null) return false;
            string a = v.Valeur("Afficher le titre");
            return a != "Non" && (a != "Si plusieurs vues" || nbVues > 1);
        }

        static string TitreVue(Item v, string detail = "")
        {
            string t = v.Valeur("Titre sur la planche").Length > 0 ? v.Valeur("Titre sur la planche") : v.Nom;
            string e = Schemas.TexteEchelle(v);
            t = e.Length > 0 && v.Valeur("Type de vue") != "3D" ? t + "   (" + e + ")" : t;
            return detail.Length > 0 ? detail + "   " + t : t;
        }

        static BitmapSource Charger(byte[] png)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(png); b.EndInit(); b.Freeze(); return b;
        }

        List<string[]> LignesCartouche()
        {
            Func<string, string> v = k => _p.Valeur(k, "");
            var l = new List<string[]>
            {
                new[] { "Planche", _p.Nom }, new[] { "Numéro", v("Numéro") + (v("Indice").Length > 0 ? "  ·  indice " + v("Indice") : "") },
                new[] { "Statut", v("Statut") }, new[] { "Émetteur", v("Émetteur") }, new[] { "Date", v("Date").Length > 0 ? v("Date") : DateTime.Now.ToString("dd/MM/yyyy") }
            };
            foreach (string k in new[] { "Dessiné par", "Vérifié par", "Conçu par", "Approuvé par" })
                if (v(k).Length > 0) l.Add(new[] { k, v(k) });
            l.AddRange(InfosProjet.Lignes(_f.ProjetCourant));   // informations du projet (Revit : Project Information)
            return l;
        }

        /// <summary>Hauteur du cartouche en mm : 30 pour les cinq lignes de base, 5,2 de plus par ligne de signature renseignée.</summary>
        public double HauteurCartouche() { return Math.Max(30, LignesCartouche().Count * 5.2 + 4); }

        void Cartouche()
        {
            double l = 120, h = HauteurCartouche(), x = _fmt[0] - 5 - l, y = _fmt[1] - 5 - h;
            var r = new Rectangle { Width = l, Height = h, Stroke = Brushes.Black, StrokeThickness = 0.5, Fill = Brushes.White };
            Canvas.SetLeft(r, x); Canvas.SetTop(r, y); _feuille.Children.Add(r);
            var trait = new Rectangle { Width = l, Height = 1.2, Fill = Rec };
            Canvas.SetLeft(trait, x); Canvas.SetTop(trait, y); _feuille.Children.Add(trait);
            double yy = y + 3;
            foreach (string[] c in LignesCartouche())
            {
                var t = new TextBlock { Text = c[0] + " : " + c[1], FontSize = 3.6, Foreground = Brushes.Black };
                Canvas.SetLeft(t, x + 3); Canvas.SetTop(t, yy); _feuille.Children.Add(t); yy += 5.2;
            }
        }

        /// <summary>Tableau de révisions, au-dessus du cartouche : la première révision en bas, comme dans Revit.</summary>
        void TableauRevisions()
        {
            var rv = _f.LignesRevisions(_p); if (rv.Count == 0) return;
            if (rv.Count > 12) rv = rv.Skip(rv.Count - 12).ToList();
            double l = 120, rh = 5.2, h = (rv.Count + 1) * rh, x = _fmt[0] - 5 - l, y = _fmt[1] - 5 - HauteurCartouche() - h;
            var r = new Rectangle { Width = l, Height = h, Stroke = Brushes.Black, StrokeThickness = 0.5, Fill = Brushes.White };
            Canvas.SetLeft(r, x); Canvas.SetTop(r, y); _feuille.Children.Add(r);
            var t0 = new TextBlock { Text = "Révisions", FontSize = 3.4, FontWeight = FontWeights.Bold }; Canvas.SetLeft(t0, x + 3); Canvas.SetTop(t0, y + 1); _feuille.Children.Add(t0);
            for (int i = 0; i < rv.Count; i++)
            {
                string d = rv[i][2]; if (d.Length > 48) d = d.Substring(0, 48) + "…";
                var t = new TextBlock { Text = rv[i][0] + "    " + rv[i][1] + "    " + d, FontSize = 3.2 };
                Canvas.SetLeft(t, x + 3); Canvas.SetTop(t, y + h - (i + 1) * rh + 1); _feuille.Children.Add(t);
            }
        }

        /// <summary>Centre d'une vue (sur un axe) après aimantation : le bord de son cadre le plus proche d'une ligne du quadrillage s'y pose (aide Autodesk : « snap the viewport's crop regions … to the grid lines »). Sans quadrillage, le centre ne bouge pas.</summary>
        internal static double AimanterBords(double centre, double taille, double pas)
        {
            if (pas <= 0) return centre;
            double g = centre - taille / 2, d = centre + taille / 2;
            double sg = Math.Round(g / pas) * pas, sd = Math.Round(d / pas) * pas;
            return Math.Abs(sg - g) <= Math.Abs(sd - d) ? sg + taille / 2 : sd - taille / 2;
        }

        void TracerQuadrillage()
        {
            double pas = Fenetre.PasGuidage(_p); if (pas <= 0) return;
            var gg = new GeometryGroup();
            for (double x = pas; x < _fmt[0]; x += pas) gg.Children.Add(new LineGeometry(new Point(x, 0), new Point(x, _fmt[1])));
            for (double y = pas; y < _fmt[1]; y += pas) gg.Children.Add(new LineGeometry(new Point(0, _fmt[1] - y), new Point(_fmt[0], _fmt[1] - y)));
            _feuille.Children.Add(new System.Windows.Shapes.Path { Data = gg, Stroke = new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6)), StrokeThickness = 0.15, IsHitTestVisible = false });
        }

        void Deplacable(Grid g, Placement r)
        {
            Point? depart = null; double l0 = 0, t0 = 0;
            g.MouseLeftButtonDown += (s, e) => { depart = e.GetPosition(_feuille); l0 = Canvas.GetLeft(g); t0 = Canvas.GetTop(g); g.CaptureMouse(); e.Handled = true; };
            g.MouseMove += (s, e) =>
            {
                if (depart == null) return;
                Point p = e.GetPosition(_feuille);
                Canvas.SetLeft(g, Math.Max(0, Math.Min(_fmt[0] - r.L, l0 + p.X - depart.Value.X)));
                Canvas.SetTop(g, Math.Max(0, Math.Min(_fmt[1] - r.H, t0 + p.Y - depart.Value.Y)));
            };
            g.MouseLeftButtonUp += (s, e) =>
            {
                if (depart == null) return;
                depart = null; g.ReleaseMouseCapture();
                r.X = Canvas.GetLeft(g) + r.L / 2; r.Y = _fmt[1] - Canvas.GetTop(g) - r.H / 2;
                double pas = Fenetre.PasGuidage(_p);
                if (pas > 0) { r.X = AimanterBords(r.X, r.L, pas); r.Y = AimanterBords(r.Y, r.H, pas); Canvas.SetLeft(g, r.X - r.L / 2); Canvas.SetTop(g, _fmt[1] - r.Y - r.H / 2); }
                _f.EnregistrerPlacements(_p, _pl);
            };
            g.MouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                double k = e.Delta > 0 ? 1.06 : 1 / 1.06;
                r.L = Math.Max(30, Math.Min(_fmt[0] - 10, r.L * k)); r.H = Math.Max(20, Math.Min(_fmt[1] - 10, r.H * k));
                _f.EnregistrerPlacements(_p, _pl); Dessiner(); e.Handled = true;
            };
        }

        public int BilanDxf;
        public async Task Actualiser()
        {
            Item avant = _f.VueActive();
            int attente = DossierTest != null ? 4500 : 1600;
            foreach (Placement r in _pl.ToList())
            {
                Item v = _f.ItemParId(r.Id); if (v == null || v.Genre == "liste") continue;
                _etat.Text = "Image de « " + v.Nom + " »…";
                try { byte[] png = await _f.CapturerVue(v, attente, r.L / Math.Max(1, r.H)); if (png != null && png.Length > 0) { _images[r.Id] = png; if (_f.VecteurCapture != null) _vecteurs[r.Id] = _f.VecteurCapture; else _vecteurs.Remove(r.Id); } } catch { }
                Dessiner();
            }
            _f.RevenirVue(avant);
            BilanVecteurs = _vecteurs.Count + " vue(s) vectorielle(s) sur " + _pl.Count;
            _etat.Text = _pl.Count + " vue(s) à jour";
            if (DossierTest != null) { try { BilanDxf = EcrireDxf(System.IO.Path.Combine(DossierTest, "planche-test.dxf")); } catch (Exception ex) { BilanDxf = -1; File.WriteAllText(System.IO.Path.Combine(DossierTest, "dxf-erreur.txt"), ex.ToString()); } ExporterPdf(System.IO.Path.Combine(DossierTest, "planche-test.pdf")); }
        }

        /// <summary>Rotation sur la planche : 0 aucune, 1 = 90° horaire, 2 = 90° antihoraire (aide Autodesk « Rotate a View on a Sheet » : 90° dans un sens ou dans l'autre).</summary>
        public static int RotationVue(Item v)
        {
            string r = (v == null ? "" : v.Valeur("Rotation sur la planche", "Aucune") ?? "").Trim();
            return r == "90° horaire" ? 1 : r == "90° antihoraire" ? 2 : 0;
        }

        /// <summary>Point (u, v) de 0 à 1 (v vers le haut) de la vue à plat, ramené dans la vue tournée.</summary>
        internal static double[] PointTourne(double u, double v, int rot)
        {
            return rot == 1 ? new[] { v, 1 - u } : rot == 2 ? new[] { 1 - v, u } : new[] { u, v };
        }

        /// <summary>Couche vectorielle du plan (poché, hachures, traits à plume, cotes, textes) posée sur l'image.</summary>
        static void DessinerVecteur(PdfMini pdf, string json, double x, double y, double w, double h, int rot = 0)
        {
            using (var d = System.Text.Json.JsonDocument.Parse(json))
            {
                var R = d.RootElement; var rc = R.GetProperty("rect");
                double x0 = rc[0].GetDouble(), x1 = rc[1].GetDouble(), y0 = rc[2].GetDouble(), y1 = rc[3].GetDouble();
                double sx = w / (x1 - x0), sy = h / (y1 - y0);
                Func<double, double, double[]> pxy = (ex, ey) => new[] { x + (ex - x0) * sx, y + (ey - y0) * sy };
                double ks = sx, angle = 0;   // ks : échelle plan -> mm de planche ; angle : rotation ajoutée aux textes
                if (rot != 0)
                {
                    ks = w / (y1 - y0);
                    angle = rot == 1 ? -90 : 90;
                    pxy = (ex, ey) => { double[] q = PointTourne((ex - x0) / (x1 - x0), (ey - y0) / (y1 - y0), rot); return new[] { x + q[0] * w, y + q[1] * h }; };
                }
                Func<System.Text.Json.JsonElement, double[]> pt = e => pxy(e[0].GetDouble(), e[1].GetDouble());
                pdf.ClipDebut(x, y, w, h);
                foreach (var q in R.GetProperty("polys").EnumerateArray())
                {
                    if (q.GetProperty("k").GetString() != "coul") continue;
                    string hx = q.GetProperty("col").GetString().TrimStart('#'); if (hx.Length != 6) continue;
                    pdf.PolygoneCouleur(q.GetProperty("pts").EnumerateArray().Select(pt).ToList(), Convert.ToInt32(hx.Substring(0, 2), 16) / 255.0, Convert.ToInt32(hx.Substring(2, 2), 16) / 255.0, Convert.ToInt32(hx.Substring(4, 2), 16) / 255.0);
                }
                foreach (var order in new[] { "sous", "bas", "fam", "sol", "mur" })
                    foreach (var q in R.GetProperty("polys").EnumerateArray())
                    {
                        if (q.GetProperty("k").GetString() != order) continue;
                        var pts = q.GetProperty("pts").EnumerateArray().Select(pt).ToList();
                        pdf.Polygone(pts, order == "mur" ? 0.09 : order == "sol" ? 1 : order == "fam" ? 0.97 : order == "sous" ? 0.95 : 0.91);
                    }
                foreach (var l in R.GetProperty("lines").EnumerateArray())
                {
                    var a = pt(l.GetProperty("a")); var b = pt(l.GetProperty("b"));
                    System.Text.Json.JsonElement dm;
                    bool demi = l.TryGetProperty("demi", out dm) && dm.ValueKind == System.Text.Json.JsonValueKind.True;   // sous-couche : demi-teinte (gris), comme dans la vue
                    var sl = Fenetre.StyleTrait(demi, l.GetProperty("pen").GetDouble());
                    pdf.Ligne(a[0], a[1], b[0], b[1], sl[0], sl[1]);
                }
                foreach (var t in R.GetProperty("texts").EnumerateArray())
                {
                    double[] tp = pxy(t.GetProperty("x").GetDouble(), t.GetProperty("y").GetDouble());
                    pdf.TexteCentre(tp[0], tp[1], t.GetProperty("h").GetDouble() * ks * 0.9, t.GetProperty("rot").GetDouble() + angle, t.GetProperty("txt").GetString());
                }
                pdf.ClipFin();
                System.Text.Json.JsonElement lns;
                if (R.TryGetProperty("liens", out lns))   // têtes de coupe : zone cliquable vers la planche citée (PDF d'un jeu de planches)
                    foreach (var q in lns.EnumerateArray())
                    {
                        double rr = q.GetProperty("r").GetDouble() * ks; double[] cc = pxy(q.GetProperty("x").GetDouble(), q.GetProperty("y").GetDouble());
                        pdf.Lien(cc[0] - rr, cc[1] - rr, 2 * rr, 2 * rr, q.GetProperty("fol").GetString());
                    }
            }
        }

        /// <summary>Même couche vectorielle que le PDF, écrite en DXF (mm de la planche). Les polygones couleur et les hachures ne sont pas repris : contours seulement.</summary>
        static void DessinerVecteurDxf(DxfMini dxf, string json, double x, double y, double w, double h, int rot = 0)
        {
            using (var d = System.Text.Json.JsonDocument.Parse(json))
            {
                var R = d.RootElement; var rc = R.GetProperty("rect");
                double x0 = rc[0].GetDouble(), x1 = rc[1].GetDouble(), y0 = rc[2].GetDouble(), y1 = rc[3].GetDouble();
                double sx = w / (x1 - x0), sy = h / (y1 - y0);
                Func<double, double, double[]> pxy = (ex, ey) => new[] { x + (ex - x0) * sx, y + (ey - y0) * sy };
                double ks = sx, angle = 0;
                if (rot != 0)
                {
                    ks = w / (y1 - y0); angle = rot == 1 ? -90 : 90;
                    pxy = (ex, ey) => { double[] q = PointTourne((ex - x0) / (x1 - x0), (ey - y0) / (y1 - y0), rot); return new[] { x + q[0] * w, y + q[1] * h }; };
                }
                Func<System.Text.Json.JsonElement, double[]> pt = e => pxy(e[0].GetDouble(), e[1].GetDouble());
                foreach (var q in R.GetProperty("polys").EnumerateArray())
                {
                    string k = q.GetProperty("k").GetString();
                    if (k == "coul") continue;
                    dxf.PolyligneFermee(k == "mur" ? "MURS" : k == "sol" ? "SOLS" : k == "fam" ? "FAMILLES" : k == "sous" ? "SOUS-COUCHE" : "ARRIERE-PLAN", k == "mur" ? 7 : 8, q.GetProperty("pts").EnumerateArray().Select(pt).ToList());
                }
                foreach (var l in R.GetProperty("lines").EnumerateArray())
                {
                    var a = pt(l.GetProperty("a")); var b = pt(l.GetProperty("b"));
                    System.Text.Json.JsonElement dm;
                    bool demi = l.TryGetProperty("demi", out dm) && dm.ValueKind == System.Text.Json.JsonValueKind.True;
                    if (demi) dxf.Ligne("SOUS-COUCHE", 8, a[0], a[1], b[0], b[1]); else dxf.Ligne("TRAITS", 7, a[0], a[1], b[0], b[1]);
                }
                foreach (var t in R.GetProperty("texts").EnumerateArray())
                    { double[] tp = pxy(t.GetProperty("x").GetDouble(), t.GetProperty("y").GetDouble()); dxf.TexteCentre("TEXTES", 7, tp[0], tp[1], t.GetProperty("h").GetDouble() * ks * 0.9, t.GetProperty("rot").GetDouble() + angle, t.GetProperty("txt").GetString()); }
            }
        }

        /// <summary>Écrit la planche en DXF : cadre, puis la couche vectorielle de chaque vue placée (vues sans vecteur et nomenclatures ignorées).</summary>
        public int EcrireDxf(string chemin)
        {
            var dxf = new DxfMini();
            double W = _fmt[0], H = _fmt[1];
            dxf.PolyligneFermee("CADRE", 7, new List<double[]> { new[] { 5.0, 5.0 }, new[] { W - 5, 5.0 }, new[] { W - 5, H - 5 }, new[] { 5.0, H - 5 } });
            int vues = 0;
            foreach (Placement r in _pl)
            {
                string vec; if (!_vecteurs.TryGetValue(r.Id, out vec)) continue;
                double x = r.X - r.L / 2, y = r.Y - r.H / 2;
                try { DessinerVecteurDxf(dxf, vec, x, y, r.L, r.H, RotationVue(_f.ItemParId(r.Id))); vues++; } catch { }
            }
            File.WriteAllText(chemin, dxf.Texte(), new System.Text.UTF8Encoding(false));
            return vues;
        }

        /// <summary>Option « Couleur à l'impression » d'une planche : 0 Couleur, 1 Niveaux de gris, 2 Lignes noires (aide Autodesk « Print Setup Dialog », Colors).</summary>
        public static int ModeCouleur(Item planche)
        {
            string v = (planche == null ? "" : planche.Valeur("Couleur à l'impression", "Couleur") ?? "").Trim();
            return v.Equals("Niveaux de gris", StringComparison.OrdinalIgnoreCase) ? 1 : v.Equals("Lignes noires", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
        }

        public void ExporterPour(string chemin, Item jeu = null) { ExporterPdf(chemin, jeu); }

        void ExporterPdf(string chemin, Item jeu = null)
        {
            if (chemin == null)
            {
                var d = new Microsoft.Win32.SaveFileDialog { Filter = "PDF|*.pdf", FileName = _p.Nom.Replace(':', '-').Replace('/', '-') + ".pdf" };
                if (TestBoites.Dlg(d) != true) return;
                chemin = d.FileName;
            }
            try
            {
                var pdf = new PdfMini(_fmt[0], _fmt[1]) { LiensBleus = jeu != null && jeu.Valeur("Liens de vue en bleu", "Non") == "Oui", MasquerCoincidentes = jeu != null && jeu.Valeur("Masquer les lignes coïncidentes", "Non") == "Oui" };
                DessinerPdf(pdf);
                File.WriteAllBytes(chemin, pdf.Octets());
                _etat.Text = "PDF écrit : " + chemin;
            }
            catch (Exception ex) { _etat.Text = "Export PDF impossible : " + ex.Message; }
        }

        /// <summary>Dessine la planche sur la page en cours du PDF donné (cadre, vues, nomenclatures, cartouche, tableau de révisions).</summary>
        public void DessinerPdf(PdfMini pdf)
        {
            {
                pdf.Couleur = ModeCouleur(_p);
                if (!SansCartouche) pdf.Rectangle(5, 5, _fmt[0] - 10, _fmt[1] - 10, 0.5);
                foreach (Placement r in _pl)
                {
                    double x = r.X - r.L / 2, y = r.Y - r.H / 2;
                    Item lv = _f.ItemParId(r.Id);
                    if (lv != null && lv.Genre == "liste")
                    {
                        var tb = _f.TableauListe(lv); var lg = Fenetre.LargeursColonnes(tb); var al = _f.AlignementsListe(lv, tb[0]); bool aTitre, aEnt; var gr = FenetreListe.GroupesEntetes(lv, tb[0]); var tbBrut = tb; tb = FenetreListe.PourPlanche(lv, tb, out aTitre, out aEnt); int ne = !aEnt ? 0 : gr != null ? 2 : 1; double hTitre = aTitre ? 5 : 0; var fonds = FenetreListe.FondsPlanche(lv, tbBrut, ne, tb.Count);
                        double lh = Math.Min(5, (r.H - hTitre) / Math.Max(1, tb.Count)), corps = lh * 0.65, yy = y + r.H - hTitre;   // le PDF compte les y vers le haut
                        if (aTitre) pdf.Texte(x + 1.5, yy + 1, corps * 1.1, lv.Nom);
                        for (int i = 0; i < tb.Count; i++)
                        {
                            double cx0 = x, yb = yy - (i + 1) * lh;
                            for (int c = 0; c < lg.Length; c++)
                            {
                                bool lgG = gr != null && i == 0 && ne == 2; int sp = lgG ? gr.Item1[c] : 1; if (sp == 0) continue;   // cellule couverte par un groupe
                                double cw = 0; for (int k = c; k < c + sp && k < lg.Length; k++) cw += lg[k] * r.L;
                                if (fonds != null && fonds[i] != null && fonds[i][c] != null) { string hx = fonds[i][c]; pdf.RectanglePlein(cx0, yb, cw, lh, Convert.ToInt32(hx.Substring(1, 2), 16) / 255.0, Convert.ToInt32(hx.Substring(3, 2), 16) / 255.0, Convert.ToInt32(hx.Substring(5, 2), 16) / 255.0); }
                                pdf.Rectangle(cx0, yb, cw, lh, 0.2);
                                string tx = c < tb[i].Length ? tb[i][c] : ""; int max = Math.Max(1, (int)(cw / (corps * 0.5)));
                                if (tx.Length > max) tx = tx.Substring(0, max);
                                double lt = tx.Length * corps * 0.5, dx = lgG ? Math.Max(0.8, (cw - lt) / 2) : i >= ne && c < al.Length && al[c] == 2 ? Math.Max(0.8, cw - lt - 0.8) : i >= ne && c < al.Length && al[c] == 1 ? Math.Max(0.8, (cw - lt) / 2) : 0.8;
                                pdf.Texte(cx0 + dx, yb + lh * 0.28, corps, tx); cx0 += cw;
                            }
                        }
                        pdf.Rectangle(x, y, r.L, r.H, 0.35); continue;
                    }
                    byte[] png;
                    if (_images.TryGetValue(r.Id, out png))
                    {
                        BitmapSource bi = Charger(png); bool gris = pdf.Couleur != 0; int rotV = RotationVue(_f.ItemParId(r.Id));
                        if (rotV != 0) { bi = new TransformedBitmap(bi, new RotateTransform(rotV == 1 ? 90 : -90)); bi.Freeze(); }
                        if (gris) { var fg = new FormatConvertedBitmap(bi, PixelFormats.Gray8, null, 0); fg.Freeze(); bi = fg; }
                        var enc = new JpegBitmapEncoder { QualityLevel = 92 }; enc.Frames.Add(BitmapFrame.Create(bi));
                        byte[] jpg; using (var ms = new MemoryStream()) { enc.Save(ms); jpg = ms.ToArray(); }
                        double k = Math.Min((r.L - 1) / bi.PixelWidth, (r.H - 1) / bi.PixelHeight), w = bi.PixelWidth * k, h = bi.PixelHeight * k;
                        pdf.Image(jpg, bi.PixelWidth, bi.PixelHeight, x + (r.L - w) / 2, y + (r.H - h) / 2, w, h, gris);
                        string vec;
                        if (_vecteurs.TryGetValue(r.Id, out vec)) { try { DessinerVecteur(pdf, vec, x + (r.L - w) / 2, y + (r.H - h) / 2, w, h, rotV); } catch { } }
                    }
                    if (!SansCartouche) pdf.Rectangle(x, y, r.L, r.H, 0.35);
                    Item v = _f.ItemParId(r.Id);
                    if (!SansCartouche && TitreVisible(v, _pl.Count))
                    {
                        pdf.Texte(x + 1.5, y + 1.5, 3.2, TitreVue(v, _f.NumeroDetail(_p, v)));
                        if (v.Valeur("Ligne sous le titre") == "Oui") pdf.Ligne(x, y + 0.2, x + r.L, y + 0.2, 0.35);
                    }
                }
                if (SansCartouche) return;
                double cl = 120, ch = HauteurCartouche(), cx = _fmt[0] - 5 - cl, cy = 5;
                pdf.Rectangle(cx, cy, cl, ch, 0.5);
                double ty = cy + ch - 6;
                foreach (string[] c in LignesCartouche()) { pdf.Texte(cx + 3, ty, 3.4, c[0] + " : " + c[1]); ty -= 5.2; }
                var rvs = _f.LignesRevisions(_p);
                if (rvs.Count > 0)
                {
                    if (rvs.Count > 12) rvs = rvs.Skip(rvs.Count - 12).ToList();
                    double rh = 5.2, by0 = cy + ch;
                    pdf.Rectangle(cx, by0, cl, (rvs.Count + 1) * rh, 0.5);
                    pdf.Texte(cx + 3, by0 + rvs.Count * rh + 1.5, 3.4, "Révisions");
                    for (int i = 0; i < rvs.Count; i++) { string d = rvs[i][2]; if (d.Length > 48) d = d.Substring(0, 48); pdf.Texte(cx + 3, by0 + i * rh + 1.5, 3.2, rvs[i][0] + "    " + rvs[i][1] + "    " + d); }
                }
            }
        }
    }
}
