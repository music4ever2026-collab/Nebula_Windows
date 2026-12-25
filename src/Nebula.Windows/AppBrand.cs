using Microsoft.UI.Xaml;

namespace Nebula.Windows;

internal static class AppBrand
{
    internal static string PathFor(string filename)=>Path.Combine(AppContext.BaseDirectory,"Assets","Brand",filename);
    internal static void TryApply(Window window)
    {
        try
        {
            string path=PathFor("NEBULA.ico");
            if(File.Exists(path))window.AppWindow.SetIcon(path);
        }
        catch(Exception){/* branding never prevents opening the app */}
    }
}
