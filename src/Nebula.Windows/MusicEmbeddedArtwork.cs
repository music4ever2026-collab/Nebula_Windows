using System.Buffers.Binary;

namespace Nebula.Windows;

// Read only bounded local ID3 metadata, never the MPEG audio payload.
// ID3v2.2 PIC, ID3v2.3/v2.4 APIC. No linked/remote images, encryption or compression.
internal static class MusicEmbeddedArtwork
{
    internal const int MaxTagBytes=16*1024*1024;
    private const int MaxFrameBytes=MusicArtworkPath.MaxCoverBytes+4096;
    internal static byte[]? ReadLocal(string path)
    {
        if(!Path.GetExtension(path).Equals(".mp3",StringComparison.OrdinalIgnoreCase)||!MusicArtworkPath.SafeLocalSong(path))return null;
        try
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            return Read(stream);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }

    internal static byte[]? Read(Stream stream)
    {
        if(!stream.CanRead||!stream.CanSeek)return null;
        try
        {
            Span<byte> header=stackalloc byte[10];stream.Position=0;stream.ReadExactly(header);
            if(!header[..3].SequenceEqual("ID3"u8)||header[3] is <2 or >4)return null;
            int version=header[3],flags=header[5],size=SyncSize(header[6..]);
            if(size<=0||size>MaxTagBytes||size>stream.Length-10||version==2&&(flags&0x40)!=0)return null;
            // Tag-wide unsynchronisation is an older ID3 feature. Only that
            // case needs a bounded tag buffer; ordinary tags skip unrelated frames by seeking.
            if(version<4&&(flags&0x80)!=0)
            {
                var raw=new byte[size];stream.ReadExactly(raw);
                int length=RemoveUnsync(raw);
                using var body=new MemoryStream(raw,0,length,false,true);
                return ReadFrames(body,length,version,flags&~0x80);
            }
            return ReadFrames(stream,10L+size,version,flags);
        }
        catch(Exception ex) when(ex is IOException or ArgumentException or NotSupportedException){return null;}
    }

    private static int SyncSize(ReadOnlySpan<byte> b)
    {
        if(b.Length!=4||b[0]>=128||b[1]>=128||b[2]>=128||b[3]>=128)return -1;
        return (b[0]<<21)|(b[1]<<14)|(b[2]<<7)|b[3];
    }
    private static int RemoveUnsync(Span<byte> bytes)
    {
        int n=0;
        for(int i=0;i<bytes.Length;i++)
        {
            byte value=bytes[i];bytes[n++]=value;
            if(value==0xff&&i+1<bytes.Length&&bytes[i+1]==0)i++;
        }
        return n;
    }

    private static byte[]? ReadFrames(Stream stream,long end,int version,int tagFlags)
    {
        if(version>=3&&(tagFlags&0x40)!=0)
        {
            long start=stream.Position;
            if(end-start<4)return null;
            Span<byte> extended=stackalloc byte[4];stream.ReadExactly(extended);
            long count=version==4?SyncSize(extended):BinaryPrimitives.ReadUInt32BigEndian(extended)+4L;
            if(count<6||count>end-start)return null;
            stream.Position=start+count;
        }
        int headerSize=version==2?6:10;
        Span<byte> frame=stackalloc byte[10];
        byte[]? fallback=null;
        // A malicious small-frame tag cannot monopolize the player worker.
        for(int i=0;i<8192&&end-stream.Position>=headerSize;i++)
        {
            stream.ReadExactly(frame[..headerSize]);
            var id=frame[..(version==2?3:4)];
            bool valid=true;
            foreach(byte c in id)if(!(c is >=65 and <=90 or >=48 and <=57)){valid=false;break;}
            if(!valid)break;
            long length=version==2?(frame[3]<<16)|(frame[4]<<8)|frame[5]:
                version==4?(long)SyncSize(frame.Slice(4,4)):(long)BinaryPrimitives.ReadUInt32BigEndian(frame.Slice(4,4));
            if(length<=0||length>end-stream.Position)break;
            long next=stream.Position+length;
            bool picture=version==2?id.SequenceEqual("PIC"u8):id.SequenceEqual("APIC"u8);
            int format=version==2?0:frame[9];
            bool unsupported=version==3&&(format&0xC0)!=0||version==4&&(format&0x0C)!=0;
            if(picture&&!unsupported&&length<=MaxFrameBytes)
            {
                var bytes=new byte[(int)length];stream.ReadExactly(bytes);
                int dataLength=version==4&&((tagFlags&0x80)!=0||(format&0x02)!=0)?RemoveUnsync(bytes):bytes.Length;
                int start=(version==3&&(format&0x20)!=0||version==4&&(format&0x40)!=0)?1:0;
                if(version==4&&(format&0x01)!=0)start+=4;
                if(start<dataLength&&Picture(bytes.AsSpan(start,dataLength-start),version) is {} result)
                {
                    if(result.Front)return result.Bytes;
                    fallback??=result.Bytes;
                }
            }
            stream.Position=next;
        }
        return fallback;
    }

    private static (bool Front,byte[] Bytes)? Picture(ReadOnlySpan<byte> data,int version)
    {
        if(data.Length<6||data[0]>3)return null;
        int encoding=data[0],index=1;
        if(version==2)
        {
            var format=data.Slice(1,3);
            if(!format.SequenceEqual("JPG"u8)&&!format.SequenceEqual("PNG"u8))return null;
            index=4;
        }
        else
        {
            int mimeEnd=data[1..].IndexOf((byte)0);
            if(mimeEnd<0||mimeEnd>128)return null;
            var mime=data.Slice(1,mimeEnd);
            if(mime.SequenceEqual("-->"u8))return null; // no linked images
            if(!mime.IsEmpty&&!mime.StartsWith("image/"u8))return null;
            index=mimeEnd+2;
        }
        if(index>=data.Length)return null;
        bool front=data[index++]==3;
        // Text encodings 1/2 use a two-byte description terminator aligned
        // to the start of the description. 0/3 use a single zero.
        int step=encoding is 1 or 2?2:1,limit=Math.Min(data.Length,index+4096);
        bool terminated=false;
        while(index+step<=limit)
        {
            if(data[index]==0&&(step==1||data[index+1]==0)){index+=step;terminated=true;break;}
            index+=step;
        }
        if(!terminated||index>=data.Length)return null;
        var image=data[index..];
        if(image.Length>MusicArtworkPath.MaxCoverBytes||!IsImage(image))return null;
        return (front,image.ToArray());
    }

    internal static bool IsImage(ReadOnlySpan<byte> image)=>image.StartsWith(new byte[]{0xff,0xd8,0xff})||
        image.StartsWith(new byte[]{0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a});
}
