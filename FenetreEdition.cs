using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Media.Media3D;

namespace DirectBim
{
    /// <summary>Édition de la maquette : sélection multiple, annuler / rétablir, copier-coller, déplacement.
    /// Toute modification passe par ici : elle est annulable et diffusée aux autres utilisateurs.</summary>
    public partial class Fenetre
    {
        /// <summary>Un objet avant / après une modification (Avant = null : création, Apres = null : suppression).</summary>
        class Pas { public string Id; public Objet Avant, Apres; }
        class Modification { public string Nom; public List<Pas> Pas = new List<Pas>(); }

        readonly List<string> _selIds = new List<string>();
        readonly List<Modification> _annuler = new List<Modification>(), _refaire = new List<Modification>();
        List<Objet> _presse = new List<Objet>();
        int _decalageColler = 1;
        System.Windows.Controls.Button _btnAnnuler, _btnRefaire;

        static Objet Cloner(Objet o) { return JsonSerializer.Deserialize<Objet>(JsonSerializer.Serialize(o)); }

        static string NouvelId() { return Guid.NewGuid().ToString("N").Substring(0, 6); }

        /// <summary>Mémorise le centre de l'objet à l'import : la géométrie réelle est placée par rapport à ce point.</summary>
        static void AssurerAncre(Objet o)
        {
            if (o.AncreOk) return;
            Point3D c = Centre(o);
            o.AX = c.X; o.AY = c.Y; o.AZ = c.Z; o.AncreOk = true;
            if (string.IsNullOrEmpty(o.Source)) o.Source = o.Id;
        }

        /// <summary>Un ancien .dbim n'a pas de niveaux : on les déduit des dossiers (« Niveau/Catégorie ») et on crée un plan par niveau.</summary>
        void CreerNiveauxAuto()
        {
            if (_projet.Items.Any(x => x.Genre == "niveau") || _projet.Objets.Count == 0) return;
            var groupes = _projet.Objets.Where(o => !string.IsNullOrEmpty(o.Dossier)).GroupBy(o => o.Dossier.Split('/')[0]).ToList();
            var niveaux = new List<KeyValuePair<string, double>>();
            foreach (var g in groupes)
            {
                var zs = g.Select(o => Math.Min(o.Z, o.EstCdc ? o.Z2 : o.Z)).OrderBy(z => z).ToList();
                niveaux.Add(new KeyValuePair<string, double>(g.Key, Math.Round(zs[zs.Count / 10], 2)));
            }
            if (niveaux.Count == 0) niveaux.Add(new KeyValuePair<string, double>("Niveau 0", 0));
            foreach (var kv in niveaux.OrderBy(k => k.Value))
            {
                var nv = new Item { Genre = "niveau", Nom = kv.Key };
                nv.Params["Altitude (m)"] = N(kv.Value); nv.Params["Décalage interne (m)"] = "0";
                _projet.Items.Add(nv);
                var pl = new Item { Genre = "vue", Nom = "Plan - " + kv.Key };
                pl.Params["Type de vue"] = "Plan"; pl.Params["Niveau"] = kv.Key; pl.Params["Hauteur de coupe (m)"] = "3.5"; pl.Params["Profondeur de vue (m)"] = "4.5"; pl.Params["Style d'affichage"] = "Lignes cachées";
                _projet.Items.Add(pl);
            }
        }

        static void Translater(Objet o, double dx, double dy, double dz)
        {
            o.X = Math.Round(o.X + dx, 4); o.Y = Math.Round(o.Y + dy, 4); o.Z = Math.Round(o.Z + dz, 4);
            if (o.EstCdc) { o.X2 = Math.Round(o.X2 + dx, 4); o.Y2 = Math.Round(o.Y2 + dy, 4); o.Z2 = Math.Round(o.Z2 + dz, 4); }
        }

        Objet Trouver(string id) { return _projet.Objets.FirstOrDefault(x => x.Id == id); }

        // ---------- sélection
        void Selectionner(Objet o)
        {
            _selIds.Clear();
            if (o != null) _selIds.Add(o.Id);
            ApresSelection();
        }

        void BasculerSelection(string id)
        {
            if (!_selIds.Remove(id)) _selIds.Add(id);
            ApresSelection();
        }

        void ApresSelection()
        {
            _sel = _selIds.Count > 0 ? Trouver(_selIds[_selIds.Count - 1]) : null;
            if (_sel != null) { _selItem = null; _dossierSel = _sel.Dossier ?? ""; }
            EnvoyerSelection();
            MajChamps();
            if (_selIds.Count > 1) _etat.Text = _selIds.Count + " objets sélectionnés · glisse une flèche pour les déplacer · Ctrl+C / Ctrl+V pour copier · Suppr pour supprimer.";
        }

        // ---------- historique
        void Historiser(string nom, List<Pas> pas)
        {
            if (pas.Count == 0) return;
            _annuler.Add(new Modification { Nom = nom, Pas = pas });
            if (_annuler.Count > 200) _annuler.RemoveAt(0);
            _refaire.Clear();
            MajBoutonsHistorique();
        }

        void MajBoutonsHistorique()
        {
            if (_btnAnnuler == null) return;
            _btnAnnuler.IsEnabled = _annuler.Count > 0;
            _btnRefaire.IsEnabled = _refaire.Count > 0;
            _btnAnnuler.ToolTip = _annuler.Count > 0 ? "Annuler : " + _annuler[_annuler.Count - 1].Nom + "  (Ctrl+Z)" : "Rien à annuler";
            _btnRefaire.ToolTip = _refaire.Count > 0 ? "Rétablir : " + _refaire[_refaire.Count - 1].Nom + "  (Ctrl+Y)" : "Rien à rétablir";
        }

        void Imposer(Pas p, bool avant)
        {
            Objet etat = avant ? p.Avant : p.Apres;
            int i = _projet.Objets.FindIndex(x => x.Id == p.Id);
            if (etat == null)
            {
                if (i >= 0) _projet.Objets.RemoveAt(i);
                _sale = true; _objetsRetires.Add(p.Id);
                Emettre(new Evenement { Action = "supprimer", Id = p.Id });
            }
            else
            {
                Objet copie = Cloner(etat);
                if (i >= 0) _projet.Objets[i] = copie; else _projet.Objets.Add(copie);
                Diffuser(copie);
            }
        }

        /// <summary>legere : seule la géométrie a changé (déplacer, tourner) : pas de reconstruction de l'arbre ni de la scène entière, un simple correctif des objets touchés.</summary>
        void FinModification(bool legere = false, bool structure = false)
        {
            _selIds.RemoveAll(id => Trouver(id) == null);
            _sale = true;
            RecalculerCircuits();
            RecalculerRaccords();
            if (_ongletActif != null && _projet.Items.Any(i => i.Genre == "annotation" && (i.Valeur("Type") == "Étiquette" || i.Valeur("Type") == "Altitude"))) EnvoyerAnnots();
            if (!legere) { _sceneSale = true; RemplirArbre(); }
            else
            {
                if (structure) ArbreDiffere();   // l'arbre n'a pas à bloquer le geste : il se met à jour une fois la main levée
                EnvoyerCorrectif();              // tout de suite, sans attendre le minuteur
            }
            ApresSelection();
            MajBoutonsHistorique();
        }

        System.Windows.Threading.DispatcherTimer _arbreMinuteur;
        void ArbreDiffere()
        {
            if (_arbreMinuteur == null)
            {
                _arbreMinuteur = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                _arbreMinuteur.Tick += (s, e) => { _arbreMinuteur.Stop(); RemplirArbre(); };
            }
            _arbreMinuteur.Stop(); _arbreMinuteur.Start();
        }

        static bool Meme(Objet a, Objet b)
        {
            if (a == null || b == null) return a == null && b == null;
            return JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b);
        }

        /// <summary>Annuler ne défait que MES actions : un objet qu'un collègue a modifié depuis n'est pas touché.</summary>
        void Defaire()
        {
            if (_annuler.Count == 0) return;
            Modification m = _annuler[_annuler.Count - 1];
            _annuler.RemoveAt(_annuler.Count - 1);
            int ignores = 0;
            for (int k = m.Pas.Count - 1; k >= 0; k--)
            {
                if (!Meme(Trouver(m.Pas[k].Id), m.Pas[k].Apres)) { ignores++; continue; }
                Imposer(m.Pas[k], true);
            }
            if (ignores < m.Pas.Count) _refaire.Add(m);
            FinModification(true, true);
            _etat.Text = ignores == 0 ? "Annulé : " + m.Nom : ignores == m.Pas.Count ? "Annulation ignorée : « " + m.Nom + " » a été modifié depuis par quelqu'un d'autre." : "Annulé : " + m.Nom + " (" + ignores + " objet(s) modifié(s) depuis par quelqu'un d'autre : laissés tels quels).";
        }

        void Refaire()
        {
            if (_refaire.Count == 0) return;
            Modification m = _refaire[_refaire.Count - 1];
            _refaire.RemoveAt(_refaire.Count - 1);
            int ignores = 0;
            foreach (Pas p in m.Pas)
            {
                if (!Meme(Trouver(p.Id), p.Avant)) { ignores++; continue; }
                Imposer(p, false);
            }
            if (ignores < m.Pas.Count) _annuler.Add(m);
            FinModification(true, true);
            _etat.Text = ignores == 0 ? "Rétabli : " + m.Nom : "Rétabli : " + m.Nom + " (" + ignores + " objet(s) modifié(s) depuis : laissés tels quels).";
        }

        // ---------- actions sur la sélection
        /// <summary>Modifie des objets de façon annulable. 'changer' reçoit chaque objet à modifier.</summary>
        void Modifier(string nom, IEnumerable<Objet> objets, Action<Objet> changer, bool legere = false)
        {
            var pas = new List<Pas>();
            foreach (Objet o in objets.ToList())
            {
                AssurerAncre(o);
                Objet avant = Cloner(o);
                changer(o);
                pas.Add(new Pas { Id = o.Id, Avant = avant, Apres = Cloner(o) });
                Diffuser(o);
            }
            Historiser(nom, pas);
            FinModification(legere);
        }

        void DeplacerSelection(IEnumerable<string> ids, double dx, double dy, double dz)
        {
            var tous = ids.Select(Trouver).Where(o => o != null).ToList();
            var libres = tous.Where(o => !Epingle(o)).ToList();
            foreach (var o in tous.Where(Epingle)) Diffuser(o);   // remet la vue d'accord (le déplacement local a déjà eu lieu côté page)
            if (libres.Count < tous.Count) { _etat.Text = "Objet épinglé : épingle d'abord (PN) pour le déplacer."; if (libres.Count == 0) { EnvoyerCorrectif(); return; } }
            Modifier("Déplacer", libres, o => Translater(o, dx, dy, dz), true);
        }

        /// <summary>SL (Fractionner l'élément) : coupe un mur ou un chemin en deux au point cliqué (projeté sur l'axe). D'après l'aide Autodesk « Split Element ».
        /// Avec <paramref name="jeu"/> (m) &gt; 0 : « Fractionner avec espace » (aide « Split Elements with a Defined Gap », jeu limité à 1/16 po = 1,6 mm … 1 pi = 304,8 mm) ; l'espace est centré sur le clic (supposition : l'aide ne le précise pas).</summary>
        double _jeuFractionMm = 10;   // dernier espace saisi (mm) ; l'aide Autodesk ne donne pas de valeur par défaut : 10 mm est un choix de DirectBIM
        public static double JeuMin = 0.0016, JeuMax = 0.3048;
        void FractionnerObjet(string id, double px, double py, double jeu = 0)
        {
            Objet a = Trouver(id);
            if (a == null || !a.EstCdc) { _etat.Text = "Fractionner : clique un mur ou un chemin de câbles."; return; }
            if (Epingle(a)) { _etat.Text = "Objet épinglé."; return; }
            double dx = a.X2 - a.X, dy = a.Y2 - a.Y, l2 = dx * dx + dy * dy; if (l2 < 1e-9) return;
            double t = ((px - a.X) * dx + (py - a.Y) * dy) / l2;
            if (jeu > 0 && (jeu < JeuMin - 1e-9 || jeu > JeuMax + 1e-9)) { _etat.Text = "Fractionner avec espace : l'espace doit valoir de 1,6 à 304,8 mm."; return; }
            double L = Math.Sqrt(l2), demi = jeu / 2 / L;
            if (t - demi < 0.01 || t + demi > 0.99) { _etat.Text = "Fractionner : clique à l'intérieur de l'élément" + (jeu > 0 ? " (assez loin des extrémités pour l'espace)." : "."); return; }
            AssurerAncre(a);
            Objet avant = Cloner(a), b = Cloner(a); b.Id = NouvelId();
            if (string.IsNullOrEmpty(b.Source)) b.Source = a.Id;
            double ix = Math.Round(a.X + t * dx, 4), iy = Math.Round(a.Y + t * dy, 4), iz = Math.Round(a.Z + t * (a.Z2 - a.Z), 4);
            if (jeu > 0)
            {
                double t1 = t - demi, t2 = t + demi;
                b.X = Math.Round(a.X + t2 * dx, 4); b.Y = Math.Round(a.Y + t2 * dy, 4); b.Z = Math.Round(a.Z + t2 * (a.Z2 - a.Z), 4);
                a.X2 = Math.Round(a.X + t1 * dx, 4); a.Y2 = Math.Round(a.Y + t1 * dy, 4); a.Z2 = Math.Round(a.Z + t1 * (a.Z2 - a.Z), 4);
            }
            else { b.X = ix; b.Y = iy; b.Z = iz; a.X2 = ix; a.Y2 = iy; a.Z2 = iz; }
            _projet.Objets.Add(b); Diffuser(a); Diffuser(b);
            _selIds.Clear(); _selIds.Add(b.Id);
            Historiser(jeu > 0 ? "Fractionner avec espace" : "Fractionner", new List<Pas> { new Pas { Id = a.Id, Avant = avant, Apres = Cloner(a) }, new Pas { Id = b.Id, Avant = null, Apres = Cloner(b) } });
            FinModification(true, true);
        }

        static bool Epingle(Objet o) { string v; return o.Params.TryGetValue("Épinglé", out v) && v == "Oui"; }

        /// <summary>PN : épingle / désépingle la sélection (un objet épinglé ne se déplace, ne tourne et ne se supprime plus).</summary>
        void BasculerEpingle()
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (objs.Count == 0) { _etat.Text = "Sélectionne un objet à épingler."; return; }
            bool epingler = objs.Any(o => !Epingle(o));
            Modifier(epingler ? "Épingler" : "Désépingler", objs, o => { if (epingler) o.Params["Épinglé"] = "Oui"; else o.Params.Remove("Épinglé"); }, true);
            _etat.Text = objs.Count + " objet(s) " + (epingler ? "épinglé(s)." : "désépinglé(s).");
        }

        /// <summary>TR (Couper/Prolonger en angle) : garde la partie cliquée de chaque mur ou chemin et les joint à l'intersection de leurs axes. D'après l'aide Autodesk « Trim/Extend to Corner ».</summary>
        void CoinObjets(string ida, double pax, double pay, string idb, double pbx, double pby, bool seul = false)
        {
            Objet a = Trouver(ida), b = Trouver(idb);
            if (a == null || b == null || !a.EstCdc || !b.EstCdc || a == b) { _etat.Text = "Couper/Prolonger : clique deux murs ou chemins différents."; return; }
            double d1x = a.X2 - a.X, d1y = a.Y2 - a.Y, d2x = b.X2 - b.X, d2y = b.Y2 - b.Y, den = d1x * d2y - d1y * d2x;
            if (Math.Abs(den) < 1e-9) { _etat.Text = "Couper/Prolonger : les deux axes sont parallèles."; return; }
            double t = ((b.X - a.X) * d2y - (b.Y - a.Y) * d2x) / den, u = ((b.X - a.X) * d1y - (b.Y - a.Y) * d1x) / den;
            double ix = a.X + t * d1x, iy = a.Y + t * d1y;
            if (Epingle(a) || Epingle(b)) { _etat.Text = "Un des objets est épinglé."; return; }
            Action<Objet, double, double, double> regler = (o, tp, cx, cy) =>
            {
                double dx = o.X2 - o.X, dy = o.Y2 - o.Y, l2 = dx * dx + dy * dy, tc = ((cx - o.X) * dx + (cy - o.Y) * dy) / l2;
                bool finAvant;   // true : déplacer la fin (X2,Y2), false : le début
                if (tp >= 0 && tp <= 1) finAvant = tc < tp;   // P dans le segment : on retire le côté opposé au clic
                else finAvant = tp > 1;                        // P hors segment : on prolonge l'extrémité la plus proche
                if (finAvant) { o.X2 = Math.Round(ix, 4); o.Y2 = Math.Round(iy, 4); } else { o.X = Math.Round(ix, 4); o.Y = Math.Round(iy, 4); }
            };
            Modifier(seul ? "Couper/Prolonger un élément" : "Couper/Prolonger en angle", seul ? new[] { b } : new[] { a, b }, o => { if (o == a) regler(a, t, pax, pay); else regler(b, u, pbx, pby); }, true);
        }

        /// <summary>Espace : quart de tour (sens trigonométrique) autour du centre de la sélection. Objets créés dans DirectBIM seulement.</summary>
        void TournerSelection()
        {
            var tous = _selIds.Select(Trouver).Where(o => o != null).ToList();
            var objs = tous.Where(o => !Epingle(o)).ToList();
            if (objs.Count == 0) { _etat.Text = tous.Count > 0 ? "Objet épinglé." : "Sélectionne un objet pour le tourner."; return; }
            double cx = objs.Average(o => o.EstCdc ? (o.X + o.X2) / 2 : o.X), cy = objs.Average(o => o.EstCdc ? (o.Y + o.Y2) / 2 : o.Y);
            Modifier("Tourner", objs, o =>
            {
                Func<double, double, double[]> r = (x, y) => new[] { Math.Round(cx - (y - cy), 4), Math.Round(cy + (x - cx), 4) };
                var p = r(o.X, o.Y); o.X = p[0]; o.Y = p[1];
                if (o.EstCdc) { var q = r(o.X2, o.Y2); o.X2 = q[0]; o.Y2 = q[1]; o.Rot = (o.Rot + 90) % 360; return; }
                if (FamilleDe(o) != null)
                {
                    string rs; double cur = 0; if (o.Params.TryGetValue("Rotation", out rs)) cur = P(rs);
                    o.Params["Rotation"] = (((int)Math.Round(cur / 90.0) + 1) % 4 * 90).ToString();
                    AppliquerFamille(o);
                }
                else { double t = o.LX; o.LX = o.LY; o.LY = t; o.Rot = (o.Rot + 90) % 360; }   // Rot : géométrie importée
            }, true);
        }

        void SupprimerSelection()
        {
            var pas = new List<Pas>();
            foreach (string id in _selIds.ToList())
            {
                Objet o = Trouver(id);
                if (o == null) continue;
                if (Epingle(o)) { _etat.Text = "Objet épinglé : désépingle-le pour le supprimer."; continue; }
                pas.Add(new Pas { Id = id, Avant = Cloner(o), Apres = null });
                _projet.Objets.Remove(o); _objetsRetires.Add(id);
                Emettre(new Evenement { Action = "supprimer", Id = id });
            }
            _selIds.Clear();
            Historiser("Supprimer", pas);
            FinModification(true, true);
        }

        void Copier()
        {
            _presse = _selIds.Select(Trouver).Where(o => o != null).ToList();
            foreach (Objet o in _presse) AssurerAncre(o);
            _presse = _presse.Select(Cloner).ToList();
            _decalageColler = 1;
            _etat.Text = _presse.Count + " objet(s) copié(s) · Ctrl+V pour coller.";
        }

        void Coller()
        {
            if (_presse.Count == 0) return;
            var pas = new List<Pas>();
            var nouveaux = new List<string>();
            foreach (Objet src in _presse)
            {
                Objet c = Cloner(src);
                c.Id = NouvelId();
                if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
                Translater(c, _decalageColler, _decalageColler, 0); SansCircuit(c);
                _projet.Objets.Add(c);
                pas.Add(new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) });
                Diffuser(c);
                nouveaux.Add(c.Id);
            }
            _decalageColler++;
            _selIds.Clear(); _selIds.AddRange(nouveaux);
            Historiser("Coller", pas);
            FinModification(true, true);
        }

        void Dupliquer() { Copier(); Coller(); }

        double AltitudeNiveau(string nom) { var n = _projet.Items.FirstOrDefault(i => i.Genre == "niveau" && i.Nom == nom); double v; return n != null && double.TryParse(n.Valeur("Altitude (m)", "0").Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }

        /// <summary>Coller aligné aux niveaux (Revit : « Paste Aligned > Select Levels ») : copie du presse-papiers au même endroit en plan, décalée en hauteur de la différence d'altitude entre le niveau d'origine et chaque niveau choisi.</summary>
        void CollerAligneNiveaux()
        {
            if (_presse.Count == 0) { _etat.Text = "Copie d'abord des objets (Ctrl+C)."; return; }
            var niveaux = _projet.Items.Where(i => i.Genre == "niveau").OrderBy(i => AltitudeNiveau(i.Nom)).Select(i => i.Nom).ToList();
            if (niveaux.Count < 2) { _etat.Text = "Il faut au moins deux niveaux."; return; }
            var options = niveaux.Concat(new[] { "Tous les autres niveaux" }).ToArray();
            string choix = Choisir("Coller aligné sur le niveau", options); if (string.IsNullOrEmpty(choix)) return;
            string origine = _presse[0].Params.ContainsKey("Niveau") ? _presse[0].Params["Niveau"] : niveaux.LastOrDefault(n => AltitudeNiveau(n) <= _presse[0].Z + 0.01) ?? niveaux[0];
            var cibles = choix == "Tous les autres niveaux" ? niveaux.Where(n => n != origine).ToList() : new List<string> { choix };
            CollerSurNiveaux(origine, cibles);
        }

        void CollerSurNiveaux(string origine, List<string> cibles)
        {
            var pas = new List<Pas>(); var nouveaux = new List<string>();
            foreach (string cible in cibles)
            {
                double dz = AltitudeNiveau(cible) - AltitudeNiveau(origine);
                foreach (Objet src in _presse)
                {
                    Objet c = Cloner(src); c.Id = NouvelId();
                    if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
                    SansCircuit(c); Translater(c, 0, 0, dz); c.Params["Niveau"] = cible;
                    _projet.Objets.Add(c); pas.Add(new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) }); Diffuser(c); nouveaux.Add(c.Id);
                }
            }
            _selIds.Clear(); _selIds.AddRange(nouveaux);
            Historiser("Coller aligné aux niveaux", pas); FinModification(true, true);
            _etat.Text = nouveaux.Count + " objet(s) collé(s) sur " + cibles.Count + " niveau(x).";
        }

        /// <summary>Une copie n'appartient à aucun circuit (comme dans Revit, où l'appareil copié doit être relié de nouveau).</summary>
        static void SansCircuit(Objet c) { foreach (string k in new[] { "Circuit", "Tableau", "Numéro de circuit", "Phase", "Calibre (A)", "Contrôle" }) c.Params.Remove(k); c.Params.Remove("Épinglé"); }

        /// <summary>Réseau linéaire (AR) : n membres au total (l'original compris), espacés du vecteur (dx, dy) — option « 2e » de l'aide Autodesk « Array ». Les copies sont des objets indépendants (pas de groupe associatif).</summary>
        void ReseauSelection(double dx, double dy, int n)
        {
            var sources = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (sources.Count == 0 || n < 2 || n > 500 || Math.Abs(dx) + Math.Abs(dy) < 1e-6) { _etat.Text = "Réseau : sélectionne des objets, 2 à 500 membres, et un pas non nul."; return; }
            var pas = new List<Pas>(); var nouveaux = new List<string>();
            foreach (Objet src in sources) AssurerAncre(src);
            for (int k = 1; k < n; k++)
                foreach (Objet src in sources)
                {
                    Objet c = Cloner(src); c.Id = NouvelId();
                    if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
                    SansCircuit(c); Translater(c, dx * k, dy * k, 0);
                    _projet.Objets.Add(c);
                    pas.Add(new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) });
                    Diffuser(c); nouveaux.Add(c.Id);
                }
            _selIds.Clear(); _selIds.AddRange(nouveaux);
            Historiser("Réseau", pas);
            FinModification(true, true);
            _etat.Text = "Réseau : " + nouveaux.Count + " copie(s).";
        }

        /// <summary>Réseau radial : n membres au total (l'original compris) tournés autour du centre (cx, cy) ; « angle » est l'angle entre le premier et le dernier membre (option « Déplacer vers : Dernier » de l'aide Autodesk « Create a Radial Array »), positif = antihoraire. SUPPOSITIONS : à 360° les membres sont répartis tous les 360/n (le dernier ne se superpose pas au premier) ; centre cliqué dans le plan (pas de poignée ni d'accroche glissée) ; pas de « Groupe et associer » (copies indépendantes) ; pas d'option « Déplacer vers : 2e » ; une famille posée tourne par quarts de tour (arrondi au quart de tour le plus proche), les murs, lignes et chemins de câbles tournent exactement.</summary>
        void ReseauRadialSelection(double cx, double cy, int n, double angle)
        {
            var sources = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (sources.Count == 0 || n < 2 || n > 500 || Math.Abs(angle) < 1e-6 || Math.Abs(angle) > 360) { _etat.Text = "Réseau radial : sélectionne des objets, 2 à 500 membres, et un angle non nul (360° au plus)."; return; }
            double pasA = Math.Abs(Math.Abs(angle) - 360) < 1e-9 ? angle / n : angle / (n - 1);
            var pas = new List<Pas>(); var nouveaux = new List<string>();
            foreach (Objet src in sources) AssurerAncre(src);
            for (int k = 1; k < n; k++)
            {
                double th = pasA * k, co = Math.Cos(th * Math.PI / 180), si = Math.Sin(th * Math.PI / 180);
                Func<double, double, double[]> rot = (x, y) => new[] { Math.Round(cx + (x - cx) * co - (y - cy) * si, 4), Math.Round(cy + (x - cx) * si + (y - cy) * co, 4) };
                foreach (Objet src in sources)
                {
                    Objet c = Cloner(src); c.Id = NouvelId();
                    if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
                    SansCircuit(c);
                    var p = rot(c.X, c.Y); c.X = p[0]; c.Y = p[1];
                    if (c.EstCdc) { var q = rot(c.X2, c.Y2); c.X2 = q[0]; c.Y2 = q[1]; }
                    else if (FamilleDe(c) != null)
                    {
                        string rs; double cur = 0; if (c.Params.TryGetValue("Rotation", out rs)) cur = P(rs);
                        double nr = ((cur + th) % 360 + 360) % 360;
                        c.Params["Rotation"] = (((int)Math.Round(nr / 90.0) % 4) * 90).ToString();
                        AppliquerFamille(c);
                    }
                    else c.Rot = ((c.Rot + th) % 360 + 360) % 360;
                    _projet.Objets.Add(c);
                    pas.Add(new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) });
                    Diffuser(c); nouveaux.Add(c.Id);
                }
            }
            _selIds.Clear(); _selIds.AddRange(nouveaux);
            Historiser("Réseau radial", pas);
            FinModification(true, true);
            _etat.Text = "Réseau radial : " + nouveaux.Count + " copie(s).";
        }

        /// <summary>Échelle (RE), numérique : les extrémités des murs et lignes sélectionnés sont éloignées de l'origine du facteur donné (plan seulement, Z inchangé). Source : aide Autodesk « Scale Numerically » (facteur, puis origine ; l'aide cite murs et lignes, sans liste complète ; l'outil est indisponible si la sélection contient un élément non pris en charge). SUPPOSITIONS : seuls les murs et lignes de détail sont pris en charge, un seul objet non pris en charge refuse toute la sélection, l'épaisseur d'un mur ne change pas (dictée par son type), pas de mode graphique.</summary>
        void EchelleSelection(double ox, double oy, double f)
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (objs.Count == 0) { _etat.Text = "Échelle : sélectionne des murs ou des lignes."; return; }
            if (!(f > 0) || f > 1000) { _etat.Text = "Échelle : le facteur doit être supérieur à 0 (et au plus 1000)."; return; }
            Func<Objet, bool> pris = o => o.EstCdc && o.Params.ContainsKey("Catégorie") && (o.Params["Catégorie"] == "Murs" || o.Params["Catégorie"] == "Lignes");
            if (objs.Any(o => !pris(o))) { _etat.Text = "Échelle indisponible : la sélection contient un élément qui ne peut pas être mis à l'échelle (seuls les murs et les lignes le peuvent)."; return; }
            if (objs.Any(Epingle)) { _etat.Text = "Un des objets est épinglé."; return; }
            Modifier("Échelle", objs, o =>
            {
                o.X = Math.Round(ox + (o.X - ox) * f, 4); o.Y = Math.Round(oy + (o.Y - oy) * f, 4);
                o.X2 = Math.Round(ox + (o.X2 - ox) * f, 4); o.Y2 = Math.Round(oy + (o.Y2 - oy) * f, 4);
            }, true);
            _etat.Text = "Échelle : × " + f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " sur " + objs.Count + " objet(s).";
        }

        /// <summary>Pivoter (RO), angle numérique : les extrémités des murs, lignes et chemins sélectionnés tournent autour du centre (cx, cy), angle en degrés, positif = sens antihoraire (supposition : sens non vérifié dans Revit). Source : aide Autodesk « Rotate Elements » (centre de rotation placé par clic, angle saisi dans la barre d'options). Pas encore : option Copier, élément de famille à angle libre.</summary>
        void PivoterSelection(double cx, double cy, double deg)
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (objs.Count == 0) { _etat.Text = "Pivoter : sélectionne des murs ou des lignes."; return; }
            if (double.IsNaN(deg) || Math.Abs(deg) > 360) { _etat.Text = "Pivoter : l'angle doit être compris entre -360 et 360 degrés."; return; }
            if (objs.Any(o => !o.EstCdc)) { _etat.Text = "Pivoter indisponible : la sélection contient un élément qui ne peut pas tourner d'un angle libre (seuls les murs, lignes et chemins le peuvent)."; return; }
            if (objs.Any(Epingle)) { _etat.Text = "Un des objets est épinglé."; return; }
            double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
            Modifier("Pivoter", objs, o =>
            {
                double x = o.X - cx, y = o.Y - cy, x2 = o.X2 - cx, y2 = o.Y2 - cy;
                o.X = Math.Round(cx + x * c - y * s, 4); o.Y = Math.Round(cy + x * s + y * c, 4);
                o.X2 = Math.Round(cx + x2 * c - y2 * s, 4); o.Y2 = Math.Round(cy + x2 * s + y2 * c, 4);
            }, true);
            _etat.Text = "Pivoter : " + deg.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "° sur " + objs.Count + " objet(s).";
        }

        /// <summary>Reproduire le type (MA) : l'élément cible prend le type de l'élément source, à condition d'être de la même catégorie. Source : aide Autodesk « Match Type Properties » (même catégorie obligatoire ; seuls les paramètres de type sont copiés ; pour les murs, hauteur non contrainte et décalages aussi). SUPPOSITIONS : le type = « Famille », « Type », « Couleur », et pour les murs l'épaisseur ; la ligne de justification (instance) n'est pas copiée ; les décalages de base / sommet et contraintes de niveau n'existent pas encore dans DirectBIM ; le pied du mur reste en place quand la hauteur change.</summary>
        void ReproduireType(string srcId, string cibleId)
        {
            Objet src = Trouver(srcId), cib = Trouver(cibleId);
            if (src == null || cib == null) { _etat.Text = "Reproduire le type : clique d'abord un élément source."; return; }
            if (src.Id == cib.Id) return;
            string cs = src.Params.ContainsKey("Catégorie") ? src.Params["Catégorie"] : "", cc = cib.Params.ContainsKey("Catégorie") ? cib.Params["Catégorie"] : "";
            if (cs.Length == 0 || cs != cc) { _etat.Text = "Reproduire le type : l'élément cible doit être de la même catégorie que la source (" + (cs.Length == 0 ? "sans catégorie" : cs) + ")."; return; }
            if (Epingle(cib)) { _etat.Text = "Un des objets est épinglé."; return; }
            Modifier("Reproduire le type", new[] { cib }, o =>
            {
                foreach (string k in new[] { "Famille", "Type" }) { string v; if (src.Params.TryGetValue(k, out v)) o.Params[k] = v; }
                o.Couleur = src.Couleur;
                if (cs == "Murs" && o.EstCdc && src.EstCdc)
                {
                    double pied = o.Z - o.Hauteur / 2;
                    o.Largeur = src.Largeur; o.Hauteur = src.Hauteur; o.Z = pied + o.Hauteur / 2; o.Z2 = o.Z;
                    foreach (string k in new[] { "Épaisseur (m)", "Hauteur (m)" }) { string v; if (src.Params.TryGetValue(k, out v)) o.Params[k] = v; }
                }
                else if (!o.EstCdc && FamilleDe(o) != null) AppliquerFamille(o);
            }, true);
            _etat.Text = "Reproduire le type : « " + (cib.Params.ContainsKey("Type") ? cib.Params["Type"] : cib.Nom) + " » appliqué.";
        }

        /// <summary>Miroir (MM) : copie symétrique de la sélection par rapport à l'axe A → B, comme Revit avec « Copier » coché.</summary>
        void MiroirSelection(double ax, double ay, double bx, double by)
        {
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            var sources = _selIds.Select(Trouver).Where(o => o != null).ToList();
            if (len < 1e-6 || sources.Count == 0) { _etat.Text = "Miroir : sélectionne des objets, puis trace l'axe."; return; }
            double ux = (bx - ax) / len, uy = (by - ay) / len, theta = Math.Atan2(uy, ux) * 180 / Math.PI;
            Func<double, double, double[]> sym = (x, y) =>
            {
                double vx = x - ax, vy = y - ay, d = vx * ux + vy * uy;
                return new[] { Math.Round(ax + 2 * d * ux - vx, 4), Math.Round(ay + 2 * d * uy - vy, 4) };
            };
            var chrono = System.Diagnostics.Stopwatch.StartNew(); var pas = new List<Pas>(); var nouveaux = new List<string>();
            foreach (Objet src in sources)
            {
                AssurerAncre(src);
                Objet c = Cloner(src); c.Id = NouvelId();
                if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
                SansCircuit(c);
                var p = sym(c.X, c.Y); c.X = p[0]; c.Y = p[1];
                if (c.EstCdc) { var q = sym(c.X2, c.Y2); c.X2 = q[0]; c.Y2 = q[1]; }
                else if (Math.Abs(Math.Sin(2 * theta * Math.PI / 180)) > 0.7) { double t = c.LX; c.LX = c.LY; c.LY = t; }
                if (FamilleDe(c) != null)
                {
                    string rs; double cur = 0; if (c.Params.TryGetValue("Rotation", out rs)) cur = P(rs);
                    double nr = ((2 * theta - cur) % 360 + 360) % 360;
                    c.Params["Rotation"] = (((int)Math.Round(nr / 90.0) % 4) * 90).ToString();
                    AppliquerFamille(c);
                }
                else { c.Rot = ((2 * theta - c.Rot) % 360 + 360) % 360; c.Flip = !c.Flip; }
                _projet.Objets.Add(c);
                pas.Add(new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) });
                Diffuser(c); nouveaux.Add(c.Id);
            }
            _selIds.Clear(); _selIds.AddRange(nouveaux);
            long t1 = chrono.ElapsedMilliseconds;
            Historiser("Miroir", pas);
            long t2 = chrono.ElapsedMilliseconds;
            FinModification(true, true);
            ChronoMiroir = "copie " + t1 + " ms, historique " + (t2 - t1) + " ms, fin " + (chrono.ElapsedMilliseconds - t2) + " ms";
        }
        internal string ChronoMiroir = "";

        /// <summary>Aligner (AL) : rotation éventuelle de l'objet autour de (px, py) pour rendre sa face parallèle à la référence, puis décalage (dx, dy) face contre face.</summary>
        void AlignerObjet(string id, double angDeg, double px, double py, double dx, double dy)
        {
            Objet o = Trouver(id); if (o == null) return;
            Modifier("Aligner", new[] { o }, x =>
            {
                if (Math.Abs(angDeg) > 1e-9)
                {
                    double c = Math.Cos(angDeg * Math.PI / 180), s = Math.Sin(angDeg * Math.PI / 180);
                    Func<double, double, double[]> r = (a, b) => new[] { px + (a - px) * c - (b - py) * s, py + (a - px) * s + (b - py) * c };
                    var p = r(x.X, x.Y); x.X = p[0]; x.Y = p[1];
                    if (x.EstCdc) { var q = r(x.X2, x.Y2); x.X2 = q[0]; x.Y2 = q[1]; }
                    x.Rot = ((x.Rot + angDeg) % 360 + 360) % 360;
                }
                Translater(x, dx, dy, 0);
            }, true);
        }

        /// <summary>Décalage (OF) : copie parallèle d'un objet linéaire (mur, chemin de câbles) à la distance signée d (côté gauche de A → B si positif).</summary>
        void DecalerObjet(string id, double d)
        {
            Objet src = Trouver(id);
            if (src == null || !src.EstCdc) { _etat.Text = "Décalage : clique un mur ou un chemin de câbles."; return; }
            double dx = src.X2 - src.X, dy = src.Y2 - src.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6 || Math.Abs(d) < 1e-4) return;
            AssurerAncre(src);
            Objet c = Cloner(src); c.Id = NouvelId();
            if (string.IsNullOrEmpty(c.Source)) c.Source = src.Id;
            double nx = -dy / len * d, ny = dx / len * d;
            Translater(c, nx, ny, 0);
            _projet.Objets.Add(c);
            _selIds.Clear(); _selIds.Add(c.Id);
            Diffuser(c);
            Historiser("Décaler", new List<Pas> { new Pas { Id = c.Id, Avant = null, Apres = Cloner(c) } });
            FinModification(true, true);
        }

        /// <summary>Raccourcis clavier (venant de la fenêtre ou du moteur 3D). Retourne vrai si la touche a été utilisée.</summary>
        bool Raccourci(string touche, bool ctrl, bool maj)
        {
            string k = (touche ?? "").ToLowerInvariant();
            if (k == "delete") { Supprimer(_sel); return true; }
            if (k == "espace") { TournerSelection(); return true; }
            if (!ctrl) return false;
            switch (k)
            {
                case "z": if (maj) Refaire(); else Defaire(); return true;
                case "y": Refaire(); return true;
                case "c": Copier(); return true;
                case "v": Coller(); return true;
                case "d": Dupliquer(); return true;
                case "k": OuvrirRecherche(); return true;
                case "m": NouveauCommentaire(); return true;
            }
            return false;
        }

        // ---------- ajout d'un objet (annulable)
        void AjouterObjet(Objet o)
        {
            _projet.Objets.Add(o);
            _selIds.Clear(); _selIds.Add(o.Id);
            Diffuser(o);
            Historiser("Créer", new List<Pas> { new Pas { Id = o.Id, Avant = null, Apres = Cloner(o) } });
            FinModification(true, true);
        }
    }
}
