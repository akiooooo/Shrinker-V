using System;
using System.IO;
using System.Linq;
using CodeWalker.GameFiles;

// A silent IMA ADPCM page still decodes to 4088 samples. Keep each timeline
// in seconds, including event markers. The AWC remains a seekable RPF binary.
internal static class StudioCompactAudio
{
    internal sealed class CheckedBank
    {
        public readonly RpfBinaryFileEntry Entry;
        public readonly byte[] Bytes;
        internal CheckedBank(RpfBinaryFileEntry entry, byte[] bytes) { Entry=entry; Bytes=bytes; }
    }
    private const ushort Rate = 8000;
    private const int Page = 2048, SamplesPerPage = 4088;
    public static bool AllowArchive(string path)
    {
        string p=path.Replace('/','\\').ToLowerInvariant();
        return !p.Split('\\').Any(v=>v=="mpvinewood" || v=="mpheist3" || v.Contains("casino"));
    }
    private static uint Rescale(uint value, int rate)
    {
        return checked((uint)(((ulong)value*Rate+(uint)rate/2)/(uint)rate));
    }
    private static bool Markers(AwcStream s,uint oldSamples,int oldRate)
    {
        if(s.MarkersChunk==null) return true;
        foreach(var m in s.MarkersChunk.Markers){
            if(m.SampleOffset>oldSamples) return false;
            m.SampleOffset=Rescale(m.SampleOffset,oldRate);
        }
        return true;
    }
    private static bool Streamed(AwcFile bank)
    {
        var main=bank.MultiChannelSource;
        if(main==null || main.StreamFormatChunk==null || main.SeekTableChunk==null || main.DataChunk==null) return false;
        var fmt=main.StreamFormatChunk;
        var ch=fmt.Channels;
        if(ch==null || ch.Length==0 || ch.Length>64 || bank.Streams.Length!=ch.Length+1) return false;
        if(ch.Any(c=>c.Codec!=AwcCodecType.ADPCM || c.Samples!=ch[0].Samples || c.SamplesPerSecond!=ch[0].SamplesPerSecond))return false;
        int oldRate=ch[0].SamplesPerSecond;uint oldSamples=ch[0].Samples;
        if(oldRate<=Rate || oldSamples==0 || fmt.BlockSize>32*1024*1024 || fmt.BlockSize%Page!=0) return false;
        if(ch.Select(c=>c.Id).Distinct().Count()!=ch.Length || ch.Any(c=>!bank.StreamDict.ContainsKey(c.Id)))return false;
        foreach(var s in bank.Streams){
            if(s.Chunks.Any(c=>!(c is AwcDataChunk || c is AwcMarkersChunk || c is AwcSeekTableChunk || c is AwcStreamFormatChunk)))return false;
            if(!Markers(s,oldSamples,oldRate))return false;
        }
        uint samples=Math.Max(1u,Rescale(oldSamples,oldRate));
        int blockBytes=(int)fmt.BlockSize, count=ch.Length;
        if(main.StreamBlocks==null || main.StreamBlocks.Length==0)return false;
        long sourceFrames=0;
        foreach(var block in main.StreamBlocks) {
            if(block.Channels.Length!=count || block.SampleOffset!=sourceFrames)return false;
            int frames=block.Channels[0].SampleCount;
            if(frames<=0 || block.Channels.Any(c=>c.StartBlock!=-1 || c.SampleCount!=frames ||
                c.Unused1!=0 || c.Unused2!=0 || c.Unused3!=0))return false;
            sourceFrames+=frames;
        }
        long tail=sourceFrames-oldSamples;
        if(tail<0 || tail>1)return false;
        int pages=main.StreamBlocks[0].Channels[0].BlockCount;
        if(pages<=0 || BlockBytes(pages,count)>blockBytes)return false;
        int perBlock=checked(pages*SamplesPerPage);
        int totalFrames=checked((int)(samples+tail));
        int blocks=1+(totalFrames-1)/perBlock;
        int lastFrames=totalFrames-(blocks-1)*perBlock;
        long length=(blocks-1L)*blockBytes+BlockBytes(1+(lastFrames-1)/SamplesPerPage,count);
        if(length>=main.DataChunk.Data.Length)return false;
        byte[] data=new byte[checked((int)length)];
        uint[] seek=new uint[blocks];
        using(var stream=new MemoryStream(data))
        using(var writer=new BinaryWriter(stream)){
            for(int i=0;i<blocks;i++){
                stream.Position=(long)i*blockBytes;
                seek[i]=checked((uint)(i*perBlock));
                int frames=Math.Min(totalFrames-(int)seek[i],perBlock);
                int pageCount=(frames+SamplesPerPage-1)/SamplesPerPage;
                for(int c=0;c<count;c++){
                    writer.Write(-1);writer.Write(pageCount);writer.Write(0);
                    writer.Write(frames);writer.Write(0);writer.Write(0);
                }
                for(int c=0;c<count;c++)for(int j=0;j<pageCount;j++)
                    writer.Write(checked((int)seek[i]+j*SamplesPerPage));
            }
        }
        foreach(var c in ch){c.Samples=samples;c.SamplesPerSecond=Rate;}
        fmt.BlockCount=(uint)blocks;
        main.DataChunk.Data=data;
        foreach(var s in bank.Streams)if(s.SeekTableChunk!=null)s.SeekTableChunk.SeekTable=seek;
        return true;
    }
    private static long BlockBytes(int pages,int channels)
    {
        long header=(24L+4L*pages)*channels;
        return ((header+Page-1)/Page+(long)pages*channels)*Page;
    }
    private static bool Mono(AwcFile bank)
    {
        foreach(var s in bank.Streams){
            var f=s.FormatChunk;
            if(f==null || s.DataChunk==null || f.Samples==0 || f.SamplesPerSecond<=Rate || f.LoopPoint>0 ||
                f.LoopBegin!=0 || f.LoopEnd!=0 || f.PlayBegin!=0 || f.PlayEnd!=0 ||
                (f.Codec!=AwcCodecType.PCM && f.Codec!=AwcCodecType.ADPCM) ||
                s.Chunks.Any(c=>!(c is AwcFormatChunk || c is AwcDataChunk || c is AwcMarkersChunk))) return false;
            if(!Markers(s,f.Samples,f.SamplesPerSecond))return false;
            uint frames=Math.Max(1u,Rescale(f.Samples,f.SamplesPerSecond));
            long len=((frames+4087L)/4088)*Page;
            if(len>16*1024*1024)return false;
            f.Samples=frames;f.SamplesPerSecond=Rate;f.Codec=AwcCodecType.ADPCM;
            if(f.Peak.HasValue)f.PeakVal=0;
            s.DataChunk.Data=new byte[(int)len];
        }
        return true;
    }
    private static bool IsSilent(byte[] data)
    {
        for (int i=0; i<data.Length; i++) if (data[i]!=0) return false;
        return true;
    }

    public static CheckedBank TryConvert(RpfBinaryFileEntry entry, byte[] raw, Action<string> warn)
    {
        try { return Convert(entry,raw); }
        catch (Exception ex) {
            if (!(ex is InvalidDataException || ex is EndOfStreamException || ex is ArgumentException ||
                  ex is OverflowException || ex is IndexOutOfRangeException || ex is FormatException ||
                  ex is NotSupportedException)) throw;
            if (warn != null) warn(ex.Message);
            return null;
        }
    }

    private static CheckedBank Convert(RpfBinaryFileEntry entry,byte[] raw)
    {
        if(raw==null || raw.Length<16 || BitConverter.ToUInt32(raw,0)!=0x54414441 || BitConverter.ToUInt16(raw,4)!=1)return null;
        ushort flags=BitConverter.ToUInt16(raw,6);
        if((flags&0xfff0)!=0xff00)return null;
        int streams=BitConverter.ToInt32(raw,8), dataOffset=BitConverter.ToInt32(raw,12);
        int row=16+((flags&1)!=0 ? 2 : 0)*Math.Min(Math.Max(streams,0),65535);
        if(streams<1 || streams>65535 || dataOffset>raw.Length || row+4*streams>dataOffset)return null;
        int chunks=0;
        for(int i=0;i<streams;i++) chunks+=(int)(BitConverter.ToUInt32(raw,row+4*i)>>29);
        row+=4*streams;
        if(row+8*chunks>dataOffset)return null;
        for(int i=0;i<chunks;i++){
            ulong descriptor=BitConverter.ToUInt64(raw,row+8*i);
            long offset=(long)(descriptor&0xfffffff), size=(long)((descriptor>>28)&0xfffffff);
            if(offset+size>raw.Length || (size>0 && offset<dataOffset))return null;
        }
        var a=new AwcFile();a.Load(raw,entry);
        if(!String.IsNullOrEmpty(a.ErrorMessage)||a.Streams==null||a.Streams.Length==0)return null;
        if(!(a.MultiChannelFlag?Streamed(a):Mono(a)))return null;
        a.BuildChunkIndices();a.BuildStreamInfos();
        byte[] bytes=a.Save();if(bytes.Length+512>=entry.GetFileSize())return null;
        var b=new AwcFile();b.Load(bytes,entry);
        if(!String.IsNullOrEmpty(b.ErrorMessage)||a.Flags!=b.Flags||a.Streams.Length!=b.Streams.Length)throw new InvalidDataException("AWC header: "+entry.Path);
        for(int i=0;i<a.Streams.Length;i++){
            var x=a.Streams[i];var y=b.Streams[i];
            if(x.StreamInfo.Id!=y.StreamInfo.Id || x.SampleCount!=y.SampleCount || x.SamplesPerSecond!=y.SamplesPerSecond ||
               !x.Chunks.Select(c=>c.ChunkInfo.Type).SequenceEqual(y.Chunks.Select(c=>c.ChunkInfo.Type)))
                throw new InvalidDataException("AWC stream: "+entry.Path);
            if (x.MarkersChunk!=null) {
                var before=x.MarkersChunk.Markers;var after=y.MarkersChunk.Markers;
                if (before.Length!=after.Length) throw new InvalidDataException("AWC marker count");
                for(int j=0;j<before.Length;j++)
                    if(before[j].Name.Hash!=after[j].Name.Hash || before[j].Value.Hash!=after[j].Value.Hash ||
                       before[j].Unused!=after[j].Unused || before[j].SampleOffset!=after[j].SampleOffset)
                        throw new InvalidDataException("AWC marker");
            }
            if(!b.MultiChannelFlag && !IsSilent(y.DataChunk.Data)) throw new InvalidDataException("AWC mono data");
        }
        if(b.MultiChannelFlag){
            var m=b.MultiChannelSource;var fmt=m.StreamFormatChunk;var seek=m.SeekTableChunk.SeekTable;
            if(m.StreamBlocks.Length!=fmt.BlockCount || seek.Length!=fmt.BlockCount)throw new InvalidDataException("AWC block count");
            uint n=0;
            for(int i=0;i<m.StreamBlocks.Length;i++){
                var channels=m.StreamBlocks[i].Channels;
                if(seek[i]!=n || channels.Length!=fmt.Channels.Length)throw new InvalidDataException("AWC seek table");
                foreach(var c in channels){
                    if(c.StartBlock!=-1 || c.BlockCount*Page!=c.Data.Length || c.SampleCount!=channels[0].SampleCount ||
                       c.SampleCount<=0 || (c.SampleCount+SamplesPerPage-1)/SamplesPerPage!=c.BlockCount || !IsSilent(c.Data))
                        throw new InvalidDataException("AWC channel data");
                    for(int j=0;j<c.SampleOffsets.Length;j++)if(c.SampleOffsets[j]!=n+j*SamplesPerPage)throw new InvalidDataException("AWC channel offsets");
                }
                n+=(uint)channels[0].SampleCount;
            }
            if(fmt.Channels.Any(c=>n<c.Samples || n-c.Samples>1))throw new InvalidDataException("AWC duration");
        }
        return new CheckedBank(entry,bytes);
    }
}
