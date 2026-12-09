using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeWalker.GameFiles;

// Keep the input tree immutable. Descendant sizes and the final length used for
// NG encryption are known before committing each directory table.
internal sealed class StudioArchiveWriter : IDisposable
{
    private sealed class Edit { public long Offset; public int Size; public uint SystemFlags, GraphicsFlags; }
    private readonly Dictionary<RpfFileEntry, Edit> edits = new Dictionary<RpfFileEntry, Edit>();
    private readonly HashSet<RpfFile> changed = new HashSet<RpfFile>();
    private readonly FileStream spool;
    private readonly CancellationToken cancel;
    private readonly byte[] buffer = new byte[1024 * 1024];
    public int Count { get { return edits.Count; } }

    public StudioArchiveWriter(string path, CancellationToken token)
    {
        cancel = token;
        spool = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
    }
    public void Dispose() { spool.Dispose(); }
    public static RpfFile Open(string path)
    {
        var r = new RpfFile(path, Path.GetFileName(path));
        r.ScanStructure(null, msg => { throw new InvalidDataException(msg); });
        return r;
    }
    public static void Verify(RpfFile a, RpfFile b)
    {
        if (a.AllEntries.Count != b.AllEntries.Count || a.Children.Count != b.Children.Count)
            throw new InvalidDataException("Archive inventory: " + a.Path);
        for (int i = 0; i < a.AllEntries.Count; i++)
        {
            var x = a.AllEntries[i]; var y = b.AllEntries[i];
            if (x.Path != y.Path || x.GetType() != y.GetType())
                throw new InvalidDataException("Entry mismatch: " + x.Path);
            var f = x as RpfFileEntry;
            if (f != null && f.GetFileSize() > 0 && ((RpfFileEntry)y).GetFileSize() == 0)
                throw new InvalidDataException("Empty entry: " + x.Path);
        }
        for (int i = 0; i < a.Children.Count; i++) Verify(a.Children[i], b.Children[i]);
    }
    public void Stage(RpfFileEntry e, byte[] bytes)
    {
        if (e.Name.EndsWith(".awc", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("AWC requires a verified bank");
        StageData(e,bytes);
    }
    public void StageBank(RpfBinaryFileEntry e, StudioCompactAudio.CheckedBank bank)
    {
        if (bank.Entry != e) throw new InvalidDataException("AWC identity mismatch");
        StageData(e,bank.Bytes);
    }
    private void StageData(RpfFileEntry e, byte[] bytes)
    {
        if (e.IsEncrypted)
            throw new InvalidDataException("Cannot replace protected entry " + e.Path);
        var edit = new Edit { Offset = spool.Length, Size = bytes.Length };
        if (e is RpfResourceFileEntry)
        {
            if (bytes.Length < 16 || BitConverter.ToUInt32(bytes, 0) != 0x37435352)
                throw new InvalidDataException("Expected RSC7: " + e.Path);
            edit.SystemFlags = BitConverter.ToUInt32(bytes, 8);
            edit.GraphicsFlags = BitConverter.ToUInt32(bytes, 12);
            if (bytes.Length >= 0xffffff)
            {
                bytes = (byte[])bytes.Clone();
                bytes[7]=(byte)bytes.Length; bytes[14]=(byte)(bytes.Length>>8);
                bytes[5]=(byte)(bytes.Length>>16); bytes[2]=(byte)(bytes.Length>>24);
            }
        }
        spool.Position = edit.Offset; spool.Write(bytes, 0, bytes.Length);
        edits[e] = edit;
        for (var r = e.File; r != null; r = r.Parent) changed.Add(r);
    }
    public void Write(RpfFile r, string src, string dst)
    {
        using (var input = File.OpenRead(src))
        using (var output = new FileStream(dst, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            Pack(r, input, output);
            output.Flush(true);
        }
    }
    private void Copy(Stream input, long pos, long length, Stream output)
    {
        if (pos < 0 || length < 0 || pos > input.Length - length) throw new InvalidDataException("RPF entry range");
        input.Position = pos;
        while (length > 0)
        {
            cancel.ThrowIfCancellationRequested();
            int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,length));
            if(n==0) throw new EndOfStreamException();
            output.Write(buffer,0,n); length-=n;
        }
    }
    private static long Align(long n, int size) { return checked((n+size-1)/size*size); }
    private static byte[] Crypt(RpfFile r, byte[] bytes, uint size, bool write)
    {
        if(r.IsAESEncrypted) return write ? GTACrypto.EncryptAES(bytes) : GTACrypto.DecryptAES(bytes);
        if(r.IsNGEncrypted) return write ? GTACrypto.EncryptNG(bytes,r.Name,size) : GTACrypto.DecryptNG(bytes,r.Name,size);
        return bytes;
    }
    private static void Put(byte[] table, int offset, uint value, int count)
    {
        for(int i=0;i<count;i++) table[offset+i]=(byte)(value>>(8*i));
    }
    private uint Pack(RpfFile r, Stream input, Stream output)
    {
        long start=output.Position;
        input.Position=r.StartPos;
        var reader=new BinaryReader(input);
        byte[] header=reader.ReadBytes(16);
        int tableSize=checked(r.AllEntries.Count*16);
        var table=Crypt(r,reader.ReadBytes(tableSize),checked((uint)r.FileSize),false);
        var names=Crypt(r,reader.ReadBytes(checked((int)r.NamesLength)),checked((uint)r.FileSize),false);
        if(table.Length!=tableSize || names.Length!=r.NamesLength) throw new EndOfStreamException();
        output.Position=start+Align(16L+table.Length+names.Length,512);
        var children=r.Children.ToDictionary(c=>(RpfFileEntry)c.ParentFileEntry);
        for(int i=0;i<r.AllEntries.Count;i++)
        {
            var e=r.AllEntries[i] as RpfFileEntry;
            if(e==null) continue;
            cancel.ThrowIfCancellationRequested();
            long sector=(output.Position-start)/512;
            if(sector>=0x800000) throw new IOException("RPF sector limit: "+r.Path);
            int row=i*16;
            Put(table,row+5,(uint)sector|(e is RpfResourceFileEntry ? 0x800000u : 0u),3);
            RpfFile child; Edit edit;
            if(children.TryGetValue(e,out child) && changed.Contains(child))
            {
                uint size=Pack(child,input,output);
                Put(table,row+2,0,3); Put(table,row+8,size,4); Put(table,row+12,0,4);
            }
            else if(edits.TryGetValue(e,out edit))
            {
                bool resource=e is RpfResourceFileEntry;
                Put(table,row+2,resource ? (uint)Math.Min(edit.Size,0xffffff):0,3);
                Put(table,row+8,resource ? edit.SystemFlags:(uint)edit.Size,4);
                Put(table,row+12,resource ? edit.GraphicsFlags:0,4);
                Copy(spool,edit.Offset,edit.Size,output);
            }
            else Copy(input,r.StartPos+512L*e.FileOffset,e.GetFileSize(),output);
            output.Position=start+Align(output.Position-start,512);
        }
        uint length=checked((uint)Align(output.Position-start+3584,4096));
        output.SetLength(start+length);
        output.Position=start;
        output.Write(header,0,header.Length);
        table=Crypt(r,table,length,true); names=Crypt(r,names,length,true);
        output.Write(table,0,table.Length); output.Write(names,0,names.Length);
        output.Position=start+length;
        return length;
    }
}
