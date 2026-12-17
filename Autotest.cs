using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace DirectBim
{
    /// <summary>Mode de test automatique (« DirectBIM.exe --test projet.dbim dossier-de-sortie ») : ouvre un projet, ouvre un plan, sélectionne un objet, écrit un rapport et se ferme. Sert à vérifier la vraie fenêtre sur un ordinateur de test.</summary>
    public partial class Fenetre
    {
        internal Action<string> NoteTest;
        FenetreListe _fl; string _testCible = ""; double cx0, cy0;

        System.Threading.Tasks.Task<int> _tExp, _tJeu, _tSep; System.Collections.Generic.List<string> _testSepAttendu = new System.Collections.Generic.List<string>(); string _testSepDossier; System.Threading.Tasks.Task<bool> _tVue;
        public void Autotest(string dbim, string sortie, int saut = 0)
        {
            Directory.CreateDirectory(sortie);
            var rapport = new StringBuilder();
            Action<string> note = t => { rapport.AppendLine(DateTime.Now.ToString("HH:mm:ss") + "  " + t); try { File.WriteAllText(Path.Combine(sortie, "rapport.txt"), rapport.ToString()); } catch { } };
            NoteTest = note;
            Action<string> marque = n => { note("ETAPE " + n + " | " + _etat.Text.Replace("\n", " ")); try { File.WriteAllText(Path.Combine(sortie, "etape-" + n + ".txt"), n); } catch { } };
            int phase = 0; DateTime debut = DateTime.Now, depuis = DateTime.Now;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    double sec = (DateTime.Now - depuis).TotalSeconds;
                    if ((DateTime.Now - debut).TotalSeconds > 1500) { note("DELAI DEPASSE"); Fin(t); return; }
                    if (phase == 0 && _pret)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        _projet = Projet.Charger(dbim); _fichier = dbim; _sel = null; _selItem = null; _dossierSel = "";
                        note("chargement du fichier : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        CreerNiveauxAuto(); foreach (Objet oo in _projet.Objets) AssurerAncre(oo);
                        note("niveaux + ancres : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        _annuler.Clear(); _refaire.Clear(); _selIds.Clear();
                        EnvoyerGeo(); note("EnvoyerGeo (partie synchrone) : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        EnvoyerScene(); note("EnvoyerScene : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        RemplirArbre(); note("RemplirArbre : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        MajChamps(); note("MajChamps : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        Cadrer(); note("Cadrer : " + sw.ElapsedMilliseconds + " ms");
                        note("projet ouvert : " + _projet.Objets.Count + " objets, " + _projet.Items.Count(x => x.Genre == "niveau") + " niveaux, " + _projet.Items.Count(x => x.Genre == "vue") + " vues");
                        phase = saut > 0 ? saut : 1; depuis = DateTime.Now;
                    }
                    else if (phase == 1 && sec > 20) { marque("1-3D"); phase = 2; depuis = DateTime.Now; }
                    else if (phase == 2 && sec > 3)
                    {
                        Item plan = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D") == "Plan" && x.Nom.Contains("N+26.46")) ?? _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D") == "Plan");
                        if (plan != null)
                        {
                            // zone cadrée de test : 80 m × 50 m autour d'un objet de l'étage (simule l'export « Zone cadrée »)
                            Item niv = _projet.Items.FirstOrDefault(x => x.Genre == "niveau" && x.Nom == plan.Valeur("Niveau"));
                            double zc = niv == null ? 0 : P(niv.Valeur("Altitude (m)", "0")) + Decalage(niv) + P(plan.Valeur("Hauteur de coupe (m)", "3.5"));
                            Objet o1 = _projet.Objets.FirstOrDefault(o => !Parasite(o) && o.Z <= zc && o.Z >= zc - 3);
                            if (o1 != null) plan.Params["Zone cadrée (m)"] = string.Join(",", new[] { o1.X - 40, o1.Y - 25, o1.X + 40, o1.Y + 25 }.Select(d => d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
                        }
                        if (plan == null) note("AUCUN PLAN dans le projet"); else { OuvrirVue(plan); note("plan ouvert : " + plan.Nom); }
                        phase = 3; depuis = DateTime.Now;
                    }
                    else if (phase == 3 && sec > 8) { marque("2-plan"); phase = 30; depuis = DateTime.Now; }
                    else if (phase == 30 && sec > 2)
                    {
                        // curseur de coupe : on le déplace comme le ferait la souris
                        _web.CoreWebView2.ExecuteScriptAsync("var r=document.getElementById('rngCut'); r.value=3; r.dispatchEvent(new Event('input')); r.dispatchEvent(new Event('change'));");
                        phase = 31; depuis = DateTime.Now;
                    }
                    else if (phase == 31 && sec > 3)
                    {
                        marque("2b-coupe-reglee");
                        note("hauteur de coupe du plan après curseur : " + (_ongletActif == null ? "?" : _ongletActif.Valeur("Hauteur de coupe (m)")));
                        phase = 4; depuis = DateTime.Now;
                    }
                    else if (phase == 4 && sec > 2)
                    {
                        ActiverOnglet(null);
                        Objet o = _projet.Objets.FirstOrDefault(x => !Parasite(x) && x.EstCdc) ?? _projet.Objets.FirstOrDefault(x => !Parasite(x));
                        if (o != null)
                        {
                            var sw2 = System.Diagnostics.Stopwatch.StartNew();
                            Selectionner(o); note("Selectionner : " + sw2.ElapsedMilliseconds + " ms"); sw2.Restart();
                            RemplirArbre(); note("RemplirArbre après sélection : " + sw2.ElapsedMilliseconds + " ms | " + o.Nom + " (" + o.Id + ")");
                        }
                        phase = 5; depuis = DateTime.Now;
                    }
                    else if (phase == 5 && sec > 5)
                    {
                        marque("3-selection");
                        if (_sel != null) { DeplacerSelection(new[] { _sel.Id }, 1, 0, 0); note("deplacement +1 m puis annuler"); Defaire(); }
                        phase = 6; depuis = DateTime.Now;
                    }
                    else if (phase == 6 && sec > 4)
                    {
                        _test = true;
                        Objet cible = _sel ?? _projet.Objets.FirstOrDefault(x => !Parasite(x));
                        _testCible = cible == null ? "" : cible.Id;
                        if (cible != null) { Selectionner(cible); NouveauCommentaire("Vérifier le passage de câbles ici"); }
                        string cat = cible == null ? "" : Cat(cible);
                        var len = new Item { Genre = "lentille", Nom = "Catégorie seule" };
                        len.Params["Catégories visibles"] = cat;
                        _projet.Items.Add(len); AppliquerLentille(len); RemplirArbre(); OuvrirLentilles();
                        note("commentaire créé (" + _projet.Items.Count(x => x.Genre == "commentaire") + "), lentille sur « " + cat + " »");
                        if (cible != null) Focaliser(Centre(cible));
                        phase = 7; depuis = DateTime.Now;
                    }
                    else if (phase == 7 && sec > 6) { marque("4-commentaire-lentille"); phase = 8; depuis = DateTime.Now; }
                    else if (phase == 8 && sec > 3) { foreach (Window w in OwnedWindows.Cast<Window>().ToList()) w.Close(); AppliquerLentille(null); OuvrirRecherche("galerie"); phase = 9; depuis = DateTime.Now; }
                    else if (phase == 9 && sec > 4) { marque("5-recherche"); phase = 10; depuis = DateTime.Now; }
                    else if (phase == 10 && sec > 3)
                    {
                        if (_palette != null) _palette.Close();
                        Selectionner(Trouver(_testCible));
                        if (_sel != null) { ModifierParametre(_sel, "Commentaires", "vérifié"); DeplacerSelection(new[] { _sel.Id }, 0.5, 0, 0); OuvrirHistorique(); }
                        phase = 11; depuis = DateTime.Now;
                    }
                    else if (phase == 11 && sec > 4) { marque("6-historique"); phase = 12; depuis = DateTime.Now; }
                    else if (phase == 12 && sec > 3)
                    {
                        foreach (Window w in OwnedWindows.Cast<Window>().ToList()) w.Close();
                        Item liste = _projet.Items.FirstOrDefault(x => x.Genre == "liste" && x.Nom.Contains("TELECOMS")) ?? _projet.Items.FirstOrDefault(x => x.Genre == "liste");
                        if (liste != null) { _fl = new FenetreListe(_projet, liste) { Owner = this }; _fl.Show(); }
                        phase = 13; depuis = DateTime.Now;
                    }
                    else if (phase == 13 && sec > 3) { if (_fl != null) _fl.SelectionnerLigne(2); phase = 14; depuis = DateTime.Now; }
                    else if (phase == 14 && sec > 4) { marque("7-liste"); phase = 15; depuis = DateTime.Now; }
                    else if (phase == 15 && sec > 3)
                    {
                        if (_fl != null) _fl.Close();
                        Item v1 = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D") == "Plan");
                        if (v1 != null) { Selectionner(null); _selItem = v1; RangerItem(v1, "TEST/Sous-dossier"); note("rangé : " + v1.Valeur("Dossier d'arborescence")); }
                        phase = 16; depuis = DateTime.Now;
                    }
                    else if (phase == 16 && sec > 3) { marque("8-dossiers"); phase = 17; depuis = DateTime.Now; }
                    else if (phase == 17 && sec > 3)
                    {
                        Item cp = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Nom == "TEL-E-CPE-LocalCFAP-0100") ?? _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Élévation");
                        if (cp != null) { OuvrirItem(cp); note("coupe ouverte : " + cp.Nom); } else note("aucune élévation dans le projet");
                        phase = 18; depuis = DateTime.Now;
                    }
                    else if (phase == 18 && sec > 8) { _web.CoreWebView2.ExecuteScriptAsync("window.__diagSec").ContinueWith(r => note("diag coupe : " + r.Result)); marque("9-elevation"); phase = 19; depuis = DateTime.Now; }
                    else if (phase == 19 && sec > 2)
                    {
                        // coupe de contrôle bâtie sur les objets réels : elle doit montrer de la géométrie
                        var os = _projet.Objets.Where(o => !Parasite(o)).ToList();
                        var xs = os.Select(o => o.X).OrderBy(v => v).ToList(); var ys = os.Select(o => o.Y).OrderBy(v => v).ToList(); var zs = os.Select(o => o.Z).OrderBy(v => v).ToList();
                        double cx = xs[xs.Count / 2], cy = ys[ys.Count / 2], cz = zs[zs.Count / 2];
                        var tv = new Item { Genre = "vue", Nom = "Coupe contrôle" };
                        tv.Params["Type de vue"] = "Coupe";
                        tv.Params["Plan de coupe (origine ; droite ; haut ; regard ; largeur min,max ; hauteur min,max ; profondeur min,max en m)"] =
                            string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2} ; 1,0,0 ; 0,0,1 ; 0,-1,0 ; -40,40 ; -8,8 ; -6,0", cx, cy + 3, cz);
                        _projet.Items.Add(tv);
                        OuvrirItem(tv); note("coupe de contrôle");
                        phase = 20; depuis = DateTime.Now;
                    }
                    else if (phase == 20 && sec > 8) { marque("10-coupe-controle"); phase = 21; depuis = DateTime.Now; }
                    else if (phase == 21 && sec > 2)
                    {
                        Item pl = _projet.Items.FirstOrDefault(x => x.Genre == "planche" && x.Nom.StartsWith("T6-1180103") && x.Nom.Contains("48001"));
                        if (pl == null) pl = _projet.Items.FirstOrDefault(x => x.Genre == "planche" && x.Valeur("Vues placées").Length > 0);
                        FenetrePlanche.DossierTest = sortie;
                        if (pl != null) { OuvrirPlanche(pl); note("planche ouverte : " + pl.Nom + " | " + pl.Valeur("Vues placées (id|x|y|largeur|hauteur en mm)")); } else note("aucune planche avec des vues");
                        phase = 22; depuis = DateTime.Now;
                    }
                    else if (phase == 22 && (sec > 40 || (sec > 12 && File.Exists(Path.Combine(sortie, "planche-test.pdf"))))) { marque("11-planche"); note("PDF : " + (File.Exists(Path.Combine(sortie, "planche-test.pdf")) ? new FileInfo(Path.Combine(sortie, "planche-test.pdf")).Length + " octets" : "absent")); note("DXF de planche : " + (File.Exists(Path.Combine(sortie, "planche-test.dxf")) ? new FileInfo(Path.Combine(sortie, "planche-test.dxf")).Length + " octets" : "absent") + (File.Exists(Path.Combine(sortie, "dxf-erreur.txt")) ? " (erreur : voir dxf-erreur.txt)" : "")); phase = 23; depuis = DateTime.Now; }
                    else if (phase == 23 && sec > 3)
                    {
                        foreach (Window w in OwnedWindows.Cast<Window>().ToList()) w.Close();
                        FenetrePlanche.DossierTest = null;
                        var os = _projet.Objets.Where(o => !Parasite(o)).ToList();
                        var xs = os.Select(o => o.X).OrderBy(v => v).ToList(); var ys = os.Select(o => o.Y).OrderBy(v => v).ToList();
                        double cx = xs[xs.Count / 2], cy = ys[ys.Count / 2];
                        TracerCoupe(cx - 25, cy - 4, cx + 25, cy - 4, -7.5);
                        note("coupe native : " + _projet.Items.Count(x => x.Genre == "vue" && x.Nom.StartsWith("Coupe ")) + " créée(s)");
                        { var rp = Reperes(); note("repères de coupe : " + rp.Count + (rp.Count >= 1 ? " OK" : " ECHEC")); }
                        {   // masquer les repères non référencés : seuls les repères dont la vue est sur une planche restent
                            int tous = Reperes().Count; MasquerReperesNonRef = true; int ref1 = Reperes().Count; int attendu = _projet.Items.Count(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe" && PlancheDe(x) != null); MasquerReperesNonRef = false;
                            note("repères non référencés masqués : " + tous + " -> " + ref1 + " (attendu " + attendu + ")" + (ref1 == attendu && ref1 <= tous && Reperes().Count == tous ? " OK" : " ECHEC"));
                        }
                        {   // masquer aux échelles plus grossières : 1:100 par défaut ; visible à 1:100 et 1:50, masqué à 1:200 ; toutes les coupes masquées à 1:200 ; une seule réglée 1:500 -> 1 visible à 1:200
                            var cp = _projet.Items.First(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe"); string anc = cp.Valeur("Masquer aux échelles plus grossières que", "1:100");
                            cp.Params.Remove("Masquer aux échelles plus grossières que");
                            int a100 = Reperes(100).Count, a50 = Reperes(50).Count, a200 = Reperes(200).Count, tot = Reperes().Count;
                            cp.Params["Masquer aux échelles plus grossières que"] = "1:500"; int b200 = Reperes(200).Count; cp.Params["Masquer aux échelles plus grossières que"] = anc;
                            note("repères masqués selon l'échelle : 100=" + a100 + " 50=" + a50 + " 200=" + a200 + " (total " + tot + ") 200 avec 1:500=" + b200 + (a100 == tot && a50 == tot && a200 == 0 && b200 == 1 && tot >= 1 ? " OK" : " ECHEC"));
                        }
                        {   // demi-teinte remplacée par des lignes fines : gris 0,66 par défaut ; noir fin quand l'option est active ; trait normal inchangé
                            DemiEnLignesFines = false; var n0 = StyleTrait(true, 0.25); var t0 = StyleTrait(false, 0.25); DemiEnLignesFines = true; var n1 = StyleTrait(true, 0.25); var t1 = StyleTrait(false, 0.25); DemiEnLignesFines = false;
                            bool okd = n0[1] == 0.66 && n0[0] == 0.25 && n1[1] == -1 && n1[0] == 0.09 && t0[1] == -1 && t1[0] == 0.25;
                            note("demi-teinte en lignes fines : défaut gris " + n0[1] + ", option " + n1[0] + " mm noir, trait normal inchangé " + (okd ? "OK" : "ECHEC"));
                        }
                        {   // masquer les limites de cadrage : la zone de cadrage visible n'est pas tracée à l'export quand l'option est active
                            var vz = new Item { Genre = "vue", Nom = "essai cadrage" }; vz.Params["Zone cadrée (m)"] = "0,0,5,5"; vz.Params["Zone de cadrage visible"] = "Oui";
                            MasquerCadres = false; var a0 = CadreVisible(vz); MasquerCadres = true; var a1 = CadreVisible(vz); MasquerCadres = false; var a2 = CadreVisible(vz);
                            note("limites de cadrage masquées : visible " + (a0 != null) + ", option " + (a1 == null ? "masquée" : "visible") + ", retour " + (a2 != null) + (a0 != null && a1 == null && a2 != null ? " OK" : " ECHEC"));
                        }
                        {   // masquer les lignes coïncidentes : deux segments superposés ne sont tracés qu'une fois avec l'option
                            Func<bool, int> nb = mc => { var pm = new PdfMini(100, 100) { MasquerCoincidentes = mc }; pm.Ligne(10, 10, 50, 10, 0.25); pm.Ligne(50, 10, 10, 10, 0.5); pm.Ligne(10, 20, 50, 20, 0.25); pm.NouvellePage(100, 100); pm.Ligne(10, 10, 50, 10, 0.25); var t = System.Text.Encoding.Latin1.GetString(pm.Octets()); return System.Text.RegularExpressions.Regex.Matches(t, " l S").Count; };
                            int c0 = nb(false), c1 = nb(true);
                            note("lignes coïncidentes : sans option " + c0 + " traits, avec option " + c1 + (c0 == 4 && c1 == 3 ? " OK" : " ECHEC"));
                        }
                        {   // liens de vue en bleu : la zone cliquable d'un repère reçoit un cadre bleu seulement avec l'option
                            Func<bool, string> mk = bl => { var pm = new PdfMini(100, 100) { LiensBleus = bl }; pm.NomPage("A1"); pm.NouvellePage(100, 100); pm.NomPage("A2"); pm.Lien(10, 10, 5, 5, "A1"); return System.Text.Encoding.Latin1.GetString(pm.Octets()); };
                            string s0 = mk(false), s1 = mk(true);
                            bool okl = s0.Contains("/Subtype /Link") && !s0.Contains("/C [0 0 1]") && s1.Contains("/Subtype /Link") && s1.Contains("/C [0 0 1]");
                            note("liens de vue en bleu : défaut sans cadre, option cadre bleu " + (okl ? "OK" : "ECHEC"));
                        }
                        {   // plafond automatique : un plafond sur l'emprise du contour, à 2,70 m, Catégorie Plafonds, annulable
                            int n0c = _projet.Objets.Count;
                            CreerPlafondAuto(new System.Collections.Generic.List<double[]> { new[] { 150.0, 100.0 }, new[] { 155.8, 100.0 }, new[] { 155.8, 103.8 }, new[] { 150.0, 103.8 } }, 22.04, ZTravail());
                            var pf = _projet.Objets.Last(); double zt = ZTravail();
                            bool okp = _projet.Objets.Count == n0c + 1 && pf.Params["Catégorie"] == "Plafonds" && Math.Abs(pf.LX - 5.8) < 1e-6 && Math.Abs(pf.LY - 3.8) < 1e-6 && Math.Abs(pf.Z + pf.LZ - (zt + 2.7)) < 1e-6 && pf.Params["Contour"].Split(';').Length == 4;
                            Defaire(); bool oka = _projet.Objets.Count == n0c;
                            note("plafond automatique : " + Math.Round(pf.LX, 2) + " x " + Math.Round(pf.LY, 2) + " m, dessus à " + Math.Round(pf.Z + pf.LZ - zt, 2) + " m du plan de travail, annulé " + oka + (okp && oka ? " OK" : " ECHEC"));
                        }
                        {   // sol automatique : dalle de 20 cm sous le niveau sur l'emprise du contour, Catégorie Sols, annulable
                            int n0s = _projet.Objets.Count;
                            CreerPlafondAuto(new System.Collections.Generic.List<double[]> { new[] { 150.0, 100.0 }, new[] { 155.8, 100.0 }, new[] { 155.8, 103.8 }, new[] { 150.0, 103.8 } }, 22.04, ZTravail(), true);
                            var ps = _projet.Objets.Last(); double zs = ZTravail();
                            bool oks = _projet.Objets.Count == n0s + 1 && ps.Params["Catégorie"] == "Sols" && ps.Nom == "Dalle" && Math.Abs(ps.LX - 5.8) < 1e-6 && Math.Abs(ps.LY - 3.8) < 1e-6 && Math.Abs(ps.Z + ps.LZ - zs) < 1e-6 && ps.Params["Contour"].Split(';').Length == 4;
                            Defaire(); bool oksa = _projet.Objets.Count == n0s;
                            note("sol automatique : " + Math.Round(ps.LX, 2) + " x " + Math.Round(ps.LY, 2) + " m, dessus au plan de travail " + (Math.Abs(ps.Z + ps.LZ - zs) < 1e-6) + ", annulé " + oksa + (oks && oksa ? " OK" : " ECHEC"));
                        }
                        {   // retourner la coupe : A et B s'échangent, regard inversé ; deux fois = origine
                            var cv = _projet.Items.Last(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe"); string cp = cv.Params.Keys.First(k => k.StartsWith("Plan de coupe")); string av = cv.Params[cp];
                            var r0 = Reperes().Cast<object>().Select(o => (dynamic)o).First(o => o.id == cv.Id);
                            bool ok1 = RetournerCoupe(cv); var r1 = Reperes().Cast<object>().Select(o => (dynamic)o).First(o => o.id == cv.Id);
                            bool ech = Math.Abs((double)r1.ax - (double)r0.bx) < 0.01 && Math.Abs((double)r1.ay - (double)r0.by) < 0.01 && Math.Abs((double)r1.bx - (double)r0.ax) < 0.01 && Math.Abs((double)r1.by - (double)r0.ay) < 0.01;
                            bool diff = cv.Params[cp] != av; RetournerCoupe(cv);
                            note("coupe retournée : " + ok1 + ", A/B échangés " + ech + ", valeur changée " + diff + ", deux fois = origine " + (P(cv.Params[cp].Split(';')[3].Split(',')[1]) == P(av.Split(';')[3].Split(',')[1])) + (ok1 && ech && diff ? " OK" : " ECHEC"));
                        }
                        {   // décalage de coupe lointaine : remplace la profondeur du plan de coupe, vide = profondeur d'origine
                            var cv = _projet.Items.Last(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe");
                            string cp = cv.Params.Keys.First(k => k.StartsWith("Plan de coupe"));
                            dynamic s0 = LireCoupe(cv.Params[cp], ""), s1 = LireCoupe(cv.Params[cp], "2,5"), s2 = LireCoupe(cv.Params[cp], "abc");
                            bool okd = Math.Abs((double)s0.p[0] + 15) < 0.01 && Math.Abs((double)s1.p[0] + 2.5) < 0.01 && Math.Abs((double)s2.p[0] + 15) < 0.01;
                            dynamic s3 = LireCoupe(cv.Params[cp], "2,5", "Ne pas couper"), s4 = LireCoupe(cv.Params[cp], "", "Couper sans ligne");
                            okd = okd && (double)s3.p[0] <= -15 && (double)s3.p[1] == 0 && Math.Abs((double)s4.p[0] + 15) < 0.01;
                            note("découpage lointain : « Ne pas couper » → " + s3.p[0] + " (≥ 15 m), « Couper sans ligne » → " + s4.p[0] + (okd ? " OK" : " ECHEC"));
                            dynamic s5 = LireCoupe(cv.Params[cp], "", "Couper avec ligne");
                            bool okl = (bool)s5.l && !(bool)s4.l && !(bool)s3.l && Math.Abs((double)s5.p[0] + 15) < 0.01;
                            note("découpage lointain : « Couper avec ligne » → trace " + s5.l + ", sans ligne → " + s4.l + (okl ? " OK" : " ECHEC"));
                            note("décalage de coupe lointaine : défaut " + s0.p[0] + ", 2,5 → " + s1.p[0] + ", texte invalide → " + s2.p[0] + (okd ? " OK" : " ECHEC"));
                        }
                        {   // niveaux dans les coupes : un par niveau du projet avec altitude, vide si « Afficher les niveaux » vaut Non
                            var cv = _projet.Items.Last(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe");
                            int nn = _projet.Items.Count(x => x.Genre == "niveau");
                            string av = cv.Valeur("Afficher les niveaux", "Oui");
                            int n1 = NiveauxCoupe(cv).Length; cv.Params["Afficher les niveaux"] = "Non"; int n0 = NiveauxCoupe(cv).Length; cv.Params["Afficher les niveaux"] = av;
                            note("niveaux dans la coupe : " + n1 + " sur " + nn + " niveau(x), « Non » → " + n0 + (nn > 0 && n1 == nn && n0 == 0 ? " OK" : " ECHEC"));
                        }
                        {   // afficher le modèle : « Ne pas afficher » masque tous les objets de la vue ouverte, « Normal » rien
                            var cv = _projet.Items.Last(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe");
                            var ancien = _ongletActif; var osm = _projet.Objets.Where(o => !Parasite(o)).Take(50).ToList();
                            _ongletActif = cv; cv.Params["Afficher le modèle"] = "Ne pas afficher"; int vm = osm.Count(FiltreVisibilite());
                            cv.Params["Afficher le modèle"] = "Normal"; int vn = osm.Count(FiltreVisibilite()); cv.Params.Remove("Afficher le modèle"); _ongletActif = ancien;
                            note("afficher le modèle : « Ne pas afficher » → " + vm + " objet(s) visible(s), « Normal » → " + vn + " sur " + osm.Count + (osm.Count > 0 && vm == 0 && vn == osm.Count ? " OK" : " ECHEC"));
                        }
                        phase = 24; depuis = DateTime.Now;
                    }
                    else if (phase == 24 && sec > 8) { marque("12-coupe-native"); phase = 25; depuis = DateTime.Now; }
                    else if (phase == 25 && sec > 2)
                    {
                        ActiverOnglet(null);
                        ChoisirOutil("mur");
                        var os = _projet.Objets.Where(o => !Parasite(o)).ToList();
                        double cx = os.Select(o => o.X).OrderBy(v => v).ElementAt(os.Count / 2) + 3, cy = os.Select(o => o.Y).OrderBy(v => v).ElementAt(os.Count / 2) + 3, z = -7.5;
                        int avant = _projet.Objets.Count;
                        Tracer("dalle", cx, cy, cx + 8, cy + 6, z);
                        Tracer("dalle", cx + 9, cy, cx + 14, cy + 4, -6.2);
                        Tracer("mur", cx, cy, cx + 8, cy, z); Tracer("mur", cx + 8, cy, cx + 8, cy + 6, z); Tracer("mur", cx + 8, cy + 6, cx, cy + 6, z); Tracer("mur", cx, cy + 6, cx, cy, z);
                        var dernier = _projet.Objets.Last();
                        SelectionnerEtCadrer(dernier);
                        note("modélisation native : " + (_projet.Objets.Count - avant) + " objets créés");
                        phase = 26; depuis = DateTime.Now;
                    }
                    else if (phase == 26 && sec > 8) { marque("13-modelisation"); phase = 27; depuis = DateTime.Now; }
                    else if (phase == 27 && sec > 2)
                    {
                        Item lv = _projet.Items.First(x => x.Genre == "niveau" && x.Nom.Contains("26.46"));
                        var pv = new Item { Genre = "vue", Nom = "Plan contrôle" };
                        pv.Params["Type de vue"] = "Plan"; pv.Params["Niveau"] = lv.Nom; pv.Params["Hauteur de coupe (m)"] = "1.2"; pv.Params["Profondeur de vue (m)"] = "4.5"; pv.Params["Style d'affichage"] = "Lignes cachées";
                        { var os2 = _projet.Objets.Where(o => !Parasite(o)).ToList(); double rx = os2.Select(o => o.X).OrderBy(v => v).ElementAt(os2.Count / 2) + 3, ry = os2.Select(o => o.Y).OrderBy(v => v).ElementAt(os2.Count / 2) + 3;
                          pv.Params["Zone cadrée (m)"] = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2},{3}", rx - 3, ry - 3, rx + 16, ry + 9); }
                        _projet.Items.Add(pv); OuvrirItem(pv); note("plan ouvert : " + pv.Nom);
                        phase = 40; depuis = DateTime.Now;
                    }
                    else if (phase == 40 && sec > 6)
                    {
                        _web.CoreWebView2.ExecuteScriptAsync("var r=document.getElementById('rngCut'); r.value=1.2; r.dispatchEvent(new Event('input'));");
                        { var os3 = _projet.Objets.Where(o => !Parasite(o)).ToList(); cx0 = os3.Select(o => o.X).OrderBy(v => v).ElementAt(os3.Count / 2) + 3; cy0 = os3.Select(o => o.Y).OrderBy(v => v).ElementAt(os3.Count / 2) + 3; }
                        phase = 41; depuis = DateTime.Now;
                    }
                    else if (phase == 41 && sec > 5) { marque("14-plan-2d"); phase = 42; depuis = DateTime.Now; }
                    else if (phase == 42 && sec > 2)
                    {
                        CreerFamillesAuto(); foreach (Item fm in _projet.Items.Where(x => x.Genre == "famille").ToList()) PlacerFamille(fm.Id, cx0 + 2 + 1.2 * _projet.Items.Where(x => x.Genre == "famille").ToList().IndexOf(fm), cy0 + 1, -7.5, _projet.Items.Where(x => x.Genre == "famille").ToList().IndexOf(fm) % 2 * 90);
                        Tracer("cote", cx0, cy0, cx0 + 8, cy0, 0); Tracer("cote", cx0 + 8, cy0, cx0 + 8, cy0 + 6, 0); Tracer("texte", cx0 + 1, cy0 + 3, 0, 0, 0, "Local technique");
                        note("annotations : " + _projet.Items.Count(x => x.Genre == "annotation") + " créées");
                        phase = 43; depuis = DateTime.Now;
                    }
                    else if (phase == 43 && sec > 6) { marque("15-annotations"); phase = 55; depuis = DateTime.Now; }
                    else if (phase == 44 && sec > 2)
                    {
                        try { File.Copy(Path.Combine(sortie, "planche-test.pdf"), Path.Combine(sortie, "planche-importee.pdf"), true); } catch { }
                        Item pvc = _projet.Items.First(x => x.Genre == "vue" && x.Nom == "Plan contrôle");
                        var pn = new Item { Genre = "planche", Nom = "Planche vecteur" };
                        pn.Params["Format"] = "A3";
                        Item cpl = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue") == "Coupe" && x.Nom.StartsWith("Coupe ") && x.Params.Keys.Any(k => k.StartsWith("Plan de coupe")));
                        pn.Params["Vues placées (id|x|y|largeur|hauteur en mm)"] = pvc.Id + "|210|110|380|200" + (cpl != null ? ";" + cpl.Id + "|210|255|380|60" : "");
                        _projet.Items.Add(pn);
                        FenetrePlanche.DossierTest = sortie; OuvrirPlanche(pn); note("planche vecteur ouverte");
                        phase = 45; depuis = DateTime.Now;
                    }
                    else if (phase == 45 && (sec > 40 || (sec > 8 && File.Exists(Path.Combine(sortie, "planche-test.pdf")) && File.GetLastWriteTime(Path.Combine(sortie, "planche-test.pdf")) > depuis))) { marque("16-planche-vecteur"); note("coupe vectorielle sur planche : " + FenetrePlanche.BilanVecteurs + " (2 attendues avec une coupe native)"); note("PDF vecteur : " + (File.Exists(Path.Combine(sortie, "planche-test.pdf")) ? new FileInfo(Path.Combine(sortie, "planche-test.pdf")).Length + " octets" : "absent")); phase = 46; depuis = DateTime.Now; }
                    else if (phase == 46 && sec > 3)
                    {
                        foreach (Window w in OwnedWindows.Cast<Window>().ToList()) w.Close();
                        FenetrePlanche.DossierTest = null;
                        Objet fm = _projet.Objets.LastOrDefault(o => FamilleDe(o) != null);
                        if (fm != null)
                        {
                            _selIds.Clear(); _selIds.Add(fm.Id);
                            double lx0 = fm.LX, ly0 = fm.LY, xx0 = fm.X;
                            Raccourci("espace", false, false);
                            DeplacerSelection(new[] { fm.Id }, 0.05, 0, 0);
                            note("espace + flèche : " + lx0 + "x" + ly0 + " -> " + fm.LX + "x" + fm.LY + ", déplacé de " + Math.Round(fm.X - xx0, 3) + " m, rotation " + fm.Params["Rotation"]);
                        }
                        var ln = new Item { Genre = "liste", Nom = "Nomenclature contrôle" };
                        ln.Params["Source"] = "Tous"; ln.Params["Catégorie Revit"] = "Équipements électriques"; ln.Params["Colonnes"] = "Famille,Catégorie,L,H,P"; ln.Params["Regrouper par"] = "Famille";
                        _projet.Items.Add(ln); _fl = new FenetreListe(_projet, ln) { Owner = this }; _fl.Show(); _fl.Activate(); note("nomenclature ouverte");
                        phase = 47; depuis = DateTime.Now;
                    }
                    else if (phase == 47 && sec > 4) { note("nomenclature : " + _fl.Resume); marque("17-nomenclature"); phase = 48; depuis = DateTime.Now; }
                    else if (phase == 48 && sec > 2) { foreach (Window w in OwnedWindows.Cast<Window>().ToList()) w.Close(); FenetrePlanche.DossierTest = null; var dp = Path.Combine(sortie, "planches"); _tExp = ExporterToutesPlanches(dp); phase = 58; depuis = DateTime.Now; }
                    else if (phase == 58 && (_tExp.IsCompleted || sec > 300))
                    {
                        var dp = Path.Combine(sortie, "planches"); var fs = Directory.Exists(dp) ? Directory.GetFiles(dp, "*.pdf") : new string[0];
                        var pr = fs.FirstOrDefault(f => Path.GetFileName(f).Contains("Test r"));
                        if (pr != null) { string txt = File.ReadAllText(pr, Encoding.Latin1); note("PDF du tableau de révisions : titre " + txt.Contains("R\u00e9visions") + " (True), description 1 " + txt.Contains("Modification de l'implantation") + " (True), description 2 " + txt.Contains("Ajout des prises") + " (True)"); }
                        else note("PDF du tableau de révisions : ECHEC fichier absent");
                        note("export de toutes les planches : " + (_tExp.IsCompleted ? _tExp.Result : -1) + " fichier(s) (planches du projet : " + _projet.Items.Count(i => i.Genre == "planche") + "), tailles " + string.Join("/", fs.Select(f => new FileInfo(f).Length)));
                        { var pp = new Item { Genre = "planche", Nom = "Planche portrait" }; pp.Params["Format"] = "A4"; pp.Params["Orientation"] = "Portrait"; pp.Params["Numéro"] = "Z99"; _projet.Items.Add(pp); double[] fp = FormatPlanche(pp); note("planche portrait A4 : " + fp[0] + " x " + fp[1] + " mm (attendu 210 x 297) " + (fp[0] == 210 && fp[1] == 297 ? "OK" : "ECHEC")); }
                        { var vt = new Item { Genre = "vue", Nom = "Vue titre" }; var ptt = new Item { Genre = "planche", Nom = "P" }; bool a1 = FenetrePlanche.TitreVisible(vt, 1); vt.Params["Afficher le titre"] = "Si plusieurs vues"; bool a2 = FenetrePlanche.TitreVisible(vt, 1), a3 = FenetrePlanche.TitreVisible(vt, 2); vt.Params["Afficher le titre"] = "Non"; bool a4 = FenetrePlanche.TitreVisible(vt, 3); note("titre de vue : Oui/si plusieurs(1)/si plusieurs(2)/Non = " + a1 + "," + a2 + "," + a3 + "," + a4 + " (attendu True,False,True,False) " + (a1 && !a2 && a3 && !a4 ? "OK" : "ECHEC")); }
                        { var vb = new Item { Genre = "vue", Nom = "Vue boîte" }; object b0 = BoiteCoupe(vb); vb.Params["Boîte de coupe"] = "Oui"; object b1 = BoiteCoupe(vb); vb.Params["Limites de la boîte (m)"] = "0,0,0,4,5,3"; var b2 = BoiteCoupe(vb) as double[]; vb.Params["Limites de la boîte (m)"] = "4,0,0,0,5,3"; object b3 = BoiteCoupe(vb); note("boîte de coupe : " + (b0 == null) + " " + b1 + " " + (b2 != null && b2[3] == 4 && b2[5] == 3) + " " + b3 + " (True auto True auto) " + ((b0 == null) && (b1 as string) == "auto" && b2 != null && b2[3] == 4 && (b3 as string) == "auto" ? "OK" : "ECHEC")); }
                        { var pc = new Item { Genre = "planche", Nom = "Couleur" }; int m0 = FenetrePlanche.ModeCouleur(pc); pc.Params["Couleur à l'impression"] = "Niveaux de gris"; int m1 = FenetrePlanche.ModeCouleur(pc); pc.Params["Couleur à l'impression"] = "Lignes noires"; int m2 = FenetrePlanche.ModeCouleur(pc);
                          Func<int, string> pdfc = m => { var pm = new PdfMini(100, 100) { Couleur = m }; pm.PolygoneCouleur(new System.Collections.Generic.List<double[]> { new[] { 0.0, 0 }, new[] { 10.0, 0 }, new[] { 0.0, 10 } }, 1, 0, 0); pm.Image(new byte[] { 1, 2, 3 }, 1, 1, 0, 0, 5, 5, m != 0); return System.Text.Encoding.GetEncoding("iso-8859-1").GetString(pm.Octets()); };
                          string c0 = pdfc(0), c1 = pdfc(1), c2 = pdfc(2);
                          bool okc = m0 == 0 && m1 == 1 && m2 == 2 && c0.Contains("1 0 0 rg") && c0.Contains("DeviceRGB") && c1.Contains("0.299 0.299 0.299 rg") && !c1.Contains("DeviceRGB") && c1.Contains("DeviceGray") && c2.Contains("0.299 0.299 0.299 rg") && c2.Contains("DeviceGray");
                          note("couleur à l'impression : modes " + m0 + m1 + m2 + " (012), rouge en gris 0.299 : " + c1.Contains("0.299 0.299 0.299 rg") + ", image DeviceGray : " + c1.Contains("DeviceGray") + " " + (okc ? "OK" : "ECHEC")); }
                        { var pn = new Item { Genre = "planche", Nom = "Plan RDC" }; string n0 = NomFichierPlanche(pn); pn.Params["Numéro"] = "E-01"; pn.Params["Indice"] = "B"; string n1 = NomFichierPlanche(pn); pn.Params["Nom du fichier PDF"] = "<Numéro>_<Nom>_ind<Indice>/x"; string n2 = NomFichierPlanche(pn); pn.Params["Nom du fichier PDF"] = "<Date>"; string n3 = NomFichierPlanche(pn);
                          note("nom de fichier PDF : « " + n0 + " » / « " + n1 + " » / « " + n2 + " » / « " + n3 + " » " + (n0 == "Plan RDC" && n1 == "E-01-Plan RDC" && n2 == "E-01_Plan RDC_indB-x" && n3 == "planche" ? "OK" : "ECHEC")); }
                        {   // jeux de planches enregistrés : ordre du texte, numéro avant nom, entrées inconnues et doublons ignorés, planches hors jeu exclues
                            var its = new System.Collections.Generic.List<Item> { new Item { Genre = "planche", Nom = "Plan RDC" }, new Item { Genre = "planche", Nom = "Schéma" }, new Item { Genre = "planche", Nom = "Coupes" } };
                            its[0].Params["Numéro"] = "E-01"; its[1].Params["Numéro"] = "E-02";
                            var jt = new Item { Genre = GenreJeu, Nom = "Jeu test" }; jt.Params["Planches"] = "Coupes ; e-01;inconnue;E-01; ";
                            var pj = PlanchesDuJeu(its, jt); jt.Params["Planches"] = "";
                            bool okj = pj.Count == 2 && pj[0].Nom == "Coupes" && pj[1].Nom == "Plan RDC" && PlanchesDuJeu(its, jt).Count == 0;
                            note("jeux de planches : " + string.Join(" > ", pj.Select(x => x.Nom)) + ", jeu vide " + PlanchesDuJeu(its, jt).Count + " " + (okj ? "OK" : "ECHEC"));
                        }
                        _tJeu = ExporterJeuPdf(Path.Combine(sortie, "jeu-planches.pdf")); phase = 59; depuis = DateTime.Now;
                    }
                    else if (phase == 59 && (_tJeu.IsCompleted || sec > 120))
                    {
                        string fj = Path.Combine(sortie, "jeu-planches.pdf"); string tj = File.Exists(fj) ? File.ReadAllText(fj, Encoding.Latin1) : "";
                        int pj = System.Text.RegularExpressions.Regex.Matches(tj, "/Type /Page /Parent").Count, kj = System.Text.RegularExpressions.Regex.Match(tj, "/Kids \\[([^\\]]*)\\]").Groups[1].Value.Split(new[] { 'R' }, StringSplitOptions.RemoveEmptyEntries).Length;
                        note("jeu de planches en un seul PDF : " + (_tJeu.IsCompleted ? _tJeu.Result : -1) + " page(s) demandée(s), " + pj + " page(s) écrite(s), " + kj + " dans l'arbre des pages, " + (File.Exists(fj) ? new FileInfo(fj).Length : 0) + " octets, en-tête " + tj.StartsWith("%PDF-1.4") + ", fin " + tj.TrimEnd().EndsWith("%%EOF") + " (planches du projet : " + _projet.Items.Count(i => i.Genre == "planche") + ")");
                        note("liens du PDF du jeu de planches : " + System.Text.RegularExpressions.Regex.Matches(tj, "/Subtype /Link").Count + " zone(s) cliquable(s) (têtes de coupe sur une planche citée)");
                        {   // PdfMini : un lien vers une page nommée est écrit, un lien vers une page inconnue est ignoré
                            var lp = new PdfMini(100, 100); lp.NomPage("A1"); lp.Lien(10, 10, 5, 5, "B2"); lp.Lien(20, 20, 5, 5, "ZZ"); lp.NouvellePage(100, 100); lp.NomPage("B2");
                            string tl = Encoding.Latin1.GetString(lp.Octets()); int nl = System.Text.RegularExpressions.Regex.Matches(tl, "/Subtype /Link").Count;
                            note("lien PDF vers une page nommée : " + nl + " zone(s) écrite(s) (attendu 1), /Annots " + tl.Contains("/Annots [") + " (True) " + (nl == 1 && tl.Contains("/Annots [") ? "OK" : "ECHEC"));
                        }
                        note("signets du jeu de planches : " + System.Text.RegularExpressions.Regex.Matches(tj, "/Title <FEFF").Count + " signet(s) pour " + pj + " page(s) (égaux), plan du document " + tj.Contains("/Outlines"));
                        Item vp = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue") != "3D") ?? _projet.Items.FirstOrDefault(i => i.Genre == "vue");
                        _tVue = vp == null ? System.Threading.Tasks.Task.FromResult(false) : ExporterVuePdf(vp, Path.Combine(sortie, "vue-seule.pdf"), "A4", "Portrait"); phase = 60; depuis = DateTime.Now;
                    }
                    else if (phase == 60 && (_tVue.IsCompleted || sec > 120))
                    {
                        string fv = Path.Combine(sortie, "vue-seule.pdf"); string tv = File.Exists(fv) ? File.ReadAllText(fv, Encoding.Latin1) : "";
                        note("export d'une vue seule : " + (_tVue.IsCompleted ? _tVue.Result : false) + " (True), " + System.Text.RegularExpressions.Regex.Matches(tv, "/Type /Page /Parent").Count + " page(s) (1), cartouche absent " + !tv.Contains("Num\u00e9ro :") + " (True), " + (File.Exists(fv) ? new FileInfo(fv).Length : 0) + " octets, fin " + tv.TrimEnd().EndsWith("%%EOF") + " (True)");
                        { var mb = System.Text.RegularExpressions.Regex.Match(tv, @"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]"); bool pt = mb.Success && Math.Abs(P(mb.Groups[1].Value) - 210 * 72 / 25.4) < 1 && Math.Abs(P(mb.Groups[2].Value) - 297 * 72 / 25.4) < 1;
                          note("vue seule en A4 portrait : page " + (mb.Success ? mb.Groups[1].Value + " x " + mb.Groups[2].Value : "introuvable") + " pt (595 x 842) " + (pt ? "OK" : "ECHEC")); }
                        {   // jeu « Combiner en un seul PDF » = Non : un PDF par planche du jeu, noms d'après « Nom du fichier PDF », options du jeu appliquées
                            var js = new Item { Genre = GenreJeu, Nom = "Jeu séparé" }; js.Params["Combiner en un seul PDF"] = "Non";
                            var ps = _projet.Items.Where(i => i.Genre == "planche").Take(2).ToList(); js.Params["Planches"] = string.Join(" ; ", ps.Select(x => x.Valeur("Numéro", "").Length > 0 ? x.Valeur("Numéro") : x.Nom));
                            _testSepAttendu = ps.Select(x => NomFichierPlanche(x) + ".pdf").ToList(); _testSepDossier = Path.Combine(sortie, "jeu-separe");
                            note("jeu en fichiers séparés : option " + JeuEnFichiersSepares(js) + " (True), par défaut " + JeuEnFichiersSepares(new Item { Genre = GenreJeu }) + " (False)");
                            _tSep = ExporterToutesPlanches(_testSepDossier, js);
                        }
                        phase = 61; depuis = DateTime.Now;
                    }
                    else if (phase == 61 && (_tSep.IsCompleted || sec > 120))
                    {
                        var fsep = Directory.Exists(_testSepDossier) ? Directory.GetFiles(_testSepDossier, "*.pdf").Select(Path.GetFileName).OrderBy(x => x).ToList() : new System.Collections.Generic.List<string>();
                        bool oks = _testSepAttendu.Count > 0 && fsep.SequenceEqual(_testSepAttendu.OrderBy(x => x)) && fsep.All(x => new FileInfo(Path.Combine(_testSepDossier, x)).Length > 500);
                        note("jeu en fichiers séparés : " + (_tSep.IsCompleted ? _tSep.Result : -1) + " fichier(s) (" + _testSepAttendu.Count + "), " + string.Join(" / ", fsep) + " " + (oks ? "OK" : "ECHEC"));
                        note("FIN OK"); Fin(t);
                    }
                    else if (phase == 55 && sec > 1) { Envoyer("{\"t\":\"outil\",\"k\":\"\"}"); phase = 56; depuis = DateTime.Now; }
                    else if (phase == 56 && sec > 2)
                    {
                        Objet fz = _projet.Objets.LastOrDefault(o => FamilleDe(o) != null);
                        _testCible = fz == null ? "" : fz.Id;
                        if (fz != null) _web.CoreWebView2.ExecuteScriptAsync("window.__sim('" + fz.Id + "')");
                        phase = 50; depuis = DateTime.Now;
                    }
                    else if (phase == 50 && sec > 4)
                    {
                        note("objets : " + _projet.Objets.Count + " ; derniers : " + string.Join(" / ", _projet.Objets.Skip(Math.Max(0, _projet.Objets.Count - 3)).Select(o => o.Nom + " " + o.Type + " (" + Math.Round(o.X, 2) + "," + Math.Round(o.Y, 2) + ")->(" + Math.Round(o.X2, 2) + "," + Math.Round(o.Y2, 2) + ") z" + Math.Round(o.Z, 2))));
                        marque("18-selection-deplacement");
                        Objet fz = _projet.Objets.FirstOrDefault(o => o.Id == _testCible);
                        if (fz != null) ChoisirOutil("fam:" + fz.Bloc);
                        phase = 51; depuis = DateTime.Now;
                    }
                    else if (phase == 51 && sec > 2) { _web.CoreWebView2.ExecuteScriptAsync("window.__simFantome()"); phase = 52; depuis = DateTime.Now; }
                    else if (phase == 52 && sec > 3) { marque("19-pose-fantome"); Envoyer("{\"t\":\"outil\",\"k\":\"\"}"); phase = 53; depuis = DateTime.Now; }
                    else if (phase == 53 && sec > 1) { phase = 57; depuis = DateTime.Now; }
                    else if (phase == 57 && sec > 1)
                    {
                        Objet f2 = _projet.Objets.FirstOrDefault(o => o.Id == _testCible);
                        if (f2 != null)
                        {
                            var sw = System.Diagnostics.Stopwatch.StartNew(); long t1, t2, t3, t4, t5, t6;
                            _selIds.Clear(); _selIds.Add(f2.Id); ApresSelection(); t1 = sw.ElapsedMilliseconds; sw.Restart();
                            DeplacerSelection(new[] { f2.Id }, 0.01, 0, 0); t2 = sw.ElapsedMilliseconds; sw.Restart();
                            RemplirArbre(); t3 = sw.ElapsedMilliseconds; sw.Restart();
                            EnvoyerScene(); t4 = sw.ElapsedMilliseconds; sw.Restart();
                            EnvoyerCorrectif(); t5 = sw.ElapsedMilliseconds; sw.Restart();
                            string js = System.Text.Json.JsonSerializer.Serialize(_projet.Objets.Select(Brut).ToList()); t6 = sw.ElapsedMilliseconds;
                            note("temps (ms) : sélection " + t1 + " ; déplacer (léger) " + t2 + " ; arbre " + t3 + " ; scène entière " + t4 + " ; correctif " + t5 + " ; JSON " + t6 + " (" + js.Length / 1024 + " ko)");
                        }
                        try
                        {
                            var sw2 = System.Diagnostics.Stopwatch.StartNew();
                            Tracer("mur", 20, 20, 24, 20, ZTravail()); long m1 = sw2.ElapsedMilliseconds; sw2.Restart();
                            Tracer("cercle", 30, 30, 31, 30, ZTravail()); note("cercle : " + _projet.Objets.Count(o => o.Nom == "Ligne") + " lignes au total"); SelectionnerSimilaires(); note("similaires : " + _selIds.Count);
                            Tracer("mur", 40, 40, 44, 40, ZTravail()); var mA = _projet.Objets.Last(); Tracer("mur", 46, 36, 46, 39, ZTravail()); var mB = _projet.Objets.Last();
                            CoinObjets(mA.Id, 41, 40, mB.Id, 46, 38);
                            note("coin : mur A fin (" + mA.X2 + ";" + mA.Y2 + ") attendu (46;40), mur B début (" + mB.X + ";" + mB.Y + ") fin (" + mB.X2 + ";" + mB.Y2 + ") attendu (46;36)->(46;40)");
                            int nAvant = _projet.Objets.Count; FractionnerObjet(mA.Id, 43, 40); note("fractionner : +" + (_projet.Objets.Count - nAvant) + " objet, mur A fin x=" + mA.X2 + " (attendu 43)");
                            Tracer("mur", 70, 70, 74, 70, ZTravail()); var mG = _projet.Objets.Last(); int nG = _projet.Objets.Count; FractionnerObjet(mG.Id, 72, 70, 0.05);
                            var mG2 = _projet.Objets.Last(); note("fractionner avec espace : +" + (_projet.Objets.Count - nG) + " objet, mur A fin x=" + mG.X2 + " (attendu 71,975), mur B début x=" + mG2.X + " (attendu 72,025)");
                            int nG3 = _projet.Objets.Count; FractionnerObjet(mG.Id, 70.5, 70, 0.4); note("fractionner avec espace refusé hors 1,6-304,8 mm : +" + (_projet.Objets.Count - nG3) + " objet (attendu 0)");
                            _selIds.Clear(); _selIds.Add(mB.Id); int nR = _projet.Objets.Count; ReseauSelection(2, 0, 4); note("réseau : +" + (_projet.Objets.Count - nR) + " copies (attendu 3)");
                            { Tracer("mur", 90, 50, 92, 50, ZTravail()); var mR = _projet.Objets.Last(); _selIds.Clear(); _selIds.Add(mR.Id); int nRR = _projet.Objets.Count; ReseauRadialSelection(90, 50, 5, 90);
                              var rr = _projet.Objets.Skip(nRR).ToList(); var dern = rr.Count > 0 ? rr.Last() : null;
                              note("réseau radial : +" + rr.Count + " copies (attendu 4), dernier mur (" + (dern == null ? "?" : dern.X + ";" + dern.Y + ")->(" + dern.X2 + ";" + dern.Y2) + ") attendu (90;50)->(90;52)");
                              _selIds.Clear(); _selIds.Add(mR.Id); int nR3 = _projet.Objets.Count; ReseauRadialSelection(90, 50, 4, 360); var r3 = _projet.Objets.Skip(nR3).ToList();
                              note("réseau radial 360° : +" + r3.Count + " copies (attendu 3), 2e copie (" + (r3.Count > 1 ? r3[1].X + ";" + r3[1].Y + ")->(" + r3[1].X2 + ";" + r3[1].Y2 : "?") + ") attendu (90;50)->(88;50)"); }
                            Tracer("mur", 60, 60, 62, 60, ZTravail()); var mE = _projet.Objets.Last(); _selIds.Clear(); _selIds.Add(mE.Id); EchelleSelection(60, 60, 2);
                            note("échelle : mur (60;60)->(62;60) ×2 depuis (60;60) = (" + mE.X2 + ";" + mE.Y2 + ") attendu (64;60)");
                            Tracer("mur", 60, 70, 62, 70, ZTravail()); var mP = _projet.Objets.Last(); _selIds.Clear(); _selIds.Add(mP.Id); PivoterSelection(60, 70, 90);
                            note("pivoter : mur (60;70)->(62;70) de 90° autour de (60;70) = (" + mP.X2 + ";" + mP.Y2 + ") attendu (60;72)");
                            PivoterSelection(60, 70, 400); note("pivoter : angle hors limites refusé : " + (_etat.Text.StartsWith("Pivoter : l'angle")));
                            _selIds.Clear(); _selIds.Add(_projet.Objets.First(o => !o.EstCdc).Id); PivoterSelection(0, 0, 90); note("pivoter : objet non pris en charge refusé : " + (_etat.Text.StartsWith("Pivoter indisponible")));
                            {   // poutre : deux clics, section, décalages, justification Z, IFC (IfcBeam, axe incliné)
                                _poutreB = 0.2; _poutreH = 0.4; _poutreJust = "Haut"; double zb = ZTravail(); int np0 = _projet.Objets.Count;
                                Tracer("poutre", 130, 60, 136, 60, zb); var pb = _projet.Objets.Last();
                                string nvb = pb.Params.ContainsKey("Niveau") ? pb.Params["Niveau"] : ""; double d00 = Math.Round(zb - AltitudeNiveauDecalee(nvb), 4);
                                Func<double, double, bool> pres = (a, b) => Math.Abs(a - b) < 1e-3;
                                note("poutre : créée = " + (_projet.Objets.Count == np0 + 1 && EstPoutre(pb)) + ", section 0,2 x 0,4 = " + (pb.Largeur == 0.2 && pb.Hauteur == 0.4) + ", axe sous la ligne de référence de 0,2 (Haut) = " + pres(zb - pb.Z, 0.2) + ", décalage de départ = " + DecalagePoutre(pb, true) + " (attendu " + d00 + "), type = " + pb.Params["Type"]);
                                FixerDecalagePoutre(pb, false, d00 + 0.5); note("poutre : décalage de fin +0,5 = " + pres(DecalagePoutre(pb, false), d00 + 0.5) + ", départ inchangé = " + pres(DecalagePoutre(pb, true), d00));
                                FixerJustificationPoutre(pb, "Bas"); note("poutre : justification Bas, décalages conservés = " + (pres(DecalagePoutre(pb, true), d00) && pres(DecalagePoutre(pb, false), d00 + 0.5)) + ", axe de départ au-dessus de la ligne de 0,2 = " + pres(pb.Z - zb, 0.2));
                                FixerHauteurPoutre(pb, 0.6); note("poutre : hauteur 0,6, décalage de départ conservé = " + pres(DecalagePoutre(pb, true), d00) + ", type = " + pb.Params["Type"] + " (attendu Poutre 200 x 600)");
                                FixerJustificationPoutre(pb, "Milieu"); note("poutre : justification inconnue refusée = " + (JustPoutre(pb) == "Bas"));
                                var mpb = new Projet { Nom = "ifc-poutre" }; mpb.Objets.Add(Cloner(pb)); var ifcB = Ifc.Exporter(mpb, "poutre");
                                note("ifc poutre : IFCBEAM BEAM = " + System.Text.RegularExpressions.Regex.Matches(ifcB, "IFCBEAM\\([^\\n]*\\.BEAM\\.").Count + " (attendu 1), axe incliné (composante Z non nulle) = " + System.Text.RegularExpressions.Regex.IsMatch(ifcB, "IFCDIRECTION\\(\\(0\\.99\\d*,0\\.,0\\.0\\d+\\)\\)"));
                                note("ifc quantités poutre : Qto_BeamBaseQuantities " + System.Text.RegularExpressions.Regex.Matches(ifcB, "Qto_BeamBaseQuantities").Count + " (attendu 1), Length/CrossSectionArea/OuterSurfaceArea/GrossSurfaceArea/GrossVolume/NetVolume présents : " + new[] { "'Length'", "'CrossSectionArea'", "'OuterSurfaceArea'", "'GrossSurfaceArea'", "'GrossVolume'", "'NetVolume'" }.Count(k => ifcB.Contains(k)) + "/6");
                                { var pcb = System.Text.RegularExpressions.Regex.Matches(ifcB, "Pset_BeamCommon").Count; note("ifc poutre : Pset_BeamCommon " + pcb + " (attendu 1), LoadBearing = " + ifcB.Contains("'LoadBearing'") + ", IsExternal = " + ifcB.Contains("'IsExternal'")); }
                            }
                            {   // poteau : famille « Poteau L x P » créée à la demande, une instance par clic, IFC (IfcColumn)
                                _poteauB = 0.4; _poteauP = 0.25; int nf0 = _projet.Items.Count(i => i.Genre == "famille"); Item fp = FamillePoteau(); int nf1 = _projet.Items.Count(i => i.Genre == "famille");
                                note("poteau : famille " + fp.Nom + " (attendu Poteau 400 x 250), catégorie = " + fp.Valeur("Catégorie") + ", seconde demande réutilise la même = " + (FamillePoteau().Id == fp.Id && _projet.Items.Count(i => i.Genre == "famille") == nf1));
                                int npo = _projet.Objets.Count; PlacerFamille(fp.Id, 140, 60, ZTravail()); var po = _projet.Objets.Last();
                                note("poteau : posé = " + (_projet.Objets.Count == npo + 1 && po.Bloc == fp.Id) + ", L x P = " + po.Params["L"] + " x " + po.Params["P"] + " (attendu 0,4 x 0,25), H = " + po.Params["H"] + ", catégorie = " + po.Params["Catégorie"] + ", boîte = " + Math.Round(po.LX, 3) + " x " + Math.Round(po.LY, 3) + " x " + Math.Round(po.LZ, 3));
                                var mpo = new Projet { Nom = "ifc-poteau" }; mpo.Items.Add(fp); mpo.Objets.Add(Cloner(po)); var ifcP = Ifc.Exporter(mpo, "poteau");
                                note("ifc poteau : IFCCOLUMN COLUMN = " + System.Text.RegularExpressions.Regex.Matches(ifcP, "IFCCOLUMN\\([^\\n]*\\.COLUMN\\.").Count + " (attendu 1)");
                                note("ifc poteau : Pset_ColumnCommon " + System.Text.RegularExpressions.Regex.Matches(ifcP, "Pset_ColumnCommon").Count + " (attendu 1), LoadBearing = " + ifcP.Contains("'LoadBearing'"));
                                note("ifc quantités poteau : Qto_ColumnBaseQuantities " + System.Text.RegularExpressions.Regex.Matches(ifcP, "Qto_ColumnBaseQuantities").Count + " (attendu 1), CrossSectionArea 0,1 : " + System.Text.RegularExpressions.Regex.Matches(ifcP, "'CrossSectionArea',\\$,\\$,0\\.1[,0]").Count + " (1), Length = H " + po.Params["H"] + " : " + System.Text.RegularExpressions.Regex.IsMatch(ifcP, "'Length',\\$,\\$," + System.Text.RegularExpressions.Regex.Escape(Convert.ToString(double.Parse(po.Params["H"], System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture)) + "[.,0]"));
                            }
                            {   // semelle isolée : famille « Semelle L x P x H » à la demande, dessus au plan de travail, IfcFooting PAD_FOOTING
                                _semelleB = 1.5; _semelleP = 1.0; _semelleH = 0.4; Item fs = FamilleSemelle();
                                note("semelle : famille " + fs.Nom + " (attendu Semelle 1500 x 1000 x 400), catégorie = " + fs.Valeur("Catégorie") + ", seconde demande réutilise la même = " + (FamilleSemelle().Id == fs.Id));
                                int nse = _projet.Objets.Count; double zs = ZTravail(); PlacerFamille(fs.Id, 160, 60, zs); var se = _projet.Objets.Last();
                                note("semelle : posée = " + (_projet.Objets.Count == nse + 1 && se.Bloc == fs.Id) + ", boîte = " + Math.Round(se.LX, 3) + " x " + Math.Round(se.LY, 3) + " x " + Math.Round(se.LZ, 3) + " (attendu 1,5 x 1 x 0,4), dessus à " + Math.Round(PartiesFamille(fs, se).Max(p => p.Z + p.LZ), 4) + " au-dessus du plan (attendu 0)");
                                var mse = new Projet { Nom = "ifc-semelle" }; mse.Items.Add(fs); mse.Objets.Add(Cloner(se)); var ifcS = Ifc.Exporter(mse, "semelle");
                                note("ifc semelle : IFCFOOTING PAD_FOOTING = " + System.Text.RegularExpressions.Regex.Matches(ifcS, "IFCFOOTING\\([^\\n]*\\.PAD_FOOTING\\.").Count + " (attendu 1)");
                                System.Func<string, int> cqf = k => System.Text.RegularExpressions.Regex.Matches(ifcS, k).Count;
                                note("ifc quantités semelle : Qto_FootingBaseQuantities " + cqf("'Qto_FootingBaseQuantities'") + " (attendu 1), Length 1,5 : " + cqf("'Length',\\$,\\$,1\\.5[,0]") + " (1), Width 1 : " + cqf("'Width',\\$,\\$,1[.,]") + " (1), Height 0,4 : " + cqf("'Height',\\$,\\$,0\\.4[,0]") + " (1), GrossVolume 0,6 : " + cqf("'GrossVolume',\\$,\\$,0\\.6[,0]") + " (1)");
                            }
                            {   // escalier droit : deux clics, marches calculées d'après la hauteur entre niveaux, un seul IfcStairFlight
                                _escLarg = 1.0; _escGiron = 0.28; _escContreMax = 0.18; double ze = ZTravail(); int ne0 = _projet.Objets.Count;
                                Tracer("escalier", 140, 60, 141, 60, ze); var marches = _projet.Objets.Skip(ne0).ToList();
                                string nve = marches.Count > 0 && marches[0].Params.ContainsKey("Niveau") ? marches[0].Params["Niveau"] : ""; double he = HauteurEscalier(nve, ze); int nre = (int)Math.Ceiling(he / 0.18 - 1e-9); double re = he / nre;
                                note("escalier : " + marches.Count + " marche(s) (attendu " + (nre - 1) + " pour " + nre + " contremarches, hauteur " + he + " m), toutes en catégorie Escaliers = " + marches.All(EstEscalier) + ", sélection = " + (_selIds.Count == marches.Count));
                                if (marches.Count > 0)
                                {
                                    var mh = marches.Last(); note("escalier : dessus de la dernière marche = " + Math.Round(mh.Z + mh.Hauteur / 2 - ze, 4) + " (attendu " + Math.Round((nre - 1) * re, 4) + "), centre en X = " + Math.Round((mh.X + mh.X2) / 2, 4) + " (attendu " + Math.Round(140 + (nre - 1.5) * 0.28, 4) + "), largeur de volée = " + Math.Round(Math.Abs(mh.Y2 - mh.Y), 4) + " (attendu 1)");
                                    var mes = new Projet { Nom = "ifc-escalier" }; foreach (var m in marches) mes.Objets.Add(Cloner(m)); var ifcE = Ifc.Exporter(mes, "escalier");
                                    note("ifc escalier : IFCSTAIRFLIGHT = " + System.Text.RegularExpressions.Regex.Matches(ifcE, "IFCSTAIRFLIGHT\\(").Count + " (attendu 1), volumes = " + System.Text.RegularExpressions.Regex.Matches(ifcE, "IFCEXTRUDEDAREASOLID\\(").Count + " (attendu " + (nre - 1) + ")");
                                    {   // quantités de la volée : volume attendu = somme largeur x giron x hauteur de chaque marche, longueur = nombre de marches x giron
                                        double vAtt = marches.Sum(mm => Math.Sqrt((mm.X2 - mm.X) * (mm.X2 - mm.X) + (mm.Y2 - mm.Y) * (mm.Y2 - mm.Y)) * mm.Largeur * mm.Hauteur);
                                        double lAtt = marches.Count * marches[0].Largeur;
                                        var mq = System.Text.RegularExpressions.Regex.Match(ifcE, "IFCQUANTITYLENGTH\\('Length',\\$,\\$,([0-9.eE+-]+)");
                                        var mv = System.Text.RegularExpressions.Regex.Match(ifcE, "IFCQUANTITYVOLUME\\('GrossVolume',\\$,\\$,([0-9.eE+-]+)");
                                        double lGot = mq.Success ? double.Parse(mq.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -1, vGot = mv.Success ? double.Parse(mv.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -1;
                                        note("ifc quantités escalier : Qto_StairFlightBaseQuantities = " + System.Text.RegularExpressions.Regex.Matches(ifcE, "'Qto_StairFlightBaseQuantities'").Count + " (attendu 1), Length = " + Math.Round(lGot, 4) + " (attendu " + Math.Round(lAtt, 4) + "), GrossVolume = " + Math.Round(vGot, 4) + " (attendu " + Math.Round(vAtt, 4) + ")");
                                    }
                                    Defaire(); note("escalier : annulation retire toutes les marches = " + (_projet.Objets.Count == ne0));
                                }
                            }
                            {   // garde-corps : un segment par paire de clics, hauteur et épaisseur réglables, IfcRailing GUARDRAIL
                                _gardeH = 1.0; _gardeE = 0.05; double zg = ZTravail(); int ng0 = _projet.Objets.Count;
                                Tracer("garde", 150, 60, 154, 60, zg); var gc = _projet.Objets.Last();
                                note("garde-corps : créé = " + (_projet.Objets.Count == ng0 + 1 && EstGardeCorps(gc)) + ", hauteur 1 m = " + (gc.Hauteur == 1.0) + ", dessus à " + Math.Round(gc.Z + gc.Hauteur / 2 - zg, 4) + " (attendu 1), épaisseur = " + gc.Largeur + ", sélectionné = " + (_selIds.Count == 1 && _selIds[0] == gc.Id));
                                var mg = new Projet { Nom = "ifc-garde" }; mg.Objets.Add(Cloner(gc)); var ifcG = Ifc.Exporter(mg, "garde");
                                note("ifc garde-corps : IFCRAILING GUARDRAIL = " + System.Text.RegularExpressions.Regex.Matches(ifcG, "IFCRAILING\\([^\\n]*\\.GUARDRAIL\\.").Count + " (attendu 1)");
                                note("ifc quantités garde-corps : Qto_RailingBaseQuantities " + System.Text.RegularExpressions.Regex.Matches(ifcG, "'Qto_RailingBaseQuantities'").Count + " (attendu 1), Length 4 : " + System.Text.RegularExpressions.Regex.Matches(ifcG, "'Length',\\$,\\$,4[.,]").Count + " (attendu 1)");
                                note("ifc garde-corps : Pset_RailingCommon " + System.Text.RegularExpressions.Regex.Matches(ifcG, "'Pset_RailingCommon'").Count + " (attendu 1), Height 1 : " + System.Text.RegularExpressions.Regex.Matches(ifcG, "'Height',\\$,IFCPOSITIVELENGTHMEASURE\\(1[.,]").Count + " (1), IsExternal : " + ifcG.Contains("'IsExternal'"));
                                Defaire(); note("garde-corps : annulation = " + (_projet.Objets.Count == ng0));
                            }
                            {   // style de ligne des lignes de détail : paramètre posé au tracé, modifiable (propriétés et bouton), annulable
                                _styleLigne = "Lignes cachées"; double zl = ZTravail(); int nl0 = _projet.Objets.Count;
                                Tracer("ligne", 160, 60, 164, 60, zl); var ls = _projet.Objets.Last();
                                note("style de ligne : ligne créée = " + (_projet.Objets.Count == nl0 + 1 && EstLigneDetail(ls)) + ", style = « " + StyleDeLigne(ls) + " » (attendu Lignes cachées), paramètre = " + ls.Params.ContainsKey("Style de ligne"));
                                var ligneSt = LignesObjet(ls).FirstOrDefault(x => x.Titre == "Style de ligne");
                                note("style de ligne : ligne de propriétés avec choix = " + (ligneSt != null && ligneSt.Choix != null && ligneSt.Choix.Length == StylesLigne.Length) + ", une seule fois dans les paramètres = " + (LignesObjet(ls).Count(x => x.Titre == "Style de ligne") == 1));
                                ligneSt.Appliquer("Lignes larges"); note("style de ligne : changé par les propriétés = " + StyleDeLigne(ls) + " (attendu Lignes larges)");
                                ligneSt.Appliquer("Style inconnu"); note("style de ligne : valeur inconnue refusée = " + (StyleDeLigne(ls) == "Lignes larges"));
                                _selIds.Clear(); _selIds.Add(ls.Id); _styleLigne = "Axe"; Modifier("Style de ligne", new[] { ls }, q => q.Params["Style de ligne"] = "Axe", true);
                                note("style de ligne : modifié sur la sélection = " + StyleDeLigne(ls) + " (attendu Axe)");
                                Defaire(); ls = Trouver(ls.Id); note("style de ligne : annulation = " + StyleDeLigne(ls) + " (attendu Lignes larges)");
                                Tracer("rect", 170, 60, 172, 62, zl); var rs = _projet.Objets.Skip(_projet.Objets.Count - 4).ToList();
                                note("style de ligne : rectangle = 4 lignes de style Axe : " + rs.All(q => EstLigneDetail(q) && StyleDeLigne(q) == "Axe"));
                                var sepr = new Objet { Type = "cdc", Nom = "Séparateur", X = 0, Y = 0, Z = 0, X2 = 1, Y2 = 0, Z2 = 0 }; sepr.Params["Catégorie"] = "Séparateurs de pièces";
                                note("style de ligne : un séparateur de pièces n'est pas une ligne de détail = " + !EstLigneDetail(sepr) + ", défaut sans paramètre = " + StyleDeLigne(sepr));
                                ls.Params["Style de ligne"] = "Lignes cachées"; Defaire(); Defaire(); _styleLigne = StyleLigneDefaut;
                            }
                            {   // dupliquer la planche : vide / avec détails / avec vues / avec vues et détails
                                var vD = new Item { Genre = "vue", Nom = "Vue DupP" }; vD.Params["Type de vue"] = "Plan"; _projet.Items.Add(vD);
                                var aD = new Item { Genre = "annotation", Nom = "Texte DupP" }; aD.Params["Vue"] = vD.Id; _projet.Items.Add(aD);
                                var lD = new Item { Genre = "liste", Nom = "Liste DupP" }; _projet.Items.Add(lD);
                                var pD = new Item { Genre = "planche", Nom = "Planche DupP" }; pD.Params["Numéro"] = "DUP"; pD.Params["Format"] = "A2"; pD.Params["Émetteur"] = "Bureau X"; _projet.Items.Add(pD);
                                SauverPlacements(pD, new System.Collections.Generic.List<Placement> { new Placement { Id = vD.Id, X = 150, Y = 150, L = 120, H = 90 }, new Placement { Id = lD.Id, X = 300, Y = 150, L = 80, H = 90 } });
                                int ni0 = _projet.Items.Count;
                                var d1 = DupliquerPlancheItem(pD, "Planche vide");
                                note("dupliquer planche vide : cartouche copié = " + (d1.Valeur("Format") == "A2" && d1.Valeur("Émetteur") == "Bureau X") + ", aucune vue = " + (PlacementsDe(d1).Count == 0) + ", numéro libre = « " + d1.Valeur("Numéro") + " » (attendu 001), nom = « " + d1.Nom + " », un seul élément ajouté = " + (_projet.Items.Count == ni0 + 1));
                                var d2 = DupliquerPlancheItem(pD, "Avec détails");
                                var p2 = PlacementsDe(d2);
                                note("dupliquer planche avec détails : nomenclature placée, vue non = " + (p2.Count == 1 && p2[0].Id == lD.Id) + ", position copiée = " + (p2.Count == 1 && Math.Abs(p2[0].X - 300) < 0.5) + ", numéro = « " + d2.Valeur("Numéro") + " » (attendu 002)");
                                int nv0 = _projet.Items.Count(x => x.Genre == "vue");
                                var d3 = DupliquerPlancheItem(pD, "Avec vues");
                                var p3 = PlacementsDe(d3); Item v3 = p3.Select(r => ItemParId(r.Id)).FirstOrDefault(x => x != null && x.Genre == "vue");
                                note("dupliquer planche avec vues : vue copiée (autre id) = " + (v3 != null && v3.Id != vD.Id && v3.Valeur("Type de vue") == "Plan") + ", une vue de plus = " + (_projet.Items.Count(x => x.Genre == "vue") == nv0 + 1) + ", sans annotation = " + (v3 != null && !_projet.Items.Any(x => x.Genre == "annotation" && x.Valeur("Vue") == v3.Id)) + ", sans nomenclature = " + (p3.Count == 1));
                                var d4 = DupliquerPlancheItem(pD, "Avec vues et détails");
                                var p4 = PlacementsDe(d4); Item v4 = p4.Select(r => ItemParId(r.Id)).FirstOrDefault(x => x != null && x.Genre == "vue");
                                note("dupliquer planche avec vues et détails : vue copiée avec son annotation = " + (v4 != null && _projet.Items.Count(x => x.Genre == "annotation" && x.Valeur("Vue") == v4.Id) == 1) + ", nomenclature placée = " + p4.Any(r => r.Id == lD.Id) + ", original intact = " + (PlacementsDe(pD).Count == 2 && PlacementsDe(pD).Any(r => r.Id == vD.Id)));
                                var hasard = new[] { d1, d2, d3, d4 }; note("dupliquer planche : numéros tous différents = " + (hasard.Select(x => x.Valeur("Numéro")).Concat(new[] { "DUP" }).Distinct().Count() == 5));
                            }
                            {   // fil : IfcCableSegment CABLESEGMENT, section ronde sur l'axe 3D (avant : IfcBuildingElementProxy)
                                var fw = new Objet { Type = "cdc", Nom = "Fil", X = 150, Y = 70, Z = 3, X2 = 154, Y2 = 70, Z2 = 3, Largeur = 0.02, Hauteur = 0.02, Couleur = "#F00020" };
                                fw.Params["Catégorie"] = "Fils"; fw.Params["Famille"] = "Fil";
                                var mw = new Projet { Nom = "ifc-fil" }; mw.Objets.Add(fw); var ifcW = Ifc.Exporter(mw, "fil");
                                note("ifc fil : IFCCABLESEGMENT CABLESEGMENT = " + System.Text.RegularExpressions.Regex.Matches(ifcW, "IFCCABLESEGMENT\\([^\\n]*\\.CABLESEGMENT\\.").Count + " (attendu 1), section ronde = " + System.Text.RegularExpressions.Regex.Matches(ifcW, "IFCCIRCLEPROFILEDEF\\(").Count + " (attendu 1), plus de proxy = " + (System.Text.RegularExpressions.Regex.Matches(ifcW, "IFCBUILDINGELEMENTPROXY\\(").Count == 0));
                                note("ifc quantités fil : Qto_CableSegmentBaseQuantities = " + System.Text.RegularExpressions.Regex.Matches(ifcW, "Qto_CableSegmentBaseQuantities").Count + " (attendu 1), Length 4 = " + ifcW.Contains("'Length',$,$,4.,") + ", CrossSectionArea = " + ifcW.Contains("'CrossSectionArea',$,$,0.00031,") + ", OuterSurfaceArea = " + ifcW.Contains("'OuterSurfaceArea',$,$,0.25133,"));
                            }
                            {   // conduit : Qto_ConduitSegmentBaseQuantities.Length (longueur sur l'axe 3D) ; chemin de câbles sans jeu
                                var cq = new Objet { Type = "cdc", Nom = "Conduit", X = 160, Y = 70, Z = 3, X2 = 163, Y2 = 74, Z2 = 3, Largeur = 0.025, Hauteur = 0.025 }; cq.Params["Catégorie"] = "Conduits"; cq.Params["Famille"] = "Conduit";
                                var tq2 = new Objet { Type = "cdc", Nom = "CDC", X = 160, Y = 75, Z = 3, X2 = 163, Y2 = 75, Z2 = 3, Largeur = 0.2, Hauteur = 0.05 }; tq2.Params["Catégorie"] = "Chemins de câbles"; tq2.Params["Famille"] = "Chemin de câbles";
                                var mq = new Projet { Nom = "ifc-conduit" }; mq.Objets.Add(cq); mq.Objets.Add(tq2); var ifcQ = Ifc.Exporter(mq, "conduit");
                                note("ifc quantités conduit : Qto_ConduitSegmentBaseQuantities = " + System.Text.RegularExpressions.Regex.Matches(ifcQ, "Qto_ConduitSegmentBaseQuantities").Count + " (attendu 1), OuterDiameter 0,025 = " + ifcQ.Contains("'OuterDiameter',$,$,0.025,") + ", Length seulement sur le chemin de câbles = " + (System.Text.RegularExpressions.Regex.Matches(ifcQ, "'Length',").Count == 1));
                                note("ifc quantités chemin de câbles : Qto_CableCarrierSegmentBaseQuantities = " + System.Text.RegularExpressions.Regex.Matches(ifcQ, "Qto_CableCarrierSegmentBaseQuantities").Count + " (attendu 1), Length 3 = " + ifcQ.Contains("'Length',$,$,3.,") + ", CrossSectionArea 0,01 = " + ifcQ.Contains("'CrossSectionArea',$,$,0.01,") + ", OuterSurfaceArea 1,5 = " + ifcQ.Contains("'OuterSurfaceArea',$,$,1.5,"));
                            }
                            _selIds.Clear(); _selIds.Add(_projet.Objets.First(o => !o.EstCdc).Id); EchelleSelection(0, 0, 2); note("échelle : objet non pris en charge refusé : " + (_etat.Text.StartsWith("Échelle indisponible")));
                            { Tracer("mur", 70, 60, 73, 60, ZTravail()); var mS = _projet.Objets.Last(); mS.Largeur = 0.3; mS.Hauteur = 3.5; mS.Params["Type"] = "Générique - 300 mm"; mS.Params["Épaisseur (m)"] = "0.3"; mS.Params["Hauteur (m)"] = "3.5"; mS.Couleur = "#AA5500";
                              Tracer("mur", 70, 62, 73, 62, ZTravail()); var mT = _projet.Objets.Last(); double pied = mT.Z - mT.Hauteur / 2; ReproduireType(mS.Id, mT.Id);
                              note("reproduire le type : épaisseur " + mT.Largeur + " (attendu 0,3), hauteur " + mT.Hauteur + " (attendu 3,5), type « " + mT.Params["Type"] + " », couleur " + mT.Couleur + ", pied inchangé = " + (Math.Abs(mT.Z - mT.Hauteur / 2 - pied) < 1e-9) + ", extrémités inchangées = " + (mT.X == 70 && mT.X2 == 73 && mT.Y == 62));
                              var eq = _projet.Objets.First(o => !o.EstCdc); string tq = eq.Params.ContainsKey("Type") ? eq.Params["Type"] : null; ReproduireType(mS.Id, eq.Id); note("reproduire le type : autre catégorie refusée = " + (_etat.Text.Contains("même catégorie") && (eq.Params.ContainsKey("Type") ? eq.Params["Type"] : null) == tq)); }
                            { Tracer("mur", 70, 64, 73, 64, ZTravail()); var mH = _projet.Objets.Last(); double pied0 = mH.Z - mH.Hauteur / 2, h0 = mH.Hauteur;
                              FixerHauteurMur(mH, 4); note("mur : hauteur non connectée 4 -> pied inchangé = " + (Math.Abs(mH.Z - 2 - pied0) < 1e-9) + ", haut = " + Math.Round(mH.Z + 2, 3) + " (attendu " + Math.Round(pied0 + 4, 3) + "), paramètre = " + mH.Params["Hauteur (m)"] + " (attendu 4)");
                              double d0 = DecalageBaseMur(mH); FixerDecalageBaseMur(mH, d0 + 0.5); note("mur : décalage de base +0,5 -> pied = " + Math.Round(mH.Z - mH.Hauteur / 2 - pied0, 3) + " (attendu 0,5), hauteur conservée = " + (mH.Hauteur == 4) + ", relu = " + DecalageBaseMur(mH) + " (attendu " + (d0 + 0.5) + ")"); }
                            { var nivC = _projet.Items.Where(i => i.Genre == "niveau").OrderBy(i => P(i.Valeur("Altitude (m)", "0"))).ToList();
                              if (nivC.Count >= 2)
                              { Tracer("mur", 70, 66, 73, 66, ZTravail()); var mC = _projet.Objets.Last(); string nvC; mC.Params.TryGetValue("Niveau", out nvC);
                                var sup = nivC.FirstOrDefault(i => AltitudeNiveauDecalee(i.Nom) > AltitudeNiveauDecalee(nvC ?? "") + 0.5); double piedC = mC.Z - mC.Hauteur / 2;
                                if (sup != null)
                                { FixerContrainteSupMur(mC, sup.Nom); note("mur : contrainte supérieure « " + sup.Nom + " » -> haut = " + Math.Round(mC.Z + mC.Hauteur / 2, 3) + " (attendu " + Math.Round(AltitudeNiveauDecalee(sup.Nom), 3) + "), pied inchangé = " + (Math.Abs(mC.Z - mC.Hauteur / 2 - piedC) < 1e-9));
                                  FixerDecalageSupMur(mC, -0.2); note("mur : décalage supérieur -0,2 -> haut = " + Math.Round(mC.Z + mC.Hauteur / 2, 3) + " (attendu " + Math.Round(AltitudeNiveauDecalee(sup.Nom) - 0.2, 3) + ")");
                                  double dbC = DecalageBaseMur(mC); FixerDecalageBaseMur(mC, dbC + 0.3); note("mur : décalage de base +0,3 sous contrainte -> haut inchangé = " + (Math.Abs(mC.Z + mC.Hauteur / 2 - (AltitudeNiveauDecalee(sup.Nom) - 0.2)) < 1e-6) + ", pied = " + Math.Round(mC.Z - mC.Hauteur / 2 - piedC, 3) + " (attendu 0,3)");
                                  double h1 = mC.Hauteur; FixerDecalageSupMur(mC, -1000); note("mur : décalage supérieur absurde refusé = " + (mC.Hauteur == h1));
                                  FixerHauteurMur(mC, 2.5); note("mur : hauteur non connectée détache = " + (ContrainteSupMur(mC) == "Non connectée") + ", hauteur " + mC.Hauteur + " (attendu 2,5)"); }
                                else note("mur : contrainte supérieure, aucun niveau assez haut, non testé"); }
                              else note("mur : contrainte supérieure, moins de deux niveaux, non testé"); }
                            _selIds.Clear(); _selIds.Add(mA.Id); BasculerEpingle(); double xa = mA.X; DeplacerSelection(new[] { mA.Id }, 1, 0, 0); note("épinglé : déplacement bloqué = " + (mA.X == xa)); BasculerEpingle();
                            Tracer("grille", 0, -30, 10, -30, ZTravail()); Tracer("grille", 0, -32, 10, -32, ZTravail());
                            note("quadrillages : " + string.Join(",", _projet.Objets.Where(o => o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Quadrillages").Select(o => o.Nom)) + " (attendu 1,2)");
                            if (_ongletActif != null && _ongletActif.Valeur("Type de vue") != "3D")
                            { var tg = _projet.Objets.FirstOrDefault(o => !o.EstCdc); int ne = _projet.Items.Count(i => i.Genre == "annotation" && i.Valeur("Type") == "Étiquette"); Etiqueter(tg.Id, tg.X + 1, tg.Y + 1); int nt = EtiqueterObjets("Nom");
                              note("étiquettes : 1 posée + " + nt + " (étiqueter tout) ; total " + (_projet.Items.Count(i => i.Genre == "annotation" && i.Valeur("Type") == "Étiquette") - ne) + " ; l'objet déjà étiqueté n'est pas doublé : " + (_projet.Items.Count(i => i.Genre == "annotation" && i.Valeur("Cible") == tg.Id) == 1)); }
                            else note("étiquettes : pas de plan actif, non testé");
                            { var niv = _projet.Items.Where(i => i.Genre == "niveau").Select(i => i.Nom).ToList();
                              if (niv.Count >= 2) { _presse = new System.Collections.Generic.List<Objet> { Cloner(mA) }; _presse[0].Params["Niveau"] = niv[0]; int n0 = _projet.Objets.Count; CollerSurNiveaux(niv[0], System.Linq.Enumerable.ToList(niv.Skip(1)));
                                var coll = _projet.Objets.Skip(n0).ToList(); note("coller aux niveaux : +" + coll.Count + " (attendu " + (niv.Count - 1) + "), dz du premier = " + Math.Round(coll[0].Z - mA.Z, 3) + " (attendu " + Math.Round(AltitudeNiveau(niv[1]) - AltitudeNiveau(niv[0]), 3) + ")"); } }
                            { var vv = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue").StartsWith("Plan")); int nv = _projet.Items.Count; if (vv != null) { var cv = new Item { Genre = "vue", Nom = vv.Nom + " - Copie t" }; foreach (var kv in vv.Params) cv.Params[kv.Key] = kv.Value; _projet.Items.Add(cv); note("copie de vue : réglages copiés = " + (cv.Valeur("Niveau") == vv.Valeur("Niveau"))); _projet.Items.Remove(cv); } }
                            { var ct = new System.Collections.Generic.List<double[]> { new[] { 60.0, 60 }, new[] { 66.0, 60 }, new[] { 66.0, 64 }, new[] { 60.0, 64 } }; CreerPiece(ct, 24, ZTravail()); var pc = _projet.Objets.Last();
              note("pièce : " + pc.Nom + " n°" + pc.Params["Numéro"] + ", " + pc.Params["Surface (m²)"] + " m², périmètre " + pc.Params["Périmètre (m)"] + " m (attendu 24 et 20), catégorie " + pc.Params["Catégorie"]);
              { var lp = new Item { Genre = "liste", Nom = "Pièces test" }; lp.Params["Source"] = "Tous"; lp.Params["Filtres"] = "Catégorie|Equal|Pièces"; lp.Params["Colonnes"] = "Numéro,Nom,Σ Surface (m²)"; lp.Params["Regrouper par"] = "Numéro";
                var fl = new FenetreListe(_projet, lp); var tbl = fl.Tableau(); var ap = _projet.Objets.FirstOrDefault(o => !o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] != "Pièces"); double sx = 63, sy = 62;
                var tmp = new Objet { Nom = "essai", X = sx, Y = sy, Z = pc.Z }; tmp.Params["Catégorie"] = "Appareillage"; _projet.Objets.Add(tmp);
                var lq = new Item { Genre = "liste", Nom = "Par pièce test" }; lq.Params["Source"] = "Tous"; lq.Params["Filtres"] = "Catégorie|Equal|Appareillage"; lq.Params["Colonnes"] = "Pièce,Nom"; var tq = new FenetreListe(_projet, lq).Tableau(); _projet.Objets.Remove(tmp);
                { var lv = new Item { Genre = "liste", Nom = "Volume pièce test" }; lv.Params["Source"] = "Tous"; lv.Params["Filtres"] = "Catégorie|Equal|Pièces"; lv.Params["Colonnes"] = "Numéro,Surface (m²),Hauteur (m),Volume (m³)"; var tv = new FenetreListe(_projet, lv).Tableau(); var rv = tv.Last(); pc.Params["Hauteur (m)"] = "3"; string v3 = FenetreListe.VolumePiece(pc); note("volume de pièce : " + string.Join(" / ", rv) + " (attendu 24 x 2,7 = 64,8) ; hauteur 3 m -> " + v3 + " (attendu 72)"); pc.Params["Hauteur (m)"] = "2.7"; }
                {   // limites de la pièce : niveau + décalage de base, limite supérieure + décalage de limite (Pieces.cs)
                    var nvs = _projet.Items.Where(i => i.Genre == "niveau").OrderBy(i => P(i.Valeur("Altitude (m)", "0"))).ToList();
                    if (nvs.Count < 2) note("limites de pièce : moins de deux niveaux, non vérifié");
                    else
                    {
                        string nvAv; pc.Params.TryGetValue("Niveau", out nvAv); pc.Params["Niveau"] = nvs[0].Nom; pc.Params[ParamLimiteSup] = nvs[1].Nom;
                        double ecart = P(nvs[1].Valeur("Altitude (m)", "0")) - P(nvs[0].Valeur("Altitude (m)", "0"));
                        double h1 = HauteurPiece(_projet, pc); pc.Params[ParamDecalageLimite] = "-0.3"; double h2 = HauteurPiece(_projet, pc); pc.Params[ParamDecalageBasePiece] = "0.1"; double h3 = HauteurPiece(_projet, pc);
                        string v4 = FenetreListe.VolumePiece(pc, _projet), v5 = new FenetreListe(_projet, new Item { Genre = "liste", Nom = "x", Params = { { "Source", "Tous" }, { "Filtres", "Catégorie|Equal|Pièces" }, { "Colonnes", "Numéro,Hauteur non bornée (m)" } } }).Tableau().Last()[1];
                        string ifcP = Ifc.Exporter(new Projet { Nom = "ifc-piece", Items = { nvs[0], nvs[1] }, Objets = { Cloner(pc) } }, "piece");
                        bool okH = Math.Abs(h1 - ecart) < 1e-6 && Math.Abs(h2 - (ecart - 0.3)) < 1e-6 && Math.Abs(h3 - (ecart - 0.4)) < 1e-6 && ifcP.Contains("IFCEXTRUDEDAREASOLID") && ifcP.Contains(Math.Round(h3, 3).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                        note("limites de pièce : hauteur = " + h1 + " (attendu " + ecart + "), décalage de limite -0,3 -> " + h2 + ", décalage de base 0,1 -> " + h3 + " (attendu " + Math.Round(ecart - 0.4, 3) + "), volume " + v4 + " (attendu " + Math.Round(24 * h3, 3) + "), colonne « Hauteur non bornée » = " + v5 + " : " + (okH && v5.Length > 0 ? "OK" : "ECHEC"));
                        pc.Params.Remove(ParamLimiteSup); pc.Params.Remove(ParamDecalageLimite); pc.Params.Remove(ParamDecalageBasePiece); if (nvAv != null) pc.Params["Niveau"] = nvAv; else pc.Params.Remove("Niveau");
                    }
                }
                { var vz = new Item { Genre = "vue", Nom = "Zone test" }; vz.Params["Zone cadrée (m)"] = "0,0,10,5"; var z1 = ZoneCadree(vz); vz.Params["Rogner la vue"] = "Non"; var z2 = ZoneCadree(vz); vz.Params["Rogner la vue"] = "Oui"; vz.Params["Zone cadrée (m)"] = "10,0,0,5"; var z3 = ZoneCadree(vz);
                note("zone cadrée : " + (z1 == null ? "aucune" : string.Join(",", z1)) + " (attendu 0,0,10,5) ; rogner Non -> " + (z2 == null ? "aucune" : "zone") + " (attendu aucune) ; zone inversée -> " + (z3 == null ? "aucune" : "zone") + " (attendu aucune)"); }
              {   // zone de cadrage visible : Non par défaut, Oui = rectangle ; indépendant de « Rogner la vue » ; zone invalide = rien
                var vc = new Item { Genre = "vue", Nom = "Cadre test" }; vc.Params["Zone cadrée (m)"] = "0,0,10,5";
                var c0 = CadreVisible(vc); vc.Params["Zone de cadrage visible"] = "Oui"; var c1 = CadreVisible(vc);
                vc.Params["Rogner la vue"] = "Non"; var c2 = CadreVisible(vc); vc.Params["Zone cadrée (m)"] = "10,0,0,5"; var c3 = CadreVisible(vc);
                bool okc = c0 == null && c1 != null && string.Join(",", c1) == "0,0,10,5" && c2 != null && c3 == null;
                note("zone de cadrage visible : défaut " + (c0 == null ? "masquée" : "visible") + ", Oui → " + (c1 == null ? "aucune" : string.Join(",", c1)) + ", sans rogner → " + (c2 == null ? "aucune" : "visible") + ", zone inversée → " + (c3 == null ? "aucune" : "visible") + (okc ? " OK" : " ECHEC"));
              }
              {   // sous-couche : plage entre le niveau de base et le niveau supérieur (ou le niveau juste au-dessus, ou sans limite) ; Aucun = pas de sous-couche
                var nA = new Item { Genre = "niveau", Nom = "SC-A" }; nA.Params["Altitude (m)"] = "100"; var nB = new Item { Genre = "niveau", Nom = "SC-B" }; nB.Params["Altitude (m)"] = "103";
                var nC = new Item { Genre = "niveau", Nom = "SC-C" }; nC.Params["Altitude (m)"] = "106"; _projet.Items.Add(nA); _projet.Items.Add(nB); _projet.Items.Add(nC);
                var vs = new Item { Genre = "vue", Nom = "Sous-couche test" }; var s0 = PlageSousCouche(vs);
                vs.Params["Niveau de base de la sous-couche"] = "SC-A"; var s1 = PlageSousCouche(vs);
                vs.Params["Niveau supérieur de la sous-couche"] = "SC-C"; var s2 = PlageSousCouche(vs);
                vs.Params["Niveau supérieur de la sous-couche"] = "SC-A"; var s3 = PlageSousCouche(vs);
                vs.Params["Niveau de base de la sous-couche"] = "SC-C"; vs.Params["Niveau supérieur de la sous-couche"] = "Aucun"; var s4 = PlageSousCouche(vs);
                vs.Params["Niveau de base de la sous-couche"] = "Inconnu"; var s5 = PlageSousCouche(vs);
                bool oks = s0 == null && s1 != null && s1[0] == 100 && s1[1] == 103 && s2 != null && s2[1] == 106 && s3 != null && s3[1] == 103 && s4 != null && s4[0] == 106 && s4[1] >= 1e5 && s5 == null
                    && Schemas.Pour("vue").Any(d => d.Cle == "Orientation de la sous-couche" && d.Defaut == "Regarder vers le bas") && SousCouche(vs) == null;
                _projet.Items.Remove(nA); _projet.Items.Remove(nB); _projet.Items.Remove(nC);
                note("sous-couche : Aucun → " + (s0 == null ? "aucune" : "plage") + ", base A → " + (s1 == null ? "?" : s1[0] + " à " + s1[1]) + " (100 à 103), supérieur C → " + (s2 == null ? "?" : s2[1].ToString()) + " (106), supérieur sous la base → " + (s3 == null ? "?" : s3[1].ToString()) + " (103), sans niveau au-dessus → " + (s4 == null ? "?" : s4[1] >= 1e5 ? "illimitée" : s4[1].ToString()) + ", niveau inconnu → " + (s5 == null ? "aucune" : "plage") + (oks ? " OK" : " ECHEC"));
              }
              note("nomenclature des pièces : " + tbl.Count + " lignes, dernière = " + string.Join(" / ", tbl[tbl.Count - 1]) + " ; pièce de l'objet posé dans la pièce : " + string.Join(" / ", tq.Select(r => string.Join("=", r)).Take(3))); } }
                            { CreerFamillesAuto(); var fp1 = _projet.Items.FirstOrDefault(i => i.Genre == "famille" && i.Nom == "Porte simple"); var fp2 = _projet.Items.FirstOrDefault(i => i.Genre == "famille" && i.Nom == "Fenêtre simple");
              Tracer("mur", 70, 70, 76, 70, ZTravail()); var mh = _projet.Objets.Last(); Tracer("mur", 80, 70, 80, 76, ZTravail()); var mv = _projet.Objets.Last();
              if (fp1 != null && fp2 != null)
              {
                  PlacerFamille(fp1.Id, 73, 70.4, ZTravail()); var d1 = _projet.Objets.Last(); PlacerFamille(fp2.Id, 80.3, 73, ZTravail()); var d2 = _projet.Objets.Last();
                  note("porte sur mur : hôte " + (d1.Params.ContainsKey("Hôte") && d1.Params["Hôte"] == mh.Id) + ", y=" + d1.Y + " (attendu 70), rotation " + d1.Params["Rotation"] + " (0), profondeur " + d1.Params["P"] + " (= épaisseur du mur " + mh.Largeur + ")");
                  note("fenêtre sur mur vertical : hôte " + (d2.Params.ContainsKey("Hôte") && d2.Params["Hôte"] == mv.Id) + ", x=" + d2.X + " (attendu 80), rotation " + d2.Params["Rotation"] + " (90), emprise " + Math.Round(d2.LX, 2) + " x " + Math.Round(d2.LY, 2));
              } }
                            { int ne = CreerElevations(); var ev = _projet.Items.Where(i => i.Genre == "vue" && i.Nom.StartsWith("Élévation ")).ToList();
              note("élévations : " + ne + " créée(s) (attendu 4) ; " + string.Join(" / ", ev.Select(e => e.Nom + " = " + e.Valeur("Plan de coupe (origine ; droite ; haut ; regard ; largeur min,max ; hauteur min,max ; profondeur min,max en m)")).Take(2)) + " ; 2e appel : " + CreerElevations() + " (attendu 0)"); }
                            try {   // fil électrique : deux clics, accroche aux appareils à moins de 0,30 m
                                var ap1 = new Objet { Type = "equipement", Nom = "Prise test A", X = 90, Y = 90, Z = ZTravail(), LX = 0.1, LY = 0.1, LZ = 0.1 }; ap1.Params["Catégorie"] = "Appareillage"; ap1.Params["Famille"] = "Prise"; ap1.Params["Circuit"] = "Z-9";
                                var ap2 = new Objet { Type = "equipement", Nom = "Prise test B", X = 94, Y = 90, Z = ZTravail(), LX = 0.1, LY = 0.1, LZ = 0.1 }; ap2.Params["Catégorie"] = "Appareillage"; ap2.Params["Famille"] = "Prise"; ap2.Params["Circuit"] = "Z-9";
                                _projet.Objets.Add(ap1); _projet.Objets.Add(ap2); int n0f = _projet.Objets.Count;
                                Tracer("fil", 90.1, 90.1, 93.9, 89.9, ZTravail()); var fl = _projet.Objets.Last();
                                bool ok1 = _projet.Objets.Count == n0f + 1 && fl.EstCdc && fl.Params["Catégorie"] == "Fils" && fl.Params["Départ"] == ap1.Id && fl.Params["Arrivée"] == ap2.Id && fl.Params["Circuit"] == "Z-9" && Math.Abs(fl.X - 90) < 1e-9 && Math.Abs(fl.X2 - 94) < 1e-9 && fl.Params["Longueur (m)"] == "4";
                                int n1f = _projet.Objets.Count; Tracer("fil", 100, 100, 101, 100, ZTravail()); var fl2 = _projet.Objets.Last(); bool ok2 = !fl2.Params.ContainsKey("Départ") && !fl2.Params.ContainsKey("Arrivée") && fl2.Params["Longueur (m)"] == "1";
                                Defaire(); Defaire(); bool ok3 = _projet.Objets.Count == n0f;
                                _projet.Objets.Remove(ap1); _projet.Objets.Remove(ap2);
                                note("fil électrique : accroche aux deux appareils, circuit commun, longueur 4 m " + (ok1 ? "OK" : "ECHEC") + " ; fil libre sans appareil " + (ok2 ? "OK" : "ECHEC") + " ; annulé deux fois " + (ok3 ? "OK" : "ECHEC"));
                            } catch (Exception ex) { note("ECHEC bloc fil : " + ex.GetType().Name + " " + ex.Message); }
                            { int n0s = _projet.Objets.Count; Tracer("separateur", 80, 80, 84, 80, ZTravail()); var sp = _projet.Objets.Last();
              note("séparateur de pièces : " + (_projet.Objets.Count - n0s) + " objet (attendu 1), catégorie " + sp.Params["Catégorie"] + ", famille " + sp.Params["Famille"] + ", ligne " + sp.EstCdc + " (True)"); Defaire(); note("séparateur annulé : " + (_projet.Objets.Count == n0s ? "OK" : "ECHEC")); }
                            { double l0 = _cdcL, h0 = _cdcH, a0 = _cdcAlt; _cdcL = 0.4; _cdcH = 0.06; _cdcAlt = 3.1; Tracer("cdc", 60, 60, 66, 60, ZTravail()); var cq = _projet.Objets.Last(); _cdcL = l0; _cdcH = h0; _cdcAlt = a0;
              note("CDC avec section : " + cq.Largeur + " x " + cq.Hauteur + " (0.4 x 0.06), z=" + Math.Round(cq.Z - ZTravail(), 2) + " (3.1), famille " + cq.Params["Famille"] + ", longueur " + Math.Round(new System.Windows.Media.Media3D.Vector3D(cq.X2 - cq.X, cq.Y2 - cq.Y, cq.Z2 - cq.Z).Length, 2) + " (6)"); }
                            {   // murs : type et ligne de justification
                                double e0 = _murEp, h0 = _murH; string j0 = _murJust; _murDernier = null; _murEp = 0.3; _murH = 2.6; _murJust = "Face extérieure"; double zm = ZTravail();
                                Tracer("mur", 100, 100, 106, 100, zm); Tracer("mur", 106, 100, 106, 104, zm);
                                var mm = _projet.Objets.Where(o => o.EstCdc && o.X > 99 && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Murs").ToList();
                                Objet murA = mm.Count > 0 ? mm[0] : null, murB = mm.Count > 1 ? mm[1] : null;
                                if (murA != null && murB != null) note("murs en face extérieure (0.3 m, gauche du tracé) : mur 1 axe y=" + Math.Round(murA.Y, 3) + " (attendu 99.85), fin x=" + Math.Round(murA.X2, 3) + " (attendu 106.15) ; mur 2 début " + Math.Round(murB.X, 3) + "," + Math.Round(murB.Y, 3) + " (attendu 106.15,99.85) ; type " + murA.Params["Type"] + " (attendu Générique - 300 mm), hauteur " + murA.Hauteur + " (2.6)");
                                else note("murs en face extérieure : ECHEC, " + mm.Count + " mur(s)");
                                _murJust = "Axe du mur"; Tracer("mur", 110, 100, 116, 100, zm); var murC = _projet.Objets.Last(); note("mur sur l'axe : y=" + Math.Round(murC.Y, 3) + " (attendu 100)");
                                _murDernier = null; _murEp = e0; _murH = h0; _murJust = j0;
                            }
                            try {   // colonnes calculées d'une nomenclature : formule et pourcentage du total
                                int n0c = _projet.Objets.Count;
                                CreerPiece(new System.Collections.Generic.List<double[]> { new[] { 130.0, 100.0 }, new[] { 133.0, 100.0 }, new[] { 133.0, 102.0 }, new[] { 130.0, 102.0 } }, 6, ZTravail());
                                CreerPiece(new System.Collections.Generic.List<double[]> { new[] { 135.0, 100.0 }, new[] { 140.0, 100.0 }, new[] { 140.0, 102.0 }, new[] { 135.0, 102.0 } }, 10, ZTravail());
                                var lc = new Item { Genre = "liste", Nom = "Calculs test" }; lc.Params["Source"] = "Tous"; lc.Params["Filtres"] = "Catégorie|Equal|Pièces"; lc.Params["Colonnes"] = "Numéro,Σ Surface (m²)"; lc.Params["Regrouper par"] = "Numéro";
                                lc.Params["Colonnes calculées"] = "Double=[Σ Surface (m²)]*2;Part=%[Σ Surface (m²)];Arrondi=round([Σ Surface (m²)]/3)+rounddown(sqrt(16)) ;Inconnu=[Absent]*2;Nul=[Σ Surface (m²)]/0";
                                var tcl = new FenetreListe(_projet, lc).Tableau(); var ent = tcl[0]; int cs = Array.IndexOf(ent, "Σ Surface (m²)"), cd = Array.IndexOf(ent, "Double"), cp = Array.IndexOf(ent, "Part"), ca = Array.IndexOf(ent, "Arrondi"), ci = Array.IndexOf(ent, "Inconnu"), cz = Array.IndexOf(ent, "Nul");
                                var corps = tcl.Skip(1).ToList(); var tot = corps.Last(); var lignes = corps.Take(corps.Count - 1).ToList();
                                Func<string, double> num = t => double.Parse((t ?? "0").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
                                bool dblOk = corps.All(r => Math.Abs(num(r[cd]) - 2 * num(r[cs])) < 0.002);
                                double sp = lignes.Sum(r => num(r[cp]));
                                note("colonnes calculées : colonnes " + string.Join(",", ent) + " ; Double = 2 x surface sur " + corps.Count + " ligne(s) : " + dblOk + " (True) ; somme des parts " + Math.Round(sp, 1) + " (attendu 100), part du total « " + tot[cp] + " » (100) ; Arrondi de la dernière ligne « " + lignes.Last()[ca] + " » (round(" + lignes.Last()[cs] + "/3)+4) ; champ absent « " + lignes.Last()[ci] + " » et division par zéro « " + lignes.Last()[cz] + " » (vides)");
                                Defaire(); Defaire(); if (_projet.Objets.Count != n0c) note("colonnes calculées : ECHEC retour à " + n0c + " objets, " + _projet.Objets.Count);
                            } catch (Exception ex) { note("ECHEC bloc formule et pourcentage du total : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                            try {   // révisions : nuages, tableau de révisions de la planche, liste des planches
                                var vr = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue") == "Plan");
                                int nRev0 = Revisions().Count, nAn0 = _projet.Items.Count(i => i.Genre == "annotation");
                                var sans = CreerNuage(vr, 1, 1, 3, 3);
                                var r1 = CreerRevision("Modification de l'implantation"); var cn1 = CreerNuage(vr, 10, 10, 14, 13);
                                int ne = EmettreRevisions(); var r2 = CreerRevision("Ajout des prises"); var cn2 = CreerNuage(vr, 20, 10, 22, 12);
                                var pq = new Item { Genre = "planche", Nom = "Test révisions" }; pq.Params["Numéro"] = "999"; pq.Params["Vues placées (id|x|y|largeur|hauteur en mm)"] = vr.Id + "|200|150|300|200";
                                _projet.Items.Add(pq); var t1 = LignesRevisions(pq); pq.Params["Révisions affichées"] = "Toutes"; var t2 = LignesRevisions(pq); pq.Params["Révisions affichées"] = "Aucune"; var t3 = LignesRevisions(pq); pq.Params["Révisions affichées"] = "Nuages des vues";
                                note("révisions : nuage sans révision refusé " + (sans == null) + " (True) ; révisions créées " + (Revisions().Count - nRev0) + " (2) ; nuages " + (cn1 != null && cn2 != null && cn1.Valeur("Révision") == "1" && cn2.Valeur("Révision") == "2") + " (True, rattachés à 1 puis 2) ; émises " + ne + " (1) ; tableau de la planche " + t1.Count + " ligne(s) (2) : " + string.Join(" / ", t1.Select(l => l[0] + " " + l[2])) + " ; toutes " + t2.Count + " (2) ; aucune " + t3.Count + " (0)");
                                var lpl = new Item { Genre = "liste", Nom = "Liste des planches test" }; lpl.Params["Source"] = "Planches"; lpl.Params["Colonnes"] = "Numéro,Nom,Format,Vues,Dernière révision"; lpl.Params["Trier par"] = "Numéro";
                                var tpl = new FenetreListe(_projet, lpl).Tableau(); var lgp = tpl.FirstOrDefault(r => r.Contains("999"));
                                note("liste des planches : " + tpl.Count + " ligne(s) ; la planche d'essai = " + (lgp == null ? "ABSENTE" : string.Join(" | ", lgp)) + " (attendu 999 | Test révisions | A3 | 1 | 2)");
                                pq.Params["Dans la liste des planches"] = "Non"; var tpo = new FenetreListe(_projet, lpl).Tableau(); pq.Params["Dans la liste des planches"] = "Oui"; var tpo2 = new FenetreListe(_projet, lpl).Tableau();
                                note("liste des planches : planche omise (Dans la liste des planches = Non) " + (tpo.Count == tpl.Count - 1 && !tpo.Any(r => r.Contains("999"))) + " (True) ; rétablie " + (tpo2.Count == tpl.Count) + " (True)");
                                {   // planche d'espace réservé : ligne de la liste des planches sans vue (aide Autodesk « Adding Placeholder Sheets to a Sheet List »)
                                    var lpe = new Item { Genre = "liste", Nom = "Espaces réservés test" }; lpe.Params["Source"] = "Planches"; lpe.Params["Colonnes"] = "Numéro,Nom,Espace réservé,Vues"; lpe.Params["Trier par"] = "Numéro";
                                    var ph = new Item { Genre = "planche", Nom = "Sous-traitant" }; ph.Params["Numéro"] = "998"; ph.Params["Espace réservé"] = "Oui"; _projet.Items.Add(ph);
                                    var tph = new FenetreListe(_projet, lpe).Tableau(); var lph = tph.FirstOrDefault(r => r.Contains("998"));
                                    bool okPh = lph != null && lph[2] == "Oui" && lph[3] == "0" && tph.Any(r => r.Contains("999") && r[2] == "Non");
                                    ph.Params["Espace réservé"] = "Non"; var tph2 = new FenetreListe(_projet, lpe).Tableau(); var lph2 = tph2.FirstOrDefault(r => r.Contains("998"));
                                    _projet.Items.Remove(ph);
                                    note("planche d'espace réservé : listée avec Espace réservé = Oui et 0 vue " + okPh + " (True) ; convertie en planche réelle (Non) " + (lph2 != null && lph2[2] == "Non") + " (True)");
                                }
                                {   // signatures du cartouche (Revit : Dessiné par, Vérifié par, Conçu par, Approuvé par)
                                    var fs = new FenetrePlanche(this, pq); double h0 = fs.HauteurCartouche();
                                    pq.Params["Dessiné par"] = "AB"; pq.Params["Vérifié par"] = "CD"; double h2 = fs.HauteurCartouche();
                                    pq.Params["Approuvé par"] = "EF"; double h3 = fs.HauteurCartouche();
                                    var ls = new Item { Genre = "liste", Nom = "Signatures test" }; ls.Params["Source"] = "Planches"; ls.Params["Colonnes"] = "Numéro,Dessiné par,Vérifié par";
                                    var ts = new FenetreListe(_projet, ls).Tableau(); var lgs = ts.FirstOrDefault(r => r.Contains("999"));
                                    note("signatures du cartouche : hauteur " + h0 + " / " + h2 + " / " + h3 + " mm (30 / 40,4 / 45,6) ; liste des planches " + (lgs == null ? "ABSENTE" : string.Join(" | ", lgs)) + " (attendu 999 | AB | CD)");
                                    pq.Params["Dessiné par"] = ""; pq.Params["Vérifié par"] = ""; pq.Params["Approuvé par"] = ""; fs.Close();
                                }
                                {   // tableau de répartition en deux colonnes (Revit : Panel Schedule « Two Columns, Circuits Across / Down »)
                                    var cs = new System.Collections.Generic.List<Item>();
                                    foreach (int n in new[] { 1, 2, 3, 5 }) { var ci = new Item { Genre = "circuit", Nom = "Essai " + n }; ci.Params["Tableau"] = "ZZ"; ci.Params["Numéro de circuit"] = n.ToString(); ci.Params["Nom de la charge"] = "C" + n; cs.Add(ci); _projet.Items.Add(ci); }
                                    var lc2 = new Item { Genre = "liste", Nom = "Répartition test" }; lc2.Params["Source"] = "Circuits"; lc2.Params["Filtre (clé=valeur)"] = "Tableau=ZZ"; lc2.Params["Colonnes"] = "Numéro de circuit,Nom de la charge"; lc2.Params["Trier par"] = "Numéro de circuit";
                                    var t0 = new FenetreListe(_projet, lc2).Tableau();
                                    lc2.Params["Mise en page des circuits"] = "Deux colonnes, circuits en travers"; var u1 = new FenetreListe(_projet, lc2).Tableau();
                                    lc2.Params["Mise en page des circuits"] = "Deux colonnes, circuits en bas"; var u2 = new FenetreListe(_projet, lc2).Tableau();
                                    cs[0].Params["Notes du circuit"] = "Prise cuisine"; lc2.Params["Colonnes"] = "Numéro de circuit,Notes du circuit"; lc2.Params.Remove("Mise en page des circuits");
                                    var tn = new FenetreListe(_projet, lc2).Tableau(); bool okN = tn.Count == 5 && tn[1][1] == "Prise cuisine";
                                    note("notes du circuit en tableau de répartition : « " + (tn.Count > 1 ? tn[1][1] : "?") + " » (attendu Prise cuisine : " + okN + ")");
                                    foreach (var ci in cs) _projet.Items.Remove(ci);
                                    Func<System.Collections.Generic.List<string[]>, string> txt = tt => string.Join(" / ", tt.Skip(1).Select(r => string.Join(",", r)));
                                    string a1 = txt(u1), a2 = txt(u2);
                                    bool ok1 = t0.Count == 5 && t0[0].Length == 2 && u1.Count == 4 && u1[0].Length == 4 && a1 == "1,C1,2,C2 / 3,C3,, / 5,C5,,", ok2 = u2.Count == 3 && a2 == "1,C1,3,C3 / 2,C2,5,C5";
                                    note("tableau de répartition : liste " + t0.Count + " ligne(s) ; en travers " + (ok1 ? "OK" : "ECHEC") + " [" + a1 + "] (attendu 1,C1,2,C2 / 3,C3,, / 5,C5,,) ; en bas " + (ok2 ? "OK" : "ECHEC") + " [" + a2 + "] (attendu 1,C1,3,C3 / 2,C2,5,C5)");
                                }
                                {   // tri à plusieurs niveaux, croissant / décroissant (Revit : Trier par / Ensuite par)
                                    var lt = new Item { Genre = "liste", Nom = "Tri test" }; lt.Params["Source"] = "Planches"; lt.Params["Colonnes"] = "Numéro,Nom";
                                    lt.Params["Trier par"] = "Numéro|Croissant"; var ta = new FenetreListe(_projet, lt).Tableau();
                                    lt.Params["Trier par"] = "Numéro|Décroissant"; var td = new FenetreListe(_projet, lt).Tableau();
                                    lt.Params["Trier par"] = "Nom; Numéro|Décroissant"; var tn = new FenetreListe(_projet, lt).Tableau();
                                    bool inverse = ta.Count > 2 && td.Count == ta.Count && string.Join("|", ta.Skip(1).Select(r => r[0])) == string.Join("|", td.Skip(1).Reverse().Select(r => r[0]));
                                    note("tri de nomenclature : décroissant = inverse du croissant " + inverse + " (True) ; deux niveaux " + tn.Count + " ligne(s) (" + ta.Count + ")");
                                }
                                {   // détailler chaque instance / totaux généraux (Revit : Itemize every instance, Grand totals)
                                    var ld = new Item { Genre = "liste", Nom = "Détail test" }; ld.Params["Source"] = "Tous"; ld.Params["Colonnes"] = "Catégorie,Σ Volume (m³)"; ld.Params["Regrouper par"] = "Catégorie";
                                    var rs = new FenetreListe(_projet, ld).Tableau();
                                    ld.Params["Détailler chaque instance"] = "Oui"; var rd = new FenetreListe(_projet, ld).Tableau();
                                    ld.Params["Totaux généraux"] = "Non"; var rn = new FenetreListe(_projet, ld).Tableau();
                                    bool tot(System.Collections.Generic.IEnumerable<string[]> t) => t.Skip(1).Any(r => r[0] == "Total");
                                    note("détail de nomenclature : résumé " + rs.Count + " ligne(s) avec total " + tot(rs) + " (True) ; détaillé " + rd.Count + " ligne(s) (>= résumé " + (rd.Count >= rs.Count) + ") avec total " + tot(rd) + " (True) ; sans totaux généraux " + tot(rn) + " (False)");
                                }
                                {   // colonne masquée (Revit : Hidden field) : triée mais non affichée
                                    var lm = new Item { Genre = "liste", Nom = "Masquée test" }; lm.Params["Source"] = "Tous"; lm.Params["Colonnes"] = "Nom,Dossier"; lm.Params["Trier par"] = "Dossier";
                                    var mq0 = new FenetreListe(_projet, lm).Tableau(); lm.Params["Colonnes masquées"] = "Dossier"; var mq1 = new FenetreListe(_projet, lm).Tableau();
                                    bool memeOrdre = mq0.Count == mq1.Count && mq0.Zip(mq1, (a, b) => a[0] == b[0]).All(x => x);
                                    note("colonne masquée : " + mq0[0].Length + " -> " + mq1[0].Length + " colonne(s) (attendu 2 -> 1) ; mêmes lignes dans le même ordre " + memeOrdre + " (True)");
                                }
                                {   // format de champ (Revit : Field Format)
                                    string ff1 = FenetreListe.FormaterValeur("3,14159", "Fixe", 1, "m"), ff2 = FenetreListe.FormaterValeur("2", "Fixe", 2, ""), ff3 = FenetreListe.FormaterValeur("0.25", "Pourcentage", 0, ""), ff4 = FenetreListe.FormaterValeur("1.5000", "Général", 0, ""), ff5 = FenetreListe.FormaterValeur("abc", "Fixe", 2, "m");
                                    var lf = new Item { Genre = "liste", Nom = "Format test" }; lf.Params["Format des colonnes"] = "B=Fixe,1,kW";
                                    var tf = new System.Collections.Generic.List<string[]> { new[] { "A", "1.234" }, new[] { "A", "5" } }; FenetreListe.AppliquerFormats(lf, new[] { "A", "B" }, tf);
                                    note("format de champ : " + ff1 + " | " + ff2 + " | " + ff3 + " | " + ff4 + " | " + ff5 + " | " + tf[0][1] + " ; " + tf[1][1] + " (attendu 3.1 m | 2.00 | 25 % | 1.5 | abc | 1.2 kW ; 5.0 kW)");
                                }
                                {   // alignement des colonnes (Revit : Formatting > Alignment)
                                    var la = new Item { Genre = "liste", Nom = "Alignement test" }; la.Params["Alignement des colonnes"] = "Dossier=Droite ; Nom=Centre ; X=Bizarre";
                                    var ae = new[] { "Nom", "Dossier", "X" }; var av = FenetreListe.Alignements(la, ae);
                                    note("alignement des colonnes : " + string.Join(",", av) + " (attendu 1,2,0)");
                                }
                                {   // mise en forme conditionnelle (Revit : Formatting > Conditional Format)
                                    var lc = new Item { Genre = "liste", Nom = "Conditionnelle test" };
                                    lc.Params["Mise en forme conditionnelle"] = "B|>|10|#FF0000 ; B|entre|5|10|jaune ; A=B|<|0|vert ; A|a une valeur|bleu ; Z|=|1|rouge";
                                    var tc = new System.Collections.Generic.List<string[]> { new[] { "A", "B" }, new[] { "x", "12" }, new[] { "y", "7" }, new[] { "", "-3" } };
                                    var fc = FenetreListe.Fonds(lc, tc);
                                    System.Func<int, string> d = i => string.Join(",", (fc[i] ?? new string[2]).Select(x => x ?? "-"));
                                    note("mise en forme conditionnelle : " + d(1) + " | " + d(2) + " | " + d(3) + " (attendu #6495ED,#FF0000 | #6495ED,#FFFF00 | #00C800,-) ; sans règle " + (FenetreListe.Fonds(new Item { Genre = "liste" }, tc)[1] == null));
                                    lc.Params["Afficher la mise en forme sur les planches"] = "Oui"; var fp = FenetreListe.FondsPlanche(lc, tc, 1, 4); var fq = FenetreListe.FondsPlanche(new Item { Genre = "liste" }, tc, 1, 4);
                                    note("mise en forme sur planche : " + (fp != null && fp[0] == null && fp[1] != null && fp[1][1] == "#FF0000") + " (True) ; désactivée par défaut " + (fq == null) + " (True)");
                                }
                                {   // titres des colonnes (Revit : Heading d'un champ)
                                    var lh = new Item { Genre = "liste", Nom = "Titres test" }; lh.Params["Source"] = "Tous"; lh.Params["Colonnes"] = "Nom,Dossier"; lh.Params["Titres des colonnes"] = "Dossier=Emplacement ; Nom=";
                                    var th = new FenetreListe(_projet, lh).Tableau(); var ah = FenetreListe.Alignements(new Item { Genre = "liste", Params = { ["Titres des colonnes"] = "Dossier=Emplacement", ["Alignement des colonnes"] = "Dossier=Droite" } }, new[] { "Nom", "Emplacement" });
                                    note("titres des colonnes : " + string.Join(",", th[0]) + " (attendu Nom,Emplacement) ; alignement " + string.Join(",", ah) + " (attendu 0,2)");
                                }
                                {   // filtres de nomenclature (Revit : onglet Filtre, 8 filtres au plus, tous requis)
                                    var lf = new Item { Genre = "liste", Nom = "Filtres test" }; lf.Params["Source"] = "Tous"; lf.Params["Colonnes"] = "Nom,Catégorie";
                                    int tout = new FenetreListe(_projet, lf).Tableau().Count - 1;
                                    string cat0 = _projet.Objets.Where(o => !Fenetre.Parasite(o)).Select(o => o.Params.ContainsKey("Catégorie") ? o.Params["Catégorie"] : "").FirstOrDefault(c => c.Length > 0) ?? "";
                                    lf.Params["Filtres"] = "Catégorie|égal|" + cat0; int egal = new FenetreListe(_projet, lf).Tableau().Count - 1;
                                    lf.Params["Filtres"] = "Catégorie|différent|" + cat0; int diff = new FenetreListe(_projet, lf).Tableau().Count - 1;
                                    lf.Params["Filtres"] = "Catégorie|égal|" + cat0 + " ; Nom|a une valeur|"; int deux = new FenetreListe(_projet, lf).Tableau().Count - 1;
                                    note("filtres de nomenclature : tout " + tout + ", égal " + egal + ", différent " + diff + " (égal + différent = " + (egal + diff) + ", attendu " + tout + ") ; deux filtres " + deux + " (<= " + egal + ") ; opérateurs " + FenetreListe.OperateurFiltre("≥") + "," + FenetreListe.OperateurFiltre("ne contient pas"));
                                }
                                {   // en-tête, pied et ligne vide des groupes (Revit : Header, Footer, Blank line)
                                    var lgr = new Item { Genre = "liste", Nom = "Groupes test" }; lgr.Params["Source"] = "Tous"; lgr.Params["Colonnes"] = "Catégorie,Σ Volume (m³)"; lgr.Params["Regrouper par"] = "Catégorie"; lgr.Params["Détailler chaque instance"] = "Oui"; lgr.Params["Totaux généraux"] = "Non";
                                    var g0 = new FenetreListe(_projet, lgr).Tableau(); int ng = g0.Skip(1).Select(r => r[0]).Distinct().Count();
                                    lgr.Params["En-tête de groupe"] = "Oui"; lgr.Params["Pied de groupe"] = "Titre, quantité et totaux"; lgr.Params["Ligne vide entre groupes"] = "Oui";
                                    var g1 = new FenetreListe(_projet, lgr).Tableau();
                                    int vides = g1.Skip(1).Count(r => r.All(c => c.Length == 0)), pieds = g1.Skip(1).Count(r => r[0].Contains(" : "));
                                    note("groupes de nomenclature : " + g0.Count + " ligne(s) sans options, " + g1.Count + " avec ; groupes " + ng + " ; lignes vides " + vides + " (attendu " + ng + ") ; pieds " + pieds + " (attendu " + ng + ") ; ajout attendu " + (3 * ng) + " : " + (g1.Count - g0.Count));
                                }
                                {   // ligne vide avant les données (Revit : Blank row before data)
                                    var lb = new Item { Genre = "liste", Nom = "Vide avant test" }; lb.Params["Source"] = "Tous"; lb.Params["Colonnes"] = "Nom,Dossier";
                                    var b0 = new FenetreListe(_projet, lb).Tableau(); lb.Params["Ligne vide avant les données"] = "Oui"; var b1 = new FenetreListe(_projet, lb).Tableau();
                                    bool vb = b1.Count == b0.Count + 1 && b1[1].All(c => c.Length == 0) && b1[0].SequenceEqual(b0[0]) && (b0.Count < 2 || b1[2].SequenceEqual(b0[1]));
                                    note("ligne vide avant les données : " + b0.Count + " ligne(s) sans, " + b1.Count + " avec ; ligne 1 vide, en-tête et données inchangés : " + vb + " (True)");
                                }
                                {   // titre et en-têtes d'une nomenclature sur la planche (Revit : Show title / Show headers)
                                    var la = new Item { Genre = "liste", Nom = "Apparence test" }; la.Params["Source"] = "Tous"; la.Params["Colonnes"] = "Nom,Dossier";
                                    var a0 = new FenetreListe(_projet, la).Tableau(); bool tq0, eq0, tq1, eq1; var p0 = FenetreListe.PourPlanche(la, a0, out tq0, out eq0);
                                    la.Params["Afficher le titre"] = "Non"; la.Params["Afficher les en-têtes"] = "Non"; var p1 = FenetreListe.PourPlanche(la, a0, out tq1, out eq1);
                                    bool va = p0.Count == a0.Count && tq0 && eq0 && p1.Count == a0.Count - 1 && !tq1 && !eq1 && (p1.Count == 0 || p1[0].SequenceEqual(a0[1]));
                                    note("titre et en-têtes de nomenclature : " + p0.Count + " ligne(s) par défaut, " + p1.Count + " sans en-têtes ; titre masqué " + !tq1 + " ; données conservées : " + va + " (True)");
                                }
                                {   // en-têtes groupés (Revit : Headers > Group)
                                    var lg0 = new Item { Genre = "liste", Nom = "Groupes test" }; lg0.Params["Source"] = "Tous"; lg0.Params["Colonnes"] = "Nom,Dossier,X,Y";
                                    lg0.Params["En-têtes groupés"] = "Position=X,Y ; Seul=Nom ; Trou=Nom,X";
                                    var tg0 = new FenetreListe(_projet, lg0).Tableau(); bool tg1, eg1; var pg = FenetreListe.PourPlanche(lg0, tg0, out tg1, out eg1);
                                    var gg = FenetreListe.GroupesEntetes(lg0, tg0[0]);
                                    lg0.Params["Afficher les en-têtes"] = "Non"; bool tg2, eg2; var pg2 = FenetreListe.PourPlanche(lg0, tg0, out tg2, out eg2);
                                    bool vg = gg != null && gg.Item1.SequenceEqual(new[] { 1, 1, 2, 0 }) && gg.Item2[2] == "Position" && pg.Count == tg0.Count + 1 && pg[1].SequenceEqual(tg0[0]) && pg2.Count == tg0.Count - 1;
                                    note("en-têtes groupés : étendues " + (gg == null ? "aucune" : string.Join(",", gg.Item1)) + " (1,1,2,0) ; titre " + (gg == null ? "" : gg.Item2[2]) + " ; lignes " + pg.Count + "/" + (tg0.Count + 1) + " ; sans en-têtes " + pg2.Count + " ; ok : " + vg + " (True)");
                                }
                                {   // numéro de détail d'une vue sur la planche et renvoi dans le repère de coupe
                                    var cv = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue") == "Coupe");
                                    if (cv != null)
                                    {
                                        pq.Params["Vues placées (id|x|y|largeur|hauteur en mm)"] += ";" + cv.Id + "|100|100|200|150";
                                        string d1 = NumeroDetail(pq, cv); var pf = PlancheDe(cv); bool surPlanche = pf != null && pf.Id == pq.Id;
                                        string rj = System.Text.Json.JsonSerializer.Serialize(Reperes()); bool rep1 = rj.Contains("\"det\":\"" + d1 + "\",\"fol\":\"999\"");
                                        cv.Params["Numéro de détail"] = "7"; string d2 = NumeroDetail(pq, cv);
                                        note("numéro de détail : par défaut « " + d1 + " » (attendu 2, deuxième vue de la planche), choisi « " + d2 + " » (7) ; planche de la vue trouvée " + surPlanche + " (True) ; repère de coupe avec détail et planche 999 : " + rep1 + " (True)");
                                        cv.Params.Remove("Numéro de détail");
                                    }
                                    else note("numéro de détail : ECHEC pas de coupe dans le projet");
                                }
                                {   // cote d'altitude : haut / bas / relatif à un niveau
                                    var mw = _projet.Objets.LastOrDefault(o => o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Murs" && o.X > 99);
                                    if (mw != null && vr != null)
                                    {
                                        Func<double, string> fa = v => Math.Abs(v) < 0.005 ? "±0,00" : (v > 0 ? "+" : "-") + Math.Abs(v).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
                                        var al = CreerAltitude(vr, mw, 111, 101); double hh = mw.Z + mw.Hauteur / 2, bb = mw.Z - mw.Hauteur / 2, nvz = AltitudeNiveauDecalee(vr.Valeur("Niveau"));
                                        string a1 = TexteAltitudeDe(al); al.Params["Affichage"] = "Bas"; string a2 = TexteAltitudeDe(al); al.Params["Affichage"] = "Haut et bas"; al.Params["Base relative"] = vr.Valeur("Niveau"); string a3 = TexteAltitudeDe(al);
                                        note("cote d'altitude : haut « " + a1 + " » (attendu " + fa(hh) + "), bas « " + a2 + " » (" + fa(bb) + "), haut et bas relatifs au niveau « " + a3 + " » (attendu " + fa(hh - nvz) + " / " + fa(bb - nvz) + ")");
                                        _projet.Items.Remove(al);
                                    }
                                    else note("cote d'altitude : ECHEC pas de mur ou de plan");
                                }
                                // la planche d'essai, ses révisions et ses nuages restent en place : le PDF exporté en fin de test doit contenir le tableau de révisions
                            } catch (Exception ex) { note("ECHEC bloc , tableau de révisions de la planche, li : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                            try {   // plan de couleurs des pièces : département renseigné, annulable
                                int n0p = _projet.Objets.Count; CreerPiece(new System.Collections.Generic.List<double[]> { new[] { 120.0, 100.0 }, new[] { 124.0, 100.0 }, new[] { 124.0, 104.0 }, new[] { 120.0, 104.0 } }, 16, ZTravail());
                                var pc = _projet.Objets.Last(); DefinirDepartement(new System.Collections.Generic.List<Objet> { pc }, "Tertiaire");
                                string dp1 = pc.Params.ContainsKey("Département") ? pc.Params["Département"] : "(absent)"; Defaire(); string dp2 = _projet.Objets.First(o => o.Id == pc.Id).Params.ContainsKey("Département") ? "présent" : "absent"; Refaire();
                                string dp3 = _projet.Objets.First(o => o.Id == pc.Id).Params.ContainsKey("Département") ? _projet.Objets.First(o => o.Id == pc.Id).Params["Département"] : "(absent)";
                                var vp = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue") == "Plan"); var defs = Schemas.Pour("vue").Where(d => d.Cle == "Schéma de couleurs").ToList();
                                note("plan de couleurs : département « " + dp1 + " » (Tertiaire), après annuler " + dp2 + " (absent), après rétablir « " + dp3 + " » (Tertiaire) ; paramètre de vue présent " + (defs.Count == 1) + " (True), valeur par défaut " + (vp == null ? "?" : vp.Valeur("Schéma de couleurs", "Aucun")) + " (Aucun)");
                                Defaire(); Defaire(); if (_projet.Objets.Count != n0p) note("plan de couleurs : ECHEC retour à " + n0p + " objets, " + _projet.Objets.Count);
                            } catch (Exception ex) { note("ECHEC bloc département renseigné, annulable : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                            try {   // finitions des pièces : paramètres d'identité, annulables, listés dans une nomenclature
                                CreerPiece(new System.Collections.Generic.List<double[]> { new[] { 130.0, 100.0 }, new[] { 134.0, 100.0 }, new[] { 134.0, 104.0 }, new[] { 130.0, 104.0 } }, 16, ZTravail());
                                var pfn = _projet.Objets.Last(); int nObFn = _projet.Objets.Count;
                                DefinirParametrePiece(new System.Collections.Generic.List<Objet> { pfn }, "Finition du sol", "Carrelage");
                                DefinirParametrePiece(new System.Collections.Generic.List<Objet> { pfn }, "Occupation", "Bureau");
                                string fn1 = pfn.Params.ContainsKey("Finition du sol") ? pfn.Params["Finition du sol"] : "(absent)"; Defaire(); string fn2 = _projet.Objets.First(o => o.Id == pfn.Id).Params.ContainsKey("Occupation") ? "présent" : "absent"; Refaire();
                                var lfn = new Item { Genre = "liste", Nom = "Finitions test" }; lfn.Params["Source"] = "Tous"; lfn.Params["Filtres"] = "Catégorie|Equal|Pièces"; lfn.Params["Colonnes"] = "Numéro,Occupation,Finition du sol";
                                var tfn = new FenetreListe(_projet, lfn).Tableau(); int cfn = Array.IndexOf(tfn[0], "Finition du sol");
                                bool okFn = fn1 == "Carrelage" && fn2 == "absent" && cfn >= 0 && tfn.Skip(1).Any(r => r.Length > cfn && r[cfn] == "Carrelage") && ParamsIdentitePiece.Length == 7;
                                DefinirParametrePiece(new System.Collections.Generic.List<Objet> { pfn }, "Finition du sol", ""); bool videFn = !pfn.Params.ContainsKey("Finition du sol");
                                note("finitions des pièces : sol « " + fn1 + " » (Carrelage), après annuler occupation " + fn2 + " (absent), colonne listée " + (cfn >= 0) + ", effacement " + videFn + " -> " + (okFn && videFn ? "OK" : "ECHEC"));
                                Defaire(); Defaire(); Defaire(); Defaire(); if (_projet.Objets.Count != nObFn - 1) note("finitions : ECHEC retour à " + (nObFn - 1) + " objets, " + _projet.Objets.Count);
                            } catch (Exception ex) { note("ECHEC bloc finitions des pièces : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                            try {   // plan de plafond : plan de vue vers le haut, paramètre « Sens de vue » (le plan ordinaire reste vers le bas)
                                var pl1 = NouveauPlanPlafond("Niveau test"); var def1 = Schemas.Pour("vue").Where(d => d.Cle == "Sens de vue").ToList();
                                var pl0 = _projet.Items.FirstOrDefault(i => i.Genre == "vue" && i.Valeur("Type de vue") == "Plan");
                                note("plan de plafond : sens « " + pl1.Valeur("Sens de vue", "Vers le bas") + " » (Vers le haut), coupe " + pl1.Valeur("Hauteur de coupe (m)") + " m (1.2), profondeur " + pl1.Valeur("Profondeur de vue (m)") + " m (2.5), paramètre de vue présent " + (def1.Count == 1) + " (True), plan ordinaire « " + (pl0 == null ? "?" : pl0.Valeur("Sens de vue", "Vers le bas")) + " » (Vers le bas)");
                            } catch (Exception ex) { note("ECHEC bloc plan de plafond : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                            {   // intelligence des chemins de câbles : parcours, montée, transition, té, raccords automatiques
                                double l0 = _cdcL, h0 = _cdcH, a0 = _cdcAlt; _cdcDernier = null; _cdcL = 0.3; _cdcH = 0.06; _cdcAlt = 3.0; double zt = ZTravail();
                                Func<string> rac = () => string.Join(", ", _projet.Objets.Where(o => EstRaccord(o) && o.X > 79).GroupBy(o => o.Params["Famille"]).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count()));
                                Tracer("cdc", 80, 80, 86, 80, zt); Tracer("cdc", 86, 80, 86, 84, zt);
                                _cdcAlt = 4.0; Tracer("cdc", 86, 84, 90, 84, zt);
                                _cdcL = 0.2; Tracer("cdc", 90, 84, 94, 84, zt);
                                int nBase = _projet.Objets.Count(o => o.EstCdc && o.X > 79 && o.Params.ContainsKey("Famille") && o.Params["Famille"] == FamilleCdc);
                                var riser = _projet.Objets.FirstOrDefault(o => o.EstCdc && o.X > 79 && Math.Abs(o.X - o.X2) < 1e-6 && Math.Abs(o.Y - o.Y2) < 1e-6 && Math.Abs(o.Z - o.Z2) > 0.5);
                                note("CDC en parcours : " + nBase + " tronçon(s) (attendu 5 dont 1 montée) ; montée " + (riser == null ? "ABSENTE" : Math.Round(riser.Z, 2) + " -> " + Math.Round(riser.Z2, 2) + " (attendu 3 -> 4)"));
                                note("raccords du parcours : " + rac() + " (attendu Coude horizontal=1, Coude vertical=2, Transition=1)");
                                _cdcDernier = null; Tracer("cdc", 83, 80, 83, 76, zt);
                                var brancheCdc = _projet.Objets.Last(o => o.EstCdc && o.X > 79);
                                note("té : départ au milieu d'un tronçon, altitude héritée " + Math.Round(brancheCdc.Z, 2) + " (attendu 3), tronçons " + _projet.Objets.Count(o => o.EstCdc && o.X > 79 && o.Params.ContainsKey("Famille") && o.Params["Famille"] == FamilleCdc) + " (attendu 7) ; raccords : " + rac() + " (attendu + Té=1)");
                                _selIds.Clear(); _selIds.Add(brancheCdc.Id); int np = SelectionnerParcours();
                                note("parcours sélectionné : " + np + " tronçon(s) (attendu 7) ; " + _etat.Text);
                                var d0 = _projet.Objets.First(o => EstRaccord(o) && o.X > 79 && o.Params["Famille"] == "Transition");
                                note("désignation d'un raccord : " + Designation(d0) + " (attendu Transition 300 x 60 vers 200)");
                                Defaire(); string apresDefaire = rac(); Refaire();
                                note("annuler le dernier tracé : " + apresDefaire + " | rétabli : " + rac() + " (attendu sans Té puis avec Té)");
                                _cdcDernier = null; _cdcL = l0; _cdcH = h0; _cdcAlt = a0;
                            }
                            {   // conduits : parcours, montée, diamètre, désignation, nomenclature, IFC
                                double d0c = _conduitD, a0c = _conduitAlt; _conduitDernier = null; _conduitD = 0.025; _conduitAlt = 3.0; double zc2 = ZTravail();
                                Tracer("conduit", 120, 120, 125, 120, zc2); _conduitAlt = 3.8; Tracer("conduit", 125, 120, 125, 124, zc2);
                                var cds = _projet.Objets.Where(o => o.EstCdc && o.X > 119 && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Conduits").ToList();
                                var mc2 = cds.FirstOrDefault(o => Math.Abs(o.X - o.X2) < 1e-6 && Math.Abs(o.Y - o.Y2) < 1e-6 && Math.Abs(o.Z - o.Z2) > 0.5);
                                note("conduits : " + cds.Count + " tronçon(s) (attendu 3 dont 1 montée) ; montée " + (mc2 == null ? "ABSENTE" : Math.Round(mc2.Z - zc2, 2) + " -> " + Math.Round(mc2.Z2 - zc2, 2) + " (attendu 3 -> 3,8)") + " ; désignation « " + Designation(cds[0]) + " » (attendu Conduit Ø25)");
                                var ifcC = Ifc.Exporter(_projet, "t");
                                note("IFC conduits : CONDUITSEGMENT " + System.Text.RegularExpressions.Regex.Matches(ifcC, "CONDUITSEGMENT").Count + " (attendu >= 3), IFCCIRCLEPROFILEDEF " + System.Text.RegularExpressions.Regex.Matches(ifcC, "IFCCIRCLEPROFILEDEF").Count + " (attendu >= 3)");
                                Defaire(); note("annuler le dernier clic : " + _projet.Objets.Count(o => o.EstCdc && o.X > 119 && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Conduits") + " conduit(s) (attendu 1)");
                                _conduitDernier = null; _conduitD = d0c; _conduitAlt = a0c;
                            }
                            sw2.Restart(); Tracer("ligne", 20, 22, 24, 22, ZTravail()); long m2 = sw2.ElapsedMilliseconds; sw2.Restart();
                            Objet lg = _projet.Objets.Last(); DecalerObjet(lg.Id, 0.5); long m3 = sw2.ElapsedMilliseconds; sw2.Restart();
                            MiroirSelection(22, 0, 22, 10); long m4 = sw2.ElapsedMilliseconds; sw2.Restart();
                            note("détail miroir : " + ChronoMiroir); Defaire(); long m5 = sw2.ElapsedMilliseconds;
                            var dec = _projet.Objets.FirstOrDefault(o => o.Id != lg.Id && o.Nom == "Ligne" && Math.Abs(o.X - 20) < 1e-6 && o.Y > 22.4);
                            note("temps création (ms) : mur " + m1 + " ; ligne " + m2 + " ; décalage " + m3 + " ; miroir " + m4 + " ; annuler " + m5 + " ; objets " + _projet.Objets.Count + " ; ligne décalée à y=" + (dec == null ? "absente" : Math.Round(dec.Y, 2).ToString()));
                            Objet lg2 = _projet.Objets.First(o => o.Id == lg.Id); double ax0 = lg2.X2, ay0 = lg2.Y2;
                            AlignerObjet(lg2.Id, 90, lg2.X, lg2.Y, 0, 1);
                            note("aligner : ligne tournée de 90° autour de son origine puis décalée : fin " + Math.Round(ax0, 2) + "," + Math.Round(ay0, 2) + " -> " + Math.Round(lg2.X2, 2) + "," + Math.Round(lg2.Y2, 2) + " ; Rot " + lg2.Rot);
                            var fams = _projet.Objets.Where(o => FamilleDe(o) != null).Take(3).ToList();
                            if (fams.Count >= 2)
                            {
                                foreach (var fo in fams) { fo.Params["Charge apparente (VA)"] = "100"; fo.Params["Catégorie"] = "Appareillage"; }
                                var cir = CreerCircuit(fams.Take(2).ToList(), "TGBT");
                                var cir2 = CreerCircuit(fams.Skip(2).Count() > 0 ? fams.Skip(2).ToList() : fams.Take(1).ToList(), "TGBT");
                                note("circuits : " + cir.Nom + " = " + cir.Valeur("Charge apparente (VA)") + " VA, " + cir.Valeur("Courant apparent (A)") + " A, type " + cir.Valeur("Type de système") + " ; " + cir2.Nom + " ; circuits dans le projet : " + _projet.Items.Count(i => i.Genre == "circuit"));
                                _selIds.Clear(); _selIds.Add(fams[0].Id); RetirerDuCircuit(); note("hors circuit : " + (fams[0].Params.ContainsKey("Circuit") ? "ECHEC" : "OK") + ", circuit " + cir.Nom + " = " + cir.Valeur("Charge apparente (VA)") + " VA (attendu 100)");
                                _selIds.Clear(); _selIds.Add(fams[1].Id); SelectionnerCircuit(); note("sélection circuit : " + _selIds.Count + " (attendu 1)");
                                var lt = ListeTableau("TGBT"); _projet.Items.Add(lt); var fl3 = new FenetreListe(_projet, lt) { Owner = this }; fl3.Show();
                                note("tableau : " + fl3.Resume); fl3.Close();
                                try {   // câblage : longueur (somme X + Y + Z depuis le tableau), chute de tension L x R x I
                                    var tabT = new Objet { Nom = "TGBT", X = 0, Y = 0, Z = 0 }; tabT.Params["Catégorie"] = "Équipements électriques"; _projet.Objets.Add(tabT);
                                    fams[1].X = 3; fams[1].Y = 4; fams[1].Z = 0; RecalculerCircuits();
                                    {   // totaux du tableau : charge totale = somme des circuits ; courant total = charge / tension (1 phase, 230 V par défaut)
                                        double vaT = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == "TGBT").Sum(i => Num(i.Valeur("Charge apparente (VA)")));
                                        string attA = Math.Round(vaT / 230, 2).ToString("0.##", Inv2);
                                        string gotA = tabT.Params.ContainsKey("Courant total connecté (A)") ? tabT.Params["Courant total connecté (A)"] : "absent";
                                        note("totaux tableau TGBT : " + (tabT.Params.ContainsKey("Charge apparente totale (VA)") ? tabT.Params["Charge apparente totale (VA)"] : "absent") + " VA, courant total connecté " + gotA + " A (attendu " + attA + " A) : " + (gotA == attA ? "OK" : "ECHEC"));
                                    }
                                    {   // charge de demande du tableau = somme des charges estimées ; facteur total = demande / connectée
                                        double demT = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == "TGBT" && !EstReserve(i)).Sum(i => Num(i.Valeur("Charge estimée (VA)")));
                                        double conT = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == "TGBT" && !EstReserve(i)).Sum(i => Num(i.Valeur("Charge apparente (VA)")));
                                        string gD = tabT.Params.ContainsKey("Charge de demande totale (VA)") ? tabT.Params["Charge de demande totale (VA)"] : "absent", gF = tabT.Params.ContainsKey("Facteur de demande total (%)") ? tabT.Params["Facteur de demande total (%)"] : "absent";
                                        string aF = (conT > 0 ? Math.Round(demT / conT * 100, 2) : 100).ToString("0.##", Inv2);
                                        note("demande du tableau TGBT : " + gD + " VA (attendu " + Math.Round(demT, 1).ToString("0.#", Inv2) + "), facteur total " + gF + " % (attendu " + aF + ") : " + (gD == Math.Round(demT, 1).ToString("0.#", Inv2) && gF == aF ? "OK" : "ECHEC"));
                                        {   // courant de demande total = courant connecté x (demande / connectée) (supposition : même formule que le courant connecté)
                                            string gDA = tabT.Params.ContainsKey("Courant de demande total (A)") ? tabT.Params["Courant de demande total (A)"] : "absent", gCA = tabT.Params.ContainsKey("Courant total connecté (A)") ? tabT.Params["Courant total connecté (A)"] : "0";
                                            double attDA = conT > 0 ? Num(gCA) * demT / conT : 0;
                                            note("courant de demande du tableau TGBT : " + gDA + " A (attendu " + Math.Round(attDA, 2).ToString("0.##", Inv2) + " A) : " + (gDA != "absent" && Math.Abs(Num(gDA) - attDA) < 0.03 ? "OK" : "ECHEC"));
                                        }
                                    }
                                    {   // arrivée et disjoncteurs max du tableau (noms Autodesk « Mains » / « Max #1 Pole Breakers » ; règle de contrôle = supposition)
                                        string c0 = tabT.Params.ContainsKey("Contrôle") ? tabT.Params["Contrôle"] : "absent";
                                        tabT.Params["Arrivée (A)"] = "0.5"; RecalculerCircuits(); string c1 = tabT.Params["Contrôle"];
                                        tabT.Params["Arrivée (A)"] = "100000"; tabT.Params["Disjoncteurs unipolaires max"] = "0"; RecalculerCircuits(); string c2 = tabT.Params["Contrôle"];
                                        tabT.Params["Disjoncteurs unipolaires max"] = "1"; RecalculerCircuits(); string c3 = tabT.Params["Contrôle"], po = tabT.Params["Pôles utilisés"];
                                        tabT.Params["Arrivée (A)"] = ""; tabT.Params["Disjoncteurs unipolaires max"] = ""; RecalculerCircuits();
                                        bool okC = c0 == "" && c1 == "Arrivée insuffisante" && c2 == "OK" && (Num(po) > 1 ? c3 == "Trop de disjoncteurs" : c3 == "OK") && tabT.Params["Contrôle"] == "";
                                        note("contrôle du tableau TGBT : sans limite '" + c0 + "', arrivée 0,5 A '" + c1 + "', arrivée large '" + c2 + "', max 1 pôle avec " + po + " pôles utilisés '" + c3 + "', retour sans limite '" + tabT.Params["Contrôle"] + "' : " + (okC ? "OK" : "ECHEC"));
                                    }
                                    {   // disjoncteur général (« MCB Rating » d'Autodesk), pouvoir de coupure et modifications ; contrôle = supposition
                                        bool pr = tabT.Params.ContainsKey("Disjoncteur général (A)") && tabT.Params.ContainsKey("Pouvoir de coupure (kA)") && tabT.Params.ContainsKey("Modifications");
                                        tabT.Params["Disjoncteur général (A)"] = "0.5"; RecalculerCircuits(); string mcb1 = tabT.Params["Contrôle"];
                                        tabT.Params["Disjoncteur général (A)"] = "100000"; RecalculerCircuits(); string mcb2 = tabT.Params["Contrôle"];
                                        tabT.Params["Disjoncteur général (A)"] = ""; RecalculerCircuits(); string mcb3 = tabT.Params["Contrôle"];
                                        note("disjoncteur général du tableau TGBT : paramètres présents " + pr + ", 0,5 A '" + mcb1 + "', large '" + mcb2 + "', retour sans limite '" + mcb3 + "' : " + (pr && mcb1 == "Disjoncteur général insuffisant" && mcb2 == "OK" && mcb3 == "" ? "OK" : "ECHEC"));
                                    }
                                    {   // nommage des circuits (aide Autodesk « Assign circuit names » : Standard, Panel Name, By Phase ; Prefixed supposé)
                                        try {
                                            bool pn = new[] { "Nommage des circuits", "Préfixe des circuits", "Séparateur de préfixe" }.All(k => tabT.Params.ContainsKey(k));
                                            var cn = _projet.Items.First(i => i.Genre == "circuit" && i.Valeur("Tableau") == "TGBT"); string num = cn.Valeur("Numéro de circuit");
                                            RecalculerCircuits(); string nStd = cn.Valeur("Nom du circuit");
                                            tabT.Params["Nommage des circuits"] = "Nom du tableau"; RecalculerCircuits(); string nTab = cn.Valeur("Nom du circuit");
                                            tabT.Params["Nommage des circuits"] = "Préfixé"; tabT.Params["Préfixe des circuits"] = "ZZ"; RecalculerCircuits(); string nPre = cn.Valeur("Nom du circuit");
                                            tabT.Params["Nommage des circuits"] = "Par phase"; RecalculerCircuits(); string nPh = cn.Valeur("Nom du circuit");
                                            tabT.Params["Nommage des circuits"] = "Standard"; tabT.Params["Préfixe des circuits"] = ""; RecalculerCircuits();
                                            bool okNm = pn && nStd == num && nTab == "TGBT-C" + num && nPre == "ZZ-" + num && nPh.Length >= 2 && "ABC".Contains(nPh[0])
                                                && NomCircuit("Par phase", "T", 7, "", "-", "L2", 3) == "B3" && NomCircuit("Préfixé", "T", 4, "P", ".", "L1", 1) == "P.4";
                                            note("nommage des circuits : standard '" + nStd + "', tableau '" + nTab + "', préfixé '" + nPre + "', par phase '" + nPh + "' : " + (okNm ? "OK" : "ECHEC"));
                                        } catch (Exception ex) { note("ECHEC bloc nommage des circuits : " + ex.GetType().Name + " " + ex.Message); }
                                    }
                                    {   // paramètres généraux du tableau (aide Autodesk « About Panel Properties » : Mounting, Enclosure, Schedule Header / Footer Notes)
                                        bool pg = new[] { "Montage", "Boîtier", "Notes d'en-tête", "Notes de pied" }.All(k => tabT.Params.ContainsKey(k));
                                        tabT.Params["Montage"] = "Encastré"; RecalculerCircuits();
                                        note("paramètres généraux du tableau TGBT : présents " + pg + ", valeur conservée '" + tabT.Params["Montage"] + "' : " + (pg && tabT.Params["Montage"] == "Encastré" ? "OK" : "ECHEC"));
                                        tabT.Params["Montage"] = "";
                                        {   // notes d'en-tête / de pied affichées dans le tableau de répartition d'un seul tableau
                                            tabT.Params["Notes d'en-tête"] = "NOTE HAUT 1\nNOTE HAUT 2"; tabT.Params["Notes de pied"] = "NOTE BAS";
                                            var ln = new Item { Genre = "liste", Nom = "Répartition notes test" }; ln.Params["Source"] = "Circuits"; ln.Params["Colonnes"] = "Tableau,Numéro de circuit"; ln.Params["Filtre (clé=valeur)"] = "Tableau=TGBT";
                                            var tn = new FenetreListe(_projet, ln).Tableau(); int nC = _projet.Items.Count(i => i.Genre == "circuit" && i.Valeur("Tableau") == "TGBT");
                                            bool okN = tn.Count == 1 + nC + 3 && tn[1][0] == "NOTE HAUT 1" && tn[2][0] == "NOTE HAUT 2" && tn[tn.Count - 1][0] == "NOTE BAS";
                                            ln.Params.Remove("Filtre (clé=valeur)"); var tn2 = new FenetreListe(_projet, ln).Tableau();
                                            bool okM = !tn2.Any(r => r[0] == "NOTE BAS") || _projet.Items.Where(i => i.Genre == "circuit").Select(i => i.Valeur("Tableau")).Distinct().Count() == 1;
                                            note("notes du tableau dans la répartition : " + tn.Count + " ligne(s) pour " + nC + " circuit(s) (attendu " + (1 + nC + 3) + ") ; sans filtre multi-tableaux : pas de notes " + okM + " : " + (okN && okM ? "OK" : "ECHEC"));
                                            tabT.Params["Notes d'en-tête"] = ""; tabT.Params["Notes de pied"] = "";
                                        }
                                        {   // résumé des charges par classification sous les circuits du tableau de répartition
                                            var lr = new Item { Genre = "liste", Nom = "Résumé charges test" }; lr.Params["Source"] = "Circuits"; lr.Params["Colonnes"] = "Tableau,Numéro de circuit"; lr.Params["Filtre (clé=valeur)"] = "Tableau=TGBT";
                                            var r0 = new FenetreListe(_projet, lr).Tableau(); lr.Params["Résumé des charges"] = "Oui"; var r1 = new FenetreListe(_projet, lr).Tableau();
                                            var rs = ResumeClassifications(_projet, "TGBT");
                                            bool okR = rs.Count >= 2 && r1.Count == r0.Count + rs.Count && rs[rs.Count - 1].StartsWith("Total : connectée " + tabT.Params["Charge apparente totale (VA)"] + " VA") && rs.All(x => r1.Any(r => r[0] == x));
                                            note("résumé des charges du tableau TGBT : " + rs.Count + " ligne(s), tableau " + r0.Count + " -> " + r1.Count + " ligne(s), dernière « " + (rs.Count > 0 ? rs[rs.Count - 1] : "") + " » : " + (okR ? "OK" : "ECHEC"));
                                        }
                                    }
                                    {   // alimentation entre tableaux (« Supply From » d'Autodesk ; cumul de l'aval = supposition) : TD0 alimente TGBT, puis boucle, puis amont inconnu
                                        var td0 = new Objet { Nom = "TD0", X = 5, Y = 0, Z = 0 }; td0.Params["Catégorie"] = "Équipements électriques"; _projet.Objets.Add(td0);
                                        tabT.Params["Alimenté par"] = "TD0"; RecalculerCircuits();
                                        string propre = tabT.Params["Charge apparente totale (VA)"], avalOk = td0.Params["Charge aval (VA)"], totOk = td0.Params["Charge totale avec aval (VA)"], ctlOk = tabT.Params["Contrôle de l'alimentation"];
                                        td0.Params["Alimenté par"] = "TGBT"; RecalculerCircuits(); string ctlB = tabT.Params["Contrôle de l'alimentation"], avB = td0.Params["Charge aval (VA)"];
                                        td0.Params["Alimenté par"] = ""; tabT.Params["Alimenté par"] = "Inconnu"; RecalculerCircuits(); string ctlI = tabT.Params["Contrôle de l'alimentation"];
                                        tabT.Params["Alimenté par"] = ""; RecalculerCircuits(); string ctlV = tabT.Params["Contrôle de l'alimentation"], avV = td0.Params["Charge aval (VA)"];
                                        _projet.Objets.Remove(td0); RecalculerCircuits();
                                        bool okA = avalOk == propre && totOk == propre && ctlOk == "OK" && ctlB == "Alimentation en boucle" && avB == "0" && ctlI == "Tableau amont introuvable" && ctlV == "" && avV == "0";
                                        note("alimentation des tableaux : aval de TD0 " + avalOk + " VA (attendu " + propre + "), total " + totOk + ", contrôle '" + ctlOk + "' ; boucle '" + ctlB + "' ; amont inconnu '" + ctlI + "' ; sans alimentation '" + ctlV + "' : " + (okA ? "OK" : "ECHEC"));
                                    }
                                    {   // phases du tableau : somme des 3 phases = charge totale ; exemple de l'aide Autodesk (« Current Calculations ») : couches 2160 / +900 / +396 VA
                                        double sPh = new[] { "L1", "L2", "L3" }.Sum(k => Num(tabT.Params.ContainsKey("Charge " + k + " (VA)") ? tabT.Params["Charge " + k + " (VA)"] : "0"));
                                        double totT = Num(tabT.Params.ContainsKey("Charge apparente totale (VA)") ? tabT.Params["Charge apparente totale (VA)"] : "0");
                                        note("phases du tableau TGBT : L1 " + (tabT.Params.ContainsKey("Charge L1 (VA)") ? tabT.Params["Charge L1 (VA)"] : "absent") + " VA, L2 " + (tabT.Params.ContainsKey("Charge L2 (VA)") ? tabT.Params["Charge L2 (VA)"] : "absent") + " VA, L3 " + (tabT.Params.ContainsKey("Charge L3 (VA)") ? tabT.Params["Charge L3 (VA)"] : "absent") + " VA ; somme " + sPh + " = total " + totT + " : " + (Math.Abs(sPh - totT) < 0.5 ? "OK" : "ECHEC"));
                                        Func<string, double, Item> mc = (ph, va) => { var it = new Item { Genre = "circuit", Nom = "x" }; it.Params["Phase"] = ph; it.Params["Charge apparente (VA)"] = va.ToString(Inv2); it.Params["Nombre de pôles"] = "1"; return it; };
                                        var rp = ChargesParPhase(new System.Collections.Generic.List<Item> { mc("L1", 3456), mc("L2", 3060), mc("L3", 2160) }, 120 * Math.Sqrt(3), true);
                                        note("courants par phase (exemple Autodesk, attendu L1 29.96 / L2 26.66 / L3 18.00 A) : L1 " + Math.Round(rp["L1"].Item2, 2) + " ; L2 " + Math.Round(rp["L2"].Item2, 2) + " ; L3 " + Math.Round(rp["L3"].Item2, 2) + " : " + (Math.Abs(rp["L1"].Item2 - 29.96) < 0.02 && Math.Abs(rp["L2"].Item2 - 26.66) < 0.02 && Math.Abs(rp["L3"].Item2 - 18) < 0.02 ? "OK" : "ECHEC"));
                                    }
                                    double iA = Num(cir.Valeur("Courant apparent (A)")), vdAtt = 7 * (0.0225 / Num(cir.Valeur("Section retenue (mm²)"))) * iA;
                                    note("câblage : longueur " + cir.Valeur("Longueur (m)") + " m (attendu 7), section retenue " + cir.Valeur("Section retenue (mm²)") + " mm², chute " + cir.Valeur("Chute de tension (V)") + " V = " + Math.Round(vdAtt, 2) + " (" + cir.Valeur("Chute de tension (%)") + " %), contrôle " + cir.Valeur("Contrôle") + " : " + (cir.Valeur("Longueur (m)") == "7" && Math.Abs(Num(cir.Valeur("Chute de tension (V)")) - Math.Round(vdAtt, 2)) < 0.011 ? "OK" : "ECHEC"));
                                    fams[1].Y = 4000; RecalculerCircuits();
                                    note("câblage long : longueur " + cir.Valeur("Longueur (m)") + " m, section " + cir.Valeur("Section retenue (mm²)") + " mm², chute " + cir.Valeur("Chute de tension (%)") + " % (attendu <= 3 avec la section choisie : " + (Num(cir.Valeur("Chute de tension (%)")) <= 3 ? "OK" : "ECHEC") + ")");
                                    _projet.Objets.Remove(tabT); fams[1].Y = 0; RecalculerCircuits();
                                } catch (Exception ex) { note("ECHEC bloc câblage : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // tableau de répartition : nomenclature à la source « Circuits » (une ligne par circuit, regroupée par tableau)
                                    var lc = new Item { Genre = "liste", Nom = "Tableau de répartition test" }; lc.Params["Source"] = "Circuits"; lc.Params["Colonnes"] = "Tableau,Numéro de circuit,Σ Charge apparente (VA)"; lc.Params["Regrouper par"] = "Tableau"; lc.Params["Détailler chaque instance"] = "Oui";
                                    var tc = new FenetreListe(_projet, lc).Tableau(); int nCir = _projet.Items.Count(i => i.Genre == "circuit");
                                    bool tous = _projet.Items.Where(i => i.Genre == "circuit").All(i => tc.Any(r => r.Contains(i.Valeur("Numéro de circuit"))));
                                    note("tableau de répartition : " + tc.Count + " ligne(s) pour " + nCir + " circuit(s) ; chaque circuit listé " + tous + " (True)");
                                } catch (Exception ex) { note("ECHEC bloc tableau de répartition : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // facteurs de demande : classification de charge constante, puis par charge
                                    string typ = cir.Valeur("Type de système"); var cl = new Item { Genre = "classification", Nom = typ }; cl.Params["Méthode"] = "Constante"; cl.Params["Facteur de demande (%)"] = "50"; _projet.Items.Add(cl); RecalculerCircuits();
                                    note("facteur de demande constant (classification « " + typ + " ») : charge " + cir.Valeur("Charge apparente (VA)") + " VA, facteur " + cir.Valeur("Facteur de demande (%)") + " % (50), charge estimée " + cir.Valeur("Charge estimée (VA)") + " VA (attendu la moitié)");
                                    cl.Params["Méthode"] = "Par charge"; cl.Params["Tranches (VA=%)"] = "0=100;50=80"; RecalculerCircuits();
                                    double totCl = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == cir.Valeur("Tableau") && i.Valeur("Type de système") == typ).Sum(i => Num(i.Valeur("Charge apparente (VA)")));
                                    note("facteur de demande par charge : total " + totCl + " VA, facteur " + cir.Valeur("Facteur de demande (%)") + " % (attendu " + (totCl >= 50 ? 80 : 100) + ")");
                                    var ob = _projet.Objets.FirstOrDefault(o => o.Params.ContainsKey("Circuit") && o.Params["Circuit"] == cir.Nom);
                                    note("appareil du circuit : charge " + (ob == null ? "?" : ob.Params["Charge apparente (VA)"]) + " VA, estimée " + (ob == null ? "?" : ob.Params.ContainsKey("Charge estimée (VA)") ? ob.Params["Charge estimée (VA)"] : "absente") + " VA");
                                    _projet.Items.Remove(cl); RecalculerCircuits();
                                    note("sans classification : facteur " + cir.Valeur("Facteur de demande (%)") + " % (attendu 100), charge estimée " + cir.Valeur("Charge estimée (VA)") + " VA = charge " + cir.Valeur("Charge apparente (VA)"));
                                } catch (Exception ex) { note("ECHEC bloc classification de charge constante, puis : " + ex.GetType().Name + " " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim()))); }
                                try {   // facteur de puissance : puissance active = charge apparente x facteur ; courant actif = puissance active / tension (x racine de 3 en triphasé)
                                    cir.Params["Facteur de puissance"] = "0,8"; RecalculerCircuits();
                                    double vaP = Num(cir.Valeur("Charge apparente (VA)")), wP = Num(cir.Valeur("Puissance active (W)")), uP = Math.Max(1, Num(cir.Valeur("Tension (V)", "230")));
                                    double iaP = Num(cir.Valeur("Courant actif (A)")), attI = vaP * 0.8 / (cir.Valeur("Nombre de pôles", "1") == "3" ? uP * Math.Sqrt(3) : uP);
                                    var tabP = _projet.Objets.FirstOrDefault(o => EstTableau(o) && o.Nom == cir.Valeur("Tableau")); bool tabPCree = false;
                                    if (tabP == null) { tabP = new Objet { Nom = cir.Valeur("Tableau"), X = 0, Y = 0, Z = 0 }; tabP.Params["Catégorie"] = "Équipements électriques"; _projet.Objets.Add(tabP); tabPCree = true; RecalculerCircuits(); }
                                    double sommeW = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == cir.Valeur("Tableau") && !EstReserve(i)).Sum(i => Num(i.Valeur("Puissance active (W)")));
                                    note("facteur de puissance 0,8 : " + vaP + " VA -> " + wP + " W (attendu " + Math.Round(vaP * 0.8, 1) + "), courant actif " + iaP + " A (attendu " + Math.Round(attI, 2) + "), total tableau " + (tabP != null && tabP.Params.ContainsKey("Puissance active totale (W)") ? tabP.Params["Puissance active totale (W)"] : "absent") + " W (somme des circuits " + Math.Round(sommeW, 1) + ")");
                                    if (tabPCree) _projet.Objets.Remove(tabP);
                                    cir.Params["Facteur de puissance"] = ""; RecalculerCircuits();
                                    note("sans facteur : " + cir.Valeur("Puissance active (W)") + " W (attendu " + cir.Valeur("Charge apparente (VA)") + ", facteur de départ 1)");
                                } catch (Exception ex) { note("ECHEC bloc facteur de puissance : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // charge apparente par phase du circuit : 1 phase = tout sur la phase, « L1-L2-L3 » = un tiers chacune, somme = charge apparente
                                    string phAv = cir.Valeur("Phase"), polAv = cir.Valeur("Nombre de pôles", "1");
                                    cir.Params["Phase"] = "L2"; cir.Params["Nombre de pôles"] = "1"; RecalculerCircuits();
                                    double vaQ = Num(cir.Valeur("Charge apparente (VA)")), q1 = Num(cir.Valeur("Charge apparente L1 (VA)")), q2 = Num(cir.Valeur("Charge apparente L2 (VA)")), q3 = Num(cir.Valeur("Charge apparente L3 (VA)"));
                                    note("charge par phase sur L2 : L1 " + q1 + ", L2 " + q2 + ", L3 " + q3 + " VA (attendu 0 / " + vaQ + " / 0) : " + (q1 == 0 && q3 == 0 && Math.Abs(q2 - vaQ) < 0.11 ? "OK" : "ECART"));
                                    cir.Params["Phase"] = "L1-L2-L3"; RecalculerCircuits();
                                    q1 = Num(cir.Valeur("Charge apparente L1 (VA)")); q2 = Num(cir.Valeur("Charge apparente L2 (VA)")); q3 = Num(cir.Valeur("Charge apparente L3 (VA)"));
                                    note("charge par phase L1-L2-L3 : " + q1 + " / " + q2 + " / " + q3 + " VA (attendu " + Math.Round(vaQ / 3, 1) + " chacune) : " + (Math.Abs(q1 + q2 + q3 - vaQ) < 0.31 && Math.Abs(q1 - q2) < 0.11 ? "OK" : "ECART"));
                                    cir.Params["Phase"] = phAv; cir.Params["Nombre de pôles"] = polAv; RecalculerCircuits();
                                } catch (Exception ex) { note("ECHEC bloc charge par phase du circuit : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // état du facteur de puissance : Retard (défaut) / Avance, libellé sans effet sur le calcul
                                    var dEtat = Schemas.Pour("circuit").FirstOrDefault(d => d.Cle == "État du facteur de puissance");
                                    bool defOk = dEtat != null && dEtat.Defaut == "Retard" && dEtat.Choix != null && dEtat.Choix.SequenceEqual(new[] { "Retard", "Avance" });
                                    cir.Params["Facteur de puissance"] = "0,8"; cir.Params["État du facteur de puissance"] = "Retard"; RecalculerCircuits(); string wR = cir.Valeur("Puissance active (W)");
                                    cir.Params["État du facteur de puissance"] = "Avance"; RecalculerCircuits(); string wA = cir.Valeur("Puissance active (W)");
                                    cir.Params["Facteur de puissance"] = ""; cir.Params.Remove("État du facteur de puissance"); RecalculerCircuits();
                                    note("état du facteur de puissance : défaut " + (dEtat == null ? "absent" : dEtat.Defaut) + ", puissance active Retard " + wR + " W / Avance " + wA + " W : " + (defOk && wR == wA ? "OK" : "ECART"));
                                } catch (Exception ex) { note("ECHEC bloc état du facteur de puissance : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // cadre du circuit : calibre au-dessus du cadre = contrôle « Calibre supérieur au cadre »
                                    string calAvant = cir.Valeur("Calibre (A)"), cadAvant = cir.Valeur("Cadre (A)"), cal0 = Num(calAvant) > 0 ? calAvant : "16";
                                    cir.Params["Calibre (A)"] = (Num(cal0) + 100).ToString("0", Inv2); cir.Params["Cadre (A)"] = cal0; RecalculerCircuits();
                                    string c1 = cir.Valeur("Contrôle");
                                    cir.Params["Cadre (A)"] = (Num(cal0) + 200).ToString("0", Inv2); RecalculerCircuits();
                                    string c2 = cir.Valeur("Contrôle");
                                    cir.Params["Cadre (A)"] = ""; RecalculerCircuits();
                                    string c3 = cir.Valeur("Contrôle");
                                    cir.Params["Calibre (A)"] = calAvant; cir.Params["Cadre (A)"] = cadAvant; RecalculerCircuits();
                                    note("cadre du circuit : calibre > cadre -> « " + c1 + " » (attendu Calibre supérieur au cadre : " + (c1 == "Calibre supérieur au cadre") + ") ; calibre <= cadre -> « " + c2 + " » (" + (c2 != "Calibre supérieur au cadre") + ") ; sans cadre -> « " + c3 + " » (" + (c3 != "Calibre supérieur au cadre") + ")");
                                } catch (Exception ex) { note("ECHEC bloc cadre du circuit : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // conducteurs du circuit : phase = pôles, neutre et terre vides = 1, total = somme
                                    string pAv = cir.Valeur("Nombre de pôles", "1"), nAv = cir.Valeur("Conducteurs de neutre"), tAv = cir.Valeur("Conducteurs de terre");
                                    cir.Params["Nombre de pôles"] = "2"; cir.Params["Conducteurs de neutre"] = ""; cir.Params["Conducteurs de terre"] = ""; RecalculerCircuits();
                                    string k1 = cir.Valeur("Conducteurs de phase") + "/" + cir.Valeur("Nombre de conducteurs");
                                    cir.Params["Conducteurs de neutre"] = "0"; cir.Params["Conducteurs de terre"] = "2"; RecalculerCircuits();
                                    string k2 = cir.Valeur("Conducteurs de phase") + "/" + cir.Valeur("Nombre de conducteurs");
                                    cir.Params["Nombre de pôles"] = pAv; cir.Params["Conducteurs de neutre"] = nAv; cir.Params["Conducteurs de terre"] = tAv; RecalculerCircuits();
                                    note("conducteurs du circuit : 2 pôles, neutre/terre vides -> " + k1 + " (attendu 2/4 : " + (k1 == "2/4") + ") ; neutre 0, terre 2 -> " + k2 + " (attendu 2/4 : " + (k2 == "2/4") + ")");
                                } catch (Exception ex) { note("ECHEC bloc conducteurs du circuit : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // lignes en parallèle : la chute de tension est divisée, le nombre de conducteurs multiplié
                                    string lAv = cir.Valeur("Lignes en parallèle"), sAv = cir.Valeur("Section (mm²)");
                                    cir.Params["Section (mm²)"] = "1,5"; cir.Params["Lignes en parallèle"] = "1"; RecalculerCircuits();
                                    string t1 = cir.Valeur("Nombre de conducteurs"); double nl1 = Lignes(cir), v1 = ChuteTension(10, 1.5, 16 / nl1);
                                    cir.Params["Lignes en parallèle"] = "2"; RecalculerCircuits();
                                    string t2 = cir.Valeur("Nombre de conducteurs"); double nl2 = Lignes(cir), v2 = ChuteTension(10, 1.5, 16 / nl2);
                                    cir.Params["Lignes en parallèle"] = lAv; cir.Params["Section (mm²)"] = sAv; RecalculerCircuits();
                                    bool okV = nl2 == 2 && Math.Abs(v2 - v1 / 2) <= 1e-9, okT = int.Parse(t2) == 2 * int.Parse(t1);
                                    note("lignes en parallèle (le circuit de test n'a pas de longueur : chute testée sur 10 m, 16 A) : chute " + v1 + " -> " + v2 + " V (attendu moitié : " + okV + ") ; conducteurs " + t1 + " -> " + t2 + " (attendu double : " + okT + ")");
                                } catch (Exception ex) { note("ECHEC bloc lignes en parallèle : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // matériau du conducteur : l'aluminium chute plus que le cuivre à section égale
                                    string mAv = cir.Valeur("Matériau du conducteur", "Cuivre");
                                    cir.Params["Matériau du conducteur"] = "Cuivre"; double rCu = Resistivite(cir), vCu = ChuteTension(10, 1.5, 16, rCu);
                                    cir.Params["Matériau du conducteur"] = "Aluminium"; double rAl = Resistivite(cir), vAl = ChuteTension(10, 1.5, 16, rAl);
                                    cir.Params["Matériau du conducteur"] = mAv; RecalculerCircuits();
                                    note("matériau du conducteur : chute sur 10 m, 1,5 mm², 16 A : cuivre " + Math.Round(vCu, 3) + " V, aluminium " + Math.Round(vAl, 3) + " V (attendu 2,4 puis 3,84 : " + (Math.Abs(vCu - 2.4) < 1e-9 && Math.Abs(vAl - 3.84) < 1e-9) + ")");
                                } catch (Exception ex) { note("ECHEC bloc matériau du conducteur : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // charge au-dessus de 80 % du calibre : contrôle « Charge > 80 % du calibre »
                                    string calA = cir.Valeur("Calibre (A)"); double iA = Num(cir.Valeur("Courant apparent (A)"));
                                    double cA = iA > 0 ? CalibreAuto(iA) : 0;
                                    cir.Params["Calibre (A)"] = (iA / 0.9).ToString("0.######", Inv2); RecalculerCircuits(); string d1 = cir.Valeur("Contrôle");
                                    cir.Params["Calibre (A)"] = (iA / 0.7).ToString("0.######", Inv2); RecalculerCircuits(); string d2 = cir.Valeur("Contrôle");
                                    cir.Params["Calibre (A)"] = calA; RecalculerCircuits();
                                    bool okD = iA > 0 && d1 == "Charge > 80 % du calibre" && d2 != "Charge > 80 % du calibre" && Charge80(10, 12) && !Charge80(9.6, 12) && !Charge80(5, 0) && cA * 0.8 >= iA;
                                    note("charge > 80 % du calibre : courant " + iA + " A, calibre 90 % -> « " + d1 + " », calibre 70 % -> « " + d2 + " », calibre de départ " + cA + " A : " + (okD ? "OK" : "ECHEC"));
                                } catch (Exception ex) { note("ECHEC bloc charge 80 % : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // réserves : emplacement sans appareil, compté dans les totaux seulement si le tableau le demande
                                    var tabR = new Objet { Nom = "TGBT", X = 0, Y = 0, Z = 0 }; tabR.Params["Catégorie"] = "Équipements électriques"; _projet.Objets.Add(tabR);
                                    RecalculerCircuits(); double avant = Num(tabR.Params.ContainsKey("Charge apparente totale (VA)") ? tabR.Params["Charge apparente totale (VA)"] : "0");
                                    var res = CreerReserve("TGBT", 460); RecalculerCircuits();
                                    bool survit = _projet.Items.Contains(res), numOk = res.Valeur("Numéro de circuit").Length > 0 && res.Nom == "TGBT-" + res.Valeur("Numéro de circuit");
                                    double sans = Num(tabR.Params["Charge apparente totale (VA)"]);
                                    tabR.Params["Inclure les réserves dans les totaux"] = "Oui"; RecalculerCircuits();
                                    double avec = Num(tabR.Params["Charge apparente totale (VA)"]);
                                    note("réserve " + res.Nom + " : survit au recalcul " + survit + " (True), numéro libre " + numOk + " (True), charge " + res.Valeur("Charge apparente (VA)") + " VA (460), courant " + res.Valeur("Courant apparent (A)") + " A (2), contrôle " + res.Valeur("Contrôle")
                                        + " ; totaux du tableau : sans réserves " + sans + " (attendu " + avant + "), avec réserves " + avec + " (attendu " + (avant + 460) + ") : " + (survit && numOk && sans == avant && avec == avant + 460 ? "OK" : "ECHEC"));
                                    _projet.Items.Remove(res); _projet.Objets.Remove(tabR); RecalculerCircuits();
                                } catch (Exception ex) { note("ECHEC bloc réserve : " + ex.GetType().Name + " " + ex.Message); }
                                try {   // rééquilibrage des phases : un circuit verrouillé ne bouge pas
                                    var tabE = new Objet { Nom = "TEQ", X = 0, Y = 0, Z = 0 }; tabE.Params["Catégorie"] = "Équipements électriques"; _projet.Objets.Add(tabE);
                                    var eq = new System.Collections.Generic.List<Item>(); var appE = new System.Collections.Generic.List<Objet>();
                                    foreach (int va in new[] { 1000, 800, 600, 400, 300, 200 })
                                    {
                                        var ob = new Objet { Nom = "app" + va, X = va / 100.0, Y = 0, Z = 0 }; ob.Params["Catégorie"] = "Appareillage"; ob.Params["Charge apparente (VA)"] = va.ToString();
                                        _projet.Objets.Add(ob); appE.Add(ob);
                                        eq.Add(CreerCircuit(new System.Collections.Generic.List<Objet> { ob }, "TEQ"));
                                    }
                                    foreach (Item ce in eq) { ce.Params["Phase"] = "L1"; DiffuserItem(ce); }   // tout sur L1 : écart maximal
                                    RecalculerCircuits();
                                    eq[5].Params["Verrouillé"] = "Oui";   // 200 VA reste sur L1
                                    var r = Reequilibrer("TEQ");
                                    var ph = new System.Collections.Generic.Dictionary<string, double> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
                                    foreach (Item ce in eq) ph[ce.Valeur("Phase")] += Num(ce.Valeur("Charge apparente (VA)"));
                                    double ecartF = ph.Values.Max() - ph.Values.Min();
                                    var r2 = Reequilibrer("TEQ");
                                    bool ok = r.Item1 == 3300 && r.Item2 < r.Item1 && Math.Abs(ecartF - r.Item2) < 0.5 && eq[5].Valeur("Phase") == "L1" && r2.Item2 == r2.Item1;
                                    note("rééquilibrage TEQ : écart " + r.Item1 + " → " + r.Item2 + " VA (phases " + ph["L1"] + " / " + ph["L2"] + " / " + ph["L3"] + "), verrouillé resté sur " + eq[5].Valeur("Phase") + " (L1), 2e passage sans changement " + (r2.Item2 == r2.Item1) + " : " + (ok ? "OK" : "ECHEC"));
                                    foreach (Item ce in eq) _projet.Items.Remove(ce); foreach (Objet ob in appE) _projet.Objets.Remove(ob); _projet.Objets.Remove(tabE); RecalculerCircuits();
                                } catch (Exception ex) { note("ECHEC bloc rééquilibrage : " + ex.GetType().Name + " " + ex.Message); }
                                { var pls = _projet.Items.FirstOrDefault(i => i.Genre == "planche");
                                  if (pls != null) { pls.Params["Vues placées"] = (pls.Valeur("Vues placées") + ", " + lt.Nom).Trim(' ', ','); var pl2 = PlacementsDe(pls); var tab = TableauListe(lt);
                                    note("nomenclature sur planche : " + pl2.Count(r => r.Id == lt.Id) + " placement(s), tableau " + tab.Count + " lignes x " + tab[0].Length + " colonnes");
                                    var fp = new FenetrePlanche(this, pls); fp.ExporterPour(Path.Combine(sortie, "planche-liste.pdf")); note("planche avec nomenclature : PDF " + new FileInfo(Path.Combine(sortie, "planche-liste.pdf")).Length + " octets"); fp.Close(); } }
                            { string ifc = Ifc.Exporter(_projet, "autotest"); File.WriteAllText(Path.Combine(sortie, "test.ifc"), ifc, new System.Text.UTF8Encoding(false));
                              note("ifc : " + ifc.Length + " octets, " + ifc.Split('\n').Length + " lignes, " + System.Text.RegularExpressions.Regex.Matches(ifc, "IFCWALL\\(").Count + " murs, " + System.Text.RegularExpressions.Regex.Matches(ifc, "IFCCABLECARRIERSEGMENT\\(").Count + " chemins de câbles, " + System.Text.RegularExpressions.Regex.Matches(ifc, "IFCBUILDINGSTOREY\\(").Count + " niveaux");
                              Func<string, int> cn = k => System.Text.RegularExpressions.Regex.Matches(ifc, k + "\\(").Count;
                              var defs = new System.Collections.Generic.HashSet<string>(System.Text.RegularExpressions.Regex.Matches(ifc, "^#(\\d+)=", System.Text.RegularExpressions.RegexOptions.Multiline).Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value));
                              int cassees = System.Text.RegularExpressions.Regex.Matches(ifc, "#(\\d+)").Cast<System.Text.RegularExpressions.Match>().Count(m => !defs.Contains(m.Groups[1].Value));
                              note("ifc types de conduits/chemins : " + cn("IFCCABLECARRIERSEGMENTTYPE") + " type(s) (attendu >= 1), CONDUITSEGMENT " + System.Text.RegularExpressions.Regex.Matches(ifc, "IFCCABLECARRIERSEGMENTTYPE\\([^\\n]*CONDUITSEGMENT").Count + " (attendu >= 1 si la maquette a des conduits)");
                              note("ifc pièces/ouvertures : " + cn("IFCSPACE") + " pièces (IfcSpace), " + cn("IFCDOOR") + " portes, " + cn("IFCWINDOW") + " fenêtres, " + cn("IFCOPENINGELEMENT") + " ouvertures, " + cn("IFCRELVOIDSELEMENT") + " liaisons mur-ouverture, " + cn("IFCRELFILLSELEMENT") + " remplissages, références cassées : " + cassees);
                              note("ifc quantités : " + cn("IFCELEMENTQUANTITY") + " jeux, " + cn("IFCQUANTITYLENGTH") + " longueurs, " + cn("IFCQUANTITYAREA") + " surfaces, " + cn("IFCQUANTITYVOLUME") + " volumes (attendu : un jeu par mur et dalle exportés), références cassées " + cassees);
                              note("ifc appareillage : " + cn("IFCOUTLET") + " prises (POWEROUTLET " + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.POWEROUTLET\\.").Count + "), " + cn("IFCSWITCHINGDEVICE") + " interrupteurs (TOGGLESWITCH " + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.TOGGLESWITCH\\.").Count + "), références cassées " + cassees);
                              { int av = _projet.Objets.Count; string bilanDxf = ImporterDxfTexte("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n6\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLINE\n8\nTEST\n10\n0\n20\n0\n11\n2\n21\n0\n0\nLWPOLYLINE\n8\nTEST\n90\n3\n70\n1\n10\n0\n20\n0\n10\n1\n20\n0\n10\n1\n20\n1\n0\nTEXT\n8\nTEST\n10\n0\n20\n0\n1\nx\n0\nENDSEC\n0\nEOF\n"); note("import DXF : " + (_projet.Objets.Count - av) + " ligne(s) créée(s) (attendu 4 : 1 ligne + 3 côtés), " + bilanDxf); }
                              { var tx = ExportTexte.Ecrire(new System.Collections.Generic.List<string[]> { new[] { "A", "B;C" }, new[] { "x\"y", "2" } }, "Point-virgule", "Guillemet"); note("export texte : " + (tx == "\"A\";\"B;C\"\r\n\"x\"\"y\";\"2\"\r\n" ? "OK" : "ECART " + tx)); }
                              note("ifc chemins de câbles : " + cn("IFCCABLECARRIERSEGMENT") + " tronçons (" + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.CABLELADDERSEGMENT\\.").Count + " en échelle), " + cn("IFCCABLECARRIERFITTING") + " raccords (coudes " + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.BEND\\.").Count + ", tés " + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.TEE\\.").Count + ", transitions " + System.Text.RegularExpressions.Regex.Matches(ifc, "\\.TRANSITION\\.").Count + "), références cassées " + cassees); 
                              { int nq = _projet.Objets.Count(o => o.EstCdc && o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Quadrillages" && Math.Abs(o.X2 - o.X) + Math.Abs(o.Y2 - o.Y) > 1e-6);
                                note("ifc quadrillages : " + cn("IFCGRID") + " IfcGrid (attendu " + (nq > 0 ? 1 : 0) + "), " + cn("IFCGRIDAXIS") + " axes (attendu " + nq + "), aucun quadrillage en volume = " + (System.Text.RegularExpressions.Regex.Matches(ifc, "IFCBUILDINGELEMENTPROXY\\([^\\n]*'Quadrillage").Count == 0) + ""); }
                              note("ifc circuits : " + cn("IFCDISTRIBUTIONCIRCUIT") + " circuit(s) IFC pour " + _projet.Items.Count(x => x.Genre == "circuit") + " circuit(s) du projet, " + cn("IFCRELASSIGNSTOGROUP") + " affectations, " + cn("IFCRELSERVICESBUILDINGS") + " liaisons au bâtiment, références cassées " + cassees);
                            }
                            }
                            {   // informations du projet (cartouche) : sans élément aucune ligne, puis seulement les champs renseignés, dans l'ordre
                                var pi = new Projet { Nom = "infos-projet" };
                                int avant = InfosProjet.Lignes(pi).Count;
                                var ii = new Item { Genre = InfosProjet.Genre, Nom = "Informations du projet" };
                                ii.Params["Client"] = "Mairie de Test"; ii.Params["Numéro du projet"] = "P-042"; ii.Params["Adresse"] = "  "; ii.Params["Statut du projet"] = "APD";
                                pi.Items.Add(ii);
                                var lp = InfosProjet.Lignes(pi);
                                string ordre = string.Join(" > ", lp.Select(x => x[0] + "=" + x[1]));
                                bool ok = avant == 0 && lp.Count == 3 && ordre == "Numéro du projet=P-042 > Client=Mairie de Test > Statut du projet=APD" && Schemas.Pour("infosprojet").Count >= 6 && Lexique.De("infosprojet").Singulier == "Informations du projet";
                                note("infos projet : " + (ok ? "OK" : "ECHEC") + " (sans élément : " + avant + " ligne(s), attendu 0 ; avec : " + lp.Count + " (3) ; ordre : " + ordre + ")");
                            }
                            {   // quantités de base d'un toit (Qto_RoofBaseQuantities) : toit 5 x 4 x 0,2 m
                                var mto = new Projet { Nom = "ifc-toit" };
                                mto.Objets.Add(new Objet { Nom = "Toit", Dossier = "RDC/Toits", LX = 5, LY = 4, LZ = 0.2, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Toits" }, { "Niveau", "RDC" } } });
                                var ifcTo = Ifc.Exporter(mto, "toit");
                                Func<string, int> cto = k => System.Text.RegularExpressions.Regex.Matches(ifcTo, k).Count;
                                { var mtp = new Projet { Nom = "ifc-toit-pset" }; var tp = Cloner(mto.Objets[0]); tp.Params["Porteur"] = "Oui"; tp.Params["Résistance au feu"] = "REI 60"; mtp.Objets.Add(tp); var ifcTp = Ifc.Exporter(mtp, "toit-pset");
                                  note("ifc toit : Pset_RoofCommon " + System.Text.RegularExpressions.Regex.Matches(ifcTp, "'Pset_RoofCommon'").Count + " (attendu 1), LoadBearing vrai : " + System.Text.RegularExpressions.Regex.Matches(ifcTp, "'LoadBearing',\\$,IFCBOOLEAN\\(\\.T\\.\\)").Count + " (1), FireRating REI 60 : " + ifcTp.Contains("IFCLABEL('REI 60')")); }
                                note("ifc quantités toit : Qto_RoofBaseQuantities " + cto("'Qto_RoofBaseQuantities'") + " (attendu 1), GrossArea 20 : " + cto("'GrossArea',\\$,\\$,20[.,]") + " (1), NetArea 20 : " + cto("'NetArea',\\$,\\$,20[.,]") + " (1), ProjectedArea 20 : " + cto("'ProjectedArea',\\$,\\$,20[.,]") + " (1)");
                            }
                            {   // quantités de base d'un plafond (Qto_CoveringBaseQuantities) : plafond 4 x 3 x 0,1 m
                                var mpl = new Projet { Nom = "ifc-plafond" };
                                mpl.Objets.Add(new Objet { Nom = "Plafond", Dossier = "RDC/Plafonds", LX = 4, LY = 3, LZ = 0.1, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Plafonds" }, { "Niveau", "RDC" } } });
                                var ifcPl = Ifc.Exporter(mpl, "plafond");
                                Func<string, int> cpl = k => System.Text.RegularExpressions.Regex.Matches(ifcPl, k).Count;
                                note("ifc quantités plafond : Qto_CoveringBaseQuantities " + cpl("'Qto_CoveringBaseQuantities'") + " (attendu 1), GrossArea 12 : " + cpl("'GrossArea',\\$,\\$,12[.,]") + " (1), NetArea 12 : " + cpl("'NetArea',\\$,\\$,12[.,]") + " (1), Width 0,1 : " + cpl("'Width',\\$,\\$,0\\.1[,0]") + " (1)");
                            }
                            {
                                var mp = new Projet { Nom = "ifc-classes" };
                                foreach (var cat in new[] { "Sols", "Plafonds", "Toits", "Poteaux" })
                                    mp.Objets.Add(new Objet { Nom = cat, Dossier = "RDC/" + cat, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", cat }, { "Niveau", "RDC" } } });
                                var ifcK = Ifc.Exporter(mp, "classes");
                                Func<string, int> ck = k => System.Text.RegularExpressions.Regex.Matches(ifcK, k).Count;
                                note("ifc classes : IFCSLAB FLOOR " + ck("IFCSLAB\\([^\\n]*\\.FLOOR\\.") + ", IFCCOVERING CEILING " + ck("IFCCOVERING\\([^\\n]*\\.CEILING\\.") + ", IFCROOF FLAT_ROOF " + ck("IFCROOF\\([^\\n]*\\.FLAT_ROOF\\.") + ", IFCCOLUMN COLUMN " + ck("IFCCOLUMN\\([^\\n]*\\.COLUMN\\.") + " (attendu 1 de chaque)");
                                note("ifc plafond : Pset_CoveringCommon " + ck("'Pset_CoveringCommon'") + " (attendu 1), IsExternal " + ck("'IsExternal'") + " (attendu 4 : sol, plafond, toit, poteau)");
                            }
                            {
                                var mt = new Projet { Nom = "ifc-types" };
                                Func<string, string, string, string, Objet> mk = (nom, cat, typ, fam) => { var ob = new Objet { Nom = nom, Dossier = "RDC/" + cat, LX = 4, LY = 0.2, LZ = 2.8, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", cat }, { "Niveau", "RDC" } } }; if (typ != null) ob.Params["Type"] = typ; if (fam != null) ob.Params["Famille"] = fam; return ob; };
                                mt.Objets.Add(mk("M1", "Murs", "Générique - 200 mm", "Mur de base")); mt.Objets.Add(mk("M2", "Murs", "Générique - 200 mm", "Mur de base")); mt.Objets.Add(mk("M3", "Murs", "Générique - 100 mm", "Mur de base"));
                                mt.Objets.Add(mk("S1", "Sols", "Dalle 20", null)); mt.Objets.Add(mk("P1", "Portes", null, "Porte simple")); mt.Objets.Add(mk("F1", "Fenêtres", null, "Fenêtre simple"));
                                var ifcT = Ifc.Exporter(mt, "types");
                                Func<string, int> ct = k => System.Text.RegularExpressions.Regex.Matches(ifcT, k).Count;
                                note("ifc types : IFCWALLTYPE " + ct("IFCWALLTYPE\\(") + " (attendu 2), IFCSLABTYPE " + ct("IFCSLABTYPE\\(") + " (1), IFCDOORTYPE " + ct("IFCDOORTYPE\\(") + " (1), IFCWINDOWTYPE " + ct("IFCWINDOWTYPE\\(") + " (1), IFCRELDEFINESBYTYPE " + ct("IFCRELDEFINESBYTYPE\\(") + " (5)");
                                note("ifc quantités porte/fenêtre : Qto_DoorBaseQuantities " + ct("Qto_DoorBaseQuantities") + " (attendu 1), Qto_WindowBaseQuantities " + ct("Qto_WindowBaseQuantities") + " (attendu 1), surface 4 x 2,8 = 11,2 présente = " + ifcT.Contains("IFCQUANTITYAREA('Area',$,$,11.2"));
                            }
                            {
                                var mm = new Projet { Nom = "ifc-materiaux" };
                                Func<string, string, Objet> mk2 = (nom, mat) => { var ob = new Objet { Nom = nom, Dossier = "RDC/Murs", LX = 4, LY = 0.2, LZ = 2.8, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Murs" }, { "Niveau", "RDC" } } }; if (mat != null) ob.Params["Matériau"] = mat; return ob; };
                                mm.Objets.Add(mk2("M1", "Béton")); mm.Objets.Add(mk2("M2", "Béton")); mm.Objets.Add(mk2("M3", "Brique")); mm.Objets.Add(mk2("M4", null));
                                var ifcM = Ifc.Exporter(mm, "materiaux");
                                Func<string, int> cm = x => System.Text.RegularExpressions.Regex.Matches(ifcM, x).Count;
                                note("ifc matériaux : IFCMATERIAL " + cm("IFCMATERIAL\\(") + " (attendu 2), IFCRELASSOCIATESMATERIAL " + cm("IFCRELASSOCIATESMATERIAL\\(") + " (2)");
                            }
                            {
                                var mp = new Projet { Nom = "ifc-pset" };
                                mp.Objets.Add(new Objet { Nom = "Mur A", Dossier = "RDC/Murs", LX = 4, LY = 0.2, LZ = 2.7, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Murs" }, { "Niveau", "RDC" }, { "Type", "Mur 20" }, { "Fonction", "Extérieur" }, { "Porteur", "Oui" }, { "Résistance au feu", "REI60" } } });
                                mp.Objets.Add(new Objet { Nom = "Dalle A", Dossier = "RDC/Sols", LX = 4, LY = 4, LZ = 0.2, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Sols" }, { "Niveau", "RDC" } } });
                                var ifcP = Ifc.Exporter(mp, "pset");
                                Func<string, int> cp = x => System.Text.RegularExpressions.Regex.Matches(ifcP, x).Count;
                                note("ifc pset : Pset_WallCommon " + cp("Pset_WallCommon") + " (1), Pset_SlabCommon " + cp("Pset_SlabCommon") + " (1), IsExternal vrai " + cp("'IsExternal',\\$,IFCBOOLEAN\\(\\.T\\.\\)") + " (1), IsExternal faux " + cp("'IsExternal',\\$,IFCBOOLEAN\\(\\.F\\.\\)") + " (1), LoadBearing vrai " + cp("'LoadBearing',\\$,IFCBOOLEAN\\(\\.T\\.\\)") + " (1), FireRating REI60 " + cp("'FireRating',\\$,IFCLABEL\\('REI60'") + " (1), Reference " + cp("'Reference',\\$,IFCIDENTIFIER\\('Mur 20'") + " (1)");
                            }
                            {
                                var mq = new Projet { Nom = "ifc-pieces-qto" };
                                mq.Objets.Add(new Objet { Nom = "Salon", Dossier = "RDC/Pièces", Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Pièces" }, { "Niveau", "RDC" }, { "Numéro", "1" }, { "Département", "Séjour" }, { "Contour", "0,0;4,0;4,6;0,6" }, { "Hauteur (m)", "3" } } });
                                var ifcQ = Ifc.Exporter(mq, "pieces-qto");
                                Func<string, int> cq = x => System.Text.RegularExpressions.Regex.Matches(ifcQ, x).Count;
                                note("ifc quantités pièce : IFCELEMENTQUANTITY Qto_SpaceBaseQuantities " + cq("Qto_SpaceBaseQuantities") + " (attendu 1), GrossFloorArea 24 : " + cq("'GrossFloorArea',\\$,\\$,24\\.") + " (1), GrossPerimeter 20 : " + cq("'GrossPerimeter',\\$,\\$,20\\.") + " (1), GrossVolume 72 : " + cq("'GrossVolume',\\$,\\$,72\\.") + " (1), Height 3 : " + cq("'Height',\\$,\\$,3\\.") + " (1)");
                                note("ifc pset pièce : Pset_SpaceCommon " + cq("Pset_SpaceCommon") + " (1), Reference 1 : " + cq("'Reference',\\$,IFCIDENTIFIER\\('1'\\)") + " (1), Category (département) : " + cq("'Category',\\$,IFCLABEL\\('S") + " (1), GrossPlannedArea 24 : " + cq("'GrossPlannedArea',\\$,IFCAREAMEASURE\\(24\\.") + " (1), IsExternal faux : " + cq("'IsExternal',\\$,IFCBOOLEAN\\(\\.F\\.\\)") + " (1)");
                                {
                                    var mf = new Projet { Nom = "ifc-finitions" };
                                    mf.Objets.Add(new Objet { Nom = "Bureau", Dossier = "RDC/Pièces", Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Pièces" }, { "Niveau", "RDC" }, { "Numéro", "2" }, { "Contour", "0,0;3,0;3,3;0,3" }, { "Finition du sol", "Carrelage" }, { "Finition des murs", "Peinture" }, { "Plinthe", "Bois" }, { "Occupation", "Bureau" } } });
                                    mf.Objets.Add(new Objet { Nom = "Nu", Dossier = "RDC/Pièces", Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Pièces" }, { "Niveau", "RDC" }, { "Numéro", "3" }, { "Contour", "0,0;3,0;3,3;0,3" } } });
                                    var ifcF = Ifc.Exporter(mf, "finitions");
                                    Func<string, int> cf = x => System.Text.RegularExpressions.Regex.Matches(ifcF, x).Count;
                                    note("ifc finitions pièce : Pset_SpaceCoveringRequirements " + cf("Pset_SpaceCoveringRequirements") + " (attendu 1, la pièce nue n'en reçoit pas), FloorCovering Carrelage " + cf("'FloorCovering',\\$,IFCLABEL\\('Carrelage'\\)") + " (1), WallCovering " + cf("'WallCovering'") + " (1), CeilingCovering " + cf("'CeilingCovering'") + " (0), SkirtingBoard " + cf("'SkirtingBoard'") + " (1), Pset_SpaceOccupancyRequirements " + cf("Pset_SpaceOccupancyRequirements") + " (1), OccupancyType Bureau " + cf("'OccupancyType',\\$,IFCLABEL\\('Bureau'\\)") + " (1)");
                                }
                            }
                            {
                                var me = new Projet { Nom = "ifc-tableau" };
                                me.Objets.Add(new Objet { Nom = "TD1", Dossier = "RDC/Équipements électriques", LX = 0.6, LY = 0.2, LZ = 1.8, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Équipements électriques" }, { "Niveau", "RDC" } } });
                                var ifcE = Ifc.Exporter(me, "tableau");
                                note("ifc tableau : IFCELECTRICDISTRIBUTIONBOARD DISTRIBUTIONBOARD " + System.Text.RegularExpressions.Regex.Matches(ifcE, "IFCELECTRICDISTRIBUTIONBOARD\\([^\\n]*\\.DISTRIBUTIONBOARD\\.").Count + " (attendu 1)");
                            }
                            {
                                var mv = new Projet { Nom = "ifc-appareil" };
                                mv.Objets.Add(new Objet { Nom = "Prise 1", Dossier = "RDC/Appareillage", LX = 0.1, LY = 0.1, LZ = 0.1, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Appareillage" }, { "Niveau", "RDC" }, { "Tension (V)", "400" }, { "Nombre de pôles", "3" } } });
                                mv.Objets.Add(new Objet { Nom = "Prise 2", Dossier = "RDC/Appareillage", LX = 0.1, LY = 0.1, LZ = 0.1, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Appareillage" }, { "Niveau", "RDC" } } });
                                var ifcV = Ifc.Exporter(mv, "appareil");
                                Func<string, int> cv = x => System.Text.RegularExpressions.Regex.Matches(ifcV, x).Count;
                                note("ifc pset appareil : Pset_ElectricalDeviceCommon " + cv("Pset_ElectricalDeviceCommon") + " (attendu 1), RatedVoltage 400 : " + cv("'RatedVoltage',\\$,IFCELECTRICVOLTAGEMEASURE\\(400\\.\\)") + " (1), NumberOfPoles 3 : " + cv("'NumberOfPoles',\\$,IFCINTEGER\\(3\\)") + " (1)");
                            }
                            {
                                var mk = new Projet { Nom = "ifc-couleur" };
                                Func<string, string, Objet> oc = (n, col) => new Objet { Nom = n, Couleur = col, Dossier = "RDC/Murs", LX = 1, LY = 0.2, LZ = 2.5, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Murs" }, { "Niveau", "RDC" } } };
                                mk.Objets.Add(oc("M1", "#FF0000")); mk.Objets.Add(oc("M2", "#ff0000")); mk.Objets.Add(oc("M3", "#00FF00")); mk.Objets.Add(oc("M4", "pas une couleur"));
                                var ifcK2 = Ifc.Exporter(mk, "couleur");
                                Func<string, int> ck2 = x => System.Text.RegularExpressions.Regex.Matches(ifcK2, x).Count;
                                note("ifc couleurs : IFCSURFACESTYLE " + ck2("IFCSURFACESTYLE\\(") + " (attendu 2, une par couleur distincte), IFCSTYLEDITEM " + ck2("IFCSTYLEDITEM\\(") + " (3, murs à couleur valide), IFCCOLOURRGB rouge " + ck2("IFCCOLOURRGB\\(\\$,1\\.,0\\.,0\\.\\)") + " (1), vert " + ck2("IFCCOLOURRGB\\(\\$,0\\.,1\\.,0\\.\\)") + " (1)");
                            }
                            {
                                var mc2 = new Projet { Nom = "ifc-circuit" };
                                mc2.Objets.Add(new Objet { Nom = "Prise 1", Dossier = "RDC/Appareillage", LX = 0.1, LY = 0.1, LZ = 0.1, Params = new System.Collections.Generic.Dictionary<string, string> { { "Catégorie", "Appareillage" }, { "Niveau", "RDC" }, { "Circuit", "C1" } } });
                                var cir = new Item { Genre = "circuit", Nom = "C1" }; cir.Params["Tableau"] = "T1"; cir.Params["Tension (V)"] = "400"; cir.Params["Nombre de pôles"] = "3"; cir.Params["Facteur de demande (%)"] = "80";
                                mc2.Items.Add(cir);
                                var ifcC = Ifc.Exporter(mc2, "circuit");
                                Func<string, int> cc = x => System.Text.RegularExpressions.Regex.Matches(ifcC, x).Count;
                                note("ifc pset circuit : Pset_DistributionSystemTypeElectrical " + cc("Pset_DistributionSystemTypeElectrical") + " (attendu 1), MaximumAllowedVoltageDrop 12 : " + cc("'MaximumAllowedVoltageDrop',\\$,IFCELECTRICVOLTAGEMEASURE\\(12\\.\\)") + " (1), NumberOfLiveConductors 3 : " + cc("'NumberOfLiveConductors',\\$,IFCCOUNTMEASURE\\(3\\.\\)") + " (1), Diversity 0,8 : " + cc("'Diversity',\\$,IFCPOSITIVERATIOMEASURE\\(0\\.8\\)") + " (1)");
                            }
                            { var ch = Schemas.Pour("vue").First(d => d.Cle == "Échelle de la vue").Choix; note("échelles de vue : " + string.Join(" ", ch) + " (attendu 1:10 1:25 1:500 présents : " + (new[] { "1:10", "1:25", "1:500" }.All(ch.Contains) ? "oui" : "NON") + ")"); }
                            { var ve = new Item { Genre = "vue", Nom = "E" }; ve.Params["Échelle de la vue"] = "1:50"; double d1 = Schemas.DenomEchelle(ve); ve.Params["Échelle de la vue"] = "Personnalisée"; ve.Params["Rapport de l'échelle personnalisée"] = "75"; double d2 = Schemas.DenomEchelle(ve); string t2 = Schemas.TexteEchelle(ve); ve.Params["Rapport de l'échelle personnalisée"] = "abc"; double d3 = Schemas.DenomEchelle(ve);
                              note("échelle personnalisée : 1:50 -> " + d1 + " (50), Personnalisée 75 -> " + d2 + " (75) texte " + t2 + " (1:75), rapport illisible -> " + d3 + " (0) : " + (d1 == 50 && d2 == 75 && t2 == "1:75" && d3 == 0 ? "oui" : "NON")); }
                            { var pg = new Item { Genre = "planche", Nom = "G" }; double g0 = Fenetre.PasGuidage(pg); pg.Params["Quadrillage de guidage (mm)"] = "50"; double g1 = Fenetre.PasGuidage(pg); pg.Params["Quadrillage de guidage (mm)"] = "2"; double g2 = Fenetre.PasGuidage(pg); pg.Params["Quadrillage de guidage (mm)"] = "abc"; double g3 = Fenetre.PasGuidage(pg);
                              double s1 = FenetrePlanche.AimanterBords(128, 80, 50), s2 = FenetrePlanche.AimanterBords(120, 80, 50), s0 = FenetrePlanche.AimanterBords(120, 80, 0);
                              bool okG = g0 == 0 && g1 == 50 && g2 == 5 && g3 == 0 && s1 == 140 && s2 == 110 && s0 == 120;
                              note("quadrillage de guidage : pas " + g0 + "/" + g1 + "/" + g2 + "/" + g3 + " (0/50/5/0), aimantation 128 -> " + s1 + " (140), 120 -> " + s2 + " (110), sans grille -> " + s0 + " (120) : " + (okG ? "oui" : "NON")); }
                            { var vr = new Item { Genre = "vue", Nom = "R" }; int r0 = FenetrePlanche.RotationVue(vr); vr.Params["Rotation sur la planche"] = "90° horaire"; int r1 = FenetrePlanche.RotationVue(vr); vr.Params["Rotation sur la planche"] = "90° antihoraire"; int r2 = FenetrePlanche.RotationVue(vr);
                              double[] c1 = FenetrePlanche.PointTourne(0, 1, 1), c2 = FenetrePlanche.PointTourne(0, 1, 2), c0 = FenetrePlanche.PointTourne(0.25, 0.5, 0);
                              bool okR = r0 == 0 && r1 == 1 && r2 == 2 && c1[0] == 1 && c1[1] == 1 && c2[0] == 0 && c2[1] == 0 && c0[0] == 0.25 && c0[1] == 0.5;
                              note("rotation sur la planche : " + r0 + r1 + r2 + " (012), haut-gauche horaire -> haut-droit " + c1[0] + "," + c1[1] + ", antihoraire -> bas-gauche " + c2[0] + "," + c2[1] + " : " + (okR ? "oui" : "NON")); }
                            {
                                var pp = new Item { Genre = "vue", Nom = "Plan parent" }; pp.Params["Type de vue"] = "Plan"; pp.Params["Niveau"] = "N0"; pp.Params["Échelle de la vue"] = "1:100"; pp.Params["Planche"] = "x";
                                _projet.Items.Add(pp);
                                Item bd = TracerDetail(12, 8, 2, 3, pp, false), bad = TracerDetail(1, 1, 1.05, 5, pp, false), bd3 = new Item { Genre = "vue", Nom = "3D", Params = new System.Collections.Generic.Dictionary<string, string> { { "Type de vue", "3D" } } };
                                Item non3d = TracerDetail(0, 0, 5, 5, bd3, false);
                                var pe10 = new Item { Genre = "vue", Nom = "E10" }; pe10.Params["Échelle de la vue"] = "1:10";
                                string el = Schemas.EchelleDetail(pp), el10 = Schemas.EchelleDetail(pe10);
                                var bl = BullesDetail(pp); string bj = System.Text.Json.JsonSerializer.Serialize(bl);
                                bool ok = bd != null && bd.Valeur("Zone cadrée (m)") == "2,3,12,8" && bd.Valeur("Échelle de la vue") == "1:50" && bd.Valeur("Niveau") == "N0" && bd.Valeur("Vue parente") == pp.Id && bd.Valeur("Planche") == ""
                                    && bad == null && non3d == null && el == "1:50" && el10 == "1:10" && bl.Count == 1 && bj.Contains("\"num\":\"1\"");
                                SupprimerItem(pp);
                                bool fils = _projet.Items.Any(x => x.Id == bd.Id);
                                note("bulle de détail : zone " + (bd == null ? "-" : bd.Valeur("Zone cadrée (m)")) + " (2,3,12,8), échelle " + el + " (1:50), 1:10 -> " + el10 + " (1:10), trop petit " + (bad == null) + " (True), vue 3D refusée " + (non3d == null) + " (True), repères " + bl.Count + " (1), enfant supprimé avec le parent " + !fils + " (True) : " + (ok && !fils ? "OK" : "ECHEC"));
                            }
                            { var its = new System.Collections.Generic.List<Item>(); Item p1 = new Item { Genre = "planche", Nom = "A" }, p2 = new Item { Genre = "planche", Nom = "B" }, p3 = new Item { Genre = "planche", Nom = "C" };
                              p1.Params["Numéro"] = "001"; p2.Params["Numéro"] = "003"; its.Add(p1); its.Add(p2); its.Add(p3);
                              string lib = Schemas.NumeroPlancheLibre(its); bool u1 = Schemas.NumeroPlancheUtilise(its, p3, "003"), u2 = Schemas.NumeroPlancheUtilise(its, p2, "003"), u3 = Schemas.NumeroPlancheUtilise(its, p3, "004"), u4 = Schemas.NumeroPlancheUtilise(its, p3, "");
                              note("numéros de planche : libre " + lib + " (002), 003 pris par une autre " + u1 + " (True), par soi " + u2 + " (False), 004 " + u3 + " (False), vide " + u4 + " (False) : " + (lib == "002" && u1 && !u2 && !u3 && !u4 ? "OK" : "ECHEC")); }
                            var pl = Schemas.NeufLogique("Test", 3, 3.2);
                            note("projet logique : " + pl.Items.Count(i => i.Genre == "niveau") + " niveaux, " + pl.Items.Count(i => i.Genre == "vue") + " vues, " + pl.Items.Count(i => i.Genre == "planche") + " planche, " + pl.Items.Count(i => i.Genre == "liste") + " liste ; Toiture à " + pl.Items.First(i => i.Nom == "Toiture").Valeur("Altitude (m)"));
                        }
                        catch (Exception ex) { note("ERREUR création : " + ex.Message + " | " + string.Join(" < ", (ex.StackTrace ?? "").Split('\n').Take(5).Select(q => q.Trim()))); }
                        phase = 44; depuis = DateTime.Now;
                    }
                }
                catch (Exception ex) { note("EXCEPTION : " + ex); Fin(t); }
            };
            t.Start();
            // alarme : note chaque blocage de la fenêtre de plus de 2 s
            DateTime dernier = DateTime.Now;
            var garde = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            garde.Tick += (s, e) => { double d = (DateTime.Now - dernier).TotalSeconds; if (d > 2) note("FENETRE BLOQUEE pendant " + d.ToString("0.0") + " s"); dernier = DateTime.Now; };
            garde.Start();
        }

        void Fin(DispatcherTimer t) { t.Stop(); Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown())); }
    }
}
