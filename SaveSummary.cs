#nullable enable
using System.Buffers.Binary;
using System.Text;
using ZstdSharp;

namespace ColorsDev.FM27.YouthIntakeLive;

// Local FM27 save, build 27.2.1, save_game_summary schema 31.
// The first two Zstd frames are game_info and memory_pools. Stop before game_db.
// Layout cross-checked against the fmsave structured summary reader.
internal sealed record SaveSummary(DateTime Date,int Club)
{
    internal const string Build="27.2.1+2536568";
    internal bool Unemployed=>Club==-1;
    internal static SaveSummary Load(string path) => Load(path,out _);
    internal static SaveSummary Load(string path,out string identity) {
        const int cap=512*1024;
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        byte[] head=new byte[(int)Math.Min(cap,stream.Length)];
        int read=0;
        while (read<head.Length) {
            int amount=stream.Read(head,read,head.Length-read);
            if (amount==0) throw new EndOfStreamException();
            read+=amount;
        }
        return FromFrames(head,out identity);
    }
    internal static SaveSummary FromFrames(ReadOnlySpan<byte> file) => FromFrames(file,out _);
    static SaveSummary FromFrames(ReadOnlySpan<byte> file,out string identity) {
        identity="";
        if (file.Length<30 || !file.StartsWith(new byte[]{2,1,102,109,102,46,8,0,0}))
            throw new InvalidDataException("FM27 container");
        using var decoder=new Decompressor();
        decoder.SetParameter(ZstdSharp.Unsafe.ZSTD_dParameter.ZSTD_d_windowLogMax,23);
        var buffer=new byte[512*1024];
        var remaining=file[26..];
        for(int i=0;i<3;i++) {
            if (remaining.Length<5 || BinaryPrimitives.ReadUInt32LittleEndian(remaining)!=0xfd2fb528 ||
                (remaining[4]&4)==0) throw new InvalidDataException($"Frame {i} missing or unchecked");
            int consumed=FrameLength(remaining);
            int written=decoder.Unwrap(remaining[..consumed],buffer.AsSpan());
            if (written<8) throw new InvalidDataException("Short frame");
            // Same career across the three rotating filenames, including a new season.
            // Only a second consistency check. Never a substitute for matching the live job.
            if (i==0 && written>=54)
                identity=Convert.ToHexString(buffer,36,4)+Convert.ToHexString(buffer,50,4);
            if (i==2) return Decode(buffer.AsSpan(0,written));
            remaining=remaining[consumed..];
        }
        throw new InvalidDataException("Missing summary");
    }
    // The stream decoder joins consecutive frames. Limit input to one at a time.
    static unsafe int FrameLength(ReadOnlySpan<byte> data) {
        fixed (byte* start=data) {
            nuint n=ZstdSharp.Unsafe.Methods.ZSTD_findFrameCompressedSize(start,(nuint)data.Length);
            if (n<5 || n>(nuint)data.Length) throw new InvalidDataException("Truncated frame");
            return (int)n;
        }
    }
    internal static SaveSummary Decode(ReadOnlySpan<byte> bytes) {
        if (!bytes.StartsWith(new byte[]{3,1,116,97,100,46,31,0})) throw new InvalidDataException("Summary schema");
        bytes=bytes[8..];
        StringBytes(ref bytes,65536);
        if (!StringBytes(ref bytes,32).SequenceEqual(Encoding.ASCII.GetBytes(Build)))
            throw new InvalidDataException("Unexpected FM version");
        int divisions=Number(ref bytes);
        if (divisions is <0 or >4096) throw new InvalidDataException("Division count");
        for (int n=0;n<divisions;n++) StringBytes(ref bytes,1024);
        if (bytes.Length<8 || bytes[7]!=1) throw new InvalidDataException("Need one manager");
        bytes=bytes[8..];
        if (StringBytes(ref bytes,1024).IsEmpty) throw new InvalidDataException("No manager");
        bool empty=StringBytes(ref bytes,1024).IsEmpty;
        int club=Number(ref bytes);
        if (empty ? club!=-1 : club<=0) throw new InvalidDataException("Ambiguous club");
        int packed=Number(ref bytes);
        int year=packed>>16, day=packed&511;
        if (year<2026 || year>2400 || day<1 || day>(DateTime.IsLeapYear(year)?366:365))
            throw new InvalidDataException("Invalid match date");
        return new SaveSummary(new DateTime(year,1,1).AddDays(day-1),club);
    }
    static int Number(ref ReadOnlySpan<byte> data) {
        if (data.Length<4) throw new InvalidDataException("Short summary");
        int result=BinaryPrimitives.ReadInt32LittleEndian(data);
        data=data[4..];
        return result;
    }
    static ReadOnlySpan<byte> StringBytes(ref ReadOnlySpan<byte> data,int cap) {
        int n=Number(ref data);
        if (n<0 || n>cap || n>data.Length) throw new InvalidDataException("Summary field size");
        var result=data[..n];
        data=data[n..];
        return result;
    }
}
