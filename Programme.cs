using System;
using System.IO;
using System.Windows;

namespace DirectBim
{
    public static class Programme
    {
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        public static void Main(string[] args)
        {
            // identité propre dans la barre des tâches : ne se range plus sous l'ancien bouton épinglé (ancien logo)
            try { SetCurrentProcessExplicitAppUserModelID("DirectBIM.Logiciel.2"); } catch { }
            bool test = args.Length >= 3 && args[0] == "--test";
            try
            {
                // l'écran des profils est la première fenêtre : il ne doit pas fermer l'application en se fermant
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) => { Journal(e.Exception); if (test) { try { File.AppendAllText(Path.Combine(args[2], "erreurs.txt"), e.Exception + "\n"); } catch { } e.Handled = true; return; } MessageBox.Show(e.Exception.Message + "\n\n(détail : " + Fichier() + ")", "DirectBIM"); e.Handled = true; };
                Profil choisi;
                if (test) { choisi = new Profil { Pseudo = "Test", Icone = "🤖" }; Directory.CreateDirectory(args[2]); }
                else
                {
                    var choix = new FenetreProfils();
                    if (choix.ShowDialog() != true || choix.Choisi == null) return;
                    choisi = choix.Choisi;
                }
                var principale = new Fenetre(choisi);
                if (test && args.Length > 3 && args[3] == "boutons") principale.AutotestBoutons(args[1], args[2]);
                else if (test) principale.Autotest(args[1], args[2], args.Length > 3 && args[3] == "natif" ? 23 : 0);
                app.MainWindow = principale;
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.Run(principale);
            }
            catch (Exception ex)
            {
                Journal(ex);
                MessageBox.Show(ex.Message + "\n\n(détail : " + Fichier() + ")", "DirectBIM : erreur au démarrage");
            }
        }

        static string Fichier()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DirectBIM", "erreur.txt");
        }

        static void Journal(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Fichier()));
                File.AppendAllText(Fichier(), DateTime.Now + "  " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }
    }
}
