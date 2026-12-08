using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DirectBim
{
    /// <summary>Évaluateur d'expressions arithmétiques à paramètres (+ − × ÷, parenthèses, noms de paramètres).</summary>
    public static class Expr
    {
        public static double Eval(string s, Dictionary<string, double> v)
        {
            int i = 0; s = (s ?? "").Trim();
            if (s.Length == 0) return 0;
            double r = Somme(s, ref i, v);
            return r;
        }

        static void Esp(string s, ref int i) { while (i < s.Length && s[i] == ' ') i++; }

        static double Somme(string s, ref int i, Dictionary<string, double> v)
        {
            double a = Produit(s, ref i, v);
            while (true)
            {
                Esp(s, ref i);
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) { char c = s[i++]; double b = Produit(s, ref i, v); a = c == '+' ? a + b : a - b; }
                else return a;
            }
        }

        static double Produit(string s, ref int i, Dictionary<string, double> v)
        {
            double a = Unaire(s, ref i, v);
            while (true)
            {
                Esp(s, ref i);
                if (i < s.Length && (s[i] == '*' || s[i] == '/')) { char c = s[i++]; double b = Unaire(s, ref i, v); a = c == '*' ? a * b : (Math.Abs(b) < 1e-12 ? 0 : a / b); }
                else return a;
            }
        }

        static double Unaire(string s, ref int i, Dictionary<string, double> v)
        {
            Esp(s, ref i);
            if (i < s.Length && s[i] == '-') { i++; return -Unaire(s, ref i, v); }
            if (i < s.Length && s[i] == '+') { i++; return Unaire(s, ref i, v); }
            if (i < s.Length && s[i] == '(') { i++; double a = Somme(s, ref i, v); Esp(s, ref i); if (i < s.Length && s[i] == ')') i++; return a; }
            int d = i;
            if (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == ','))
            {
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == ',')) i++;
                return double.Parse(s.Substring(d, i - d).Replace(',', '.'), CultureInfo.InvariantCulture);
            }
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
            string nom = s.Substring(d, i - d);
            double val;
            if (nom.Length > 0 && v.TryGetValue(nom, out val)) return val;
            if (i == d) i++;   // caractère inconnu : on avance pour ne pas boucler
            return 0;
        }
    }

    public class PartieFamille { public double X, Y, Z, LX, LY, LZ; public string Couleur; }

    public partial class Fenetre
    {
        /// <summary>Valeurs des paramètres d'une instance : défauts de la famille, puis valeurs propres à l'instance.</summary>
        Dictionary<string, double> ParamsFamille(Item fam, Objet o)
        {
            var v = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (string e in fam.Valeur("Paramètres").Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int k = e.IndexOf('='); if (k < 1) continue;
                v[e.Substring(0, k).Trim()] = P(e.Substring(k + 1).Trim());
            }
            if (o != null)
                foreach (string cle in v.Keys.ToList())
                {
                    string s;
                    if (o.Params.TryGetValue(cle, out s) && s.Trim().Length > 0) v[cle] = P(s);
                }
            return v;
        }

        List<PartieFamille> PartiesFamille(Item fam, Objet o)
        {
            var v = ParamsFamille(fam, o);
            var res = new List<PartieFamille>();
            foreach (string l in fam.Valeur("Parties").Split(new[] { '\n', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] c = l.Trim().Split('|');
                if (c.Length < 6) continue;
                res.Add(new PartieFamille
                {
                    X = Expr.Eval(c[0], v), Y = Expr.Eval(c[1], v), Z = Expr.Eval(c[2], v),
                    LX = Math.Max(0.005, Expr.Eval(c[3], v)), LY = Math.Max(0.005, Expr.Eval(c[4], v)), LZ = Math.Max(0.005, Expr.Eval(c[5], v)),
                    Couleur = c.Length > 6 && c[6].Trim().Length > 0 ? c[6].Trim() : "#B8C0CC"
                });
            }
            // rotation par quarts de tour (Params["Rotation"] en degrés : 0, 90, 180, 270)
            string rs; int q = 0;
            if (o != null && o.Params.TryGetValue("Rotation", out rs)) q = (((int)Math.Round(P(rs) / 90.0)) % 4 + 4) % 4;
            for (int k = 0; k < q; k++)
                foreach (var p in res) { double nx = -p.Y, ny = p.X; p.X = nx; p.Y = ny; double t = p.LX; p.LX = p.LY; p.LY = t; }
            return res;
        }

        /// <summary>Met à jour l'emprise (LX, LY, LZ) d'une instance d'après les parties de sa famille.</summary>
        Item FamilleDe(Objet o)
        {
            return string.IsNullOrEmpty(o.Bloc) ? null : _projet.Items.FirstOrDefault(x => x.Genre == "famille" && x.Id == o.Bloc);
        }

        void AppliquerFamille(Objet o)
        {
            Item f = FamilleDe(o); if (f == null) return;
            var ps = PartiesFamille(f, o); if (ps.Count == 0) return;
            double x0 = ps.Min(p => p.X - p.LX / 2), x1 = ps.Max(p => p.X + p.LX / 2), y0 = ps.Min(p => p.Y - p.LY / 2), y1 = ps.Max(p => p.Y + p.LY / 2), z0 = ps.Min(p => p.Z), z1 = ps.Max(p => p.Z + p.LZ);
            o.LX = x1 - x0; o.LY = y1 - y0; o.LZ = z1 - z0;
        }

        object PartiesPourScene(Objet o)
        {
            Item f = FamilleDe(o); if (f == null) return null;
            AppliquerFamille(o);
            return PartiesFamille(f, o).Select(p => new { x = p.X, y = p.Y, z = p.Z, lx = p.LX, ly = p.LY, lz = p.LZ, col = p.Couleur }).ToList();
        }

        /// <summary>Familles électriques de départ, créées si le projet n'en contient aucune.</summary>
        void CreerFamillesAuto()
        {
            Action<string, string, string, string> ajout = (nom, cat, prm, parties) =>
            {
                if (_projet.Items.Any(x => x.Genre == "famille" && x.Nom == nom)) return;
                var f = new Item { Genre = "famille", Nom = nom };
                f.Params["Catégorie"] = cat; f.Params["Paramètres"] = prm; f.Params["Parties"] = parties;
                _projet.Items.Add(f);
            };
            ajout("Coffret électrique", "Équipements électriques", "L=0.6;H=0.8;P=0.25",
                "0|0|0|L|P|H|#B8C0CC\n0|-P/2-0.01|0.05|L-0.1|0.02|H-0.1|#8A94A3");
            ajout("Luminaire encastré", "Appareils d'éclairage", "L=0.6;P=0.6;E=0.08",
                "0|0|0|L|P|E|#E9ECF0\n0|0|-0.01|L-0.1|P-0.1|0.02|#FFE9A8");
            ajout("Prise de courant", "Appareillage", "L=0.08;H=0.08",
                "0|0|0|L|0.03|H|#F4F4F4\n0|-0.016|H/2-0.015|0.03|0.01|0.03|#2B2B2E");
            ajout("Interrupteur simple", "Appareillage", "L=0.08;H=0.08",
                "0|0|0|L|0.03|H|#F4F4F4\n0|-0.016|H/2-0.02|0.02|0.01|0.04|#2B2B2E");
            ajout("Armoire 3 colonnes", "Équipements électriques", "L=2.4;H=2.0;P=0.6",
                "-L/3|0|0|L/3-0.02|P|H|#B8C0CC\n0|0|0|L/3-0.02|P|H|#B8C0CC\nL/3|0|0|L/3-0.02|P|H|#B8C0CC\n0|-P/2-0.01|H-0.2|L|0.02|0.1|#2B2B2E");
            // familles d'architecture : portes et fenêtres se posent sur un mur (au plus proche), la profondeur P prend l'épaisseur du mur
            ajout("Porte simple", "Portes", "L=0.9;H=2.1;P=0.2", "0|0|0|L|0.04|H|#C9A27A");
            ajout("Fenêtre simple", "Fenêtres", "L=1.2;H=1.2;A=0.9;P=0.2", "0|0|A|L|0.03|H|#A8D4F0");
            ajout("Poteau 30 x 30", "Poteaux", "L=0.3;P=0.3;H=3", "0|0|0|L|P|H|#9AA3AD");
        }

        void MenuFamilles()
        {
            CreerFamillesAuto();
            var m = new ContextMenu { Placement = PlacementMode.MousePoint };
            foreach (Item f in _projet.Items.Where(x => x.Genre == "famille").OrderBy(x => x.Nom, StringComparer.CurrentCultureIgnoreCase))
            {
                Item fam = f;
                var mi = new MenuItem { Header = fam.Nom };
                mi.Click += (s, e) => ChoisirOutil("fam:" + fam.Id);
                m.Items.Add(mi);
            }
            m.IsOpen = true;
        }

        /// <summary>Mur droit (catégorie Murs) du niveau le plus proche du point, à moins de son épaisseur/2 + 0,5 m.</summary>
        Objet MurLePlusProche(double x, double y, string niveau)
        {
            Objet best = null; double bd = 1e9;
            foreach (Objet m in _projet.Objets)
            {
                string cat; if (!m.EstCdc || !m.Params.TryGetValue("Catégorie", out cat) || cat != "Murs") continue;
                string nv; if (niveau.Length > 0 && m.Params.TryGetValue("Niveau", out nv) && nv != niveau) continue;
                double dx = m.X2 - m.X, dy = m.Y2 - m.Y, l2 = dx * dx + dy * dy; if (l2 < 1e-9) continue;
                double t = Math.Max(0, Math.Min(1, ((x - m.X) * dx + (y - m.Y) * dy) / l2)), d = Math.Sqrt((x - m.X - t * dx) * (x - m.X - t * dx) + (y - m.Y - t * dy) * (y - m.Y - t * dy));
                if (d < bd && d <= m.Largeur / 2 + 0.5) { bd = d; best = m; }
            }
            return best;
        }

        void PlacerFamille(string id, double x, double y, double z, int rot = 0)
        {
            Item f = _projet.Items.FirstOrDefault(i => i.Genre == "famille" && i.Id == id); if (f == null) return;
            var o = new Objet { Type = "equipement", Nom = f.Nom, Bloc = f.Id, X = x, Y = y, Z = z, Dossier = _dossierSel, Couleur = "#B8C0CC" };
            o.Params["Catégorie"] = f.Valeur("Catégorie"); o.Params["Famille"] = f.Nom; o.Params["Rotation"] = rot.ToString();
            foreach (var kv in ParamsFamille(f, null)) o.Params[kv.Key] = kv.Value.ToString("0.###", Inv);
            string niveau = _ongletActif != null ? _ongletActif.Valeur("Niveau") : (_selItem != null && _selItem.Genre == "niveau" ? _selItem.Nom : "");
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            string catF = f.Valeur("Catégorie");
            if (catF == "Portes" || catF == "Fenêtres")
            {
                // hôte : le mur le plus proche du clic ; l'ouvrage se centre sur l'axe, prend son épaisseur et se tourne dans le sens du mur (murs droits dans les axes pour l'instant)
                Objet mur = MurLePlusProche(x, y, niveau);
                if (mur != null)
                {
                    double ddx = mur.X2 - mur.X, ddy = mur.Y2 - mur.Y;
                    if (Math.Abs(ddy) <= 1e-3 * Math.Abs(ddx)) { o.Y = mur.Y; o.X = Math.Max(Math.Min(mur.X, mur.X2), Math.Min(Math.Max(mur.X, mur.X2), x)); o.Params["Rotation"] = "0"; }
                    else if (Math.Abs(ddx) <= 1e-3 * Math.Abs(ddy)) { o.X = mur.X; o.Y = Math.Max(Math.Min(mur.Y, mur.Y2), Math.Min(Math.Max(mur.Y, mur.Y2), y)); o.Params["Rotation"] = "90"; }
                    else _etat.Text = "Mur oblique : l'ouvrage est posé sans être tourné (murs biais pas encore gérés).";
                    o.Params["P"] = mur.Largeur.ToString("0.###", Inv); o.Params["Hôte"] = mur.Id; o.Z = mur.Z - mur.Hauteur / 2;
                }
                else _etat.Text = "Aucun mur à proximité : " + f.Nom + " posée sans hôte.";
            }
            if (f.Valeur("Catégorie") != "Équipements électriques") { o.Params["Charge apparente (VA)"] = ChargeParDefaut(f); o.Params["Tension (V)"] = "230"; }
            AppliquerFamille(o);
            AjouterObjet(o);
        }
    }
}
