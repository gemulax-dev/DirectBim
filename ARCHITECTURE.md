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
| FenetreArbre.cs | Arborescence, panneau de propriétés, items, ouverture des vues et plans (`OuvrirVue`). |
| FenetreEdition.cs | Sélection, annuler/refaire (instantanés avant/après), déplacer, copier/coller, niveaux auto. |
| Extensions.cs | API d'extensions (`IExtension`, `IContexte`), chargement des DLL de `%LOCALAPPDATA%\DirectBIM\extensions`. |
| Vue3D.cs | Pont vers la page : scène, géométrie, sélection, plans, caméra, curseurs. `Parasite()` masque les catégories 2D. |
| PageWeb.cs | Moteur 3D : instancing, arêtes, styles, gizmo, plan (ortho + coupe), picking. |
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

## Outils de test (côté Claude)
SDK .NET 10 (`dotnet build -p:EnableWindowsTargeting=true`), DLL Revit fournies par l'utilisateur (`-p:RevitDir=...`), page 3D testée dans Chrome headless avec three en local (stub de `chrome.webview`). La fenêtre WPF elle-même ne se teste que sous Windows.

## Carte de Revit
Voir `REVIT_MAP.md` : tous les domaines de Revit 2027 à couvrir et le principe Liveswarm.

## Feuille de route
1. Socle (fait) · 2. Planches + export PDF, coupes (hachures, repères) · 3. Outils de modélisation, éditeur de familles · 4. Nomenclatures, paramètres partagés, phases, filtres · 5. IFC (lecture/écriture) · + rotation, annuler pour les items, comptes en ligne.
