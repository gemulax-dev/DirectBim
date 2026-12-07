using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DirectBim
{
    /// <summary>
    /// Formules des colonnes calculées d'une nomenclature (aide Autodesk « Calculated Value » : une formule écrite avec les champs déjà présents
    /// dans la nomenclature, ou un pourcentage d'un champ par rapport au total). Syntaxe : [Nom de la colonne], nombres, + - * / et parenthèses,
    /// fonctions round, roundup, rounddown, sqrt, abs (les mêmes noms que dans l'éditeur de familles de Revit), constante pi.
    /// Un champ vide ou non numérique, ou une division par zéro, donne une cellule vide.
    /// </summary>
    public static class Formule
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static double? Evaluer(string expression, Func<string, double?> champ)
        {
            try { var p = new Analyse { S = expression ?? "", Champ = champ }; double? v = p.Somme(); p.Fin(); return v; }
            catch (FormatException) { return null; }
        }

        public static bool Nombre(string texte, out double v)
        {
            return double.TryParse((texte ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        public static string Texte(double? v) { return v.HasValue && !double.IsNaN(v.Value) && !double.IsInfinity(v.Value) ? Math.Round(v.Value, 3).ToString("0.###", Inv) : ""; }

        class Analyse
        {
            public string S; public Func<string, double?> Champ; int i;

            char Cour() { while (i < S.Length && char.IsWhiteSpace(S[i])) i++; return i < S.Length ? S[i] : '\0'; }
            public void Fin() { if (Cour() != '\0') throw new FormatException("reste du texte"); }

            public double? Somme()
            {
                double? a = Produit();
                while (Cour() == '+' || Cour() == '-') { char o = S[i++]; double? b = Produit(); a = o == '+' ? a + b : a - b; }
                return a;
            }

            double? Produit()
            {
                double? a = Unaire();
                while (Cour() == '*' || Cour() == '/')
                {
                    char o = S[i++]; double? b = Unaire();
                    if (o == '*') a = a * b; else a = b.HasValue && Math.Abs(b.Value) > 1e-12 ? a / b : null;
                }
                return a;
            }

            double? Unaire()
            {
                if (Cour() == '-') { i++; return -Unaire(); }
                if (Cour() == '+') { i++; return Unaire(); }
                return Atome();
            }

            double? Atome()
            {
                char c = Cour();
                if (c == '(') { i++; double? v = Somme(); if (Cour() != ')') throw new FormatException("parenthèse"); i++; return v; }
                if (c == '[')
                {
                    int j = S.IndexOf(']', i); if (j < 0) throw new FormatException("crochet");
                    string nom = S.Substring(i + 1, j - i - 1); i = j + 1; return Champ(nom.Trim());
                }
                if (char.IsDigit(c) || c == '.')
                {
                    int d = i; while (i < S.Length && (char.IsDigit(S[i]) || S[i] == '.' || (S[i] == ',' && i + 1 < S.Length && char.IsDigit(S[i + 1])))) i++;
                    double v; if (!double.TryParse(S.Substring(d, i - d).Replace(',', '.'), NumberStyles.Float, Inv, out v)) throw new FormatException("nombre"); return v;
                }
                if (char.IsLetter(c))
                {
                    int d = i; while (i < S.Length && char.IsLetter(S[i])) i++;
                    string f = S.Substring(d, i - d).ToLowerInvariant();
                    if (f == "pi") return Math.PI;
                    if (Cour() != '(') throw new FormatException("fonction");
                    i++; double? a = Somme(); if (Cour() != ')') throw new FormatException("parenthèse"); i++;
                    if (!a.HasValue) return null;
                    switch (f)
                    {
                        case "round": return Math.Round(a.Value, MidpointRounding.AwayFromZero);
                        case "roundup": return Math.Ceiling(a.Value);
                        case "rounddown": return Math.Floor(a.Value);
                        case "sqrt": return a.Value < 0 ? (double?)null : Math.Sqrt(a.Value);
                        case "abs": return Math.Abs(a.Value);
                    }
                    throw new FormatException("fonction inconnue");
                }
                throw new FormatException("jeton");
            }
        }
    }
}
