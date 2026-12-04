# Carte de Revit 2027 → DirectBIM

Source : lecture directe de `RevitAPI.dll` 27.4 (2558 types publics, 394 classes d'éléments, 1223 catégories, 3847 paramètres intégrés). C'est la liste de ce qu'il faut couvrir.

## Principe Liveswarm (le fil rouge)
Tout est **en direct, à plusieurs, avec un curseur de couleur par personne** : humains et agents sont des utilisateurs de même rang. Cela remplace les mécanismes lourds de Revit (worksets, emprunt d'éléments, synchroniser avec le central) :
- **Présence** : curseur, vue, outil actif et sélection de chacun visibles partout (3D, plans, coupes, planches, tableaux, éditeur de familles).
- **Édition simultanée** : chaque modification est un événement (`events.jsonl`) ; pas de « synchroniser », pas de conflit bloquant. Un objet en cours d'édition affiche la couleur de la personne.
- **Suivre quelqu'un** : un clic pour voir sa vue en direct ; **pointer** pour montrer un endroit à tous.
- **Historique = journal d'événements** : retour dans le temps, « qui a fait quoi », annuler par personne.
- **Commentaires et revues ancrés** dans le modèle (remplace révisions/nuages manuels).
- **Agents** : un agent est un curseur de plus ; il propose, tu valides.

## Domaines Revit à couvrir (par classes de l'API)
| # | Domaine | Classes Revit | État |
|---|---|---|---|
| 1 | Document, éléments, paramètres, transactions | Document, Element, Parameter, Transaction, FilteredElementCollector, BuiltInParameter | socle fait (modèle, annuler/refaire) |
| 2 | Niveaux, quadrillages, plans de référence | Level, Grid, ReferencePlane, DatumPlane | niveaux faits |
| 3 | Vues | ViewPlan, ViewSection, View3D, ViewDrafting, ViewFamilyType, filtres, modèles de vue, phases, options de conception | 3D + plans faits |
| 4 | Planches et impression | ViewSheet, Viewport, Revision, PDFExportOptions, DWG/DGN/image | à faire |
| 5 | Annotations | Dimension, TextNote, IndependentTag, SpotDimension, FilledRegion, DetailCurve, symboles | à faire |
| 6 | Nomenclatures | ViewSchedule, ScheduleDefinition, ScheduleField, panneaux (PanelScheduleView) | liste de base faite |
| 7 | Architecture | Wall, Floor, Roof, Ceiling, Stairs, Railing, CurtainSystem, Opening, Toposolid, Room, Area | à faire |
| 8 | Structure | Column, Beam, Rebar, Truss, Foundation, analytique, connexions | à faire |
| 9 | MEP — électricité | ElectricalSystem, Wire, CableTray, Conduit, circuits, charges, schéma de nommage | cœur du métier : en priorité |
| 10 | MEP — CVC/plomberie | Duct, Pipe, MEPSystem, Space, Zone, fabrication | après l'électricité |
| 11 | Familles | Family, FamilyManager, FamilySymbol, FamilyInstance, formes (Extrusion, Sweep, Blend, Revolution), paramètres de famille, imbrication | éditeur de familles : gros chantier |
| 12 | Matériaux et rendu | Material, AppearanceAsset, FillPattern, LinePattern, GraphicsStyle | partiel (couleurs) |
| 13 | Liens et groupes | RevitLinkInstance, Group, AssemblyInstance, CAD / images / nuages de points | liens .dbim faits |
| 14 | Travail collaboratif | Workset, WorksharingUtils | remplacé par Liveswarm |
| 15 | Import/export | IFC (RevitAPI.IFC), DWG, PDF, gbXML, Navisworks, Excel | IFC à faire |
| 16 | Extensibilité | ExternalCommand, Events, ExtensibleStorage, DirectContext3D | API d'extensions faite |

## Ordre de travail
Chaque ligne suit la même séquence : modèle de données → outil dans l'interface → affichage → annuler/refaire → présence Liveswarm → import depuis Revit via ExecuteBim.
Priorités fixées par l'utilisateur : planches + PDF, coupes, modélisation, nomenclatures, IFC. Le métier de l'utilisateur (BE électrique) passe en premier dans chaque domaine : 9 avant 7, 8, 10.
