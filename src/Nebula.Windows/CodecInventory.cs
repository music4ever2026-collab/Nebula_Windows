namespace Nebula.Windows;

// Small, read-only view over the OS decoder inventory. No probing by playing media.
internal sealed record CodecInventory(string Text,int Count,bool Limited)
{
    internal const int MaxCodecs=128,MaxSubtypes=16,MaxTextLength=128,MaxSubtypeLength=64;
    internal static CodecInventory Build(IEnumerable<(string Name,IEnumerable<string> Subtypes)> source)
    {
        var lines=new List<string>();
        bool limited=false;
        foreach(var entry in source)
        {
            if(lines.Count>=MaxCodecs){limited=true;break;}
            string name=entry.Name?.Trim()??"";
            if(name.Length==0)continue;
            if(name.Length>MaxTextLength){name=name[..MaxTextLength]+"…";limited=true;}
            var subtypes=new List<string>();
            foreach(string item in entry.Subtypes)
            {
                string subtype=item?.Trim()??"";
                if(subtype.Length==0)continue;
                if(subtype.Length>MaxSubtypeLength){subtype=subtype[..MaxSubtypeLength]+"…";limited=true;}
                if(subtypes.Contains(subtype,StringComparer.OrdinalIgnoreCase))continue;
                if(subtypes.Count>=MaxSubtypes){limited=true;break;}
                subtypes.Add(subtype);
            }
            lines.Add(subtypes.Count==0?name:name+"\n"+string.Join(" · ",subtypes));
        }
        lines.Sort(StringComparer.OrdinalIgnoreCase);
        return new(string.Join("\n\n",lines),lines.Count,limited);
    }
}
