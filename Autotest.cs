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
        public void Autotest(string dbim, string sortie)
        {
            Directory.CreateDirectory(sortie);
            var rapport = new StringBuilder();
            Action<string> note = t => { rapport.AppendLine(DateTime.Now.ToString("HH:mm:ss") + "  " + t); try { File.WriteAllText(Path.Combine(sortie, "rapport.txt"), rapport.ToString()); } catch { } };
            Action<string> marque = n => { note("ETAPE " + n + " | " + _etat.Text.Replace("\n", " ")); try { File.WriteAllText(Path.Combine(sortie, "etape-" + n + ".txt"), n); } catch { } };
            int phase = 0; DateTime debut = DateTime.Now, depuis = DateTime.Now;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    double sec = (DateTime.Now - depuis).TotalSeconds;
                    if ((DateTime.Now - debut).TotalSeconds > 420) { note("DELAI DEPASSE"); Fin(t); return; }
                    if (phase == 0 && _pret)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        _projet = Projet.Charger(dbim); _fichier = dbim; _sel = null; _selItem = null; _dossierSel = "";
                        note("chargement du fichier : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        CreerNiveauxAuto(); foreach (Objet oo in _projet.Objets) AssurerAncre(oo);
                        note("niveaux + ancres : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        // simulation de l'organisation du navigateur (dossiers d'arborescence) pour vérifier l'affichage
                        foreach (Item v in _projet.Items.Where(x => x.Genre == "vue"))
                            v.Params["Dossier d'arborescence"] = v.Nom.StartsWith("Plan") ? "2. CFA/1. ETUDE/PROJETE/Plan d'étage" : v.Nom.StartsWith("3D") || v.Nom.StartsWith("{3D") ? "1. GESTION BIM" : "3. COORDINATION";
                        _annuler.Clear(); _refaire.Clear(); _selIds.Clear();
                        EnvoyerGeo(); note("EnvoyerGeo (partie synchrone) : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        EnvoyerScene(); note("EnvoyerScene : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        RemplirArbre(); note("RemplirArbre : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        MajChamps(); note("MajChamps : " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                        Cadrer(); note("Cadrer : " + sw.ElapsedMilliseconds + " ms");
                        note("projet ouvert : " + _projet.Objets.Count + " objets, " + _projet.Items.Count(x => x.Genre == "niveau") + " niveaux, " + _projet.Items.Count(x => x.Genre == "vue") + " vues");
                        phase = 1; depuis = DateTime.Now;
                    }
                    else if (phase == 1 && sec > 20) { marque("1-3D"); phase = 2; depuis = DateTime.Now; }
                    else if (phase == 2 && sec > 3)
                    {
                        Item plan = _projet.Items.FirstOrDefault(x => x.Genre == "vue" && x.Valeur("Type de vue", "3D").StartsWith("Plan"));
                        if (plan == null) note("AUCUN PLAN dans le projet"); else { OuvrirVue(plan); note("plan ouvert : " + plan.Nom); }
                        phase = 3; depuis = DateTime.Now;
                    }
                    else if (phase == 3 && sec > 8) { marque("2-plan"); phase = 4; depuis = DateTime.Now; }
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
                    else if (phase == 6 && sec > 15) { note("FIN OK"); Fin(t); }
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
