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

- **Plan de couleurs des pièces (Couleurs.cs)**. Source Autodesk : aide « About Color Schemes » (pièces colorées selon un paramètre, légende des couleurs). Suppositions : seuls « Nom » et « Département » sont proposés (Revit accepte tout paramètre de pièce, avec une légende modifiable) ; palette fixe de 12 couleurs pastel attribuée dans l'ordre alphabétique des valeurs ; remplissage à moitié transparent (écran et PDF) ; la légende est posée au-dessus à gauche des pièces et non librement placée. À confirmer par enregistrement : couleur par défaut des valeurs, comportement de la légende, pièces sans valeur.
- **Révisions (Revisions.cs)**. Sources Autodesk : « Specify the Revisions to Include in a Revision Schedule » (par défaut, le tableau de révisions d'une planche liste les révisions des nuages placés dans les vues de la planche ; on peut en ajouter d'autres, les révisions des nuages sont déjà cochées et en lecture seule), « Revision cloud properties » (révision affectée, numéro, date, émis à, émis par), « Enter Revision Information » (affichage : aucun, repère, nuage et repère, ce dernier par défaut), « Revision Cloud Numbering by Project or by Sheet » (numérotation par projet ou par planche). Suppositions : numérotation par projet uniquement ; le nuage se pose sur la dernière révision non émise (Revit propose la liste des révisions non émises dans les propriétés du nuage) ; « Révisions affichées » = Nuages des vues / Toutes / Aucune (Revit : cases à cocher une par une) ; nuage rectangulaire seulement (Revit : contour libre) ; boucles dessinées en sinusoïde (pas de vrais arcs) ; première révision en bas du tableau (d'après un support de formation, à confirmer) ; repère = triangle numéroté posé au milieu du bord haut. Pas encore : repère de révision libre, tableau de révisions de plusieurs planches à la fois, nomenclature des nuages.
- **Liste des planches** : source « Planches » des nomenclatures, colonnes Numéro, Nom, Format, Indice, Statut, Date, Vues, Dernière révision. Sans source Autodesk consultée pour les champs d'une liste de planches de Revit : colonnes choisies par supposition. La liste est en lecture seule (les planches se modifient dans leurs propriétés).
- **Murs : ligne de justification (Murs.cs)**. Source Autodesk : aide « Wall Location Line » (six lignes de justification ; face extérieure en haut quand le mur est tracé de gauche à droite ; l'âme est le mur lui-même pour une seule couche). DirectBIM n'a qu'une couche : « Axe du mur », « Face extérieure », « Face intérieure ». Pas encore : faces de l'âme, multicouches, retournement du mur.
