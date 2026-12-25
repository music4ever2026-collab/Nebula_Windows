using System.Runtime.InteropServices;

namespace Nebula.Windows;

// Standard Windows Shell IFileOperation ABI (Windows SDK ShObjIdl_core.idl).
// The worker is an STA and its sink vetoes non-recycle or unexpected items.
[ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ICommanderShellItem
{
    [PreserveSig] int BindToHandler(IntPtr bind,ref Guid bhid,ref Guid riid,out IntPtr result);
    [PreserveSig] int GetParent(out ICommanderShellItem parent);
    [PreserveSig] int GetDisplayName(uint sigdn,out IntPtr name);
    [PreserveSig] int GetAttributes(uint mask,out uint attributes);
    [PreserveSig] int Compare(ICommanderShellItem item,uint hint,out int order);
}
[ComVisible(true),Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ICommanderRecycleSink
{
    [PreserveSig] int StartOperations();
    [PreserveSig] int FinishOperations(int hr);
    [PreserveSig] int PreRenameItem(uint flags,ICommanderShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int PostRenameItem(uint flags,ICommanderShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string name,int hr,ICommanderShellItem? created);
    [PreserveSig] int PreMoveItem(uint flags,ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int PostMoveItem(uint flags,ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name,int hr,ICommanderShellItem? created);
    [PreserveSig] int PreCopyItem(uint flags,ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int PostCopyItem(uint flags,ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name,int hr,ICommanderShellItem? created);
    [PreserveSig] int PreDeleteItem(uint flags,ICommanderShellItem item);
    [PreserveSig] int PostDeleteItem(uint flags,ICommanderShellItem item,int hr,ICommanderShellItem? created);
    [PreserveSig] int PreNewItem(uint flags,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int PostNewItem(uint flags,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.LPWStr)] string template,uint attrs,int hr,ICommanderShellItem? created);
    [PreserveSig] int UpdateProgress(uint total,uint done);
    [PreserveSig] int ResetTimer();
    [PreserveSig] int PauseTimer();
    [PreserveSig] int ResumeTimer();
}
[ComImport,Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICommanderFileOperation
{
    [PreserveSig] int Advise([MarshalAs(UnmanagedType.Interface)] ICommanderRecycleSink sink,out uint cookie);
    [PreserveSig] int Unadvise(uint cookie);
    [PreserveSig] int SetOperationFlags(uint flags);
    [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
    [PreserveSig] int SetProgressDialog(IntPtr dialog);
    [PreserveSig] int SetProperties(IntPtr properties);
    [PreserveSig] int SetOwnerWindow(IntPtr window);
    [PreserveSig] int ApplyPropertiesToItem(ICommanderShellItem item);
    [PreserveSig] int ApplyPropertiesToItems(IntPtr items);
    [PreserveSig] int RenameItem(ICommanderShellItem item,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr sink);
    [PreserveSig] int RenameItems(IntPtr items,[MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int MoveItem(ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr sink);
    [PreserveSig] int MoveItems(IntPtr items,ICommanderShellItem target);
    [PreserveSig] int CopyItem(ICommanderShellItem item,ICommanderShellItem target,[MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr sink);
    [PreserveSig] int CopyItems(IntPtr items,ICommanderShellItem target);
    [PreserveSig] int DeleteItem(ICommanderShellItem item,IntPtr sink);
    [PreserveSig] int DeleteItems(IntPtr items);
    [PreserveSig] int NewItem(ICommanderShellItem target,uint attributes,[MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.LPWStr)] string template,IntPtr sink);
    [PreserveSig] int PerformOperations();
    [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class CommanderRecycleSink: ICommanderRecycleSink
{
    private const int Abort=unchecked((int)0x80004004);
    private readonly CommanderRemovalPlan _plan;
    private readonly CommanderCopyPlan? _copy;
    private readonly CancellationToken _cancel;
    private readonly Dictionary<string,CommanderCopyRoot> _expected;
    private readonly HashSet<string> _confirmed=new(StringComparer.OrdinalIgnoreCase);
    private string? _pending;
    public string? Error {get;private set;}
    public int Confirmed=>_confirmed.Count;
    public IReadOnlyCollection<string> ConfirmedPaths=>_confirmed;
    public CommanderRecycleSink(CommanderRemovalPlan plan,CommanderCopyPlan? copy,CancellationToken cancel)
    {
        _plan=plan;_copy=copy;_cancel=cancel;
        _expected=plan.Roots.ToDictionary(r=>Path.Combine(plan.Source,r.Name),StringComparer.OrdinalIgnoreCase);
    }
    private int Fail(string message){Error??=message;return Abort;}
    private int Check()=>_cancel.IsCancellationRequested?Fail("Cancelled."):Error!=null?Abort:0;
    internal static string ItemPath(ICommanderShellItem item)
    {
        const uint FileSystemPath=0x80058000;
        Marshal.ThrowExceptionForHR(item.GetDisplayName(FileSystemPath,out IntPtr name));
        try{return CommanderLibrary.Absolute(Marshal.PtrToStringUni(name)??throw new IOException("Missing Shell path."));}
        finally{Marshal.FreeCoTaskMem(name);}
    }
    public int PreDeleteItem(uint flags,ICommanderShellItem item)
    {
        try
        {
            string path=ItemPath(item);
            bool exact=_expected.TryGetValue(path,out var root)&&!_confirmed.Contains(path)&&_pending==null&&Error==null;
            if(!CommanderFileOperations.RecycleAllowed(flags,exact,_cancel.IsCancellationRequested))
                return Fail("Recycle not confirmed, item changed, or operation cancelled.");
            CommanderFileOperations.ValidateRemovalRoot(_plan,root!,_cancel);
            if(_copy!=null)
            {
                var copyRoot=_copy.Roots.Single(r=>string.Equals(r.Name,root!.Name,StringComparison.OrdinalIgnoreCase));
                CommanderFileOperations.VerifyPublished(_copy with{Roots=new[]{copyRoot}},_cancel);
            }
            _pending=path;
            return 0;
        }
        catch(Exception ex){return Fail(ex.Message);}
    }
    public int PostDeleteItem(uint flags,ICommanderShellItem item,int hr,ICommanderShellItem? created)
    {
        if(_pending==null||hr!=0||created==null||(flags&0x80)==0)
            return Fail("Windows did not confirm an item in the Recycle Bin.");
        _confirmed.Add(_pending);_pending=null;
        return Check();
    }
    public int StartOperations()=>Check();
    public int FinishOperations(int hr){if(hr!=0)Fail("Shell status 0x"+hr.ToString("X8"));return 0;}
    public int UpdateProgress(uint total,uint done)=>Check();
    public int ResetTimer()=>0;
    public int PauseTimer()=>0;
    public int ResumeTimer()=>0;
    public int PreRenameItem(uint f,ICommanderShellItem i,string n)=>Fail("Unexpected shell rename.");
    public int PostRenameItem(uint f,ICommanderShellItem i,string n,int h,ICommanderShellItem? c)=>Fail("Unexpected shell rename.");
    public int PreMoveItem(uint f,ICommanderShellItem i,ICommanderShellItem t,string n)=>Fail("Unexpected shell move.");
    public int PostMoveItem(uint f,ICommanderShellItem i,ICommanderShellItem t,string n,int h,ICommanderShellItem? c)=>Fail("Unexpected shell move.");
    public int PreCopyItem(uint f,ICommanderShellItem i,ICommanderShellItem t,string n)=>Fail("Unexpected shell copy.");
    public int PostCopyItem(uint f,ICommanderShellItem i,ICommanderShellItem t,string n,int h,ICommanderShellItem? c)=>Fail("Unexpected shell copy.");
    public int PreNewItem(uint f,ICommanderShellItem t,string n)=>Fail("Unexpected shell creation.");
    public int PostNewItem(uint f,ICommanderShellItem t,string n,string template,uint a,int h,ICommanderShellItem? c)=>Fail("Unexpected shell creation.");
}
public static class CommanderRecycle
{
    // FOF_ALLOWUNDO, FOF_NO_CONNECTED_ELEMENTS, FOF_WANTNUKEWARNING,
    // FOFX_RECYCLEONDELETE and FOFX_ADDUNDORECORD. No UI/confirmation suppression,
    // no permanent delete fallback and no elevation request.
    private const uint Flags=0x0040|0x2000|0x4000|0x00080000|0x20000000;
    [DllImport("ole32.dll",ExactSpelling=true)]
    private static extern int CoInitializeEx(IntPtr reserved,uint mode);
    [DllImport("ole32.dll",ExactSpelling=true)]
    private static extern void CoUninitialize();
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string path,IntPtr bind,ref Guid riid,[MarshalAs(UnmanagedType.Interface)] out ICommanderShellItem item);
    public static CommanderRemovalOutcome Run(CommanderRemovalPlan plan,CommanderCopyPlan? copy,IntPtr owner,CancellationToken cancel)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        var completion=new TaskCompletionSource<CommanderRemovalOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=new Thread(()=>
        {
            try{completion.SetResult(RunSta(plan,copy,owner,cancel));}
            catch(Exception ex){completion.SetException(ex);}
        }){IsBackground=true,Name="NEBULA Recycle Bin"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task.GetAwaiter().GetResult();
    }
    private static CommanderRemovalOutcome RunSta(CommanderRemovalPlan plan,CommanderCopyPlan? copy,IntPtr owner,CancellationToken cancel)
    {
        ICommanderFileOperation? operation=null;
        var items=new List<ICommanderShellItem>();
        CommanderRecycleSink? sink=null;
        uint cookie=0;bool advised=false,initialized=false;string? error=null;
        try
        {
            CommanderFileOperations.ValidateRemoval(plan,cancel);
            if(copy!=null)CommanderFileOperations.VerifyPublished(copy,cancel);
            Marshal.ThrowExceptionForHR(CoInitializeEx(IntPtr.Zero,2|4));initialized=true;
            var type=Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"),true)!;
            operation=(ICommanderFileOperation)(Activator.CreateInstance(type)??throw new IOException("Shell FileOperation unavailable."));
            Marshal.ThrowExceptionForHR(operation.SetOwnerWindow(owner));
            Marshal.ThrowExceptionForHR(operation.SetOperationFlags(Flags));
            sink=new CommanderRecycleSink(plan,copy,cancel);
            Marshal.ThrowExceptionForHR(operation.Advise(sink,out cookie));advised=true;
            var iid=typeof(ICommanderShellItem).GUID;
            foreach(var root in plan.Roots)
            {
                cancel.ThrowIfCancellationRequested();
                string path=Path.Combine(plan.Source,root.Name);
                Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out var item));
                items.Add(item);
                if(!string.Equals(CommanderRecycleSink.ItemPath(item),path,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Shell item differs from selection.");
                Marshal.ThrowExceptionForHR(operation.DeleteItem(item,IntPtr.Zero));
            }
            cancel.ThrowIfCancellationRequested();
            int hr=operation.PerformOperations();
            if(hr!=0)error="Shell status 0x"+hr.ToString("X8");
            if(operation.GetAnyOperationsAborted(out bool aborted)!=0||aborted)error??="Shell operation aborted.";
        }
        catch(Exception ex){error=ex.Message;}
        finally
        {
            if(advised&&operation!=null)try{operation.Unadvise(cookie);}catch(Exception){}
            foreach(var item in items)try{Marshal.ReleaseComObject(item);}catch(Exception){}
            if(operation!=null)try{Marshal.ReleaseComObject(operation);}catch(Exception){}
            if(initialized)CoUninitialize();
        }
        error=sink?.Error??error;
        int missing=0,confirmed=0;
        foreach(var root in plan.Roots)
        {
            string path=Path.Combine(plan.Source,root.Name);
            try{File.GetAttributes(path);}
            catch(FileNotFoundException){missing++;if(sink?.ConfirmedPaths.Contains(path,StringComparer.OrdinalIgnoreCase)==true)confirmed++;}
            catch(DirectoryNotFoundException){error??="Source directory no longer available.";}
            catch(Exception ex){error??=ex.Message;}
        }
        if(confirmed!=plan.Roots.Count||missing!=plan.Roots.Count)error??="Not all selected items were confirmed in the Recycle Bin.";
        return new(confirmed,missing,plan.Roots.Count-missing,error);
    }
}
