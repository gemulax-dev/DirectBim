using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DirectBim
{
    /// <summary>Ruban (comme Revit), onglets de vues ouvertes et barre d'état.</summary>
    public partial class Fenetre
    {
        readonly StackPanel _barreOnglets = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Color.FromRgb(0xDD, 0xE1, 0xE6)) };
        readonly List<Item> _ouvertes = new List<Item>();
        Item _ongletActif;   // null = vue 3D libre

        static readonly Brush FondRuban = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6));
        static readonly Brush Bleu = new SolidColorBrush(Color.FromRgb(0x2F, 0x6F, 0xD6));

        UIElement ConstruireRuban()
        {
            var ruban = new TabControl { Background = FondRuban, BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Brushes.LightGray, Padding = new Thickness(0) };

            Func<string, string, Action, Button> gros = (icone, texte, action) =>
            {
                var contenu = new StackPanel { Width = 62 };
                contenu.Children.Add(new TextBlock { Text = icone, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI") });
                contenu.Children.Add(new TextBlock { Text = texte, FontSize = 10.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center });
                var b = new Button { Content = contenu, Margin = new Thickness(1), Padding = new Thickness(2, 3, 2, 3), Background = Brushes.Transparent, BorderThickness = new Thickness(0), ToolTip = texte };
                b.Focusable = false;   // l'espace/entrée du clavier vont à la vue, pas au dernier bouton cliqué
                b.Click += (s, e) => action();
                return b;
            };
            Func<string, UIElement[], UIElement> groupe = (titre, boutons) =>
            {
                var ligne = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 70 * 6 };
                foreach (var b in boutons) ligne.Children.Add(b);
                var p = new DockPanel { Margin = new Thickness(2, 2, 0, 0) };
                var legende = new TextBlock { Text = titre, FontSize = 10, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 2) };
                DockPanel.SetDock(legende, Dock.Bottom);
                p.Children.Add(legende); p.Children.Add(ligne);
                var cadre = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0xD0, 0xD3, 0xD8)), BorderThickness = new Thickness(0, 0, 1, 0), Child = p, Padding = new Thickness(2, 0, 4, 0) };
                return cadre;
            };
            Func<string, UIElement[], TabItem> onglet = (titre, groupes) =>
            {
                var h = new StackPanel { Orientation = Orientation.Horizontal, Background = FondRuban, MinHeight = 92 };   // hauteur libre : toutes les lignes de boutons visibles
                foreach (var g in groupes) h.Children.Add(g);
                var defil = new ScrollViewer { Content = h, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };   // groupes à droite atteignables
                return new TabItem { Header = titre, Content = defil, FontSize = 12, Padding = new Thickness(12, 3, 12, 3) };
            };

            // modifier
            _btnAnnuler = gros("↶", "Annuler", Defaire); _btnRefaire = gros("↷", "Refaire", Refaire);
            var accueil = onglet("Accueil", new[]
            {
                groupe("Fichier", new UIElement[] { gros("📄", "Nouveau", Nouveau), gros("📂", "Ouvrir", Ouvrir), gros("💾", "Enregistrer", Enregistrer), gros("🏗", "Exporter IFC", ExporterIfc), gros("📐", "Importer DXF", ImporterDxf), gros("📑", "Exporter planches", ExporterPlanches), gros("🗂", "Jeu en un PDF", ExporterJeu), gros("➕", "Nouveau jeu", NouveauJeu), gros("🖼", "Exporter la vue", ExporterVue) }),
                groupe("Modifier", new UIElement[] { _btnAnnuler, _btnRefaire, gros("📋", "Copier", Copier), gros("📌", "Coller", Coller), gros("⧉", "Dupliquer", Dupliquer), gros("⇊", "Coller aux niveaux", CollerAligneNiveaux), gros("⌐", "Limite", () => ChoisirOutil("coin1")), gros("✥", "Déplacer", () => ChoisirOutil("deplacer")), gros("↻", "Tourner", TournerSelection), gros("╱", "Ligne", () => ChoisirOutil("ligne")), gros("┄", "Style de ligne", ChoisirStyleLigne), gros("▭", "Rectangle", () => ChoisirOutil("rect")), gros("◯", "Cercle", () => ChoisirOutil("cercle")), gros("📏", "Mesurer", () => ChoisirOutil("mesure")), gros("≈", "Similaires", SelectionnerSimilaires), gros("⊘", "Filtrer", FiltrerSelection), gros("⇋", "Miroir", () => ChoisirOutil("miroir")), gros("⇥", "Aligner", () => ChoisirOutil("aligner")), gros("∥", "Décalage", () => ChoisirOutil("decaler")), gros("⌐", "Coin", () => ChoisirOutil("coin")), gros("✂", "Fractionner", () => ChoisirOutil("fractionner")), gros("✂", "Fractionner avec espace", () => ChoisirOutil("fractionnerG")), gros("⋮⋮", "Réseau", () => ChoisirOutil("reseau")), gros("◔", "Réseau radial", () => ChoisirOutil("reseauR")), gros("⤢", "Échelle", () => ChoisirOutil("echelle")), gros("⟳", "Pivoter", () => ChoisirOutil("pivoter")), gros("🖌", "Reproduire le type", () => ChoisirOutil("reproduire")), gros("┼", "Quadrillage", () => ChoisirOutil("grille")), gros("⬚", "Pièce", () => ChoisirOutil("piece")), gros("▱", "Plafond automatique", () => ChoisirOutil("plafondAuto")), gros("▱", "Sol automatique", () => ChoisirOutil("solAuto")), gros("🏢", "Département", DepartementPieces), gros("🧱", "Finitions", FinitionsPieces), gros("🎨", "Plan de couleurs", SchemaCouleurs), gros("┅", "Séparateur de pièces", () => ChoisirOutil("separateur")), gros("📌", "Épingler", BasculerEpingle), gros("🗑", "Supprimer", () => Supprimer(_sel)) }),
                groupe("Électricité", new UIElement[] { gros("⚡", "Circuit", CreerCircuit), gros("◌", "Réserve", CreerReserve), gros("⚖", "Rééquilibrer", ReequilibrerTableau), gros("📋", "Tableau", NouveauTableauCircuits), gros("Σ", "Bilan phases", NouveauBilanTableau), gros("＋", "Au circuit", AjouterAuCircuit), gros("－", "Hors circuit", RetirerDuCircuit), gros("◉", "Circuit ?", SelectionnerCircuit), gros("〰", "Fil", () => ChoisirOutil("fil")) }),
                groupe("Équipe", new UIElement[] { gros("🔎", "Rechercher", () => OuvrirRecherche()), gros("💬", "Commenter", () => NouveauCommentaire()), gros("🕘", "Historique", OuvrirHistorique) }),
                groupe("Créer", new UIElement[] { gros("▮", "Mur", () => ChoisirOutil("mur")), gros("▬", "Poutre", () => ChoisirOutil("poutre")), gros("▭", "Section poutre", SectionPoutre), gros("⊟", "Escalier", () => ChoisirOutil("escalier")), gros("⇔", "Réglages escalier", ReglagesEscalier), gros("┃", "Garde-corps", () => ChoisirOutil("garde")), gros("↕", "Réglages garde-corps", ReglagesGardeCorps), gros("▮", "Poteau", OutilPoteau), gros("▯", "Section poteau", SectionPoteau), gros("▃", "Semelle", OutilSemelle), gros("▭", "Réglages semelle", ReglagesSemelle), gros("▤", "Type de mur", TypeMur), gros("◧", "Justification", JustificationMur), gros("▭", "Plafond", () => ChoisirOutil("plafond")), gros("⌂", "Toit", () => ChoisirOutil("toit")), gros("▭", "Dalle", () => ChoisirOutil("dalle")), gros("🧩", "Famille", MenuFamilles), gros("▪", "Équipement", () => Ajouter("equipement")), gros("▬", "CDC", () => Ajouter("cdc")), gros("〰", "Tracer CDC", () => ChoisirOutil("cdc")), gros("⇔", "Section CDC", SectionCdc), gros("◯", "Conduit", () => ChoisirOutil("conduit")), gros("⌀", "Diamètre conduit", SectionConduit), gros("⛓", "Parcours", () => SelectionnerParcours()), gros("📁", "Dossier", AjouterDossier) }),
                groupe("Vue", new UIElement[] { gros("⌂", "Cadrer", Cadrer) })
            });
            var insertion = onglet("Insérer", new[]
            {
                groupe("Lier", new UIElement[] { gros("🔗", "Lien DirectBIM", () => AjouterItem("lien")), gros("🧩", "Bloc", () => AjouterItem("bloc")) })
            });
            var vue = onglet("Vue", new[]
            {
                groupe("Visibilité", new UIElement[] { gros("🔍", "Lentilles", OuvrirLentilles) }),
                groupe("Annoter", new UIElement[] { gros("↔", "Cote", () => ChoisirOutil("cote")), gros("🏷", "Étiquette", () => ChoisirOutil("etiquette")), gros("🏷", "Étiqueter tout", EtiqueterTout), gros("⏚", "Altitude", () => ChoisirOutil("altitude")), gros("T", "Texte", () => ChoisirOutil("texte")), gros("☁", "Nuage de révision", () => ChoisirOutil("nuage")), gros("△", "Révision", AjouterRevision), gros("✔", "Émettre", () => EmettreRevisions()) }),
                groupe("Créer", new UIElement[] { gros("🎥", "Vue 3D", () => AjouterItem("vue")), gros("📐", "Plan de niveau", AjouterPlan), gros("💡", "Plan de plafond", AjouterPlanPlafond), gros("🏛", "Élévations", () => CreerElevations()), gros("⇄", "Retourner la coupe", RetournerCoupeActive), gros("⧉", "Dupliquer la vue", DupliquerVue), gros("📄", "Planche", () => AjouterItem("planche")), gros("⧉", "Dupliquer la planche", DupliquerPlanche), gros("📋", "Liste", () => AjouterItem("liste")), gros("📑", "Nomenclature…", NomenclatureDepart), gros("🏷", "Légende", () => AjouterItem("legende")) })
            });
            var gerer = onglet("Gérer", new[]
            {
                groupe("Projet", new UIElement[] { gros("📏", "Niveau", () => AjouterItem("niveau")), gros("🧱", "Ensemble", () => AjouterItem("ensemble")), gros("ℹ", "Infos projet", OuvrirInfosProjet) })
            });
            var exts = new Button { Content = new StackPanel(), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(1) };
            var ce = (StackPanel)exts.Content; ce.Width = 62;
            ce.Children.Add(new TextBlock { Text = "🧰", FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = new FontFamily("Segoe UI Emoji, Segoe UI") });
            ce.Children.Add(new TextBlock { Text = "Extensions ▾", FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center });
            exts.Click += (s, e) => MenuExtensions(exts);
            var extensions = onglet("Extensions", new[]
            {
                groupe("Extensions", new UIElement[] { exts }),
                groupe("Agents", new UIElement[] { gros("🤖", "Démo agents", Demo) })
            });
            foreach (var t in new[] { accueil, insertion, vue, gerer, extensions }) ruban.Items.Add(t);
            _rubanCtl = ruban;
            return ruban;
        }

        // ---------- onglets de vues ouvertes
        void MajOnglets()
        {
            _barreOnglets.Children.Clear();
            Action<string, Item, bool> ajoute = (titre, item, ferme) =>
            {
                bool actif = item == _ongletActif;
                var texte = new TextBlock { Text = titre, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 4, ferme ? 4 : 10, 4), MaxWidth = 240, TextTrimming = TextTrimming.CharacterEllipsis };
                var ligne = new StackPanel { Orientation = Orientation.Horizontal };
                ligne.Children.Add(texte);
                if (ferme)
                {
                    var x = new Button { Content = "✕", FontSize = 9, Padding = new Thickness(3, 0, 3, 0), Margin = new Thickness(0, 0, 6, 0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
                    x.Click += (s, e) => { e.Handled = true; FermerOnglet(item); };
                    ligne.Children.Add(x);
                }
                var cadre = new Border
                {
                    Child = ligne, Cursor = System.Windows.Input.Cursors.Hand,
                    Background = actif ? Brushes.White : new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD5)),
                    BorderBrush = actif ? Bleu : Brushes.Transparent, BorderThickness = new Thickness(0, 2, 0, 0), Margin = new Thickness(0, 0, 1, 0)
                };
                cadre.MouseLeftButtonUp += (s, e) => ActiverOnglet(item);
                _barreOnglets.Children.Add(cadre);
            };
            ajoute("{3D}", null, false);
            foreach (Item it in _ouvertes) ajoute(it.Nom, it, true);
        }

        void ActiverOnglet(Item it)
        {
            if (it == null)
            {
                _ongletActif = null; MajOnglets(); _sceneSale = true;
                Envoyer("{\"t\":\"3d\"}");
                _etat.Text = "Vue 3D";
            }
            else OuvrirVue(it);
        }

        void AjouterOnglet(Item it)
        {
            if (!_ouvertes.Contains(it)) _ouvertes.Add(it);
            _ongletActif = it; MajOnglets(); _sceneSale = true;
        }

        void FermerOnglet(Item it)
        {
            _ouvertes.Remove(it);
            if (_ongletActif == it) ActiverOnglet(_ouvertes.LastOrDefault());
            else MajOnglets();
        }
    }
}
