using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DirectBim
{
    /// <summary>Un objet de la maquette : équipement (boîte) ou chemin de câbles (segment). Unités : mètres.</summary>
    public class Objet
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 6);
        public string Nom { get; set; } = "Objet";
        public string Type { get; set; } = "equipement";   // equipement | cdc
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        // équipement : dimensions
        public double LX { get; set; } = 0.6;
        public double LY { get; set; } = 0.4;
        public double LZ { get; set; } = 0.8;
        // CDC : point d'arrivée et section
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public double Z2 { get; set; }
        public double Largeur { get; set; } = 0.3;
        public double Hauteur { get; set; } = 0.06;
        public string Couleur { get; set; } = "#4A90D9";
        public string Bloc { get; set; } = "";      // id du bloc (modèle d'objet)
        public string Ensemble { get; set; } = "";  // id de l'ensemble
        public string Dossier { get; set; } = "";   // chemin dans l'arborescence, ex. Bâtiment A/Niveau 1
        public Dictionary<string, string> Params { get; set; } = new Dictionary<string, string>();
        // géométrie importée : id de l'objet d'origine (pour les copies) et centre de l'objet au moment de l'import
        public string Source { get; set; } = "";
        public bool AncreOk { get; set; }
        public double AX { get; set; }
        public double AY { get; set; }
        public double AZ { get; set; }
        public bool Flip { get; set; }    // géométrie importée retournée (miroir)
        public double Rot { get; set; }   // rotation (degrés, autour de la verticale) de la géométrie importée

        public bool EstCdc { get { return Type == "cdc"; } }
    }

    public class Projet
    {
        public string Nom { get; set; } = "Projet";
        public List<Objet> Objets { get; set; } = new List<Objet>();
        public List<string> Dossiers { get; set; } = new List<string>();
        public List<Item> Items { get; set; } = new List<Item>();

        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public static Projet Charger(string chemin)
        {
            return JsonSerializer.Deserialize<Projet>(File.ReadAllText(chemin), Options) ?? new Projet();
        }

        public void Enregistrer(string chemin)
        {
            File.WriteAllText(chemin, JsonSerializer.Serialize(this, Options));
        }
    }

    /// <summary>Une action faite par quelqu'un (une personne, un agent) : une ligne JSON dans le fichier d'événements.</summary>
    public class Evenement
    {
        public string Qui { get; set; } = "Agent";
        public string Couleur { get; set; } = "#E91E63";
        public string Action { get; set; } = "pointer";   // pointer | creer | deplacer | param | supprimer
        public string Id { get; set; } = "";
        public string Nom { get; set; } = "";
        public string Type { get; set; } = "equipement";
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public double Z2 { get; set; }
        public string Cle { get; set; } = "";
        public string Valeur { get; set; } = "";
        public string Source { get; set; } = "";   // identifiant du profil qui a fait l'action (vide = agent)
        public string Icone { get; set; } = "";
        public long T { get; set; }   // heure de l'action (ticks UTC)
    }

    /// <summary>Position en direct d'un utilisateur (un petit fichier par utilisateur dans le dossier presence).</summary>
    public class Presence
    {
        public string Id { get; set; } = "";
        public string Qui { get; set; } = "";
        public string Icone { get; set; } = "";
        public string Couleur { get; set; } = "#E91E63";
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public long T { get; set; }
    }

    /// <summary>Un utilisateur : pseudo, icône, couleur de curseur. Hors ligne (sur ce PC) ou en ligne (espace partagé).</summary>
    public class Profil
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Pseudo { get; set; } = "";
        public string Icone { get; set; } = "🦊";
        public string Couleur { get; set; } = "#E91E63";
        public bool EnLigne { get; set; }
        public string Espace { get; set; } = "";   // dossier partagé (en ligne)

        static string Fichier()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "profils.json");
        }

        public static string DossierLocal()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "local");
        }

        public static List<Profil> Charger()
        {
            try
            {
                if (File.Exists(Fichier()))
                    return JsonSerializer.Deserialize<List<Profil>>(File.ReadAllText(Fichier()), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Profil>();
            }
            catch { }
            return new List<Profil>();
        }

        public static void Enregistrer(List<Profil> l)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Fichier()));
                File.WriteAllText(Fichier(), JsonSerializer.Serialize(l, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
