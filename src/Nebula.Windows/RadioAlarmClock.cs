using System.Text.Json;

namespace Nebula.Windows;

public sealed record RadioAlarm(Guid Id,int Hour,int Minute,int DaysMask,string StationId,string StationUrl,string StationName,string? TonePath,bool Enabled,DateTimeOffset? NextUtc=null,string? ZoneId=null)
{
    public bool Repeating=>DaysMask!=0;
}
public sealed record AlarmEvaluation(RadioAlarm Alarm,bool Ring,bool Missed);

public static class RadioAlarmClock
{
    public const int Limit=64;
    public static readonly TimeSpan Grace=TimeSpan.FromMinutes(2);
    public static readonly string[] ToneExtensions=[".wav",".mp3",".m4a",".aac",".flac",".ogg",".wma"];
    public static bool ValidStream(string? url)=>url!=null&&url.Length is >0 and <=4096&&Uri.TryCreate(url,UriKind.Absolute,out var uri)&&
        uri.Scheme is ("http" or "https")&&uri.UserInfo.Length==0;
    public static bool ValidTone(string? path)=>path==null||path.Length<=4096&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&Path.IsPathFullyQualified(path)&&ToneExtensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    public static bool Valid(RadioAlarm a)=>a.Id!=Guid.Empty&&a.Hour is >=0 and <=23&&a.Minute is >=0 and <=59&&a.DaysMask is >=0 and <=127&&
        a.StationId!=null&&a.StationId.Length<=256&&ValidStream(a.StationUrl)&&
        !string.IsNullOrWhiteSpace(a.StationName)&&a.StationName.Length<=256&&ValidTone(a.TonePath)&&
        (a.NextUtc==null||a.NextUtc.Value.Offset==TimeSpan.Zero)&&
        (a.ZoneId==null||a.ZoneId.Length<=256)&&(!a.Enabled||a.NextUtc.HasValue&&a.ZoneId!=null);
    public static bool StationMatches(RadioAlarm a,string? id,string? url)=>ValidStream(url)&&
        ((!string.IsNullOrWhiteSpace(a.StationId)&&string.Equals(a.StationId,id,StringComparison.OrdinalIgnoreCase))||
         string.Equals(a.StationUrl,url,StringComparison.Ordinal));
    public static DateTimeOffset Next(DateTimeOffset now,TimeZoneInfo zone,int hour,int minute,int daysMask)
    {
        if(hour is <0 or >23||minute is <0 or >59||daysMask is <0 or >127)throw new ArgumentOutOfRangeException();
        var local=TimeZoneInfo.ConvertTime(now,zone);
        for(int day=0;day<=7;day++)
        {
            DateTime wall=DateTime.SpecifyKind(local.Date.AddDays(day).AddHours(hour).AddMinutes(minute),DateTimeKind.Unspecified);
            if(daysMask!=0&&(daysMask&(1<<(int)wall.DayOfWeek))==0)continue;
            // Shift a nonexistent spring-forward wall time to the first valid minute.
            int skipped=0;while(zone.IsInvalidTime(wall)&&skipped++<180)wall=wall.AddMinutes(1);
            if(zone.IsInvalidTime(wall))continue;
            // During a repeated hour choose its first occurrence, never ring twice.
            TimeSpan offset=zone.IsAmbiguousTime(wall)?zone.GetAmbiguousTimeOffsets(wall).Max():zone.GetUtcOffset(wall);
            var utc=new DateTimeOffset(wall,offset).ToUniversalTime();
            if(utc>now.ToUniversalTime())return utc;
        }
        throw new InvalidOperationException("No valid alarm occurrence.");
    }
    public static RadioAlarm Arm(RadioAlarm alarm,DateTimeOffset now,TimeZoneInfo zone,bool enabled)=>alarm with
    {
        Enabled=enabled,NextUtc=enabled?Next(now,zone,alarm.Hour,alarm.Minute,alarm.DaysMask):null,
        ZoneId=enabled?zone.Id:null
    };
    public static AlarmEvaluation Evaluate(RadioAlarm alarm,DateTimeOffset now,TimeZoneInfo zone)
    {
        now=now.ToUniversalTime();
        if(!alarm.Enabled)return new(alarm,false,false);
        if(alarm.NextUtc==null||alarm.ZoneId!=zone.Id)return new(Arm(alarm,now,zone,true),false,false);
        if(alarm.NextUtc>now)return new(alarm,false,false);
        bool inGrace=now-alarm.NextUtc.Value<=Grace;
        return new(Arm(alarm,now,zone,alarm.Repeating),inGrace,!inGrace);
    }
    public static List<RadioAlarm> Read(string path)
    {
        if(!File.Exists(path))return [];
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=0||input.Length>512*1024)throw new InvalidDataException("Alarm settings size limit.");
        var list=JsonSerializer.Deserialize<List<RadioAlarm>>(input)??throw new InvalidDataException("Alarm settings missing.");
        if(list.Count>Limit||list.Any(a=>a==null||!Valid(a))||list.Select(a=>a.Id).Distinct().Count()!=list.Count)
            throw new InvalidDataException("Invalid alarm settings.");
        return list;
    }
    public static void Save(string path,List<RadioAlarm> alarms)
    {
        if(alarms.Count>Limit||alarms.Any(a=>!Valid(a))||alarms.Select(a=>a.Id).Distinct().Count()!=alarms.Count)throw new InvalidDataException("Invalid alarms.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,alarms);output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
    // Functional non-musical alarm pulses, generated PCM (no music recording).
    public static byte[] StandardTone()
    {
        const int rate=16000,samples=rate*2;
        using var output=new MemoryStream();using var writer=new BinaryWriter(output);
        writer.Write("RIFF"u8);writer.Write(36+samples*2);writer.Write("WAVEfmt "u8);
        writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
        writer.Write("data"u8);writer.Write(samples*2);
        for(int i=0;i<samples;i++)
        {
            double t=i/(double)rate,phase=t%0.5;
            double envelope=phase<0.24?Math.Min(1,Math.Min(phase/0.015,(0.24-phase)/0.025)):0;
            double f=t<1?830:660;
            writer.Write((short)(Math.Sin(2*Math.PI*f*t)*12000*envelope));
        }
        return output.ToArray();
    }
}
