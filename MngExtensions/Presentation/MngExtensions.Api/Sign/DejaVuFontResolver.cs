using PdfSharp.Fonts;

namespace MngExtensions.Api.Sign;

public sealed class DejaVuFontResolver : IFontResolver
{
    public string DefaultFontName => "DejaVu Sans";

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var face = isBold ? "DejaVuSans-Bold.ttf" : "DejaVuSans.ttf";
        return new FontResolverInfo(face);
    }

    public byte[]? GetFont(string faceName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fonts", faceName);
        if (!File.Exists(path)) path = Path.Combine(AppContext.BaseDirectory, "Fonts", "DejaVuSans.ttf");
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }
}
