# Avancement de DirectBIM par rapport à Revit

Estimation honnête par domaine (100 % = ce que fait Revit dans ce domaine). À mettre à jour à chaque livraison ; le total est la moyenne simple.

| Domaine | Avancement |
|---|---|
| Visualisation 3D et navigation (zoom région, zoom précédent, masquer/isoler temporaire) | 76 % |
| Import d'une maquette Revit | 60 % |
| Équipe en direct (Liveswarm), en local seulement | 50 % |
| Interface et vocabulaire personnalisables (nouveau projet logique) | 52 % |
| Nomenclatures (regroupement, quantités, totaux Σ, colonne Pièce, modèles de départ, liste des planches, colonnes calculées et pourcentages) | 61 % |
| Plans (dessin 2D : poché, hachures, plumes, plan de couleurs des pièces, plan de plafond vers le haut) | 53 % |
| Planches et export PDF (couche vectorielle, nomenclatures sur planche, export de toutes les planches, tableau de révisions, numéros de détail, PDF d'un jeu de planches en un fichier) | 62 % |
| Coupes et élévations (repère de coupe dans les plans avec renvoi détail / planche, 4 élévations automatiques, coupes en vectoriel sur les planches/PDF : poché, hachures, traits fins) | 52 % |
| Modélisation (murs avec type et ligne de justification, dalles, CDC avec section et altitude, pose avec fantôme, déplacement, miroir, aligner, décalage, lignes, rectangles, cercles, coin (TR), fractionner (SL), réseau (AR), accroches, épingler (PN), mesure, similaires, filtrer, Tab, sélection à la Revit) | 50 % |
| Familles (paramétriques, rotation, symboles de plan, portes/fenêtres hébergées) | 33 % |
| Annotations (cotes, textes, étiquettes liées, quadrillages, révisions et nuages de révision, cote d'altitude) | 33 % |
| Pièces (détection par les murs, séparateurs de pièces, surface, étiquette, plan de couleurs par nom ou département) | 22 % |
| Électricité (circuits, tableaux, charges, phases, calibres, CDC en parcours avec raccords automatiques, classifications de charge et facteurs de demande) | 26 % |
| IFC (export IFC4 en volumes extrudés + propriétés, pièces IfcSpace, portes/fenêtres avec ouvertures ; pas d'import, pas de maillage ; chemins de câbles sur leur axe 3D avec raccords) | 24 % |
| **Total** | **≈ 46,7 %** |

## Historique
- 2026-12-07 (nuit, fin) : plan de plafond (bouton « Plan de plafond », paramètre de vue « Sens de vue » Vers le bas / Vers le haut) : la vue regarde au-dessus du plan de coupe (1,2 m, profondeur 2,5 m : valeurs de départ à moi), contour fin des plafonds, luminaires et murs coupés visibles, dans l'écran et dans la couche vectorielle du PDF. Source : aide Autodesk « View Range in a Reflected Ceiling Plan » (la profondeur de vue part du plan de coupe vers le haut). Vérifié dans la page (luminaires absents du plan ordinaire, présents dans le plan de plafond, 4 traits de contour en plus). Pas encore : plage de vue complète (haut / coupe / bas / profondeur), style de ligne « Au-delà », trame de plafond.
- 2026-12-07 (nuit, suite) : coupes et élévations en couche vectorielle dans les planches/PDF (`primsSec` dans page.html) : murs et dalles coupés en poché/hachures, objets derrière en trait fin, découpés au cadre de la vue. Vérifié : page (Chrome headless), build, et Windows (CI, passe native) : « 2 vue(s) vectorielle(s) sur 2 » dans la planche de test, PDF écrit ; sur la maquette de test la coupe ne contient presque que de la géométrie importée (non reprise en vectoriel, comme dans les plans), donc peu de traits visibles dans le PDF ; la passe complète sur la maquette réelle n'était pas terminée. Limites : pas de lignes cachées (les traits d'objets masqués se voient), pas encore dessiné à l'écran (seulement dans le PDF), rotation des familles ignorée comme dans les plans.
- 2026-12-07 (soir, suite) : plan de couleurs des pièces (par nom ou département, légende, PDF), révisions (nuage de révision, tableau sur la planche et dans le PDF, émission), liste des planches, murs avec type et ligne de justification, IFC des chemins de câbles sur leur axe avec raccords. Colonnes calculées des nomenclatures. Facteurs de demande électriques. Cote d'altitude, numéros de détail et renvoi dans le repère de coupe, PDF multipage (jeu de planches en un fichier, vérifié avec qpdf et pypdf). Total recalculé : 645 / 14 = 46,1 %.
- 2026-12-07 (nuit) : CDC intelligents (parcours, héritage section/altitude, montée, té, coude, croix, transition, nomenclature des raccords, sélection d'un parcours) ; les CDC sont dessinés dans le plan et le PDF.
- 2026-12-07 (après-midi) : export IFC : pièces → IfcSpace (contour extrudé sur 2,70 m, valeur de départ), portes/fenêtres → IfcDoor/IfcWindow, ouverture IfcOpeningElement dans le mur hôte (IfcRelVoidsElement + IfcRelFillsElement), d'après la structure du schéma IFC4 (non comparé à un export Revit, non ouvert dans un visualiseur IFC). Vérifié sur Windows (CI) : comptes et zéro référence cassée. Correction du total : la moyenne simple du tableau est ≈ 43 % (le « 48 % » précédent ne correspondait pas aux lignes).
- 2026-12-07 (nuit) : Séparateur de pièces (RS, bouton du ruban) : ligne rouge dans le plan qui ferme une zone sans mur pour la détection des pièces (concept de l'aide Autodesk « Room Separator » ; épaisseur de fermeture ≈ 5 cm, raccourci RS et couleur sont mes choix, non vérifiés dans Revit ; pas encore : affichage en 3D masqué, séparateur dans le PDF vérifié seulement via les traits du plan).
- 2026-12-07 (soir) : section et altitude des chemins de câbles, Filtrer la sélection, jonctions d'angle en onglet (plan et PDF), export de toutes les planches en PDF, quatre élévations automatiques ; CI en deux passes (extrait natif rapide : toutes les nouvelles fonctions vérifiées sur Windows).
- 2026-12-07 : colonne calculée « Pièce » (la pièce qui contient l'objet) dans les nomenclatures ; nomenclatures de départ (pièces, appareils par pièce, chemins de câbles).
- 2026-12-07 : Plafond (2,70 m au-dessus du niveau, valeur de départ) et Toit plat (2,80 m) tracés comme la dalle.
- 2026-12-07 : portes et fenêtres (familles « Porte simple », « Fenêtre simple », « Poteau 30 x 30 ») posées sur un mur (centrées sur l'axe, épaisseur du mur, tournées), mur interrompu dans le plan avec symbole (vantail + arc, cadre/vitrage), découpé aussi en 3D (segments, linteau, allège) ; pièces insensibles aux ouvertures ; bilan par phase du tableau.
- 2026-12-07 : Pièce (RM) : zone fermée par les murs du plan, contour + nom/numéro/surface dans le plan, objet de catégorie « Pièces » listable dans les nomenclatures (surface ≈ 1 %, grille de 2,5 cm). Pas encore : portes/ouvertures comme limites, séparateurs de pièces, plans de couleurs.
- 2026-12-07 : quadrillages (GR, trait mixte + bulle numérotée, dans tous les plans), étiquettes liées à un paramètre (TG) + Étiqueter tout, Couper/Prolonger un élément (TX), Coller aligné aux niveaux, Dupliquer la vue (avec détails).
- 2026-12-07 : repère de coupe dans les plans (ligne A → B, flèches de regard, tête numérotée), aussi dans le PDF vectoriel. Aide Autodesk « Create a Section View » : ligne de coupe + tête/queue ; le dessin exact (cercle, flèche) est une supposition. Vérifié : page (Chrome headless), build ; Windows : voir CI.
- 2026-12-07 : nomenclatures (et tableaux de circuits) placables sur une planche, dessinées en vecteur dans le PDF (bouton « Placer sur une planche » dans la nomenclature).
- 2026-12-07 : export IFC4 (Ifc.cs) : projet, site, bâtiment, niveaux, éléments en boîtes extrudées, classes IFC selon la catégorie, paramètres en jeu de propriétés. Structure vérifiée (références, nombre d'attributs d'après le schéma IFC4), pas ouvert dans un visualiseur IFC.
- 2026-12-07 : Réseau linéaire (AR, option « 2e » de l'aide Autodesk « Array »), circuits : ajouter/retirer/sélectionner ; les copies ne gardent plus le circuit.
- 2026-12-07 : points d'accroche à la Revit (extrémité, milieu, intersection, centre, plus proche ; SO pour désactiver) ; TR/SL/OF/MM visent l'axe des murs et chemins même sous un nuage de points (bug trouvé sur la vraie maquette : TR ne marchait pas sur les chemins de câbles).
- 2026-12-07 : Fractionner (SL, d'après l'aide Autodesk « Split Element »).
- 2026-12-07 : Couper/Prolonger en angle (TR, d'après l'aide Autodesk « Trim/Extend to Corner »), Épingler (PN : bloque déplacer, tourner, supprimer).
- 2026-12-07 : Cercle (48 segments), Mesurer, Sélectionner similaires ; circuits : phase, calibre, contrôle.
- 2026-12-07 : électricité : circuits (appareils → tableau, numéro, charge et courant apparents) et nomenclature de tableau avec totaux (colonnes « Σ »). Ajouter ce domaine à la liste fait baisser la moyenne (≈ 42 → 40 %) sans régression.
- 2026-12-06 (soir) : création/suppression/annulation sans attente, lignes et rectangles, MM sur un mur, DM, aligner comme Revit, nouveau projet logique.
- 2026-12-06 (suite) : miroir (MM), aligner (AL), décalage (OF), Tab pour changer l'objet pointé.
- 2026-12-06 : vitesse (correctif léger, journal en arrière-plan), sélection par cadre, rotation des objets importés, navigation Revit (ZR, ZE, ZO, ZS, ZP, HH, HI, HR, molette enfoncée).
- 2026-12-05 : cotes et textes dans les plans ; planches + PDF, coupes natives, murs/dalles, plan 2D (poché, hachures), recherche, lentilles, commentaires, historique.
