using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DirectBim
{
    /// <summary>Export IFC4 (ISO 10303-21, schéma IFC4) : projet, site, bâtiment, niveaux, éléments en volumes extrudés (boîte de chaque objet ; la géométrie
    /// maillée importée n'est pas encore exportée, seulement son emprise) et leurs paramètres en jeu de propriétés « DirectBIM ».
    /// Classes : Murs → IfcWall, Sols → IfcSlab, Chemins de câbles → IfcCableCarrierSegment, Appareils d'éclairage → IfcLightFixture,
    /// Équipements électriques → IfcElectricDistributionBoard, circuits → IfcDistributionCircuit (IfcRelAssignsToGroup vers leurs appareils et leur tableau), le reste → IfcBuildingElementProxy.</summary>
    public static class Ifc
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string R(double v) { string s = v.ToString("0.#####", Inv); if (s == "-0") s = "0"; return s.Contains('.') ? s : s + "."; }

        /// <summary>Chaîne STEP : apostrophes doublées, caractères non ASCII en \X2\…\X0\.</summary>
        static string T(string s)
        {
            if (s == null) return "$";
            var sb = new StringBuilder("'"); var u = new StringBuilder();
            Action vide = () => { if (u.Length > 0) { sb.Append("\\X2\\").Append(u).Append("\\X0\\"); u.Clear(); } };
            foreach (char c in s)
            {
                if (c < 32 || c > 126) { u.Append(((int)c).ToString("X4")); continue; }
                vide(); if (c == '\'') sb.Append("''"); else if (c == '\\') sb.Append("\\\\"); else sb.Append(c);
            }
            vide(); return sb.Append('\'').ToString();
        }

        /// <summary>Couleur « #RRGGBB » → composantes 0..1 ; faux si le texte n'est pas une couleur hexadécimale à six chiffres.</summary>
        internal static bool CouleurRgb(string c, out double r, out double g, out double b)
        {
            r = g = b = 0; if (c == null) return false; c = c.Trim();
            if (c.Length != 7 || c[0] != '#') return false;
            int v; if (!int.TryParse(c.Substring(1), System.Globalization.NumberStyles.HexNumber, Inv, out v)) return false;
            r = ((v >> 16) & 255) / 255.0; g = ((v >> 8) & 255) / 255.0; b = (v & 255) / 255.0; return true;
        }

        static string Guid22()
        {
            const string a = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";
            var b = Guid.NewGuid().ToByteArray(); var n = new System.Numerics.BigInteger(b.Concat(new byte[] { 0 }).ToArray());
            var sb = new StringBuilder();
            for (int i = 0; i < 22; i++) { sb.Insert(0, a[(int)(n % 64)]); n /= 64; }
            if (sb[0] > '3') sb[0] = '3';
            return sb.ToString();
        }

        static string Classe(Objet o)
        {
            string c; o.Params.TryGetValue("Catégorie", out c); c = c ?? "";
            if (c == "Murs") return "IFCWALL";
            if (c == "Sols") return "IFCSLAB";
            if (c == "Plafonds") return "IFCCOVERING";   // IFC4 : IfcCovering, PredefinedType CEILING
            if (c == "Toits") return "IFCROOF";          // IFC4 : IfcRoof, PredefinedType FLAT_ROOF (toit plat de départ)
            if (c == "Ossature") return "IFCBEAM";      // IFC4 : IfcBeam, PredefinedType BEAM
            if (c == "Garde-corps") return "IFCRAILING";   // IFC4 : IfcRailing, PredefinedType GUARDRAIL
            if (c == "Escaliers") return "IFCSTAIRFLIGHT";   // IFC4 : volée d'escalier (exportée en un seul élément par escalier)
            if (c == "Fondations") return "IFCFOOTING";   // IFC4 : IfcFooting, PredefinedType PAD_FOOTING
            if (c == "Poteaux") return "IFCCOLUMN";      // IFC4 : IfcColumn, PredefinedType COLUMN
            if (c == "Chemins de câbles") return "IFCCABLECARRIERSEGMENT";
            if (c == "Raccords de chemins de câbles") return "IFCCABLECARRIERFITTING";
            if (c == "Fils") return "IFCCABLESEGMENT";   // IFC4 : IfcCableSegment, PredefinedType CABLESEGMENT (énumération de ma connaissance, page buildingSMART non lue)
            if (c == "Conduits") return "IFCCABLECARRIERSEGMENT";   // IFC4 : un conduit est un IfcCableCarrierSegment de type CONDUITSEGMENT
            if (c == "Appareils d'éclairage") return "IFCLIGHTFIXTURE";
            if (c == "Équipements électriques") return "IFCELECTRICDISTRIBUTIONBOARD";
            if (c == "Appareillage") { string fa; o.Params.TryGetValue("Famille", out fa); return (fa ?? "").StartsWith("Interrupteur") ? "IFCSWITCHINGDEVICE" : "IFCOUTLET"; }   // IFC4 : prise = IfcOutlet (POWEROUTLET), interrupteur = IfcSwitchingDevice (TOGGLESWITCH)
            if (c == "Portes") return "IFCDOOR";
            if (c == "Fenêtres") return "IFCWINDOW";
            return "IFCBUILDINGELEMENTPROXY";
        }

        public static string Exporter(Projet p, string nomProjet)
        {
            var sb = new StringBuilder(); int n = 0;
            Func<string, int> e = s => { n++; sb.Append('#').Append(n).Append('=').Append(s).Append(";\n"); return n; };
            Func<int, string> ref_ = i => "#" + i;

            int pt0 = e("IFCCARTESIANPOINT((0.,0.,0.))"), dz = e("IFCDIRECTION((0.,0.,1.))"), dx = e("IFCDIRECTION((1.,0.,0.))");
            int ax0 = e("IFCAXIS2PLACEMENT3D(" + ref_(pt0) + "," + ref_(dz) + "," + ref_(dx) + ")");
            int ctx = e("IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.E-05," + ref_(ax0) + ",$)");
            int sub = e("IFCGEOMETRICREPRESENTATIONSUBCONTEXT('Body','Model',*,*,*,*," + ref_(ctx) + ",$,.MODEL_VIEW.,$)");
            int uL = e("IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.)"), uA = e("IFCSIUNIT(*,.AREAUNIT.,$,.SQUARE_METRE.)"), uV = e("IFCSIUNIT(*,.VOLUMEUNIT.,$,.CUBIC_METRE.)"), uP = e("IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.)");
            int unites = e("IFCUNITASSIGNMENT((" + string.Join(",", new[] { uL, uA, uV, uP }.Select(ref_)) + "))");
            int proj = e("IFCPROJECT('" + Guid22() + "',$," + T(nomProjet) + ",$,$,$,$,(" + ref_(ctx) + ")," + ref_(unites) + ")");
            int plSite = e("IFCLOCALPLACEMENT($," + ref_(ax0) + ")");
            int site = e("IFCSITE('" + Guid22() + "',$,'Site',$,$," + ref_(plSite) + ",$,$,.ELEMENT.,$,$,$,$,$)");
            int plBat = e("IFCLOCALPLACEMENT(" + ref_(plSite) + "," + ref_(ax0) + ")");
            int bat = e("IFCBUILDING('" + Guid22() + "',$," + T(nomProjet) + ",$,$," + ref_(plBat) + ",$,$,.ELEMENT.,$,$,$)");
            var rel = new List<string>();
            rel.Add("IFCRELAGGREGATES('" + Guid22() + "',$,$,$," + ref_(proj) + ",(" + ref_(site) + "))");
            rel.Add("IFCRELAGGREGATES('" + Guid22() + "',$,$,$," + ref_(site) + ",(" + ref_(bat) + "))");

            // niveaux : élévation = Z du niveau si renseigné, sinon 0
            var niveaux = p.Items.Where(i => i.Genre == "niveau").ToList();
            var parNiveau = p.Objets.GroupBy(o => o.Params.ContainsKey("Niveau") ? o.Params["Niveau"] : "").ToList();
            var storeys = new Dictionary<string, int>(); var contenu = new Dictionary<string, List<int>>();
            Func<string, int> storey = nom =>
            {
                int s; if (storeys.TryGetValue(nom, out s)) return s;
                double elev = 0; var it = niveaux.FirstOrDefault(x => x.Nom == nom);
                if (it != null) { double.TryParse((it.Valeur("Altitude (m)", "0") ?? "0").Replace(',', '.'), NumberStyles.Float, Inv, out elev); }
                int pt = e("IFCCARTESIANPOINT((0.,0.," + R(elev) + "))"), ax = e("IFCAXIS2PLACEMENT3D(" + ref_(pt) + ",$,$)");
                int pl = e("IFCLOCALPLACEMENT(" + ref_(plBat) + "," + ref_(ax) + ")");
                s = e("IFCBUILDINGSTOREY('" + Guid22() + "',$," + T(nom.Length > 0 ? nom : "Sans niveau") + ",$,$," + ref_(pl) + ",$,$,.ELEMENT.," + R(elev) + ")");
                storeys[nom] = s; contenu[nom] = new List<int>(); return s;
            };

            int compte = 0; var elemDe = new Dictionary<string, int>(); var ouvertures = new List<Tuple<string, int, int>>();
            var espaces = new Dictionary<string, List<int>>();
            var materiaux = new Dictionary<string, List<int>>();   // nom du matériau -> occurrences
            var typesIfc = new Dictionary<string, List<int>>();   // « classe|nom du type » -> occurrences
            var escaliers = new Dictionary<string, List<Objet>>();   // « Escalier » (identifiant) -> marches
            var quadrillages = new List<Objet>();   // lignes de quadrillage → IfcGrid
            var stylesCouleur = new Dictionary<string, int>();   // « #RRGGBB » -> IfcSurfaceStyle
            foreach (Objet o in p.Objets)
            {
                string niv = o.Params.ContainsKey("Niveau") ? o.Params["Niveau"] : "";
                storey(niv);
                if (o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces")
                {
                    // pièce → IfcSpace : contour du plan extrudé sur la hauteur sous plafond (2,70 m de départ)
                    var pts = new List<double[]>();
                    if (o.Params.ContainsKey("Contour"))
                        foreach (string c in o.Params["Contour"].Split(';')) { var xy = c.Split(','); double a, b; if (xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, Inv, out a) && double.TryParse(xy[1], NumberStyles.Float, Inv, out b)) pts.Add(new[] { a, b }); }
                    if (pts.Count < 3) continue;
                    double hPiece = Fenetre.HauteurPiece(p, o); if (hPiece <= 0) hPiece = 2.7;   // limites de la pièce (Pieces.cs)
                    int poly = e("IFCPOLYLINE((" + string.Join(",", pts.Concat(new[] { pts[0] }).Select(q => ref_(e("IFCCARTESIANPOINT((" + R(q[0]) + "," + R(q[1]) + "))")))) + "))");
                    int profS = e("IFCARBITRARYCLOSEDPROFILEDEF(.AREA.,$," + ref_(poly) + ")");
                    int solS = e("IFCEXTRUDEDAREASOLID(" + ref_(profS) + "," + ref_(ax0) + "," + ref_(dz) + "," + R(hPiece) + ")");
                    int repS = e("IFCSHAPEREPRESENTATION(" + ref_(sub) + ",'Body','SweptSolid',(" + ref_(solS) + "))");
                    int pdsS = e("IFCPRODUCTDEFINITIONSHAPE($,$,(" + ref_(repS) + "))");
                    int ptS = e("IFCCARTESIANPOINT((0.,0.," + R(o.Z + Fenetre.DecalageBasePiece(o)) + "))"), axS = e("IFCAXIS2PLACEMENT3D(" + ref_(ptS) + ",$,$)");
                    int plS = e("IFCLOCALPLACEMENT(" + ref_(plBat) + "," + ref_(axS) + ")");
                    string numS = o.Params.ContainsKey("Numéro") ? o.Params["Numéro"] : "";
                    int sp = e("IFCSPACE('" + Guid22() + "',$," + T(numS) + ",$,$," + ref_(plS) + "," + ref_(pdsS) + "," + T(o.Nom) + ",.ELEMENT.,.INTERNAL.,$)");
                    List<int> ls; if (!espaces.TryGetValue(niv, out ls)) espaces[niv] = ls = new List<int>(); ls.Add(sp); compte++;
                    {   // quantités de base IFC4 d'une pièce (Qto_SpaceBaseQuantities) : surface du contour (formule du lacet), périmètre, hauteur, volume
                        double aire = 0, perim = 0;
                        for (int i = 0; i < pts.Count; i++) { var u = pts[i]; var w = pts[(i + 1) % pts.Count]; aire += u[0] * w[1] - w[0] * u[1]; perim += Math.Sqrt((w[0] - u[0]) * (w[0] - u[0]) + (w[1] - u[1]) * (w[1] - u[1])); }
                        aire = Math.Abs(aire) / 2;
                        var qsS = new List<int>();
                        Action<string, string, double> qS = (nom, typ, v) => qsS.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                        qS("Height", "IFCQUANTITYLENGTH", hPiece); qS("GrossPerimeter", "IFCQUANTITYLENGTH", perim);
                        qS("GrossFloorArea", "IFCQUANTITYAREA", aire); qS("NetFloorArea", "IFCQUANTITYAREA", aire);
                        qS("GrossVolume", "IFCQUANTITYVOLUME", aire * hPiece); qS("NetVolume", "IFCQUANTITYVOLUME", aire * hPiece);
                        int eqS = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_SpaceBaseQuantities") + ",$,$,(" + string.Join(",", qsS.Select(ref_)) + "))");
                        rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sp) + ")," + ref_(eqS) + ")");
                        // jeu standard IFC4 Pset_SpaceCommon : Reference (numéro), Category (département), IsExternal, surfaces prévues = surface du contour
                        var pcS = new List<int>();
                        if (numS != "") pcS.Add(e("IFCPROPERTYSINGLEVALUE('Reference',$,IFCIDENTIFIER(" + T(numS) + "),$)"));
                        string depS = o.Params.ContainsKey("Département") ? o.Params["Département"] : "";
                        if (depS != "") pcS.Add(e("IFCPROPERTYSINGLEVALUE('Category',$,IFCLABEL(" + T(depS) + "),$)"));
                        pcS.Add(e("IFCPROPERTYSINGLEVALUE('IsExternal',$,IFCBOOLEAN(.F.),$)"));
                        pcS.Add(e("IFCPROPERTYSINGLEVALUE('GrossPlannedArea',$,IFCAREAMEASURE(" + R(aire) + "),$)"));
                        pcS.Add(e("IFCPROPERTYSINGLEVALUE('NetPlannedArea',$,IFCAREAMEASURE(" + R(aire) + "),$)"));
                        int psS = e("IFCPROPERTYSET('" + Guid22() + "',$," + T("Pset_SpaceCommon") + ",$,(" + string.Join(",", pcS.Select(ref_)) + "))");
                        rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sp) + ")," + ref_(psS) + ")");
                        // finitions : Pset_SpaceCoveringRequirements (IFC4, de ma connaissance du schéma buildingSMART, page non relue) : FloorCovering / WallCovering / CeilingCovering / SkirtingBoard (IfcLabel) ;
                        // occupation : Pset_SpaceOccupancyRequirements.OccupancyType (IfcLabel). Paramètres de pièce : « Finition du sol / des murs / du plafond », « Plinthe », « Occupation » ; absents = propriété non écrite
                        Action<string, string[][]> psPiece = (nomPs, paires) =>
                        {
                            var pl = new List<int>();
                            foreach (var pr in paires) { string v; if (o.Params.TryGetValue(pr[0], out v) && !string.IsNullOrEmpty(v)) pl.Add(e("IFCPROPERTYSINGLEVALUE('" + pr[1] + "',$,IFCLABEL(" + T(v) + "),$)")); }
                            if (pl.Count == 0) return;
                            int psX = e("IFCPROPERTYSET('" + Guid22() + "',$," + T(nomPs) + ",$,(" + string.Join(",", pl.Select(ref_)) + "))");
                            rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sp) + ")," + ref_(psX) + ")");
                        };
                        psPiece("Pset_SpaceCoveringRequirements", new[] { new[] { "Finition du sol", "FloorCovering" }, new[] { "Finition des murs", "WallCovering" }, new[] { "Finition du plafond", "CeilingCovering" }, new[] { "Plinthe", "SkirtingBoard" } });
                        psPiece("Pset_SpaceOccupancyRequirements", new[] { new[] { "Occupation", "OccupancyType" } });
                    }
                    var propsS = new List<int>();
                    foreach (var kv in o.Params.Where(k => k.Key != "Niveau" && k.Key != "Contour" && !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key))
                        propsS.Add(e("IFCPROPERTYSINGLEVALUE(" + T(kv.Key) + ",$,IFCTEXT(" + T(kv.Value) + "),$)"));
                    if (propsS.Count > 0) { int psS = e("IFCPROPERTYSET('" + Guid22() + "',$,'DirectBIM',$,(" + string.Join(",", propsS.Select(ref_)) + "))"); rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sp) + ")," + ref_(psS) + ")"); }
                    continue;
                }
                double ox, oy, oz, lx, ly, lz, ang; bool axe3d = false; double[] dAxe = null, dRef = null;
                string catO; o.Params.TryGetValue("Catégorie", out catO);
                if (o.EstCdc && catO == "Quadrillages")
                {   // quadrillage : exporté plus bas en IfcGrid (axes nommés), pas en volume
                    if (Math.Abs(o.X2 - o.X) + Math.Abs(o.Y2 - o.Y) > 1e-6) quadrillages.Add(o);
                    continue;
                }
                if (o.EstCdc && catO == "Escaliers")
                {   // marches d'un même escalier : regroupées plus bas en un seul IfcStairFlight
                    string idE; o.Params.TryGetValue("Escalier", out idE); idE = string.IsNullOrEmpty(idE) ? o.Id : idE;
                    List<Objet> lE; if (!escaliers.TryGetValue(idE, out lE)) escaliers[idE] = lE = new List<Objet>(); lE.Add(o);
                    continue;
                }
                if (o.EstCdc && (catO == "Chemins de câbles" || catO == "Conduits" || catO == "Ossature" || catO == "Fils"))
                {
                    // chemin de câbles : profil largeur x hauteur extrudé le long de l'axe réel (horizontal, incliné ou vertical)
                    double ddx = o.X2 - o.X, ddy = o.Y2 - o.Y, ddz = o.Z2 - o.Z, len3 = Math.Sqrt(ddx * ddx + ddy * ddy + ddz * ddz), len2 = Math.Sqrt(ddx * ddx + ddy * ddy);
                    if (len3 < 1e-6) continue;
                    axe3d = true; dAxe = new[] { ddx / len3, ddy / len3, ddz / len3 };
                    dRef = len2 < 1e-6 ? new[] { 0.0, 1.0, 0.0 } : new[] { -ddy / len2, ddx / len2, 0.0 };
                    ox = o.X; oy = o.Y; oz = o.Z; lx = o.Largeur; ly = o.Hauteur; lz = len3; ang = 0;
                }
                else if (o.EstCdc)
                {
                    double ddx = o.X2 - o.X, ddy = o.Y2 - o.Y, ddz = o.Z2 - o.Z, len = Math.Sqrt(ddx * ddx + ddy * ddy);
                    if (len < 1e-6) continue;
                    ox = (o.X + o.X2) / 2; oy = (o.Y + o.Y2) / 2; oz = (o.Z + o.Z2) / 2 - o.Hauteur / 2; lx = len; ly = o.Largeur; lz = o.Hauteur; ang = Math.Atan2(ddy, ddx);
                }
                else { ox = o.X; oy = o.Y; oz = o.Z; lx = o.LX; ly = o.LY; lz = o.LZ; ang = o.Rot * Math.PI / 180; if (catO == "Fondations") oz -= o.LZ; /* dessus de la semelle au plan de travail */ }
                if (lx <= 0 || ly <= 0 || lz <= 0) continue;
                int pr0 = e("IFCCARTESIANPOINT((0.,0.))"), pdir = e("IFCDIRECTION((1.,0.))");
                int pax = e("IFCAXIS2PLACEMENT2D(" + ref_(pr0) + "," + ref_(pdir) + ")");
                int prof = catO == "Conduits" || catO == "Fils" ? e("IFCCIRCLEPROFILEDEF(.AREA.,$," + ref_(pax) + "," + R(lx / 2) + ")") : e("IFCRECTANGLEPROFILEDEF(.AREA.,$," + ref_(pax) + "," + R(lx) + "," + R(ly) + ")");
                int sol = e("IFCEXTRUDEDAREASOLID(" + ref_(prof) + "," + ref_(ax0) + "," + ref_(dz) + "," + R(lz) + ")");
                {   // couleur de l'objet : IfcStyledItem sur le volume → IfcSurfaceStyle (un style par couleur distincte) avec IfcSurfaceStyleRendering (IFC4)
                    double cr, cg, cb;
                    if (CouleurRgb(o.Couleur, out cr, out cg, out cb))
                    {
                        string kc = o.Couleur.Trim().ToUpperInvariant(); int st;
                        if (!stylesCouleur.TryGetValue(kc, out st))
                        {
                            int rgb = e("IFCCOLOURRGB($," + R(cr) + "," + R(cg) + "," + R(cb) + ")");
                            int rd = e("IFCSURFACESTYLERENDERING(" + ref_(rgb) + ",$,$,$,$,$,$,$,.NOTDEFINED.)");
                            st = e("IFCSURFACESTYLE(" + T(kc) + ",.BOTH.,(" + ref_(rd) + "))"); stylesCouleur[kc] = st;
                        }
                        e("IFCSTYLEDITEM(" + ref_(sol) + ",(" + ref_(st) + "),$)");
                    }
                }
                int rep = e("IFCSHAPEREPRESENTATION(" + ref_(sub) + ",'Body','SweptSolid',(" + ref_(sol) + "))");
                int pds = e("IFCPRODUCTDEFINITIONSHAPE($,$,(" + ref_(rep) + "))");
                int ptp = e("IFCCARTESIANPOINT((" + R(ox) + "," + R(oy) + "," + R(oz) + "))"), dref = axe3d ? e("IFCDIRECTION((" + R(dRef[0]) + "," + R(dRef[1]) + "," + R(dRef[2]) + "))") : e("IFCDIRECTION((" + R(Math.Cos(ang)) + "," + R(Math.Sin(ang)) + ",0.))");
                int dzP = axe3d ? e("IFCDIRECTION((" + R(dAxe[0]) + "," + R(dAxe[1]) + "," + R(dAxe[2]) + "))") : dz;
                int axp = e("IFCAXIS2PLACEMENT3D(" + ref_(ptp) + "," + ref_(dzP) + "," + ref_(dref) + ")");
                int plo = e("IFCLOCALPLACEMENT(" + ref_(plBat) + "," + ref_(axp) + ")");
                string cl = Classe(o);
                string pred = cl == "IFCWALL" || cl == "IFCSLAB" || cl == "IFCCABLECARRIERSEGMENT" || cl == "IFCDUCTSEGMENT" || cl == "IFCLIGHTFIXTURE" || cl == "IFCELECTRICDISTRIBUTIONBOARD" ? ",$" : ",$";
                if (cl == "IFCCABLECARRIERSEGMENT") pred = o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Conduits" ? ",.CONDUITSEGMENT." : o.Params.ContainsKey("Famille") && o.Params["Famille"].Contains("échelle") ? ",.CABLELADDERSEGMENT." : ",.NOTDEFINED.";
                if (cl == "IFCCABLESEGMENT") pred = ",.CABLESEGMENT.";
                if (cl == "IFCSLAB") pred = ",.FLOOR.";
                if (cl == "IFCCOVERING") pred = ",.CEILING.";
                if (cl == "IFCROOF") pred = ",.FLAT_ROOF.";
                if (cl == "IFCCOLUMN") pred = ",.COLUMN.";
                if (cl == "IFCBEAM") pred = ",.BEAM.";
                if (cl == "IFCRAILING") pred = ",.GUARDRAIL.";
                if (cl == "IFCFOOTING") pred = ",.PAD_FOOTING.";
                if (cl == "IFCOUTLET") pred = ",.POWEROUTLET.";
                if (cl == "IFCELECTRICDISTRIBUTIONBOARD") pred = ",.DISTRIBUTIONBOARD.";   // IFC4 : IfcElectricDistributionBoardTypeEnum (énumération de ma connaissance, page buildingSMART non lisible)
                if (cl == "IFCSWITCHINGDEVICE") pred = ",.TOGGLESWITCH.";
                if (cl == "IFCCABLECARRIERFITTING") { string fm = o.Params.ContainsKey("Famille") ? o.Params["Famille"] : ""; pred = fm.StartsWith("Coude") ? ",.BEND." : fm == "Té" ? ",.TEE." : fm == "Croix" ? ",.CROSS." : fm == "Transition" ? ",.TRANSITION." : ",.NOTDEFINED."; }
                string fin = cl == "IFCDOOR" ? "," + R(lz) + "," + R(lx) + ",.DOOR.,.NOTDEFINED.,$" : cl == "IFCWINDOW" ? "," + R(lz) + "," + R(lx) + ",.WINDOW.,.NOTDEFINED.,$" : pred;
                int el = e(cl + "('" + Guid22() + "',$," + T(o.Nom) + ",$,$," + ref_(plo) + "," + ref_(pds) + "," + T(o.Id) + fin + ")");
                contenu[niv].Add(el); compte++; elemDe[o.Id] = el;
                if (cl == "IFCWALL" || cl == "IFCSLAB" || cl == "IFCDOOR" || cl == "IFCWINDOW" || cl == "IFCCABLECARRIERSEGMENT")
                {
                    // type IFC : paramètre « Type » (murs, dalles) sinon « Famille » (portes, fenêtres) ; un IfcXxxType par nom, relié par IfcRelDefinesByType
                    string nomT; if (!o.Params.TryGetValue("Type", out nomT) || string.IsNullOrWhiteSpace(nomT)) o.Params.TryGetValue("Famille", out nomT);
                    if (!string.IsNullOrWhiteSpace(nomT)) { var cle = cl + "|" + nomT; List<int> lt; if (!typesIfc.TryGetValue(cle, out lt)) typesIfc[cle] = lt = new List<int>(); lt.Add(el); }
                }
                { string nomM; if (o.Params.TryGetValue("Matériau", out nomM) && !string.IsNullOrWhiteSpace(nomM)) { List<int> lm; if (!materiaux.TryGetValue(nomM, out lm)) materiaux[nomM] = lm = new List<int>(); lm.Add(el); } }
                if ((cl == "IFCDOOR" || cl == "IFCWINDOW") && o.Params.ContainsKey("Hôte"))
                {
                    // ouverture dans le mur hôte : même volume que l'ouvrage, un peu plus épais que le mur pour traverser
                    int profO = e("IFCRECTANGLEPROFILEDEF(.AREA.,$," + ref_(pax) + "," + R(lx) + "," + R(ly) + ")");
                    int solO = e("IFCEXTRUDEDAREASOLID(" + ref_(profO) + "," + ref_(ax0) + "," + ref_(dz) + "," + R(lz) + ")");
                    int repO = e("IFCSHAPEREPRESENTATION(" + ref_(sub) + ",'Body','SweptSolid',(" + ref_(solO) + "))");
                    int pdsO = e("IFCPRODUCTDEFINITIONSHAPE($,$,(" + ref_(repO) + "))");
                    int op = e("IFCOPENINGELEMENT('" + Guid22() + "',$," + T("Ouverture " + o.Nom) + ",$,$," + ref_(plo) + "," + ref_(pdsO) + ",$,.OPENING.)");
                    ouvertures.Add(Tuple.Create(o.Params["Hôte"], op, el));
                }
                if ((cl == "IFCWALL" || cl == "IFCSLAB") && !o.EstCdc)
                {
                    // quantités de base IFC4 (Qto_WallBaseQuantities / Qto_SlabBaseQuantities), calculées sur le volume exporté (boîte lx x ly x lz)
                    var qs = new List<int>();
                    Action<string, string, double> q = (nom, typ, v) => qs.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    if (cl == "IFCWALL")
                    {
                        q("Length", "IFCQUANTITYLENGTH", lx); q("Width", "IFCQUANTITYLENGTH", ly); q("Height", "IFCQUANTITYLENGTH", lz);
                        q("GrossFootprintArea", "IFCQUANTITYAREA", lx * ly); q("GrossSideArea", "IFCQUANTITYAREA", lx * lz); q("GrossVolume", "IFCQUANTITYVOLUME", lx * ly * lz);
                    }
                    else
                    {
                        q("Width", "IFCQUANTITYLENGTH", ly); q("Length", "IFCQUANTITYLENGTH", lx); q("Depth", "IFCQUANTITYLENGTH", lz); q("Perimeter", "IFCQUANTITYLENGTH", 2 * (lx + ly));
                        q("GrossArea", "IFCQUANTITYAREA", lx * ly); q("GrossVolume", "IFCQUANTITYVOLUME", lx * ly * lz);
                    }
                    int eq = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T(cl == "IFCWALL" ? "Qto_WallBaseQuantities" : "Qto_SlabBaseQuantities") + ",$,$,(" + string.Join(",", qs.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eq) + ")");
                }
                if (cl == "IFCDOOR" || cl == "IFCWINDOW")
                {
                    // quantités de base IFC4 (Qto_DoorBaseQuantities / Qto_WindowBaseQuantities, de ma connaissance du schéma : Width, Height, Area) : largeur lx, hauteur lz, surface de l'ouverture
                    var qd = new List<int>();
                    Action<string, string, double> qo = (nom, typ, v) => qd.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    qo("Width", "IFCQUANTITYLENGTH", lx); qo("Height", "IFCQUANTITYLENGTH", lz); qo("Area", "IFCQUANTITYAREA", lx * lz);
                    int eqD = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T(cl == "IFCDOOR" ? "Qto_DoorBaseQuantities" : "Qto_WindowBaseQuantities") + ",$,$,(" + string.Join(",", qd.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqD) + ")");
                }
                if ((cl == "IFCBEAM" && axe3d) || (cl == "IFCCOLUMN" && !o.EstCdc))
                {
                    // quantités de base IFC4 (Qto_BeamBaseQuantities / Qto_ColumnBaseQuantities) sur le prisme exporté : section lx x ly, longueur lz
                    // (poids Gross/NetWeight non écrits : pas de masse volumique dans le modèle)
                    var qb = new List<int>();
                    Action<string, string, double> qq = (nom, typ, v) => qb.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    double secB = lx * ly, lat = 2 * (lx + ly) * lz;
                    qq("Length", "IFCQUANTITYLENGTH", lz); qq("CrossSectionArea", "IFCQUANTITYAREA", secB);
                    qq("OuterSurfaceArea", "IFCQUANTITYAREA", lat); qq("GrossSurfaceArea", "IFCQUANTITYAREA", lat + 2 * secB); qq("NetSurfaceArea", "IFCQUANTITYAREA", lat + 2 * secB);
                    qq("GrossVolume", "IFCQUANTITYVOLUME", secB * lz); qq("NetVolume", "IFCQUANTITYVOLUME", secB * lz);
                    int eqB = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T(cl == "IFCBEAM" ? "Qto_BeamBaseQuantities" : "Qto_ColumnBaseQuantities") + ",$,$,(" + string.Join(",", qb.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqB) + ")");
                }
                if (cl == "IFCCOVERING")
                {
                    // quantités de base IFC4 d'un plafond (Qto_CoveringBaseQuantities : Width, GrossArea, NetArea ; page buildingSMART NON lue = SUPPOSITION) :
                    // Width = épaisseur lz, GrossArea = NetArea = emprise lx x ly (aucune déduction)
                    var qc = new List<int>();
                    Action<string, string, double> qqc = (nom, typ, v) => qc.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    qqc("Width", "IFCQUANTITYLENGTH", lz); qqc("GrossArea", "IFCQUANTITYAREA", lx * ly); qqc("NetArea", "IFCQUANTITYAREA", lx * ly);
                    int eqC = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_CoveringBaseQuantities") + ",$,$,(" + string.Join(",", qc.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqC) + ")");
                }
                if (cl == "IFCROOF")
                {
                    // quantités de base IFC4 d'un toit (Qto_RoofBaseQuantities, page buildingSMART lue : GrossArea, NetArea, ProjectedArea, toutes en IfcQuantityArea) :
                    // toit plat de départ, sans ouverture : les trois valent l'emprise lx x ly
                    var qr = new List<int>();
                    Action<string, double> qqr = (nom, v) => qr.Add(e("IFCQUANTITYAREA(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    qqr("GrossArea", lx * ly); qqr("NetArea", lx * ly); qqr("ProjectedArea", lx * ly);
                    int eqR = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_RoofBaseQuantities") + ",$,$,(" + string.Join(",", qr.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqR) + ")");
                }
                if (cl == "IFCCABLESEGMENT")
                {
                    // quantités de base d'un fil (Qto_CableSegmentBaseQuantities, page buildingSMART IFC 4.3 lue : Length = longueur sur l'axe, CrossSectionArea = section, OuterSurfaceArea = périmètre x longueur sans les bouts ;
                    // GrossWeight non écrit : pas de masse linéique dans le modèle). Section ronde de diamètre lx, longueur lz.
                    var qw = new List<int> { e("IFCQUANTITYLENGTH(" + T("Length") + ",$,$," + R(lz) + ",$)"), e("IFCQUANTITYAREA(" + T("CrossSectionArea") + ",$,$," + R(Math.PI * lx * lx / 4) + ",$)"),
                        e("IFCQUANTITYAREA(" + T("OuterSurfaceArea") + ",$,$," + R(Math.PI * lx * lz) + ",$)") };
                    int eqW = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_CableSegmentBaseQuantities") + ",$,$,(" + string.Join(",", qw.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqW) + ")");
                }
                if (cl == "IFCCABLECARRIERSEGMENT" && catO == "Conduits")
                {
                    // conduit : Qto_ConduitSegmentBaseQuantities (page buildingSMART IFC 4.3 « IfcCableCarrierSegment » lue : InnerDiameter, OuterDiameter ; pas de « Length » dans ce jeu, corrigé).
                    // OuterDiameter = diamètre du conduit (lx, section ronde) ; InnerDiameter non écrit : pas d'épaisseur de paroi dans le modèle. SUPPOSITION : type IfcQuantityLength (page du jeu non lue).
                    int qOd = e("IFCQUANTITYLENGTH(" + T("OuterDiameter") + ",$,$," + R(lx) + ",$)");
                    int eqL = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_ConduitSegmentBaseQuantities") + ",$,$,(" + ref_(qOd) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqL) + ")");
                }
                if (cl == "IFCCABLECARRIERSEGMENT" && catO != "Conduits")
                {
                    // chemin de câbles : Qto_CableCarrierSegmentBaseQuantities (page « IfcCableCarrierSegment » IFC 4.3 lue : GrossWeight, Length, CrossSectionArea, OuterSurfaceArea ; GrossWeight non écrit : pas de masse linéique).
                    // Length = longueur sur l'axe (lz), CrossSectionArea = largeur x hauteur (lx x ly). SUPPOSITIONS (page du jeu non lue) : types Length / Area, OuterSurfaceArea = périmètre x longueur sans les bouts (comme le jeu des fils).
                    var qk = new List<int> { e("IFCQUANTITYLENGTH(" + T("Length") + ",$,$," + R(lz) + ",$)"), e("IFCQUANTITYAREA(" + T("CrossSectionArea") + ",$,$," + R(lx * ly) + ",$)"),
                        e("IFCQUANTITYAREA(" + T("OuterSurfaceArea") + ",$,$," + R(2 * (lx + ly) * lz) + ",$)") };
                    int eqK = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_CableCarrierSegmentBaseQuantities") + ",$,$,(" + string.Join(",", qk.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqK) + ")");
                }
                if (cl == "IFCRAILING")
                {
                    // quantités de base IFC4 d'un garde-corps (Qto_RailingBaseQuantities : Length, IfcQuantityLength) ; page buildingSMART NON lisible ici = SUPPOSITION (nom et liste de ma connaissance)
                    // Length = longueur du segment mesurée sur son axe (lx dans le plan, lz si l'axe est 3D)
                    var qg = new List<int> { e("IFCQUANTITYLENGTH(" + T("Length") + ",$,$," + R(axe3d ? lz : lx) + ",$)") };
                    int eqG = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_RailingBaseQuantities") + ",$,$,(" + string.Join(",", qg.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqG) + ")");
                }
                if (cl == "IFCFOOTING")
                {
                    // quantités de base IFC4 d'une semelle (Qto_FootingBaseQuantities, page buildingSMART lue : Length, Width, Height, CrossSectionArea, OuterSurfaceArea, GrossSurfaceArea, GrossVolume, NetVolume ;
                    // NetSurfaceArea absent de la liste, poids non écrits : pas de masse volumique). Choix : Length = lx, Width = ly, Height = lz ; section = emprise lx x ly (extrusion verticale)
                    var qf = new List<int>();
                    Action<string, string, double> qqf = (nom, typ, v) => qf.Add(e(typ + "(" + T(nom) + ",$,$," + R(v) + ",$)"));
                    double secF = lx * ly, latF = 2 * (lx + ly) * lz;
                    qqf("Length", "IFCQUANTITYLENGTH", lx); qqf("Width", "IFCQUANTITYLENGTH", ly); qqf("Height", "IFCQUANTITYLENGTH", lz);
                    qqf("CrossSectionArea", "IFCQUANTITYAREA", secF); qqf("OuterSurfaceArea", "IFCQUANTITYAREA", latF); qqf("GrossSurfaceArea", "IFCQUANTITYAREA", latF + 2 * secF);
                    qqf("GrossVolume", "IFCQUANTITYVOLUME", secF * lz); qqf("NetVolume", "IFCQUANTITYVOLUME", secF * lz);
                    int eqF = e("IFCELEMENTQUANTITY('" + Guid22() + "',$," + T("Qto_FootingBaseQuantities") + ",$,$,(" + string.Join(",", qf.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(eqF) + ")");
                }
                if (cl == "IFCWALL" || cl == "IFCSLAB" || cl == "IFCDOOR" || cl == "IFCWINDOW" || cl == "IFCBEAM" || cl == "IFCCOLUMN" || cl == "IFCRAILING" || cl == "IFCROOF" || cl == "IFCCOVERING")
                {
                    // jeu de propriétés standard IFC4 (Pset_WallCommon, Pset_SlabCommon, Pset_DoorCommon, Pset_WindowCommon, Pset_BeamCommon, Pset_ColumnCommon ; poutres et poteaux : propriétés Reference / IsExternal / LoadBearing / FireRating de ma connaissance du schéma, page buildingSMART non lue : SUPPOSITION) : Reference, IsExternal, LoadBearing (murs, dalles), FireRating
                    Func<string, string> pv = k => o.Params.ContainsKey(k) ? o.Params[k] : "";
                    Func<string, bool, int> pb = (nom, v) => e("IFCPROPERTYSINGLEVALUE(" + T(nom) + ",$,IFCBOOLEAN(" + (v ? ".T." : ".F.") + "),$)");
                    var pc = new List<int>();
                    if (pv("Type") != "") pc.Add(e("IFCPROPERTYSINGLEVALUE('Reference',$,IFCIDENTIFIER(" + T(pv("Type")) + "),$)"));
                    pc.Add(pb("IsExternal", pv("Fonction") == "Extérieur"));
                    if (cl == "IFCWALL" || cl == "IFCSLAB" || cl == "IFCBEAM" || cl == "IFCCOLUMN" || cl == "IFCROOF") pc.Add(pb("LoadBearing", pv("Porteur") == "Oui"));
                    if (cl == "IFCRAILING" && o.Hauteur > 0) pc.Add(e("IFCPROPERTYSINGLEVALUE('Height',$,IFCPOSITIVELENGTHMEASURE(" + R(o.Hauteur) + "),$)"));   // Pset_RailingCommon : Reference, Height, IsExternal (lu sur le miroir buildingSMART)
                    if (cl != "IFCRAILING" && pv("Résistance au feu") != "") pc.Add(e("IFCPROPERTYSINGLEVALUE('FireRating',$,IFCLABEL(" + T(pv("Résistance au feu")) + "),$)"));
                    string nomPset = cl == "IFCWALL" ? "Pset_WallCommon" : cl == "IFCSLAB" ? "Pset_SlabCommon" : cl == "IFCDOOR" ? "Pset_DoorCommon" : cl == "IFCBEAM" ? "Pset_BeamCommon" : cl == "IFCCOLUMN" ? "Pset_ColumnCommon" : cl == "IFCRAILING" ? "Pset_RailingCommon" : cl == "IFCROOF" ? "Pset_RoofCommon" : cl == "IFCCOVERING" ? "Pset_CoveringCommon" : "Pset_WindowCommon";
                    int psc = e("IFCPROPERTYSET('" + Guid22() + "',$," + T(nomPset) + ",$,(" + string.Join(",", pc.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(psc) + ")");
                }
                if (cl == "IFCLIGHTFIXTURE" || cl == "IFCOUTLET" || cl == "IFCSWITCHINGDEVICE" || cl == "IFCELECTRICDISTRIBUTIONBOARD")
                {
                    // Pset_ElectricalDeviceCommon (IFC4, de ma connaissance du schéma) : RatedVoltage (IfcElectricVoltageMeasure), NumberOfPoles (IfcInteger), posés par la connexion à un circuit
                    double tensV; int nbPol; var pe = new List<int>();
                    if (o.Params.ContainsKey("Tension (V)") && double.TryParse(o.Params["Tension (V)"], System.Globalization.NumberStyles.Float, Inv, out tensV) && tensV > 0) pe.Add(e("IFCPROPERTYSINGLEVALUE('RatedVoltage',$,IFCELECTRICVOLTAGEMEASURE(" + R(tensV) + "),$)"));
                    if (o.Params.ContainsKey("Nombre de pôles") && int.TryParse(o.Params["Nombre de pôles"], out nbPol) && nbPol > 0) pe.Add(e("IFCPROPERTYSINGLEVALUE('NumberOfPoles',$,IFCINTEGER(" + nbPol + "),$)"));
                    if (pe.Count > 0)
                    {
                        int pse = e("IFCPROPERTYSET('" + Guid22() + "',$,'Pset_ElectricalDeviceCommon',$,(" + string.Join(",", pe.Select(ref_)) + "))");
                        rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(pse) + ")");
                    }
                }
                var props = new List<int>();
                foreach (var kv in o.Params.Where(k => k.Key != "Niveau" && !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key))
                    props.Add(e("IFCPROPERTYSINGLEVALUE(" + T(kv.Key) + ",$,IFCTEXT(" + T(kv.Value) + "),$)"));
                if (props.Count > 0)
                {
                    int ps = e("IFCPROPERTYSET('" + Guid22() + "',$,'DirectBIM',$,(" + string.Join(",", props.Select(ref_)) + "))");
                    rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(el) + ")," + ref_(ps) + ")");
                }
            }
            foreach (var kvE in escaliers)
            {
                // un escalier droit = un IfcStairFlight (IFC4, de ma connaissance du schéma : NumberOfRisers, NumberOfTreads, RiserHeight, TreadLength, PredefinedType STRAIGHT) ;
                // chaque marche est un volume extrudé (bloc plein du niveau de départ au dessus de la marche), tous dans la même représentation
                var marches = kvE.Value.OrderBy(m => m.Params.ContainsKey("Marche") ? m.Params["Marche"].PadLeft(4, '0') : "").ToList(); Objet m0 = marches[0];
                Func<string, double> pd = k => { double v; string sv; return m0.Params.TryGetValue(k, out sv) && double.TryParse(sv.Replace(',', '.'), NumberStyles.Float, Inv, out v) ? v : 0; };
                var solides = new List<int>();
                foreach (Objet m in marches)
                {
                    double ddx = m.X2 - m.X, ddy = m.Y2 - m.Y, len = Math.Sqrt(ddx * ddx + ddy * ddy); if (len < 1e-6 || m.Hauteur <= 0 || m.Largeur <= 0) continue;
                    int pp = e("IFCAXIS2PLACEMENT2D(" + ref_(e("IFCCARTESIANPOINT((0.,0.))")) + "," + ref_(e("IFCDIRECTION((1.,0.))")) + ")");
                    int pf = e("IFCRECTANGLEPROFILEDEF(.AREA.,$," + ref_(pp) + "," + R(len) + "," + R(m.Largeur) + ")");
                    int pt3 = e("IFCCARTESIANPOINT((" + R((m.X + m.X2) / 2) + "," + R((m.Y + m.Y2) / 2) + "," + R((m.Z + m.Z2) / 2 - m.Hauteur / 2) + "))");
                    int ps3 = e("IFCAXIS2PLACEMENT3D(" + ref_(pt3) + "," + ref_(dz) + "," + ref_(e("IFCDIRECTION((" + R(ddx / len) + "," + R(ddy / len) + ",0.))")) + ")");
                    solides.Add(e("IFCEXTRUDEDAREASOLID(" + ref_(pf) + "," + ref_(ps3) + "," + ref_(dz) + "," + R(m.Hauteur) + ")"));
                }
                if (solides.Count == 0) continue;
                int repE = e("IFCSHAPEREPRESENTATION(" + ref_(sub) + ",'Body','SweptSolid',(" + string.Join(",", solides.Select(ref_)) + "))");
                int pdsE = e("IFCPRODUCTDEFINITIONSHAPE($,$,(" + ref_(repE) + "))");
                int plE = e("IFCLOCALPLACEMENT(" + ref_(plBat) + "," + ref_(ax0) + ")");
                // quantités de base IFC4 de la volée (Qto_StairFlightBaseQuantities, de ma connaissance du schéma : Length, GrossVolume, NetVolume ; page buildingSMART non lue = SUPPOSITION)
                // Length = distance horizontale entre les centres de la première et de la dernière marche + un giron ; volume = somme des blocs
                double volE = 0, lgE = 0; { var mA = marches[0]; var mZ = marches[marches.Count - 1]; double cdx = (mZ.X + mZ.X2) / 2 - (mA.X + mA.X2) / 2, cdy = (mZ.Y + mZ.Y2) / 2 - (mA.Y + mA.Y2) / 2; lgE = Math.Sqrt(cdx * cdx + cdy * cdy) + mA.Largeur; }
                foreach (Objet m in marches) { double ddx = m.X2 - m.X, ddy = m.Y2 - m.Y; volE += Math.Sqrt(ddx * ddx + ddy * ddy) * m.Largeur * m.Hauteur; }
                var qE = new List<int> { e("IFCQUANTITYLENGTH('Length',$,$," + R(lgE) + ",$)"), e("IFCQUANTITYVOLUME('GrossVolume',$,$," + R(volE) + ",$)"), e("IFCQUANTITYVOLUME('NetVolume',$,$," + R(volE) + ",$)") };
                int eqE = e("IFCELEMENTQUANTITY('" + Guid22() + "',$,'Qto_StairFlightBaseQuantities',$,$,(" + string.Join(",", qE.Select(ref_)) + "))");
                int elE = e("IFCSTAIRFLIGHT('" + Guid22() + "',$," + T("Escalier") + ",$,$," + ref_(plE) + "," + ref_(pdsE) + "," + T(kvE.Key) + "," + (int)Math.Round(pd("Nombre de contremarches")) + "," + (int)Math.Round(pd("Nombre de contremarches") - 1) + "," + R(pd("Hauteur de contremarche (m)")) + "," + R(pd("Giron (m)")) + ",.STRAIGHT.)");
                rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(elE) + ")," + ref_(eqE) + ")");
                string nivE = m0.Params.ContainsKey("Niveau") ? m0.Params["Niveau"] : ""; storey(nivE); contenu[nivE].Add(elE); compte++;
                var propsE = new List<int>();
                foreach (var kv in m0.Params.Where(k => k.Key != "Niveau" && k.Key != "Marche" && !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key))
                    propsE.Add(e("IFCPROPERTYSINGLEVALUE(" + T(kv.Key) + ",$,IFCTEXT(" + T(kv.Value) + "),$)"));
                if (propsE.Count > 0) { int psE = e("IFCPROPERTYSET('" + Guid22() + "',$,'DirectBIM',$,(" + string.Join(",", propsE.Select(ref_)) + "))"); rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(elE) + ")," + ref_(psE) + ")"); }
            }
            if (quadrillages.Count > 0)
            {
                // quadrillages → un IfcGrid (IFC4 : 10 attributs, UAxes / VAxes = listes d'IfcGridAxis(AxisTag, AxisCurve, SameSense)) ; courbe = IfcPolyline 2D dans le plan du bâtiment,
                // aussi donnée en représentation « FootPrint » (IfcGeometricCurveSet, vue en plan) pour que les visionneuses la dessinent.
                // Choix (aucune règle imposée par IFC) : lignes plus proches de l'axe Y → axes U (repères 1, 2, 3 le long de X), les autres → axes V (A, B, C).
                // Hauteur Z des lignes ignorée (le quadrillage est en plan).
                int subPlan = e("IFCGEOMETRICREPRESENTATIONSUBCONTEXT('FootPrint','Model',*,*,*,*," + ref_(ctx) + ",$,.PLAN_VIEW.,$)");
                var axU = new List<int>(); var axV = new List<int>(); var courbes = new List<int>();
                foreach (Objet q in quadrillages.OrderBy(x => x.Nom, StringComparer.Ordinal))
                {
                    int pa = e("IFCCARTESIANPOINT((" + R(q.X) + "," + R(q.Y) + "))"), pb = e("IFCCARTESIANPOINT((" + R(q.X2) + "," + R(q.Y2) + "))");
                    int pl2 = e("IFCPOLYLINE((" + ref_(pa) + "," + ref_(pb) + "))"); courbes.Add(pl2);
                    int ax = e("IFCGRIDAXIS(" + T(q.Nom) + "," + ref_(pl2) + ",.T.)");
                    if (Math.Abs(q.Y2 - q.Y) >= Math.Abs(q.X2 - q.X)) axU.Add(ax); else axV.Add(ax);
                }
                int cs = e("IFCGEOMETRICCURVESET((" + string.Join(",", courbes.Select(ref_)) + "))");
                int repG = e("IFCSHAPEREPRESENTATION(" + ref_(subPlan) + ",'FootPrint','GeometricCurveSet',(" + ref_(cs) + "))");
                int pdsG = e("IFCPRODUCTDEFINITIONSHAPE($,$,(" + ref_(repG) + "))");
                int plG = e("IFCLOCALPLACEMENT(" + ref_(plBat) + "," + ref_(ax0) + ")");
                Func<List<int>, string> liste = l => l.Count == 0 ? "$" : "(" + string.Join(",", l.Select(ref_)) + ")";
                int grille = e("IFCGRID('" + Guid22() + "',$," + T("Quadrillage") + ",$,$," + ref_(plG) + "," + ref_(pdsG) + "," + liste(axU) + "," + liste(axV) + ",$)");
                rel.Add("IFCRELCONTAINEDINSPATIALSTRUCTURE('" + Guid22() + "',$,$,$,(" + ref_(grille) + ")," + ref_(bat) + ")");
            }
            foreach (var ov in ouvertures)
            {
                int mur; if (!elemDe.TryGetValue(ov.Item1, out mur)) continue;
                rel.Add("IFCRELVOIDSELEMENT('" + Guid22() + "',$,$,$," + ref_(mur) + "," + ref_(ov.Item2) + ")");
                rel.Add("IFCRELFILLSELEMENT('" + Guid22() + "',$,$,$," + ref_(ov.Item2) + "," + ref_(ov.Item3) + ")");
            }
            foreach (var kv in typesIfc.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                // IFC4 : IfcCableCarrierSegmentType (10 attributs, PredefinedType : CABLELADDERSEGMENT, CONDUITSEGMENT…), IfcWallType / IfcSlabType (10 attributs, PredefinedType), IfcDoorType / IfcWindowType (13 attributs, avec OperationType / PartitioningType)
                int bar = kv.Key.IndexOf('|'); string cT = kv.Key.Substring(0, bar), nT = kv.Key.Substring(bar + 1), g = "'" + Guid22() + "',$," + T(nT) + ",$,$,$,$,$,$";
                string def = cT == "IFCCABLECARRIERSEGMENT" ? "IFCCABLECARRIERSEGMENTTYPE(" + g + (nT.StartsWith("Conduit") ? ",.CONDUITSEGMENT.)" : nT.Contains("échelle") ? ",.CABLELADDERSEGMENT.)" : ",.NOTDEFINED.)") :
                             cT == "IFCWALL" ? "IFCWALLTYPE(" + g + ",.STANDARD.)" : cT == "IFCSLAB" ? "IFCSLABTYPE(" + g + ",.FLOOR.)" :
                             cT == "IFCDOOR" ? "IFCDOORTYPE(" + g + ",.DOOR.,.NOTDEFINED.,.F.,$)" : "IFCWINDOWTYPE(" + g + ",.WINDOW.,.NOTDEFINED.,.F.,$)";
                int tp = e(def);
                rel.Add("IFCRELDEFINESBYTYPE('" + Guid22() + "',$,$,$,(" + string.Join(",", kv.Value.Select(ref_)) + ")," + ref_(tp) + ")");
            }
            foreach (var kv in materiaux.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                // IfcMaterial (nom) associé aux occurrences par IfcRelAssociatesMaterial
                int mat = e("IFCMATERIAL(" + T(kv.Key) + ",$,$)");
                rel.Add("IFCRELASSOCIATESMATERIAL('" + Guid22() + "',$,$,$,(" + string.Join(",", kv.Value.Select(ref_)) + ")," + ref_(mat) + ")");
            }
            foreach (var kv in espaces)
                rel.Add("IFCRELAGGREGATES('" + Guid22() + "',$,$,$," + ref_(storey(kv.Key)) + ",(" + string.Join(",", kv.Value.Select(ref_)) + "))");
            foreach (var kv in storeys)
            {
                rel.Add("IFCRELAGGREGATES('" + Guid22() + "',$,$,$," + ref_(bat) + ",(" + ref_(kv.Value) + "))");
                if (contenu[kv.Key].Count > 0) rel.Add("IFCRELCONTAINEDINSPATIALSTRUCTURE('" + Guid22() + "',$,$,$,(" + string.Join(",", contenu[kv.Key].Select(ref_)) + ")," + ref_(kv.Value) + ")");
            }
            // circuits électriques → IfcDistributionCircuit (IfcSystem) ; appareils du circuit et tableau reliés par IfcRelAssignsToGroup, système rattaché au bâtiment
            foreach (var ci in p.Items.Where(i => i.Genre == "circuit"))
            {
                var membres = p.Objets.Where(o => o.Params.ContainsKey("Circuit") && o.Params["Circuit"] == ci.Nom && elemDe.ContainsKey(o.Id)).Select(o => elemDe[o.Id]).ToList();
                string tab = ci.Valeur("Tableau", "");
                var bd = p.Objets.FirstOrDefault(o => o.Nom == tab && !o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Équipements électriques" && elemDe.ContainsKey(o.Id));
                if (bd != null) membres.Add(elemDe[bd.Id]);
                if (membres.Count == 0) continue;
                string typ = ci.Valeur("Type de système", ""), pre = typ == "Éclairage" ? ".LIGHTING." : typ == "Force" ? ".ELECTRICAL." : ".NOTDEFINED.";
                int sys = e("IFCDISTRIBUTIONCIRCUIT('" + Guid22() + "',$," + T(ci.Nom) + ",$,$,$," + pre + ")");
                rel.Add("IFCRELASSIGNSTOGROUP('" + Guid22() + "',$,$,$,(" + string.Join(",", membres.Select(ref_)) + "),$," + ref_(sys) + ")");
                rel.Add("IFCRELSERVICESBUILDINGS('" + Guid22() + "',$,$,$," + ref_(sys) + ",(" + ref_(bat) + "))");
                var pc = new List<int>();
                foreach (var kv in ci.Params.Where(k => !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key))
                    pc.Add(e("IFCPROPERTYSINGLEVALUE(" + T(kv.Key) + ",$,IFCTEXT(" + T(kv.Value) + "),$)"));
                {
                    // Pset_DistributionSystemTypeElectrical (schéma IFC 4.3, buildingSMART) : MaximumAllowedVoltageDrop (IfcElectricVoltageMeasure, ici 3 % de la tension = seuil du contrôle), NumberOfLiveConductors (IfcCountMeasure = pôles), Diversity (IfcPositiveRatioMeasure = facteur de demande / 100)
                    double uc, fd; int np; var pd = new List<int>();
                    if (double.TryParse(ci.Valeur("Tension (V)", ""), System.Globalization.NumberStyles.Float, Inv, out uc) && uc > 0) pd.Add(e("IFCPROPERTYSINGLEVALUE('MaximumAllowedVoltageDrop',$,IFCELECTRICVOLTAGEMEASURE(" + R(uc * 0.03) + "),$)"));
                    if (int.TryParse(ci.Valeur("Nombre de pôles", ""), out np) && np > 0) pd.Add(e("IFCPROPERTYSINGLEVALUE('NumberOfLiveConductors',$,IFCCOUNTMEASURE(" + R(np) + "),$)"));
                    if (double.TryParse(ci.Valeur("Facteur de demande (%)", ""), System.Globalization.NumberStyles.Float, Inv, out fd) && fd > 0) pd.Add(e("IFCPROPERTYSINGLEVALUE('Diversity',$,IFCPOSITIVERATIOMEASURE(" + R(fd / 100) + "),$)"));
                    if (pd.Count > 0) { int psD = e("IFCPROPERTYSET('" + Guid22() + "',$,'Pset_DistributionSystemTypeElectrical',$,(" + string.Join(",", pd.Select(ref_)) + "))"); rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sys) + ")," + ref_(psD) + ")"); }
                }
                if (pc.Count > 0) { int psC = e("IFCPROPERTYSET('" + Guid22() + "',$,'DirectBIM',$,(" + string.Join(",", pc.Select(ref_)) + "))"); rel.Add("IFCRELDEFINESBYPROPERTIES('" + Guid22() + "',$,$,$,(" + ref_(sys) + ")," + ref_(psC) + ")"); }
            }
            foreach (string r in rel) e(r);

            var tete = new StringBuilder();
            tete.Append("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');\n");
            tete.Append("FILE_NAME(" + T(nomProjet + ".ifc") + ",'" + DateTime.Now.ToString("s", Inv) + "',('DirectBIM'),('DirectBIM'),'DirectBIM','DirectBIM','');\nFILE_SCHEMA(('IFC4'));\nENDSEC;\nDATA;\n");
            return tete.ToString() + sb + "ENDSEC;\nEND-ISO-10303-21;\n";
        }
    }

    public partial class Fenetre
    {
        void ExporterIfc()
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "IFC (*.ifc)|*.ifc", FileName = _projet.Nom + ".ifc" };
            if (TestBoites.Dlg(d) != true) return;
            try { File.WriteAllText(d.FileName, Ifc.Exporter(_projet, _projet.Nom), new UTF8Encoding(false)); _etat.Text = "IFC exporté : " + d.FileName; }
            catch (Exception ex) { _etat.Text = "Export IFC impossible : " + ex.Message; }
        }
    }
}
