using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DirectBim
{
    /// <summary>Un mot de notre vocabulaire : ce que Revit appelle autrement.</summary>
    public class Mot
    {
        public string Singulier { get; set; } = "";
        public string Pluriel { get; set; } = "";
        public string Icone { get; set; } = "";
        public string Revit { get; set; } = "";   // pour mémoire : le mot de Revit
    }

    /// <summary>Notre lexique, modifiable sans toucher au code : %APPDATA%\DirectBIM\lexique.json (créé au premier lancement).</summary>
    public static class Lexique
    {
        public static readonly string[] Codes = { "niveau", "vue", "legende", "liste", "planche", "jeu", "revision", "bloc", "ensemble", "lien", "commentaire", "lentille", "annotation", "famille", "circuit", "classification", "infosprojet" };
        static Dictionary<string, Mot> _mots;

        static string Fichier()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "lexique.json");
        }

        static Dictionary<string, Mot> Defauts()
        {
            return new Dictionary<string, Mot>
            {
                { "niveau", new Mot { Singulier = "Niveau", Pluriel = "Niveaux", Icone = "📏", Revit = "Niveau" } },
                { "vue", new Mot { Singulier = "Vue", Pluriel = "Vues", Icone = "🎥", Revit = "Vue" } },
                { "legende", new Mot { Singulier = "Légende", Pluriel = "Légendes", Icone = "🏷", Revit = "Légende" } },
                { "liste", new Mot { Singulier = "Liste", Pluriel = "Listes", Icone = "📋", Revit = "Nomenclature" } },
                { "planche", new Mot { Singulier = "Planche", Pluriel = "Planches", Icone = "📄", Revit = "Feuille" } },
                { "jeu", new Mot { Singulier = "Jeu de planches", Pluriel = "Jeux de planches", Icone = "🗂", Revit = "Jeu de vues/planches" } },
                { "revision", new Mot { Singulier = "Révision", Pluriel = "Révisions", Icone = "△", Revit = "Révision" } },
                { "bloc", new Mot { Singulier = "Bloc", Pluriel = "Blocs", Icone = "🧱", Revit = "Famille" } },
                { "ensemble", new Mot { Singulier = "Ensemble", Pluriel = "Ensembles", Icone = "🧩", Revit = "Groupe" } },
                { "lien", new Mot { Singulier = "Lien", Pluriel = "Liens", Icone = "🔗", Revit = "Lien Revit" } },
                { "famille", new Mot { Singulier = "Famille", Pluriel = "Familles", Icone = "🧩", Revit = "Famille" } },
                { "classification", new Mot { Singulier = "Classification de charge", Pluriel = "Classifications de charge", Icone = "⚖", Revit = "Classification de charge" } },
                { "infosprojet", new Mot { Singulier = "Informations du projet", Pluriel = "Informations du projet", Icone = "ℹ", Revit = "Informations sur le projet" } },
                { "circuit", new Mot { Singulier = "Circuit", Pluriel = "Circuits", Icone = "⚡", Revit = "Circuit électrique" } },
                { "annotation", new Mot { Singulier = "Annotation", Pluriel = "Annotations", Icone = "📏", Revit = "" } },
                { "commentaire", new Mot { Singulier = "Commentaire", Pluriel = "Commentaires", Icone = "💬", Revit = "" } },
                { "lentille", new Mot { Singulier = "Lentille", Pluriel = "Lentilles", Icone = "🔍", Revit = "Visibilité/Graphismes" } }
            };
        }

        public static Mot De(string code)
        {
            if (_mots == null) Charger();
            Mot m;
            return _mots.TryGetValue(code, out m) ? m : new Mot { Singulier = code, Pluriel = code, Icone = "▫" };
        }

        static void Charger()
        {
            _mots = Defauts();
            try
            {
                if (File.Exists(Fichier()))
                {
                    var lu = JsonSerializer.Deserialize<Dictionary<string, Mot>>(File.ReadAllText(Fichier()), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (lu != null) foreach (var kv in lu) if (_mots.ContainsKey(kv.Key) && kv.Value != null && kv.Value.Singulier.Length > 0) _mots[kv.Key] = kv.Value;
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Fichier()));
                    File.WriteAllText(Fichier(), JsonSerializer.Serialize(_mots, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                }
            }
            catch { }
        }
    }
}
