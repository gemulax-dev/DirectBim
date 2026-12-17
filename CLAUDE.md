# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

# DirectBIM : garde-fou de cap (à relire au début de chaque session et avant chaque tâche)

## Objectif
DirectBIM est un logiciel BIM autonome qui doit remplacer Revit (concurrencer Revit dans son entièreté), avec la main mise totale sur le code et le vocabulaire (tout mot affiché vient de Lexique.cs). Concept phare : Liveswarm (un curseur coloré par utilisateur/agent, en direct, sans « synchroniser »).
Revit et ExecuteBim ne sont qu'un PONT TEMPORAIRE pour récupérer des maquettes. Ne jamais passer du temps à perfectionner l'export Revit ou à analyser le contenu d'un export Revit : tout ce qui compte se construit et se crée NATIVEMENT dans DirectBIM.

## Priorités (ordre accepté)
planches + export PDF, coupes (tracées dans DirectBIM), modélisation, nomenclatures, IFC ; domaine électrique d'abord ; l'objectif reste « tout Revit ».

## Règles de travail
- **Autonomie** : sur DirectBIM, Claude travaille seul ; l'utilisateur observe. Corriger soi-même les incohérences, compiler, lancer l'autotest, faire les commits et pousser sans demander. Ne demander l'avis de l'utilisateur que pour un vrai choix de direction du logiciel ou une action irréversible (ex. réécrire l'historique, `push --force` sur `main`, supprimer des données de l'utilisateur).
- **Comportement de Revit** : ne jamais le deviner. Pour toute commande « comme Revit » (Aligner, Miroir, Décaler…), s'appuyer d'abord sur l'aide officielle Autodesk (WebSearch) puis sur les enregistrements réels (`outils/revit-enregistreur`, essais listés dans `BESOINS.md`). Sans référence, le dire explicitement dans la réponse au lieu de présenter une supposition comme un fait.
- Avant chaque tâche : se demander « est-ce que ça rapproche DirectBIM de remplacer Revit ? » Sinon, s'arrêter.
- Se recadrer seul : ne jamais attendre que l'utilisateur ait à reprendre.
- Détecter soi-même les erreurs : compiler (SDK dotnet, -p:EnableWindowsTargeting=true) et tester via la CI Windows (branche ci, résultats sur ci-resultats) avant toute livraison ; regarder les captures. Ne pas demander à l'utilisateur de tester ce qui peut être testé ici.
- Garder les choses simples, sobres, minimalistes. Charte : Noir #0B0B0D, Rouge REC #F00020, Blanc #FFFFFF, Gris technique #85858D, gris clair #DDE1E6 (en-têtes).
- Fin de chaque message : « Ce qu'il me manque » (besoins) puis le pourcentage de suivi du projet (tableau de `AVANCEMENT.md`, à mettre à jour à chaque livraison). Ne PAS proposer la suite sauf demande explicite.
- Sécurité : l'authentification GitHub passe par Git Credential Manager (`credential.helper=manager`, déjà connecté au compte sur ce PC) : aucun jeton à demander. Ne jamais écrire de jeton dans un fichier, le dépôt, git config ou la mémoire.

## Documents à lire
- `ARCHITECTURE.md` : pile, rôle de chaque fichier, formats `.dbim` / `.dbim.geo`, règles du moteur 3D, outils de test. **À lire en premier.**
- `REVIT_MAP.md` : domaines de Revit à couvrir. `BESOINS.md` : ce qui reste à obtenir de Revit. `LISEZMOI.md` : guide utilisateur (format des événements `events.jsonl` pour agents/scripts).
- Tenir `ARCHITECTURE.md` à jour quand un fichier ou un format change.

## Commandes
Projet unique `DirectBIM.csproj` (WPF, net10.0-windows), pas de solution ni de projet de tests unitaires.
- Compiler : `dotnet build -c Release` (ajouter `-p:EnableWindowsTargeting=true` hors Windows). Sortie : `bin\Release\net10.0-windows\DirectBIM.exe`.
- Publier exactement comme l'utilisateur (`Installer.bat`, reproduit par la CI) : `dotnet publish -c Release -r win-x64 --self-contained false -o out`. Vérifier avec les SDK 10 **et** 11.0.100 (les deux sont installés sur ce poste).
- Autotest (le seul « test ») : `DirectBIM.exe --test <projet.dbim> <dossier-sortie>`, ex. `out\DirectBIM.exe --test tests\real.dbim result`. Pas d'écran des profils ; écrit `etape-*.txt` à chaque étape, `rapport.txt` (temps, blocages, PDF de planche) et `erreurs.txt` (exceptions non gérées), puis se ferme. Les étapes sont une machine à états dans `Autotest.cs` : y ajouter une étape pour toute nouvelle fonction à vérifier.
- Test de chaque bouton (vrais clics de souris) : pousser sur la branche `boutons` (workflow `boutons.yml`), résultats sur `boutons-resultats` (`boutons/boutons.txt`). À lancer après toute modification de l'interface : « vérifié » veut dire que le bouton répond à un clic, pas seulement que la fonction calcule juste.
- CI Windows : pousser sur la branche `ci` (workflow `.github/workflows/fenetre.yml`, maquette `tests/real.dbim[.geo]`) ; captures + rapport renvoyés sur `ci-resultats` (`git fetch origin ci-resultats`). Authentification par Git Credential Manager, sans jeton.
- `tools/verifier.sh` + `tools/test_page.py` : vérification de la page three.js dans Chrome headless (environnement Linux, chemins `/opt/dotnet`, `/tmp/...`).
- Identité Git du dépôt (config locale) : `gemulax-dev` / adresse noreply GitHub ; ne pas la remplacer par l'adresse e-mail personnelle.
- Sur ce poste Windows, si `git` n'est pas reconnu (PATH pas encore rechargé), utiliser `& "C:\Program Files\Git\cmd\git.exe"`.

## Architecture (vue d'ensemble)
- **Une seule classe `Fenetre` en `partial`** répartie sur `Fenetre.cs`, `FenetreArbre.cs`, `FenetreEdition.cs`, `Ruban.cs`, `Idees.cs`, `Planches.cs`, `Autotest.cs`, `BarreTitre.cs`… Chercher une méthode dans tous les `*.cs` de la racine. Le csproj compile `*.cs` de la racine seulement (`EnableDefaultCompileItems=false`) : un fichier dans un sous-dossier ne sera pas compilé.
- **Interface WPF construite en C#, sans XAML.**
- **Vue 3D/plan = page web** : `PageWeb.cs` contient toute la page three.js dans une chaîne brute C# (`"""…"""`) ; `Vue3D.cs` est le pont C# ↔ JS (messages JSON via WebView2, géométrie en base64 par morceaux). Modifier le JS = modifier cette chaîne ; `verifier.sh` l'extrait par regex, garder un seul bloc `"""`.
- **Modèle** : `Projet` (`Modele.cs`, sérialisé tel quel en `.dbim`) → `Objet` (géométrie en mètres, `Dossier` = « Niveau/Catégorie », `Params`) et `Item` (`Elements.cs` : éléments non géométriques distingués par `Genre` : niveau, vue, liste, planche, lentille, commentaire… avec leurs schémas de paramètres dans `Elements.cs`, noms affichés dans `Lexique.cs`, surchargeables par `%APPDATA%\DirectBIM\lexique.json`).
- **Collaboration en direct par fichiers** : chaque modification est un `Evenement` ajouté à `events.jsonl` dans le dossier de l'espace (local `%APPDATA%\DirectBIM\local` ou dossier partagé) et relu par les autres ; présence/curseurs dans `presence/<id>.json`. Toute nouvelle action modifiant le projet doit passer par ce flux (et par annuler/refaire de `FenetreEdition.cs`) pour rester Liveswarm.
- **Planches** (`Planches.cs`) : `FenetrePlanche` (format, cartouche, vues placées) et `PdfMini`, écrivain PDF maison sans dépendance.
- **Extensions** (`Extensions.cs`) : DLL implémentant `IExtension`, chargées depuis `%LOCALAPPDATA%\DirectBIM\extensions`.
- Seule dépendance NuGet : `Microsoft.Web.WebView2`. Erreurs journalisées dans `%APPDATA%\DirectBIM\erreur.txt`.
- Le code de la page 3D est dans Ressources/page.html : lancer tools/verifier-js.sh (syntaxe JS) avant la CI.

- Avant la CI : `sh tools/verifier-js.sh` (syntaxe JS de la page 3D + numéros de phase uniques dans Autotest.cs).
