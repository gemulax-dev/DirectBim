# DirectBIM — architecture (à lire en premier)

**But** : refaire Revit en entier, avec la main totale sur le code. Jamais de limite. Concept phare : curseurs colorés en direct par utilisateur (style Liveswarm). Règle de l'utilisateur : « garde toujours au plus simple ».

## Pile
- Coque WPF (net10.0-windows, `EnableDefaultCompileItems=false`, `<Compile Include="*.cs"/>`) + WebView2 qui héberge une page three.js r160 (`PageWeb.cs`, chaîne brute `PageWeb.Html`).
- Messages C# ↔ JS en JSON (`PostWebMessageAsJson` / `chrome.webview.postMessage`). Géométrie envoyée en base64 par morceaux de 1 500 000 octets (`geo-debut`, `geo`).
- Synchro en direct par fichiers : `events.jsonl` + `presence/<id>.json`. Curseurs calculés en C# et dessinés en DOM dans la page.

## Fichiers
| Fichier | Rôle |
|---|---|
| Modele.cs | `Projet`, `Objet`, `Item`, `Evenement`. `.dbim` = JSON. |
| Elements.cs / Lexique.cs | Schémas des paramètres par genre (bloc, vue, niveau, planche, liste, lien) et vocabulaire. |
| Fenetre.cs | Fenêtre principale, barre d'outils, événements distants, `Afficher()`. |
| FenetreArbre.cs | Arborescence, panneau de propriétés, items, ouverture des vues et plans (`OuvrirVue`). Zone cadrée d'un plan : `ZoneCadree(vue)` lit « Zone cadrée (m) » (xmin,ymin,xmax,ymax), ignorée si « Rogner la vue » = Non ; envoyée dans le champ `crop` du message `plan` (plans de coupe, cadrage et couche vectorielle de page.html). |
| FenetreEdition.cs | Sélection, annuler/refaire (instantanés avant/après), déplacer, copier/coller, niveaux auto. |
| Ifc.cs | Export IFC4 (volumes extrudés, quantités, types IfcWallType / IfcSlabType / IfcDoorType / IfcWindowType / IfcCableCarrierSegmentType, matériaux IfcMaterial via le paramètre « Matériau », circuits en IfcDistributionCircuit). |
| Extensions.cs | API d'extensions (`IExtension`, `IContexte`), chargement des DLL de `%LOCALAPPDATA%\DirectBIM\extensions`. |
| Vue3D.cs | Pont vers la page : scène, géométrie, sélection, plans, caméra, curseurs. `Parasite()` masque les catégories 2D. Vue 3D : message `{t:"3d", box}` ; `box` vient de `BoiteCoupe(vue)` (FenetreArbre.cs : null, "auto" ou six limites) et la page le traduit en six plans de coupe (`boiteCoupe`). |
| PageWeb.cs | Moteur 3D : instancing, arêtes, styles, gizmo, plan (ortho + coupe), picking. |
| Ruban.cs | Ruban (Accueil, Insérer, Vue, Gérer, Extensions), onglets de vues ouvertes ({3D} + plans), barre d'état. |
| Autotest.cs | Mode `--test` pour la CI Windows. Planches : `NomFichierPlanche` (Planches.cs) construit le nom du PDF d'une planche d'après son paramètre « Nom du fichier PDF » (étape « nom de fichier PDF »). `FormatPlanche` (Planches.cs) donne la taille de feuille tournée selon le paramètre « Orientation ».  `HauteurCartouche` (Planches.cs : cartouche + lignes de signature renseignées, partagé par l'écran, le tableau de révisions et le PDF). `TitreVisible` (Planches.cs) décide de l'affichage du titre d'une vue posée (« Afficher le titre », « Ligne sous le titre »). `RotationVue` / `PointTourne` (Planches.cs) : paramètre de vue « Rotation sur la planche », appliqué à l'image, à `DessinerVecteur` / `DessinerVecteurDxf` et à l'aperçu (étape « rotation sur la planche »). |
| FenetreArbre.cs (suite) | `FenetreListe.DeuxColonnes` : mise en page « tableau de répartition » (paramètre « Mise en page des circuits » de la nomenclature, source « Circuits »). |
| Proprietes.cs, Profils.cs, Programme.cs | Panneau, profils utilisateur, démarrage. |

## Formats
- `.dbim` : JSON `{Nom, Objets, Dossiers, Items}`. Objet : position/dimensions en mètres, `Dossier` = "Niveau/Catégorie", `Params`, ancre `AncreOk/AX/AY/AZ` + `Source` (la géométrie réelle est placée par delta centre − ancre).
- `.dbim.geo` : gzip, magic "DBG2". int32 nTypes ; par type : id, nUnits ; par unité : r,g,b,a, nv, ni, float32[nv*3], uint32[ni] ; int32 nInst ; par instance : int32 len + UTF8 objId, int32 typeId, 12 float32 (BasisX, BasisY, BasisZ, Origin).
- Matrice JS (row-major) : `[f0,f3,f6,f9; f1,f4,f7,f10; f2,f5,f8,f11]`.

## Règles du moteur
- Types partagés en `InstancedMesh` (≥ 2 instances, non miroir) ; le reste fusionné par matériau. Arêtes `EdgesGeometry(35°)` cuites dans un seul `LineSegments`.
- « Décor » (sols, murs, plafonds… ou grandes empreintes plates) : transparent, non sélectionnable. En plan « Lignes cachées », le décor n'est dessiné qu'en contours.
- Caméra ortho + `logarithmicDepthBuffer` incompatibles (désactivé). `renderer.clippingPlanes` est global : le gizmo est rendu dans une passe à part.
- Plan = caméra ortho + 2 plans de coupe : `z + coupe` et `z + coupe − profondeur`. `z` = altitude du niveau + décalage interne.
- **Altitudes de niveau** : souvent en NGF, alors que les objets sont en coordonnées internes. Paramètre `Décalage interne (m)` du niveau (export : Z du point de topographie) ; à défaut, Z de l'objet « Point de topographie ».
- Catégories 2D masquées en 3D : origine, point de topographie, point de base, feuilles, nuages de points, légendes, éléments de détail, esquisses, lignes d'axe.

## Revit (ExecuteBim, reste local, pas sur GitHub)
Bouton « Vers DirectBIM » : objets (CDC droits en vrais tracés, sinon boîte englobante), blocs, vues 3D, **niveaux + un plan par niveau**, planches, et la géométrie réelle. Les unités sont converties en mètres (×0,3048).

## Outils de test (côté Claude) — à lancer AVANT chaque livraison
- `tools/verifier.sh` : publie DirectBIM avec la commande exacte d'Installer.bat (SDK 10 **et** 11.0.100), compile ExecuteBim (DLL Revit dans `/tmp/rv`, `-p:RevitDir=`), teste la page 3D et un plan dans Chrome headless sur la vraie maquette (`tools/test_page.py`, three en local, stub de `chrome.webview`). Échoue si une erreur JS apparaît.
- SDK installés avec `dotnet-install.sh` : `/opt/dotnet` (10) et `/opt/dotnet11` (11.0.100). Réseau autorisé : dot.net, builds.dotnet.microsoft.com, api.nuget.org, github.com. (aka.ms et les artefacts GitHub Actions sont bloqués.)
- **Vraie fenêtre WPF sur Windows** : branche `ci` (workflow `.github/workflows/fenetre.yml` + la maquette de test, hors branche `main`). Un push sur `ci` lance `DirectBIM.exe --test projet.dbim sortie` (mode `Autotest.cs` : ouvre le projet, ouvre un plan, sélectionne, déplace/annule, écrit `rapport.txt` avec temps et blocages) et prend des captures. Résultats renvoyés dans la branche `ci-resultats` (`git fetch origin ci-resultats`). Authentification GitHub par Git Credential Manager (déjà connecté sur le PC de l'utilisateur) : aucun jeton.
- L'ordinateur de test n'a pas de carte graphique : les durées y sont 5 à 10 fois plus lentes que chez l'utilisateur ; ce qui compte, ce sont les blocages relatifs et les erreurs.

## Interface (type Revit)
Ruban en haut, Navigateur de projet à gauche, onglets de vues ouvertes au-dessus de la vue, Propriétés à droite, barre d'état en bas. Dans la page 3D : cube de vue (clic sur une face = vue orthogonale), bouton maison (vue d'ensemble), barre de contrôle de vue en bas (échelle réelle en plan à 96 dpi, style visuel, décor, grille, pas). Fond blanc, grille masquée par défaut comme Revit.

## Performances (acquis)
- Arbre : dossiers d'objets repliés, objets construits à l'ouverture du dossier (3798 objets : 116 ms au lieu de plusieurs minutes).
- Moteur 3D : dessin à la demande (2,5 s après une action) au lieu de 60 images/s en continu.
- Catégories 2D masquées en 3D, géométrie instanciée.

## Carte de Revit
Voir `REVIT_MAP.md` : tous les domaines de Revit 2027 à couvrir et le principe Liveswarm.

## Feuille de route
1. Socle (fait) · 2. Planches + export PDF, coupes (hachures, repères) · 3. Outils de modélisation, éditeur de familles · 4. Nomenclatures, paramètres partagés, phases, filtres · 5. IFC (lecture/écriture) · + rotation, annuler pour les items, comptes en ligne.


## Organisation du navigateur et vues (export Revit)
- Chaque vue, légende, liste et planche porte le paramètre « Dossier d'arborescence » (chemin avec « / ») issu de `BrowserOrganization.GetFolderItems` côté ExecuteBim ; l'arbre de DirectBIM range les éléments de chaque genre dans ces dossiers (`RemplirArbre`).
- Types de vue : 3D et Plan / Plan de plafond sont affichés ; Coupe, Élévation, Détail, Dessin, Légende sont exportés et listés, mais affichés plus tard (message dans la barre d'état).
- Plan : z = altitude du niveau + « Décalage interne (m) » (sinon Z du point de topographie) ; coupe = hauteur de coupe / profondeur de vue de la plage de vue Revit.

## Ce que DirectBIM fait autrement que Revit (Idees.cs)
- **Recherche unique** (Ctrl+K ou bouton Rechercher) : vues, listes, planches, niveaux, commentaires, objets (nom, famille, type, catégorie, niveau, Id Revit).
- **Lentilles** (genre `lentille`) : catégories visibles/masquées, enregistrées dans le projet et appliquées à n'importe quelle vue. Les catégories masquées par une vue Revit (`Catégories masquées`) sont appliquées à l'ouverture de la vue. Le filtre est appliqué à l'envoi de la scène (`FiltreVisibilite`).
- **Commentaires épinglés** (genre `commentaire`, synchronisés comme tous les éléments) : une épingle dans la 3D et les plans (`pins`), qui suit son objet.
- **Historique d'un objet** : relit `events.jsonl` (chaque événement `objet` porte l'état complet et l'heure `T`), barre de temps, « Revenir à cet état » (annulable).
- **Annuler = mes actions** : une annulation ne touche pas un objet qu'un collègue a modifié depuis (comparaison de l'état courant et de l'état « après »).
- **Liste vivante** : clic sur une ligne = objet sélectionné et cadré ; modification d'une cellule = paramètre modifié (annulable, diffusé).
- **Coupe réglable** : curseur dans la barre de vue du plan, enregistré dans « Hauteur de coupe (m) ».
- **Paramètres favoris** : étoile à côté de chaque paramètre, épinglés en haut par catégorie d'objet (`%APPDATA%\DirectBIM\favoris.json`).
- **Dossiers par glisser-déposer** dans le navigateur (vues, listes, planches…), menu « Ranger dans un nouveau dossier… ».

## Moteur de dessin 2D (page.html)
`prims2d()` produit une seule liste de primitives (polygones murs/sols/dessous, traits à plume en mm papier, hachures en traits, textes) pour le plan. `drawPlan2D()` les dessine à l'écran (largeur = plume × dénominateur d'échelle) ; `window.__vecteur()` les exporte en JSON avec le rectangle de monde visible, et `FenetrePlanche.DessinerVecteur` (Planches.cs) les écrit en vectoriel dans le PDF par-dessus l'image. Limite : la géométrie importée reste en image.

## Raccourcis de modélisation (hérités de Revit)
Espace : quart de tour de la sélection (`TournerSelection`, FenetreEdition.cs) ou de la famille en cours de pose (`famRot` dans page.html). Flèches (plan) : déplacent la sélection ; le pas vaut ≈ 4 px d'écran arrondi à 1/2/5×10ⁿ (`pasPropre`, jamais sous 1 mm), Maj = ×10. Les objets importés (champ `Source`) ne tournent pas.

## Interaction à la Revit (page.html)
Sélection en bleu, pré-survol bleu clair (`hoverSet`). Clic = sélectionne, Ctrl+clic ajoute, Maj+clic retire, clic dans le vide désélectionne. Plan : glisser dans le vide = fenêtre (gauche→droite : entièrement dans le cadre, droite→gauche : touché, cadre vert pointillé). Glisser un objet = le déplacer (aperçu bleu + trait, pas « auto » selon le zoom). Outil de pose/tracé persistant avec pastille rouge ; Échap ou clic droit termine ; pose d'une famille avec fantôme bleu, Espace tourne le fantôme. Tests sans Windows : `python3 tools/test_interaction.py [reel]` (Chrome headless) ; sur Windows : `window.__sim` appelé par l'autotest (phases 55, 56, 50–53).
Déplacement : l'original est masqué pendant le mouvement (`masquerSel` reconstruit la scène sans la sélection, `restaurerScene` la rétablit ; Échap annule). Outil Déplacer (ruban, ou « M » puis « V ») : clic point de départ, clic point d'arrivée, Maj contraint à un axe. Les boutons du ruban ne prennent pas le focus clavier (sinon Espace les réactive) et `ChoisirOutil` donne le focus à la vue.

## Vitesse d'interaction
- Déplacer / tourner passent par `Modifier(..., legere:true)` : pas de `RemplirArbre` ni de scène entière ; les ids touchés vont dans `_objetsSales` et `EnvoyerCorrectif()` envoie un message `patch` (objets remplacés dans la page, sans reconstruire le reste).
- Page : clic = sélection immédiate (confirmée ensuite par C#), flèches = fantôme immédiat puis un seul ordre `deplacer` 160 ms après la dernière touche, `garde()` restaure les objets d'origine au bout de 4 s si C# ne répond pas.
- Mesures Windows (maquette réelle, ~3300 objets, Autotest phase 57) : arbre 5,4 s, scène entière 2,6 s, sélection 0,13 s, déplacement léger 0,3 s.

## Sélection par cadre (comme Revit)
- Gauche → droite : cadre vert plein, seuls les objets **entièrement** dans le cadre. Droite → gauche : cadre bleu pointillé, tous les objets touchés. Les objets pris passent en bleu pendant le tracé (aperçu en direct), puis la sélection est appliquée tout de suite (C# confirme).
- Ctrl+A : tout sélectionner. Raccourcis à deux lettres : MV déplacer, CO copier, RO tourner, DE supprimer.

## Rotation des objets importés
`Objet.Rot` (degrés, autour de la verticale) : Espace tourne aussi la géométrie réelle importée. Placement dans la page : translation(centre actuel) · rotationZ(Rot) · translation(−ancre). Test : `python3 tools/test_interaction.py reel` (ligne « rotation importé »).

## Écriture du journal et gestes instantanés
`Emettre` met l'événement dans une file écrite par un fil d'arrière-plan (un seul `AppendAllText` par lot, vidé à la fermeture) : le disque ne bloque plus l'interface. Déplacer : la page applique le déplacement tout de suite (`deplacerLocal`), C# confirme par un `patch` envoyé immédiatement (`FinModification(legere)`).

## Navigation et masquage à la Revit (page)
Souris : molette = zoom sur le curseur, molette enfoncée = déplacer, Maj + molette enfoncée = orbite (3D). Raccourcis à deux lettres (`navSeq` dans page.html) : ZR zoom région (cadre glissé ou deux clics), ZE/ZF/ZA tout voir, ZO réduire ×2, ZS zoom sur la sélection, ZP zoom précédent (pile de 30), HH masquer, HI isoler, HR rétablir (masquage temporaire côté page, jamais enregistré). Test : `tools/test_interaction.py`.

## Outils de modification à la Revit (plan)
- MM Miroir : sélection + axe tracé en deux clics → copie symétrique (`MiroirSelection`, `Objet.Flip`/`Rot` pour la géométrie importée, `Rotation` pour les familles). AL Aligner : clic sur la référence (bord le plus proche), puis sur chaque objet à aligner (déplacement, annulable). OF Décalage : clic sur un mur/CDC puis à la distance voulue → copie parallèle (`DecalerObjet`). Boutons dans Accueil > Modifier.
- Tab : parmi les objets superposés sous le curseur, passe au suivant (Maj+Tab : précédent) ; le clic prend l'objet surligné (`pickAll`, `tabPick`).

## Création sans attente, lignes, projet logique
- RE Échelle (numérique) : sélection de murs et lignes + un clic (origine) dans un plan, le facteur est demandé (`Demander`) ; `EchelleSelection` (FenetreEdition.cs) éloigne les extrémités de l'origine, annulable, diffusé. Un objet non pris en charge refuse toute la sélection (supposition, l'aide Autodesk ne donne pas la liste). Pas de mode graphique.
- RO Pivoter (angle numérique) : sélection de murs, lignes et chemins + un clic (centre) dans un plan, l'angle en degrés est demandé (`Demander`, positif = antihoraire, supposition) ; `PivoterSelection` (FenetreEdition.cs) fait tourner les deux extrémités, refus des autres objets, des objets épinglés et des angles hors de ±360°. Outil `pivoter` de la page, message `pivoter` (Vue3D.cs), bouton « Pivoter » (Modifier). Étape Autotest dans la phase de l'échelle, test_interaction.py.
- Fractionner avec espace : outil `fractionnerG` (bouton du ruban, pas de raccourci) ; message `fractionnerG` {id,x,y,demande} → `FractionnerObjet(id,x,y,jeu)` (FenetreEdition.cs), jeu en m limité à `JeuMin`/`JeuMax` (1,6–304,8 mm) ; le premier clic (`demande`) ouvre `Demander(titre, défaut)` ; deux éléments séparés, espace centré sur le clic (supposition).
- MA Reproduire le type : un clic = source (pinceau), puis un clic par cible de la même catégorie ; message `reproduire` (src, id) → `ReproduireType` (FenetreEdition.cs) copie « Famille », « Type », la couleur et, pour les murs, épaisseur et hauteur (pied conservé) ; refus si catégorie différente ou objet épinglé. Page : `reproduireClic`, `repSrc`.
- Créer, coller, miroir, décalage, supprimer, annuler/refaire passent par `FinModification(true, true)` : la page reçoit un `patch` (objets ajoutés/remplacés + `retirer`), l'arbre se met à jour 0,9 s après le dernier geste (`ArbreDiffere`). Plus de scène entière ni d'arbre reconstruit à chaque commande.
- Outils : LI Ligne, RC Rectangle (lignes de détail = CDC de catégorie « Lignes », tracées en plume 0,25 mm dans les plans), MM Miroir (clic sur un mur/une ligne comme axe), DM Miroir en traçant l'axe, AL Aligner (aperçu du bord visé ; une référence par alignement, Ctrl = alignements multiples), OF Décalage.
- Nouveau projet : fenêtre (nom, étages, hauteur d'étage) → `Schemas.NeufLogique` : RDC, R+1…, Toiture à la bonne altitude, un plan par niveau, vue 3D, nomenclature des équipements, planche A3 avec le plan du RDC.

## Entrées-sorties hors du fil de l'interface
Journal (`Emettre`), écriture de la présence (`EcrirePresence`) et lecture des présences (`LirePresences`) s'exécutent en arrière-plan ; l'interface ne fait qu'appliquer le dernier résultat lu. Seule la lecture du journal des autres (`LireEvenements`, 300 ms, test de taille d'abord) reste sur le fil de l'interface.

## Aligner sur les faces réelles
AL travaille sur les faces de l'emprise orientée de l'objet (rectangle de surface minimale de sa géométrie réelle : `minRect`, `orienter`, `facesDe` dans page.html), donc aussi pour un objet incliné. Référence = face la plus proche du clic ; objet à aligner = sa face la plus proche qui peut devenir parallèle. Si les faces ne sont pas parallèles, l'objet tourne autour du milieu de sa face (`Objet.Rot`) puis se décale face contre face (`AlignerObjet` côté C#, message `aligner`). Une référence par alignement, Ctrl = alignements multiples. Test : `tools/test_interaction.py reel` (ligne « aligner (faces réelles) »).

## Référence du comportement de Revit
`outils/revit-enregistreur/` : add-in Revit (non compilé ici, pas de RevitAPI.dll) qui enregistre l'état avant/après de chaque modification (JSONL) + `analyser.py`. Il sert à fixer le comportement réel des commandes (Aligner, Miroir…) ; les essais deviennent des tests de conformité. Le csproj principal ne compile que les `*.cs` de la racine : ce dossier n'est pas compilé avec DirectBIM.

## Électricité (Electricite.cs)
Genre `circuit` (Elements.cs, Lexique.cs) : tableau, numéro (le plus bas libre du tableau), type de système (Éclairage/Force), tension, pôles, charge apparente (somme de « Charge apparente (VA) » des appareils), courant apparent (VA/V, ÷√3 si 3 pôles) — d'après l'aide Revit « Créer des circuits de puissance et d'éclairage » et « À propos des propriétés de circuit ». Les appareils portent `Circuit`, `Tableau`, `Numéro de circuit` ; `RecalculerCircuits()` (appelé par `FinModification`) tient les totaux à jour et supprime un circuit sans appareil. Bouton Circuit (Accueil > Électricité), bouton Tableau = nomenclature groupée par circuit. Nomenclatures : une colonne « Σ X » additionne X par groupe et ajoute une ligne Total ; tri naturel des groupes (TGBT-2 avant TGBT-10). Phase L1/L2/L3 attribuée au circuit le moins chargé du tableau (modifiable). Calibre (plus petit calibre normalisé ≥ courant, modifiable) et contrôle « Calibre insuffisant ». Pas encore : câbles, chute de tension, schéma de nommage, connecteurs. `RecalculerTableaux` (appelé en fin de `RecalculerCircuits`) écrit sur l'objet tableau « Charge apparente totale (VA) » et « Courant total connecté (A) » : somme des circuits du tableau, ÷ (tension × √3) si un circuit a 3 pôles, sinon ÷ tension (aide Revit 2018, « Total Connected Current »). Pas encore affiché dans une colonne ni le panneau. Tableau (objet « Équipements électriques ») : « Courant de demande total (A) (supposition : charge de demande / (U × √3 en triphasé)), Charge de demande totale (VA) » et « Facteur de demande total (%) » ajoutés par `RecalculerTableaux` (Electricite.cs). Même fonction : « Arrivée (A) » et « Disjoncteurs unipolaires max » (saisis), « Pôles utilisés » et « Contrôle » (Arrivée insuffisante / Trop de disjoncteurs / OK ; règle supposée, noms Autodesk « Mains » / « Max #1 Pole Breakers »).

Outils de dessin : `ligne`, `rect`, `cercle` (polygone de 48 lignes de détail, `Cercle()` dans Planches.cs), `mesure` (JS seul, affiche la distance) ; `SelectionnerSimilaires()` = même Catégorie + Famille.
Coin (TR) : `CoinObjets` (intersection des axes, on garde la partie cliquée). Épingler (PN) : Param `Épinglé`=`Oui`, testé par `Epingle(o)` dans Déplacer/Tourner/Supprimer.
Accroches : `snapObjets` (page.html) cherche extrémité/milieu/intersection/centre/plus proche sur les arêtes orientées et l'axe des objets à axe, tolérance 12 px, marqueur dans `gSnap`, SO = désactiver ; `tracePoint` les applique à tous les outils de tracé. `pickLigne` : objet à axe le plus proche du curseur (indépendant des nuages de points) pour TR, SL, OF, MM.

## IFC (Ifc.cs)
Fils (catégorie « Fils ») : `IfcCableSegment` CABLESEGMENT, profil rond (diamètre = Largeur) extrudé sur l'axe 3D, comme conduits et chemins de câbles (`Classe`, branche `axe3d`).

Types : murs et dalles → IfcWallType / IfcSlabType (nom = paramètre « Type »), portes et fenêtres → IfcDoorType / IfcWindowType (nom = « Type » sinon « Famille »), un type par nom, relié aux occurrences par IfcRelDefinesByType.
`Ifc.Exporter(projet, nom)` → texte STEP IFC4. Classes par catégorie (`Classe()`) : Plafonds → IfcCovering (CEILING), Toits → IfcRoof (FLAT_ROOF), Poteaux → IfcColumn (COLUMN), Sols → IfcSlab (FLOOR). Murs et dalles reçoivent aussi un IfcElementQuantity (Qto_WallBaseQuantities / Qto_SlabBaseQuantities, calculés sur la boîte exportée). Un IfcBuildingStorey par `Niveau` (altitude = « Altitude (m) » du niveau), un élément par objet : boîte `IfcExtrudedAreaSolid` (équipement : LX×LY×LZ, base Z, rotation Rot ; CDC : longueur de l'axe × Largeur × Hauteur). Géométrie importée = emprise seulement. Classes : Murs→IfcWall, Sols→IfcSlab, Chemins de câbles→IfcCableCarrierSegment, Conduits→IfcDuctSegment, Appareils d'éclairage→IfcLightFixture, Équipements électriques→IfcElectricDistributionBoard (DISTRIBUTIONBOARD), Appareillage→IfcOutlet (POWEROUTLET) ou, si la famille commence par « Interrupteur », IfcSwitchingDevice (TOGGLESWITCH), sinon IfcBuildingElementProxy. Paramètres → IfcPropertySet « DirectBIM ». Pièces (catégorie « Pièces », param. Contour) → IfcSpace (contour extrudé sur « Hauteur (m) » de la pièce, 2,70 par défaut, rattaché à l'étage par IfcRelAggregates) ; Portes/Fenêtres → IfcDoor/IfcWindow (hauteur/largeur = LZ/LX) ; si « Hôte » est renseigné : IfcOpeningElement de même volume + IfcRelVoidsElement (mur) + IfcRelFillsElement. Autotest : ligne « ifc pièces/ouvertures » (comptes + références cassées). Bouton Fichier > Exporter IFC. Chaque IfcSpace porte un jeu Qto_SpaceBaseQuantities (hauteur, périmètre, surfaces, volumes du contour). Murs, dalles, portes et fenêtres portent aussi Pset_WallCommon / SlabCommon / DoorCommon / WindowCommon (Reference ← « Type », IsExternal ← « Fonction » = Extérieur, LoadBearing ← « Porteur » = Oui, FireRating ← « Résistance au feu »). Autotest : ligne « ifc pset ». Chaque IfcSpace porte aussi Pset_SpaceCommon (Reference ← « Numéro », Category ← « Département », IsExternal faux, Gross/NetPlannedArea ← surface du contour). Autotest : ligne « ifc pset pièce ». Pièces : en plus de Pset_SpaceCommon, `Pset_SpaceCoveringRequirements` (finitions sol / murs / plafond, plinthe) et `Pset_SpaceOccupancyRequirements` (occupation), propriétés vides omises.
Nomenclatures sur planche : `Placements` accepte les Items `liste` ; `Fenetre.TableauListe` (via `FenetreListe.Tableau()`) fournit les lignes ; aperçu = Grid, PDF = cellules vectorielles (`ExporterPdf`). `PlacerListeSurPlanche` ajoute le nom de la liste à « Vues placées ».
Format de champ des nomenclatures : paramètre « Format des colonnes » (« Colonne=Mode,Décimales,Symbole ; … », modes Général / Fixe / Pourcentage), `FenetreListe.AppliquerFormats` appelé en fin de `Remplir` (avant masquage des colonnes), donc repris par les planches et l'export texte.
Titres des colonnes : paramètre « Titres des colonnes » (« Colonne=Titre ; … »), `FenetreListe.Titre` ; `Tableau()` renvoie les titres, `_colonnes` garde les noms de champ.
Filtres des nomenclatures : paramètre « Filtres » (« Champ|Opérateur|Valeur ; … », 8 au plus, tous requis), `FenetreListe.FiltresOk` / `OperateurFiltre` (opérateurs français ou noms de l'API Revit : égal, différent, contient, ne contient pas, commence par, finit par, a une valeur, >, ≥, <, ≤) ; appliqué dans `Remplir` avant le filtre simple « Filtre (clé=valeur) ». Les filtres importés de Revit utilisent le même paramètre.

## DXF (Dxf.cs)
`DxfMini` écrit un DXF R2000 (LINE, LWPOLYLINE fermée, TEXT centré ; accents en \\U+XXXX). `FenetrePlanche.EcrireDxf` reprend la couche vectorielle des vues (JSON de `VecteurCapture`) comme le PDF. `DxfLecture.Lire` (lecteur DXF texte) alimente `Fenetre.ImporterDxfTexte` (ImportDxf.cs) : traits → lignes de détail du niveau actif. Références open source : `REFERENCES.md`.

## Coupes vectorielles
`primsSec()` (page.html) : pour une vue Coupe/Élévation, `__vecteur()` renvoie polygones et traits en coordonnées (droite, haut) de la vue. Chaque objet (murs, sols, CDC, parties de familles, portes/fenêtres) est projeté ; coupé par le plan d = 0 → intersection du volume (murs `mur`, dalles `sol` + hachures, autres `fam`), sinon enveloppe projetée en `bas`, trait fin ; tri du plus loin au plus proche, découpe au cadre w/h. Même `DessinerVecteur` que les plans. Pas de lignes cachées ; pas dessiné à l'écran. Tests : `test_interaction.py` (« coupe vectorielle »), Autotest `coupe vectorielle sur planche`.

Niveaux dans les coupes : `NiveauxCoupe(vue)` (FenetreArbre.cs) joint à chaque message `plan` d'une coupe/élévation le champ `niv` [{nom, alt, z}] (alt = altitude affichée, z = altitude + décalage interne) ; vide si le paramètre de vue « Afficher les niveaux » vaut Non. `primsSec()` trace pour chaque niveau situé dans la hauteur de la vue un trait mixte sur toute la largeur et le texte « Nom  +2,80 » au bout droit. Couche vectorielle seulement (planches, PDF, DXF) ; la vue à l'écran n'affiche pas encore les niveaux.

## Repères de coupe
`RetournerCoupe(Item)` (Planches.cs, bouton « Retourner la coupe ») inverse droite et regard de « Plan de coupe » et symétrise la plage de largeur (A et B s'échangent). `Reperes()` (Planches.cs) lit « Plan de coupe » de chaque vue Coupe → `rep` [{nom, num, ax, ay, bx, by}] dans le message `annots` ; `prims2d()` (page.html) dessine ligne, deux flèches (regard = gauche de A → B), tête circulaire numérotée en A : même liste de primitives pour l'écran et le PDF. Test : `tools/test_interaction.py` (« repère de coupe »), Autotest phase 23 (« repères de coupe »). Le dessin exact du symbole n'est pas issu d'un enregistrement Revit (supposition).

Étiquettes : Item annotation Type=`Étiquette` (`Cible`, `Paramètre affiché`), texte résolu à l'envoi (`EnvoyerAnnots`), rafraîchi par `FinModification`. Quadrillages : Objet cdc Catégorie `Quadrillages` (Nom = repère), dessiné par `prims2d` en trait mixte avec bulle (PDF vectoriel inclus). `CoinObjets(..., seul)` : TX = limite + élément. `CollerSurNiveaux` : décalage Z = différence d'« Altitude (m) » des niveaux. `DupliquerVue` : copie des réglages (+ annotations).

Pièces : outil `piece` (RM) → `pieceDepuis` (page.html) remplit une grille de 2,5 cm autour du clic, murs = polygones `mur` de `prims2d`, extrait le contour (arêtes → boucles → Douglas-Peucker) et poste `piece` ; `CreerPiece` crée un Objet catégorie « Pièces » (Params Numéro, Surface (m²), Périmètre (m), Contour « x,y;x,y »). Non rendu en 3D (`buildScene` l'ignore), dessiné par `prims2d` dans les plans dont il est dans la plage de hauteur.

Ouvrages hébergés : familles de catégorie Portes/Fenêtres ; `PlacerFamille` cherche `MurLePlusProche`, centre l'objet sur l'axe (murs dans les axes), copie l'épaisseur dans le paramètre P, pose Params Hôte et Rotation. `prims2d` interrompt le mur (`sansOuv` = vrai pour la détection des pièces) et dessine le symbole ; le 3D découpe le mur (`murSegments` : segments, linteau, allège ; mêmes id que le mur).

Section des CDC : `SectionCdc()` (Planches.cs) fixe `_cdcL`, `_cdcH`, `_cdcAlt` utilisés par `Tracer("cdc")` (Params Famille « Chemin de câbles à échelle », Largeur/Hauteur/Altitude). Jonctions d'angle : fin de `prims2d()` (page.html), polygone en onglet pour deux murs ou deux CDC de même largeur/altitude qui se touchent par leurs extrémités (plan et PDF seulement, pas la 3D ; test « jonctions d angle »). CI : `tests/natif.dbim` (extrait de la maquette réelle, 150 objets) lancé avec l'argument `natif` démarre l'autotest à la phase 23 (fonctions natives) ; passe 2 = maquette complète.

Séparateur de pièces : outil `separateur` (RS, bouton « Séparateur de pièces ») → message `trace` k=separateur → `Tracer` crée un Objet cdc de catégorie « Séparateurs de pièces » (rouge, famille « Séparateur de pièces »). `prims2d` le dessine comme trait `sep:true` ; `pieceDepuis` le rastérise dans la grille (≈ 5 cm) comme un mur. Exclu de « Étiqueter tout ». Tests : `tools/test_interaction.py` (pièce ouverte / fermée) et Autotest (`séparateur de pièces :` dans rapport.txt).

`Cdc.cs` (intelligence des chemins de câbles) : `TracerCdc` (parcours : héritage, montée, té par `ScinderCdc`, une seule action annulable), `AnalyserRaccords` / `RecalculerRaccords` (appelé par `FinModification` : objets « Raccords de chemins de câbles », `Auto=raccord-cdc`, id déterministe, émis comme les autres objets, hors historique, non dessinés), `SelectionnerParcours`, colonnes de liste « Désignation » et « Section (mm) ». Seuls les chemins de famille « Chemin de câbles à échelle » (posés dans DirectBIM) sont analysés. Page : les CDC sont dessinés dans `prims2d` (plan et PDF).

`Murs.cs` : `EstMur`, `DecalageBaseMur`, `FixerHauteurMur`, `FixerDecalageBaseMur` (propriétés « Décalage de base » / « Hauteur non connectée »), `TracerMur` (type « Générique - N mm », épaisseur, hauteur, ligne de justification = axe, face extérieure ou face intérieure ; décalage perpendiculaire au tracé, jonction d'angle par intersection des axes avec garde-fou de distance). Les murs sont des objets `cdc` de catégorie « Murs » ; paramètres Famille « Mur de base », Type, Épaisseur, Hauteur, Ligne de justification. Nomenclature « Murs » (Σ Longueur, Σ Surface, Σ Volume). L'IFC écrit les chemins de câbles sur leur axe 3D réel (`IFCCABLECARRIERSEGMENT`, prédéfini CABLELADDERSEGMENT) et les raccords en `IFCCABLECARRIERFITTING` (BEND, TEE, CROSS, TRANSITION).

`Couleurs.cs` : plan de couleurs des pièces ; paramètres d'identité des pièces (`ParamsIdentitePiece`, `FinitionsPieces`, `DefinirParametrePiece`, via `Modifier` donc annulables et diffusés). Paramètre de vue « Schéma de couleurs » (Aucun / Nom / Département) → `EnvoyerPlan(..., couleurs)` → `planM.couleurs` côté JS ; `prims2d` ajoute des polygones `k:'coul'` (couleur par valeur, palette `PALETTE_PIECES`, ordre alphabétique) et la légende (carré + valeur) au-dessus-gauche des pièces ; `drawPlan2D` les dessine à moitié transparents, `DessinerVecteur` écrit `PdfMini.PolygoneCouleur` (ExtGState `/GS5`, `ca 0.5`). Les pièces portent `dep` (paramètre « Département », bouton Département).

`Electricite.cs` (câblage) : `RecalculerCircuits` écrit « Longueur (m) » (`LongueurCircuit` : somme |dx|+|dy|+|dz|, tableau puis appareil le plus proche), « Section retenue (mm²) » (« Section (mm²) » donnée, sinon plus petite de `SectionsCuivre` à ≤ 3 %), « Chute de tension (V / %) » (`ChuteTension` = L × 0,0225 / S × I) ; « Contrôle » signale > 3 %. Autotest : bloc « câblage ».

`Electricite.cs` (facteurs de demande) : Item genre `classification` (Méthode Constante / Par charge, Facteur de demande (%), Tranches VA=%). `AppliquerFacteursDemande` (appelé par `RecalculerCircuits`) groupe les circuits par tableau et classification (celle du circuit, sinon son type de système), calcule le facteur sur la charge totale du groupe (`FacteurDemande`) et écrit « Facteur de demande (%) » et « Charge estimée (VA) » sur le circuit et ses appareils (colonnes Σ des tableaux et bilans).

`Electricite.cs` (rééquilibrage) : `Reequilibrer(tableau)` répartit les circuits à 1 pôle non verrouillés (paramètre « Verrouillé ») et non réserves sur L1/L2/L3 (glouton, charge fixe pour les autres), retourne l'écart avant/après ; bouton « Rééquilibrer ». `Electricite.cs` (réserves) : `CreerReserve` crée un Item `circuit` avec « Réserve = Oui » et « Charge de la réserve (VA) » ; `RecalculerReserve` fixe charge, courant, calibre et contrôle (« Réserve ») ; `RecalculerCircuits` ne supprime pas une réserve et l'écarte du câblage et de la demande ; `RecalculerTableaux` l'ignore sauf si le tableau porte « Inclure les réserves dans les totaux » = Oui (défaut Non, supposé). Autotest : bloc « réserve ».

`Altitudes.cs` : cote d'altitude = annotation `Type=Altitude` (Cible, X1/Y1 = position du texte, Affichage Haut / Bas / Haut et bas, Base relative = Projet ou un niveau, Repère). `AltitudeTexte` relit l'objet visé à chaque `EnvoyerAnnots` (message `k:'alt'` : croix cerclée sur l'objet, trait de repère, texte souligné), donc la cote suit l'objet.
`FenetreArbre.cs` (`AjouterPlanPlafond`, `NouveauPlanPlafond`) : plan de plafond = vue « Plan » dont le paramètre « Sens de vue » vaut « Vers le haut ». `EnvoyerPlan(..., haut)` transmet `haut` à la page ; dans `page.html`, `planRange()` donne l'intervalle d'altitudes visible (bas : de la coupe vers le bas ; haut : de la coupe vers le haut sur la profondeur) et sert au plan de coupe 3D (`applyClip`), à la sélection (`pickable`) et à `prims2d` (donc au PDF) ; les plafonds y sont tracés en contour fin sans remplissage.

Numéro de détail (Planches.cs) : `NumeroDetail(planche, vue)` = paramètre « Numéro de détail » de la vue, sinon son rang parmi les vues de la planche ; `PlancheDe(vue)`. `Reperes()` ajoute `det` et `fol` (numéro de planche) aux repères de coupe des vues placées ; le JS dessine alors la tête de coupe coupée en deux (détail en haut, planche en bas). Les titres de vues de la planche (écran et PDF) commencent par le numéro de détail.

`PdfMini.cs` : écrivain PDF maison (classe sortie de Planches.cs) ; plusieurs pages possibles (`NouvellePage(l, h)` clôt la page courante : flux, images, dimensions propres à chaque page ; numérotation d'objets 1 catalogue, 2 pages, 3 police, puis flux / page / images de chaque page ; `/GS5` = transparence 50 % des plans de couleurs). `FenetrePlanche.DessinerPdf(pdf)` dessine une planche sur la page courante ; `ExporterToutesPlanches` écrit un fichier par planche nommé « numéro-nom » ; `ExporterJeuPdf` écrit un seul PDF, une page par planche dans l'ordre des numéros, avec un signet par planche (`PdfMini.Signet`, objets /Outlines après le dernier objet de page). Liens : `PdfMini.NomPage(clé)` nomme la page (numéro de planche), `PdfMini.Lien(x, y, l, h, cible)` ajoute une annotation `/Link` `/Dest [page /Fit]` (objets d'annotation numérotés après les images de la page ; ignorée si aucune page ne porte la cible) ; la page JS ajoute `liens` (tête des repères de coupe avec `fol`) à la couche vectorielle, lue par `DessinerVecteur`.
Quadrillage de guidage (Planches.cs) : paramètre de planche « Quadrillage de guidage (mm) » ; `Fenetre.PasGuidage(planche)` (0 = aucun, sinon 5 à 500 mm), `FenetrePlanche.TracerQuadrillage()` (lignes dans la fenêtre seulement, pas dans le PDF/DXF) et `FenetrePlanche.AimanterBords(centre, taille, pas)` appliqué au relâchement d'une vue dans `Deplacable`. Étape Autotest « quadrillage de guidage ». Détail et suppositions : AVANCEMENT.md.

`Formules.cs` : évaluateur des colonnes calculées d'une nomenclature (`Formule.Evaluer`, `[Colonne]`, + - * / ( ), round, roundup, rounddown, sqrt, abs, pi ; champ vide ou division par zéro → cellule vide). `FenetreListe.AjouterColonnesCalculees` lit le paramètre « Colonnes calculées » (`Nom=formule;Nom=%[Colonne]`) et ajoute les colonnes après « Quantité », total compris.

`Revisions.cs` (contient aussi `PlanchesEnObjets` et `CircuitsEnObjets` : sources « Planches » et « Circuits » des nomenclatures, lecture seule) : Item genre `revision` (Numéro, Date, Description, Émise à/par, Émise, Affichage), nuage de révision = annotation `Type=Nuage` (vue, coins X1 Y1 X2 Y2, `Révision` = numéro) créée par `CreerNuage` sur la révision en cours (la dernière non émise), dessinée par `prims2d` (boucles + repère triangulaire numéroté, donc aussi dans le PDF). `LignesRevisionsDe(projet, planche)` : révisions des nuages des vues de la planche (ou « Toutes » / « Aucune », paramètre « Révisions affichées ») ; tableau dessiné au-dessus du cartouche (`FenetrePlanche.TableauRevisions` et `ExporterPdf`). `PlanchesEnObjets` : source « Planches » des nomenclatures (« Liste des planches », lecture seule).

`Conduits.cs` : outil `conduit` (ruban « Conduit », « Diamètre conduit » = `SectionConduit`) → `Tracer("conduit")` → `TracerConduit` : objet `cdc` de catégorie « Conduits » (Famille « Conduit », Largeur = Hauteur = diamètre, Param « Diamètre (m) »), parcours via `_conduitDernier` (remis à zéro avec `_cdcDernier`), montée quand `_conduitAlt` change. Dans page.html `estReseau(cat)` regroupe CDC et conduits (plan, jonctions, coupes). `Designation` donne « Conduit Ø25 » ; Ifc.cs : IFCCABLECARRIERSEGMENT `.CONDUITSEGMENT.` avec `IFCCIRCLEPROFILEDEF`. Tests : `tools/test_interaction.py` (« conduit dans le plan »), Autotest (bloc « conduits »).
`Poutres.cs` : outil `poutre` (ruban « Poutre », « Section poutre » = `SectionPoutre` ; raccourci BM dans la page) → `Tracer("poutre")` → `TracerPoutre` : objet `cdc` de catégorie « Ossature » (Famille « Poutre », Largeur / Hauteur = section, « Justification Z » Haut / Centre / Bas). Les décalages de départ / de fin (`DecalagePoutre`, `FixerDecalagePoutre`) sont calculés sur la géométrie par rapport au niveau et à la justification (rien de stocké donc rien de périmé) ; `FixerJustificationPoutre` et `FixerHauteurPoutre` gardent la ligne de référence en place. Export IFC : classe `IfcBeam` (BEAM), extrusion le long de l'axe 3D réel (comme les chemins de câbles). Propriétés : lignes dans `FenetreArbre.cs`.
`Poteaux.cs` : outil « Poteau » (ruban « Poteau » = `OutilPoteau`, « Section poteau » = `SectionPoteau` ; raccourci CL dans la page, message `poteau`) : crée à la demande la famille « Poteau L x P » (catégorie « Poteaux », paramètres L, P, H = 3 m) via `FamillePoteau`, puis pose par le mécanisme des familles (`PlacerFamille`, fantôme, Espace, IfcColumn). Étape Autotest dans la phase des poutres.
`Fils.cs` : outil `fil` (ruban « Fil », Électricité) → `Tracer("fil")` → `TracerFil` / `NouveauFil` : objet `cdc` fin de catégorie « Fils » (Famille « Fil », paramètres Type de fil, Conducteurs actifs, Neutre, Terre, Longueur (m), Départ / Arrivée = Id des appareils accrochés à ≤ 0,30 m, Circuit commun). Outil à deux clics géré par la branche générique de la page (`page.html`, liste des outils à deux points).

Groupes de nomenclature : paramètres « En-tête de groupe », « Pied de groupe », « Ligne vide entre groupes » de l'Item `liste` (Elements.cs) ; `FenetreListe.Remplir` insère des `LigneListe` à `Total = true` (non sélectionnables, exclues des comptes et des pourcentages) autour de chaque groupe.
Ligne vide avant les données : paramètre « Ligne vide avant les données » ; `FenetreListe.Remplir` insère une `LigneListe` vide (`Total = true`) en tête après masquage des colonnes ; `CellEditEnding` ignore les lignes `Total`.
Titre et en-têtes : paramètres « Afficher le titre » / « Afficher les en-têtes » ; `FenetreListe.PourPlanche` retire la ligne d'en-têtes et dit si le titre s'affiche ; utilisé par la planche à l'écran et au PDF (`Planches.cs`), pas par la grille de la vue.

Export PDF d'une vue seule : `ExporterVuePdf(vue, chemin)` (Planches.cs) fabrique une planche temporaire A3 (hors projet) qui place la vue en plein format ; dessinée avec `FenetrePlanche.SansCartouche = true` (ni cadre, cartouche, révisions ni titre). Bouton « Exporter la vue » (ruban, Fichier) ; Autotest phase 60.

- Coupes : `LireCoupe(texte, décalage)` (FenetreArbre.cs) lit « Plan de coupe » ; le paramètre de vue « Décalage de coupe lointaine (m) » remplace la profondeur.

Phases du tableau : `RecalculerTableaux` (Electricite.cs) écrit « Charge L1/L2/L3 (VA) » et « Courant L1/L2/L3 (A) » sur l'objet tableau via `ChargesParPhase(circuits, tension, triphasé)` (méthode des couches de l'aide Autodesk « Current Calculations »). Étape Autotest : « phases du tableau » et « courants par phase ».

Couleur à l'impression : paramètre de planche « Couleur à l'impression » (Couleur / Niveaux de gris / Lignes noires) lu par `FenetrePlanche.ModeCouleur` ; `DessinerPdf` fixe `PdfMini.Couleur` (0, 1, 2) : `PolygoneCouleur` convertit en gris (0,299 R + 0,587 V + 0,114 B) et `PdfMini.Image(..., gris)` écrit une image `DeviceGray` (image réencodée en Gray8 dans `DessinerPdf`).

- Ifc.cs : les appareils électriques (luminaires, prises, interrupteurs, tableaux) reçoivent `Pset_ElectricalDeviceCommon` (RatedVoltage, NumberOfPoles) quand « Tension (V) » / « Nombre de pôles » existent.
- Ifc.cs : les circuits (IfcDistributionCircuit) reçoivent `Pset_DistributionSystemTypeElectrical` (MaximumAllowedVoltageDrop = 3 % de la tension, NumberOfLiveConductors = pôles, Diversity = facteur de demande / 100), en plus du jeu `DirectBIM`.
- Ifc.cs : couleur des objets. Le paramètre `Objet.Couleur` (« #RRGGBB ») devient un `IfcSurfaceStyle` (avec `IfcSurfaceStyleRendering`, un style par couleur distincte, nommé par la couleur) attaché au volume extrudé par `IfcStyledItem`. Couleur illisible : aucun style. Pas de transparence ni de style par matériau ; les maillages importés ne sont pas exportés.
- Ifc.cs : quadrillages. Les objets `cdc` de catégorie « Quadrillages » ne sont plus des volumes : un seul `IfcGrid` (10 attributs IFC4) avec `IfcGridAxis(repère, IfcPolyline 2D, .T.)`, UAxes = lignes plus proches de l'axe Y, VAxes = les autres (choix de DirectBIM), représentation `FootPrint` / `GeometricCurveSet` dans un sous-contexte `PLAN_VIEW`, contenu dans l'IfcBuilding. Z ignoré.

- Échelle de vue : `Schemas.DenomEchelle(Item)` / `TexteEchelle(Item)` (Elements.cs) lisent « Échelle de la vue » ou, si « Personnalisée », « Rapport de l'échelle personnalisée ».

Numéros de planche (Elements.cs) : `Schemas.NumeroPlancheUtilise(items, soi, numero)` (doublon, casse ignorée, vide permis) et `NumeroPlancheLibre(items)` (plus petit « 001, 002… » libre) ; le refus du doublon est dans `LignesItem` (FenetreArbre.cs).

Bulles de détail : `TracerDetail` / `BullesDetail` (Planches.cs) ; message JS `tracerDetail` (outil `bDetail` dans page.html) ; la vue enfant porte `Vue parente` (id) et `Zone cadrée (m)` ; le message `annots` envoie `bul` (rectangles en tirets + tête dans `prims2d`) ; `SupprimerItem` supprime les enfants ; `Schemas.EchelleDetail` choisit l'échelle.

- En-têtes groupés des nomenclatures : `FenetreListe.GroupesEntetes` (FenetreArbre.cs, paramètre « En-têtes groupés ») ; `PourPlanche` insère la ligne de groupes ; Planches.cs (aperçu et PDF) fusionne les cellules selon les étendues.

**Réseau radial** (`FenetreEdition.cs` `ReseauRadialSelection`, outil page `reseauR`, bouton « Réseau radial » du ruban) : un clic = centre de rotation, puis C# demande le nombre de membres et l'angle entre le premier et le dernier (360° = répartition tous les 360/n). Copies indépendantes, annulables, diffusées. Autotest : « réseau radial » ; `tools/test_interaction.py` : « réseau radial ».

`Escaliers.cs` : outil « Escalier » (ruban « Escalier » = outil `escalier`, deux clics, raccourci ST dans la page ; « Réglages escalier » = `ReglagesEscalier`) : `TracerEscalier` crée N - 1 marches (objets à axe, catégorie « Escaliers », blocs pleins du plan de travail au dessus de la marche), toutes avec le paramètre « Escalier » (identifiant commun) et « Marche » (rang) ; `HauteurEscalier` = distance au niveau au-dessus (3 m sinon). Annulation en une seule étape. IFC : `Ifc.Exporter` regroupe les marches par « Escalier » en un seul `IfcStairFlight` (STRAIGHT) dont la représentation porte un `IfcExtrudedAreaSolid` par marche. Autotest : étape « escalier » (dans la suite « pivoter / poutre »).

`Garde-corps.cs` : outil « Garde-corps » (ruban, outil `garde`, parcours comme le mur ; « Réglages garde-corps » = `ReglagesGardeCorps`) : `TracerGardeCorps` crée un objet à axe (catégorie « Garde-corps », bloc plein hauteur x épaisseur posé sur le plan de travail). Export IFC : `IfcRailing` GUARDRAIL (`Ifc.cs`, `Classe`). Autotest : « garde-corps » ; `tools/test_interaction.py` : « garde-corps ».

`Semelles.cs` : outil « Semelle » (ruban « Semelle » = `OutilSemelle`, « Réglages semelle » = `ReglagesSemelle`) : crée à la demande la famille « Semelle L x P x H » (catégorie « Fondations », partie décalée de -H pour que le dessus soit au plan de travail) ; IFC : `Ifc.Classe` Fondations → IfcFooting (PAD_FOOTING), l'extrusion est abaissée de LZ.
