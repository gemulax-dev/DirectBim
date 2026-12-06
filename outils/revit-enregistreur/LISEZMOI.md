# Enregistreur de comportement de Revit

**Pourquoi** : DirectBIM doit se comporter *comme* Revit (Aligner, Miroir, Décaler, Déplacer, Tourner…). Les DLL de Revit ne disent que les noms des fonctions, pas ce que font les commandes (le code est natif et protégé). On ne le décompile pas : on **observe** ce que Revit fait, en notant l'état des éléments avant/après chaque modification. Ce sont des mesures, pas du code Autodesk.

**Ce que ça note** (en mètres) : position/rotation, extrémités des murs et lignes, repère et miroir des familles, épaisseur des murs, boîte englobante et faces verticales planes ; avec le nom de la commande Revit (« Align », « Move »…).

## Installation (une fois, avec ton Claude Code sur le PC qui a Revit 2027)
Colle ceci à ton Claude Code :
> Dans le dépôt DirectBim, dossier `outils/revit-enregistreur`, compile `DirectBimEnregistreur.csproj` en add-in Revit 2027 (adapte la cible et les références comme dans ExecuteBim, corrige les erreurs de compilation éventuelles sans changer la logique), puis installe le `.addin` dans `%APPDATA%\Autodesk\Revit\Addins\2027` avec le bon chemin de la DLL. Pousse sur `main` les corrections de compilation.

## Utilisation
1. Ouvre un **petit projet d'essai** dans Revit (quelques murs, un chemin de câbles, deux familles ; pas la maquette complète).
2. Onglet « Enregistreur DirectBIM » > **Marque** : choisis l'essai que tu vas faire.
3. Fais la commande normalement (ex. Aligner).
4. Les fichiers sont dans `Documents\DirectBIM-enregistrement\*.jsonl`. Envoie-moi le fichier (ou colle-le dans le dépôt).

## Essais utiles (une marque par essai)
- Aligner, faces **parallèles** (deux murs, deux familles).
- Aligner, faces **non parallèles** (ex. chemin de câbles incliné sur un mur droit).
- Aligner l'**extrémité d'un mur** sur une ligne ou un autre mur.
- Aligner avec **Ctrl** (plusieurs éléments), avec **Verrou** (cadenas).
- Puis Miroir (axe existant, axe tracé), Décaler (distance, copie), Déplacer, Tourner, Copier.

## Lecture
`python3 analyser.py fichier.jsonl [essai]` résume ce qui a bougé : déplacement, rotation, prolongement, faces avant/après.
