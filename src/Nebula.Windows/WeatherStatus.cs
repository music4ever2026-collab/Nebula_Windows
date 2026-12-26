using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace Nebula.Windows;

public sealed record WeatherPlace(string Name,string Region,string Country,double Latitude,double Longitude)
{
    internal bool Valid()=>!string.IsNullOrWhiteSpace(Name)&&Name.Length<=120&&!Name.Any(char.IsControl)&&
        Region!=null&&Region.Length<=120&&!Region.Any(char.IsControl)&&Country!=null&&Country.Length<=120&&!Country.Any(char.IsControl)&&
        double.IsFinite(Latitude)&&Latitude is >=-90 and <=90&&double.IsFinite(Longitude)&&Longitude is >=-180 and <=180;
    public string Label=>string.Join(" · ",new[]{Name,Region,Country}.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase));
    public override string ToString()=>Label;
}
internal sealed record WeatherPreferences(bool Enabled,int RefreshMinutes,WeatherPlace? Place)
{
    internal static readonly int[] Intervals=[15,30,60];
    internal static WeatherPreferences Default=>new(false,30,null);
    internal WeatherPreferences Normalize()=>new(Enabled,Intervals.Contains(RefreshMinutes)?RefreshMinutes:30,
        Place?.Valid()==true?Place:null);
}

internal static class WeatherPreferenceStore
{
    internal const int MaxBytes=8192;
    internal static WeatherPreferences Read(string path)=>!File.Exists(path)?WeatherPreferences.Default:
        BoundedPreferences.Read<WeatherPreferences>(path,MaxBytes).Normalize();
    internal static void Save(string path,WeatherPreferences preferences)
    {
        string directory=Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked preferences.");
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,preferences.Normalize());if(output.Length>MaxBytes)throw new InvalidDataException("Weather preference limit.");output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
internal enum WeatherKind { Unknown,Clear,PartlyCloudy,Cloudy,Fog,Rain,Snow,Thunder }
internal sealed record WeatherSnapshot(double Celsius,int Code,bool Day,DateTimeOffset Observed,DateTimeOffset Fetched)
{
    internal WeatherKind Kind=>Code switch
    {
        0=>WeatherKind.Clear,1 or 2=>WeatherKind.PartlyCloudy,3=>WeatherKind.Cloudy,
        45 or 48=>WeatherKind.Fog,
        51 or 53 or 55 or 56 or 57 or 61 or 63 or 65 or 66 or 67 or 80 or 81 or 82=>WeatherKind.Rain,
        71 or 73 or 75 or 77 or 85 or 86=>WeatherKind.Snow,
        95 or 96 or 99=>WeatherKind.Thunder,_=>WeatherKind.Unknown
    };
    internal string Icon=>Kind switch
    {
        WeatherKind.Clear=>Day?"☀":"☾",
        WeatherKind.PartlyCloudy=>Day?"🌤":"☁",
        WeatherKind.Cloudy=>"☁",WeatherKind.Fog=>"🌫",WeatherKind.Rain=>"🌧",
        WeatherKind.Snow=>"❄",WeatherKind.Thunder=>"⛈",_=>"?"
    };
    internal bool Fresh(DateTimeOffset now,int interval)
    {
        int minutes=WeatherPreferences.Intervals.Contains(interval)?interval:30;
        return now>=Fetched.AddMinutes(-5)&&now<=Fetched.AddMinutes(minutes+15)&&
            now>=Observed.AddMinutes(-5)&&now<=Observed.AddMinutes(minutes+30);
    }
    internal string Temperature(CultureInfo culture)=>Math.Round(Celsius,MidpointRounding.AwayFromZero).ToString("0",culture)+" °C";
}

internal static class WeatherApi
{
    // Open-Meteo's free service is for non-commercial use; only configured
    // town coordinates or an explicit place search are sent.
    internal const int MaxResponse=64*1024;
    private static readonly HttpClient Http=new(new SocketsHttpHandler{UseCookies=false,AllowAutoRedirect=false,ConnectTimeout=TimeSpan.FromSeconds(6)})
        {Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=MaxResponse};
    internal static Uri ForecastUri(WeatherPlace place)
    {
        if(!place.Valid())throw new ArgumentException("Invalid weather coordinates.");
        string lat=place.Latitude.ToString("0.####",CultureInfo.InvariantCulture),lon=place.Longitude.ToString("0.####",CultureInfo.InvariantCulture);
        return new($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code,is_day&temperature_unit=celsius&timeformat=unixtime&timezone=GMT");
    }
    internal static Uri SearchUri(string query,string language)
    {
        string name=query.Trim();
        if(name.Length is <2 or >100||name.Any(char.IsControl))throw new ArgumentException("Invalid place search.");
        string lang=LanguagePreferenceStore.Normalize(language)?.Split('-')[0]??"en";
        return new($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count=8&language={lang}&format=json");
    }
    private static string Label(JsonElement row,string key,bool required=false)
    {
        if(!row.TryGetProperty(key,out var value)||value.ValueKind!=JsonValueKind.String)return required?"":string.Empty;
        string s=(value.GetString()??"").Trim();
        return s.Length<=120&&!s.Any(char.IsControl)?s:string.Empty;
    }
    internal static List<WeatherPlace> ParsePlaces(ReadOnlyMemory<byte> json)
    {
        if(json.Length is <1 or >MaxResponse)throw new InvalidDataException("Weather response limit.");
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=12});
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("results",out var list))return [];
        if(list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>100)throw new InvalidDataException("Weather place response.");
        var places=new List<WeatherPlace>();
        foreach(var row in list.EnumerateArray())
        {
            if(row.ValueKind!=JsonValueKind.Object||
                !row.TryGetProperty("latitude",out var la)||la.ValueKind!=JsonValueKind.Number||!la.TryGetDouble(out double lat)||
                !row.TryGetProperty("longitude",out var lo)||lo.ValueKind!=JsonValueKind.Number||!lo.TryGetDouble(out double lon))continue;
            var place=new WeatherPlace(Label(row,"name",true),Label(row,"admin1"),Label(row,"country"),lat,lon);
            if(place.Valid()&&!places.Any(x=>x.Latitude==lat&&x.Longitude==lon&&x.Label==place.Label))places.Add(place);
            if(places.Count==8)break;
        }
        return places;
    }
    internal static WeatherSnapshot ParseForecast(ReadOnlyMemory<byte> json,DateTimeOffset now)
    {
        if(json.Length is <1 or >MaxResponse)throw new InvalidDataException("Weather response limit.");
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=12});
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("current",out var current)||current.ValueKind!=JsonValueKind.Object||
            !current.TryGetProperty("temperature_2m",out var t)||t.ValueKind!=JsonValueKind.Number||!t.TryGetDouble(out double temperature)||
            !double.IsFinite(temperature)||temperature is <-100 or >70||
            !current.TryGetProperty("weather_code",out var c)||c.ValueKind!=JsonValueKind.Number||!c.TryGetInt32(out int code)||code is <0 or >99||
            !current.TryGetProperty("is_day",out var d)||d.ValueKind!=JsonValueKind.Number||!d.TryGetInt32(out int day)||day is not (0 or 1)||
            !current.TryGetProperty("time",out var tm)||tm.ValueKind!=JsonValueKind.Number||!tm.TryGetInt64(out long seconds))
            throw new InvalidDataException("Invalid current weather.");
        DateTimeOffset observed;
        try{observed=DateTimeOffset.FromUnixTimeSeconds(seconds);}
        catch(ArgumentOutOfRangeException){throw new InvalidDataException("Invalid weather timestamp.");}
        if(observed<now.AddHours(-2)||observed>now.AddMinutes(10))throw new InvalidDataException("Stale weather observation.");
        return new(temperature,code,day==1,observed,now);
    }
    internal static bool Due(DateTimeOffset now,DateTimeOffset last,int interval)=>
        last==DateTimeOffset.MinValue||now<last.AddMinutes(-5)||now-last>=TimeSpan.FromMinutes(WeatherPreferences.Intervals.Contains(interval)?interval:30);
    private static async Task<byte[]> GetAsync(Uri uri,CancellationToken cancel)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(cancel);budget.CancelAfter(TimeSpan.FromSeconds(12));
        using var response=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,budget.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength is >MaxResponse)throw new InvalidDataException("Weather response limit.");
        await using var stream=await response.Content.ReadAsStreamAsync(budget.Token).ConfigureAwait(false);
        using var data=new MemoryStream();var buffer=new byte[4096];
        while(true)
        {
            int read=await stream.ReadAsync(buffer,budget.Token).ConfigureAwait(false);if(read==0)break;
            if(data.Length+read>MaxResponse)throw new InvalidDataException("Weather response limit.");
            data.Write(buffer,0,read);
        }
        return data.ToArray();
    }
    internal static async Task<List<WeatherPlace>> SearchAsync(string query,string language,CancellationToken cancel)
        =>ParsePlaces(await GetAsync(SearchUri(query,language),cancel).ConfigureAwait(false));
    internal static async Task<WeatherSnapshot> CurrentAsync(WeatherPlace place,CancellationToken cancel)
        =>ParseForecast(await GetAsync(ForecastUri(place),cancel).ConfigureAwait(false),DateTimeOffset.UtcNow);
}

internal static class WeatherHeaderPolicy
{
    internal static bool Visible(bool focused,bool compact,bool liveVideo,bool localVideo,bool webpage,bool privateArea)
        =>!focused&&!compact&&!liveVideo&&!localVideo&&!webpage&&!privateArea;
}
