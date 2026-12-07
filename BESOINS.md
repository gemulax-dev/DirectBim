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

## Comportement exact des commandes de Revit (essais enregistrés)
DirectBIM ne doit jamais deviner ce que fait une commande de Revit. Les essais se font avec `outils/revit-enregistreur` (voir son LISEZMOI) : faces parallèles / non parallèles / extrémité de mur pour Aligner, puis Miroir, Décaler, Déplacer, Tourner, Copier. Chaque essai reçu devient un test de conformité.

## Chemins de câbles : écarts avec Revit (remarque de l'utilisateur, 2026-12-07)
L'utilisateur dit que le CDC « n'est pas du tout comme sur Revit » : détails à obtenir (pose en 2 clics avec raccords automatiques coudes/tés, largeur/hauteur/décalage depuis le type, pente, justification, étiquettes…). Rien deviné : à documenter depuis l'aide Autodesk « Cable Tray » puis enregistreur.

- **Jonctions d'angle (murs et chemins de câbles)** : dans le plan, deux murs (ou deux CDC) de même largeur qui se rejoignent par leurs extrémités sont raccordés en onglet (coin extérieur comblé). Le coude réel de Revit (rayon de courbure, raccords paramétrés, jonction en T/croix) n'est pas reproduit : à enregistrer avec `outils/revit-enregistreur` (plan, niveau de détail moyen et fin) pour comparer.

- **Élévations** : `CreerElevations()` crée quatre coupes (Nord, Sud, Est, Ouest) hors de l'emprise du modèle, chacune regardant vers la façade du côté indiqué depuis l'extérieur. Hypothèse non vérifiée : dans Revit, le nom d'une élévation est celui de la façade montrée (à confirmer avec l'aide Autodesk ou un enregistrement ; Revit pose aussi les repères d'élévation dans le plan, ici les vues sont des coupes).

- **Chemins de câbles : tracé intelligent (Cdc.cs)**. Sources Autodesk (aide « Draw Cable Tray », « Add Cable Tray Fittings », « Video : Match Size or Elevation », vidéo « Place Cable Tray ») : les raccords sont ajoutés pendant le tracé ; un coude est posé quand il faut ; une transition apparaît quand la largeur change ; pour un tracé vertical on change le décalage et on continue ; Hériter la taille / l'altitude se pilote avec la barre d'espace ; un coude se transforme en té avec le « + ». Reproduit : héritage (Espace), montée/descente, té par coupure du tronçon, coude horizontal/vertical, transition, croix, nomenclature des raccords.
  Suppositions à confirmer par enregistrement : (1) l'héritage est actif par défaut (dans Revit, il se déclenche avec la barre d'espace ou les commandes Hériter) ; (2) un parcours se termine au clic droit ou à Échap (le menu contextuel du clic droit de Revit n'est pas décrit dans l'aide trouvée) ; (3) les raccords sont des données (nomenclature) sans forme 3D : le coude n'a ni rayon ni pièce 3D ; (4) l'emprise en plan d'un tronçon vertical est un rectangle largeur selon Y, hauteur selon X ; (5) un chemin n'est visible dans un plan que s'il est sous la hauteur de coupe (pas encore de « Haut de la vue » séparé comme la plage de vue de Revit).
