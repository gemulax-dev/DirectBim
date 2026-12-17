using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DirectBim
{
    /// <summary>Électricité : circuits (appareils reliés à un tableau) et nomenclature de tableau. Modèle d'après l'aide Revit « Créer des circuits de puissance et d'éclairage » :
    /// on sélectionne des appareils, on crée le circuit, on choisit le tableau ; le circuit reçoit un numéro, un type de système, une charge apparente (somme des appareils)
    /// et un courant apparent (charge / tension, divisée par √3 en triphasé).</summary>
    public partial class Fenetre
    {
        static readonly CultureInfo Inv2 = CultureInfo.InvariantCulture;

        static double Num(string s)
        {
            double v; return double.TryParse((s ?? "").Replace(',', '.'), NumberStyles.Float, Inv2, out v) ? v : 0;
        }

        static bool EstTableau(Objet o) { return !o.EstCdc && o.Params.ContainsKey("Catégorie") && string.Equals(o.Params["Catégorie"], "Équipements électriques", StringComparison.CurrentCultureIgnoreCase); }

        /// <summary>Charge apparente par défaut d'un appareil posé (VA) : celle de la famille si elle en définit une, sinon une valeur de départ par catégorie.</summary>
        static string ChargeParDefaut(Item famille)
        {
            string v = famille.Valeur("Charge apparente (VA)", "");
            if (v.Length > 0) return v;
            switch (famille.Valeur("Catégorie", ""))
            {
                case "Appareils d'éclairage": return "40";
                case "Appareillage": return famille.Nom.StartsWith("Interrupteur") ? "0" : "180";   // un interrupteur ne consomme pas (valeur de départ à moi)
            }
            return "0";
        }

        /// <summary>Bouton « Circuit » : crée un circuit avec les appareils sélectionnés et le relie au tableau choisi.</summary>
        void CreerCircuit()
        {
            var appareils = _selIds.Select(Trouver).Where(o => o != null && !o.EstCdc && !EstTableau(o)).ToList();
            if (appareils.Count == 0) { _etat.Text = "Circuit : sélectionne d'abord des appareils (prises, luminaires…), puis clique Circuit."; return; }
            var tableaux = _projet.Objets.Where(EstTableau).Select(o => o.Nom).Distinct().OrderBy(x => x).ToList();
            string tableau = tableaux.Count > 0 ? Choisir("Tableau de ce circuit", tableaux.ToArray()) : Demander("Nom du tableau");
            if (string.IsNullOrWhiteSpace(tableau)) return;
            CreerCircuit(appareils, tableau.Trim());
        }

        /// <summary>Crée le circuit : numéro libre le plus bas du tableau, type de système selon les appareils, appareils marqués.</summary>
        Item CreerCircuit(List<Objet> appareils, string tableau)
        {
            var pris = new HashSet<int>(_projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau).Select(i => (int)Num(i.Valeur("Numéro de circuit"))));
            int n = 1; while (pris.Contains(n)) n++;
            string nom = tableau + "-" + n;
            bool eclairage = appareils.All(o => o.Params.ContainsKey("Catégorie") && o.Params["Catégorie"] == "Appareils d'éclairage");
            string type = eclairage ? "Éclairage" : "Force";
            string tension = "230", poles = "1";
            // phase : la moins chargée du tableau (équilibrage de départ, modifiable dans les propriétés du circuit)
            var charge = new Dictionary<string, double> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
            foreach (var ci in _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau && charge.ContainsKey(i.Valeur("Phase"))))
                charge[ci.Valeur("Phase")] += Num(ci.Valeur("Charge apparente (VA)"));
            string phase = charge.OrderBy(kv => kv.Value).First().Key;
            Modifier("Circuit " + nom, appareils, o =>
            {
                o.Params["Circuit"] = nom; o.Params["Tableau"] = tableau; o.Params["Numéro de circuit"] = n.ToString();
                o.Params["Type de système"] = type; o.Params["Tension (V)"] = tension; o.Params["Nombre de pôles"] = poles;
            }, true);
            var c = new Item { Genre = "circuit", Nom = nom };
            c.Params["Tableau"] = tableau; c.Params["Numéro de circuit"] = n.ToString(); c.Params["Nom de la charge"] = type + " " + n;
            c.Params["Type de système"] = type; c.Params["Phase"] = phase; c.Params["Tension (V)"] = tension; c.Params["Nombre de pôles"] = poles; c.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(c);
            RecalculerCircuits();
            DiffuserItem(c);
            ArbreDiffere();
            _etat.Text = "Circuit " + nom + " créé : " + appareils.Count + " appareil(s), " + c.Valeur("Charge apparente (VA)") + " VA.";
            return c;
        }

        /// <summary>Bouton « Réserve » : réserve un emplacement libre du tableau (aide Autodesk « Assign spares on a circuits panel » : « Spare » dans la description du circuit,
        /// charge par phase modifiable, verrouillée par défaut, comptée dans les totaux du tableau selon un réglage). SUPPOSITIONS : la réserve prend le plus petit numéro libre et la
        /// phase la moins chargée ; une seule charge (VA) sur une seule phase (Revit en accepte une par phase) ; pas de verrouillage ni de rééquilibrage à gérer ici.</summary>
        void CreerReserve()
        {
            var tableaux = _projet.Objets.Where(EstTableau).Select(o => o.Nom).Concat(_projet.Items.Where(i => i.Genre == "circuit").Select(i => i.Valeur("Tableau"))).Where(x => x.Length > 0).Distinct().OrderBy(x => x).ToList();
            string tableau = tableaux.Count > 0 ? Choisir("Tableau de cette réserve", tableaux.ToArray()) : Demander("Nom du tableau");
            if (string.IsNullOrWhiteSpace(tableau)) return;
            CreerReserve(tableau.Trim(), 0);
        }

        /// <summary>Crée un circuit de réserve (sans appareil) : numéro libre le plus bas, phase la moins chargée.</summary>
        Item CreerReserve(string tableau, double va)
        {
            var pris = new HashSet<int>(_projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau).Select(i => (int)Num(i.Valeur("Numéro de circuit"))));
            int n = 1; while (pris.Contains(n)) n++;
            var charge = new Dictionary<string, double> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
            foreach (var ci in _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau && charge.ContainsKey(i.Valeur("Phase"))))
                charge[ci.Valeur("Phase")] += Num(ci.Valeur("Charge apparente (VA)"));
            var c = new Item { Genre = "circuit", Nom = tableau + "-" + n };
            c.Params["Tableau"] = tableau; c.Params["Numéro de circuit"] = n.ToString(); c.Params["Nom de la charge"] = "Réserve"; c.Params["Réserve"] = "Oui";
            c.Params["Type de système"] = "Autre"; c.Params["Phase"] = charge.OrderBy(kv => kv.Value).First().Key; c.Params["Tension (V)"] = "230"; c.Params["Nombre de pôles"] = "1";
            c.Params["Charge de la réserve (VA)"] = va.ToString("0.#", Inv2); c.Params["Modifié par"] = _moi.Pseudo;
            _projet.Items.Add(c);
            RecalculerCircuits();
            DiffuserItem(c);
            ArbreDiffere();
            _etat.Text = "Réserve " + c.Nom + " créée (phase " + c.Valeur("Phase") + ").";
            return c;
        }

        /// <summary>Bouton « Rééquilibrer » : choisit le tableau puis répartit ses circuits sur L1 / L2 / L3.</summary>
        void ReequilibrerTableau()
        {
            var tableaux = _projet.Items.Where(i => i.Genre == "circuit").Select(i => i.Valeur("Tableau")).Where(x => x.Length > 0).Distinct().OrderBy(x => x).ToList();
            if (tableaux.Count == 0) { _etat.Text = "Rééquilibrer : aucun circuit."; return; }
            string t = tableaux.Count == 1 ? tableaux[0] : Choisir("Tableau à rééquilibrer", tableaux.ToArray());
            if (string.IsNullOrEmpty(t)) return;
            Reequilibrer(t);
        }

        /// <summary>Rééquilibre les charges d'un tableau (aide Autodesk « Rebalancing a Panel Schedule » : « Rebalance Loads » répartit les charges de chaque phase « as equal as
        /// possible » ; les circuits verrouillés gardent leur place, les autres sont rééquilibrés autour). La page ne dit PAS ce que Revit a le droit de déplacer ni comment il traite
        /// pôles et réserves : SUPPOSITIONS de DirectBIM : seuls les circuits à 1 pôle, non verrouillés (paramètre « Verrouillé ») et qui ne sont pas des réserves changent de phase ;
        /// les autres comptent comme charge fixe (un circuit à 3 pôles par tiers) ; algorithme glouton (plus forte charge d'abord, vers la phase la moins chargée, égalités L1 &lt; L2 &lt; L3) ;
        /// rien n'est changé si l'écart (plus chargée - moins chargée) ne diminue pas. Le numéro de circuit ne bouge pas (Revit déplace les circuits d'emplacement : non repris).
        /// Retourne (écart avant, écart après) en VA.</summary>
        Tuple<double, double> Reequilibrer(string tableau)
        {
            var cs = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau).ToList();
            var fixe = new Dictionary<string, double> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
            var mobiles = new List<Item>();
            foreach (Item c in cs)
            {
                double va = Num(c.Valeur("Charge apparente (VA)")); string ph = c.Valeur("Phase");
                bool mobile = !EstReserve(c) && c.Valeur("Verrouillé", "Non") != "Oui" && c.Valeur("Nombre de pôles", "1") == "1" && fixe.ContainsKey(ph);
                if (mobile) mobiles.Add(c);
                else if (EstReserve(c) && c.Valeur("Charge de la réserve (VA)").Length == 0) continue;
                else if (fixe.ContainsKey(ph)) fixe[ph] += va;
                else foreach (string k in fixe.Keys.ToList()) fixe[k] += va / 3;
            }
            Func<Dictionary<string, double>, double> ecart = d => d.Values.Max() - d.Values.Min();
            var avant = new Dictionary<string, double>(fixe); foreach (Item c in mobiles) avant[c.Valeur("Phase")] += Num(c.Valeur("Charge apparente (VA)"));
            var apres = new Dictionary<string, double>(fixe); var cible = new Dictionary<Item, string>();
            foreach (Item c in mobiles.OrderByDescending(c => Num(c.Valeur("Charge apparente (VA)"))).ThenBy(c => Num(c.Valeur("Numéro de circuit"))))
            {
                string ph = apres.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;
                apres[ph] += Num(c.Valeur("Charge apparente (VA)")); cible[c] = ph;
            }
            double e0 = Math.Round(ecart(avant), 1), e1 = Math.Round(ecart(apres), 1);
            if (e1 >= e0) { _etat.Text = "Tableau " + tableau + " : déjà aussi équilibré que possible (écart " + e0.ToString("0.#", Inv2) + " VA)."; return Tuple.Create(e0, e0); }
            int n = 0;
            foreach (var kv in cible) if (kv.Key.Valeur("Phase") != kv.Value) { kv.Key.Params["Phase"] = kv.Value; kv.Key.Params["Modifié par"] = _moi.Pseudo; DiffuserItem(kv.Key); n++; }
            RecalculerCircuits();
            _etat.Text = "Tableau " + tableau + " rééquilibré : " + n + " circuit(s) changé(s) de phase, écart " + e0.ToString("0.#", Inv2) + " → " + e1.ToString("0.#", Inv2) + " VA.";
            return Tuple.Create(e0, e1);
        }

        /// <summary>Puissance active (W) et courant actif (A) d'un circuit. Source Autodesk « About Circuit Properties » : Puissance active (True Power) = tension x courant actif x facteur de puissance ;
        /// facteur de puissance = puissance active / puissance apparente. SUPPOSITIONS : facteur de départ 1 (valeur absente de l'aide), borné à 0..1 ; courant actif = puissance active / tension (tension x racine de 3 en triphasé,
        /// l'aide ne le précise pas pour le courant actif) ; « Retard / Avance » = paramètre « État du facteur de puissance » (aide : « Lagging or Leading, depending on whether the load is inductive or capacitive », habituellement retard) ; SUPPOSITION : simple libellé, sans effet sur le calcul (l'aide n'en donne pas).</summary>
        static void PuissanceActive(Item c, double va, double u, out string sw, out string sia)
        {
            string t = c.Valeur("Facteur de puissance", "").Trim();
            double pf = t.Length == 0 ? 1 : Math.Max(0, Math.Min(1, Num(t)));
            double w = va * pf, ia = w / (c.Valeur("Nombre de pôles", "1") == "3" ? u * Math.Sqrt(3) : u);
            sw = Math.Round(w, 1).ToString("0.#", Inv2); sia = Math.Round(ia, 2).ToString("0.##", Inv2);
        }

        /// <summary>Charge apparente d'un circuit par phase (L1, L2, L3). Source Autodesk « About Circuit Properties » : Revit donne « Apparent Load Phase A / B / C » pour chaque circuit. L'aide ne dit pas comment
        /// elle répartit un circuit à 2 ou 3 pôles : SUPPOSITIONS de DirectBIM, identiques à la répartition du tableau (`ChargesParPhase`) : circuit sur L1, L2 ou L3 = toute la charge sur cette phase ;
        /// « L1-L2-L3 » ou 3 pôles = un tiers par phase.</summary>
        static double[] ChargesPhasesCircuit(Item c, double va)
        {
            var r = new double[3]; string ph = c.Valeur("Phase");
            int i = ph == "L1" ? 0 : ph == "L2" ? 1 : ph == "L3" ? 2 : -1;
            if (i >= 0) r[i] = va;
            else if (ph == "L1-L2-L3" || c.Valeur("Nombre de pôles", "1") == "3") r[0] = r[1] = r[2] = va / 3;
            return r;
        }

        /// <summary>Écrit « Charge apparente L1 / L2 / L3 (VA) » du circuit ; retourne vrai si une valeur a changé.</summary>
        bool MajChargesPhases(Item c, double va)
        {
            var r = ChargesPhasesCircuit(c, va); bool ch = false;
            for (int k = 0; k < 3; k++)
            {
                string cle = "Charge apparente L" + (k + 1) + " (VA)", v = Math.Round(r[k], 1).ToString("0.#", Inv2);
                if (c.Valeur(cle) != v) { c.Params[cle] = v; ch = true; }
            }
            if (ch) DiffuserItem(c);
            return ch;
        }

        /// <summary>Cadre (A) du circuit : source Autodesk « About Circuit Properties » (Frame : « frame rating for the circuit », valeur maximale à laquelle le déclencheur du disjoncteur peut être réglé).
        /// Cadre vide ou nul = pas de limite. SUPPOSITION : Revit n'indique pas comment il signale un calibre au-dessus du cadre ; le message « Calibre supérieur au cadre » est le choix de DirectBIM.</summary>
        static bool CadreDepasse(Item c)
        {
            double cadre = Num(c.Valeur("Cadre (A)")), cal = Num(c.Valeur("Calibre (A)"));
            return cadre > 0 && cal > cadre;
        }

        /// <summary>Conducteurs du circuit : source Autodesk « About Circuit Properties » (# of Hot Conductors : un pour 1 pôle, deux pour 2 pôles ; # of Neutral Conductors ; # of Ground Conductors).
        /// SUPPOSITIONS : 3 pôles = 3 conducteurs de phase (l'aide ne cite que 1 et 2) ; neutre et terre vides = 1 chacun (valeur de départ absente de l'aide) ; « Nombre de conducteurs » = somme des trois (propriété de DirectBIM).</summary>
        void MajConducteurs(Item c)
        {
            int ph = Math.Max(1, Math.Min(3, (int)Num(c.Valeur("Nombre de pôles", "1"))));
            string tn = c.Valeur("Conducteurs de neutre").Trim(), tt = c.Valeur("Conducteurs de terre").Trim();
            int n = tn.Length == 0 ? 1 : Math.Max(0, (int)Num(tn)), t = tt.Length == 0 ? 1 : Math.Max(0, (int)Num(tt));
            int lignes = Math.Max(1, Math.Min(10, (int)Num(c.Valeur("Lignes en parallèle", "1"))));   // # of Runs : les conducteurs du circuit sont répétés par ligne (SUPPOSITION)
            string sph = ph.ToString(), tot = ((ph + n + t) * lignes).ToString();
            if (c.Valeur("Conducteurs de phase") != sph || c.Valeur("Nombre de conducteurs") != tot) { c.Params["Conducteurs de phase"] = sph; c.Params["Nombre de conducteurs"] = tot; DiffuserItem(c); }
        }

        static readonly double[] SerieCalibres = { 6, 10, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125, 160, 200, 250, 315, 400, 630, 800, 1000, 1250, 1600 };

        /// <summary>Calibre de départ : plus petit calibre normalisé (série de départ à moi) dont 80 % couvre le courant, pour ne pas déclencher d'emblée l'avertissement « Charge &gt; 80 % du calibre ».</summary>
        static double CalibreAuto(double a) { double s = SerieCalibres.FirstOrDefault(x => x * 0.8 >= a); return s > 0 ? s : Math.Ceiling(a / 0.8); }

        /// <summary>Source Autodesk « About Circuit Properties » (Rating : calibre utilisé pour le dimensionnement ; « A warning appears when load exceeds 80% of it »).
        /// SUPPOSITIONS : seuil strict au-dessus de 80 % ; le message « Charge &gt; 80 % du calibre » est le choix de DirectBIM (Revit affiche un avertissement, texte non lu).</summary>
        static bool Charge80(double courant, double calibre) { return calibre > 0 && courant > 0.8 * calibre; }

        static bool EstReserve(Item c) { return c.Valeur("Réserve", "Non") == "Oui"; }

        /// <summary>Réserve : pas d'appareil, charge = « Charge de la réserve (VA) » ; calibre de départ comme un circuit ; ni câblage ni demande.</summary>
        void RecalculerReserve(Item c)
        {
            double va = Math.Max(0, Num(c.Valeur("Charge de la réserve (VA)"))), u = Math.Max(1, Num(c.Valeur("Tension (V)", "230")));
            double a = va / (c.Valeur("Nombre de pôles", "1") == "3" ? u * Math.Sqrt(3) : u);
            if (c.Valeur("Calibre (A)").Length == 0 && a > 0) c.Params["Calibre (A)"] = CalibreAuto(a).ToString("0", Inv2);
            string sva = Math.Round(va, 1).ToString("0.#", Inv2), sa = Math.Round(a, 2).ToString("0.##", Inv2);
            MajConducteurs(c); MajChargesPhases(c, va);
            string ctrl = a <= 0 ? "Réserve" : Num(c.Valeur("Calibre (A)")) < a ? "Calibre insuffisant" : CadreDepasse(c) ? "Calibre supérieur au cadre" : Charge80(a, Num(c.Valeur("Calibre (A)"))) ? "Charge > 80 % du calibre" : "Réserve";
            var nv = new Dictionary<string, string> { { "Charge apparente (VA)", sva }, { "Courant apparent (A)", sa }, { "Charge estimée (VA)", sva }, { "Facteur de demande (%)", "100" }, { "Nombre d'éléments", "0" }, { "Contrôle", ctrl } };
            bool change = false;
            string rw, ria; PuissanceActive(c, va, u, out rw, out ria); nv["Puissance active (W)"] = rw; nv["Courant actif (A)"] = ria;
            foreach (var kv in nv) if (c.Valeur(kv.Key) != kv.Value) { c.Params[kv.Key] = kv.Value; change = true; }
            if (change) DiffuserItem(c);
        }

        /// <summary>Charge apparente (somme des appareils) et courant apparent de chaque circuit ; un circuit sans appareil disparaît (sauf une réserve).</summary>
        void RecalculerCircuits()
        {
            var circuits = _projet.Items.Where(i => i.Genre == "circuit").ToList();
            if (circuits.Count == 0) return;
            NommerCircuits(circuits);
            foreach (Item r in circuits.Where(EstReserve).ToList()) RecalculerReserve(r);
            circuits = circuits.Where(c => !EstReserve(c)).ToList();
            if (circuits.Count == 0) { RecalculerTableaux(); return; }
            var parCircuit = _projet.Objets.Where(o => o.Params.ContainsKey("Circuit")).GroupBy(o => o.Params["Circuit"]).ToDictionary(g => g.Key, g => g.ToList());
            foreach (Item c in circuits)
            {
                List<Objet> os;
                if (!parCircuit.TryGetValue(c.Nom, out os) || os.Count == 0) { _projet.Items.Remove(c); Emettre(new Evenement { Action = "supprimer", Id = c.Id }); continue; }
                double va = os.Sum(o => Num(o.Params.ContainsKey("Charge apparente (VA)") ? o.Params["Charge apparente (VA)"] : "0"));
                double u = Math.Max(1, Num(c.Valeur("Tension (V)", "230"))), a = va / (c.Valeur("Nombre de pôles", "1") == "3" ? u * Math.Sqrt(3) : u);
                string sva = Math.Round(va, 1).ToString("0.#", Inv2), sa = Math.Round(a, 2).ToString("0.##", Inv2), ne = os.Count.ToString();
                // calibre : à la création, plus petit calibre normalisé ≥ courant (série de départ à moi, modifiable) ; contrôle = calibre ≥ courant
                if (c.Valeur("Calibre (A)").Length == 0 && a > 0) c.Params["Calibre (A)"] = CalibreAuto(a).ToString("0", Inv2);
                double cal = Num(c.Valeur("Calibre (A)"));
                // câblage : longueur, section (donnée, sinon la plus petite qui tient 3 %), chute de tension
                double lg = LongueurCircuit(c, os), vd = 0, pc = 0; string retenue = "";
                if (a > 0 && lg > 0)
                {
                    double sec = Num(c.Valeur("Section (mm²)"));
                    if (sec <= 0) { sec = SectionsCuivre.FirstOrDefault(s => ChuteTension(lg, s, a / Lignes(c), Resistivite(c)) / u * 100 <= 3); if (sec <= 0) sec = SectionsCuivre[SectionsCuivre.Length - 1]; }
                    retenue = sec.ToString("0.#", Inv2); vd = ChuteTension(lg, sec, a / Lignes(c), Resistivite(c)); pc = vd / u * 100;
                }
                string slg = Math.Round(lg, 1).ToString("0.#", Inv2), svd = Math.Round(vd, 2).ToString("0.##", Inv2), spc = Math.Round(pc, 2).ToString("0.##", Inv2);
                if (c.Valeur("Longueur (m)") != slg || c.Valeur("Section retenue (mm²)") != retenue || c.Valeur("Chute de tension (V)") != svd || c.Valeur("Chute de tension (%)") != spc)
                { c.Params["Longueur (m)"] = slg; c.Params["Section retenue (mm²)"] = retenue; c.Params["Chute de tension (V)"] = svd; c.Params["Chute de tension (%)"] = spc; DiffuserItem(c); }
                MajConducteurs(c); MajChargesPhases(c, va);
                string ctrl = a <= 0 ? "" : cal < a ? "Calibre insuffisant" : CadreDepasse(c) ? "Calibre supérieur au cadre" : Charge80(a, cal) ? "Charge > 80 % du calibre" : pc > 3 ? "Chute de tension > 3 %" : "OK";
                if (c.Valeur("Contrôle") != ctrl) { c.Params["Contrôle"] = ctrl; DiffuserItem(c); }
                foreach (Objet o in os)   // les colonnes du tableau lisent les appareils : on y recopie phase, calibre et contrôle du circuit
                    foreach (string cle in new[] { "Phase", "Calibre (A)", "Contrôle" }) o.Params[cle] = c.Valeur(cle);
                string sw, sia; PuissanceActive(c, va, u, out sw, out sia);
                if (c.Valeur("Puissance active (W)") != sw || c.Valeur("Courant actif (A)") != sia) { c.Params["Puissance active (W)"] = sw; c.Params["Courant actif (A)"] = sia; DiffuserItem(c); }
                if (c.Valeur("Charge apparente (VA)") != sva || c.Valeur("Courant apparent (A)") != sa || c.Valeur("Nombre d'éléments") != ne)
                {
                    c.Params["Charge apparente (VA)"] = sva; c.Params["Courant apparent (A)"] = sa; c.Params["Nombre d'éléments"] = ne;
                    DiffuserItem(c);
                }
            }
            AppliquerFacteursDemande(circuits.Where(c => parCircuit.ContainsKey(c.Nom)).ToList(), parCircuit);
            RecalculerTableaux();
        }

        /// <summary>Totaux de chaque tableau (aide Autodesk « Panel Schedule Properties », page Revit 2018 sur les propriétés de tableau) :
        /// charge apparente totale = somme des circuits ; courant total connecté = charge totale / (tension × √3) en triphasé
        /// (formule donnée par l'aide : « Total Connected Load / (L-L Voltage) (sqrt(3)) »), charge totale / tension sinon.
        /// Hypothèse : la tension du premier circuit du tableau est la tension L-L ; un tableau mixte est traité en triphasé dès qu'un circuit a 3 pôles.</summary>
        void RecalculerTableaux()
        {
            foreach (Objet t in _projet.Objets.Where(EstTableau).ToList())
            {
                bool change = false;
                if (!t.Params.ContainsKey("Inclure les réserves dans les totaux")) { t.Params["Inclure les réserves dans les totaux"] = "Non"; change = true; }   // valeur de départ SUPPOSÉE
                bool avecReserves = t.Params.ContainsKey("Inclure les réserves dans les totaux") && t.Params["Inclure les réserves dans les totaux"] == "Oui";
                var cs = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == t.Nom && (avecReserves || !EstReserve(i))).ToList();
                double va = cs.Sum(c => Num(c.Valeur("Charge apparente (VA)")));
                double u = cs.Count == 0 ? 1 : Math.Max(1, Num(cs[0].Valeur("Tension (V)", "230")));
                bool triphase = cs.Any(c => c.Valeur("Nombre de pôles", "1") == "3");
                double courant = va / (triphase ? u * Math.Sqrt(3) : u);
                string sva = Math.Round(va, 1).ToString("0.#", Inv2), sa = Math.Round(courant, 2).ToString("0.##", Inv2);
                string ancienVa = t.Params.ContainsKey("Charge apparente totale (VA)") ? t.Params["Charge apparente totale (VA)"] : "";
                string ancienA = t.Params.ContainsKey("Courant total connecté (A)") ? t.Params["Courant total connecté (A)"] : "";
                change = change || ancienVa != sva || ancienA != sa;
                if (change) { t.Params["Charge apparente totale (VA)"] = sva; t.Params["Courant total connecté (A)"] = sa; }
                {   // charge de demande : somme des charges estimées des circuits (aide Autodesk « About Panel Properties » : « Total Demand Apparent Power » / « Total Apparent Demand » = charge totale du tableau corrigée du facteur de demande)
                    double dem = cs.Sum(c => Num(c.Valeur("Charge estimée (VA)", c.Valeur("Charge apparente (VA)"))));
                    string sdem = Math.Round(dem, 1).ToString("0.#", Inv2), sfd = (va > 0 ? Math.Round(dem / va * 100, 2) : 100).ToString("0.##", Inv2);
                    if (!t.Params.ContainsKey("Charge de demande totale (VA)") || t.Params["Charge de demande totale (VA)"] != sdem || !t.Params.ContainsKey("Facteur de demande total (%)") || t.Params["Facteur de demande total (%)"] != sfd)
                    { t.Params["Charge de demande totale (VA)"] = sdem; t.Params["Facteur de demande total (%)"] = sfd; change = true; }
                    // courant de demande total : SUPPOSITION (l'aide Autodesk ne donne pas de formule) = charge de demande / (tension x racine de 3 en triphasé), comme le courant total connecté
                    string sdA = Math.Round(dem / (triphase ? u * Math.Sqrt(3) : u), 2).ToString("0.##", Inv2);
                    if (!t.Params.ContainsKey("Courant de demande total (A)") || t.Params["Courant de demande total (A)"] != sdA) { t.Params["Courant de demande total (A)"] = sdA; change = true; }
                }
                {   // puissance active totale : somme des puissances actives des circuits (même règle que la charge apparente totale)
                    string sW = Math.Round(cs.Sum(c => Num(c.Valeur("Puissance active (W)", c.Valeur("Charge apparente (VA)")))), 1).ToString("0.#", Inv2);
                    if (!t.Params.ContainsKey("Puissance active totale (W)") || t.Params["Puissance active totale (W)"] != sW) { t.Params["Puissance active totale (W)"] = sW; change = true; }
                }
                {   // arrivée et nombre de disjoncteurs : noms Autodesk « Mains » (calibre de l'arrivée du tableau) et « Max #1 Pole Breakers » (nombre de disjoncteurs unipolaires) cités par l'aide « Panel Properties » ;
                    // l'aide ne dit PAS comment Revit compare ces valeurs : le contrôle ci-dessous (courant total connecté > arrivée ; pôles de TOUS les circuits, réserves comprises, > maximum) est une SUPPOSITION de DirectBIM
                    // « Mounting » (Surface ou Recessed), « Enclosure », « Schedule Header Notes » / « Schedule Footer Notes » : paramètres de tableau cités par l'aide Autodesk « About Panel Properties » (texte libre ici)
                    foreach (string cle in new[] { "Nommage des circuits", "Préfixe des circuits", "Séparateur de préfixe" }) if (!t.Params.ContainsKey(cle)) { t.Params[cle] = cle == "Nommage des circuits" ? "Standard" : cle == "Séparateur de préfixe" ? "-" : ""; change = true; }
                    foreach (string cle in new[] { "Arrivée (A)", "Disjoncteurs unipolaires max", "Disjoncteur général (A)", "Pouvoir de coupure (kA)", "Modifications", "Montage", "Boîtier", "Notes d'en-tête", "Notes de pied" }) if (!t.Params.ContainsKey(cle)) { t.Params[cle] = ""; change = true; }
                    var tous = _projet.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == t.Nom).ToList();
                    string spo = tous.Sum(c => c.Valeur("Nombre de pôles", "1") == "3" ? 3 : c.Valeur("Nombre de pôles", "1") == "2" ? 2 : 1).ToString();
                    double arr = Num(t.Params["Arrivée (A)"]), mx = Num(t.Params["Disjoncteurs unipolaires max"]), mcb = Num(t.Params["Disjoncteur général (A)"]);
                    // « MCB Rating » (aide « About Panel Properties » : calibre de déclenchement du disjoncteur général) et « Short Circuit Rating » (pouvoir de coupure donné par le fabricant, simple valeur) ;
                    // SUPPOSITION : l'aide ne dit pas que Revit contrôle le MCB ; le contrôle « Disjoncteur général insuffisant » (courant total connecté > calibre) est le choix de DirectBIM
                    string ctl = arr > 0 && courant > arr ? "Arrivée insuffisante" : mcb > 0 && courant > mcb ? "Disjoncteur général insuffisant" : mx > 0 && Num(spo) > mx ? "Trop de disjoncteurs" : arr > 0 || mx > 0 || mcb > 0 ? "OK" : "";
                    if (!t.Params.ContainsKey("Pôles utilisés") || t.Params["Pôles utilisés"] != spo || !t.Params.ContainsKey("Contrôle") || t.Params["Contrôle"] != ctl) { t.Params["Pôles utilisés"] = spo; t.Params["Contrôle"] = ctl; change = true; }
                }
                if (cs.Count > 0) foreach (var kv in ChargesParPhase(cs, u, triphase))
                {
                    string sv = Math.Round(kv.Value.Item1, 1).ToString("0.#", Inv2), sc = Math.Round(kv.Value.Item2, 2).ToString("0.##", Inv2);
                    string kC = "Charge " + kv.Key + " (VA)", kI = "Courant " + kv.Key + " (A)";
                    if (!t.Params.ContainsKey(kC) || t.Params[kC] != sv || !t.Params.ContainsKey(kI) || t.Params[kI] != sc) { t.Params[kC] = sv; t.Params[kI] = sc; change = true; }
                }
                if (!t.Params.ContainsKey("Alimenté par")) { t.Params["Alimenté par"] = ""; change = true; }
                if (change) Diffuser(t);
            }
            RecalculerAlimentation();
        }

        /// <summary>Nom affiché d'un circuit selon le « Nommage des circuits » du tableau. Source Autodesk « Assign circuit names » : cinq options (Prefixed, Standard, Panel Name, By Phase,
        /// By Project Setting) ; exemples lus : Standard = 1, 2, 3 ; Panel Name = P1-C1, P1-C2 ; By Phase = A1, A2, B1 (lettres modifiables). La page ne décrit ni « Prefixed » ni « By Project Setting » :
        /// « Par projet » n'est PAS reproduit. SUPPOSITIONS : « Préfixé » = préfixe + séparateur + numéro ; « Nom du tableau » = tableau + séparateur + « C » + numéro ; « Par phase » = lettre A / B / C
        /// (L1 / L2 / L3 ; « ABC » pour trois phases) + rang du circuit dans sa phase (ordre des numéros) ; séparateur « - » par défaut.</summary>
        public static string NomCircuit(string mode, string tableau, int numero, string prefixe, string separateur, string phase, int rangPhase)
        {
            string sep = separateur ?? "-";
            switch ((mode ?? "").Trim())
            {
                case "Préfixé": return (prefixe ?? "") + sep + numero;
                case "Nom du tableau": return tableau + sep + "C" + numero;
                case "Par phase": return (phase == "L1" ? "A" : phase == "L2" ? "B" : phase == "L3" ? "C" : "ABC") + rangPhase;
                default: return numero.ToString();
            }
        }

        /// <summary>Calcule « Nom du circuit » (lecture seule) de chaque circuit et réserve d'après les paramètres « Nommage des circuits », « Préfixe des circuits » et « Séparateur de préfixe » de son tableau.</summary>
        void NommerCircuits(List<Item> circuits)
        {
            var tableaux = _projet.Objets.Where(EstTableau).GroupBy(o => o.Nom).ToDictionary(g => g.Key, g => g.First());
            foreach (var g in circuits.GroupBy(c => c.Valeur("Tableau")))
            {
                Objet t; tableaux.TryGetValue(g.Key, out t);
                string mode = t != null && t.Params.ContainsKey("Nommage des circuits") ? t.Params["Nommage des circuits"] : "Standard";
                string pre = t != null && t.Params.ContainsKey("Préfixe des circuits") ? t.Params["Préfixe des circuits"] : "";
                string sep = t != null && t.Params.ContainsKey("Séparateur de préfixe") && t.Params["Séparateur de préfixe"] != "" ? t.Params["Séparateur de préfixe"] : "-";
                var rang = new Dictionary<string, int>();
                foreach (Item c in g.OrderBy(c => Num(c.Valeur("Numéro de circuit"))))
                {
                    string ph = c.Valeur("Nombre de pôles", "1") == "3" ? "L1-L2-L3" : c.Valeur("Phase", "L1");
                    int r; rang.TryGetValue(ph, out r); rang[ph] = ++r;
                    string nom = NomCircuit(mode, g.Key, (int)Num(c.Valeur("Numéro de circuit")), pre, sep, ph, r);
                    if (c.Valeur("Nom du circuit") != nom) { c.Params["Nom du circuit"] = nom; DiffuserItem(c); }
                }
            }
        }

        /// <summary>Alimentation entre tableaux. Source Autodesk « About Electrical Analytical Component Parameters » : « Supply From » = le composant amont ; « Total Connected » = charge apparente connectée.
        /// L'aide lue ne dit PAS comment Revit cumule l'aval dans l'amont : SUPPOSITIONS de DirectBIM : « Alimenté par » nomme le tableau amont ; « Charge aval (VA) » = somme des charges apparentes totales de tous les tableaux
        /// alimentés directement ou non ; « Charge totale avec aval (VA) » = charge propre + aval (la charge propre n'est pas modifiée) ; contrôle « Tableau amont introuvable » ou « Alimentation en boucle ».</summary>
        void RecalculerAlimentation()
        {
            var tabs = _projet.Objets.Where(EstTableau).ToList();
            var parNom = new Dictionary<string, Objet>(StringComparer.CurrentCultureIgnoreCase);
            foreach (Objet t in tabs) if (!string.IsNullOrEmpty(t.Nom) && !parNom.ContainsKey(t.Nom)) parNom[t.Nom] = t;
            foreach (Objet t in tabs)
            {
                string amont = t.Params.ContainsKey("Alimenté par") ? (t.Params["Alimenté par"] ?? "").Trim() : "";
                double aval = 0; string ctl = "";
                foreach (Objet autre in tabs)   // descendants : on remonte la chaîne d'alimentation de chaque autre tableau jusqu'à t
                {
                    if (autre == t) continue;
                    var vus = new HashSet<Objet> { autre }; Objet cur = autre;
                    while (true)
                    {
                        string a = cur.Params.ContainsKey("Alimenté par") ? (cur.Params["Alimenté par"] ?? "").Trim() : "";
                        Objet up; if (a == "" || !parNom.TryGetValue(a, out up) || !vus.Add(up)) break;
                        if (up == t) { aval += Num(autre.Params.ContainsKey("Charge apparente totale (VA)") ? autre.Params["Charge apparente totale (VA)"] : "0"); break; }
                        cur = up;
                    }
                }
                if (amont != "")
                {
                    Objet up; var vus = new HashSet<Objet> { t };
                    if (!parNom.TryGetValue(amont, out up)) ctl = "Tableau amont introuvable";
                    else
                    {
                        while (up != null) { if (!vus.Add(up)) { ctl = "Alimentation en boucle"; break; } string a = up.Params.ContainsKey("Alimenté par") ? (up.Params["Alimenté par"] ?? "").Trim() : ""; if (a == "" || !parNom.TryGetValue(a, out up)) break; }
                        if (ctl == "") ctl = "OK";
                    }
                    if (ctl == "Alimentation en boucle") aval = 0;
                }
                string sav = Math.Round(aval, 1).ToString("0.#", Inv2), stot = Math.Round(aval + Num(t.Params.ContainsKey("Charge apparente totale (VA)") ? t.Params["Charge apparente totale (VA)"] : "0"), 1).ToString("0.#", Inv2);
                Func<string, string> lire = k => t.Params.ContainsKey(k) ? t.Params[k] : null;
                if (lire("Charge aval (VA)") != sav || lire("Charge totale avec aval (VA)") != stot || lire("Contrôle de l'alimentation") != ctl)
                { t.Params["Charge aval (VA)"] = sav; t.Params["Charge totale avec aval (VA)"] = stot; t.Params["Contrôle de l'alimentation"] = ctl; Diffuser(t); }
            }
        }

        /// <summary>Charge (VA) et courant (A) de chacune des phases L1, L2, L3 d'un tableau. Source Autodesk « Current Calculations » : total = somme des phases ;
        /// triphasé équilibré : charge de phase / tension phase-neutre ; déséquilibré : Revit décompose en couches (partagée par les 3 phases : plus petite charge / tension
        /// phase-neutre ; partagée par 2 phases : écart entre la 2e et la plus petite, doublé, / tension entre phases ; sur 1 phase : reste / tension phase-neutre) et chaque phase
        /// somme les couches qu'elle porte. SUPPOSITIONS : un circuit « L1-L2-L3 » répartit sa charge à parts égales ; la tension du tableau est la tension entre phases
        /// (tension phase-neutre = U / √3), comme pour le courant total ; sans circuit triphasé, courant = charge / tension.</summary>
        static Dictionary<string, Tuple<double, double>> ChargesParPhase(List<Item> circuits, double u, bool triphase)
        {
            var ch = new Dictionary<string, double> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
            foreach (Item c in circuits)
            {
                double va = Num(c.Valeur("Charge apparente (VA)")); string ph = c.Valeur("Phase");
                if (ch.ContainsKey(ph)) ch[ph] += va;
                else if (ph == "L1-L2-L3" || c.Valeur("Nombre de pôles", "1") == "3") foreach (string k in ch.Keys.ToList()) ch[k] += va / 3;
            }
            var res = new Dictionary<string, Tuple<double, double>>();
            if (!triphase) { foreach (var kv in ch) res[kv.Key] = Tuple.Create(kv.Value, kv.Value / u); return res; }
            double lg = u / Math.Sqrt(3), plusPetite = ch.Values.Min();
            var ordre = ch.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();   // croissant ; égalités : L1, L2, L3
            double deuxieme = ch[ordre[1]];
            for (int r = 0; r < 3; r++)
            {
                string k = ordre[r]; double i = plusPetite / lg;
                if (r >= 1) i += 2 * (deuxieme - plusPetite) / u;
                if (r == 2) i += (ch[k] - deuxieme) / lg;
                res[k] = Tuple.Create(ch[k], i);
            }
            return res;
        }

        static readonly double[] SectionsCuivre = { 1.5, 2.5, 4, 6, 10, 16, 25, 35, 50, 70, 95, 120, 150, 185, 240 };   // série normalisée (mm²)

        /// <summary>Chute de tension (V) = L x R x I (aide Autodesk « About Wire Sizing » : L longueur aller, R résistance du conducteur par unité de longueur, I courant).
        /// R = résistivité / section ; résistivité du cuivre 0,0225 ohm.mm²/m : valeur de départ à moi (Revit la lit dans les tables du type de fil).</summary>
        static double ChuteTension(double longueur, double section, double courant, double resistivite = 0.0225) { return longueur * (resistivite / section) * courant; }

        /// <summary>Matériau du conducteur d'un circuit (Cuivre / Aluminium) : source Autodesk « Wire Sizing Reference » (propriété « Material » du type de fil : Copper ou Aluminum).
        /// ÉCART ASSUMÉ avec Revit : la même page dit que Revit suppose toujours du cuivre pour la chute de tension. Ici l'aluminium utilise 0,036 ohm.mm²/m
        /// (SUPPOSITION : valeur usuelle, même convention que le 0,0225 du cuivre) ; les tables d'intensité admissible de l'aluminium ne sont pas reprises.</summary>
        static double Resistivite(Item c) { return string.Equals(c.Valeur("Matériau du conducteur", "Cuivre"), "Aluminium", StringComparison.CurrentCultureIgnoreCase) ? 0.036 : 0.0225; }

        /// <summary>Lignes en parallèle d'un circuit : source Autodesk « About Circuit Properties » (# of Runs : nombre de conducteurs en parallèle alimentant le circuit).
        /// SUPPOSITIONS (l'aide ne les donne pas) : le courant se partage également entre les lignes, donc la chute de tension et le choix de la section se calculent sur courant / lignes ;
        /// « Nombre de conducteurs » = (phase + neutre + terre) x lignes ; borné à 1 - 10.</summary>
        static double Lignes(Item c) { return Math.Max(1, Math.Min(10, Math.Floor(Num(c.Valeur("Lignes en parallèle", "1"))))); }

        /// <summary>Longueur du circuit (m) = somme des distances le long de X, Y et Z (aide Autodesk « About Circuit Properties » : Length). Le parcours (tableau, puis
        /// toujours l'appareil le plus proche non relié) est une SUPPOSITION : l'aide ne décrit pas l'ordre des appareils.</summary>
        double LongueurCircuit(Item c, List<Objet> appareils)
        {
            var tab = _projet.Objets.FirstOrDefault(o => EstTableau(o) && o.Nom == c.Valeur("Tableau"));
            var reste = new List<Objet>(appareils); double x = 0, y = 0, z = 0, tot = 0;
            if (tab != null) { x = tab.X; y = tab.Y; z = tab.Z; } else { x = reste[0].X; y = reste[0].Y; z = reste[0].Z; reste.RemoveAt(0); }
            while (reste.Count > 0)
            {
                Objet p = reste.OrderBy(o => Math.Abs(o.X - x) + Math.Abs(o.Y - y) + Math.Abs(o.Z - z)).First();
                tot += Math.Abs(p.X - x) + Math.Abs(p.Y - y) + Math.Abs(p.Z - z); x = p.X; y = p.Y; z = p.Z; reste.Remove(p);
            }
            return tot;
        }

        /// <summary>
        /// Résumé des charges d'un tableau par classification de charge (une ligne de texte par classification, puis le total) : charge connectée, facteur de demande, charge estimée
        /// = « Load Summary » du tableau de répartition de Revit (titres des pages Autodesk « Panel schedule - Load summary automatic and some questions about classification and demand factors »
        /// et « Formulas for Panel Schedule Load Summary » ; le CONTENU de ces pages n'a pas pu être lu : SUPPOSITION sur les colonnes, le texte et la place sous les circuits).
        /// Les réserves ne comptent pas (comme les totaux du tableau par défaut).
        /// </summary>
        internal static List<string> ResumeClassifications(Projet p, string tableau)
        {
            var res = new List<string>();
            var cs = p.Items.Where(i => i.Genre == "circuit" && i.Valeur("Tableau") == tableau && !EstReserve(i)).ToList();
            Func<double, string> f = v => Math.Round(v, 1).ToString("0.#", Inv2);
            double tc = 0, te = 0;
            foreach (var g in cs.GroupBy(c => ClassificationDe(c)).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
            {
                double co = g.Sum(c => Num(c.Valeur("Charge apparente (VA)"))), es = g.Sum(c => Num(c.Valeur("Charge estimée (VA)", c.Valeur("Charge apparente (VA)"))));
                tc += co; te += es;
                res.Add((g.Key.Length > 0 ? g.Key : "Sans classification") + " : connectée " + f(co) + " VA, facteur de demande " + f(co > 0 ? es / co * 100 : 100) + " %, estimée " + f(es) + " VA");
            }
            if (res.Count > 0) res.Add("Total : connectée " + f(tc) + " VA, facteur de demande " + f(tc > 0 ? te / tc * 100 : 100) + " %, estimée " + f(te) + " VA");
            return res;
        }

        /// <summary>Classification de charge d'un circuit : celle qu'on lui a donnée, sinon son type de système (Éclairage, Force, Autre).</summary>
        static string ClassificationDe(Item circuit)
        {
            string c = circuit.Valeur("Classification de charge", ""); return c.Length > 0 ? c : circuit.Valeur("Type de système", "");
        }

        /// <summary>
        /// Facteur de demande (%) d'une classification de charge pour la charge connectée totale d'un tableau (aide Autodesk « Demand factors » : le facteur de demande
        /// est rattaché à la classification de charge, la charge estimée = charge x facteur ; méthode constante, ou « par charge » avec un seul pourcentage pour la charge totale).
        /// Sans classification de ce nom : 100 %.
        /// </summary>
        internal double FacteurDemande(string classification, double totalVA)
        {
            Item c = _projet.Items.FirstOrDefault(i => i.Genre == "classification" && string.Equals(i.Nom, classification, StringComparison.CurrentCultureIgnoreCase));
            if (c == null) return 100;
            if (c.Valeur("Méthode", "Constante").StartsWith("Par charge"))
            {
                double f = 100, meilleur = double.NegativeInfinity;
                foreach (string t in c.Valeur("Tranches (VA=%)", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] p = t.Split('='); double seuil, v;
                    if (p.Length == 2 && Formule.Nombre(p[0], out seuil) && Formule.Nombre(p[1], out v) && seuil <= totalVA && seuil >= meilleur) { meilleur = seuil; f = v; }
                }
                return f;
            }
            string s = c.Valeur("Facteur de demande (%)", "100"); double d; return Formule.Nombre(s, out d) ? d : 100;
        }

        /// <summary>Charge estimée de chaque circuit (et de ses appareils) = charge x facteur de demande de sa classification, calculé sur la charge totale de cette classification dans le tableau.</summary>
        void AppliquerFacteursDemande(List<Item> circuits, Dictionary<string, List<Objet>> parCircuit)
        {
            foreach (var g in circuits.GroupBy(c => c.Valeur("Tableau") + "|" + ClassificationDe(c)))
            {
                double df = FacteurDemande(ClassificationDe(g.First()), g.Sum(c => Num(c.Valeur("Charge apparente (VA)"))));
                string sdf = Math.Round(df, 2).ToString("0.##", Inv2);
                foreach (Item c in g)
                {
                    string se = Math.Round(Num(c.Valeur("Charge apparente (VA)")) * df / 100, 1).ToString("0.#", Inv2);
                    if (c.Valeur("Facteur de demande (%)") != sdf || c.Valeur("Charge estimée (VA)") != se) { c.Params["Facteur de demande (%)"] = sdf; c.Params["Charge estimée (VA)"] = se; DiffuserItem(c); }
                    foreach (Objet o in parCircuit[c.Nom])   // les colonnes du tableau lisent les appareils
                    {
                        o.Params["Facteur de demande (%)"] = sdf;
                        o.Params["Charge estimée (VA)"] = Math.Round(Num(o.Params.ContainsKey("Charge apparente (VA)") ? o.Params["Charge apparente (VA)"] : "0") * df / 100, 1).ToString("0.#", Inv2);
                    }
                }
            }
        }

        /// <summary>Ajouter au circuit : relie les appareils sélectionnés à un circuit existant (Revit : « Edit Circuit > Add to Circuit »).</summary>
        void AjouterAuCircuit()
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null && !o.EstCdc && !EstTableau(o)).ToList();
            var noms = _projet.Items.Where(i => i.Genre == "circuit" && !EstReserve(i)).Select(i => i.Nom).OrderBy(x => x, new Naturel()).ToArray();
            if (objs.Count == 0 || noms.Length == 0) { _etat.Text = "Ajouter au circuit : sélectionne des appareils ; il faut au moins un circuit."; return; }
            string nom = Choisir("Circuit", noms); if (string.IsNullOrEmpty(nom)) return;
            Item c = _projet.Items.First(i => i.Genre == "circuit" && i.Nom == nom);
            Modifier("Ajouter au circuit " + nom, objs, o =>
            {
                o.Params["Circuit"] = nom; o.Params["Tableau"] = c.Valeur("Tableau"); o.Params["Numéro de circuit"] = c.Valeur("Numéro de circuit");
                o.Params["Type de système"] = c.Valeur("Type de système"); o.Params["Tension (V)"] = c.Valeur("Tension (V)"); o.Params["Nombre de pôles"] = c.Valeur("Nombre de pôles");
            }, true);
        }

        /// <summary>Retirer du circuit : détache les appareils sélectionnés ; un circuit sans appareil disparaît.</summary>
        void RetirerDuCircuit()
        {
            var objs = _selIds.Select(Trouver).Where(o => o != null && o.Params.ContainsKey("Circuit")).ToList();
            if (objs.Count == 0) { _etat.Text = "Retirer du circuit : sélectionne des appareils reliés à un circuit."; return; }
            Modifier("Retirer du circuit", objs, SansCircuit, true);
        }

        /// <summary>Sélectionner le circuit : tous les appareils du ou des circuits de la sélection.</summary>
        void SelectionnerCircuit()
        {
            var noms = new HashSet<string>(_selIds.Select(Trouver).Where(o => o != null && o.Params.ContainsKey("Circuit")).Select(o => o.Params["Circuit"]));
            if (noms.Count == 0) { _etat.Text = "Sélectionne un appareil relié à un circuit."; return; }
            var ids = _projet.Objets.Where(o => o.Params.ContainsKey("Circuit") && noms.Contains(o.Params["Circuit"])).Select(o => o.Id).ToList();
            _selIds.Clear(); _selIds.AddRange(ids);
            Envoyer(System.Text.Json.JsonSerializer.Serialize(new { t = "sel", ids }));
            _etat.Text = ids.Count + " appareil(s) dans " + string.Join(", ", noms) + ".";
        }

        /// <summary>Bouton « Tableau » : nomenclature des circuits d'un tableau (une ligne par circuit, charges totalisées), comme le tableau de répartition de Revit.</summary>
        void NouveauTableauCircuits()
        {
            var tableaux = _projet.Items.Where(i => i.Genre == "circuit").Select(i => i.Valeur("Tableau")).Distinct().OrderBy(x => x).ToList();
            if (tableaux.Count == 0) { _etat.Text = "Aucun circuit : crée d'abord un circuit avec le bouton Circuit."; return; }
            string t = tableaux.Count == 1 ? tableaux[0] : Choisir("Tableau", tableaux.ToArray());
            if (t.Length == 0) return;
            FinAjoutItem(ListeTableau(t));
        }

        /// <summary>Nomenclatures de départ : liste des pièces (surfaces totalisées) et appareils par pièce.</summary>
        void NomenclatureDepart()
        {
            string choix = Choisir("Nomenclature", new[] { "Pièces (surfaces)", "Pièces (finitions)", "Appareils par pièce", "Chemins de câbles (longueurs)", "Conduits (longueurs)", "Raccords de chemins de câbles", "Murs (longueurs, surfaces, volumes)", "Liste des planches", "Tableau de répartition (circuits)" }); if (string.IsNullOrEmpty(choix)) return;
            var l = new Item { Genre = "liste" }; l.Params["Source"] = "Tous";
            if (choix.StartsWith("Pièces (finitions)")) { l.Nom = "Finitions des pièces"; l.Params["Filtres"] = "Catégorie|Equal|Pièces"; l.Params["Colonnes"] = "Numéro,Nom,Occupation,Plinthe,Finition du sol,Finition des murs,Finition du plafond,Commentaires"; l.Params["Trier par"] = "Numéro"; }
            else if (choix.StartsWith("Pièces")) { l.Nom = "Pièces"; l.Params["Filtres"] = "Catégorie|Equal|Pièces"; l.Params["Colonnes"] = "Numéro,Nom,Niveau,Σ Surface (m²),Σ Volume (m³),Périmètre (m)"; l.Params["Regrouper par"] = "Numéro"; }
            else if (choix.StartsWith("Appareils")) { l.Nom = "Appareils par pièce"; l.Params["Filtres"] = "Circuit|HasValue|"; l.Params["Colonnes"] = "Pièce,Famille,Circuit,Σ Charge apparente (VA)"; l.Params["Regrouper par"] = "Pièce"; }
            else if (choix.StartsWith("Tableau de répartition")) { l.Nom = "Tableau de répartition"; l.Params["Source"] = "Circuits"; l.Params["Colonnes"] = "Tableau,Numéro de circuit,Nom de la charge,Phase,Nombre de pôles,Σ Charge apparente (VA),Calibre (A),Section retenue (mm²),Chute de tension (%),Notes du circuit"; l.Params["Regrouper par"] = "Tableau"; l.Params["Trier par"] = "Numéro de circuit"; }
            else if (choix.StartsWith("Liste des planches")) { l.Nom = "Liste des planches"; l.Params["Source"] = "Planches"; l.Params["Colonnes"] = "Numéro,Nom,Format,Indice,Statut,Date,Vues,Dernière révision"; l.Params["Trier par"] = "Numéro"; }
            else if (choix.StartsWith("Murs")) { l.Nom = "Murs"; l.Params["Filtres"] = "Catégorie|Equal|Murs"; l.Params["Colonnes"] = "Type,Niveau,Σ Longueur (m),Σ Surface (m²),Σ Volume (m³)"; l.Params["Regrouper par"] = "Type"; }
            else if (choix.StartsWith("Conduits")) { l.Nom = "Conduits"; l.Params["Filtres"] = "Catégorie|Equal|Conduits"; l.Params["Colonnes"] = "Désignation,Σ Longueur (m)"; l.Params["Regrouper par"] = "Désignation"; }
            else if (choix.StartsWith("Raccords")) { l.Nom = "Raccords de chemins de câbles"; l.Params["Filtres"] = "Catégorie|Equal|" + CategorieRaccords; l.Params["Colonnes"] = "Désignation"; l.Params["Regrouper par"] = "Désignation"; }
            else { l.Nom = "Chemins de câbles"; l.Params["Filtres"] = "Catégorie|Equal|Chemins de câbles"; l.Params["Colonnes"] = "Désignation,Σ Longueur (m)"; l.Params["Regrouper par"] = "Désignation"; }
            FinAjoutItem(l);
        }

        /// <summary>Bilan par phase d'un tableau (équivalent des totaux de phase du tableau de répartition de Revit) : une ligne par phase, charges totalisées.</summary>
        void NouveauBilanTableau()
        {
            var tableaux = _projet.Items.Where(i => i.Genre == "circuit").Select(i => i.Valeur("Tableau")).Distinct().OrderBy(x => x).ToList();
            if (tableaux.Count == 0) { _etat.Text = "Aucun circuit : crée d'abord un circuit avec le bouton Circuit."; return; }
            string t = tableaux.Count == 1 ? tableaux[0] : Choisir("Tableau", tableaux.ToArray());
            if (string.IsNullOrEmpty(t)) return;
            var l = new Item { Genre = "liste", Nom = "Bilan " + t };
            l.Params["Source"] = "Tous"; l.Params["Filtres"] = "Tableau|Equal|" + t;
            l.Params["Colonnes"] = "Phase,Σ Charge apparente (VA),Σ Charge estimée (VA)"; l.Params["Regrouper par"] = "Phase";
            FinAjoutItem(l);
        }

        Item ListeTableau(string tableau)
        {
            var l = new Item { Genre = "liste", Nom = "Tableau " + tableau };
            l.Params["Source"] = "Tous"; l.Params["Filtres"] = "Tableau|Equal|" + tableau;
            l.Params["Colonnes"] = "Circuit,Phase,Type de système,Tension (V),Nombre de pôles,Calibre (A),Contrôle,Σ Charge apparente (VA),Σ Charge estimée (VA)";
            l.Params["Regrouper par"] = "Circuit";
            return l;
        }
    }
}
