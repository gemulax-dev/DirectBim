using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DirectBim
{
    /// <summary>
    /// Intelligence des chemins de câbles : tracé en parcours (héritage de la section et de l'altitude, montée quand l'altitude change,
    /// té quand on se raccorde au milieu d'un tronçon), raccords posés automatiquement (coude, té, croix, transition) et sélection d'un parcours.
    /// Références Autodesk (aide « Draw Cable Tray », « Add Cable Tray Fittings », « Match Size or Elevation ») : les raccords sont ajoutés pendant le tracé,
    /// un coude est ajouté quand il faut, une transition quand la largeur change, un tronçon vertical quand on change l'altitude (décalage) et qu'on continue le tracé.
    /// </summary>
    public partial class Fenetre
    {
        const string FamilleCdc = "Chemin de câbles à échelle";
        const string CategorieRaccords = "Raccords de chemins de câbles";

        static bool CdcNatif(Objet o) { string f; return o.EstCdc && o.Params.TryGetValue("Famille", out f) && f == FamilleCdc; }
        internal static bool EstRaccord(Objet o) { string a; return o.Params.TryGetValue("Auto", out a) && a == "raccord-cdc"; }

        /// <summary>Dernier tronçon posé par le tracé en cours : la suite du parcours part de son extrémité.</summary>
        Objet _cdcDernier;

        /// <summary>Hériter de la section et de l'altitude du chemin dont on part (Espace pendant le tracé, comme la barre d'espace de Revit pour « Hériter la taille / l'altitude »).</summary>
        bool _cdcHerite = true;

        static string Mm(double m) { return Math.Round(m * 1000).ToString("0"); }

        /// <summary>« 300 x 60 » : section d'un chemin de câbles ou d'un raccord, en millimètres.</summary>
        internal static string SectionTexte(Objet o)
        {
            string cat0; if (o.EstCdc && o.Params.TryGetValue("Catégorie", out cat0) && cat0 == "Conduits") return "Ø" + Mm(o.Largeur);
            if (o.EstCdc) return Mm(o.Largeur) + " x " + Mm(o.Hauteur);
            string l, h;
            if (EstRaccord(o) && o.Params.TryGetValue("Largeur (m)", out l) && o.Params.TryGetValue("Hauteur (m)", out h))
            {
                double a, b; var ci = System.Globalization.CultureInfo.InvariantCulture;
                if (double.TryParse(l, System.Globalization.NumberStyles.Float, ci, out a) && double.TryParse(h, System.Globalization.NumberStyles.Float, ci, out b)) return Mm(a) + " x " + Mm(b);
            }
            return "";
        }

        /// <summary>Désignation pour les nomenclatures : famille, angle et section (« Coude horizontal 90° 300 x 60 »).</summary>
        internal static string Designation(Objet o)
        {
            string fam; o.Params.TryGetValue("Famille", out fam); fam = fam ?? o.Nom;
            string s = SectionTexte(o);
            if (EstRaccord(o))
            {
                string ang, l2; o.Params.TryGetValue("Angle (°)", out ang); o.Params.TryGetValue("Largeur 2 (m)", out l2);
                double v2; string fin = "";
                if (!string.IsNullOrEmpty(l2) && double.TryParse(l2, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v2)) fin = " vers " + Mm(v2);
                return fam + (string.IsNullOrEmpty(ang) ? "" : " " + ang + "°") + (s.Length > 0 ? " " + s : "") + fin;
            }
            return fam + (s.Length > 0 ? " " + s : "");
        }

        Objet NouveauCdc(double ax, double ay, double az, double bx, double by, double bz, double l, double h, string niveau, double zNiveau)
        {
            var o = new Objet { Dossier = _dossierSel };
            o.Type = "cdc"; o.Nom = "CDC"; o.X = ax; o.Y = ay; o.Z = az; o.X2 = bx; o.Y2 = by; o.Z2 = bz; o.Couleur = "#E8A33D";
            o.Largeur = l; o.Hauteur = h;
            o.Params["Catégorie"] = "Chemins de câbles"; o.Params["Famille"] = FamilleCdc;
            o.Params["Largeur (m)"] = l.ToString("0.###", Inv); o.Params["Hauteur (m)"] = h.ToString("0.###", Inv);
            o.Params["Altitude (m)"] = Math.Round(az - zNiveau, 3).ToString("0.###", Inv);
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            return o;
        }

        /// <summary>Extrémité d'un chemin natif à moins de 2 cm (en plan) du point, la plus proche en altitude de 'alt' ; rend le chemin et l'altitude de cette extrémité.</summary>
        static Objet ExtremiteCdc(IEnumerable<Objet> natifs, double x, double y, double alt, out double zFin)
        {
            Objet best = null; zFin = 0; double bd = double.MaxValue;
            foreach (Objet o in natifs)
                for (int e = 0; e < 2; e++)
                {
                    double ox = e == 0 ? o.X : o.X2, oy = e == 0 ? o.Y : o.Y2, oz = e == 0 ? o.Z : o.Z2;
                    if (Math.Abs(ox - x) > 0.02 || Math.Abs(oy - y) > 0.02) continue;
                    double d = Math.Abs(oz - alt); if (d < bd) { bd = d; best = o; zFin = oz; }
                }
            return best;
        }

        /// <summary>Tronçon horizontal dont le corps (hors extrémités) passe à moins de 2 cm du point, à la même altitude à 2 cm près (ou à n'importe quelle altitude si alt est NaN).</summary>
        static Objet CorpsCdc(IEnumerable<Objet> natifs, double x, double y, double alt, Objet sauf1, Objet sauf2)
        {
            foreach (Objet o in natifs)
            {
                if (o == sauf1 || o == sauf2 || Math.Abs(o.Z - o.Z2) > 0.005) continue;
                if (!double.IsNaN(alt) && Math.Abs(o.Z - alt) > 0.02) continue;
                double dx = o.X2 - o.X, dy = o.Y2 - o.Y, l2 = dx * dx + dy * dy; if (l2 < 1e-6) continue;
                double t = ((x - o.X) * dx + (y - o.Y) * dy) / l2, L = Math.Sqrt(l2);
                if (t * L < 0.02 || (1 - t) * L < 0.02 || t > 1) continue;
                double px = o.X + t * dx - x, py = o.Y + t * dy - y; if (px * px + py * py < 0.0004) return o;
            }
            return null;
        }

        /// <summary>Coupe un chemin au point donné (projeté sur son axe), sans passer par l'historique : les pas sont ajoutés à la liste du tracé en cours.</summary>
        Objet ScinderCdc(Objet a, double px, double py, List<Pas> pas)
        {
            double dx = a.X2 - a.X, dy = a.Y2 - a.Y, l2 = dx * dx + dy * dy;
            double t = ((px - a.X) * dx + (py - a.Y) * dy) / l2;
            AssurerAncre(a);
            Objet avant = Cloner(a), b = Cloner(a); b.Id = NouvelId();
            if (string.IsNullOrEmpty(b.Source)) b.Source = a.Id;
            double ix = Math.Round(a.X + t * dx, 4), iy = Math.Round(a.Y + t * dy, 4), iz = Math.Round(a.Z + t * (a.Z2 - a.Z), 4);
            b.X = ix; b.Y = iy; b.Z = iz; a.X2 = ix; a.Y2 = iy; a.Z2 = iz;
            _projet.Objets.Add(b); Diffuser(a); Diffuser(b);
            pas.Add(new Pas { Id = a.Id, Avant = avant, Apres = Cloner(a) });
            pas.Add(new Pas { Id = b.Id, Avant = null, Apres = Cloner(b) });
            return b;
        }

        /// <summary>
        /// Tracé d'un tronçon de chemin de câbles dans un parcours (appelé à chaque clic) :
        /// – au départ d'un parcours : hérite de la section et de l'altitude du chemin existant dont on part (extrémité), ou de son altitude (milieu de tronçon, qui devient un té) ;
        /// – si l'altitude demandée a changé depuis le tronçon précédent : un tronçon vertical (montée ou descente) est posé avant de continuer ;
        /// – si le point d'arrivée tombe au milieu d'un autre chemin à la même altitude : celui-ci est coupé, ce qui forme un té (ou une croix).
        /// Le tout est une seule action annulable.
        /// </summary>
        void TracerCdc(double ax, double ay, double bx, double by, double z, string niveau)
        {
            var pas = new List<Pas>();
            var natifs = _projet.Objets.Where(CdcNatif).ToList();
            double alt = z + _cdcAlt, l = _cdcL, h = _cdcH; string info = null;
            bool suite = _cdcDernier != null && _projet.Objets.Contains(_cdcDernier) && Math.Abs(_cdcDernier.X2 - ax) < 0.02 && Math.Abs(_cdcDernier.Y2 - ay) < 0.02;
            if (!suite && _cdcHerite)
            {
                double zf; Objet ex = ExtremiteCdc(natifs, ax, ay, alt, out zf);
                if (ex != null) { l = ex.Largeur; h = ex.Hauteur; alt = zf; info = "Section et altitude héritées du chemin existant (" + Mm(l) + " x " + Mm(h) + " à " + Math.Round(alt - z, 2).ToString("0.##", Inv) + " m)."; }
                else
                {
                    Objet corps = CorpsCdc(natifs, ax, ay, double.NaN, null, null);
                    if (corps != null) { alt = corps.Z; info = "Départ sur un chemin existant : altitude héritée, un té est formé."; ScinderCdc(corps, ax, ay, pas); natifs = _projet.Objets.Where(CdcNatif).ToList(); }
                }
                _cdcL = l; _cdcH = h; _cdcAlt = Math.Round(alt - z, 3);
            }
            else if (!suite) { _cdcL = l; _cdcH = h; }
            Objet precedent = _cdcDernier;
            if (suite && Math.Abs(precedent.Z2 - alt) > 0.005)
            {
                // décalage d'altitude pendant le tracé : tronçon vertical (comme Revit : « pour dessiner un tracé vertical, indiquer le décalage et continuer »)
                Objet mont = NouveauCdc(ax, ay, precedent.Z2, ax, ay, alt, l, h, niveau, z);
                _projet.Objets.Add(mont); Diffuser(mont); pas.Add(new Pas { Id = mont.Id, Avant = null, Apres = Cloner(mont) });
                info = (alt > precedent.Z2 ? "Montée" : "Descente") + " de " + Math.Round(Math.Abs(alt - precedent.Z2), 2).ToString("0.##", Inv) + " m ajoutée.";
            }
            Objet s = NouveauCdc(ax, ay, alt, bx, by, alt, l, h, niveau, z);
            _projet.Objets.Add(s); Diffuser(s); pas.Add(new Pas { Id = s.Id, Avant = null, Apres = Cloner(s) });
            Objet cible = CorpsCdc(_projet.Objets.Where(CdcNatif).ToList(), bx, by, alt, s, null);
            if (cible != null) { ScinderCdc(cible, bx, by, pas); info = (info == null ? "" : info + " ") + "Raccordé au milieu d'un chemin : té formé."; }
            _cdcDernier = s;
            _selIds.Clear(); _selIds.Add(s.Id);
            Historiser("Tracer un chemin de câbles", pas);
            FinModification(true, true);
            _etat.Text = info ?? ("CDC " + Mm(l) + " x " + Mm(h) + " à " + Math.Round(alt - z, 2).ToString("0.##", Inv) + " m · clic droit ou Échap pour finir le parcours.");
        }

        // ---------- raccords automatiques

        sealed class NoeudCdc { public double X, Y, Z; public List<Tuple<Objet, int>> E = new List<Tuple<Objet, int>>(); }

        /// <summary>Regroupe les extrémités qui se touchent (moins de 1,5 cm) en nœuds.</summary>
        static List<NoeudCdc> NoeudsCdc(IEnumerable<Objet> cdc)
        {
            var noeuds = new List<NoeudCdc>(); var cases = new Dictionary<string, List<NoeudCdc>>();
            Func<int, int, int, string> cle = (a, b, c) => a + "," + b + "," + c;
            foreach (Objet o in cdc)
                for (int e = 0; e < 2; e++)
                {
                    double x = e == 0 ? o.X : o.X2, y = e == 0 ? o.Y : o.Y2, z = e == 0 ? o.Z : o.Z2;
                    int cx = (int)Math.Floor(x / 0.03), cy = (int)Math.Floor(y / 0.03), cz = (int)Math.Floor(z / 0.03);
                    NoeudCdc n = null;
                    for (int i = -1; i <= 1 && n == null; i++) for (int j = -1; j <= 1 && n == null; j++) for (int k = -1; k <= 1 && n == null; k++)
                    {
                        List<NoeudCdc> l; if (!cases.TryGetValue(cle(cx + i, cy + j, cz + k), out l)) continue;
                        n = l.FirstOrDefault(q => Math.Abs(q.X - x) < 0.015 && Math.Abs(q.Y - y) < 0.015 && Math.Abs(q.Z - z) < 0.015);
                    }
                    if (n == null)
                    {
                        n = new NoeudCdc { X = x, Y = y, Z = z }; noeuds.Add(n);
                        List<NoeudCdc> l; string kc = cle(cx, cy, cz); if (!cases.TryGetValue(kc, out l)) cases[kc] = l = new List<NoeudCdc>(); l.Add(n);
                    }
                    n.E.Add(Tuple.Create(o, e));
                }
            return noeuds;
        }

        static double[] Dir(Objet o, int fin)
        {
            double dx = o.X2 - o.X, dy = o.Y2 - o.Y, dz = o.Z2 - o.Z, l = Math.Sqrt(dx * dx + dy * dy + dz * dz); if (l < 1e-9) return new double[] { 1, 0, 0 };
            return fin == 0 ? new[] { dx / l, dy / l, dz / l } : new[] { -dx / l, -dy / l, -dz / l };   // direction qui s'éloigne du nœud
        }

        static string IdRaccord(string cle)
        {
            using (var md5 = MD5.Create()) return "r" + BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(cle))).Replace("-", "").Substring(0, 5).ToLowerInvariant();
        }

        /// <summary>Raccords que demande la forme des chemins de câbles natifs : coude horizontal ou vertical, té, croix, transition (changement de section).</summary>
        List<Objet> AnalyserRaccords(List<Objet> natifs)
        {
            var res = new List<Objet>();
            foreach (NoeudCdc n in NoeudsCdc(natifs))
            {
                var e = n.E; if (e.Select(q => q.Item1).Distinct().Count() < 2) continue;
                string fam = null; double angle = 0; double l1 = e.Max(q => q.Item1.Largeur), h1 = e.Max(q => q.Item1.Hauteur), l2 = 0;
                if (e.Count == 2)
                {
                    double[] u = Dir(e[0].Item1, e[0].Item2), v = Dir(e[1].Item1, e[1].Item2);
                    double dot = Math.Max(-1, Math.Min(1, u[0] * v[0] + u[1] * v[1] + u[2] * v[2]));
                    angle = Math.Round(180 - Math.Acos(dot) * 180 / Math.PI);   // déviation : 0 = droit, 90 = angle droit
                    if (angle < 1)
                    {
                        var a = e[0].Item1; var b = e[1].Item1;
                        if (Math.Abs(a.Largeur - b.Largeur) > 0.0005 || Math.Abs(a.Hauteur - b.Hauteur) > 0.0005) { fam = "Transition"; l1 = Math.Max(a.Largeur, b.Largeur); l2 = Math.Min(a.Largeur, b.Largeur); h1 = Math.Max(a.Hauteur, b.Hauteur); }
                    }
                    else
                    {
                        bool vert = Math.Abs(u[2]) > 0.7 || Math.Abs(v[2]) > 0.7;
                        fam = vert ? "Coude vertical" : "Coude horizontal";
                    }
                }
                else if (e.Count == 3) fam = "Té";
                else if (e.Count == 4) fam = "Croix";
                else fam = "Raccord multiple";
                if (fam == null) continue;
                Objet ref0 = e[0].Item1; string niv; ref0.Params.TryGetValue("Niveau", out niv); string altp; double nz = 0;
                if (ref0.Params.TryGetValue("Altitude (m)", out altp) && double.TryParse(altp, System.Globalization.NumberStyles.Float, Inv, out nz)) { }
                double zNiv = ref0.Z - nz;
                var r = new Objet { Id = IdRaccord(fam + "|" + Math.Round(n.X, 2) + "|" + Math.Round(n.Y, 2) + "|" + Math.Round(n.Z, 2)), Dossier = ref0.Dossier };
                r.Type = "equipement"; r.Nom = fam + (angle >= 1 && fam.StartsWith("Coude") ? " " + angle.ToString("0") + "°" : ""); r.X = Math.Round(n.X, 3); r.Y = Math.Round(n.Y, 3); r.Z = Math.Round(n.Z - h1 / 2, 3);
                r.LX = l1; r.LY = l1; r.LZ = h1; r.Couleur = "#E8A33D";
                r.Params["Catégorie"] = CategorieRaccords; r.Params["Famille"] = fam; r.Params["Auto"] = "raccord-cdc";
                if (angle >= 1) r.Params["Angle (°)"] = angle.ToString("0");
                r.Params["Largeur (m)"] = l1.ToString("0.###", Inv); r.Params["Hauteur (m)"] = h1.ToString("0.###", Inv);
                if (l2 > 0) r.Params["Largeur 2 (m)"] = l2.ToString("0.###", Inv);
                r.Params["Altitude (m)"] = Math.Round(n.Z - zNiv, 3).ToString("0.###", Inv);
                r.Params["Nombre de tronçons"] = e.Count.ToString();
                if (!string.IsNullOrEmpty(niv)) r.Params["Niveau"] = niv;
                res.Add(r);
            }
            return res;
        }

        /// <summary>Remet les raccords d'accord avec les chemins de câbles : crée ceux qui manquent, retire ceux qui ne sont plus utiles. Les raccords sont déduits de la forme des chemins (même résultat chez tous), sans passer par l'historique.</summary>
        void RecalculerRaccords()
        {
            var natifs = _projet.Objets.Where(CdcNatif).ToList();
            var existants = _projet.Objets.Where(EstRaccord).ToList();
            if (natifs.Count == 0 && existants.Count == 0) return;
            var voulus = AnalyserRaccords(natifs).GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
            var actuels = existants.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (Objet o in existants.Where(o => !voulus.ContainsKey(o.Id) || !ReferenceEquals(actuels[o.Id], o)).ToList())
            { _projet.Objets.Remove(o); _objetsRetires.Add(o.Id); Emettre(new Evenement { Action = "supprimer", Id = o.Id }); }
            foreach (var kv in voulus)
            {
                Objet ex; if (!actuels.TryGetValue(kv.Key, out ex)) { _projet.Objets.Add(kv.Value); Diffuser(kv.Value); continue; }
                if (!Meme(ex, kv.Value)) { int i = _projet.Objets.IndexOf(ex); _projet.Objets[i] = kv.Value; Diffuser(kv.Value); }
            }
        }

        // ---------- parcours

        /// <summary>Sélectionne tout le parcours de chemins de câbles auquel appartient la sélection (tronçons reliés bout à bout), et rapporte sa longueur.</summary>
        internal int SelectionnerParcours()
        {
            var depart = _selIds.Select(Trouver).Where(o => o != null && o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Chemins de câbles").ToList();
            if (depart.Count == 0) { _etat.Text = "Parcours : sélectionne d'abord un chemin de câbles."; return 0; }
            var tous = _projet.Objets.Where(o => o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Chemins de câbles").ToList();
            var noeuds = NoeudsCdc(tous); var voisins = new Dictionary<Objet, List<Objet>>();
            foreach (NoeudCdc n in noeuds) foreach (var a in n.E) { List<Objet> l; if (!voisins.TryGetValue(a.Item1, out l)) voisins[a.Item1] = l = new List<Objet>(); l.AddRange(n.E.Select(q => q.Item1).Where(q => q != a.Item1)); }
            var vus = new HashSet<Objet>(depart); var file = new Queue<Objet>(depart);
            while (file.Count > 0) { Objet o = file.Dequeue(); List<Objet> l; if (voisins.TryGetValue(o, out l)) foreach (Objet v in l) if (vus.Add(v)) file.Enqueue(v); }
            _selIds.Clear(); _selIds.AddRange(vus.Select(o => o.Id));
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "sel", ids = _selIds.ToList() }));
            double longueur = vus.Sum(o => Math.Sqrt((o.X2 - o.X) * (o.X2 - o.X) + (o.Y2 - o.Y) * (o.Y2 - o.Y) + (o.Z2 - o.Z) * (o.Z2 - o.Z)));
            _etat.Text = "Parcours : " + vus.Count + " tronçon(s), " + longueur.ToString("0.00", Inv) + " m.";
            return vus.Count;
        }
    }
}
