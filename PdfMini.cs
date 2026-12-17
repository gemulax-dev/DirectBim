using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DirectBim
{
    /// <summary>Écrivain PDF minimal (images JPEG, rectangles, texte, polygones) : aucune dépendance. Plusieurs pages possibles (NouvellePage) pour un jeu de planches en un seul fichier.</summary>
    public class PdfMini
    {
        class ZoneLien { public double X, Y, L, H; public string Cible; }
        class Page { public double L, H; public string Flux, Nom; public List<byte[]> Imgs; public List<int[]> Dims; public List<ZoneLien> Liens; }
        double _l, _h; StringBuilder _c = new StringBuilder();
        List<byte[]> _imgs = new List<byte[]>(); List<int[]> _dims = new List<int[]>(); List<ZoneLien> _liens = new List<ZoneLien>(); string _nom = "";
        readonly List<Page> _pages = new List<Page>();
        const double MM = 72.0 / 25.4;
        /// <summary>Couleur à l'impression (aide Autodesk « Print Setup Dialog », option Colors) : 0 = Couleur, 1 = Niveaux de gris (tout en gris), 2 = Lignes noires (traits et textes noirs, aplats et images en gris). Lu au moment de dessiner.</summary>
        public int Couleur;
        /// <summary>Liens de vue en bleu (Revit : PDFExportOptions.ViewLinksInBlue, « Sets view links to blue »). SUPPOSITION : chaque zone cliquable des repères de coupe reçoit un cadre bleu de 0,5 pt (/Border + /C), sans cadre sinon.</summary>
        public bool LiensBleus;
        /// <summary>Masquer les lignes coïncidentes (Revit : PrintParameters.MaskCoincidentLines, « Indicates whether to mask coincident lines when printing » ; CAD : « Preserve coincident lines » désactivé = lignes superposées supprimées). SUPPOSITION : deux segments aux mêmes extrémités (sens indifférent, au 0,01 mm) sur la même page = un seul tracé, le premier ; épaisseur et gris ignorés.</summary>
        public bool MasquerCoincidentes;
        readonly HashSet<string> _vus = new HashSet<string>();
        public int Masquees;
        public static double Gris(double r, double g, double b) { return 0.299 * r + 0.587 * g + 0.114 * b; }
        readonly List<KeyValuePair<int, string>> _signets = new List<KeyValuePair<int, string>>();
        /// <summary>Ajoute un signet (table des matières du PDF) qui mène à la page en cours.</summary>
        public void Signet(string titre) { _signets.Add(new KeyValuePair<int, string>(_pages.Count, titre ?? "")); }
        static string TitreHex(string t) { var sb = new StringBuilder("<FEFF"); foreach (char ch in t) sb.Append(((int)ch).ToString("X4")); return sb.Append('>').ToString(); }
        public PdfMini(double lmm, double hmm) { _l = lmm * MM; _h = hmm * MM; }
        /// <summary>Termine la page en cours et en commence une autre, aux dimensions données (mm).</summary>
        public void NouvellePage(double lmm, double hmm)
        {
            _pages.Add(new Page { L = _l, H = _h, Flux = _c.ToString(), Imgs = _imgs, Dims = _dims, Liens = _liens, Nom = _nom });
            _l = lmm * MM; _h = hmm * MM; _c = new StringBuilder(); _imgs = new List<byte[]>(); _dims = new List<int[]>(); _liens = new List<ZoneLien>(); _nom = ""; _vus.Clear();
        }
        /// <summary>Nom de la page en cours : cible possible des liens (le numéro de la planche).</summary>
        public void NomPage(string nom) { _nom = nom ?? ""; }
        /// <summary>Zone cliquable (mm, y vers le haut) qui renvoie à la page nommée ; ignorée à l'écriture si aucune page ne porte ce nom (aide Autodesk « Exporting to PDF » : liens des renvois de vue vers les planches d'un PDF multi-planches).</summary>
        public void Lien(double x, double y, double l, double h, string cible) { _liens.Add(new ZoneLien { X = x, Y = y, L = l, H = h, Cible = cible ?? "" }); }
        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        public void Rectangle(double x, double y, double l, double h, double ep) { _c.Append(N(ep * MM) + " w " + N(x * MM) + " " + N(y * MM) + " " + N(l * MM) + " " + N(h * MM) + " re S\n"); }
        /// <summary>Rectangle plein opaque (fond d'une cellule de nomenclature). Couleur 0..1 ; en niveaux de gris / lignes noires, converti en gris.</summary>
        public void RectanglePlein(double x, double y, double l, double h, double r, double g, double b)
        {
            if (Couleur != 0) { double gr = Gris(r, g, b); r = gr; g = gr; b = gr; }
            _c.Append("q " + N(r) + " " + N(g) + " " + N(b) + " rg " + N(x * MM) + " " + N(y * MM) + " " + N(l * MM) + " " + N(h * MM) + " re f Q\n");
        }
        public void ClipDebut(double x, double y, double l, double h) { _c.Append("q " + N(x * MM) + " " + N(y * MM) + " " + N(l * MM) + " " + N(h * MM) + " re W n\n"); }
        public void ClipFin() { _c.Append("Q\n"); }
        public void Ligne(double x1, double y1, double x2, double y2, double ep, double gris = -1)
        {
            if (MasquerCoincidentes)
            {
                string a = Math.Round(x1, 2).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + Math.Round(y1, 2).ToString("R", System.Globalization.CultureInfo.InvariantCulture), b = Math.Round(x2, 2).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + Math.Round(y2, 2).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                if (!_vus.Add(string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a)) { Masquees++; return; }
            }
            _c.Append((gris >= 0 ? N(gris) + " G " : "") + N(ep * MM) + " w " + N(x1 * MM) + " " + N(y1 * MM) + " m " + N(x2 * MM) + " " + N(y2 * MM) + " l S" + (gris >= 0 ? " 0 G" : "") + "\n");
        }
        /// <summary>Polygone coloré à moitié transparent (plan de couleurs des pièces) : la maquette reste lisible dessous.</summary>
        public void PolygoneCouleur(IList<double[]> p, double r, double g, double b)
        {
            if (p.Count < 3) return;
            if (Couleur != 0) { double gr = Gris(r, g, b); r = gr; g = gr; b = gr; }
            var sb = new StringBuilder("q /GS5 gs " + N(r) + " " + N(g) + " " + N(b) + " rg ");
            for (int i = 0; i < p.Count; i++) sb.Append(N(p[i][0] * MM) + " " + N(p[i][1] * MM) + (i == 0 ? " m " : " l "));
            _c.Append(sb + "f Q\n");
        }

        public void Polygone(IList<double[]> p, double gris)
        {
            if (p.Count < 3) return;
            var sb = new StringBuilder(N(gris) + " g ");
            for (int i = 0; i < p.Count; i++) sb.Append(N(p[i][0] * MM) + " " + N(p[i][1] * MM) + (i == 0 ? " m " : " l "));
            _c.Append(sb + "f 0 g\n");
        }
        /// <summary>Texte centré sur (x, y), tourné de « ang » radians.</summary>
        public void TexteCentre(double x, double y, double corps, double ang, string t)
        {
            var sb = new StringBuilder();
            foreach (char ch in t ?? "") { if (ch == '(' || ch == ')' || ch == '\\') sb.Append('\\'); sb.Append(ch > 255 ? '?' : ch); }
            double w = 0.5 * corps * (t ?? "").Length, c = Math.Cos(ang), s = Math.Sin(ang);
            double ox = x - (w / 2) * c + (corps * 0.35) * s, oy = y - (w / 2) * s - (corps * 0.35) * c;
            _c.Append("BT /F1 " + N(corps * MM) + " Tf " + N(c) + " " + N(s) + " " + N(-s) + " " + N(c) + " " + N(ox * MM) + " " + N(oy * MM) + " Tm (" + sb + ") Tj ET\n");
        }
        public void Image(byte[] jpg, int pw, int ph, double x, double y, double l, double h, bool gris = false)
        {
            _imgs.Add(jpg); _dims.Add(new[] { pw, ph, gris ? 1 : 0 });
            _c.Append("q " + N(l * MM) + " 0 0 " + N(h * MM) + " " + N(x * MM) + " " + N(y * MM) + " cm /Im" + _imgs.Count + " Do Q\n");
        }
        public void Texte(double x, double y, double corps, string t)
        {
            var sb = new StringBuilder();
            foreach (char ch in t ?? "") { if (ch == '(' || ch == ')' || ch == '\\') sb.Append('\\'); sb.Append(ch > 255 ? '?' : ch); }
            _c.Append("BT /F1 " + N(corps * MM) + " Tf " + N(x * MM) + " " + N(y * MM) + " Td (" + sb + ") Tj ET\n");
        }
        public byte[] Octets()
        {
            var latin = Encoding.GetEncoding("iso-8859-1");
            var pages = _pages.Concat(new[] { new Page { L = _l, H = _h, Flux = _c.ToString(), Imgs = _imgs, Dims = _dims, Liens = _liens, Nom = _nom } }).ToList();
            var ms = new MemoryStream(); var offs = new List<long>();
            Action<string> e = s2 => { var b = latin.GetBytes(s2); ms.Write(b, 0, b.Length); };
            Action<int> debut = n => { offs.Add(ms.Position); e(n + " 0 obj\n"); };
            // numérotation : 1 catalogue, 2 pages, 3 police, puis pour chaque page son flux, sa page et ses images
            var numPage = new List<int>(); int cur = 4;
            foreach (Page p in pages) { numPage.Add(cur + 1); cur += 2 + p.Imgs.Count + p.Liens.Count(lk => pages.Any(q => q.Nom.Length > 0 && q.Nom == lk.Cible)); }
            e("%PDF-1.4\n");
            int nSig = _signets.Count, racine = 0;   // signets : racine = numéro d'objet après le dernier objet de page, puis un objet par signet
            { int c0 = 4; foreach (Page p in pages) c0 += 2 + p.Imgs.Count + p.Liens.Count(lk => pages.Any(q => q.Nom.Length > 0 && q.Nom == lk.Cible)); racine = c0; }
            debut(1); e("<< /Type /Catalog /Pages 2 0 R" + (nSig > 0 ? " /Outlines " + racine + " 0 R /PageMode /UseOutlines" : "") + " >>\nendobj\n");
            debut(2); e("<< /Type /Pages /Kids [" + string.Join(" ", numPage.Select(n => n + " 0 R")) + "] /Count " + pages.Count + " >>\nendobj\n");
            debut(3); e("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");
            cur = 4;
            foreach (Page p in pages)
            {
                int nIm = p.Imgs.Count, flux0 = cur;
                var annots = new List<Tuple<int, ZoneLien, int>>(); int na = flux0 + 2 + nIm;
                foreach (ZoneLien lk in p.Liens) { int cp = pages.FindIndex(q => q.Nom.Length > 0 && q.Nom == lk.Cible); if (cp >= 0) annots.Add(Tuple.Create(na++, lk, numPage[cp])); }
                string xobj = string.Join(" ", Enumerable.Range(1, nIm).Select(i => "/Im" + i + " " + (flux0 + 1 + i) + " 0 R"));
                byte[] flux = latin.GetBytes(p.Flux);
                debut(flux0); e("<< /Length " + flux.Length + " >>\nstream\n"); ms.Write(flux, 0, flux.Length); e("\nendstream\nendobj\n");
                debut(flux0 + 1); e("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(p.L) + " " + N(p.H) + "] /Contents " + flux0 + " 0 R /Resources << /Font << /F1 3 0 R >> /ExtGState << /GS5 << /ca 0.5 /CA 0.5 >> >> /XObject << " + xobj + " >> >>" + (annots.Count == 0 ? "" : " /Annots [" + string.Join(" ", annots.Select(a => a.Item1 + " 0 R")) + "]") + " >>\nendobj\n");
                for (int i = 0; i < nIm; i++)
                {
                    debut(flux0 + 2 + i);
                    e("<< /Type /XObject /Subtype /Image /Width " + p.Dims[i][0] + " /Height " + p.Dims[i][1] + " /ColorSpace /" + (p.Dims[i].Length > 2 && p.Dims[i][2] == 1 ? "DeviceGray" : "DeviceRGB") + " /BitsPerComponent 8 /Filter /DCTDecode /Length " + p.Imgs[i].Length + " >>\nstream\n");
                    ms.Write(p.Imgs[i], 0, p.Imgs[i].Length); e("\nendstream\nendobj\n");
                }
                foreach (var a in annots)
                {
                    debut(a.Item1);
                    e("<< /Type /Annot /Subtype /Link /Rect [" + N(a.Item2.X * MM) + " " + N(a.Item2.Y * MM) + " " + N((a.Item2.X + a.Item2.L) * MM) + " " + N((a.Item2.Y + a.Item2.H) * MM) + "] " + (LiensBleus ? "/Border [0 0 0.5] /C [0 0 1]" : "/Border [0 0 0]") + " /Dest [" + a.Item3 + " 0 R /Fit] >>\nendobj\n");
                }
                cur += 2 + nIm + annots.Count;
            }
            if (nSig > 0)
            {
                debut(racine); e("<< /Type /Outlines /First " + (racine + 1) + " 0 R /Last " + (racine + nSig) + " 0 R /Count " + nSig + " >>\nendobj\n");
                for (int i = 0; i < nSig; i++)
                {
                    debut(racine + 1 + i);
                    e("<< /Title " + TitreHex(_signets[i].Value) + " /Parent " + racine + " 0 R" + (i > 0 ? " /Prev " + (racine + i) + " 0 R" : "") + (i < nSig - 1 ? " /Next " + (racine + 2 + i) + " 0 R" : "")
                      + " /Dest [" + numPage[Math.Min(_signets[i].Key, numPage.Count - 1)] + " 0 R /Fit] >>\nendobj\n");
                }
                cur = racine + 1 + nSig;
            }
            long xref = ms.Position; int total = cur;
            e("xref\n0 " + total + "\n0000000000 65535 f \n");
            foreach (long o in offs) e(o.ToString("0000000000") + " 00000 n \n");
            e("trailer\n<< /Size " + total + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            return ms.ToArray();
        }
    }
}
