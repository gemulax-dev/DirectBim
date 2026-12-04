using System;
using System.IO;
using System.Windows;

namespace DirectBim
{
    public static class Programme
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                // l'écran des profils est la première fenêtre : il ne doit pas fermer l'application en se fermant
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) => { Journal(e.Exception); MessageBox.Show(e.Exception.Message + "\n\n(détail : " + Fichier() + ")", "DirectBIM"); e.Handled = true; };
                var choix = new FenetreProfils();
                if (choix.ShowDialog() != true || choix.Choisi == null) return;
                var principale = new Fenetre(choix.Choisi);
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
