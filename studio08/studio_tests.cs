using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using CodeWalker.GameFiles;

internal static class StudioTests
{
    static int passed;
    static void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS " + name); passed++; }
    static bool Skip(GtaProcessor proc, string path) { return (bool)typeof(GtaProcessor).GetMethod("ShouldSkipEntry", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(proc, new object[] { path }); }
    static void CheckMonoBank()
    {
        const int frames=48000, formatOffset=44, markerOffset=64, dataOffset=80;
        var raw=new byte[dataOffset+frames*2];
        using(var writer=new BinaryWriter(new MemoryStream(raw))) {
            writer.Write(0x54414441);writer.Write((ushort)1);writer.Write((ushort)0xff00);
            writer.Write(1);writer.Write(formatOffset);writer.Write((3u<<29)|123u);
            writer.Write(((ulong)AwcChunkType.format<<56)|(20UL<<28)|formatOffset);
            writer.Write(((ulong)AwcChunkType.markers<<56)|(16UL<<28)|markerOffset);
            writer.Write(((ulong)AwcChunkType.data<<56)|((ulong)(frames*2)<<28)|dataOffset);
            writer.Write(frames);writer.Write(-1);writer.Write((ushort)48000);
            writer.BaseStream.Position=markerOffset;
            writer.Write(17);writer.Write(33);writer.Write(frames/2);writer.Write(0);
            writer.BaseStream.Position=dataOffset;
            for(int i=0;i<frames;i++) writer.Write((short)(i%1000));
        }
        var entry=new RpfBinaryFileEntry { Name="short_clip.awc", FileUncompressedSize=(uint)raw.Length };
        var result=StudioCompactAudio.TryConvert(entry,raw,null);
        Check(result!=null && result.Bytes.Length<raw.Length/10,"PCM bank shrinks with its own stream ID");
        var bank=new AwcFile();bank.Load(result.Bytes,entry);
        var stream=bank.StreamDict[123];
        Check(stream.SampleCount==8000 && stream.SamplesPerSecond==8000 && stream.GetPcmData().All(v=>v==0),"mono duration and decoded silence");
        var marker=stream.MarkersChunk.Markers.Single();
        Check(marker.SampleOffset==4000 && marker.Name.Hash==17 && marker.Value.Hash==33,"event marker at original playback time");
        raw[formatOffset+12]=1;
        Check(StudioCompactAudio.TryConvert(entry,raw,null)==null,"looped mono bank preserved");
        raw[12]=255;
        Array.Copy(BitConverter.GetBytes(int.MaxValue),0,raw,8,4);
        Check(StudioCompactAudio.TryConvert(entry,raw,null)==null,"invalid AWC table rejected before parsing");
    }
    [STAThread]
    static int Main(string[] args) {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(new AssemblyName(e.Name).Name + ".dll")) {
                if (stream == null) return null; var bytes = new byte[stream.Length]; stream.Read(bytes,0,bytes.Length); return Assembly.Load(bytes);
            }
        };
        try {
            if(args.Length==3 && (args[0]=="--dlc-regression" || args[0]=="--colored-regression" || args[0]=="--colored-max16" || args[0]=="--max-audio" || args[0]=="--gray-max-audio" || args[0]=="--colored-max-audio")) {
                Program.PrepareRuntime();
                var o=new ProcessingOptions { InputFolder=Path.GetFullPath(args[1]), OutputFolder=Path.GetFullPath(args[2]), ProtectCharacters=true, UseGrayscale=args[0]=="--dlc-regression", CompressionFactor=256, PedsCompressionFactor=256, MaxThreads=4 };
                if(args[0]=="--colored-max16"){o.MaxThreads=9;o.MinTextureSize=16;o.OnlyChanged=true; o.SkipWeapons=false;}
                if(args[0]=="--max-audio"){o.CompactAudio=true;o.MaxThreads=9;o.MinTextureSize=32;o.OnlyChanged=true;}
                if(args[0].EndsWith("-max-audio")){o.CompactAudio=true;o.MaxThreads=9;o.MinTextureSize=16;o.OnlyChanged=true;o.UseGrayscale=args[0]=="--gray-max-audio";}
                var stats=new GtaProcessor(o,(m,l)=>{if(l==LogLevel.Error || l==LogLevel.Warn || m.StartsWith("OK:") || m.StartsWith("BUILD:")) Console.WriteLine(m);}).Run();
                Console.WriteLine("Processed="+stats.ArchivesProcessed+" Modified="+stats.ArchivesModified+" Textures="+stats.TexturesShrunken+" TextureErrors="+stats.TexturesFailed+" AudioBanks="+stats.AwcReplaced+" AudioSaved="+stats.AudioBytesSaved+" Errors="+stats.ErrorsEncountered);
                return stats.ArchivesFailed==0 ? 0 : 1;
            }
            return Run(); } catch(Exception e) { Console.WriteLine(e); return 1; }
    }
    static int Run() {
        Program.PrepareRuntime();
        CheckMonoBank();
        // DDS formats must never be silently reinterpreted under their old header.
        var donor=(byte[])typeof(GtaProcessor).GetMethod("GetYptStub",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
        Check(BitConverter.ToUInt32(donor,0)==0x37435352 && BitConverter.ToUInt32(donor,4)==68,"core.ypt replacement is a version 68 RSC7");
        using(var input=new MemoryStream(donor,16,donor.Length-16))
        using(var deflate=new System.IO.Compression.DeflateStream(input,System.IO.Compression.CompressionMode.Decompress))
        using(var pages=new MemoryStream()){
            deflate.CopyTo(pages);
            Check(pages.ToArray().SequenceEqual(EmbeddedAssets.ReadBytes("embedded_cut_iaaj.ypt")),"replacement YPT pages survive RSC7 round trip");
        }
        ushort stride;
        Check(DdsEngine.CheckLegacyLayout(16,16,DdsEngine.DdsFmt.Bc3,3,336,out stride) && stride==16,"DXT5 mip chain in V3.4 regression");
        Check(DdsEngine.CheckLegacyLayout(16,16,DdsEngine.DdsFmt.Bc1,3,168,out stride) && stride==8,"DXT1 legacy stride");
        Check(DdsEngine.CheckLegacyLayout(8,8,DdsEngine.DdsFmt.Rgba8,2,320,out stride) && stride==32,"32-bit texture stride");
        Check(!DdsEngine.CheckLegacyLayout(16,16,DdsEngine.DdsFmt.Bc3,3,1344,out stride),"reject oversized texture declaration");
        var ddsHeader = new byte[148];
        Action<int,int> put = (offset,value)=>Buffer.BlockCopy(BitConverter.GetBytes(value),0,ddsHeader,offset,4);
        put(0,0x20534444); put(4,124); put(12,64); put(16,64); put(76,32);
        put(80,4); put(84,0x55344342);
        Check(DdsEngine.ParseHeader(ddsHeader).Format==DdsEngine.DdsFmt.Bc4,"BC4U uses the unsigned BC4 codec");
        put(84,0x53354342);
        Check(DdsEngine.ParseHeader(ddsHeader).Format==DdsEngine.DdsFmt.Unknown,"signed BC5S stays intact");
        put(84,0x30315844); put(128,81);
        Check(DdsEngine.ParseHeader(ddsHeader).Format==DdsEngine.DdsFmt.Unknown,"signed DX10 BC4 stays intact");
        put(80,0x40); put(88,16);
        Check(DdsEngine.ParseHeader(ddsHeader).Format == DdsEngine.DdsFmt.Unknown,"RGB16 is preserved instead of encoded as RGBA8");
        put(80,4); put(84,0x30315844); put(128,74);
        Check(DdsEngine.ParseHeader(ddsHeader).Format == DdsEngine.DdsFmt.Bc2,"DX10 BC2 retains its own codec");
        put(84,0x58585858);
        Check(DdsEngine.ParseHeader(ddsHeader).Format == DdsEngine.DdsFmt.Unknown,"unknown FourCC is not guessed as BC3");
        bool unsupportedBc7=false;
        try { DdsEngine.CompressRgba(new byte[64],4,4,DdsEngine.DdsFmt.Bc7); } catch(NotSupportedException) { unsupportedBc7=true; }
        Check(unsupportedBc7,"BC7 cannot silently emit BC3 blocks");
        foreach(var path in new[]{"x64v.rpf/models/cdimages/ped_mp_overlay_txds.rpf/mp_fm_body_hair_000.ytd","ped_sp_overlay_txds.rpf/skin.ytd","strm_peds_mp_overlay_txds.rpf/overlay.ytd","mp_fm_body_flan_001.ytd"}) Check(GtaProcessor.IsPlayerResource(path),"installed game player overlay: "+path);
        using (var form = new MainForm()) {
            var fields = typeof(MainForm);
            Func<string, System.Windows.Forms.CheckBox> toggle = name => (System.Windows.Forms.CheckBox)fields.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
            Check(toggle("_protectCharacters").Checked && !toggle("_clothingF2").Enabled,"UI protection default and disabled clothing controls");
            Check(toggle("_pedsF8").Enabled && toggle("_compressPeds").Checked,"UI allows NPC compression while player is protected");
            toggle("_compressPeds").Checked = false;
            Check(!toggle("_pedsF8").Enabled && toggle("_protectCharacters").Checked,"UI NPC preservation independent from player protection");
            toggle("_compressPeds").Checked = true;
            toggle("_protectCharacters").Checked = false;
            Check(toggle("_clothingF2").Enabled && toggle("_pedsF2").Enabled,"UI unlocks character settings");
            fields.GetMethod("ApplyPreset",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{"Сильный"});
            Check(toggle("_f32").Checked && !toggle("_f8").Checked && toggle("_protectCharacters").Checked,"UI strong preset and protection");
            fields.GetMethod("ApplyPreset",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{"Бережный"});
            Check(toggle("_f2").Checked && !toggle("_f32").Checked && !toggle("_removeMap").Checked,"UI gentle preset");
            fields.GetMethod("ApplyPreset",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{"MAX"});
            Check(toggle("_fMax").Checked && toggle("_pedsFMax").Checked && toggle("_compactAudio").Checked && toggle("_protectCharacters").Checked && !toggle("_removeMap").Checked && !toggle("_keepVideo").Checked,"MAX protects player and map, compacts world, NPCs and sound");
        }
        foreach (string p in new[] { "x64v.rpf/models/cdimages/streamedpeds_players.rpf/player_zero/head_diff_000_a.ytd", "dlc.rpf/x64/models/mp_m_freemode_01/jbib_000_u.ydd", "MP_F_FREEMODE_01.RPF/skin.ytd", "pedprops.rpf/p_head_000.ytd", "tattoo_overlays.ytd", "csb_abigail.ytd", "ig_michael/hair.ytd", "head_diff_000_a", "uppr_diff_001_a", "player_two.yft" }) Check(GtaProcessor.IsCharacterResource(p), "character " + p);
        foreach (string p in new[] { "x64j.rpf/levels/gta5/city/road.ytd", "mpbeach/vehicles.rpf/bifta.ytd", "mpsum/props.rpf/prop_table.ytd", "building_diff_01", "weapon_pistol.ytd" }) Check(!GtaProcessor.IsCharacterResource(p), "environment " + p);
        var opts = new ProcessingOptions { ProtectCharacters = true, KeepAudio = true, KeepVideo = true, KeepEffects = true };
        var proc = new GtaProcessor(opts, null);
        foreach (var path in new[]{"update/x64/dlcpacks/MPHEIST3/dlc.rpf","mpvinewood/dlc.rpf","dlc.rpf/sound/casino_music.awc"})
            Check(!StudioCompactAudio.AllowArchive(path),"original casino audio: "+path);
        Check(StudioCompactAudio.AllowArchive("update/x64/dlcpacks/mpbattle/dlc.rpf"),"non-casino audio eligible");
        foreach (var path in new[]{"prop_vw_cards.rpf","props/prop_vw_cards.rpf/table.ydr","patch/vw_prop_casino_cards+hi.ytd","mpsum2/mp_sum2_tat_013.ytd"})
            Check(Skip(proc,path),"original casino resource: "+path);
        foreach (var npcPath in new[] { "peds.rpf/a_m_m_business_01.ytd", "componentpeds.rpf/csb_abigail.ydd", "streamedpeds.rpf/ig_lester/head_diff_001.ytd", "pedprops.rpf/s_m_m_security_01/p_head_000.ytd" })
            Check(!Skip(proc,npcPath) && GtaProcessor.IsNpcResource(npcPath),"NPC processed with player protection: "+npcPath);
        foreach (var mixedPath in new[] { "peds.rpf", "componentpeds.rpf", "streamedpeds.rpf", "pedprops.rpf" })
            Check(!Skip(proc,mixedPath),"mixed container still traversed: "+mixedPath);
        foreach (var playerPath in new[] { "streamedpeds_players.rpf", "player_one/uppr_diff_001.ytd", "player_two.yft", "mp_f_freemode_01.rpf/hair.ytd", "ig_michael/head_diff.ytd", "cs_trevor.ydd", "pedprops.rpf/p_head_000.ytd" })
            Check(Skip(proc,playerPath),"player preserved: "+playerPath);
        var protectTexture = typeof(GtaProcessor).GetMethod("ShouldProtectPlayerTexture",BindingFlags.NonPublic|BindingFlags.Instance);
        Check(!(bool)protectTexture.Invoke(proc,new object[]{"componentpeds.rpf/a_m_m_business_01.ytd","head_diff_000_a"}),"NPC skin name does not trigger player protection");
        Check((bool)protectTexture.Invoke(proc,new object[]{"mp_m_freemode_01.rpf/shared.ytd","diffuse"}),"MP ownership protects even generic texture names");
        opts.SkipPeds=true; Check(Skip(proc,"ig_lester.ytd"),"optional NPC preservation"); opts.SkipPeds=false;
        Check(Skip(proc,"mp_m_freemode_01/jbib.ydd"),"protected entry skipped");
        opts.ProtectCharacters = false; Check(!Skip(proc,"mp_m_freemode_01/jbib.ydd"),"protection can be disabled");
        foreach(string ext in new[]{"awc","bik","ypt"}) Check(Skip(proc,"content/test."+ext),"keep "+ext);
        opts.KeepAudio = opts.KeepVideo = opts.KeepEffects = false;
        Check(Skip(proc,"content/test.awc"),"keep named bank even with legacy compact audio setting");
        foreach(string ext in new[]{"bik","ypt"}) Check(!Skip(proc,"content/test."+ext),"process "+ext);
        opts.ProtectCharacters = true;
        var texture = new Texture { Name = "head_diff_000_a" };
        var processTex = typeof(GtaProcessor).GetMethod("ProcessTex", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(!(bool)processTex.Invoke(proc,new object[]{texture,"generic.ytd"}) && proc.Stats.TexturesSkipped == 1,"skin in shared dictionary skipped before decoding");
        var narrow = new Texture { Name="road_diff", Width=1024, Height=16, Depth=1, Levels=1, Stride=512, Format=TextureFormat.D3DFMT_DXT1, Data=new TextureData { FullData=new byte[8192] } };
        opts.CompressionFactor=256; opts.MinTextureSize=16;
        Check((bool)processTex.Invoke(proc,new object[]{narrow,"road.ytd"}) && narrow.Width==16 && narrow.Height==16 && narrow.Data.FullData.Length==168,"long ordinary texture is compressed with short side at minimum");
        texture.Name = "vehicle_palette";
        Check(!(bool)processTex.Invoke(proc,new object[]{texture,"vehicle_palette.ytd"}),"grayscale disabled preserves palette");
        var cancel = new CancellationTokenSource(); cancel.Cancel(); opts.Cancel = cancel.Token;
        bool canceled = false; try { proc.Run(); } catch(OperationCanceledException) { canceled = true; }
        Check(canceled,"cancellation honored");
        string root = Path.Combine(Environment.CurrentDirectory,"studio_test_output"); Directory.CreateDirectory(root);
        opts = new ProcessingOptions { InputFolder = Path.Combine(Environment.CurrentDirectory,"_candidate_real_input"), OutputFolder = Path.Combine(root,"smoke"), ProtectCharacters = true, KeepAudio = true, KeepVideo = true, KeepEffects = true, MaxThreads = 2, MinTextureSize = 32 };
        var before = File.ReadAllBytes(Path.Combine(opts.InputFolder,"x64a.rpf"));
        var stats = new GtaProcessor(opts,(m,l)=>Console.WriteLine(m)).Run();
        Check(stats.ArchivesProcessed == 1 && stats.ErrorsEncountered == 0,"real RPF pipeline without errors");
        Check(stats.TexturesShrunken > 0,"textures actually compressed");
        Check(before.SequenceEqual(File.ReadAllBytes(Path.Combine(opts.InputFolder,"x64a.rpf"))),"source unchanged");
        var output = new RpfFile(Path.Combine(opts.OutputFolder,"x64a.rpf"),"test.rpf"); output.ScanStructure(null,null);
        Check(output.AllEntries != null && output.AllEntries.Count > 0,"output archive reopens");
        string mixedInput = Path.Combine(root,"mixed_"+DateTime.UtcNow.Ticks); Directory.CreateDirectory(mixedInput);
        string fixtureName = "mixed_" + DateTime.UtcNow.Ticks + ".rpf";
        var fixture = RpfFile.CreateNew(mixedInput, fixtureName, RpfEncryption.OPEN);
        var child = RpfFile.CreateNew(fixture.Root,"mp_m_freemode_01.rpf",RpfEncryption.OPEN);
        byte[] payload = Enumerable.Range(0,4096).Select(i=>(byte)(i%251)).ToArray();
        RpfFile.CreateFile(child.Root,"skin.bin",payload,true);
        var sourceRpf = new RpfFile(Path.Combine(opts.InputFolder,"x64a.rpf"),"x64a.rpf"); sourceRpf.ScanStructure(null,null);
        byte[] texturePayload = null;
        foreach(var sourceEntry in sourceRpf.AllEntries.OfType<RpfFileEntry>().Where(e=>e.Name.EndsWith(".ytd"))) {
            var candidate = sourceRpf.ExtractFile(sourceEntry);
            var ytd = new YtdFile(sourceEntry); ytd.Load(candidate, sourceEntry);
            if(ytd.TextureDict != null && ytd.TextureDict.Textures.data_items.Any(t=>t != null && t.Width>=256 && t.Height>=256)) { texturePayload=ytd.Save(); break; }
        }
        Check(texturePayload!=null,"valid texture fixture found");
        RpfFile.CreateFile(child.Root,"head_diff_000_a.ytd",texturePayload,true);
        var mixedPedArchive = RpfFile.CreateNew(fixture.Root,"componentpeds.rpf",RpfEncryption.OPEN);
        var npcChild = RpfFile.CreateNew(mixedPedArchive.Root,"a_m_m_business_01.rpf",RpfEncryption.OPEN);
        RpfFile.CreateFile(npcChild.Root,"head_diff_000_a.ytd",texturePayload,true);
        var singlePlayer = RpfFile.CreateNew(mixedPedArchive.Root,"player_zero.rpf",RpfEncryption.OPEN);
        RpfFile.CreateFile(singlePlayer.Root,"head_diff_000_a.ytd",texturePayload,true);
        RpfFile.CreateFile(fixture.Root,"intro.bik",payload,true);
        RpfFile.Defragment(fixture,null,true);
        var originalMpEntry=child.AllEntries.OfType<RpfFileEntry>().First(e=>e.Name.EndsWith(".ytd"));
        byte[] originalTextureBytes=child.ExtractFile(originalMpEntry);
        var mixedOptions = new ProcessingOptions { InputFolder=mixedInput,OutputFolder=Path.Combine(root,"mixed_output"),ProtectCharacters=true,KeepVideo=false,KeepEffects=true,KeepAudio=true,MaxThreads=1 };
        var mixedStats = new GtaProcessor(mixedOptions,(m,l)=>Console.WriteLine(m)).Run();
        Check(mixedStats.ErrorsEncountered == 0 && mixedStats.ArchivesModified > 0,"mixed nested archive processed");
        var mixedResult = new RpfFile(Path.Combine(mixedOptions.OutputFolder,fixtureName),fixtureName); mixedResult.ScanStructure(null,null);
        var protectedChild = mixedResult.Children.First(c=>c.Name=="mp_m_freemode_01.rpf");
        var protectedEntry = protectedChild.AllEntries.OfType<RpfFileEntry>().First(e=>e.Name=="skin.bin");
        Check(payload.SequenceEqual(protectedChild.ExtractFile(protectedEntry)),"nested character payload byte-identical after parent defragmentation");
        var mpTexture = protectedChild.AllEntries.OfType<RpfFileEntry>().First(e=>e.Name.EndsWith(".ytd"));
        Check(originalTextureBytes.SequenceEqual(protectedChild.ExtractFile(mpTexture)),"MP textures byte-identical");
        var mixedPedResult = mixedResult.Children.First(c=>c.Name=="componentpeds.rpf");
        var playerResult = mixedPedResult.Children.First(c=>c.Name=="player_zero.rpf");
        Check(originalTextureBytes.SequenceEqual(playerResult.ExtractFile(playerResult.AllEntries.OfType<RpfFileEntry>().First())),"single player textures byte-identical inside mixed archive");
        var npcResult = mixedPedResult.Children.First(c=>c.Name=="a_m_m_business_01.rpf");
        Check(!originalTextureBytes.SequenceEqual(npcResult.ExtractFile(npcResult.AllEntries.OfType<RpfFileEntry>().First())) && mixedStats.TexturesShrunken>0,"NPC textures compressed inside same mixed archive");
        var videoEntry = mixedResult.AllEntries.OfType<RpfFileEntry>().First(e=>e.Name=="intro.bik");
        Check(!payload.SequenceEqual(mixedResult.ExtractFile(videoEntry)),"unprotected sibling actually modified");
        var nestedAudio=RpfFile.CreateNew(fixture.Root,"sound.rpf",RpfEncryption.OPEN);
        RpfFile.CreateFile(nestedAudio.Root,"casino_music.awc",EmbeddedAssets.ReadBytes("embedded_timer.awc"),true);
        var previous=File.ReadAllBytes(Path.Combine(mixedOptions.OutputFolder,fixtureName));
        bool rejected=false;
        try { new GtaProcessor(mixedOptions,null).Run(); } catch(IOException ex){ rejected=ex.ToString().Contains("casino_music.awc"); }
        Check(rejected && previous.SequenceEqual(File.ReadAllBytes(Path.Combine(mixedOptions.OutputFolder,fixtureName))),"reject substituted bank in nested input and preserve last good output");
        string clean=Path.Combine(root,"original_"+DateTime.UtcNow.Ticks);
        Directory.CreateDirectory(clean);
        var unchanged=RpfFile.CreateNew(clean,"unchanged.rpf",RpfEncryption.OPEN);
        RpfFile.CreateFile(unchanged.Root,"data.bin",payload,true);
        var compact=new ProcessingOptions { InputFolder=clean,OutputFolder=clean+"_output",OnlyChanged=true };
        new GtaProcessor(compact,null).Run();
        var outFile=Path.Combine(compact.OutputFolder,"unchanged.rpf");
        Check(!File.Exists(outFile),"overlay omits a byte-identical archive");
        File.WriteAllBytes(outFile,new byte[]{1,2,3});
        new GtaProcessor(compact,null).Run();
        Check(File.ReadAllBytes(outFile).SequenceEqual(File.ReadAllBytes(Path.Combine(clean,"unchanged.rpf"))),"overlay repairs stale destination");
        Console.WriteLine("TOTAL PASS: "+passed); return 0;
    }
}
