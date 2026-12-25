using System.Buffers.Binary;
using SharpCompress.Common;
using SharpCompress.Compressors.LZMA;

namespace Nebula.Windows;

// Preflight 7z counts/metadata before SharpCompress constructs its archive database.
// Only single packed-stream coder chains and bounded raw or ordinary LZMA headers.
internal static class CommanderSevenZipGuard
{
    private const int MaxHeader=8*1024*1024;
    private static readonly byte[] Magic=[0x37,0x7a,0xbc,0xaf,0x27,0x1c];
    private sealed class Cursor(byte[] bytes)
    {
        private int index;
        public bool End=>index==bytes.Length;
        public byte Byte()
        {
            if(index>=bytes.Length)throw new InvalidDataException("Truncated 7z metadata.");
            return bytes[index++];
        }
        public ulong Num()
        {
            byte first=Byte();int mask=0x80;ulong value=0;
            for(int i=0;i<8;i++)
            {
                if((first&mask)==0)return value|((ulong)(first&(mask-1))<<(i*8));
                value|=(ulong)Byte()<<(i*8);mask>>=1;
            }
            return value;
        }
        public int Count(int max)
        {
            ulong n=Num();if(n>(ulong)max)throw new InvalidDataException("7z metadata count limit.");
            return (int)n;
        }
        public long Size(long max)
        {
            ulong n=Num();if(max<0||n>(ulong)max)throw new InvalidDataException("7z metadata size limit.");
            return (long)n;
        }
        public byte[] Bytes(int n)
        {
            if(n<0||n>bytes.Length-index)throw new InvalidDataException("Truncated 7z metadata.");
            var b=bytes.AsSpan(index,n).ToArray();index+=n;return b;
        }
        public void Skip(int n)
        {
            if(n<0||n>bytes.Length-index)throw new InvalidDataException("Truncated 7z metadata.");
            index+=n;
        }
        public uint U32()=>BinaryPrimitives.ReadUInt32LittleEndian(Bytes(4));
        public void Expect(byte value){if(Byte()!=value)throw new InvalidDataException("Unsupported 7z metadata layout.");}
        public uint?[] Digests(int n)
        {
            bool all=Byte()!=0;
            var bitmap=all?Array.Empty<byte>():Bytes((n+7)/8);
            var result=new uint?[n];
            for(int i=0;i<n;i++)if(all||(bitmap[i/8]&(0x80>>(i%8)))!=0)result[i]=U32();
            return result;
        }
    }
    private sealed record Coder(ulong Method,byte[] Props);
    private sealed record Folder(List<Coder> Coders,int Final)
    {
        public long Bytes;
        public uint? Crc;
    }
    private sealed record Streams(long First,List<long> Packed,List<Folder> Folders);
    private static Folder ReadFolder(Cursor c,bool metadata)
    {
        int count=c.Count(4);
        if(count==0)throw new InvalidDataException("Empty 7z coder chain.");
        var coders=new List<Coder>();
        for(int i=0;i<count;i++)
        {
            byte flags=c.Byte();int width=flags&15;
            if(width==0||width>8||(flags&0xc0)!=0)throw new InvalidDataException("Unsupported 7z coder.");
            ulong method=0;foreach(byte b in c.Bytes(width))method=(method<<8)|b;
            if((flags&0x10)!=0&&(c.Num()!=1||c.Num()!=1))throw new InvalidDataException("Multi-stream 7z coder unsupported.");
            byte[] props=(flags&0x20)!=0?c.Bytes(c.Count(64)):Array.Empty<byte>();
            // Copy, LZMA, LZMA2, AES-256 and common single-stream BCJ/Delta.
            if(method is not (0 or 0x030101 or 0x21 or 0x06f10701 or 0x03030103 or 0x03))
                throw new InvalidDataException("Unsupported 7z compression/filter.");
            if(method==0x06f10701&&(metadata||props.Length<2||(props[0]&63)>20))
                throw new InvalidDataException("Encrypted 7z header or excessive KDF cost.");
            if(method==0x030101&&props.Length!=5||method==0x21&&props.Length!=1)
                throw new InvalidDataException("Invalid 7z coder properties.");
            coders.Add(new(method,props));
        }
        var ins=new HashSet<int>();var outs=new HashSet<int>();
        for(int i=0;i<count-1;i++)
        {
            int input=c.Count(count-1),output=c.Count(count-1);
            if(!ins.Add(input)||!outs.Add(output))throw new InvalidDataException("Duplicate 7z coder binding.");
        }
        int final=Enumerable.Range(0,count).Single(i=>!outs.Contains(i));
        return new(coders,final);
    }
    private static Streams ReadStreams(Cursor c,long archiveData,bool metadata)
    {
        var packed=new List<long>();var folders=new List<Folder>();
        long first=0,expanded=0;bool packSeen=false,unpackSeen=false,subSeen=false;
        long outputLimit=metadata?MaxHeader:CommanderZip.MaxExpanded;
        while(true)
        {
            byte kind=c.Byte();
            if(kind==0)break;
            if(kind==6)
            {
                if(packSeen)throw new InvalidDataException("Duplicate 7z pack metadata.");
                packSeen=true;first=c.Size(archiveData);
                int n=c.Count(metadata?1:CommanderZip.MaxEntries);
                c.Expect(9);
                long total=0;
                for(int i=0;i<n;i++){long size=c.Size(archiveData-first-total);packed.Add(size);total+=size;}
                byte next=c.Byte();if(next==10){c.Digests(n);next=c.Byte();}
                if(next!=0)throw new InvalidDataException("Unsupported 7z pack property.");
            }
            else if(kind==7)
            {
                if(unpackSeen)throw new InvalidDataException("Duplicate 7z unpack metadata.");
                unpackSeen=true;c.Expect(11);int n=c.Count(metadata?1:CommanderZip.MaxEntries);
                c.Expect(0); // External folder definitions are not accepted.
                for(int i=0;i<n;i++)folders.Add(ReadFolder(c,metadata));
                c.Expect(12);
                foreach(var f in folders)
                {
                    for(int j=0;j<f.Coders.Count;j++)
                    {
                        long length=c.Size(outputLimit);
                        if(j==f.Final)f.Bytes=length;
                    }
                    if(f.Bytes>outputLimit-expanded)throw new InvalidDataException("7z total unpack limit.");
                    expanded+=f.Bytes;
                }
                byte next=c.Byte();
                if(next==10){var digests=c.Digests(n);for(int i=0;i<n;i++)folders[i].Crc=digests[i];next=c.Byte();}
                if(next!=0)throw new InvalidDataException("Unsupported 7z unpack property.");
            }
            else if(kind==8)
            {
                if(subSeen||!unpackSeen)throw new InvalidDataException("Unexpected 7z substreams.");
                subSeen=true;
                var counts=Enumerable.Repeat(1,folders.Count).ToArray();
                bool sizes=false;byte next=c.Byte();
                if(next==13)
                {
                    int total=0;
                    for(int i=0;i<counts.Length;i++){counts[i]=c.Count(CommanderZip.MaxEntries-total);total+=counts[i];}
                    next=c.Byte();
                }
                if(next==9)
                {
                    sizes=true;
                    for(int i=0;i<counts.Length;i++)
                    {
                        long remaining=folders[i].Bytes;
                        for(int j=1;j<counts[i];j++){long size=c.Size(remaining);remaining-=size;}
                    }
                    next=c.Byte();
                }
                if(!sizes&&counts.Any(n=>n>1))throw new InvalidDataException("Missing 7z substream sizes.");
                if(next==10)
                {
                    int digests=counts.Select((n,i)=>n==1&&folders[i].Crc.HasValue?0:n).Sum();
                    c.Digests(digests);next=c.Byte();
                }
                if(next!=0)throw new InvalidDataException("Unsupported 7z substream property.");
                if(metadata&&counts.Any(n=>n!=1))throw new InvalidDataException("Unsupported encoded metadata substreams.");
            }
            else throw new InvalidDataException("Unsupported 7z stream block.");
        }
        if(packed.Count!=folders.Count)throw new InvalidDataException("Unsupported multi-pack 7z folder.");
        return new(first,packed,folders);
    }
    private static void Properties(Cursor c)
    {
        while(true){byte kind=c.Byte();if(kind==0)return;c.Skip(c.Count(MaxHeader));}
    }
    private static int ReadRaw(byte[] raw,long archiveData)
    {
        var c=new Cursor(raw);c.Expect(1);
        byte kind=c.Byte();
        if(kind==2){Properties(c);kind=c.Byte();}
        if(kind==3)throw new InvalidDataException("External 7z metadata is unsupported.");
        if(kind==4){ReadStreams(c,archiveData,false);kind=c.Byte();}
        int count=0;
        if(kind==5){count=c.Count(CommanderZip.MaxEntries);Properties(c);kind=c.Byte();}
        if(kind!=0||!c.End)throw new InvalidDataException("Unsupported 7z file metadata.");
        return count;
    }
    private static uint Crc(byte[] bytes,CancellationToken cancel)
        =>CommanderZip.Transfer(new MemoryStream(bytes,false),Stream.Null,bytes.Length,cancel);
    internal static int Check(Stream source,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if(source.Length<32||source.Length>CommanderZip.MaxArchive)throw new InvalidDataException("7z size limit.");
        var header=CommanderZip.ReadAt(source,0,32);
        if(!header.AsSpan(0,6).SequenceEqual(Magic)||header[6]!=0||Crc(header.AsSpan(12,20).ToArray(),cancel)!=CommanderZip.U32(header,8))
            throw new InvalidDataException("Invalid 7z signature or header CRC.");
        ulong offset=BinaryPrimitives.ReadUInt64LittleEndian(header.AsSpan(12,8)),size=BinaryPrimitives.ReadUInt64LittleEndian(header.AsSpan(20,8));
        if(offset>(ulong)(source.Length-32)||size>MaxHeader||size!=(ulong)(source.Length-32)-offset)
            throw new InvalidDataException("7z metadata size or single-volume limit.");
        if(size==0){source.Position=0;return 0;}
        var raw=CommanderZip.ReadAt(source,32+(long)offset,(int)size);
        if(Crc(raw,cancel)!=CommanderZip.U32(header,28))throw new InvalidDataException("7z metadata CRC mismatch.");
        if(raw[0]==23)
        {
            // Standard compressed header: exactly one unencrypted copy/LZMA/LZMA2
            // stream, verified and expanded before library metadata allocation.
            var c=new Cursor(raw);c.Expect(23);
            var streams=ReadStreams(c,(long)offset,true);
            if(!c.End||streams.Folders.Count!=1||streams.Folders[0].Coders.Count!=1||streams.Packed.Count!=1||
                streams.Packed[0]>MaxHeader)throw new InvalidDataException("Unsupported encoded 7z header.");
            var folder=streams.Folders[0];var coder=folder.Coders[0];
            var compressed=CommanderZip.ReadAt(source,32+streams.First,(int)streams.Packed[0]);
            raw=new byte[checked((int)folder.Bytes)];
            if(coder.Method==0)
            {
                if(compressed.Length!=raw.Length)throw new InvalidDataException("Invalid stored metadata.");
                compressed.CopyTo(raw,0);
            }
            else if(coder.Method is 0x030101 or 0x21)
            {
                using var buffer=new MemoryStream(compressed,false);
                using var decoder=LzmaStream.Create(coder.Props,buffer,compressed.Length,raw.Length,false);
                int pos=0;
                while(pos<raw.Length){cancel.ThrowIfCancellationRequested();int n=decoder.Read(raw,pos,Math.Min(8192,raw.Length-pos));if(n==0)throw new InvalidDataException("Truncated compressed 7z metadata.");pos+=n;}
                if(decoder.ReadByte()!=-1)throw new InvalidDataException("Oversized compressed metadata.");
            }
            else throw new InvalidDataException("Encrypted or unsupported 7z header.");
            if(folder.Crc.HasValue&&Crc(raw,cancel)!=folder.Crc.Value)throw new InvalidDataException("7z decoded metadata CRC mismatch.");
        }
        int count=ReadRaw(raw,(long)offset);source.Position=0;return count;
    }
}
