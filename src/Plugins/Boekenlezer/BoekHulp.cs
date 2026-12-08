using System.Text.RegularExpressions;

namespace NZBstreamer.Plugins.Boekenlezer;

public static class BoekHulp
{
    public static string? AfbeeldingMime(ReadOnlySpan<byte> b)=>b.Length>=3&&b[0]==0xFF&&b[1]==0xD8&&b[2]==0xFF?"image/jpeg":b.Length>=8&&b[..8].SequenceEqual(new byte[]{0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A})?"image/png":b.Length>=12&&b[..4].SequenceEqual("RIFF"u8)&&b[8..12].SequenceEqual("WEBP"u8)?"image/webp":null;
    public static IReadOnlyList<string> SorteerPaginaNamen(IEnumerable<string> namen)=>namen.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,NatuurlijkeVergelijker.Instance).ToArray();
    private sealed class NatuurlijkeVergelijker:IComparer<string>{public static readonly NatuurlijkeVergelijker Instance=new();public int Compare(string? x,string? y){var a=Regex.Split(x??"",@"(\d+)");var b=Regex.Split(y??"",@"(\d+)");for(var i=0;i<Math.Min(a.Length,b.Length);i++){var c=long.TryParse(a[i],out var na)&&long.TryParse(b[i],out var nb)?na.CompareTo(nb):StringComparer.OrdinalIgnoreCase.Compare(a[i],b[i]);if(c!=0)return c;}return a.Length.CompareTo(b.Length);}}
}
