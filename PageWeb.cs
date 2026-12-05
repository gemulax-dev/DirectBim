using System.IO;
using System.Reflection;

namespace DirectBim
{
    /// <summary>Page du moteur 3D (WebGL, three.js) affichée dans l'application. Le code vit dans Ressources/page.html (vérifiable avec tools/verifier-js.sh).</summary>
    public static class PageWeb
    {
        static string _html;

        public static string Html
        {
            get
            {
                if (_html == null)
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("page.html"))
                    using (var r = new StreamReader(s)) _html = r.ReadToEnd();
                return _html;
            }
        }
    }
}
