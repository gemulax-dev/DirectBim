# Références : code open source et logiciels utiles à DirectBIM

Règle : DirectBIM garde la main sur son code et son vocabulaire. Une dépendance n'entre que pour un format ou un calcul que l'on ne veut pas réécrire, jamais pour l'interface ni le modèle. La seule dépendance NuGet actuelle est `Microsoft.Web.WebView2`. Les licences marquées « à vérifier » viennent de ma connaissance et n'ont pas été relues sur le dépôt : à contrôler avant tout ajout.

## Règle en vigueur jusqu'au choix de la licence (décision de l'utilisateur, 2026-12-08)
L'utilisateur veut d'abord développer DirectBIM à fond avant de choisir sa licence. Donc : aucune dépendance sous licence GPL, LGPL, AGPL ou communautaire dans le produit ; seulement MIT, BSD, Apache-2, Boost, ISC, ou notre propre code. Les logiciels sous licences contaminantes ne servent que d'outils externes (contrôle) ou de référence de comportement.

## Interdit comme source de code
- **ZWCAD** (ZWSOFT) : commercial et propriétaire, pas open source ([contrat de licence](https://www.zwsoft.com/zwcad/support/zwcad-eula)). On peut l'utiliser comme utilitaire pour ouvrir et vérifier les DXF/DWG que DirectBIM écrit ; on ne copie ni code ni comportement interne, et il ne dit rien du comportement de Revit.
- **Revit, AutoCAD** : références de comportement uniquement, par l'aide officielle Autodesk et l'enregistreur (`outils/revit-enregistreur`).

## Bibliothèques candidates (à n'ajouter qu'au moment du besoin)
| Besoin | Candidat | Licence | Remarque |
|---|---|---|---|
| Lire/écrire DXF | netDxf | MIT (affichée sur son dépôt) | .NET, DXF seulement. Pour l'import DXF d'un fond de plan. |
| Lire/écrire DXF et DWG | ACadSharp | MIT (à vérifier) | .NET, DWG et DXF ; encore en bêta (versions 3.x en NuGet). Pour « lier un CAD » comme Revit. |
| IFC (lecture, géométrie réelle) | IfcOpenShell | LGPL-3 (à vérifier) | C++/Python : à lancer comme outil externe pour contrôler nos exports, pas à lier. |
| IFC en .NET | xBIM Toolkit | CDDL pour les Essentials (à vérifier) | Candidat pour l'import IFC et la validation. |
| PDF (lecture/contrôle) | qpdf, pypdf | Apache-2 / BSD (à vérifier) | Déjà utilisés comme outils de contrôle, hors du produit. |
| Contrôle DXF | ezdxf (Python) | MIT (à vérifier) | Outil de test : relit et audite nos DXF. Pas dans le produit. |
| Rendu 3D | three.js | MIT | Déjà dans la page 3D. |
| Navigateur embarqué | WebView2 | Redistribuable Microsoft | Déjà utilisé. |

## Logiciels libres à étudier pour la 2D (comportement, pas code)
- **LibreCAD**, **QCAD (édition communautaire)** : dessin 2D ; commandes (décaler, couper, chanfrein…) et accroches. Licences GPL : on s'inspire du comportement, on ne copie pas le code (le projet n'est pas sous GPL).
- **FreeCAD (module BIM)**, **BlenderBIM / Bonsai** : modèles BIM et IFC en open source, utiles pour comparer nos exports IFC.

## Inventaire élargi (licences de mémoire : à vérifier avant tout ajout)
Légende d'usage : **P** = peut entrer dans le produit (licence permissive), **O** = outil externe de contrôle ou de test, **C** = comportement à étudier sans copier le code (GPL/AGPL/propriétaire), **D** = données ou normes.

### 2D et CAD
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| netDxf | MIT | P | lire/écrire DXF en .NET |
| ACadSharp | MIT | P | DWG + DXF en .NET (bêta) |
| ezdxf (Python) | MIT | O | audit de nos DXF |
| LibreDWG | GPL-3 | O/C | convertir DWG en DXF en ligne de commande, pas à lier |
| libdxfrw | GPL-2 | C | lecture DXF de LibreCAD |
| LibreCAD | GPL-2 | C | commandes 2D (décaler, couper, chanfrein), accroches |
| QCAD (édition communautaire) | GPL-3 | C | idem, bibliothèque de blocs et de hachures |
| FreeCAD (Draft, TechDraw, BIM) | LGPL-2+ | C | mise en plan, coupes, hachures ; son module TechDraw fait des planches |
| ODA Drawings SDK (Open Design Alliance) | commercial | C | référence du format DWG, pas open source |
| Clipper2 | Boost | P | union/différence de polygones (poché, jonctions de murs, pièces) |
| NetTopologySuite | BSD-3 | P | géométrie 2D (tampons, intersections, pièces) |
| mapbox/earcut, poly2tri | ISC / BSD | P | triangulation de polygones (dalles, pièces) |
| Hershey fonts, polices Noto (OFL) | domaine public / OFL | P | polices vectorielles pour textes CAD |

### BIM et IFC
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| IfcOpenShell (+ IfcConvert) | LGPL-3 | O | relire nos IFC, géométrie réelle, comparer |
| xBIM Toolkit | CDDL (Essentials) | P? | import IFC en .NET (licence à lire de près) |
| That Open (web-ifc, engine) | MPL-2.0 | P | lire l'IFC dans la page three.js |
| BlenderBIM / Bonsai | GPL-3 | C | référence open source d'un outil BIM complet |
| FreeCAD BIM | LGPL-2+ | C | murs, dalles, pièces, nomenclatures |
| xeokit | AGPL-3 | C | visionneuse BIM web (licence contaminante) |
| BIMserver | AGPL-3 | C | serveur IFC |
| Speckle | Apache-2 | P/C | échange de données BIM, connecteurs (dont Revit) |
| buildingSMART IFC4 / IFC4.3 (EXPRESS, doc) | libre | D | schéma officiel |
| buildingSMART Sample-Test-Files, Duplex | libres | D | maquettes IFC de test |
| bSDD (buildingSMART Data Dictionary) | API libre | D | classifications et vocabulaire (électricité) |
| BCF (BIM Collaboration Format) | libre | D | commentaires/revues interopérables (pour Liveswarm) |
| Solibri, BIMcollab Zoom, usBIM, FZK Viewer, BIMvision | gratuits non libres | O | visionneuses pour contrôler nos IFC |

### PDF et impression
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| PDFsharp | MIT | P | alternative à PdfMini si besoin |
| PdfPig | Apache-2 | P | lire un PDF (import de fond de plan) |
| PDFium (PDFiumSharp) | BSD | P | afficher un PDF dans une planche |
| pdf.js | Apache-2 | P | idem dans la page web |
| qpdf, pypdf | Apache-2 / BSD | O | déjà utilisés pour valider les PDF |
| veraPDF | GPL/MPL | O | conformité PDF/A |
| iText, MuPDF, Ghostscript, poppler | AGPL / GPL | C | à éviter dans le produit |

### 3D, maillage, rendu
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| three.js | MIT | P | déjà utilisé |
| Babylon.js | Apache-2 | C | autre moteur web, pour comparer |
| Open CASCADE (OCCT) | LGPL-2.1 | C/P | solides, booléens, congés (familles, ouvertures) |
| Manifold | Apache-2 | P | booléens de maillages rapides |
| geometry3Sharp | Boost | P | maillages et booléens en .NET |
| Assimp | BSD | P | import de formats 3D |
| glTF + meshoptimizer + Draco | libres | P | export/compression 3D |
| CadQuery, OpenSCAD | Apache-2 / GPL-2 | C | modélisation paramétrique par code (familles) |

### Électricité et calcul
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| pandapower | BSD-3 | O | vérifier nos calculs de charge et de chute de tension |
| OpenDSS | BSD | O | idem |
| QElectroTech | GPL-2 | C | schémas électriques, bibliothèque de symboles |
| KiCad | GPL-3 | C | éditeur de schémas, bibliothèques de symboles |
| Radiance | BSD-like | O | éclairage naturel/artificiel |
| DIALux evo, Relux | gratuits non libres | O | éclairement, fichiers photométriques (IES, LDT) |
| Fichiers photométriques IES / EULUMDAT | formats ouverts | D | luminaires réels (priorité électricité) |
| Normes (NF C 15-100, IEC 60364) | payantes | D | non libres : les valeurs viennent de l'utilisateur |

### Collaboration en direct (Liveswarm)
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| Yjs, Automerge | MIT | C/P | CRDT : fusion d'éditions simultanées sans conflit |
| SignalR | MIT | P | temps réel via serveur si on quitte les fichiers partagés |
| Liveblocks, Figma multiplayer | propriétaires | C | références d'ergonomie (curseurs colorés) |

### Interface, polices, données
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| AvalonEdit | MIT | P | éditeur de texte (formules, Lexique) |
| AvalonDock | MS-PL | P | panneaux ancrables à la Revit |
| SkiaSharp | MIT | P | dessin 2D hors WPF (vignettes, export image) |
| ClosedXML, NPOI | MIT / Apache-2 | P | export Excel des nomenclatures |
| CsvHelper | MS-PL/Apache-2 | P | export CSV |
| QuestPDF | licence communautaire (non libre) | C | à éviter |

### Outils côté Revit
| Nom | Licence | Usage | Pour quoi |
|---|---|---|---|
| RevitLookup | MIT | O | inspecter un modèle Revit (utile pour l'enregistreur) |
| pyRevit | GPL-3 | C | scripts Revit, idées de commandes |
| Dynamo | Apache-2 | C | programmation visuelle sur Revit |
| Revit API docs, aide Autodesk | gratuits | D | comportement officiel à citer |

### Outils de test et de CI
Playwright (Apache-2), GitHub Actions, Chrome headless, ezdxf, pypdf, qpdf : déjà dans la chaîne ou prêts à y entrer.

### Ordre d'adoption proposé (priorités du projet)
1. Planches/PDF/DXF : ezdxf et qpdf pour contrôler (déjà fait), puis PdfPig ou PDFium pour importer un PDF en fond de plan.
2. Coupes et plans : Clipper2 (poché propre, jonctions de murs).
3. IFC : IfcOpenShell en contrôle, puis web-ifc ou xBIM pour l'import.
4. Électricité : fichiers IES/LDT pour les luminaires, pandapower pour recouper nos calculs.
5. Nomenclatures : ClosedXML pour l'export Excel.

## Ce qui est fait avec ces références
- Export DXF d'une planche et import DXF en lignes de détail (`Dxf.cs`, `ImportDxf.cs`), sans dépendance, contrôlés avec ezdxf (voir AVANCEMENT.md).

## À décider (choix de direction, pour l'utilisateur)
1. Import DXF/DWG comme fond de plan (« Lier un CAD » de Revit) : ajouter netDxf ou ACadSharp, ou écrire notre lecteur DXF (texte, simple) ?
2. Licence de DirectBIM : propriétaire ou ouverte ? Elle conditionne l'usage des bibliothèques LGPL/GPL.
