# DirectBIM : garde-fou de cap (à relire au début de chaque session et avant chaque tâche)

## Objectif
DirectBIM est un logiciel BIM autonome qui doit remplacer Revit (concurrencer Revit dans son entièreté), avec la main mise totale sur le code et le vocabulaire (tout mot affiché vient de Lexique.cs). Concept phare : Liveswarm (un curseur coloré par utilisateur/agent, en direct, sans « synchroniser »).
Revit et ExecuteBim ne sont qu'un PONT TEMPORAIRE pour récupérer des maquettes. Ne jamais passer du temps à perfectionner l'export Revit ou à analyser le contenu d'un export Revit : tout ce qui compte se construit et se crée NATIVEMENT dans DirectBIM.

## Priorités (ordre accepté)
planches + export PDF, coupes (tracées dans DirectBIM), modélisation, nomenclatures, IFC ; domaine électrique d'abord ; l'objectif reste « tout Revit ».

## Règles de travail
- Avant chaque tâche : se demander « est-ce que ça rapproche DirectBIM de remplacer Revit ? » Sinon, s'arrêter.
- Se recadrer seul : ne jamais attendre que l'utilisateur ait à reprendre.
- Détecter soi-même les erreurs : compiler (SDK dotnet, -p:EnableWindowsTargeting=true) et tester via la CI Windows (branche ci, résultats sur ci-resultats) avant toute livraison ; regarder les captures. Ne pas demander à l'utilisateur de tester ce qui peut être testé ici.
- Garder les choses simples, sobres, minimalistes. Charte : Noir #0B0B0D, Rouge REC #F00020, Blanc #FFFFFF, Gris technique #85858D, gris clair #DDE1E6 (en-têtes).
- Fin de chaque message : « Ce qu'il me manque » (besoins). Ne PAS proposer la suite sauf demande explicite.
- Sécurité : jamais de jeton GitHub dans un fichier, dépôt, git config ou mémoire ; seulement par variable d'environnement.
