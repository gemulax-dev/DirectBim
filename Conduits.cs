using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>
    /// Conduits électriques : tracé en parcours, diamètre et décalage (altitude du centre) choisis comme dans la barre d'options de Revit.
    /// Source Autodesk (aide « Draw a Conduit Run ») : on clique le début, puis chaque point ; pour un conduit vertical on indique le décalage et on continue ;
    /// diamètre et décalage se règlent avant de tracer. Un conduit est un objet à axe (Type cdc) de catégorie « Conduits », profil rond (Largeur = Hauteur = diamètre).
    /// Pas encore : raccords automatiques (coudes), rayon de courbure, types « avec / sans raccords », étiquette à la pose.
    /// </summary>
    public partial class Fenetre
    {
        const string FamilleConduit = "Conduit";
        // valeurs de départ choisies par moi (diamètres courants en mm), à régler par l'utilisateur
        double _conduitD = 0.02, _conduitAlt = 2.5;
        Objet _conduitDernier;

        void SectionConduit()
        {
            string[] diam = { "16", "20", "25", "32", "40", "50", "63", "Autre…" };
            string c = Choisir("Diamètre du conduit (mm)", diam); if (string.IsNullOrEmpty(c)) return;
            if (c == "Autre…") c = Demander("Diamètre en mm, ex. 20"); if (string.IsNullOrWhiteSpace(c)) return;
            double d; if (!double.TryParse(c.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out d) || d <= 0) { _etat.Text = "Diamètre non reconnu : écris par exemple 20."; return; }
            string a = Demander("Décalage : altitude du centre au-dessus du niveau (m), actuellement " + _conduitAlt.ToString("0.##", Inv)); double alt;
            if (!string.IsNullOrWhiteSpace(a) && double.TryParse(a.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out alt)) _conduitAlt = alt;
            _conduitD = d / 1000;
            _etat.Text = "Prochains conduits : Ø" + d.ToString("0.##", Inv) + " mm à " + _conduitAlt.ToString("0.##", Inv) + " m.";
        }

        Objet NouveauConduit(double ax, double ay, double az, double bx, double by, double bz, string niveau, double zNiveau)
        {
            var o = new Objet { Dossier = _dossierSel };
            o.Type = "cdc"; o.Nom = "Conduit"; o.X = ax; o.Y = ay; o.Z = az; o.X2 = bx; o.Y2 = by; o.Z2 = bz; o.Couleur = "#7A8A99";
            o.Largeur = _conduitD; o.Hauteur = _conduitD;
            o.Params["Catégorie"] = "Conduits"; o.Params["Famille"] = FamilleConduit;
            o.Params["Diamètre (m)"] = _conduitD.ToString("0.###", Inv);
            o.Params["Altitude (m)"] = Math.Round(az - zNiveau, 3).ToString("0.###", Inv);
            if (niveau.Length > 0) o.Params["Niveau"] = niveau;
            return o;
        }

        /// <summary>Un clic du parcours : un conduit de A à B ; si le décalage a changé depuis le conduit précédent, un conduit vertical est posé d'abord. Une seule action annulable.</summary>
        void TracerConduit(double ax, double ay, double bx, double by, double z, string niveau)
        {
            var pas = new List<Pas>(); double alt = z + _conduitAlt; string info = null;
            bool suite = _conduitDernier != null && _projet.Objets.Contains(_conduitDernier) && Math.Abs(_conduitDernier.X2 - ax) < 0.02 && Math.Abs(_conduitDernier.Y2 - ay) < 0.02;
            if (suite && Math.Abs(_conduitDernier.Z2 - alt) > 0.005)
            {
                Objet mont = NouveauConduit(ax, ay, _conduitDernier.Z2, ax, ay, alt, niveau, z);
                _projet.Objets.Add(mont); Diffuser(mont); pas.Add(new Pas { Id = mont.Id, Avant = null, Apres = Cloner(mont) });
                info = (alt > _conduitDernier.Z2 ? "Montée" : "Descente") + " de " + Math.Round(Math.Abs(alt - _conduitDernier.Z2), 2).ToString("0.##", Inv) + " m ajoutée.";
            }
            Objet s = NouveauConduit(ax, ay, alt, bx, by, alt, niveau, z);
            _projet.Objets.Add(s); Diffuser(s); pas.Add(new Pas { Id = s.Id, Avant = null, Apres = Cloner(s) });
            _conduitDernier = s; _selIds.Clear(); _selIds.Add(s.Id);
            Historiser("Tracer un conduit", pas);
            FinModification(true, true);
            _etat.Text = info ?? ("Conduit Ø" + Mm(_conduitD) + " à " + _conduitAlt.ToString("0.##", Inv) + " m · clic droit ou Échap pour finir le parcours.");
        }
    }
}
