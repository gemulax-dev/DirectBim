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
            G(0, "LINE"); Calque(calque, aci); G(10, x1); G(20, y1); G(30, 0.0); G(11, x2); G(21, y2); G(31, 0.0); Entites++;
        }

        public void PolyligneFermee(string calque, int aci, IList<double[]> pts)
        {
            if (pts.Count < 3) return;
            G(0, "LWPOLYLINE"); Calque(calque, aci); G(100, "AcDbEntity"); G(100, "AcDbPolyline"); G(90, pts.Count.ToString()); G(70, "1");
            foreach (var p in pts) { G(10, p[0]); G(20, p[1]); }
            Entites++;
        }

        /// <summary>Texte centré sur (x, y), hauteur en mm, angle en radians.</summary>
        public void TexteCentre(string calque, int aci, double x, double y, double haut, double angRad, string txt)
        {
            if (string.IsNullOrEmpty(txt)) return;
            G(0, "TEXT"); Calque(calque, aci); G(10, x); G(20, y); G(30, 0.0); G(40, haut); G(1, Esc(txt)); G(50, angRad * 180 / Math.PI);
            G(72, "1"); G(11, x); G(21, y); G(31, 0.0); G(73, "2"); Entites++;
        }

        public string Texte()
        {
            var sb = new StringBuilder();
            Action<int, string> g = (c, v) => sb.Append(c).Append('\n').Append(v).Append('\n');
            g(0, "SECTION"); g(2, "HEADER"); g(9, "$ACADVER"); g(1, "AC1015"); g(9, "$INSUNITS"); g(70, "4"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "TABLES"); g(0, "TABLE"); g(2, "LAYER"); g(70, (_calques.Count + 1).ToString());
            Action<string, int> calque = (n, aci) => { g(0, "LAYER"); g(100, "AcDbSymbolTableRecord"); g(100, "AcDbLayerTableRecord"); g(2, n); g(70, "0"); g(62, aci.ToString()); g(6, "CONTINUOUS"); };
            calque("0", 7);
            foreach (var kv in _calques) if (kv.Key != "0") calque(kv.Key, kv.Value);
            g(0, "ENDTAB"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "ENTITIES"); sb.Append(_e); g(0, "ENDSEC"); g(0, "EOF");
            return sb.ToString();
        }
    }
}
