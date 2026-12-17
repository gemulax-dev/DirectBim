using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DirectBim
{
    /// <summary>Liaison avec le moteur 3D (WebGL dans WebView2) : scène, géométrie Revit, caméra, curseurs.</summary>
    public partial class Fenetre
    {
        readonly WebView2 _web = new WebView2();
        readonly List<string> _attente = new List<string>();
        bool _pret, _sceneSale;
        readonly HashSet<string> _objetsSales = new HashSet<string>(), _objetsRetires = new HashSet<string>();
        double _fov = 60;
        string _geoCle = "", _dernierCurs = "";
        readonly Dictionary<string, Tuple<long, Projet>> _cacheLiens = new Dictionary<string, Tuple<long, Projet>>();

        async void InitialiserVue()
        {
            try
            {
                string dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DirectBIM", "webview");
                var env = await CoreWebView2Environment.CreateAsync(null, dossier);
                await _web.EnsureCoreWebView2Async(env);
                _web.CoreWebView2.WebMessageReceived += Recu;
                _web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _web.CoreWebView2.NavigateToString(PageWeb.Html);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Le moteur 3D ne démarre pas : " + ex.Message + "\n\nIl faut le composant Microsoft Edge WebView2 (présent sur Windows 11, sinon à installer) et une connexion internet au premier lancement.", "DirectBIM");
            }
        }

        void Envoyer(string json)
        {
            _nbEnvois++;
            if (!_pret) { _attente.Add(json); return; }
            try { _web.CoreWebView2.PostWebMessageAsJson(json); } catch { }
        }

        void Recu(object s, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(e.WebMessageAsJson))
                {
                    JsonElement r = doc.RootElement;
                    switch (r.GetProperty("t").GetString())
                    {
                        case "pret":
                            _pret = true;
                            foreach (string m in _attente) _web.CoreWebView2.PostWebMessageAsJson(m);
                            _attente.Clear();
                            EnvoyerGeo(); EnvoyerScene();
                            break;
                        case "clic":
                            {
                                string id = r.GetProperty("id").GetString() ?? "";
                                bool ctrl = r.TryGetProperty("ctrl", out JsonElement cp) && cp.ValueKind == JsonValueKind.True;
                                bool majC = r.TryGetProperty("maj", out JsonElement mj) && mj.ValueKind == JsonValueKind.True;
                                if (id.Length == 0) { if (!ctrl && !majC) Selectionner(null); }
                                else if (majC) { if (_selIds.Contains(id)) BasculerSelection(id); }
                                else if (ctrl) { if (!_selIds.Contains(id)) BasculerSelection(id); }
                                else Selectionner(Trouver(id));
                                RemplirArbre();
                                break;
                            }
                        case "selection":
                            {
                                var ids2 = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrEmpty(x)).ToList();
                                string mo = r.GetProperty("mode").GetString();
                                if (mo == "set") _selIds.Clear();
                                foreach (string i2 in ids2) { if (mo == "remove") _selIds.Remove(i2); else if (!_selIds.Contains(i2)) _selIds.Add(i2); }
                                ApresSelection(); RemplirArbre();
                                break;
                            }
                        case "outilFin": _cdcDernier = null; _murDernier = null; _conduitDernier = null; _etat.Text = "Outil terminé."; break;
                        case "cdcHerite": _cdcHerite = !_cdcHerite; _etat.Text = _cdcHerite ? "CDC : hérite de la section et de l'altitude du chemin dont tu pars (Espace pour désactiver)." : "CDC : n'hérite plus, la section et l'altitude choisies sont utilisées (Espace pour réactiver)."; break;
                        case "sim": if (NoteTest != null) NoteTest("sim : " + r.GetProperty("d").GetString()); break;
                        case "deplacer":
                            {
                                var ids = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrEmpty(x)).ToList();
                                DeplacerSelection(ids, r.GetProperty("dx").GetDouble(), r.GetProperty("dy").GetDouble(), r.GetProperty("dz").GetDouble());
                                break;
                            }
                        case "trace":
                            Tracer(r.GetProperty("k").GetString(), r.GetProperty("ax").GetDouble(), r.GetProperty("ay").GetDouble(), r.GetProperty("bx").GetDouble(), r.GetProperty("by").GetDouble(), r.GetProperty("z").GetDouble(), null, r.TryGetProperty("rot", out JsonElement rj) ? rj.GetInt32() : 0);
                            break;
                        case "miroir":
                            MiroirSelection(r.GetProperty("ax").GetDouble(), r.GetProperty("ay").GetDouble(), r.GetProperty("bx").GetDouble(), r.GetProperty("by").GetDouble());
                            break;
                        case "aligner":
                            AlignerObjet(r.GetProperty("id").GetString(), r.GetProperty("ang").GetDouble(), r.GetProperty("px").GetDouble(), r.GetProperty("py").GetDouble(), r.GetProperty("dx").GetDouble(), r.GetProperty("dy").GetDouble());
                            break;
                        case "coin":
                            CoinObjets(r.GetProperty("a").GetString(), r.GetProperty("pax").GetDouble(), r.GetProperty("pay").GetDouble(), r.GetProperty("b").GetString(), r.GetProperty("pbx").GetDouble(), r.GetProperty("pby").GetDouble(), r.TryGetProperty("seul", out JsonElement sj) && sj.GetBoolean());
                            break;
                        case "piece":
                        {
                            var ct = new List<double[]>();
                            foreach (var pt in r.GetProperty("contour").EnumerateArray()) ct.Add(new[] { pt[0].GetDouble(), pt[1].GetDouble() });
                            CreerPiece(ct, r.GetProperty("aire").GetDouble(), r.GetProperty("z").GetDouble());
                            break;
                        }
                        case "solAuto":
                        {
                            var cs = new List<double[]>();
                            foreach (var pt in r.GetProperty("contour").EnumerateArray()) cs.Add(new[] { pt[0].GetDouble(), pt[1].GetDouble() });
                            CreerPlafondAuto(cs, r.GetProperty("aire").GetDouble(), r.GetProperty("z").GetDouble(), true);
                            break;
                        }
                        case "plafondAuto":
                        {
                            var ct = new List<double[]>();
                            foreach (var pt in r.GetProperty("contour").EnumerateArray()) ct.Add(new[] { pt[0].GetDouble(), pt[1].GetDouble() });
                            CreerPlafondAuto(ct, r.GetProperty("aire").GetDouble(), r.GetProperty("z").GetDouble());
                            break;
                        }
                        case "altitude":
                            PoserAltitude(r.GetProperty("id").GetString(), r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble());
                            break;
                        case "etiquette":
                            Etiqueter(r.GetProperty("id").GetString(), r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble());
                            break;
                        case "reseau":
                        {
                            string rep = Demander("Nombre de membres (original compris)");
                            int nb; if (int.TryParse((rep ?? "").Trim(), out nb)) ReseauSelection(r.GetProperty("dx").GetDouble(), r.GetProperty("dy").GetDouble(), nb);
                            break;
                        }
                        case "reseauR":
                        {
                            string rn = Demander("Nombre de membres (original compris)");
                            int nbr; if (!int.TryParse((rn ?? "").Trim(), out nbr)) break;
                            string ra = Demander("Angle total (degrés, positif = antihoraire)");
                            double ang; if (double.TryParse((ra ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ang)) ReseauRadialSelection(r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), nbr, ang);
                            break;
                        }
                        case "reproduire":
                            ReproduireType(r.GetProperty("src").GetString(), r.GetProperty("id").GetString());
                            break;
                        case "echelle":
                        {
                            string fe = Demander("Facteur d'échelle");
                            double fv; if (double.TryParse((fe ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fv)) EchelleSelection(r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), fv);
                            break;
                        }
                        case "pivoter":
                        {
                            string ap = Demander("Angle de rotation (°, positif = sens antihoraire)");
                            double av; if (double.TryParse((ap ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out av)) PivoterSelection(r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), av);
                            break;
                        }
                        case "fractionner":
                            FractionnerObjet(r.GetProperty("id").GetString(), r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble());
                            break;
                        case "fractionnerG":
                        {
                            if (r.TryGetProperty("demande", out var dem) && dem.GetBoolean())
                            {
                                string se = Demander("Espace (mm), de 1,6 à 304,8", _jeuFractionMm.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                                double sv; if (double.TryParse((se ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sv)) _jeuFractionMm = sv;
                            }
                            FractionnerObjet(r.GetProperty("id").GetString(), r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), _jeuFractionMm / 1000);
                            break;
                        }
                        case "poteau":
                            OutilPoteau();
                            break;
                        case "epingler":
                            BasculerEpingle();
                            break;
                        case "decaler":
                            DecalerObjet(r.GetProperty("id").GetString(), r.GetProperty("d").GetDouble());
                            break;
                        case "tracerCoupe":
                            TracerCoupe(r.GetProperty("ax").GetDouble(), r.GetProperty("ay").GetDouble(), r.GetProperty("bx").GetDouble(), r.GetProperty("by").GetDouble(), r.GetProperty("z").GetDouble());
                            break;
                        case "tracerDetail":
                            TracerDetail(r.GetProperty("x1").GetDouble(), r.GetProperty("y1").GetDouble(), r.GetProperty("x2").GetDouble(), r.GetProperty("y2").GetDouble());
                            break;
                        case "coupe":
                            if (_ongletActif != null)
                            {
                                _ongletActif.Params["Hauteur de coupe (m)"] = N(Math.Round(r.GetProperty("cut").GetDouble(), 2));
                                DiffuserItem(_ongletActif);
                                if (_selItem == _ongletActif) MajChamps();
                            }
                            break;
                        case "pin":
                            {
                                Item c = _projet.Items.FirstOrDefault(x => x.Id == r.GetProperty("id").GetString());
                                if (c != null) OuvrirCommentaire(c);
                                break;
                            }
                        case "retour3d":
                            _ongletActif = null; MajOnglets(); _sceneSale = true;
                            _etat.Text = "Retour à la vue 3D.";
                            break;
                        case "souris":
                            _monPoint = new Point3D(r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), r.GetProperty("z").GetDouble());
                            break;
                        case "camera":
                            _oeil = new Point3D(r.GetProperty("x").GetDouble(), r.GetProperty("y").GetDouble(), r.GetProperty("z").GetDouble());
                            _lacet = r.GetProperty("az").GetDouble() * Math.PI / 180;
                            _tangage = r.GetProperty("inc").GetDouble() * Math.PI / 180;
                            _fov = r.GetProperty("fov").GetDouble();
                            break;
                        case "touche":
                            {
                                bool ctrl = r.TryGetProperty("ctrl", out JsonElement c1) && c1.ValueKind == JsonValueKind.True;
                                bool maj = r.TryGetProperty("maj", out JsonElement m1) && m1.ValueKind == JsonValueKind.True;
                                Raccourci(r.GetProperty("k").GetString(), ctrl, maj);
                                break;
                            }
                    }
                }
            }
            catch { }
        }

        static string Cat(Objet o)
        {
            string c;
            return o.Params.TryGetValue("Catégorie", out c) ? c : "";
        }

        object Brut(Objet o)
        {
            Point3D c = Centre(o);
            return new
            {
                id = o.Id, src = string.IsNullOrEmpty(o.Source) ? o.Id : o.Source, c = o.EstCdc,
                x = o.X, y = o.Y, z = o.Z, lx = o.LX, ly = o.LY, lz = o.LZ, x2 = o.X2, y2 = o.Y2, z2 = o.Z2, w = o.Largeur, h = o.Hauteur,
                col = o.Couleur, cat = Cat(o), nom = Cat(o) == "Quadrillages" || Cat(o) == "Pièces" ? o.Nom : null, sty = Cat(o) == "Lignes" ? StyleDeLigne(o) : null, dep = Cat(o) == "Pièces" && o.Params.ContainsKey("Département") ? o.Params["Département"] : null, contour = Cat(o) == "Pièces" ? (o.Params.ContainsKey("Contour") ? o.Params["Contour"] : null) : null, sub = Cat(o) == "Pièces" ? (o.Params.ContainsKey("Numéro") ? o.Params["Numéro"] + "  ·  " : "") + (o.Params.ContainsKey("Surface (m²)") ? o.Params["Surface (m²)"].Replace(".", ",") + " m²" : "") : null, cx = c.X, cy = c.Y, cz = c.Z, rot = o.Rot, flip = o.Flip, parts = PartiesPourScene(o),
                ax = o.AncreOk ? o.AX : c.X, ay = o.AncreOk ? o.AY : c.Y, az = o.AncreOk ? o.AZ : c.Z
            };
        }

        /// <summary>Envoie la scène complète (objets, liens, sélection). Appelé avec un petit délai après chaque changement.</summary>
        /// <summary>Envoie seulement les objets modifiés (déplacement, rotation) : la page remplace ces objets et se redessine.</summary>
        void EnvoyerCorrectif()
        {
            var ids = _objetsSales.ToList(); _objetsSales.Clear();
            var retires = _objetsRetires.ToList(); _objetsRetires.Clear();
            if (!_pret || (ids.Count == 0 && retires.Count == 0)) return;
            Func<Objet, bool> visible = FiltreVisibilite();
            var objs = ids.Select(Trouver).Where(o => o != null).ToList();
            if (objs.Any(o => Parasite(o) || !visible(o))) { _sceneSale = true; return; }
            Envoyer(JsonSerializer.Serialize(new { t = "patch", objets = objs.Select(Brut).ToList(), retirer = retires, sel = _selIds.ToList() }));
        }

        void EnvoyerScene()
        {
            _sceneSale = false; _objetsSales.Clear(); _objetsRetires.Clear();
            if (!_pret) return;
            var liens = new List<object>();
            foreach (Item l in _projet.Items.Where(x => x.Genre == "lien" && x.Valeur("Visible", "Oui") == "Oui"))
            {
                string chemin = l.Valeur("Chemin du fichier (.dbim)");
                if (chemin.Length == 0 || !File.Exists(chemin)) continue;
                try
                {
                    long t = File.GetLastWriteTimeUtc(chemin).Ticks;
                    Tuple<long, Projet> c;
                    if (!_cacheLiens.TryGetValue(chemin, out c) || c.Item1 != t) { c = Tuple.Create(t, Projet.Charger(chemin)); _cacheLiens[chemin] = c; }
                    liens.Add(new
                    {
                        dx = P(l.Valeur("Décalage X (m)", "0")), dy = P(l.Valeur("Décalage Y (m)", "0")), dz = P(l.Valeur("Décalage Z (m)", "0")),
                        col = l.Valeur("Couleur", "#7C8DA6"), op = P(l.Valeur("Opacité (%)", "35")) / 100.0,
                        objets = c.Item2.Objets.Select(Brut).ToList()
                    });
                }
                catch { }
            }
            Func<Objet, bool> visible = FiltreVisibilite();
            Envoyer(JsonSerializer.Serialize(new { t = "scene", objets = _projet.Objets.Where(o => !Parasite(o) && visible(o)).Select(Brut).ToList(), liens, sel = _selIds.ToList() }));
            EnvoyerPins();
            EnvoyerAnnots();
            Envoyer(JsonSerializer.Serialize(new { t = "lentille", nom = _lentille == null ? "" : _lentille.Nom }));
        }

        /// <summary>Envoie la géométrie réelle (fichier .dbim.geo à côté du .dbim), en morceaux.</summary>
        async void EnvoyerGeo()
        {
            try
            {
                string chemin = _fichier.Length > 0 ? _fichier + ".geo" : "";
                string cle = chemin.Length > 0 && File.Exists(chemin) ? chemin + "|" + File.GetLastWriteTimeUtc(chemin).Ticks : "";
                if (cle == _geoCle) return;
                _geoCle = cle;
                if (cle.Length == 0) { Envoyer("{\"t\":\"geo-vider\"}"); return; }
                byte[] octets = await Task.Run(() => File.ReadAllBytes(chemin));
                const int T = 1500000;
                int n = (octets.Length + T - 1) / T;
                Envoyer(JsonSerializer.Serialize(new { t = "geo-debut", n, len = octets.Length }));
                for (int i = 0; i < n; i++)
                {
                    string d = Convert.ToBase64String(octets, i * T, Math.Min(T, octets.Length - i * T));
                    Envoyer("{\"t\":\"geo\",\"i\":" + i + ",\"d\":\"" + d + "\"}");
                    if (i % 3 == 2) await Task.Delay(1);
                }
            }
            catch (Exception ex) { _etat.Text = "Géométrie : " + ex.Message; }
        }

        /// <summary>Appelé à chaque changement d'un objet : la scène est renvoyée au moteur (regroupé sur 120 ms).</summary>
        void Reconstruire(Objet o) { _sceneSale = true; }
        void ReconstruireLiens() { _sceneSale = true; }

        void EnvoyerCamera(Point3D pos, double azimutDeg, double inclinaisonDeg, double fov)
        {
            _oeil = pos; _lacet = azimutDeg * Math.PI / 180; _tangage = inclinaisonDeg * Math.PI / 180; _fov = fov;
            Envoyer(JsonSerializer.Serialize(new { t = "camera", x = pos.X, y = pos.Y, z = pos.Z, az = azimutDeg, inc = inclinaisonDeg, fov }));
        }

        void Cadrer() { Envoyer("{\"t\":\"cadrer\"}"); }

        static readonly string[] Annotations = { "Origine interne", "Point de topographie", "Point de base du projet", "Feuilles", "Nuages de points", "Composants de légende", "Eléments de détail", "Éléments de détail", "<Esquisse>", "Ligne d'axe" };

        /// <summary>Catégories 2D ou de repère : Revit ne les montre pas dans une vue 3D, nous non plus.</summary>
        internal static bool Parasite(Objet o)
        {
            string d = o.Dossier ?? "";
            int i = d.LastIndexOf('/');
            return Array.IndexOf(Annotations, i >= 0 ? d.Substring(i + 1) : d) >= 0;
        }

        void EnvoyerSelection() { Envoyer(JsonSerializer.Serialize(new { t = "sel", ids = _selIds.ToList() })); }

        void EnvoyerPlan(double z, double coupe, double profondeur, string style, string nom, double[] zone = null, string couleurs = null, bool haut = false, object sous = null)
        {
            Envoyer(JsonSerializer.Serialize(new { t = "plan", z, cut = coupe, depth = profondeur, style, nom, crop = zone, couleurs = couleurs ?? "Aucun", haut, sous }));
        }

        void EnvoyerStyle(string style) { Envoyer(JsonSerializer.Serialize(new { t = "style", s = style })); }

        /// <summary>Traduit le style d'affichage d'une vue en code pour le moteur 3D.</summary>
        static string CodeStyle(string s, string defaut)
        {
            string v = (s ?? "").ToLowerInvariant();
            if (v.Contains("filaire")) return "filaire";
            if (v.Contains("cach")) return "cachee";
            if (v.Contains("arête") || v.Contains("arete")) return "arretes";
            if (v.Contains("ombr")) return "ombre";
            return defaut;
        }

        void EnvoyerCurseurs()
        {
            var l = _curseurs.Values.Where(c => c.Init).Select(c => new { k = c.Cle, n = c.Nom, i = c.Icone, c = c.Couleur, x = c.Pos.X, y = c.Pos.Y, z = c.Pos.Z }).ToList();
            string json = JsonSerializer.Serialize(new { t = "curseurs", l });
            if (json == _dernierCurs) return;
            _dernierCurs = json;
            Envoyer(json);
        }
    }
}
