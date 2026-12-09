// Inventaire de Revit + scénario « nuage de révision » (pour DirectBIM).
// Deux boutons dans l'onglet « Enregistreur DirectBIM » :
//  - « Inventaire » : lit le projet ouvert et écrit Documents\DirectBIM-enregistrement\inventaire-*.json : catégories, types, paramètres
//    (nom, type de donnée, lecture seule, valeur d'un exemple), commandes de Revit (PostableCommand), vues, planches, révisions, styles de ligne, motifs.
//  - « Scénario nuage » : dans une COPIE de travail (transaction annulée à la fin), crée des nuages de révision (rectangle, hexagone,
//    cercle en 2 arcs, bande fine) et écrit scenario-nuage-*.json : courbes du croquis, arcs réellement générés, paramètres, + une image de la vue.
// À lancer sur un PETIT projet d'essai contenant au moins un plan. Ne modifie jamais le projet (tout est annulé).
// NON COMPILÉ : écrit sans les DLL Revit (pas de Revit sur le poste de Claude) ; corriger les erreurs d'API à la première compilation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace DirectBim.Enregistreur
{
    static class Sortie
    {
        public static string Dossier()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DirectBIM-enregistrement");
            Directory.CreateDirectory(d); return d;
        }
        public static string Ecrire(string prefixe, object o)
        {
            string f = Path.Combine(Dossier(), prefixe + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
            File.WriteAllText(f, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            return f;
        }
        public static List<object> Parametres(Element el)
        {
            var l = new List<object>();
            foreach (Parameter p in el.Parameters)
            {
                try
                {
                    var d = new Dictionary<string, object>();
                    d["nom"] = p.Definition?.Name;
                    d["stockage"] = p.StorageType.ToString();
                    d["lecture_seule"] = p.IsReadOnly;
                    d["partage"] = p.IsShared;
                    try { d["type_de_donnee"] = p.Definition.GetDataType()?.TypeId; } catch { }
                    d["valeur_exemple"] = p.HasValue ? p.AsValueString() ?? (p.StorageType == StorageType.String ? p.AsString() : p.StorageType == StorageType.Integer ? p.AsInteger().ToString() : p.StorageType == StorageType.Double ? p.AsDouble().ToString("R") : p.StorageType == StorageType.ElementId ? p.AsElementId().Value.ToString() : null) : null;
                    l.Add(d);
                }
                catch { }
            }
            return l;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class Inventaire : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                Document doc = data.Application.ActiveUIDocument.Document;
                var res = new Dictionary<string, object>();
                res["revit"] = new Dictionary<string, object> { { "version", data.Application.Application.VersionNumber }, { "nom", data.Application.Application.VersionName }, { "build", data.Application.Application.VersionBuild }, { "projet", doc.Title } };

                // commandes de Revit : tout ce que l'API sait lancer (c'est la vraie liste des fonctions à couvrir)
                res["commandes"] = Enum.GetNames(typeof(PostableCommand)).OrderBy(n => n).ToList();

                // catégories
                var cats = new List<object>();
                foreach (Category c in doc.Settings.Categories)
                {
                    var sous = new List<string>(); try { foreach (Category s in c.SubCategories) sous.Add(s.Name); } catch { }
                    cats.Add(new Dictionary<string, object> { { "nom", c.Name }, { "type", c.CategoryType.ToString() }, { "sous_categories", sous }, { "peut_avoir_parametres", c.AllowsBoundParameters } });
                }
                res["categories"] = cats;

                // types d'éléments, regroupés par catégorie, avec les paramètres d'un exemple par catégorie
                var types = new List<object>();
                foreach (var g in new FilteredElementCollector(doc).WhereElementIsElementType().ToElements().GroupBy(e => e.Category?.Name ?? "(sans catégorie)").OrderBy(g => g.Key))
                {
                    var premiers = g.Take(1).ToList();
                    types.Add(new Dictionary<string, object>
                    {
                        { "categorie", g.Key }, { "nombre_de_types", g.Count() },
                        { "types", g.Select(e => e.Name).Distinct().OrderBy(n => n).Take(200).ToList() },
                        { "parametres_de_type_exemple", premiers.Count > 0 ? Sortie.Parametres(premiers[0]) : new List<object>() }
                    });
                }
                res["types"] = types;

                // instances : une par catégorie (paramètres) + nombre
                var inst = new List<object>();
                foreach (var g in new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().GroupBy(e => e.Category?.Name ?? "(sans catégorie)").OrderBy(g => g.Key))
                    inst.Add(new Dictionary<string, object> { { "categorie", g.Key }, { "nombre", g.Count() }, { "parametres_exemple", Sortie.Parametres(g.First()) } });
                res["instances"] = inst;

                // vues : un exemple par type de vue
                var vues = new List<object>();
                foreach (var g in new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Where(v => !v.IsTemplate).GroupBy(v => v.ViewType.ToString()).OrderBy(g => g.Key))
                    vues.Add(new Dictionary<string, object> { { "type_de_vue", g.Key }, { "nombre", g.Count() }, { "parametres_exemple", Sortie.Parametres(g.First()) } });
                res["vues"] = vues;

                // planches, révisions, nuages
                var pl = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().FirstOrDefault();
                res["planche_exemple"] = pl == null ? null : Sortie.Parametres(pl);
                res["revisions"] = new FilteredElementCollector(doc).OfClass(typeof(Revision)).Cast<Revision>().Select(r => (object)new Dictionary<string, object> { { "numero", r.SequenceNumber }, { "description", r.Description }, { "parametres", Sortie.Parametres(r) } }).ToList();
                var nuage = new FilteredElementCollector(doc).OfClass(typeof(RevisionCloud)).FirstOrDefault();
                res["nuage_exemple"] = nuage == null ? null : Sortie.Parametres(nuage);

                // styles de ligne et motifs
                res["styles_de_ligne"] = new FilteredElementCollector(doc).OfClass(typeof(GraphicsStyle)).Cast<GraphicsStyle>().Select(s => s.Name).Distinct().OrderBy(n => n).ToList();
                res["motifs"] = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>().Select(p => new Dictionary<string, object> { { "nom", p.Name }, { "cible", p.GetFillPattern().Target.ToString() }, { "plein", p.GetFillPattern().IsSolidFill } }).Cast<object>().ToList();
                res["materiaux"] = new FilteredElementCollector(doc).OfClass(typeof(Material)).Cast<Material>().Select(m => m.Name).OrderBy(n => n).ToList();

                string f = Sortie.Ecrire("inventaire", res);
                TaskDialog.Show("Inventaire DirectBIM", "Écrit : " + f + "\n" + cats.Count + " catégories, " + types.Count + " groupes de types, " + ((List<string>)res["commandes"]).Count + " commandes.");
                return Result.Succeeded;
            }
            catch (Exception ex) { message = ex.ToString(); return Result.Failed; }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class ScenarioNuage : IExternalCommand
    {
        static readonly double M = 0.3048;
        static List<double> P(XYZ p) { return new List<double> { Math.Round(p.X * M, 5), Math.Round(p.Y * M, 5), Math.Round(p.Z * M, 5) }; }

        static object Courbe(Curve c)
        {
            var d = new Dictionary<string, object> { { "type", c.GetType().Name }, { "debut", P(c.GetEndPoint(0)) }, { "fin", P(c.GetEndPoint(1)) }, { "longueur", Math.Round(c.Length * M, 5) } };
            if (c is Arc a)
            {
                d["centre"] = P(a.Center); d["rayon"] = Math.Round(a.Radius * M, 5); d["normale"] = new List<double> { Math.Round(a.Normal.X, 5), Math.Round(a.Normal.Y, 5), Math.Round(a.Normal.Z, 5) };
                d["milieu"] = P(a.Evaluate(0.5, true));
                double ang = Math.Atan2(a.Evaluate(1, true).Y - a.Center.Y, a.Evaluate(1, true).X - a.Center.X) - Math.Atan2(a.Evaluate(0, true).Y - a.Center.Y, a.Evaluate(0, true).X - a.Center.X);
                d["angle_balayé_deg"] = Math.Round(ang * 180 / Math.PI, 3);
            }
            return d;
        }

        static void Geometrie(GeometryElement ge, List<object> sortie)
        {
            if (ge == null) return;
            foreach (GeometryObject go in ge)
            {
                if (go is Curve c) sortie.Add(Courbe(c));
                else if (go is PolyLine pl) sortie.Add(new Dictionary<string, object> { { "type", "PolyLine" }, { "points", pl.GetCoordinates().Select(P).ToList() } });
                else if (go is GeometryInstance gi) Geometrie(gi.GetInstanceGeometry(), sortie);
            }
        }

        static IList<Curve> Polygone(double cx, double cy, double r, int n, double z)
        {
            var pts = Enumerable.Range(0, n).Select(i => new XYZ(cx + r * Math.Cos(2 * Math.PI * i / n), cy + r * Math.Sin(2 * Math.PI * i / n), z)).ToList();
            return Enumerable.Range(0, n).Select(i => (Curve)Line.CreateBound(pts[i], pts[(i + 1) % n])).ToList();
        }
        static IList<Curve> Rectangle(double x, double y, double w, double h, double z)
        {
            var a = new XYZ(x, y, z); var b = new XYZ(x + w, y, z); var c = new XYZ(x + w, y + h, z); var d = new XYZ(x, y + h, z);
            return new List<Curve> { Line.CreateBound(a, b), Line.CreateBound(b, c), Line.CreateBound(c, d), Line.CreateBound(d, a) };
        }
        static IList<Curve> Horaire(IList<Curve> c)
        {
            var r = new List<Curve>(); for (int i = c.Count - 1; i >= 0; i--) r.Add(c[i].CreateReversed()); return r;
        }
        static IList<Curve> Cercle(double cx, double cy, double r, double z)
        {
            var o = new XYZ(cx, cy, z);
            return new List<Curve> { Arc.Create(o + new XYZ(r, 0, 0), o + new XYZ(-r, 0, 0), o + new XYZ(0, r, 0)), Arc.Create(o + new XYZ(-r, 0, 0), o + new XYZ(r, 0, 0), o + new XYZ(0, -r, 0)) };
        }

        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                UIDocument uidoc = data.Application.ActiveUIDocument; Document doc = uidoc.Document;
                View vue = doc.ActiveView;
                if (vue is ViewSheet || vue.ViewType == ViewType.ThreeD) { TaskDialog.Show("Scénario nuage", "Ouvre un plan (pas une 3D ni une planche) avant de lancer."); return Result.Cancelled; }
                var res = new Dictionary<string, object> { { "vue", vue.Name }, { "echelle", vue.Scale } };
                var cas = new List<object>();
                string image = null;
                double z = 0;
                try { z = (vue as ViewPlan)?.GenLevel?.Elevation ?? 0; } catch { }

                using (var tg = new TransactionGroup(doc, "Scénario nuage (annulé)"))
                {
                    tg.Start();
                    Revision rev;
                    using (var t = new Transaction(doc, "Révision d'essai")) { t.Start(); rev = Revision.Create(doc); rev.Description = "Essai DirectBIM"; t.Commit(); }
                    res["revision"] = new Dictionary<string, object> { { "numero", rev.SequenceNumber }, { "parametres", Sortie.Parametres(rev) } };

                    // dimensions en pieds (1 m = 3,2808 ft) ; centrées sur l'origine de la vue
                    double m = 1.0 / M;
                    var definitions = new List<Tuple<string, IList<Curve>, int>>
                    {
                        Tuple.Create("rectangle-4x2m", Rectangle(0, 0, 4 * m, 2 * m, z), 0),
                        Tuple.Create("rectangle-1x1m", Rectangle(6 * m, 0, 1 * m, 1 * m, z), 0),
                        Tuple.Create("hexagone-r1.5m", Polygone(11 * m, 1 * m, 1.5 * m, 6, z), 0),
                        Tuple.Create("cercle-r1m", Cercle(15 * m, 1 * m, 1 * m, z), 0),
                        Tuple.Create("bande-8x0.3m", Rectangle(0, -3 * m, 8 * m, 0.3 * m, z), 0),
                        // pour fixer la longueur d'arc (T) : côtés de 2,5 / 3 / 5 / 6 m à l'échelle d'origine
                        Tuple.Create("carre-2.5m", Rectangle(0, -8 * m, 2.5 * m, 2.5 * m, z), 0),
                        Tuple.Create("carre-3m", Rectangle(4 * m, -8 * m, 3 * m, 3 * m, z), 0),
                        Tuple.Create("carre-5m", Rectangle(8 * m, -8 * m, 5 * m, 5 * m, z), 0),
                        Tuple.Create("carre-6m", Rectangle(14 * m, -8 * m, 6 * m, 6 * m, z), 0),
                        // sens horaire (le premier rectangle est anti-horaire)
                        Tuple.Create("rectangle-4x2m-horaire", Horaire(Rectangle(0, -15 * m, 4 * m, 2 * m, z)), 0),
                        // l'échelle de la vue change-t-elle les arcs ? même rectangle 4x2 m à 1:50 puis 1:200
                        Tuple.Create("rectangle-4x2m-echelle-50", Rectangle(0, 0, 4 * m, 2 * m, z), 50),
                        Tuple.Create("rectangle-4x2m-echelle-200", Rectangle(0, 0, 4 * m, 2 * m, z), 200)
                    };
                    foreach (var d in definitions)
                    {
                        var entree = new Dictionary<string, object> { { "cas", d.Item1 }, { "croquis", d.Item2.Select(Courbe).ToList() } };
                        if (d.Item3 != 0) { using (var ts = new Transaction(doc, "Échelle")) { ts.Start(); vue.Scale = d.Item3; ts.Commit(); } entree["echelle"] = d.Item3; }
                        try
                        {
                            using (var t = new Transaction(doc, d.Item1)) { t.Start(); var rc = RevisionCloud.Create(doc, vue, rev.Id, d.Item2); t.Commit();
                                entree["id"] = rc.Id.Value; entree["parametres"] = Sortie.Parametres(rc);
                                try { entree["croquis_relu"] = rc.GetSketchCurves().Select(Courbe).ToList(); } catch (Exception e) { entree["croquis_relu_erreur"] = e.Message; }
                                var g = new List<object>();
                                try { Geometrie(rc.get_Geometry(new Options { View = vue, ComputeReferences = false }), g); } catch (Exception e) { entree["geometrie_erreur"] = e.Message; }
                                entree["geometrie_generee"] = g; entree["nombre_d_elements_geometrie"] = g.Count;
                                var bb = rc.get_BoundingBox(vue); if (bb != null) { entree["boite_min"] = P(bb.Min); entree["boite_max"] = P(bb.Max); }
                            }
                        }
                        catch (Exception e) { entree["erreur"] = e.Message; }
                        cas.Add(entree);
                    }

                    if (vue.Scale != (int)res["echelle"]) { using (var ts = new Transaction(doc, "Échelle")) { ts.Start(); vue.Scale = (int)res["echelle"]; ts.Commit(); } }
                    // image de la vue avec les nuages (avant l'annulation)
                    try
                    {
                        string base_ = Path.Combine(Sortie.Dossier(), "scenario-nuage-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        var o = new ImageExportOptions { ExportRange = ExportRange.SetOfViews, FilePath = base_, FitDirection = FitDirectionType.Horizontal, HLRandWFViewsFileType = ImageFileType.PNG, ImageResolution = ImageResolution.DPI_300, PixelSize = 2400, ZoomType = ZoomFitType.FitToPage };
                        o.SetViewsAndSheets(new List<ElementId> { vue.Id });
                        doc.ExportImage(o);
                        image = base_ + "*.png";
                    }
                    catch (Exception e) { res["image_erreur"] = e.Message; }
                    tg.RollBack();   // le projet n'est pas modifié
                }
                res["cas"] = cas; res["image"] = image;
                string f = Sortie.Ecrire("scenario-nuage", res);
                TaskDialog.Show("Scénario nuage", "Écrit : " + f + "\nImage : " + image + "\nLe projet n'a pas été modifié.");
                return Result.Succeeded;
            }
            catch (Exception ex) { message = ex.ToString(); return Result.Failed; }
        }
    }
}
