using System.Text.Json;

namespace Nebula.Windows;

internal sealed record MusicSessionState(Guid Id,List<string> Original,List<int> Order,int CurrentIndex,bool Shuffle)
{
    internal bool Valid()
    {
        if(Id==Guid.Empty||Original==null||Order==null||Original.Count is <1 or >MusicLibrary.MaxTracks||Order.Count!=Original.Count||
            CurrentIndex<0||CurrentIndex>=Order.Count||Original.Any(f=>string.IsNullOrWhiteSpace(f)||f.Length>4096||!Path.IsPathFullyQualified(f))||
            Original.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Original.Count)return false;
        return Order.All(i=>i>=0&&i<Original.Count)&&Order.Distinct().Count()==Order.Count;
    }
}
internal sealed record MusicProgress(Guid SessionId,string? File,long PositionMs,int Repeat,double Volume,bool Shuffle)
{
    internal const long MaxPosition=31536000000L;
    internal static MusicProgress Default=>new(Guid.Empty,null,0,0,1,false);
    internal MusicProgress Normalize()=>new(SessionId,
        File!=null&&File.Length<=4096&&Path.IsPathFullyQualified(File)?File:null,
        Math.Clamp(PositionMs,0,MaxPosition),Math.Clamp(Repeat,0,2),
        double.IsFinite(Volume)?Math.Clamp(Volume,0,1):1,Shuffle);
    // Temporary folder playback may save user preferences, but never replaces
    // the previous persisted library queue's identity, track or position.
    internal MusicProgress WithOptions(int repeat,double volume,bool shuffle)
        =>(this with{Repeat=repeat,Volume=volume,Shuffle=shuffle}).Normalize();
    internal static long ClampPosition(long position,long duration)
    {
        position=Math.Clamp(position,0,MaxPosition);
        // Unknown/changed duration is checked again after the actual MediaOpened.
        return duration>0?Math.Clamp(position,0,Math.Max(0,duration-1000)):position;
    }
}
internal static class MusicPlaybackStore
{
    internal const int MaxSessionBytes=32*1024*1024,MaxProgressBytes=64*1024;
    private static T? Read<T>(string path,int max) where T:class
    {
        if(!File.Exists(path))return null;
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>max)throw new InvalidDataException("Music playback state size.");
        return JsonSerializer.Deserialize<T>(stream)??throw new InvalidDataException("Empty music playback state.");
    }
    internal static MusicSessionState? ReadSession(string path)
    {
        var state=Read<MusicSessionState>(path,MaxSessionBytes);
        if(state!=null&&!state.Valid())throw new InvalidDataException("Invalid music queue.");
        return state;
    }
    internal static MusicProgress ReadProgress(string path)=>(Read<MusicProgress>(path,MaxProgressBytes)??MusicProgress.Default).Normalize();
    private static void Write<T>(string path,T state,int max)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,state);if(output.Length>max)throw new InvalidDataException("Music playback state size.");output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
    internal static void SaveSession(string path,MusicSessionState state)
    {if(!state.Valid())throw new InvalidDataException("Invalid music queue.");Write(path,state,MaxSessionBytes);}
    internal static void SaveProgress(string path,MusicProgress state)=>Write(path,state.Normalize(),MaxProgressBytes);
}
