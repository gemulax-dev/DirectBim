using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;

namespace DirectBim
{
    /// <summary>Icône de la fenêtre (logo DirectBIM). La barre de titre reste celle de Windows.</summary>
    public partial class Fenetre
    {
        void PoserIcone()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icone.png"))
            {
                if (s == null) return;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
                Icon = b;
            }
        }
    }
}
