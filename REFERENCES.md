# Références : code open source et logiciels utiles à DirectBIM

Règle : DirectBIM garde la main sur son code et son vocabulaire. Une dépendance n'entre que pour un format ou un calcul que l'on ne veut pas réécrire, jamais pour l'interface ni le modèle. La seule dépendance NuGet actuelle est `Microsoft.Web.WebView2`. Les licences marquées « à vérifier » viennent de ma connaissance et n'ont pas été relues sur le dépôt : à contrôler avant tout ajout.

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

## Ce qui est fait avec ces références
- Export DXF d'une planche (`Dxf.cs`), sans dépendance, relu et audité avec ezdxf (voir AVANCEMENT.md).

## À décider (choix de direction, pour l'utilisateur)
1. Import DXF/DWG comme fond de plan (« Lier un CAD » de Revit) : ajouter netDxf ou ACadSharp, ou écrire notre lecteur DXF (texte, simple) ?
2. Licence de DirectBIM : propriétaire ou ouverte ? Elle conditionne l'usage des bibliothèques LGPL/GPL.
