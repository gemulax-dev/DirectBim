using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DirectBim
{
    /// <summary>Écrivain DXF (R2000, texte ASCII) sans dépendance : lignes, polylignes fermées et textes sur des calques. Unités : millimètres de la planche (même repère que le PDF, y vers le haut).</summary>
    public class DxfMini
    {
        readonly StringBuilder _e = new StringBuilder();
        readonly Dictionary<string, int> _calques = new Dictionary<string, int>();
        public int Entites { get; private set; }

        static string N(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }
        void G(int code, string v) { _e.Append(code).Append('\n').Append(v).Append('\n'); }
        void G(int code, double v) { G(code, N(v)); }
        int _h = 0x100;   // poignées des entités (hexadécimal, uniques) ; 1 à 0xFF réservées aux tables
        void H() { G(5, (_h++).ToString("X")); }

        /// <summary>Texte DXF : les caractères hors ASCII s'écrivent \U+XXXX (convention AutoCAD R2000).</summary>
        static string Esc(string t)
        {
            var sb = new StringBuilder();
            foreach (char c in t ?? "")
            {
                if (c == '\n' || c == '\r') sb.Append(' ');
                else if (c < 32) continue;
                else if (c > 126) sb.Append("\\U+").Append(((int)c).ToString("X4"));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string NomCalque(string c) { var sb = new StringBuilder(); foreach (char ch in c ?? "0") sb.Append(char.IsLetterOrDigit(ch) && ch < 128 || ch == '-' || ch == '_' ? ch : '_'); return sb.Length == 0 ? "0" : sb.ToString(); }

        void Calque(string calque, int aci) { string n = NomCalque(calque); if (!_calques.ContainsKey(n)) _calques[n] = aci; G(8, n); }

        public void Ligne(string calque, int aci, double x1, double y1, double x2, double y2)
        {
            G(0, "LINE"); H(); Calque(calque, aci); G(10, x1); G(20, y1); G(30, 0.0); G(11, x2); G(21, y2); G(31, 0.0); Entites++;
        }

        public void PolyligneFermee(string calque, int aci, IList<double[]> pts)
        {
            if (pts.Count < 3) return;
            G(0, "LWPOLYLINE"); H(); Calque(calque, aci); G(100, "AcDbEntity"); G(100, "AcDbPolyline"); G(90, pts.Count.ToString()); G(70, "1");
            foreach (var p in pts) { G(10, p[0]); G(20, p[1]); }
            Entites++;
        }

        /// <summary>Texte centré sur (x, y), hauteur en mm, angle en radians.</summary>
        public void TexteCentre(string calque, int aci, double x, double y, double haut, double angRad, string txt)
        {
            if (string.IsNullOrEmpty(txt)) return;
            G(0, "TEXT"); H(); Calque(calque, aci); G(10, x); G(20, y); G(30, 0.0); G(40, haut); G(1, Esc(txt)); G(50, angRad * 180 / Math.PI);
            G(72, "1"); G(11, x); G(21, y); G(31, 0.0); G(73, "2"); Entites++;
        }

        public string Texte()
        {
            var sb = new StringBuilder();
            Action<int, string> g = (c, v) => sb.Append(c).Append('\n').Append(v).Append('\n');
            g(0, "SECTION"); g(2, "HEADER"); g(9, "$ACADVER"); g(1, "AC1015"); g(9, "$INSUNITS"); g(70, "4"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "TABLES"); g(0, "TABLE"); g(2, "LAYER"); g(5, "2"); g(70, (_calques.Count + 1).ToString());
            int hc = 0x10; Action<string, int> calque = (n, aci) => { g(0, "LAYER"); g(5, (hc++).ToString("X")); g(100, "AcDbSymbolTableRecord"); g(100, "AcDbLayerTableRecord"); g(2, n); g(70, "0"); g(62, aci.ToString()); g(6, "CONTINUOUS"); };
            calque("0", 7);
            foreach (var kv in _calques) if (kv.Key != "0") calque(kv.Key, kv.Value);
            g(0, "ENDTAB"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "ENTITIES"); sb.Append(_e); g(0, "ENDSEC"); g(0, "EOF");
            return sb.ToString();
        }
    }

    /// <summary>Un trait lu dans un DXF (unités du dessin) et son calque.</summary>
    public class TraitDxf { public double X1, Y1, X2, Y2; public string Calque; }

    /// <summary>Lecteur DXF minimal et sans dépendance : LINE, LWPOLYLINE (fermée ou non), POLYLINE/VERTEX, CIRCLE et ARC, tous ramenés à des traits droits. Ignorés : TEXT, HATCH, INSERT (blocs), SPLINE, ELLIPSE, les rayons de courbure (bulge) des polylignes. Fonctionne sur le DXF texte (pas sur le DXF binaire ni le DWG).</summary>
    public static class DxfLecture
    {
        public class Resultat { public List<TraitDxf> Traits = new List<TraitDxf>(); public int Ignores; public double MetresParUnite = 0; public bool Binaire; }

        static readonly double[] MetresInsUnits = { 0, 0.0254, 0.3048, 1609.344, 0.001, 0.01, 1, 1000, 1e-6, 2.54e-8, 1e-9, 0.9144 };   // $INSUNITS 0..11 : sans, pouce, pied, mille, mm, cm, m, km, micron, microinch, nm, yard

        static double D(string v) { double d; return double.TryParse((v ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }

        public static Resultat Lire(string texte)
        {
            var res = new Resultat();
            if (texte.StartsWith("AutoCAD Binary DXF")) { res.Binaire = true; return res; }
            var l = texte.Replace("\r", "").Split('\n');
            var codes = new List<int>(); var vals = new List<string>();
            for (int i = 0; i + 1 < l.Length; i += 2) { int c; if (!int.TryParse(l[i].Trim(), out c)) { i--; continue; } codes.Add(c); vals.Add(l[i + 1].Trim()); }
            int n = codes.Count, k = 0; string section = "";
            while (k < n)
            {
                if (codes[k] == 0 && vals[k] == "SECTION" && k + 1 < n) { section = vals[k + 1]; k += 2; continue; }
                if (section == "HEADER" && codes[k] == 9 && vals[k] == "$INSUNITS" && k + 1 < n) { int u = (int)D(vals[k + 1]); if (u > 0 && u < MetresInsUnits.Length) res.MetresParUnite = MetresInsUnits[u]; k += 2; continue; }
                if (section == "ENTITIES" && codes[k] == 0 && vals[k] != "SECTION" && vals[k] != "ENDSEC" && vals[k] != "EOF")
                {
                    string type = vals[k]; int fin = k + 1;
                    while (fin < n && codes[fin] != 0) fin++;
                    if (type == "POLYLINE") { while (fin < n && !(codes[fin] == 0 && vals[fin] == "SEQEND")) { fin++; while (fin < n && codes[fin] != 0) fin++; } if (fin < n) { fin++; while (fin < n && codes[fin] != 0) fin++; } }
                    Entite(res, type, codes, vals, k + 1, fin);
                    k = fin; continue;
                }
                k++;
            }
            return res;
        }

        static void Entite(Resultat r, string type, List<int> c, List<string> v, int a, int b)
        {
            string calque = "0"; double x1 = 0, y1 = 0, x2 = 0, y2 = 0, cx = 0, cy = 0, ray = 0, a0 = 0, a1 = 360; int ferme = 0;
            var pts = new List<double[]>(); double px = double.NaN;
            for (int i = a; i < b; i++)
            {
                switch (c[i])
                {
                    case 8: if (type != "VERTEX") calque = v[i]; break;
                    case 70: if (type == "LWPOLYLINE" || type == "POLYLINE") ferme = (int)D(v[i]) & 1; break;
                    case 10: if (type == "LWPOLYLINE") px = D(v[i]); else { x1 = D(v[i]); cx = x1; } break;
                    case 20: if (type == "LWPOLYLINE") { if (!double.IsNaN(px)) pts.Add(new[] { px, D(v[i]) }); px = double.NaN; } else { y1 = D(v[i]); cy = y1; } break;
                    case 11: x2 = D(v[i]); break;
                    case 21: y2 = D(v[i]); break;
                    case 40: ray = D(v[i]); break;
                    case 50: a0 = D(v[i]); break;
                    case 51: a1 = D(v[i]); break;
                }
            }
            if (type == "LINE") r.Traits.Add(new TraitDxf { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Calque = calque });
            else if (type == "LWPOLYLINE") Poly(r, pts, ferme == 1, calque);
            else if (type == "POLYLINE")
            {
                // les sommets sont des entités VERTEX consécutives (déjà dans [a, b[ : on les relit)
                var sm = new List<double[]>(); double vx = 0, vy = 0; bool dans = false;
                for (int i = a; i < b; i++)
                {
                    if (c[i] == 0 && v[i] == "VERTEX") { if (dans) sm.Add(new[] { vx, vy }); dans = true; vx = vy = 0; }
                    else if (dans && c[i] == 10) vx = D(v[i]); else if (dans && c[i] == 20) vy = D(v[i]);
                }
                if (dans) sm.Add(new[] { vx, vy });
                Poly(r, sm, ferme == 1, calque);
            }
            else if (type == "CIRCLE" || type == "ARC")
            {
                double d0 = type == "CIRCLE" ? 0 : a0, d1 = type == "CIRCLE" ? 360 : a1; if (d1 <= d0) d1 += 360;
                int seg = Math.Max(4, (int)Math.Ceiling((d1 - d0) / 7.5));   // un segment par 7,5° (48 pour un cercle, comme le cercle de détail)
                for (int i = 0; i < seg; i++)
                {
                    double t0 = (d0 + (d1 - d0) * i / seg) * Math.PI / 180, t1 = (d0 + (d1 - d0) * (i + 1) / seg) * Math.PI / 180;
                    r.Traits.Add(new TraitDxf { X1 = cx + ray * Math.Cos(t0), Y1 = cy + ray * Math.Sin(t0), X2 = cx + ray * Math.Cos(t1), Y2 = cy + ray * Math.Sin(t1), Calque = calque });
                }
            }
            else if (type != "VERTEX" && type != "SEQEND") r.Ignores++;
        }

        static void Poly(Resultat r, List<double[]> p, bool ferme, string calque)
        {
            for (int i = 0; i + 1 < p.Count; i++) r.Traits.Add(new TraitDxf { X1 = p[i][0], Y1 = p[i][1], X2 = p[i + 1][0], Y2 = p[i + 1][1], Calque = calque });
            if (ferme && p.Count > 2) r.Traits.Add(new TraitDxf { X1 = p[p.Count - 1][0], Y1 = p[p.Count - 1][1], X2 = p[0][0], Y2 = p[0][1], Calque = calque });
        }
    }
}
