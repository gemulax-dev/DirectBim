# BESOINS — ce qu'il faut de Revit, en une fois

## DLL Revit
Aucune de plus. `RevitAPI.dll` et `RevitAPIUI.dll` (Revit 2027) suffisent : ExecuteBim lit tout le modèle avec ces deux-là. DirectBIM, lui, n'a besoin d'aucune DLL Revit.

## Données déjà exportées (ExecuteBim → DirectBIM)
Objets + géométrie (niveau de détail Élevé), niveaux (altitude, décalage), vues (plans avec plage de vue, plafonds, 3D, coupes, élévations, détails, légendes), nomenclatures (colonnes, catégorie, filtres, tri), planches, dossiers du navigateur.

## Données à ajouter dans ExecuteBim (un seul passage, sur demande)
1. Remplacements de visibilité/graphismes par vue (catégories, lignes, motifs, transparence, demi-teinte, niveau de détail) et filtres de vue.
2. Zone cadrée et échelle de chaque plan.
3. Planches : cartouche, vues placées (position, taille), numéro, révision.
4. Annotations : cotes, textes, étiquettes, repères.
5. Familles : géométrie 2D de symboles, paramètres, types.
6. Phases, sous-projets, jeux de sélection, groupes.

## Côté écran (Revit 2027)
Captures d'une planche avec cartouche, d'une coupe, d'un plan complet annoté.

## Vocabulaire
Tous les mots affichés par DirectBIM sont dans `Lexique.cs` : les renommer, c'est modifier ce seul fichier.
