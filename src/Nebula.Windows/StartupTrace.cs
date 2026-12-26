using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;

namespace Nebula.Windows;

// User-requested early startup trace. It contains fixed startup stages,
// runtime information and static markup errors, not media or user data.
// Each line is flushed as a separate append so a crash leaves the last stage.
internal static class StartupTrace
{
    private static readonly object Gate=new();
    private static string[] _files=[];
    private static DateTimeOffset _started;
    private static int _lines;
    private const int MaxLines=160;
#if NEBULA_PERSONAL
    private const string Edition="Personal";
    private const string AppFolder="PersonalWindows";
#else
    private const string Edition="Standard";
    private const string AppFolder="Windows";
#endif

    internal static bool IsInStartup=>DateTimeOffset.UtcNow-_started<TimeSpan.FromSeconds(60);

    [ModuleInitializer]
    internal static void Start()
    {
        try
        {
            _started=DateTimeOffset.UtcNow;
            var filename=$"RMC-Startlog-{Edition}.txt";
            var locations=new List<string>();
            var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if(!string.IsNullOrEmpty(desktop)&&Directory.Exists(desktop))locations.Add(Path.Combine(desktop,filename));
            var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NEBULA",AppFolder);
            try{Directory.CreateDirectory(local);locations.Add(Path.Combine(local,filename));}catch(Exception){}
            var writable=new List<string>();
            foreach(var path in locations.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                    File.WriteAllText(path,$"Rocky Media Center 1.2 - {Edition} - Startup\n",Encoding.UTF8);
                    writable.Add(path);
                }
                catch(Exception){}
            }
            _files=writable.ToArray();
            Step("Managed module initialized");
            Step("OS="+Environment.OSVersion.Version+"; process="+RuntimeInformation.ProcessArchitecture+
                "; .NET="+RuntimeInformation.FrameworkDescription);
            foreach(var file in new[]{"resources.pri","App.xbf","MainWindow.xbf","Microsoft.UI.Xaml.Controls.pri"})
                Step(file+" present="+File.Exists(Path.Combine(AppContext.BaseDirectory,file)));
            AppDomain.CurrentDomain.UnhandledException+=(_,args)=>
            {
                if(IsInStartup&&args.ExceptionObject is Exception error)Failure("AppDomain.UnhandledException",error);
            };
        }
        catch(Exception){}
    }

    internal static void Step(string text)
    {
        try
        {
            lock(Gate)
            {
                if(_lines++>=MaxLines)return;
                string record=$"{DateTimeOffset.UtcNow:O} {text}\n";
                foreach(var path in _files)
                {
                    try
                    {
                        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                        File.AppendAllText(path,record,Encoding.UTF8);
                    }
                    catch(Exception){}
                }
            }
        }
        catch(Exception){}
    }

    internal static string StaticMarkupMessage(string stage,Exception error)
    {
        // Only the static XAML parser's message. No generic exception messages
        // from user file/media operations. Redact local application/user paths.
        if(!stage.EndsWith(".InitializeComponent",StringComparison.Ordinal)||
            error.GetType().FullName!="Microsoft.UI.Xaml.Markup.XamlParseException")return "";
        try
        {
            var text=error.Message??"";
            foreach(var path in new[]{AppContext.BaseDirectory,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)})
                if(!string.IsNullOrEmpty(path))text=text.Replace(path,"[local path]",StringComparison.OrdinalIgnoreCase);
            text=text.Replace('\r',' ').Replace('\n',' ').Trim();
            return "XAML message: "+text[..Math.Min(text.Length,1200)];
        }
        catch(Exception){return "";}
    }

    internal static void Failure(string stage,Exception error)
    {
        Step("FAILED "+stage+": "+error.GetType().FullName+$" HRESULT=0x{error.HResult:X8}");
        var markup=StaticMarkupMessage(stage,error);
        if(markup.Length>0)Step(markup);
        try
        {
            foreach(var frame in new StackTrace(error,false).GetFrames().Take(8))
            {
                var method=frame.GetMethod();
                if(method!=null)Step("at "+method.DeclaringType?.FullName+"."+method.Name);
            }
        }
        catch(Exception){}
    }
}
