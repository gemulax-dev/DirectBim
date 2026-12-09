// Enregistreur de comportement de Revit (pour DirectBIM).
// But : savoir EXACTEMENT ce que fait une commande Revit (Aligner, Miroir, Décaler, Déplacer, Tourner…) en notant l'état des
// éléments avant et après, sans rien décompiler. À compiler avec la même cible que ExecuteBim (voir LISEZMOI.md).
// Utilisation : ouvrir un PETIT projet d'essai, faire la commande normalement ; chaque modification est écrite dans
// Documents\DirectBIM-enregistrement\*.jsonl (une ligne par modification). Le bouton « Marque » nomme l'essai en cours.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace DirectBim.Enregistreur
{
    public class Application : IExternalApplication
    {
        const double M = 0.3048;   // pieds -> mètres
        const int MAX_ELEMENTS = 3000;
        internal static string Fichier;
        static readonly Dictionary<long, Dictionary<string, object>> _avant = new Dictionary<long, Dictionary<string, object>>();
        static string _docCourant = "";
        static string _essai = "";

        public Result OnStartup(UIControlledApplication app)
        {
            string dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DirectBIM-enregistrement");
            Directory.CreateDirectory(dossier);
            Fichier = Path.Combine(dossier, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".jsonl");
            app.ControlledApplication.DocumentChanged += OnChange;
            app.Idling += OnIdling;
            RibbonPanel panneau = app.CreateRibbonPanel("Enregistreur DirectBIM");
            panneau.AddItem(new PushButtonData("DbimMarque", "Marque", typeof(Application).Assembly.Location, typeof(Marque).FullName));
            panneau.AddItem(new PushButtonData("DbimInventaire", "Inventaire", typeof(Application).Assembly.Location, typeof(Inventaire).FullName));
            panneau.AddItem(new PushButtonData("DbimScenarioNuage", "Scénario nuage", typeof(Application).Assembly.Location, typeof(ScenarioNuage).FullName));
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            app.ControlledApplication.DocumentChanged -= OnChange;
            app.Idling -= OnIdling;
            return Result.Succeeded;
        }

        internal static void NommerEssai(string nom) { _essai = nom; Ecrire(new Dictionary<string, object> { { "marque", nom } }); }

        // photo de départ : tant qu'on n'a pas l'état « avant » des éléments, on le prend quand Revit est au repos
        static void OnIdling(object sender, IdlingEventArgs e)
        {
            var ui = sender as UIApplication; Document doc = ui?.ActiveUIDocument?.Document;
            if (doc == null) return;
            if (_docCourant != doc.Title || _avant.Count == 0) { _docCourant = doc.Title; Photographier(doc); }
        }

        static IEnumerable<Element> Elements(Document doc)
        {
            var tous = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements();
            if (tous.Count <= MAX_ELEMENTS) return tous;
            return new FilteredElementCollector(doc, doc.ActiveView.Id).WhereElementIsNotElementType().ToElements().Take(MAX_ELEMENTS);
        }

        static void Photographier(Document doc)
        {
            _avant.Clear();
            foreach (Element el in Elements(doc)) { var s = Etat(doc, el); if (s != null) _avant[el.Id.Value] = s; }
        }

        static void OnChange(object sender, DocumentChangedEventArgs e)
        {
            try
            {
                Document doc = e.GetDocument();
                var modifies = new List<object>(); var ajoutes = new List<object>(); var supprimes = new List<object>();
                foreach (ElementId id in e.GetModifiedElementIds())
                {
                    Element el = doc.GetElement(id); if (el == null) continue;
                    var apres = Etat(doc, el); if (apres == null) continue;
                    Dictionary<string, object> avant; _avant.TryGetValue(id.Value, out avant);
                    modifies.Add(new Dictionary<string, object> { { "id", id.Value }, { "avant", avant }, { "apres", apres } });
                    _avant[id.Value] = apres;
                }
                foreach (ElementId id in e.GetAddedElementIds())
                {
                    Element el = doc.GetElement(id); if (el == null) continue;
                    var apres = Etat(doc, el); if (apres == null) continue;
                    ajoutes.Add(new Dictionary<string, object> { { "id", id.Value }, { "apres", apres } });
                    _avant[id.Value] = apres;
                }
                foreach (ElementId id in e.GetDeletedElementIds())
                {
                    Dictionary<string, object> avant; _avant.TryGetValue(id.Value, out avant);
                    supprimes.Add(new Dictionary<string, object> { { "id", id.Value }, { "avant", avant } });
                    _avant.Remove(id.Value);
                }
                if (modifies.Count + ajoutes.Count + supprimes.Count == 0) return;
                Ecrire(new Dictionary<string, object>
                {
                    { "t", DateTime.Now.ToString("HH:mm:ss.fff") }, { "essai", _essai }, { "commandes", e.GetTransactionNames().ToList() }, { "operation", e.Operation.ToString() },
                    { "vue", doc.ActiveView?.Name }, { "typeVue", doc.ActiveView?.ViewType.ToString() },
                    { "modifies", modifies }, { "ajoutes", ajoutes }, { "supprimes", supprimes }
                });
            }
            catch (Exception ex) { Ecrire(new Dictionary<string, object> { { "erreur", ex.Message } }); }
        }

        internal static void Ecrire(object o)
        {
            try { File.AppendAllText(Fichier, JsonSerializer.Serialize(o) + "\n"); } catch { }
        }

        static double[] P(XYZ p) { return p == null ? null : new[] { Math.Round(p.X * M, 5), Math.Round(p.Y * M, 5), Math.Round(p.Z * M, 5) }; }
        static double[] V(XYZ v) { return v == null ? null : new[] { Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6) }; }

        // état d'un élément : tout ce qu'une commande de placement peut changer
        internal static Dictionary<string, object> Etat(Document doc, Element el)
        {
            if (el.Category == null) return null;
            var d = new Dictionary<string, object> { { "cat", el.Category.Name }, { "nom", el.Name } };
            Element type = doc.GetElement(el.GetTypeId()); if (type != null) d["type"] = type.Name;
            if (el.Location is LocationPoint lp) { d["point"] = P(lp.Point); d["rotation_deg"] = Math.Round(lp.Rotation * 180 / Math.PI, 5); }
            else if (el.Location is LocationCurve lc && lc.Curve != null) { d["debut"] = P(lc.Curve.GetEndPoint(0)); d["fin"] = P(lc.Curve.GetEndPoint(1)); d["courbe"] = lc.Curve.GetType().Name; }
            if (el is FamilyInstance fi)
            {
                Transform t = fi.GetTransform();
                d["transform"] = new Dictionary<string, object> { { "origine", P(t.Origin) }, { "x", V(t.BasisX) }, { "y", V(t.BasisY) }, { "z", V(t.BasisZ) } };
                d["miroir"] = fi.Mirrored; d["main"] = V(fi.HandOrientation); d["face"] = V(fi.FacingOrientation); d["main_inversee"] = fi.HandFlipped; d["face_inversee"] = fi.FacingFlipped;
            }
            if (el is Wall w) { d["epaisseur"] = Math.Round(w.Width * M, 5); d["inverse"] = w.Flipped; }
            BoundingBoxXYZ bb = el.get_BoundingBox(null);
            if (bb != null) { d["bbox_min"] = P(bb.Min); d["bbox_max"] = P(bb.Max); }
            var faces = new List<object>();
            try
            {
                var opt = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false };
                Collecter(el.get_Geometry(opt), faces);
            }
            catch { }
            if (faces.Count > 0) d["faces"] = faces;
            return d;
        }

        // faces planes verticales (celles qu'Aligner utilise en plan), dans le repère du projet
        static void Collecter(GeometryElement ge, List<object> faces)
        {
            if (ge == null) return;
            foreach (GeometryObject go in ge)
            {
                if (faces.Count >= 40) return;
                if (go is Solid s && s.Volume > 1e-9)
                {
                    foreach (Face f in s.Faces)
                        if (f is PlanarFace pf && Math.Abs(pf.FaceNormal.Z) < 0.2)
                            faces.Add(new Dictionary<string, object> { { "origine", P(pf.Origin) }, { "normale", V(pf.FaceNormal) }, { "aire", Math.Round(pf.Area * M * M, 5) } });
                }
                else if (go is GeometryInstance gi) Collecter(gi.GetInstanceGeometry(), faces);
            }
        }
    }

    // « Marque » : nomme l'essai suivant (Aligner, Miroir…) pour que je sache quelle commande tu as faite
    [Transaction(TransactionMode.Manual)]
    public class Marque : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var td = new TaskDialog("Marque : quel essai vas-tu faire ?") { MainInstruction = "Quel essai vas-tu faire maintenant ?" };
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Aligner : faces parallèles");
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Aligner : faces NON parallèles");
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Aligner : extrémité de mur sur une ligne");
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink4, "Autre (miroir, décalage, déplacer, tourner…)");
            TaskDialogResult r = td.Show();
            string nom = r == TaskDialogResult.CommandLink1 ? "align-parallele" : r == TaskDialogResult.CommandLink2 ? "align-non-parallele" : r == TaskDialogResult.CommandLink3 ? "align-extremite" : r == TaskDialogResult.CommandLink4 ? "autre" : "";
            if (nom.Length > 0) Application.NommerEssai(nom);
            return Result.Succeeded;
        }
    }
}
