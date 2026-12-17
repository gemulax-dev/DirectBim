using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Microsoft.Win32;

namespace DirectBim
{
    /// <summary>Arborescence (vues, légendes, listes, planches, blocs, ensembles, liens, objets) et panneau de propriétés.</summary>
    public partial class Fenetre
    {
        // ---------- arborescence
        void RemplirArbre()
        {
            _maj = true;
            _arbre.Items.Clear();
            var racine = new TreeViewItem { Header = "📁 " + _projet.Nom, Tag = "@racine", IsExpanded = true };
            foreach (string code in Lexique.Codes)
            {
                Mot mot = Lexique.De(code);
                List<Item> items = _projet.Items.Where(x => x.Genre == code).OrderBy(x => x.Nom).ToList();
                var groupe = new TreeViewItem { Header = mot.Icone + " " + mot.Pluriel + " (" + items.Count + ")", Tag = "genre:" + code, IsExpanded = true };
                // dossiers d'arborescence (paramètre « Dossier d'arborescence », avec « / » entre les niveaux) : organisation du navigateur
                var dossiers = new Dictionary<string, TreeViewItem> { { "", groupe } };
                Func<string, TreeViewItem> dossierDe = null;
                dossierDe = chemin =>
                {
                    TreeViewItem d;
                    if (dossiers.TryGetValue(chemin, out d)) return d;
                    int i = chemin.LastIndexOf('/');
                    TreeViewItem parent = dossierDe(i < 0 ? "" : chemin.Substring(0, i));
                    d = new TreeViewItem { Header = "📁 " + (i < 0 ? chemin : chemin.Substring(i + 1)), Tag = "@dossier:" + code + ":" + chemin, IsExpanded = false };
                    parent.Items.Add(d);
                    dossiers[chemin] = d;
                    return d;
                };
                foreach (Item it in items)
                {
                    TreeViewItem parent = dossierDe((it.Valeur("Dossier d'arborescence", "") ?? "").Trim('/', ' '));
                    var n = new TreeViewItem { Header = mot.Icone + " " + it.Nom, Tag = it };
                    if (it.Genre != "commentaire" && it.Genre != "lentille" && it.Genre != "annotation") n.ContextMenu = MenuRanger(it);
                    parent.Items.Add(n);
                    if (it == _selItem || it == _ongletActif)
                    {
                        if (it == _selItem) n.IsSelected = true;
                        for (TreeViewItem p = parent; p != null; p = p.Parent as TreeViewItem) p.IsExpanded = true;
                    }
                }
                racine.Items.Add(groupe);
            }
            // Objets : dossiers repliés, les objets d'un dossier ne sont construits qu'à l'ouverture (rapide même avec des milliers d'objets)
            var objets = new TreeViewItem { Header = "🧊 Objets (" + _projet.Objets.Count + ")", Tag = "", IsExpanded = true };
            var noeuds = new Dictionary<string, TreeViewItem> { { "", objets } };
            var parDossier = _projet.Objets.GroupBy(x => x.Dossier ?? "").ToDictionary(g => g.Key, g => g.ToList());
            Func<string, TreeViewItem> assurer = null;
            assurer = chemin =>
            {
                TreeViewItem n;
                if (noeuds.TryGetValue(chemin, out n)) return n;
                int i = chemin.LastIndexOf('/');
                TreeViewItem parent = assurer(i < 0 ? "" : chemin.Substring(0, i));
                List<Objet> contenu;
                parDossier.TryGetValue(chemin, out contenu);
                n = new TreeViewItem { Header = "📁 " + (i < 0 ? chemin : chemin.Substring(i + 1)) + (contenu != null ? " (" + contenu.Count + ")" : ""), Tag = chemin, IsExpanded = false };
                parent.Items.Add(n);
                noeuds[chemin] = n;
                if (contenu != null)
                {
                    var vide = new TreeViewItem { Header = "…", Tag = "@vide" };
                    n.Items.Add(vide);
                    TreeViewItem dossier = n; bool fait = false;
                    n.Expanded += (sx, ex) =>
                    {
                        if (fait || ex.OriginalSource != dossier) return;
                        fait = true; bool avant = _maj; _maj = true;
                        dossier.Items.Remove(vide);
                        foreach (Objet o in contenu)
                        {
                            var it = new TreeViewItem { Header = (o.EstCdc ? "▬ " : "▪ ") + o.Nom, Tag = o };
                            dossier.Items.Add(it);
                            if (o == _sel) it.IsSelected = true;
                        }
                        _maj = avant;
                    };
                }
                return n;
            };
            foreach (string d in _projet.Dossiers.Concat(parDossier.Keys).Where(x => x.Length > 0).Distinct().OrderBy(x => x)) assurer(d);
            // dossier de l'objet sélectionné : on le déplie (ses parents aussi)
            if (_sel != null && !string.IsNullOrEmpty(_sel.Dossier))
            {
                string chemin = "";
                foreach (string morceau in _sel.Dossier.Split('/'))
                {
                    chemin = chemin.Length == 0 ? morceau : chemin + "/" + morceau;
                    TreeViewItem n;
                    if (noeuds.TryGetValue(chemin, out n)) n.IsExpanded = true;
                }
            }
            racine.Items.Add(objets);
            _arbre.Items.Add(racine);
            _maj = false;
        }

        void ChoixArbre(object tag)
        {
            var o = tag as Objet;
            if (o != null) { Selectionner(o); return; }
            var item = tag as Item;
            if (item != null) { Selectionner(null); _selItem = item; _genreSel = item.Genre; MajChamps(); return; }
            string t = Convert.ToString(tag) ?? "";
            _selItem = null;
            if (t.StartsWith("genre:")) { _genreSel = t.Substring(6); Selectionner(null); }
            else { _genreSel = ""; _dossierSel = t.StartsWith("@") ? "" : t; Selectionner(null); }
        }

        void ChoixFrere(int i)
        {
            if (_sel != null)
            {
                var liste = Freres(_sel);
                if (i >= 0 && i < liste.Count) { Selectionner(liste[i]); RemplirArbre(); }
            }
            else if (_selItem != null)
            {
                var liste = _projet.Items.Where(x => x.Genre == _selItem.Genre).ToList();
                if (i >= 0 && i < liste.Count) { _selItem = liste[i]; RemplirArbre(); MajChamps(); }
            }
        }

        /// <summary>Objets du même genre dans le même dossier (liste déroulante du panneau), au plus 400.</summary>
        List<Objet> Freres(Objet o)
        {
            var l = _projet.Objets.Where(x => x.Type == o.Type && (x.Dossier ?? "") == (o.Dossier ?? "")).Take(400).ToList();
            if (!l.Contains(o)) l.Insert(0, o);
            return l;
        }

        string[] Niveaux() { return _projet.Items.Where(x => x.Genre == "niveau").OrderBy(x => P(x.Valeur("Altitude (m)", "0"))).Select(x => x.Nom).ToArray(); }

        // ---------- panneau de propriétés
        void MajChamps()
        {
            if (_sel != null)
            {
                Objet o = _sel;
                var freres = Freres(o);
                Objet avant = Cloner(o);
                string titreMulti = _selIds.Count > 1 ? (o.EstCdc ? "CDC" : "Équipement") + " (+" + (_selIds.Count - 1) + ")" : (o.EstCdc ? "CDC" : "Équipement");
                _prop.Afficher(o.EstCdc ? "▬" : "▪", titreMulti, freres.Select(x => x.Nom + " (" + x.Id + ")").ToList(), Math.Max(0, freres.IndexOf(o)), LignesObjet(o),
                    () =>
                    {
                        Historiser("Modifier " + o.Nom, new List<Pas> { new Pas { Id = o.Id, Avant = avant, Apres = Cloner(o) } });
                        Reconstruire(o); RemplirArbre(); Diffuser(o); MajChamps();
                    });
            }
            else if (_selItem != null)
            {
                Item it = _selItem;
                Mot mot = Lexique.De(it.Genre);
                var freres = _projet.Items.Where(x => x.Genre == it.Genre).ToList();
                _prop.Afficher(mot.Icone, mot.Singulier, freres.Select(x => x.Nom).ToList(), Math.Max(0, freres.IndexOf(it)), LignesItem(it),
                    () =>
                    {
                        it.Params["Modifié par"] = _moi.Pseudo;
                        RemplirArbre(); DiffuserItem(it);
                        if (it.Genre == "niveau") foreach (Objet m in RecalerMursContraints()) { Reconstruire(m); Diffuser(m); }
                        if (it.Genre == "lien") ReconstruireLiens();
                        MajChamps();
                    },
                    it.Genre == "vue" ? (it.Valeur("Type de vue", "3D").StartsWith("Plan") ? "📐  Ouvrir ce plan" : "🎥  Aller dans cette vue") : it.Genre == "liste" ? "📋  Ouvrir le tableau" : it.Genre == "lien" ? "🔗  Recharger le lien" : null,
                    () => OuvrirItem(it));
            }
            else _prop.Vider();
        }

        List<Ligne> LignesObjet(Objet o)
        {
            var l = new List<Ligne>();
            string ident = Schemas.Ident;
            l.Add(new Ligne { Section = ident, Titre = "Nom", Valeur = o.Nom, Appliquer = v => o.Nom = v });

            string typeBloc = o.EstCdc ? "CDC" : "Équipement";
            var blocs = _projet.Items.Where(x => x.Genre == "bloc" && x.Valeur("Type", "Équipement") == typeBloc).ToList();
            Item bc = blocs.FirstOrDefault(b => b.Id == o.Bloc);
            l.Add(new Ligne
            {
                Section = ident, Titre = Lexique.De("bloc").Singulier, Valeur = bc == null ? "<Aucun>" : bc.Nom,
                Choix = new[] { "<Aucun>" }.Concat(blocs.Select(b => b.Nom)).ToArray(),
                Appliquer = v => { Item b = blocs.FirstOrDefault(x => x.Nom == v); o.Bloc = b == null ? "" : b.Id; if (b != null) AppliquerBloc(o, b); }
            });
            l.Add(new Ligne { Section = ident, Titre = "Dossier", Valeur = o.Dossier ?? "", Appliquer = v => o.Dossier = NormDossier(v) });
            var ensembles = _projet.Items.Where(x => x.Genre == "ensemble").ToList();
            Item en = ensembles.FirstOrDefault(x => x.Id == o.Ensemble);
            l.Add(new Ligne
            {
                Section = ident, Titre = Lexique.De("ensemble").Singulier, Valeur = en == null ? "<Aucun>" : en.Nom,
                Choix = new[] { "<Aucun>" }.Concat(ensembles.Select(x => x.Nom)).ToArray(),
                Appliquer = v => { Item x = ensembles.FirstOrDefault(y => y.Nom == v); o.Ensemble = x == null ? "" : x.Id; }
            });

            l.Add(new Ligne { Section = "Position", Titre = o.EstCdc ? "Départ X (m)" : "X (m)", Valeur = N(o.X), Appliquer = v => o.X = P(v) });
            l.Add(new Ligne { Section = "Position", Titre = o.EstCdc ? "Départ Y (m)" : "Y (m)", Valeur = N(o.Y), Appliquer = v => o.Y = P(v) });
            l.Add(new Ligne { Section = "Position", Titre = o.EstCdc ? "Départ Z (m)" : "Z (m)", Valeur = N(o.Z), Appliquer = v => o.Z = P(v) });
            if (o.EstCdc)
            {
                l.Add(new Ligne { Section = "Position", Titre = "Arrivée X (m)", Valeur = N(o.X2), Appliquer = v => o.X2 = P(v) });
                l.Add(new Ligne { Section = "Position", Titre = "Arrivée Y (m)", Valeur = N(o.Y2), Appliquer = v => o.Y2 = P(v) });
                l.Add(new Ligne { Section = "Position", Titre = "Arrivée Z (m)", Valeur = N(o.Z2), Appliquer = v => o.Z2 = P(v) });
                l.Add(new Ligne { Section = "Dimensions", Titre = "Largeur (m)", Valeur = N(o.Largeur), Appliquer = v => o.Largeur = P(v) });
                if (o.Params.TryGetValue("Catégorie", out string catP) && catP == "Pièces" && !o.EstCdc)
                {
                    string supP; o.Params.TryGetValue(ParamLimiteSup, out supP);
                    l.Add(new Ligne { Section = "Contraintes", Titre = ParamDecalageBasePiece, Valeur = N(DecalageBasePiece(o)), Appliquer = v => o.Params[ParamDecalageBasePiece] = N(P(v)) });
                    l.Add(new Ligne { Section = "Contraintes", Titre = ParamLimiteSup, Valeur = string.IsNullOrEmpty(supP) ? "Aucune" : supP, Choix = new[] { "Aucune" }.Concat(Niveaux()).ToArray(), Appliquer = v => { if (v == "Aucune") o.Params.Remove(ParamLimiteSup); else o.Params[ParamLimiteSup] = v; } });
                    l.Add(new Ligne { Section = "Contraintes", Titre = ParamDecalageLimite, Valeur = o.Params.ContainsKey(ParamDecalageLimite) ? o.Params[ParamDecalageLimite] : "0", Appliquer = v => o.Params[ParamDecalageLimite] = N(P(v)) });
                    l.Add(new Ligne { Section = "Dimensions", Titre = "Hauteur non bornée (m)", Valeur = N(HauteurPiece(_projet, o)), Lecture = true });
                }
                if (EstMur(o))
                {
                    l.Add(new Ligne { Section = "Position", Titre = "Décalage de base (m)", Valeur = N(DecalageBaseMur(o)), Appliquer = v => FixerDecalageBaseMur(o, P(v)) });
                    l.Add(new Ligne { Section = "Contraintes", Titre = "Contrainte supérieure", Valeur = ContrainteSupMur(o), Choix = new[] { MurNonConnecte }.Concat(Niveaux()).ToArray(), Appliquer = v => FixerContrainteSupMur(o, v) });
                    l.Add(new Ligne { Section = "Contraintes", Titre = "Décalage supérieur (m)", Valeur = N(DecalageSupMur(o)), Appliquer = v => FixerDecalageSupMur(o, P(v)) });
                    l.Add(new Ligne { Section = "Dimensions", Titre = "Hauteur non connectée (m)", Valeur = N(o.Hauteur), Appliquer = v => FixerHauteurMur(o, P(v)) });
                }
                else if (EstPoutre(o))
                {
                    l.Add(new Ligne { Section = "Position", Titre = "Décalage de départ (m)", Valeur = N(DecalagePoutre(o, true)), Appliquer = v => FixerDecalagePoutre(o, true, P(v)) });
                    l.Add(new Ligne { Section = "Position", Titre = "Décalage de fin (m)", Valeur = N(DecalagePoutre(o, false)), Appliquer = v => FixerDecalagePoutre(o, false, P(v)) });
                    l.Add(new Ligne { Section = "Position", Titre = "Justification Z", Valeur = JustPoutre(o), Appliquer = v => FixerJustificationPoutre(o, v) });
                    l.Add(new Ligne { Section = "Dimensions", Titre = "Hauteur (m)", Valeur = N(o.Hauteur), Appliquer = v => FixerHauteurPoutre(o, P(v)) });
                }
                else l.Add(new Ligne { Section = "Dimensions", Titre = "Hauteur (m)", Valeur = N(o.Hauteur), Appliquer = v => o.Hauteur = P(v) });
            }
            else
            {
                l.Add(new Ligne { Section = "Dimensions", Titre = "Longueur X (m)", Valeur = N(o.LX), Appliquer = v => o.LX = P(v) });
                l.Add(new Ligne { Section = "Dimensions", Titre = "Longueur Y (m)", Valeur = N(o.LY), Appliquer = v => o.LY = P(v) });
                l.Add(new Ligne { Section = "Dimensions", Titre = "Hauteur (m)", Valeur = N(o.LZ), Appliquer = v => o.LZ = P(v) });
            }
            l.Add(new Ligne { Section = "Apparence", Titre = "Couleur", Valeur = o.Couleur, Appliquer = v => o.Couleur = v });
            if (EstLigneDetail(o)) l.Add(new Ligne { Section = "Apparence", Titre = "Style de ligne", Valeur = StyleDeLigne(o), Choix = StylesLigne, Appliquer = v => { if (StylesLigne.Contains(v)) o.Params["Style de ligne"] = v; } });
            string catFav = o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"].Length > 0 ? o.Params["Catégorie"] : (o.EstCdc ? "CDC" : "Équipement");
            foreach (var kv in o.Params.OrderBy(k => k.Key, StringComparer.CurrentCultureIgnoreCase).ToList())
            {
                string cle = kv.Key;
                if (cle == "Style de ligne" && EstLigneDetail(o)) continue;   // déjà proposé dans « Apparence »
                l.Add(new Ligne { Section = "Paramètres", Titre = cle, Valeur = kv.Value, CleFav = catFav + "|" + cle, Appliquer = v => o.Params[cle] = v });
            }
            l.Add(new Ligne
            {
                Section = "Édition en bloc", Titre = "clé=valeur, une par ligne", Multi = true,
                Valeur = string.Join("\n", o.Params.Select(k => k.Key + "=" + k.Value)),
                Appliquer = v =>
                {
                    var neuf = new Dictionary<string, string>();
                    foreach (string ligne in v.Split('\n'))
                    {
                        int i = ligne.IndexOf('=');
                        if (i > 0) neuf[ligne.Substring(0, i).Trim()] = ligne.Substring(i + 1).Trim();
                    }
                    o.Params = neuf;
                }
            });
            return l;
        }

        static void AppliquerBloc(Objet o, Item b)
        {
            if (o.EstCdc)
            {
                o.Largeur = P(b.Valeur("Largeur CDC (m)", "0.3")); o.Hauteur = P(b.Valeur("Hauteur CDC (m)", "0.06"));
            }
            else
            {
                o.LX = P(b.Valeur("Longueur X (m)", "0.6")); o.LY = P(b.Valeur("Longueur Y (m)", "0.4")); o.LZ = P(b.Valeur("Hauteur (m)", "0.8"));
            }
            o.Couleur = b.Valeur("Couleur", o.Couleur);
        }

        List<Ligne> LignesItem(Item it)
        {
            var l = new List<Ligne>();
            l.Add(new Ligne { Section = Schemas.Ident, Titre = "Nom", Valeur = it.Nom, Appliquer = v => it.Nom = v });
            foreach (Def d in Schemas.Pour(it.Genre))
            {
                Def def = d;
                string valeur = def.Lecture ? Calcule(it, def) : it.Valeur(def.Cle, def.Defaut);
                l.Add(new Ligne { Section = def.Section, Titre = def.Cle, Valeur = valeur, Choix = def.Cle == "Niveau" ? Niveaux() : def.Cle == "Niveau de base de la sous-couche" || def.Cle == "Niveau supérieur de la sous-couche" ? new[] { "Aucun" }.Concat(Niveaux()).ToArray() : def.Choix, Lecture = def.Lecture, Multi = def.Multi, Appliquer = def.Lecture ? (Action<string>)null : (v =>
                {
                    if (it.Genre == "planche" && def.Cle == "Numéro" && Schemas.NumeroPlancheUtilise(_projet.Items, it, v))
                    { MessageBox.Show("Le numéro de planche « " + v + " » est déjà utilisé : choisis-en un autre.", "Planche"); return; }
                    it.Params[def.Cle] = v;
                }) });
            }
            return l;
        }

        string Calcule(Item it, Def d)
        {
            if (d.Cle == "Modifié par" || it.Genre == "commentaire" || it.Genre == "annotation") return it.Valeur(d.Cle, "");
            if (it.Genre == "vue" && (d.Cle == "Planche" || d.Cle == "Numéro de la planche"))
            {
                Item pl = _projet.Items.FirstOrDefault(x => x.Genre == "planche" && x.Valeur("Vues placées").Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).Contains(it.Nom));
                if (d.Cle == "Planche") return pl == null ? "<Aucune>" : pl.Nom;
                return pl == null ? "" : pl.Valeur("Numéro");
            }
            if (it.Genre == "ensemble" && d.Cle == "Nombre d'objets") return _projet.Objets.Count(x => x.Ensemble == it.Id).ToString();
            return "";
        }

        // ---------- ajouter / supprimer / ouvrir
        void MenuAjouter(Button b)
        {
            var m = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            Action<string, Action> ajout = (t, a) => { var mi = new MenuItem { Header = t }; mi.Click += (s, e) => a(); m.Items.Add(mi); };
            ajout("📁 Dossier", AjouterDossier);
            ajout("▪ Équipement", () => Ajouter("equipement"));
            ajout("▬ CDC", () => Ajouter("cdc"));
            m.Items.Add(new Separator());
            foreach (string code in Lexique.Codes)
            {
                string c = code;
                if (c == "commentaire" || c == "lentille" || c == "annotation" || c == "revision" || c == "infosprojet" || c == "jeu") continue;   // créés depuis leur propre bouton
                Mot mot = Lexique.De(c);
                ajout(mot.Icone + " " + mot.Singulier + (c == "vue" ? " 3D (depuis ma position)" : ""), () => AjouterItem(c));
                if (c == "vue") ajout("📐 Plan de niveau…", AjouterPlan);
            }
            m.IsOpen = true;
        }

        void AjouterItem(string genre)
        {
            Mot mot = Lexique.De(genre);
            string nom = Demander(mot.Singulier + " : nom");
            if (nom.Length == 0) return;
            var it = new Item { Genre = genre, Nom = nom };
            if (genre == "vue")
            {
                it.Params["Position X (m)"] = N(Math.Round(_oeil.X, 3)); it.Params["Position Y (m)"] = N(Math.Round(_oeil.Y, 3)); it.Params["Position Z (m)"] = N(Math.Round(_oeil.Z, 3));
                it.Params["Azimut (°)"] = N(Math.Round(_lacet * 180 / Math.PI, 1)); it.Params["Inclinaison (°)"] = N(Math.Round(_tangage * 180 / Math.PI, 1));
                it.Params["Angle de vue (°)"] = N(_fov);
            }
            else if (genre == "niveau")
            {
                var alts = _projet.Items.Where(x => x.Genre == "niveau").Select(x => P(x.Valeur("Altitude (m)", "0"))).ToList();
                it.Params["Altitude (m)"] = N(alts.Count > 0 ? alts.Max() + 3 : 0);
            }
            else if (genre == "planche") it.Params["Numéro"] = Schemas.NumeroPlancheLibre(_projet.Items);
            else if (genre == "lien")
            {
                var d = new OpenFileDialog { Filter = "DirectBIM (*.dbim)|*.dbim", Title = "Fichier à lier" };
                if (TestBoites.Dlg(d) == true) it.Params["Chemin du fichier (.dbim)"] = d.FileName;
            }
            FinAjoutItem(it);
        }

        /// <summary>Bouton « Infos projet » : sélectionne l'élément unique des informations du projet, en le créant au premier appel (voir InfosProjet.cs).</summary>
        internal void OuvrirInfosProjet()
        {
            Item it = InfosProjet.Trouver(_projet);
            if (it == null) { FinAjoutItem(new Item { Genre = InfosProjet.Genre, Nom = Lexique.De(InfosProjet.Genre).Singulier }); return; }
            Selectionner(null); _selItem = it; _genreSel = it.Genre; RemplirArbre(); MajChamps();
        }

        void FinAjoutItem(Item it)
        {
            it.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(it);
            Selectionner(null); _selItem = it; _genreSel = it.Genre;
            RemplirArbre(); MajChamps();
            DiffuserItem(it);
            if (it.Genre == "lien") ReconstruireLiens();
        }

        /// <summary>Dupliquer la vue active (Revit : Duplicate / Duplicate with Detailing) : copie des réglages, et avec détails des annotations de la vue.</summary>
        void DupliquerVue()
        {
            Item v = _ongletActif ?? _selItem;
            if (v == null || v.Genre != "vue") { _etat.Text = "Ouvre ou sélectionne une vue à dupliquer."; return; }
            string mode = Choisir("Dupliquer la vue", new[] { "Dupliquer", "Dupliquer avec détails" }); if (string.IsNullOrEmpty(mode)) return;
            Item c = CopierVue(v, mode == "Dupliquer avec détails", true);
            _etat.Text = "Vue « " + c.Nom + " » créée" + (mode == "Dupliquer" ? "." : " avec ses annotations.");
        }

        /// <summary>Copie d'une vue (réglages, et avec détails ses annotations) ; ajoutée au projet et diffusée. « Planche » et « Numéro de la planche » ne sont pas recopiés : la copie n'est sur aucune planche.</summary>
        internal Item CopierVue(Item v, bool avecDetails, bool selectionner)
        {
            int n = 1; while (_projet.Items.Any(x => x.Genre == "vue" && x.Nom == v.Nom + " - Copie " + n)) n++;
            var c = new Item { Genre = "vue", Nom = v.Nom + " - Copie " + n };
            foreach (var kv in v.Params) if (kv.Key != "Planche" && kv.Key != "Numéro de la planche" && kv.Key != "Modifié par") c.Params[kv.Key] = kv.Value;
            if (selectionner) FinAjoutItem(c); else { c.Params["Modifié par"] = _moi.Pseudo; _projet.Items.Add(c); DiffuserItem(c); }
            if (avecDetails)
            {
                foreach (Item a in _projet.Items.Where(x => x.Genre == "annotation" && x.Valeur("Vue") == v.Id).ToList())
                {
                    var b = new Item { Genre = "annotation", Nom = a.Nom };
                    foreach (var kv in a.Params) b.Params[kv.Key] = kv.Value;
                    b.Params["Vue"] = c.Id; _projet.Items.Add(b); DiffuserItem(b);
                }
                RemplirArbre();
            }
            return c;
        }

        void AjouterPlan()
        {
            string[] niveaux = Niveaux();
            if (niveaux.Length == 0) { MessageBox.Show("Crée d'abord un niveau : + Ajouter, puis Niveau.", "Plan"); return; }
            string n = Choisir("Plan de quel niveau ?", niveaux);
            if (n.Length == 0) return;
            var it = new Item { Genre = "vue", Nom = "Plan - " + n };
            it.Params["Type de vue"] = "Plan"; it.Params["Niveau"] = n; it.Params["Hauteur de coupe (m)"] = "3.5"; it.Params["Profondeur de vue (m)"] = "4.5"; it.Params["Style d'affichage"] = "Lignes cachées";
            FinAjoutItem(it);
        }

        /// <summary>
        /// Plan de plafond (Revit : Reflected Ceiling Plan) : plan qui regarde vers le haut, au-dessus du plan de coupe ; murs coupés, plafonds et luminaires visibles. Valeurs de départ à moi :
        /// coupe à 1,2 m, profondeur 2,5 m (assez pour voir un plafond à 2,7 m). Sert aux plans d'éclairage.
        /// </summary>
        void AjouterPlanPlafond()
        {
            string[] niveaux = Niveaux();
            if (niveaux.Length == 0) { MessageBox.Show("Crée d'abord un niveau : + Ajouter, puis Niveau.", "Plan de plafond"); return; }
            string n = Choisir("Plan de plafond de quel niveau ?", niveaux);
            if (n.Length == 0) return;
            FinAjoutItem(NouveauPlanPlafond(n));
        }

        internal static Item NouveauPlanPlafond(string niveau)
        {
            var it = new Item { Genre = "vue", Nom = "Plafond - " + niveau };
            it.Params["Type de vue"] = "Plan"; it.Params["Niveau"] = niveau; it.Params["Hauteur de coupe (m)"] = "1.2"; it.Params["Profondeur de vue (m)"] = "2.5"; it.Params["Style d'affichage"] = "Lignes cachées"; it.Params["Sens de vue"] = "Vers le haut";
            return it;
        }

        string Choisir(string titre, string[] options)
        {
            if (_autoRep) { DialogueVu("choix : " + titre); return options.Length > 0 ? options[0] : ""; }
            var f = new Window { Title = titre, Width = 340, Height = 140, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var cb = new ComboBox { Margin = new Thickness(12, 12, 12, 6), ItemsSource = options, SelectedIndex = 0 };
            var ok = new Button { Content = "OK", Width = 80, Margin = new Thickness(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true };
            ok.Click += (s, e) => f.DialogResult = true;
            var p = new StackPanel(); p.Children.Add(cb); p.Children.Add(ok);
            f.Content = p;
            return f.ShowDialog() == true ? Convert.ToString(cb.SelectedItem) ?? "" : "";
        }

        void DiffuserItem(Item it)
        {
            _sale = true;
            if (it.Genre == "famille") _sceneSale = true;
            Emettre(new Evenement { Action = "item", Id = it.Id, X = _monPoint.X, Y = _monPoint.Y, Z = _monPoint.Z, Valeur = JsonSerializer.Serialize(it) });
        }

        void SupprimerItem(Item it)
        {
            if (it == null) return;
            string id = it.Id;
            // Revit : supprimer la vue parente supprime ses bulles de détail (aide « About Callout Views »)
            foreach (Item fils in _projet.Items.Where(x => x.Genre == "vue" && x.Valeur("Vue parente") == id).ToList()) SupprimerItem(fils);
            _projet.Items.Remove(it);
            _selItem = null;
            _sale = true;
            RemplirArbre(); MajChamps(); ReconstruireLiens();
            Emettre(new Evenement { Action = "supprimer", Id = id });
        }

        void OuvrirItem(Item it)
        {
            if (it.Genre == "vue") OuvrirVue(it);
            else if (it.Genre == "liste") new FenetreListe(_projet, it) { Owner = this }.Show();
            else if (it.Genre == "planche") OuvrirPlanche(it);
            else if (it.Genre == "lien") ReconstruireLiens();
        }

        /// <summary>Écart entre l'altitude d'un niveau (souvent en NGF) et les coordonnées internes du modèle. Sans valeur, on le déduit du point de topographie.</summary>
        double Decalage(Item niveau)
        {
            string v = niveau.Valeur("Décalage interne (m)", "");
            if (v.Length > 0) return P(v);
            Objet topo = _projet.Objets.FirstOrDefault(o => (o.Dossier ?? "").EndsWith("/Point de topographie"));
            return topo == null ? 0 : topo.Z;
        }

        /// <summary>Ouvre une vue : un plan (coupe horizontale d'un niveau) ou un point de vue 3D.</summary>
        void OuvrirVue(Item it)
        {
            AjouterOnglet(it);
            string typeVue = it.Valeur("Type de vue", "3D");
            if (typeVue == "Coupe" || typeVue == "Élévation")
            {
                string cle = it.Params.Keys.FirstOrDefault(k => k.StartsWith("Plan de coupe"));
                var sec = cle == null ? null : LireCoupe(it.Params[cle], it.Valeur("Décalage de coupe lointaine (m)", ""), it.Valeur("Découpage lointain", "Couper sans ligne"));
                if (sec != null)
                {
                    int nmc = it.Valeur("Catégories masquées").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    Envoyer(JsonSerializer.Serialize(new { t = "plan", z = 0.0, cut = 0.0, depth = 1.0, style = CodeStyle(it.Valeur("Style d'affichage"), "cachee"), nom = it.Nom, sec, niv = NiveauxCoupe(it) }));
                    _etat.Text = typeVue + " : " + it.Nom + (nmc > 0 ? " · " + nmc + " catégorie(s) masquée(s) par la vue" : "");
                    return;
                }
            }
            if (typeVue != "3D" && typeVue != "Plan" && typeVue != "Plan de plafond")
            {
                _etat.Text = typeVue + " : « " + it.Nom + " » — ce type de vue n'est pas encore affiché dans DirectBIM.";
                return;
            }
            if (typeVue == "Plan" || typeVue == "Plan de plafond")
            {
                string niv = it.Valeur("Niveau");
                Item lv = _projet.Items.FirstOrDefault(x => x.Genre == "niveau" && x.Nom == niv);
                if (lv == null) { _etat.Text = "Ce plan n'a pas de niveau : choisis-en un dans « Niveau »."; return; }
                EnvoyerPlan(P(lv.Valeur("Altitude (m)", "0")) + Decalage(lv), P(it.Valeur("Hauteur de coupe (m)", "3.5")), P(it.Valeur("Profondeur de vue (m)", "4.5")), CodeStyle(it.Valeur("Style d'affichage"), "cachee"), it.Nom, ZoneCadree(it), it.Valeur("Schéma de couleurs", "Aucun"), it.Valeur("Sens de vue", "Vers le bas") == "Vers le haut", SousCouche(it));
                int nm = it.Valeur("Catégories masquées").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
                _etat.Text = "Plan : " + it.Nom + (nm > 0 ? " · " + nm + " catégorie(s) masquée(s) par la vue" : "");
            }
            else
            {
                Envoyer(JsonSerializer.Serialize(new { t = "3d", box = BoiteCoupe(it) }));
                AllerDansVue(it);
                EnvoyerStyle(CodeStyle(it.Valeur("Style d'affichage"), "arretes"));
            }
        }

        /// <summary>Zone cadrée du plan (x min, y min, x max, y max) si elle a été exportée.</summary>
        /// <summary>Niveaux tracés dans une coupe ou une élévation : nom, altitude affichée (m) et altitude interne z (m) ; vide si « Afficher les niveaux » vaut Non.</summary>
        internal object[] NiveauxCoupe(Item vue)
        {
            if (vue.Valeur("Afficher les niveaux", "Oui") == "Non") return new object[0];
            return _projet.Items.Where(x => x.Genre == "niveau").OrderBy(x => P(x.Valeur("Altitude (m)", "0")))
                .Select(x => (object)new { nom = x.Nom, alt = P(x.Valeur("Altitude (m)", "0")), z = P(x.Valeur("Altitude (m)", "0")) + Decalage(x) }).ToArray();
        }

        /// <summary>Lit « origine ; droite ; haut ; regard ; largeur ; hauteur ; profondeur » (mètres) d'une coupe ou élévation.</summary>
        object LireCoupe(string t, string decalage = "", string decoupage = "Couper sans ligne")
        {
            string[] g = (t ?? "").Split(';');
            if (g.Length != 7) return null;
            double[][] v = new double[7][];
            for (int i = 0; i < 7; i++)
            {
                string[] c = g[i].Trim().Split(',');
                if (c.Length != (i < 4 ? 3 : 2)) return null;
                v[i] = c.Select(x => P(x.Trim())).ToArray();
            }
            // Revit : « Far Clip Offset » = distance de la ligne de coupe au plan de coupe lointaine ; vide = la profondeur du plan de coupe.
            double dec; if (!string.IsNullOrWhiteSpace(decalage) && double.TryParse(decalage.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dec) && dec > 0) v[6] = new[] { -dec, 0.0 };
            // « Far Clipping » : « Couper avec ligne » trace la section laissée par le plan lointain, « Couper sans ligne » non (source engipedia.com, « Revit Section Far Clip Options »). (aide Autodesk « Far Clip Plane ») : « Ne pas couper » = rien n'est retiré au-delà du plan lointain ; ici la profondeur s'étend à tout le modèle.
            if (decoupage == "Ne pas couper") v[6] = new[] { -Math.Max(15.0, EtendueModele(v[0])), 0.0 };
            if (v[4][1] <= v[4][0] || v[5][1] <= v[5][0] || v[6][1] <= v[6][0]) return null;
            return new { o = v[0], r = v[1], u = v[2], d = v[3], w = v[4], h = v[5], p = v[6], l = decoupage == "Couper avec ligne" };
        }

        /// <summary>Distance maximale, en mètres, entre un point et les objets du modèle (pour une coupe sans découpage lointain).</summary>
        double EtendueModele(double[] depuis)
        {
            double m = 0;
            foreach (var o in _projet.Objets.Where(o => !Parasite(o)))
                m = Math.Max(m, Math.Sqrt(Math.Pow(Math.Max(Math.Abs(o.X - depuis[0]), Math.Abs(o.X + o.LX - depuis[0])), 2) + Math.Pow(Math.Max(Math.Abs(o.Y - depuis[1]), Math.Abs(o.Y + o.LY - depuis[1])), 2)));
            return Math.Ceiling(m) + 1;
        }

        /// <summary>Boîte de coupe d'une vue 3D : null (aucune), "auto" (emprise du modèle) ou les six limites xmin, ymin, zmin, xmax, ymax, zmax en mètres.</summary>
        internal static object BoiteCoupe(Item it)
        {
            if (it.Valeur("Boîte de coupe", "Non") != "Oui") return null;
            string[] p = it.Valeur("Limites de la boîte (m)", "").Split(',');
            if (p.Length != 6) return "auto";
            var b = new double[6];
            for (int i = 0; i < 6; i++) b[i] = P(p[i]);
            return b[3] > b[0] && b[4] > b[1] && b[5] > b[2] ? (object)b : "auto";
        }

        internal double[] ZoneCadree(Item it)
        {
            if (it.Valeur("Rogner la vue", "Oui") == "Non") return null;   // Revit : « Ne pas rogner la vue » ; la zone reste enregistrée
            string[] p = it.Valeur("Zone cadrée (m)", "").Split(',');
            if (p.Length != 4) return null;
            var z = new double[4];
            for (int i = 0; i < 4; i++) z[i] = P(p[i]);
            return z[2] > z[0] && z[3] > z[1] ? z : null;
        }

        void AllerDansVue(Item it)
        {
            EnvoyerCamera(new Point3D(P(it.Valeur("Position X (m)", "0")), P(it.Valeur("Position Y (m)", "0")), P(it.Valeur("Position Z (m)", "1.7"))),
                P(it.Valeur("Azimut (°)", "0")), Math.Max(-85, Math.Min(85, P(it.Valeur("Inclinaison (°)", "0")))), Math.Max(20, Math.Min(120, P(it.Valeur("Angle de vue (°)", "60")))));
            _etat.Text = "Vue : " + it.Nom;
        }
    }

    /// <summary>Tableau d'une Liste : les objets du projet selon la source, les colonnes, le filtre et le tri de la liste. Export CSV.</summary>
    /// <summary>Tri naturel : « TGBT-2 » avant « TGBT-10 ».</summary>
    public class Naturel : IComparer<string>
    {
        public int Compare(string a, string b)
        {
            a = a ?? ""; b = b ?? ""; int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int i0 = i, j0 = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string x = a.Substring(i0, i - i0).TrimStart('0'), y = b.Substring(j0, j - j0).TrimStart('0');
                    if (x.Length != y.Length) return x.Length - y.Length;
                    int c = string.CompareOrdinal(x, y); if (c != 0) return c;
                }
                else
                {
                    int c = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j])); if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i) - (b.Length - j);
        }
    }

    /// <summary>« #RRGGBB » -> pinceau de fond (mise en forme conditionnelle des nomenclatures).</summary>
    public class ConvFond : System.Windows.Data.IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c)
        {
            string h = v as string; if (h == null || h.Length != 7) return System.Windows.Media.Brushes.Transparent;
            try { return new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(h)); } catch { return System.Windows.Media.Brushes.Transparent; }
        }
        public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return null; }
    }

    public class FenetreListe : Window
    {
        /// <summary>Une ligne du tableau : l'objet et ses valeurs affichées (modifiables).</summary>
        public class LigneListe
        {
            public Objet O; public string[] V; public bool Total; public string[] F = new string[0];
            public string this[int i] { get { return V[i]; } set { V[i] = value; } }
        }

        readonly Projet _projet;
        readonly Item _liste;
        readonly DataGrid _vue = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HeadersVisibility = DataGridHeadersVisibility.Column, Background = System.Windows.Media.Brushes.White, RowBackground = System.Windows.Media.Brushes.White, AlternatingRowBackground = System.Windows.Media.Brushes.White, BorderThickness = new Thickness(0), HorizontalGridLinesBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE3, 0xE5, 0xE8)) };
        readonly TextBlock _compte = new TextBlock { Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
        List<string> _colonnes = new List<string>();
        List<LigneListe> _lignes = new List<LigneListe>();
        bool _maj;

        /// <summary>Revit : « Show title » / « Show headers » (Appearance). Pour une planche : le tableau sans la ligne d'en-têtes si elle est masquée ; titre et en-têtes dit si chacun s'affiche.</summary>
        public static List<string[]> PourPlanche(Item liste, List<string[]> tb, out bool titre, out bool entetes)
        {
            titre = liste.Valeur("Afficher le titre", "Oui") != "Non"; entetes = liste.Valeur("Afficher les en-têtes", "Oui") != "Non";
            if (tb.Count == 0) return tb;
            if (!entetes) return tb.Skip(1).ToList();
            var g = GroupesEntetes(liste, tb[0]); if (g == null) return tb;
            var r = new List<string[]> { g.Item2 }; r.AddRange(tb); return r;
        }
        /// <summary>
        /// En-têtes groupés (Revit : Headers > Group, aide « Group Column Headings in a Schedule » : une ligne d'en-têtes est ajoutée au-dessus des colonnes groupées, texte centré).
        /// Paramètre « En-têtes groupés » = « Titre=Colonne,Colonne ; Titre=Colonne,… » (champ ou titre affiché). Un groupe ne vaut que pour des colonnes contiguës (le premier bloc
        /// contigu est retenu). Retourne (étendue de chaque colonne : 0 = couverte par la cellule de gauche, 1 = seule, n = début d'un groupe de n colonnes ; ligne de titres) ou null.
        /// </summary>
        public static Tuple<int[], string[]> GroupesEntetes(Item liste, string[] entetes)
        {
            string def = liste.Valeur("En-têtes groupés", ""); if (def.Trim().Length == 0 || entetes.Length == 0) return null;
            var champs = new string[entetes.Length]; for (int i = 0; i < champs.Length; i++) champs[i] = entetes[i];
            var span = new int[entetes.Length]; for (int i = 0; i < span.Length; i++) span[i] = 1;
            var txt = new string[entetes.Length]; for (int i = 0; i < txt.Length; i++) txt[i] = "";
            bool any = false;
            foreach (string d in def.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eg = d.IndexOf('='); if (eg <= 0) continue;
                string nom = d.Substring(0, eg).Trim(); if (nom.Length == 0) continue;
                var noms = d.Substring(eg + 1).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                var idx = new List<int>(); for (int i = 0; i < entetes.Length; i++) if (noms.Any(n => n == entetes[i] || Titre(liste, n) == entetes[i])) idx.Add(i);
                if (idx.Count < 2) continue;   // un groupe d'une seule colonne n'a pas de sens
                int i0 = idx[0], k = 1; while (k < idx.Count && idx[k] == i0 + k) k++;
                if (k < 2 || Enumerable.Range(i0, k).Any(i => span[i] != 1 || txt[i].Length > 0)) continue;
                span[i0] = k; txt[i0] = nom; for (int i = i0 + 1; i < i0 + k; i++) span[i] = 0; any = true;
            }
            return any ? Tuple.Create(span, txt) : null;
        }
        /// <summary>Le tableau tel qu'affiché : première ligne = en-têtes, puis une ligne par groupe ou objet.</summary>
        public List<string[]> Tableau() { var t = new List<string[]> { _colonnes.Select(c => Titre(_liste, c)).ToArray() }; t.AddRange(_lignes.Select(l => l.V.ToArray())); return t; }
        /// <summary>Titre d'une colonne (Revit : « Heading » d'un champ, renommable sans changer le champ). Paramètre « Titres des colonnes » = « Colonne=Titre ; Colonne=Titre » ; sans réglage : le nom du champ.</summary>
        public static string Titre(Item liste, string colonne)
        {
            foreach (string d in liste.Valeur("Titres des colonnes", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eg = d.IndexOf('='); if (eg <= 0) continue;
                if (d.Substring(0, eg).Trim() == colonne) { string t = d.Substring(eg + 1).Trim(); if (t.Length > 0) return t; }
            }
            return colonne;
        }
        /// <summary>Alignement de chaque colonne affichée (Revit : Formatting > Alignment) : 0 gauche, 1 centre, 2 droite. Paramètre « Colonne=Droite ; Colonne=Centre » ; sans réglage : gauche.</summary>
        public static int[] Alignements(Item liste, string[] entetes)
        {
            var r = new int[entetes.Length];
            foreach (string d in liste.Valeur("Alignement des colonnes", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eg = d.LastIndexOf('='); if (eg <= 0) continue;
                string nom = d.Substring(0, eg).Trim(), a = d.Substring(eg + 1).Trim().ToLowerInvariant();
                int v = a == "droite" ? 2 : a == "centre" ? 1 : a == "gauche" ? 0 : -1; if (v < 0) continue;
                for (int i = 0; i < entetes.Length; i++) if (entetes[i] == nom || Titre(liste, nom) == entetes[i]) r[i] = v;
            }
            return r;
        }
        public int[] AlignementsColonnes() { return Alignements(_liste, _colonnes.ToArray()); }
        /// <summary>Couleur de fond : « #RRGGBB » ou nom (rouge, orange, jaune, vert, bleu, gris) ; retourne « #RRGGBB » en majuscules ou null.</summary>
        public static string CouleurFond(string c)
        {
            c = (c ?? "").Trim().ToLowerInvariant();
            switch (c)
            {
                case "rouge": return "#FF0000"; case "orange": return "#FFA500"; case "jaune": return "#FFFF00";
                case "vert": return "#00C800"; case "bleu": return "#6495ED"; case "gris": return "#C8C8C8";
            }
            if (c.Length == 7 && c[0] == '#' && c.Substring(1).All(ch => Uri.IsHexDigit(ch))) return c.ToUpperInvariant();
            return null;
        }
        static int IndexColonne(Item liste, string[] entetes, string nom)
        {
            nom = (nom ?? "").Trim();
            for (int i = 0; i < entetes.Length; i++) if (entetes[i] == nom || Titre(liste, nom) == entetes[i]) return i;
            return -1;
        }
        /// <summary>
        /// Mise en forme conditionnelle (Revit : Formatting > Conditional Format, aide « Specify Conditional Formatting for a Schedule » : champ, test, valeur(s), couleur de fond ;
        /// « Between » et « Not Between » ont deux valeurs). Paramètre « Mise en forme conditionnelle » = « Colonne|Test|Valeur|Couleur ; Colonne=ChampTesté|entre|Min|Max|Couleur ; Colonne|a une valeur|Couleur ».
        /// Tests : ceux des filtres + « entre » / « pas entre » (bornes incluses : SUPPOSITION). Plusieurs règles par colonne : la première qui s'applique gagne (SUPPOSITION).
        /// Retourne, pour chaque ligne de <paramref name="tb"/> (ligne 0 = en-têtes, sans couleur), la couleur « #RRGGBB » de chaque cellule ou null.
        /// </summary>
        public static string[][] Fonds(Item liste, List<string[]> tb)
        {
            var res = new string[tb.Count][];
            string def = liste.Valeur("Mise en forme conditionnelle", "");
            if (def.Trim().Length == 0 || tb.Count < 2) return res;
            var regles = new List<string[]>(); var cols = new List<int[]>();
            foreach (string d in def.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = d.Split('|'); if (p.Length < 3) continue;
                string cn = p[0].Trim(), tn = cn; int eg = cn.IndexOf('='); if (eg > 0) { tn = cn.Substring(eg + 1).Trim(); cn = cn.Substring(0, eg).Trim(); }
                int ic = IndexColonne(liste, tb[0], cn), it = IndexColonne(liste, tb[0], tn); if (ic < 0 || it < 0) continue;
                string o = p[1].Trim().ToLowerInvariant(), op = o == "entre" || o == "between" ? "Between" : o == "pas entre" || o == "hors de" || o == "notbetween" ? "NotBetween" : OperateurFiltre(p[1]);
                bool deux = op == "Between" || op == "NotBetween";
                if (deux && p.Length < 5) continue;
                string col = CouleurFond(p[p.Length - 1]); if (col == null) continue;
                regles.Add(new[] { op, deux ? p[2].Trim() : p.Length >= 4 ? p[2].Trim() : "", deux ? p[3].Trim() : "", col }); cols.Add(new[] { ic, it });
            }
            if (regles.Count == 0) return res;
            for (int i = 1; i < tb.Count; i++)
            {
                var ligne = new string[tb[0].Length];
                for (int k = 0; k < regles.Count; k++)
                {
                    int ic = cols[k][0], it = cols[k][1]; if (ligne[ic] != null || it >= tb[i].Length) continue;
                    string v = tb[i][it], op = regles[k][0]; bool ok;
                    if (op == "Between" || op == "NotBetween")
                    {
                        double a, lo, hi; bool num = Formule.Nombre(v, out a) && Formule.Nombre(regles[k][1], out lo) && Formule.Nombre(regles[k][2], out hi);
                        if (!num) continue; Formule.Nombre(regles[k][1], out lo); Formule.Nombre(regles[k][2], out hi);
                        bool dedans = a >= Math.Min(lo, hi) && a <= Math.Max(lo, hi); ok = op == "Between" ? dedans : !dedans;
                    }
                    else ok = FiltreOk(v, op, regles[k][1]);
                    if (ok) ligne[ic] = regles[k][3];
                }
                res[i] = ligne;
            }
            return res;
        }
        /// <summary>Fonds d'un tableau sur une planche (Revit : « Show conditional formatting on sheets », décoché par défaut) : <paramref name="ne"/> lignes d'en-têtes au début du tableau final, puis les lignes de <paramref name="brut"/> (en-têtes exclus). Null si l'option est désactivée.</summary>
        public static string[][] FondsPlanche(Item liste, List<string[]> brut, int ne, int nFinal)
        {
            if (liste.Valeur("Afficher la mise en forme sur les planches", "Non") != "Oui") return null;
            var f = Fonds(liste, brut); var r = new string[nFinal][];
            for (int i = ne; i < nFinal; i++) { int k = i - ne + 1; if (k < f.Length) r[i] = f[k]; }
            return r;
        }
        /// <summary>
        /// Format de champ (Revit : Formatting > Field Format, aide « Formatting Units and Number Fields in a Schedule ») : paramètre « Format des colonnes » =
        /// « Colonne=Mode,Décimales,Symbole ; … ». Modes : Général (jusqu'à 6 décimales, zéros finaux retirés), Fixe (décimales imposées, zéros conservés),
        /// Pourcentage (valeur x 100 et « % »). Symbole facultatif ajouté après le nombre. Les cellules non numériques restent telles quelles.
        /// </summary>
        public static string FormaterValeur(string v, string mode, int decimales, string symbole)
        {
            double x; if (!Formule.Nombre(v, out x)) return v;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string m = (mode ?? "").Trim().ToLowerInvariant(), r;
            if (m.StartsWith("pourc")) r = Math.Round(x * 100, Math.Max(0, Math.Min(decimales, 15))).ToString("F" + Math.Max(0, Math.Min(decimales, 15)), inv) + " %";
            else if (m.StartsWith("fix")) r = Math.Round(x, Math.Max(0, Math.Min(decimales, 15))).ToString("F" + Math.Max(0, Math.Min(decimales, 15)), inv);
            else r = Math.Round(x, 6).ToString("0.######", inv);
            return string.IsNullOrEmpty(symbole) ? r : r + " " + symbole;
        }
        public static void AppliquerFormats(Item liste, string[] entetes, IEnumerable<string[]> lignes)
        {
            foreach (string d in liste.Valeur("Format des colonnes", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eg = d.LastIndexOf('='); if (eg <= 0) continue;
                string nom = d.Substring(0, eg).Trim(); string[] p = d.Substring(eg + 1).Split(',');
                int dec = 2; if (p.Length > 1) int.TryParse(p[1].Trim(), out dec);
                string sym = p.Length > 2 ? p[2].Trim() : "";
                for (int i = 0; i < entetes.Length; i++)
                    if (entetes[i] == nom) foreach (var l in lignes) if (i < l.Length) l[i] = FormaterValeur(l[i], p[0], dec, sym);
            }
        }
        public string Resume { get { return _compte.Text + " | " + string.Join(" ; ", _lignes.Take(6).Select(l => string.Join(" / ", l.V))); } }
        public void SelectionnerLigne(int i) { if (i >= 0 && i < _lignes.Count) { _vue.SelectedIndex = i; _vue.ScrollIntoView(_lignes[i]); } }

        public FenetreListe(Projet projet, Item liste)
        {
            _projet = projet; _liste = liste;
            Title = Lexique.De("liste").Singulier + " : " + liste.Nom;
            Width = 900; Height = 560;
            var racine = new DockPanel();
            var barre = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(barre, Dock.Top);
            var maj = new Button { Content = "Actualiser", Margin = new Thickness(8), Padding = new Thickness(10, 3, 10, 3) };
            maj.Click += (s, e) => Remplir();
            var plan = new Button { Content = "Placer sur une planche", Margin = new Thickness(0, 8, 8, 8), Padding = new Thickness(10, 3, 10, 3) };
            plan.Click += (s, e) => { var f = Owner as Fenetre; if (f != null) f.PlacerListeSurPlanche(_liste); };
            var exp = new Button { Content = "Exporter CSV", Margin = new Thickness(0, 8, 8, 8), Padding = new Thickness(10, 3, 10, 3) };
            exp.Click += (s, e) => Exporter();
            barre.Children.Add(maj); barre.Children.Add(plan); barre.Children.Add(exp); barre.Children.Add(_compte);
            barre.Children.Add(new TextBlock { Text = "Clic sur une ligne : l'objet est sélectionné et cadré.  Double-clic sur une cellule : modification directe.", Foreground = System.Windows.Media.Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
            racine.Children.Add(barre);
            racine.Children.Add(_vue);
            Content = racine;
            _vue.SelectionChanged += (s, e) =>
            {
                if (_maj) return;
                var l = _vue.SelectedItem as LigneListe;
                var f = Owner as Fenetre;
                if (l != null && !l.Total && f != null) f.SelectionnerEtCadrer(l.O);
            };
            _vue.CellEditEnding += (s, e) =>
            {
                if (e.EditAction != DataGridEditAction.Commit) return;
                var l = e.Row.Item as LigneListe;
                var tb = e.EditingElement as TextBox;
                var col = e.Column as DataGridBoundColumn;
                var f = Owner as Fenetre;
                if (l == null || l.Total || tb == null || col == null || f == null) return;
                int i = int.Parse(((Binding)col.Binding).Path.Path.Trim('[', ']'));
                string nouveau = tb.Text;
                if (nouveau == l.V[i]) return;
                f.ModifierParametre(l.O, _colonnes[i], nouveau);
            };
            Remplir();
        }

        List<Tuple<Objet, double[][]>> _pieces;
        /// <summary>Nom et numéro de la pièce (même niveau) dont le contour contient le point de l'objet.</summary>
        string PieceDe(Objet o)
        {
            if (_pieces == null)
                _pieces = _projet.Objets.Where(p => p.Params.ContainsKey("Catégorie") && p.Params["Catégorie"] == "Pièces" && p.Params.ContainsKey("Contour"))
                    .Select(p => Tuple.Create(p, p.Params["Contour"].Split(';').Select(s => s.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray())).ToList();
            double x = o.EstCdc ? (o.X + o.X2) / 2 : o.X, y = o.EstCdc ? (o.Y + o.Y2) / 2 : o.Y; string nv; o.Params.TryGetValue("Niveau", out nv);
            foreach (var t in _pieces)
            {
                string pn; if (nv != null && t.Item1.Params.TryGetValue("Niveau", out pn) && pn != nv) continue;
                var c = t.Item2; bool dedans = false;
                for (int i = 0, j = c.Length - 1; i < c.Length; j = i++)
                    if ((c[i][1] > y) != (c[j][1] > y) && x < (c[j][0] - c[i][0]) * (y - c[i][1]) / (c[j][1] - c[i][1]) + c[i][0]) dedans = !dedans;
                if (dedans) return t.Item1.Nom + (t.Item1.Params.ContainsKey("Numéro") ? " " + t.Item1.Params["Numéro"] : "");
            }
            return "";
        }

        string Val(Objet o, string col)
        {
            string c = col.Trim();
            string pv; if (o.Params.TryGetValue(c, out pv) && c != "Nom") return pv;   // paramètres Revit en priorité (Famille, Type, Niveau, Phase…)
            Func<double, string> f = v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            switch (c)
            {
                case "Nom": return o.Nom;
                case "Type": return o.EstCdc ? "CDC" : "Équipement";
                case "Dossier": return o.Dossier ?? "";
                case "X": return f(o.X);
                case "Y": return f(o.Y);
                case "Z": return f(o.Z);
                case "Bloc": { var b = _projet.Items.FirstOrDefault(x => x.Id == o.Bloc); return b == null ? "" : b.Nom; }
                case "Ensemble": { var b = _projet.Items.FirstOrDefault(x => x.Id == o.Ensemble); return b == null ? "" : b.Nom; }
                case "Pièce": return PieceDe(o);   // comme le paramètre « Pièce » d'une instance de famille dans Revit : la pièce qui contient l'objet
                case "Surface (m²)": if (o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Murs") return f(Math.Round(Math.Sqrt((o.X2 - o.X) * (o.X2 - o.X) + (o.Y2 - o.Y) * (o.Y2 - o.Y)) * o.Hauteur, 3)); return "";   // surface d'une face du mur (comme « Surface » d'un mur dans Revit)
                case "Hauteur non bornée (m)": return !o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces" ? f(Fenetre.HauteurPiece(_projet, o)) : "";
                case "Volume (m³)": if (!o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Pièces") return VolumePiece(o, _projet); if (o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Murs") return f(Math.Round(Math.Sqrt((o.X2 - o.X) * (o.X2 - o.X) + (o.Y2 - o.Y) * (o.Y2 - o.Y)) * o.Hauteur * o.Largeur, 3)); return "";
                case "Section (mm)": return Fenetre.SectionTexte(o);
                case "Désignation": return Fenetre.Designation(o);
                case "Longueur (m)": return o.EstCdc ? f(new Vector3D(o.X2 - o.X, o.Y2 - o.Y, o.Z2 - o.Z).Length) : "";
            }
            string v2;
            return o.Params.TryGetValue(c, out v2) ? v2 : "";
        }

        /// <summary>Volume d'une pièce = surface × hauteur (paramètre « Hauteur (m) », 2,70 par défaut). Revit : volume borné par Niveau + Décalage de base et Limite supérieure + Décalage de limite ; ici une hauteur unique (supposition).</summary>
        internal static string VolumePiece(Objet o, Projet p = null)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture; double a;
            if (!o.Params.TryGetValue("Surface (m²)", out string sa) || !double.TryParse(sa.Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out a)) return "";
            double h = Fenetre.HauteurPiece(p, o);   // limites : niveau + décalage de base, limite supérieure + décalage de limite (Pieces.cs)
            return Math.Round(a * Math.Max(h, 0), 3).ToString("0.###", ci);
        }

        /// <summary>Opérateurs de filtre (Revit : onglet Filtre, jusqu'à 8 filtres liés par ET). Noms français ou anglais acceptés ; la page d'aide Autodesk ne nomme pas les opérateurs : la liste vient de l'API Revit (ScheduleFilterType).</summary>
        public static string OperateurFiltre(string op)
        {
            string o = (op ?? "").Trim().ToLowerInvariant();
            switch (o)
            {
                case "=": case "égal": case "egal": case "est égal à": case "equal": return "Equal";
                case "<>": case "!=": case "différent": case "different": case "n'est pas égal à": case "notequal": return "NotEqual";
                case "contient": case "contains": return "Contains";
                case "ne contient pas": case "notcontains": return "NotContains";
                case "commence par": case "beginswith": return "BeginsWith";
                case "ne commence pas par": case "notbeginswith": return "NotBeginsWith";
                case "finit par": case "se termine par": case "endswith": return "EndsWith";
                case "ne finit pas par": case "ne se termine pas par": case "notendswith": return "NotEndsWith";
                case "a une valeur": case "hasvalue": return "HasValue";
                case "n'a pas de valeur": case "hasnovalue": return "HasNoValue";
                case ">": case "supérieur à": case "superieur a": case "greaterthan": return "GreaterThan";
                case ">=": case "≥": case "supérieur ou égal à": case "greaterthanorequal": return "GreaterThanOrEqual";
                case "<": case "inférieur à": case "inferieur a": case "lessthan": return "LessThan";
                case "<=": case "≤": case "inférieur ou égal à": case "lessthanorequal": return "LessThanOrEqual";
            }
            return op ?? "";
        }

        /// <summary>Applique les filtres « Champ|Opérateur|Valeur ; … » (8 au plus, tous requis) à une valeur lue par <paramref name="lire"/>.</summary>
        public static bool FiltresOk(string filtres, Func<string, string> lire)
        {
            int n = 0;
            foreach (string fl in (filtres ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = fl.Split('|');
                if (p.Length < 2 || p[0].Trim().Length == 0) continue;
                if (++n > 8) break;
                if (!FiltreOk(lire(p[0].Trim()), OperateurFiltre(p[1]), p.Length > 2 ? p[2].Trim() : "")) return false;
            }
            return true;
        }

        static bool FiltreOk(string v, string op, string cible)
        {
            var cmp = StringComparison.CurrentCultureIgnoreCase;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            double a = 0, b = 0;
            bool num = double.TryParse((v ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out a)
                    && double.TryParse((cible ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out b);
            switch (op)
            {
                case "Equal": return string.Equals(v, cible, cmp);
                case "NotEqual": return !string.Equals(v, cible, cmp);
                case "Contains": return (v ?? "").IndexOf(cible, cmp) >= 0;
                case "NotContains": return (v ?? "").IndexOf(cible, cmp) < 0;
                case "BeginsWith": return (v ?? "").StartsWith(cible, cmp);
                case "NotBeginsWith": return !(v ?? "").StartsWith(cible, cmp);
                case "EndsWith": return (v ?? "").EndsWith(cible, cmp);
                case "NotEndsWith": return !(v ?? "").EndsWith(cible, cmp);
                case "HasValue": return !string.IsNullOrEmpty(v);
                case "HasNoValue": return string.IsNullOrEmpty(v);
                case "GreaterThan": return num && a > b;
                case "GreaterThanOrEqual": return num && a >= b;
                case "LessThan": return num && a < b;
                case "LessThanOrEqual": return num && a <= b;
            }
            return true;
        }

        /// <summary>Niveaux de tri (Revit : « Trier par » puis « Ensuite par », chacun croissant ou décroissant) : « Colonne ; Colonne|Décroissant ».</summary>
        public static List<KeyValuePair<string, bool>> ExtraireTri(string tri)
        {
            var r = new List<KeyValuePair<string, bool>>();
            foreach (string n in (tri ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = n.Split('|'); string c = p[0].Trim(); if (c.Length == 0) continue;
                string d = p.Length > 1 ? p[1].Trim() : "";
                bool desc = d.StartsWith("Desc", StringComparison.OrdinalIgnoreCase) || d.StartsWith("Décr", StringComparison.OrdinalIgnoreCase);
                r.Add(new KeyValuePair<string, bool>(c, desc));
            }
            return r;
        }

        IEnumerable<Objet> TrierObjets(IEnumerable<Objet> objets, List<KeyValuePair<string, bool>> niveaux)
        {
            IOrderedEnumerable<Objet> o2 = null;
            foreach (var n in niveaux)
            {
                string c = n.Key;
                var cmp = new ComparateurValeurs();
                if (o2 == null) o2 = n.Value ? objets.OrderByDescending(o => Val(o, c), cmp) : objets.OrderBy(o => Val(o, c), cmp);
                else o2 = n.Value ? o2.ThenByDescending(o => Val(o, c), cmp) : o2.ThenBy(o => Val(o, c), cmp);
            }
            return o2 ?? objets;
        }

        /// <summary>Deux nombres se comparent comme nombres, sinon comme texte (sans casse).</summary>
        class ComparateurValeurs : IComparer<string>
        {
            public int Compare(string a, string b)
            {
                double x, y;
                if (Formule.Nombre(a, out x) && Formule.Nombre(b, out y)) return x.CompareTo(y);
                return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
            }
        }

        /// <summary>
        /// Mise en page « tableau de répartition » (Revit : Panel Schedule, configurations « Two Columns, Circuits Across » / « Two Columns, Circuits Down »,
        /// aide « Panel Schedule Templates »). En travers : numéros impairs à gauche, pairs à droite, la ligne k porte les circuits 2k-1 et 2k.
        /// En bas : la première moitié des circuits (triés par numéro) à gauche, le reste à droite.
        /// SUPPOSITIONS (l'aide ne détaille pas) : parité d'après « Numéro de circuit » ; un circuit à 2 ou 3 pôles n'occupe qu'une case ;
        /// les colonnes de droite répètent celles de gauche ; un seul tableau à la fois (les numéros de plusieurs tableaux se rangent à la première case libre).
        /// </summary>
        public static Tuple<List<string>, List<LigneListe>> DeuxColonnes(List<string> cols, List<LigneListe> lignes, string mode)
        {
            bool travers = mode == "Deux colonnes, circuits en travers", bas = mode == "Deux colonnes, circuits en bas";
            int ic = cols.IndexOf("Numéro de circuit");
            if (!(travers || bas) || lignes.Count == 0) return Tuple.Create(cols, lignes);
            Func<LigneListe, double> num = l => { double x; return ic >= 0 && Formule.Nombre(l.V[ic], out x) ? x : double.MaxValue; };
            var tri = lignes.Select((l, i) => new { l, i }).OrderBy(z => num(z.l)).ThenBy(z => z.i).Select(z => z.l).ToList();
            var gauche = new List<LigneListe>(); var droite = new List<LigneListe>();
            Action<List<LigneListe>, int, LigneListe> poser = (liste, k, l) =>
            {
                while (liste.Count <= k) liste.Add(null);
                while (liste[k] != null) { k++; while (liste.Count <= k) liste.Add(null); }
                liste[k] = l;
            };
            if (bas)
            {
                int moitie = (tri.Count + 1) / 2;
                gauche.AddRange(tri.Take(moitie)); droite.AddRange(tri.Skip(moitie));
            }
            else
            {
                int suivant = 0;
                foreach (var l in tri)
                {
                    double n = num(l);
                    if (n == double.MaxValue) { poser(suivant++ % 2 == 0 ? gauche : droite, 0, l); continue; }
                    int k = (int)(n - 1) / 2; if (k < 0) k = 0;
                    poser(((long)n) % 2 == 1 ? gauche : droite, k, l);
                }
            }
            int lg = Math.Max(gauche.Count, droite.Count), nc = cols.Count;
            var res = new List<LigneListe>();
            for (int r = 0; r < lg; r++)
            {
                var g = r < gauche.Count ? gauche[r] : null; var d = r < droite.Count ? droite[r] : null;
                var v = new string[nc * 2];
                for (int c = 0; c < nc; c++) { v[c] = g != null ? g.V[c] : ""; v[nc + c] = d != null ? d.V[c] : ""; }
                res.Add(new LigneListe { O = (g ?? d ?? lignes[0]).O, V = v });
            }
            return Tuple.Create(cols.Concat(cols).ToList(), res);
        }

        void Remplir()
        {
            _pieces = null;
            _maj = true;
            _colonnes = _liste.Valeur("Colonnes", "Nom,Dossier,X,Y,Z").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            string source = _liste.Valeur("Source", "Équipements");
            IEnumerable<Objet> objets = source == "Planches" ? Fenetre.PlanchesEnObjets(_projet) : source == "Circuits" ? Fenetre.CircuitsEnObjets(_projet) : _projet.Objets.Where(o => !Fenetre.Parasite(o));
            string catRevit = _liste.Valeur("Catégorie Revit", "");
            if (catRevit.Length > 0) objets = objets.Where(o => string.Equals(Val(o, "Catégorie"), catRevit, StringComparison.CurrentCultureIgnoreCase));
            // filtres issus de Revit (« Champ|Opérateur|Valeur » séparés par « ; »)
            string filtres = _liste.Valeur("Filtres", "");
            if (filtres.Length > 0) objets = objets.Where(o => FiltresOk(filtres, c => Val(o, c)));
            if (source == "Équipements") objets = objets.Where(o => !o.EstCdc);
            else if (source == "CDC") objets = objets.Where(o => o.EstCdc);
            string filtre = _liste.Valeur("Filtre (clé=valeur)");
            int egal = filtre.IndexOf('=');
            if (egal > 0)
            {
                string cle = filtre.Substring(0, egal).Trim(), val = filtre.Substring(egal + 1).Trim();
                objets = objets.Where(o => string.Equals(Val(o, cle), val, StringComparison.CurrentCultureIgnoreCase));
            }
            string tri = _liste.Valeur("Trier par", "");
            if (tri.Length == 0) tri = _liste.Valeur("Tri", "");
            if (tri.Trim().Length == 0) tri = "Nom";
            var niveaux = ExtraireTri(tri);
            objets = TrierObjets(objets, niveaux);
            string regroupe = _liste.Valeur("Regrouper par", "");
            bool groupe = regroupe.Length > 0;
            if (groupe)
            {
                // nomenclature : une ligne par valeur de la colonne choisie, avec la quantité
                _colonnes = _colonnes.Where(c => c != "Quantité").ToList();
                if (!_colonnes.Contains(regroupe)) _colonnes.Insert(0, regroupe);
                var cols = _colonnes.ToList();
                // colonne « Σ X » : somme de la colonne X pour chaque groupe (et ligne Total en bas), comme « Calculer les totaux » de Revit
                Func<IEnumerable<Objet>, string, string> somme = (os, c) => Math.Round(os.Sum(o => { double v; return double.TryParse(Val(o, c.Substring(1).Trim()).Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }), 3).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                var tous = objets.ToList();
                var ordreGroupes = niveaux.Where(n => n.Key == regroupe).Select(n => (bool?)n.Value).FirstOrDefault() ?? false;
                bool detaille = _liste.Valeur("Détailler chaque instance", "Non") == "Oui";   // Revit : « Itemize every instance »
                bool totaux = _liste.Valeur("Totaux généraux", "Oui") != "Non";               // Revit : « Grand totals »
                var groupes = tous.GroupBy(o => Val(o, regroupe), StringComparer.CurrentCultureIgnoreCase);
                var groupesTries = ordreGroupes ? groupes.OrderByDescending(g => g.Key, new Naturel()) : groupes.OrderBy(g => g.Key, new Naturel());
                string pied = _liste.Valeur("Pied de groupe", "Aucun");                        // Revit : « Footer » (Title, count, and totals / Title and totals / Count and totals / Totals only)
                bool entete = _liste.Valeur("En-tête de groupe", "Non") == "Oui";             // Revit : « Header »
                bool videApres = _liste.Valeur("Ligne vide entre groupes", "Non") == "Oui";    // Revit : « Blank line »
                Func<string[]> vide = () => cols.Select(c => "").Concat(new[] { "" }).ToArray();
                if (detaille)
                {
                    _lignes = new List<LigneListe>();
                    foreach (var g in groupesTries)
                    {
                        var go = g.ToList();
                        if (entete) { var v = vide(); v[0] = g.Key; _lignes.Add(new LigneListe { O = go[0], Total = true, V = v }); }
                        foreach (var o in go)
                            _lignes.Add(new LigneListe { O = o, V = cols.Select(c => c.StartsWith("Σ") ? somme(new[] { o }, c) : Val(o, c)).Concat(new[] { "1" }).ToArray() });
                        if (pied != "Aucun")
                        {
                            var v = cols.Select(c => c.StartsWith("Σ") ? somme(go, c) : "").Concat(new[] { "" }).ToArray();
                            string n = go.Count.ToString();
                            v[0] = pied == "Titre, quantité et totaux" ? g.Key + " : " + n : pied == "Titre et totaux" ? g.Key : pied == "Quantité et totaux" ? n : "";
                            _lignes.Add(new LigneListe { O = go[0], Total = true, V = v });
                        }
                        if (videApres) _lignes.Add(new LigneListe { O = go[0], Total = true, V = vide() });
                    }
                }
                else
                    _lignes = groupesTries.Select(g => new LigneListe
                    {
                        O = g.First(),
                        V = cols.Select(c => { if (c.StartsWith("Σ")) return somme(g, c); var vs = g.Select(o => Val(o, c)).Distinct().ToList(); return c == regroupe ? g.Key : vs.Count == 1 ? vs[0] : "*"; }).Concat(new[] { g.Count().ToString() }).ToArray()
                    }).SelectMany(l => videApres ? new[] { l, new LigneListe { O = l.O, Total = true, V = vide() } } : new[] { l }).ToList();
                if (totaux && cols.Any(c => c.StartsWith("Σ")) && _lignes.Count > 0)
                    _lignes.Add(new LigneListe { O = _lignes[0].O, Total = true, V = cols.Select((c, i) => c.StartsWith("Σ") ? somme(tous, c) : i == 0 ? "Total" : "").Concat(new[] { tous.Count.ToString() }).ToArray() });
                _colonnes.Add("Quantité");
            }
            else _lignes = objets.Select(o => new LigneListe { O = o, V = _colonnes.Select(c => Val(o, c)).ToArray() }).ToList();
            AjouterColonnesCalculees();
            AppliquerFormats(_liste, _colonnes.ToArray(), _lignes.Select(l => l.V));
            if (source == "Circuits" && !groupe) { var cd = DeuxColonnes(_colonnes, _lignes, _liste.Valeur("Mise en page des circuits", "Liste")); _colonnes = cd.Item1; _lignes = cd.Item2; }
            // champ masqué (Revit : « Hidden field ») : sert au tri, au filtre et aux calculs, mais n'est pas affiché
            var masquees = _liste.Valeur("Colonnes masquées", "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            if (masquees.Count > 0)
            {
                var garde = Enumerable.Range(0, _colonnes.Count).Where(i => !masquees.Contains(_colonnes[i])).ToList();
                if (garde.Count > 0 && garde.Count < _colonnes.Count)
                {
                    foreach (var l in _lignes) l.V = garde.Select(i => l.V[i]).ToArray();
                    _colonnes = garde.Select(i => _colonnes[i]).ToList();
                }
            }

            // Revit : « Blank row before data » (Appearance) : une ligne vide entre l'en-tête et les données, dans la vue et sur la planche
            if (_liste.Valeur("Ligne vide avant les données", "Non") == "Oui" && _lignes.Count > 0)
                _lignes.Insert(0, new LigneListe { O = _lignes[0].O, Total = true, V = _colonnes.Select(c => "").ToArray() });
            // tableau de répartition d'un seul tableau : « Notes d'en-tête » / « Notes de pied » du tableau (aide Autodesk « About Panel Properties » : Schedule Header / Footer Notes)
            // en lignes de texte au-dessus et au-dessous ; SUPPOSITION : texte dans la première colonne, une ligne par saut de ligne, seulement si les circuits listés dépendent d'un seul tableau
            if (source == "Circuits" && _lignes.Any(l => !l.Total))
            {
                var nomsT = _lignes.Where(l => !l.Total).Select(l => Val(l.O, "Tableau")).Distinct().ToList();
                var tab = nomsT.Count == 1 ? _projet.Objets.FirstOrDefault(o => o.Nom == nomsT[0] && !o.EstCdc && o.Params.ContainsKey("Catégorie") && string.Equals(o.Params["Catégorie"], "Équipements électriques", StringComparison.CurrentCultureIgnoreCase)) : null;
                if (tab != null)
                {
                    Func<string, List<LigneListe>> notes = cle => (tab.Params.ContainsKey(cle) ? tab.Params[cle] : "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0)
                        .Select(x => new LigneListe { O = _lignes[0].O, Total = true, V = _colonnes.Select((c, i) => i == 0 ? x : "").ToArray() }).ToList();
                    _lignes.InsertRange(0, notes("Notes d'en-tête"));
                    if (_liste.Valeur("Résumé des charges", "Non") == "Oui")   // résumé des charges par classification (Electricite.cs), sous les circuits et avant les notes de pied
                        foreach (string r in Fenetre.ResumeClassifications(_projet, tab.Nom)) _lignes.Add(new LigneListe { O = _lignes[0].O, Total = true, V = _colonnes.Select((c, i) => i == 0 ? r : "").ToArray() });
                    _lignes.AddRange(notes("Notes de pied"));
                }
            }
            _vue.Columns.Clear();
            var alignes = AlignementsColonnes(); var grp = GroupesEntetes(_liste, _colonnes.Select(c0 => Titre(_liste, c0)).ToArray());
            for (int i = 0; i < _colonnes.Count; i++)
            {
                string c = _colonnes[i];
                bool modifiable = !groupe && source != "Planches" && source != "Circuits" && (c == "Nom" || _lignes.Take(50).Any(l => l.O.Params.ContainsKey(c)));
                var col = new DataGridTextColumn { Header = (grp != null && grp.Item2[i].Length > 0 ? grp.Item2[i] + "\n" : "") + Titre(_liste, c), Width = 140, Binding = new Binding("[" + i + "]") { Mode = BindingMode.TwoWay }, IsReadOnly = !modifiable };
                if (alignes[i] > 0) { var st = new Style(typeof(TextBlock)); st.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, alignes[i] == 2 ? TextAlignment.Right : TextAlignment.Center)); col.ElementStyle = st; }
                { var sc = new Style(typeof(DataGridCell)); sc.Setters.Add(new Setter(DataGridCell.BackgroundProperty, new Binding("F[" + i + "]") { Converter = new ConvFond() })); col.CellStyle = sc; }
                _vue.Columns.Add(col);
            }
            {   // mise en forme conditionnelle : fond des cellules
                var tbF = new List<string[]> { _colonnes.Select(c0 => Titre(_liste, c0)).ToArray() }; tbF.AddRange(_lignes.Select(l => l.V));
                var ff = Fonds(_liste, tbF);
                for (int i = 0; i < _lignes.Count; i++) _lignes[i].F = ff[i + 1] ?? new string[_colonnes.Count];
            }
            _vue.ItemsSource = _lignes;
            _compte.Text = groupe ? _lignes.Count(l => !l.Total) + " groupe(s), " + _lignes.Where(l => !l.Total).Sum(l => { int q; return int.TryParse(l.V[_colonnes.IndexOf("Quantité")], out q) ? q : 0; }) + " objet(s)" : _lignes.Count + " ligne(s)";
            _maj = false;
        }

        /// <summary>
        /// Colonnes calculées (Revit : « Calculated Value ») : paramètre « Colonnes calculées » = « Nom=formule ; Nom=%[Colonne] ».
        /// Une formule combine les colonnes déjà présentes ([Surface (m²)] * 2) ; « %[Colonne] » donne la part de la ligne dans le total de la colonne
        /// (Revit : par défaut le total de la nomenclature entière ; le choix d'un champ de regroupement n'est pas repris).
        /// </summary>
        void AjouterColonnesCalculees()
        {
            foreach (string def in _liste.Valeur("Colonnes calculées", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eg = def.IndexOf('='); if (eg <= 0) continue;
                string nom = def.Substring(0, eg).Trim(), expr = def.Substring(eg + 1).Trim(); if (nom.Length == 0 || expr.Length == 0) continue;
                var noms = _colonnes.ToList();
                bool pct = expr.StartsWith("%[") && expr.EndsWith("]") && expr.IndexOf(']') == expr.Length - 1;
                double base0 = 0; int ip = -1;
                if (pct)
                {
                    ip = noms.IndexOf(expr.Substring(2, expr.Length - 3).Trim());
                    if (ip >= 0) foreach (LigneListe l in _lignes.Where(l => !l.Total)) { double v; if (Formule.Nombre(l.V[ip], out v)) base0 += v; }
                }
                foreach (LigneListe l in _lignes)
                {
                    string r;
                    if (pct) { double v; r = ip >= 0 && Math.Abs(base0) > 1e-12 && Formule.Nombre(l.V[ip], out v) ? Formule.Texte(v / base0 * 100) : ""; }
                    else r = Formule.Texte(Formule.Evaluer(expr, champ => { int k = noms.IndexOf(champ); double v; return k >= 0 && Formule.Nombre(l.V[k], out v) ? (double?)v : null; }));
                    l.V = l.V.Concat(new[] { r }).ToArray();
                }
                _colonnes.Add(nom);
            }
        }

        void Exporter()
        {
            var opt = ExportTexte.Demander(this); if (opt == null) return;
            var d = new SaveFileDialog { Filter = "Texte délimité (*.csv;*.txt)|*.csv;*.txt", FileName = _liste.Nom + (opt[0] == "Tabulation" ? ".txt" : ".csv") };
            if (TestBoites.Dlg(d) != true) return;
            var lignes = new List<string[]> { _colonnes.Select(c => Titre(_liste, c)).ToArray() }; lignes.AddRange(_lignes.Select(l => l.V.ToArray()));
            File.WriteAllText(d.FileName, ExportTexte.Ecrire(lignes, opt[0], opt[1]), new UTF8Encoding(true));
        }
    }
}
