# DirectBIM (début)

Logiciel BIM autonome pour Windows, simple et en direct. **Concept phare : un curseur par utilisateur, visible en direct** (inspiré de Liveswarm).

## Lancer
Double-clic sur `Lancer.bat` (compile puis ouvre DirectBIM). SDK .NET 10 nécessaire. Ensuite : `bin\Release\net10.0-windows\DirectBIM.exe`.

## 1. Choisir son utilisateur
Au démarrage : cartes de profils (icône + pseudo + couleur). Clic = tu entres. Clic droit sur une carte = supprimer.
« + Nouveau profil » : pseudo, icône rigolote, couleur de curseur, et
- **hors ligne** : tout reste sur ce PC
- **en ligne** : un dossier partagé (OneDrive, serveur du bureau…). Tous ceux qui ont le même dossier se voient, avec leurs curseurs, et partagent le même projet (`projet.dbim` enregistré tout seul). Les vrais comptes sur Internet viendront plus tard.

## 2. Arborescence de projet
À gauche : Projet > dossiers > objets. « + Dossier » crée un dossier dans le dossier sélectionné. Les nouveaux objets vont dans le dossier sélectionné. Le champ « Dossier » d'un objet permet de le ranger ailleurs (ex. `Bâtiment A/Niveau 1`).

## 3. Curseurs en direct
- Ton curseur suit ta souris dans la 3D ; les autres le voient avec ton icône et ton pseudo.
- Quand quelqu'un crée, déplace ou modifie un objet, son curseur va sur l'objet puis l'action s'applique chez tout le monde.
- « Démo agents » joue trois agents pour voir le principe.

## Faire agir un agent ou un script
Écrire des lignes JSON à la fin de `events.jsonl` (dans le dossier de l'espace : `%APPDATA%\DirectBIM\local` hors ligne, ou le dossier partagé) :
```
{"Qui":"Agent CDC","Icone":"🛠","Couleur":"#00A99D","Action":"creer","Id":"c1","Nom":"CDC A","Type":"cdc","X":1,"Y":0,"Z":2.5,"X2":9,"Y2":0,"Z2":2.5}
{"Qui":"Agent CDC","Action":"deplacer","Id":"c1","X":1,"Y":2,"Z":2.5}
{"Qui":"Agent CDC","Action":"param","Id":"c1","Cle":"Code mire","Valeur":"C120"}
{"Qui":"Agent CDC","Action":"supprimer","Id":"c1"}
```

## Limites
Pas d'IFC, de plans ni de familles. Si deux personnes modifient le même objet au même instant, la dernière action gagne. Non compilé par moi.

## Nouveau : panneau Propriétés + arborescence par genres

À droite : un panneau de propriétés comme Revit (sections repliables, lignes grisées = lecture seule, liste des éléments du même genre en haut, bouton **Appliquer** ou Entrée).

Dans l'arborescence : 🎥 Vues · 🏷 Légendes · 📋 Listes · 📄 Planches · 🧱 Blocs · 🧩 Ensembles · 🔗 Liens, puis 🧊 Objets (dossiers).
Bouton **+ Ajouter ▾** pour en créer. Double-clic :
- Vue : la caméra va à la position enregistrée (une nouvelle vue mémorise ta position actuelle)
- Liste : tableau des objets (source, colonnes, filtre, tri) + export CSV
- Lien : (re)charge la maquette .dbim liée, en transparence

Le vocabulaire est modifiable : `%APPDATA%\DirectBIM\lexique.json` (champ « Singulier », « Pluriel », « Icone »).
Les profils du même projet partagent tout en direct, comme les objets.

## Application (plus besoin de Lancer.bat)
Double-clique `Installer.bat` une seule fois : il crée `DirectBIM.exe` (avec son logo) dans `%LOCALAPPDATA%\DirectBIM\app`, un raccourci sur le bureau et dans le menu Démarrer. Lance-le, clic droit sur l'icône dans la barre des tâches, « Épingler ». Relance `Installer.bat` après chaque mise à jour du code.

## Moteur 3D (v4)
La vue 3D est maintenant un vrai moteur GPU (WebGL dans l'application, via Microsoft Edge WebView2 et three.js). Il faut Internet au premier lancement (téléchargement de la bibliothèque 3D) et WebView2 (déjà présent sur Windows 11).
- Navigation : clic gauche = tourner, clic droit = déplacer, molette = zoom sur le curseur, Z Q S D A E = voler.
- Si un fichier `xxx.dbim.geo` existe à côté du `.dbim` (créé par le bouton « Vers DirectBIM » d'ExecuteBim), la vraie géométrie Revit est affichée, avec les arêtes. Sinon : boîtes.
- Boutons en haut à droite de la vue : Cadrer, Arêtes, Décor (transparent / masqué / opaque), Grille.

## Édition (socle)
- **Sélection** : clic ; **Ctrl+clic** pour en ajouter. **Déplacer** : glisser une flèche du gizmo (pas réglable, accroché à la grille).
- **Annuler / Refaire** : Ctrl+Z / Ctrl+Y (ou boutons ↶ ↷). **Copier / Coller / Dupliquer** : Ctrl+C / Ctrl+V / Ctrl+D. **Supprimer** : Suppr.
- **Styles** : Ombré, Arêtes, Lignes cachées, Filaire (barre en haut du viewport).
- **Plans** : crée un Niveau (+ Ajouter), puis « Plan de niveau… » ; double-clic sur le plan pour l'ouvrir (« ↩ Retour 3D » pour sortir). L'export Vers DirectBIM crée un niveau et un plan par niveau Revit.
- Limites actuelles : le déplacement d'une géométrie importée est une translation (pas encore de rotation) ; les éléments d'arbre (vues, listes…) ne sont pas encore annulables.

## Extensions
Une extension = une DLL .NET posée dans `%LOCALAPPDATA%\DirectBIM\extensions` qui implémente `IExtension` (`Nom`, `Demarrer(IContexte)`). Le contexte donne le projet, la sélection, `Modifier`, `Creer`, `Supprimer`, `Message`, `AjouterCommande`. Elles apparaissent dans le menu « Extensions ▾ ».

## Raccourcis clavier (deux lettres, comme Revit : tape-les l'une après l'autre)
Les raccourcis marqués ◆ suivent un nom de commande Revit ; je n'ai pas vérifié qu'ils correspondent tous aux lettres de ta version française.

| Outil | Raccourci | | Outil | Raccourci |
|---|---|---|---|---|
| Déplacer ◆ | MV | | Copier ◆ | CO |
| Miroir (axe existant) ◆ | MM | | Miroir (tracer l'axe) ◆ | DM |
| Aligner ◆ | AL | | Décalage ◆ | OF |
| Ligne ◆ | LI | | Rectangle ◆ | RC |
| Tourner ◆ | RO | | Supprimer ◆ | DE |
| Couper/Prolonger en angle ◆ | TR | | Couper/Prolonger un élément | TX |
| Fractionner ◆ | SL | | Réseau ◆ | AR |
| Quadrillage ◆ | GR | | Pièce ◆ | RM |
| Étiquette ◆ | TG | | Épingler ◆ | PN |
| Zoom région ◆ | ZR | | Zoom tout / étendu ◆ | ZE |
| Zoom précédent ◆ | ZP | | Zoom sélection ◆ | ZS |
| Zoom arrière ◆ | ZO | | Masquer / isoler / rétablir ◆ | HH / HI / HR |
| Points d'accroche désactivés ◆ | SO | | Tout sélectionner | Ctrl+A |
| Espace | tourner (la sélection ou l'objet en cours de pose) | | Tab | changer l'objet pointé |

**Points d'accroche** : extrémité (carré), milieu (triangle), intersection (croix), centre (losange), plus proche (trait). Ils s'appliquent à tous les outils de tracé ; SO les désactive.
**Électricité** : sélectionne des appareils → ⚡ Circuit (tableau, numéro, phase, calibre, charge et courant calculés) → 📋 Tableau (nomenclature) / Σ Bilan phases ; ＋ Au circuit, － Hors circuit, ◉ Circuit ?.
**Planches** : une nomenclature se place sur une planche avec « Placer sur une planche » (dans la fenêtre de la nomenclature).
**IFC** : Fichier → Exporter IFC.

**Chemins de câbles** : « Section CDC » (ruban, Créer) fixe la largeur x hauteur (mm) et l'altitude du centre pour les prochains tracés (Tracer CDC). Les valeurs restent modifiables ensuite dans les propriétés ; la famille « Chemin de câbles à échelle » et les paramètres Largeur/Hauteur/Altitude servent aux nomenclatures. **Filtrer** (ruban, Modifier) ne garde dans la sélection qu'une catégorie.

**Exporter planches** (ruban, Fichier) écrit un PDF par planche du projet dans le dossier choisi (fichiers nommés « numéro-nom »). **Jeu en un PDF** écrit toutes les planches dans un seul fichier, une page par planche, dans l'ordre des numéros.

**Numéro de détail** : chaque vue placée sur une planche reçoit un numéro (son rang de pose, ou la valeur de « Numéro de détail » dans ses propriétés), affiché au début de son titre sur la planche ; dans les plans, la tête du repère de coupe montre alors ce numéro en haut et le numéro de la planche en bas.

**Altitude** (ruban, Annoter) : on clique un objet dans un plan puis l'emplacement du texte ; la cote affiche le haut de l'objet (réglable : bas, haut et bas, relatif à un niveau, avec un repère) et suit l'objet s'il bouge.

**Facteurs de demande** : créer des « Classifications de charge » (menu d'ajout de l'arbre) nommées comme les types de système des circuits (Éclairage, Force, Autre) ou choisies dans le paramètre « Classification de charge » d'un circuit ; chaque classification a un facteur constant (%) ou, par charge, des tranches « seuil VA = % » (le pourcentage du seuil le plus haut atteint s'applique à la charge totale de la classification dans le tableau). Les circuits et les appareils reçoivent « Facteur de demande (%) » et « Charge estimée (VA) » ; les tableaux et bilans ont une colonne « Σ Charge estimée (VA) ». Les valeurs des facteurs sont à saisir selon ta norme : rien n'est codé en dur.

**Colonnes calculées** : dans les propriétés d'une nomenclature, « Colonnes calculées » accepte « Nom=formule ; Nom=%[Colonne] », par exemple `Double=[Σ Surface (m²)]*2 ; Part=%[Σ Surface (m²)]`. Une formule utilise les colonnes de la nomenclature entre crochets, + - * / et parenthèses, round, roundup, rounddown, sqrt, abs et pi ; `%[Colonne]` donne la part de chaque ligne dans le total.

**Plan de couleurs** (ruban, à côté de Pièce) colore les pièces du plan ouvert par nom ou par département (paramètre de vue « Schéma de couleurs ») et dessine la légende ; le bouton **Département** renseigne le département des pièces sélectionnées. Le PDF reprend les couleurs.

**Révisions** (ruban, Annoter) : **Révision** crée une révision (numéro, date, description), **Nuage de révision** dessine un rectangle dans un plan (deux clics) rattaché à la révision en cours, **Émettre** marque les révisions en cours comme émises (le prochain nuage demandera une nouvelle révision). Le tableau de révisions s'affiche au-dessus du cartouche de la planche (réglage « Révisions affichées » : nuages des vues, toutes, aucune) et dans le PDF. La nomenclature « Liste des planches » (ruban Nomenclature) donne une ligne par planche avec sa dernière révision.

**Murs** (ruban) : « Type de mur » fixe l'épaisseur et la hauteur, « Justification » choisit la ligne de justification (axe, face extérieure, face intérieure) pour les prochains tracés.

**Élévations** (ruban, Vue, Créer) crée les quatre vues Nord, Sud, Est, Ouest autour du modèle ; ce sont des coupes que l'on règle ensuite dans « Plan de coupe ».

**Chemins de câbles** : « Tracer CDC » trace un parcours (clic pour chaque point, clic droit ou Échap pour finir). Partir de l'extrémité d'un chemin existant reprend sa section et son altitude ; partir du milieu d'un chemin reprend son altitude et forme un té. Change l'altitude avec « Section CDC » pendant le tracé : une montée (ou descente) est posée avant de continuer. Espace coupe ou rétablit l'héritage. Les coudes, tés, croix et transitions sont posés automatiquement (nomenclature « Raccords de chemins de câbles »). « Parcours » sélectionne tout le parcours relié au chemin sélectionné et donne sa longueur.

## Plan de plafond
Ruban, groupe « Créer » : « Plan de plafond » (choisis le niveau). C'est un plan qui regarde vers le haut : la propriété « Sens de vue » vaut « Vers le haut », « Hauteur de coupe » est l'altitude du plan de coupe au-dessus du niveau et « Profondeur de vue » la hauteur visible au-dessus. Les luminaires et les plafonds du niveau apparaissent ; les plafonds sont dessinés en contour fin. Les valeurs de départ (1,2 m et 2,5 m) sont les miennes, pas celles de Revit.
