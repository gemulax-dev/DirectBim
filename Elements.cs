using System;
using System.Collections.Generic;
using System.Linq;

namespace DirectBim
{
    /// <summary>Un élément du projet autre qu'un objet 3D : vue, légende, liste, planche, bloc, ensemble, lien.</summary>
    public class Item
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 6);
        public string Genre { get; set; } = "vue";
        public string Nom { get; set; } = "";
        public Dictionary<string, string> Params { get; set; } = new Dictionary<string, string>();

        public string Valeur(string cle, string defaut = "")
        {
            string v;
            return Params.TryGetValue(cle, out v) ? v : defaut;
        }
    }

    /// <summary>Une propriété affichée dans le panneau (comme dans les propriétés de Revit).</summary>
    public class Def
    {
        public string Section, Cle, Defaut = "";
        public string[] Choix;
        public bool Lecture, Multi;
        public Def(string section, string cle, string defaut = "", string[] choix = null, bool lecture = false, bool multi = false)
        { Section = section; Cle = cle; Defaut = defaut; Choix = choix; Lecture = lecture; Multi = multi; }
    }

    /// <summary>Une ligne du panneau de propriétés.</summary>
    public class Ligne
    {
        public string Section = "", Titre = "", Valeur = "", CleFav = "";
        public string[] Choix;
        public bool Lecture, Multi;
        public Action<string> Appliquer;
    }

    public static class Schemas
    {
        static readonly string[] OuiNon = { "Oui", "Non" };
        public const string Ident = "Données d'identification";

        /// <summary>Vrai si un autre élément « planche » porte déjà ce numéro. Revit refuse deux planches de même numéro (message « Sheet number is already in use », titres de l'aide et forums Autodesk ; contenu des pages non relu). Un numéro vide est toujours permis.</summary>
        public static bool NumeroPlancheUtilise(IEnumerable<Item> items, Item soi, string numero)
        {
            if (string.IsNullOrWhiteSpace(numero)) return false;
            return items.Any(x => x.Genre == "planche" && x != soi && string.Equals(x.Valeur("Numéro").Trim(), numero.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Plus petit numéro à trois chiffres (001, 002…) libre parmi les planches, à partir de 001.</summary>
        public static string NumeroPlancheLibre(IEnumerable<Item> items)
        {
            var liste = items.ToList();
            for (int n = 1; ; n++) { string c = n.ToString("000"); if (!NumeroPlancheUtilise(liste, null, c)) return c; }
        }

        public static readonly string[] Echelles = { "1:10", "1:20", "1:25", "1:50", "1:100", "1:200", "1:500", "Personnalisée" };

        /// <summary>Dénominateur de l'échelle d'une vue (1:N) ; « Personnalisée » lit « Rapport de l'échelle personnalisée ». 0 si illisible. Aide Autodesk « View Scale » : Personnalisé + Rapport.</summary>
        public static double DenomEchelle(Item v)
        {
            if (v == null) return 0;
            string e = v.Valeur("Échelle de la vue");
            if (e == "Personnalisée") e = "1:" + v.Valeur("Rapport de l'échelle personnalisée");
            var m = System.Text.RegularExpressions.Regex.Match(e, @"^\s*1\s*:\s*(\d+(?:[.,]\d+)?)\s*$");
            double d;
            return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && d > 0 ? d : 0;
        }

        /// <summary>
        /// Échelle d'une bulle de détail : l'aide Autodesk (« About Callout Views ») dit seulement que la vue montre une partie agrandie de la vue parente, sans valeur ;
        /// supposition : la plus grande échelle prédéfinie strictement plus fine que celle du parent (1:100 → 1:50), sinon celle du parent.
        /// </summary>
        public static string EchelleDetail(Item parent)
        {
            double d = DenomEchelle(parent), best = 0; string res = null;
            foreach (string e in Echelles) { var m = System.Text.RegularExpressions.Regex.Match(e, @"^1:(\d+)$"); if (!m.Success) continue; double v = double.Parse(m.Groups[1].Value); if (v < d && v > best) { best = v; res = e; } }
            return res ?? (parent == null ? "1:50" : parent.Valeur("Échelle de la vue", "1:50"));
        }

        /// <summary>Texte d'échelle affiché sur la planche (« 1:75 »), vide si illisible.</summary>
        public static string TexteEchelle(Item v)
        {
            double d = DenomEchelle(v);
            return d > 0 ? "1:" + d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "";
        }

        public static List<Def> Pour(string genre)
        {
            switch (genre)
            {
                case "niveau":
                    return new List<Def>
                    {
                        new Def(Ident, "Altitude (m)", "0"),
                        new Def(Ident, "Décalage interne (m)", ""),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "vue":
                    return new List<Def>
                    {
                        new Def("Graphiques", "Type de vue", "3D", new[] { "3D", "Plan", "Plan de plafond", "Coupe", "Élévation", "Détail", "Dessin", "Légende" }),
                        new Def("Graphiques", "Dossier d'arborescence", ""),
                        new Def("Graphiques", "Afficher le modèle", "Normal", new[] { "Normal", "Ne pas afficher" }),
                        new Def("Graphiques", "Style d'affichage", "Ombré avec arêtes", new[] { "Filaire", "Lignes cachées", "Ombré", "Ombré avec arêtes" }),
                        new Def("Graphiques", "Échelle de la vue", "1:100", Schemas.Echelles),
                        new Def("Graphiques", "Rapport de l'échelle personnalisée", ""),
                        new Def("Graphiques", "Discipline", "Électricité", new[] { "Électricité", "Coordination", "Architecture", "Structure" }),
                        new Def("Plan", "Niveau", "", new string[0]),
                        new Def("Plan", "Hauteur de coupe (m)", "3.5"),
                        new Def("Plan", "Profondeur de vue (m)", "4.5"),
                        new Def("Plan", "Décalage de coupe lointaine (m)", ""),
                        new Def("Graphiques", "Masquer aux échelles plus grossières que", "1:100", new[] { "1:10", "1:20", "1:25", "1:50", "1:100", "1:200", "1:500" }),
                        new Def("Plan", "Découpage lointain", "Couper sans ligne", new[] { "Couper sans ligne", "Couper avec ligne", "Ne pas couper" }),
                        new Def("Plan", "Afficher les niveaux", "Oui", new[] { "Oui", "Non" }),
                        new Def("Plan", "Schéma de couleurs", "Aucun", new[] { "Aucun", "Nom", "Département" }),
                        new Def("Plan", "Sens de vue", "Vers le bas", new[] { "Vers le bas", "Vers le haut" }),
                        new Def("Sous-couche", "Niveau de base de la sous-couche", "Aucun", new string[0]),
                        new Def("Sous-couche", "Niveau supérieur de la sous-couche", "Aucun", new string[0]),
                        new Def("Sous-couche", "Orientation de la sous-couche", "Regarder vers le bas", new[] { "Regarder vers le bas", "Regarder vers le haut" }),
                        new Def("Caméra", "Position X (m)", "0"), new Def("Caméra", "Position Y (m)", "0"), new Def("Caméra", "Position Z (m)", "1.7"),
                        new Def("Caméra", "Azimut (°)", "0"), new Def("Caméra", "Inclinaison (°)", "0"), new Def("Caméra", "Angle de vue (°)", "60"),
                        new Def("Étendue", "Rogner la vue", "Oui", new[] { "Oui", "Non" }),
                        new Def("Étendue", "Zone cadrée (m)", ""),
                        new Def("Étendue", "Zone de cadrage visible", "Non", new[] { "Non", "Oui" }),
                        new Def("Étendue", "Boîte de coupe", "Non", new[] { "Non", "Oui" }),
                        new Def("Étendue", "Limites de la boîte (m)", ""),
                        new Def(Ident, "Gabarit de vue", "<Aucun>", new[] { "<Aucun>", "Électricité", "Coordination" }),
                        new Def(Ident, "Titre sur la planche", ""),
                        new Def(Ident, "Afficher le titre", "Oui", new[] { "Oui", "Non", "Si plusieurs vues" }),
                        new Def(Ident, "Ligne sous le titre", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Rotation sur la planche", "Aucune", new[] { "Aucune", "90° horaire", "90° antihoraire" }),
                        new Def(Ident, "Numéro de détail", ""),
                        new Def(Ident, "Vue parente", "", null, true),
                        new Def(Ident, "Planche", "", null, true),
                        new Def(Ident, "Numéro de la planche", "", null, true),
                        new Def(Ident, "Modifié par", "", null, true),
                        new Def("Phase", "Phase", "Nouvelle construction", new[] { "Nouvelle construction", "Existant", "Démolition" }),
                        new Def("Phase", "Filtre des phases", "Tout afficher", new[] { "Tout afficher", "Terminés", "Nouveaux" })
                    };
                case "legende":
                    return new List<Def>
                    {
                        new Def("Graphiques", "Échelle", "1:50", Schemas.Echelles),
                        new Def(Ident, "Description", "", null, false, true),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "liste":
                    return new List<Def>
                    {
                        new Def("Contenu", "Source", "Équipements", new[] { "Équipements", "CDC", "Tous", "Planches", "Circuits" }),
                        new Def("Contenu", "Dossier d'arborescence", ""),
                        new Def("Contenu", "Mise en page des circuits", "Liste", new[] { "Liste", "Deux colonnes, circuits en travers", "Deux colonnes, circuits en bas" }),
                        new Def("Contenu", "Colonnes", "Nom,Dossier,X,Y,Z"),
                        new Def("Contenu", "Colonnes calculées", ""),
                        new Def("Contenu", "Colonnes masquées", ""),
                        new Def("Contenu", "Titres des colonnes", ""),
                        new Def("Contenu", "Alignement des colonnes", ""),
                        new Def("Contenu", "En-têtes groupés", ""),
                        new Def("Contenu", "Format des colonnes", ""),
                        new Def("Contenu", "Mise en forme conditionnelle", ""),
                        new Def("Contenu", "Afficher la mise en forme sur les planches", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Filtres", ""),
                        new Def("Contenu", "Filtre (clé=valeur)", ""),
                        new Def("Contenu", "Trier par", "Nom"),
                        new Def("Contenu", "Regrouper par", ""),
                        new Def("Contenu", "Détailler chaque instance", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Totaux généraux", "Oui", new[] { "Oui", "Non" }),
                        new Def("Contenu", "En-tête de groupe", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Pied de groupe", "Aucun", new[] { "Aucun", "Titre, quantité et totaux", "Titre et totaux", "Quantité et totaux", "Totaux seulement" }),
                        new Def("Contenu", "Ligne vide entre groupes", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Ligne vide avant les données", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Résumé des charges", "Non", new[] { "Non", "Oui" }),
                        new Def("Contenu", "Afficher le titre", "Oui", new[] { "Oui", "Non" }),
                        new Def("Contenu", "Afficher les en-têtes", "Oui", new[] { "Oui", "Non" }),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "planche":
                    return new List<Def>
                    {
                        new Def(Ident, "Numéro", ""),
                        new Def(Ident, "Format", "A3", new[] { "A0", "A1", "A2", "A3", "A4" }),
                        new Def(Ident, "Orientation", "Paysage", new[] { "Paysage", "Portrait" }),
                        new Def(Ident, "Couleur à l'impression", "Couleur", new[] { "Couleur", "Niveaux de gris", "Lignes noires" }),
                        new Def(Ident, "Nom du fichier PDF", "<Numéro>-<Nom>"),
                        new Def(Ident, "Dans la liste des planches", "Oui", new[] { "Oui", "Non" }),
                        new Def(Ident, "Espace réservé", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Quadrillage de guidage (mm)", "0"),
                        new Def(Ident, "Vues placées", "", null, false, true),
                        new Def(Ident, "Modifié par", "", null, true),
                        new Def("Cartouche", "Émetteur", ""),
                        new Def("Cartouche", "Indice", "A"),
                        new Def("Cartouche", "Statut", "En cours", new[] { "En cours", "Pour diffusion", "Pour exécution" }),
                        new Def("Cartouche", "Date", ""),
                        new Def("Cartouche", "Dessiné par", ""),
                        new Def("Cartouche", "Vérifié par", ""),
                        new Def("Cartouche", "Conçu par", ""),
                        new Def("Cartouche", "Approuvé par", ""),
                        new Def("Cartouche", "Révisions affichées", "Nuages des vues", new[] { "Nuages des vues", "Toutes", "Aucune" })
                    };
                case "bloc":
                    return new List<Def>
                    {
                        new Def("Définition", "Type", "Équipement", new[] { "Équipement", "CDC" }),
                        new Def("Définition", "Catégorie", "Électricité", new[] { "Électricité", "Éclairage", "Courants faibles", "Autre" }),
                        new Def("Dimensions", "Longueur X (m)", "0.6"), new Def("Dimensions", "Longueur Y (m)", "0.4"), new Def("Dimensions", "Hauteur (m)", "0.8"),
                        new Def("Dimensions", "Largeur CDC (m)", "0.3"), new Def("Dimensions", "Hauteur CDC (m)", "0.06"),
                        new Def("Apparence", "Couleur", "#4A90D9"),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "ensemble":
                    return new List<Def>
                    {
                        new Def(Ident, "Description", "", null, false, true),
                        new Def(Ident, "Nombre d'objets", "", null, true),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "commentaire":
                    return new List<Def>
                    {
                        new Def("Commentaire", "Texte", "", null, false, true),
                        new Def("Commentaire", "Statut", "Ouvert", new[] { "Ouvert", "Résolu" }),
                        new Def("Commentaire", "Auteur", "", null, true),
                        new Def("Commentaire", "Date", "", null, true),
                        new Def("Commentaire", "Vue", "", null, true),
                        new Def("Commentaire", "Cible", "", null, true)
                    };
                case "famille":
                    return new List<Def>
                    {
                        new Def("Famille", "Catégorie", "Équipements électriques"),
                        new Def("Électricité", "Charge apparente (VA)", ""),
                        new Def("Famille", "Paramètres", "L=0.6;H=0.8;P=0.25", null, false, true),
                        new Def("Famille", "Parties", "0|0|0|L|P|H|#B8C0CC", null, false, true)
                    };
                case "infosprojet":
                    return new List<Def>
                    {
                        new Def("Projet", "Nom du projet", ""),
                        new Def("Projet", "Numéro du projet", ""),
                        new Def("Projet", "Client", ""),
                        new Def("Projet", "Adresse", ""),
                        new Def("Projet", "Statut du projet", ""),
                        new Def("Projet", "Date d'émission du projet", ""),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "classification":
                    return new List<Def>
                    {
                        new Def("Facteur de demande", "Méthode", "Constante", new[] { "Constante", "Par charge" }),
                        new Def("Facteur de demande", "Facteur de demande (%)", "100"),
                        new Def("Facteur de demande", "Tranches (VA=%)", "0=100"),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "circuit":
                    return new List<Def>
                    {
                        new Def("Circuit", "Tableau", "", null, true),
                        new Def("Circuit", "Numéro de circuit", "", null, true),
                        new Def("Circuit", "Nom du circuit", "", null, true),
                        new Def("Circuit", "Nom de la charge", ""),
                        new Def("Circuit", "Notes du circuit", ""),
                        new Def("Circuit", "Réserve", "Non", new[] { "Non", "Oui" }),
                        new Def("Circuit", "Verrouillé", "Non", new[] { "Non", "Oui" }),
                        new Def("Charges", "Charge de la réserve (VA)", ""),
                        new Def("Circuit", "Type de système", "Force", new[] { "Force", "Éclairage", "Autre" }),
                        new Def("Électricité", "Tension (V)", "230"),
                        new Def("Électricité", "Nombre de pôles", "1", new[] { "1", "2", "3" }),
                        new Def("Électricité", "Phase", "L1", new[] { "L1", "L2", "L3", "L1-L2-L3" }),
                        new Def("Charges", "Charge apparente (VA)", "", null, true),
                        new Def("Charges", "Courant apparent (A)", "", null, true),
                        new Def("Charges", "Charge apparente L1 (VA)", "", null, true),
                        new Def("Charges", "Charge apparente L2 (VA)", "", null, true),
                        new Def("Charges", "Charge apparente L3 (VA)", "", null, true),
                        new Def("Charges", "Facteur de puissance", ""),
                        new Def("Charges", "État du facteur de puissance", "Retard", new[] { "Retard", "Avance" }),
                        new Def("Charges", "Puissance active (W)", "", null, true),
                        new Def("Charges", "Courant actif (A)", "", null, true),
                        new Def("Charges", "Classification de charge", ""),
                        new Def("Charges", "Facteur de demande (%)", "", null, true),
                        new Def("Charges", "Charge estimée (VA)", "", null, true),
                        new Def("Charges", "Nombre d'éléments", "", null, true),
                        new Def("Protection", "Calibre (A)", ""),
                        new Def("Protection", "Cadre (A)", ""),
                        new Def("Protection", "Contrôle", "", null, true),
                        new Def("Câblage", "Longueur (m)", "", null, true),
                        new Def("Câblage", "Section (mm²)", ""),
                        new Def("Câblage", "Matériau du conducteur", "Cuivre", new[] { "Cuivre", "Aluminium" }),
                        new Def("Câblage", "Lignes en parallèle", "1"),
                        new Def("Câblage", "Conducteurs de phase", "", null, true),
                        new Def("Câblage", "Conducteurs de neutre", ""),
                        new Def("Câblage", "Conducteurs de terre", ""),
                        new Def("Câblage", "Nombre de conducteurs", "", null, true),
                        new Def("Câblage", "Section retenue (mm²)", "", null, true),
                        new Def("Câblage", "Chute de tension (V)", "", null, true),
                        new Def("Câblage", "Chute de tension (%)", "", null, true),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "jeu":
                    return new List<Def>
                    {
                        new Def(Ident, "Planches", ""),
                        new Def(Ident, "Masquer les repères non référencés", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Remplacer la demi-teinte par des lignes fines", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Masquer les limites de cadrage", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Liens de vue en bleu", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Masquer les lignes coïncidentes", "Non", new[] { "Non", "Oui" }),
                        new Def(Ident, "Combiner en un seul PDF", "Oui", new[] { "Oui", "Non" }),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "revision":
                    return new List<Def>
                    {
                        new Def(Ident, "Numéro", "", null, true),
                        new Def("Révision", "Date", ""),
                        new Def("Révision", "Description", ""),
                        new Def("Révision", "Émise à", ""),
                        new Def("Révision", "Émise par", ""),
                        new Def("Révision", "Émise", "Non", new[] { "Non", "Oui" }),
                        new Def("Révision", "Affichage", "Nuage et repère", new[] { "Nuage et repère", "Repère", "Aucun" }),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "annotation":
                    return new List<Def>
                    {
                        new Def("Annotation", "Type", "", null, true),
                        new Def("Nuage de révision", "Révision", ""),
                        new Def("Nuage de révision", "Sens des arcs", "Extérieur", new[] { "Extérieur", "Intérieur" }),
                        new Def("Altitude", "Affichage", "Haut", new[] { "Haut", "Bas", "Haut et bas" }),
                        new Def("Altitude", "Base relative", "Projet"),
                        new Def("Altitude", "Repère", ""),
                        new Def("Annotation", "Texte", "", null, false, true),
                        new Def("Annotation", "Vue", "", null, true),
                        new Def("Étiquette", "Paramètre affiché", ""),
                        new Def("Étiquette", "Cible", "", null, true)
                    };
                case "lentille":
                    return new List<Def>
                    {
                        new Def("Lentille", "Catégories visibles", "", null, false, true),
                        new Def("Lentille", "Catégories masquées", "", null, false, true),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
                case "lien":
                    return new List<Def>
                    {
                        new Def("Lien", "Chemin du fichier (.dbim)", ""),
                        new Def("Lien", "Visible", "Oui", OuiNon),
                        new Def("Position", "Décalage X (m)", "0"), new Def("Position", "Décalage Y (m)", "0"), new Def("Position", "Décalage Z (m)", "0"),
                        new Def("Apparence", "Couleur", "#7C8DA6"), new Def("Apparence", "Opacité (%)", "35"),
                        new Def(Ident, "Modifié par", "", null, true)
                    };
            }
            return new List<Def>();
        }

        /// <summary>Projet de départ logique pour un BE : niveaux nommés (RDC, R+1…, Toiture) à la bonne altitude, un plan par niveau, une vue 3D, une nomenclature des équipements et une planche A3 avec le plan du RDC.</summary>
        public static Projet NeufLogique(string nom, int etages, double hauteur)
        {
            var p = Neuf();
            p.Nom = string.IsNullOrWhiteSpace(nom) ? "Nouveau projet" : nom;
            etages = Math.Max(1, Math.Min(30, etages)); hauteur = hauteur < 2 ? 3 : hauteur;
            p.Items.RemoveAll(x => x.Genre == "niveau" || x.Genre == "vue");
            Func<double, string> n = v => Math.Round(v, 3).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            var noms = new List<string>();
            for (int i = 0; i < etages; i++) noms.Add(i == 0 ? "RDC" : "R+" + i);
            noms.Add("Toiture");
            Item planRdc = null;
            for (int i = 0; i < noms.Count; i++)
            {
                var nv = new Item { Genre = "niveau", Nom = noms[i] };
                nv.Params["Altitude (m)"] = n(i * hauteur); nv.Params["Décalage interne (m)"] = "0";
                p.Items.Add(nv);
                var pl = new Item { Genre = "vue", Nom = "Plan - " + noms[i] };
                pl.Params["Type de vue"] = "Plan"; pl.Params["Niveau"] = noms[i]; pl.Params["Hauteur de coupe (m)"] = n(Math.Min(1.2, hauteur * 0.4)); pl.Params["Profondeur de vue (m)"] = n(hauteur); pl.Params["Style d'affichage"] = "Lignes cachées"; pl.Params["Échelle de la vue"] = "1:100";
                p.Items.Add(pl);
                if (i == 0) planRdc = pl;
            }
            var v3 = new Item { Genre = "vue", Nom = "Vue 3D" };
            v3.Params["Type de vue"] = "3D"; v3.Params["Style d'affichage"] = "Lignes cachées";
            p.Items.Add(v3);
            var ln = new Item { Genre = "liste", Nom = "Nomenclature des équipements" };
            ln.Params["Source"] = "Tous"; ln.Params["Catégorie Revit"] = "Équipements électriques"; ln.Params["Colonnes"] = "Famille,Catégorie,L,H,P"; ln.Params["Regrouper par"] = "Famille";
            p.Items.Add(ln);
            var pn = new Item { Genre = "planche", Nom = "Plan " + noms[0] + " - A3" };
            pn.Params["Format"] = "A3";
            pn.Params["Vues placées (id|x|y|largeur|hauteur en mm)"] = planRdc.Id + "|210|148|380|250";
            p.Items.Add(pn);
            return p;
        }

        public static Projet Neuf()
        {
            var p = new Projet();
            Action<string, string, string, string, string, string> bloc = (nom, type, lx, ly, lz, couleur) =>
            {
                var b = new Item { Genre = "bloc", Nom = nom };
                b.Params["Type"] = type; b.Params["Longueur X (m)"] = lx; b.Params["Longueur Y (m)"] = ly; b.Params["Hauteur (m)"] = lz; b.Params["Couleur"] = couleur;
                p.Items.Add(b);
            };
            bloc("Armoire électrique", "Équipement", "0.8", "0.4", "2.0", "#4A90D9");
            bloc("Luminaire", "Équipement", "0.6", "0.6", "0.1", "#F2D45C");
            bloc("Prise", "Équipement", "0.1", "0.1", "0.1", "#7B61FF");
            var cdc = new Item { Genre = "bloc", Nom = "CDC 300x60" };
            cdc.Params["Type"] = "CDC"; cdc.Params["Largeur CDC (m)"] = "0.3"; cdc.Params["Hauteur CDC (m)"] = "0.06"; cdc.Params["Couleur"] = "#E8A33D";
            p.Items.Add(cdc);
            foreach (var nv in new[] { Tuple.Create("Niveau 0", "0"), Tuple.Create("Niveau 1", "3") })
            {
                var n = new Item { Genre = "niveau", Nom = nv.Item1 };
                n.Params["Altitude (m)"] = nv.Item2;
                p.Items.Add(n);
                var v = new Item { Genre = "vue", Nom = "Plan - " + nv.Item1 };
                v.Params["Type de vue"] = "Plan"; v.Params["Niveau"] = nv.Item1; v.Params["Hauteur de coupe (m)"] = "3.5"; v.Params["Profondeur de vue (m)"] = "4.5"; v.Params["Style d'affichage"] = "Lignes cachées";
                p.Items.Add(v);
            }
            return p;
        }
    }
}
