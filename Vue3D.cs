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
        bool _pret, _sceneSale, _reinitBase = true;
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
                                Selectionner(_projet.Objets.FirstOrDefault(x => x.Id == id));
                                RemplirArbre();
                                break;
                            }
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
                            if (r.GetProperty("k").GetString() == "Delete") Supprimer(_sel);
                            break;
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

        static object Brut(Objet o)
        {
            Point3D c = Centre(o);
            return new { id = o.Id, c = o.EstCdc, x = o.X, y = o.Y, z = o.Z, lx = o.LX, ly = o.LY, lz = o.LZ, x2 = o.X2, y2 = o.Y2, z2 = o.Z2, w = o.Largeur, h = o.Hauteur, col = o.Couleur, cat = Cat(o), cx = c.X, cy = c.Y, cz = c.Z };
        }

        /// <summary>Envoie la scène complète (objets, liens, sélection). Appelé avec un petit délai après chaque changement.</summary>
        void EnvoyerScene()
        {
            _sceneSale = false;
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
            string json = JsonSerializer.Serialize(new { t = "scene", reset = _reinitBase, objets = _projet.Objets.Select(Brut).ToList(), liens, sel = _sel == null ? "" : _sel.Id });
            _reinitBase = false;
            Envoyer(json);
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

        void EnvoyerSelection() { Envoyer(JsonSerializer.Serialize(new { t = "sel", id = _sel == null ? "" : _sel.Id })); }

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
