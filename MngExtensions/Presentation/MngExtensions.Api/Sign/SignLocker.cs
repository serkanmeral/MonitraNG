using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using MngExtensions.Application.Configuration;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace MngExtensions.Api.Sign;

public sealed class SignLocker
{
    private const string SlipDataset = "zimmet_teslim_fisleri";
    private const string LineDataset = "zimmet_teslim_satirlari";
    private const string AssetDataset = "zimmet_demirbaslar";
    private const string MoveDataset = "zimmet_demirbas_hareketleri";
    private const string PdfName = "tutanak-imzali";
    private static readonly Regex StoredCode = new(@"\b[0-9a-f]{64}\b", RegexOptions.Compiled);
    private static readonly Regex[] VolatilePdf =
    {
        new(@"\/ID\s*\[\s*<[0-9A-Fa-f]+>\s*<[0-9A-Fa-f]+>\s*\]", RegexOptions.Compiled),
        new(@"CreationDate\(D:[0-9]{14}Z'\)", RegexOptions.Compiled),
        new(@"<xmp:(?:CreateDate|ModifyDate|MetadataDate)>[^<]+</xmp:(?:CreateDate|ModifyDate|MetadataDate)>", RegexOptions.Compiled),
        new(@"\/DocChecksum\s*\/[0-9A-Fa-f]+", RegexOptions.Compiled),
    };

    private readonly IHttpClientFactory _http;
    private readonly IOptions<MngExtensionsSettings> _settings;

    public SignLocker(IHttpClientFactory http, IOptions<MngExtensionsSettings> settings)
    {
        _http = http;
        _settings = settings;
        if (GlobalFontSettings.FontResolver is null)
            GlobalFontSettings.FontResolver = new DejaVuFontResolver();
    }

    public async Task<SignPrepared> Prepare(string token, string slipId, string resourceId, CancellationToken cancellationToken, bool allowExistingSignature = false)
    {
        var slip = await ReadObject(token, $"/api/v1/data/{SlipDataset}/{Uri.EscapeDataString(slipId)}?expand=false", cancellationToken);
        if (slip.ValueKind != JsonValueKind.Object) throw new SignFailure("Fiş bulunamadı.");
        if (!string.Equals(Text(slip, "durum"), "teslim_edildi", StringComparison.Ordinal))
            throw new SignFailure("İmza, teslim edilmiş fişte açılır.");

        var slipNo = Text(slip, "no");
        if (string.IsNullOrWhiteSpace(slipNo)) slipNo = slipId;
        var personId = Id(slip, "personelId");
        if (string.IsNullOrWhiteSpace(personId)) throw new SignFailure("Personel seçilmemiş.");

        var tutanakId = await LinkedResource(token, "tutanak", slipId, cancellationToken);
        if (!string.Equals(tutanakId, resourceId, StringComparison.Ordinal))
            throw new SignFailure("Bu fişin tutanağı bulunamadı.");
        if (!allowExistingSignature && !string.IsNullOrWhiteSpace(await LinkedResource(token, "imza", slipId, cancellationToken)))
            throw new SignFailure("Bu fişin tutanağı zaten imzalı.");

        var resource = await ReadObject(token, $"/api/v1/resources/{Uri.EscapeDataString(resourceId)}", cancellationToken);
        var folderId = Text(resource, "parentId");
        if (string.IsNullOrWhiteSpace(folderId)) throw new SignFailure("Tutanak klasörü bulunamadı.");

        var lines = await ReadRows(token, LineDataset, $"fisId:eq:{slipId}", true, cancellationToken);
        if (lines.Count == 0) throw new SignFailure("Fişte satır yok.");
        var numbers = lines.Select(line => Text(AssetOf(line), "demirbasNo")).Where(value => value.Length > 0).Take(8).ToArray();
        var summary = new List<SignLine>
        {
            new() { Label = "Fiş no", Value = slipNo },
            new() { Label = "Tarih", Value = DateText(Text(slip, "tarih")) },
            new() { Label = "Satır", Value = lines.Count.ToString() }
        };
        if (numbers.Length > 0) summary.Add(new SignLine { Label = "Demirbaş", Value = string.Join(", ", numbers) });

        return new SignPrepared(slipNo, personId, folderId, summary);
    }

    public async Task<SignResult> Lock(SignSession session, byte[] personSignature, string clientIp, CancellationToken cancellationToken)
    {
        var token = session.AccessToken;
        var lines = await ReadRows(token, LineDataset, $"fisId:eq:{session.SlipId}", true, cancellationToken);
        var assets = new List<(string Id, string DepoId, string ShelfId)>();
        foreach (var line in lines)
        {
            var assetId = Id(line, "demirbasId");
            if (string.IsNullOrWhiteSpace(assetId)) throw new SignFailure("Satırda demirbaş yok.");
            var asset = AssetOf(line);
            if (asset.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(Text(asset, "durum")))
                asset = await ReadObject(token, $"/api/v1/data/{AssetDataset}/{Uri.EscapeDataString(assetId)}?expand=false", cancellationToken);
            var state = Text(asset, "durum");
            var reference = Text(asset, "zimmetRef");
            if (state == "zimmetli" && reference == session.SlipNo) continue;
            if (state != "kabul_bekliyor" || reference != session.SlipNo)
                throw new SignFailure($"{Text(asset, "demirbasNo")} kabul bekleyen teslim değil.");
            assets.Add((assetId, Id(asset, "depoId"), Id(asset, "lokasyonId")));
        }

        var existing = await LinkedResource(token, "imza", session.SlipId, cancellationToken);
        string pdfId;
        string hash;
        if (!string.IsNullOrWhiteSpace(existing))
        {
            pdfId = existing;
            hash = session.DocumentHash;
        }
        else
        {
            var preview = await GetBytes(token, $"/api/v1/resources/{Uri.EscapeDataString(session.ResourceId)}/export/pdf", cancellationToken);
            if (preview.Length < 100 || preview[0] != (byte)'%') throw new SignFailure("Tutanak PDF'e çevrilemedi.");
            hash = Fingerprint(preview);
            var signed = AppendSignaturePage(preview, session, personSignature, clientIp, hash);
            pdfId = await StorePdf(token, session.FolderId, signed, cancellationToken);
            await LinkPdf(token, pdfId, session.SlipId, cancellationToken);
            await RememberCode(token, pdfId, hash, cancellationToken);
        }

        var when = DateTimeOffset.Now;
        foreach (var asset in assets)
        {
            await Send(token, HttpMethod.Put, $"/api/v1/data/{AssetDataset}/{Uri.EscapeDataString(asset.Id)}", new { durum = "zimmetli" }, cancellationToken);
            await Send(token, HttpMethod.Post, $"/api/v1/data/{MoveDataset}", new
            {
                demirbasId = asset.Id,
                olay = "zimmetlendi",
                tarih = when,
                personelId = session.PersonId,
                depoId = string.IsNullOrWhiteSpace(asset.DepoId) ? null : asset.DepoId,
                lokasyonId = string.IsNullOrWhiteSpace(asset.ShelfId) ? null : asset.ShelfId,
                isRef = session.SlipNo
            }, cancellationToken);
        }

        return new SignResult(pdfId, hash);
    }

    public async Task EnsureRole(string token, string slipId, string role, string personId, CancellationToken cancellationToken)
    {
        if (role is not ("teslim_eden" or "teslim_alan")) throw new SignFailure("İmza tarafı belli değil.");
        var slip = await ReadObject(token, $"/api/v1/data/{SlipDataset}/{Uri.EscapeDataString(slipId)}?expand=false", cancellationToken);
        if (slip.ValueKind != JsonValueKind.Object) throw new SignFailure("Fiş bulunamadı.");
        if (!string.Equals(Text(slip, "durum"), "teslim_edildi", StringComparison.Ordinal))
            throw new SignFailure("İmza, teslim edilmiş fişte açılır.");
        var owner = role == "teslim_eden" ? Id(slip, "teslimEdenId") : Id(slip, "personelId");
        if (string.IsNullOrWhiteSpace(owner) || !string.Equals(owner, personId, StringComparison.Ordinal))
            throw new SignFailure(role == "teslim_eden" ? "Bu fişin teslim edeni siz değilsiniz." : "Bu fiş size teslim edilmemiş.");
        var relation = role == "teslim_eden" ? "imza_eden" : "imza_alan";
        if (!string.IsNullOrWhiteSpace(await LinkedResource(token, relation, slipId, cancellationToken)))
            throw new SignFailure("Bu imza zaten atıldı.");
        if (string.IsNullOrWhiteSpace(await LinkedResource(token, "tutanak", slipId, cancellationToken)))
            throw new SignFailure("Bu fişin tutanağı bulunamadı.");
    }

    public async Task<SignResult> ApplyRole(
        string token,
        string slipId,
        string role,
        string personId,
        string signerName,
        byte[] signature,
        string clientIp,
        CancellationToken cancellationToken)
    {
        if (role is not ("teslim_eden" or "teslim_alan")) throw new SignFailure("İmza tarafı belli değil.");
        var slip = await ReadObject(token, $"/api/v1/data/{SlipDataset}/{Uri.EscapeDataString(slipId)}?expand=false", cancellationToken);
        if (slip.ValueKind != JsonValueKind.Object) throw new SignFailure("Fiş bulunamadı.");
        if (!string.Equals(Text(slip, "durum"), "teslim_edildi", StringComparison.Ordinal))
            throw new SignFailure("İmza, teslim edilmiş fişte açılır.");
        var owner = role == "teslim_eden" ? Id(slip, "teslimEdenId") : Id(slip, "personelId");
        if (string.IsNullOrWhiteSpace(owner) || !string.Equals(owner, personId, StringComparison.Ordinal))
            throw new SignFailure(role == "teslim_eden" ? "Bu fişin teslim edeni siz değilsiniz." : "Bu fiş size teslim edilmemiş.");

        var relation = role == "teslim_eden" ? "imza_eden" : "imza_alan";
        if (!string.IsNullOrWhiteSpace(await LinkedResource(token, relation, slipId, cancellationToken)))
            throw new SignFailure("Bu imza zaten atıldı.");
        var tutanakId = await LinkedResource(token, "tutanak", slipId, cancellationToken);
        if (string.IsNullOrWhiteSpace(tutanakId)) throw new SignFailure("Bu fişin tutanağı bulunamadı.");
        var resource = await ReadObject(token, $"/api/v1/resources/{Uri.EscapeDataString(tutanakId)}", cancellationToken);
        var folderId = Text(resource, "parentId");
        if (string.IsNullOrWhiteSpace(folderId)) throw new SignFailure("Tutanak klasörü bulunamadı.");

        var fileName = role == "teslim_eden" ? "imza-teslim-eden" : "imza-teslim-alan";
        var pngId = await StorePng(token, folderId, fileName, signerName, signature, cancellationToken);
        await LinkResource(token, pngId, slipId, relation, cancellationToken);

        var eden = await SignatureOf(token, slipId, "imza_eden", cancellationToken);
        var alan = await SignatureOf(token, slipId, "imza_alan", cancellationToken);
        var preview = await GetBytes(token, $"/api/v1/resources/{Uri.EscapeDataString(tutanakId)}/export/pdf", cancellationToken);
        if (preview.Length < 100 || preview[0] != (byte)'%') throw new SignFailure("Tutanak PDF'e çevrilemedi.");
        var hash = Fingerprint(preview);
        var signed = AppendRolePage(preview, eden, alan, clientIp, hash);
        var pdfId = await LinkedResource(token, "imza", slipId, cancellationToken);
        if (string.IsNullOrWhiteSpace(pdfId))
        {
            pdfId = await StorePdf(token, folderId, signed, cancellationToken);
            await LinkResource(token, pdfId, slipId, "imza", cancellationToken);
        }
        else
        {
            await ReplacePdf(token, pdfId, signed, cancellationToken);
        }
        await RememberCode(token, pdfId, hash, cancellationToken);

        if (role == "teslim_alan")
            await MarkAccepted(token, slip, slipId, cancellationToken);
        return new SignResult(pdfId, hash);
    }

    private async Task MarkAccepted(string token, JsonElement slip, string slipId, CancellationToken cancellationToken)
    {
        var slipNo = Text(slip, "no");
        if (string.IsNullOrWhiteSpace(slipNo)) slipNo = slipId;
        var personId = Id(slip, "personelId");
        var lines = await ReadRows(token, LineDataset, $"fisId:eq:{slipId}", true, cancellationToken);
        var when = DateTimeOffset.Now;
        foreach (var line in lines)
        {
            var assetId = Id(line, "demirbasId");
            if (string.IsNullOrWhiteSpace(assetId)) throw new SignFailure("Satırda demirbaş yok.");
            var asset = AssetOf(line);
            if (asset.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(Text(asset, "durum")))
                asset = await ReadObject(token, $"/api/v1/data/{AssetDataset}/{Uri.EscapeDataString(assetId)}?expand=false", cancellationToken);
            var state = Text(asset, "durum");
            var reference = Text(asset, "zimmetRef");
            if (state == "zimmetli" && reference == slipNo) continue;
            if (state != "kabul_bekliyor" || reference != slipNo)
                throw new SignFailure($"{Text(asset, "demirbasNo")} kabul bekleyen teslim değil.");
            await Send(token, HttpMethod.Put, $"/api/v1/data/{AssetDataset}/{Uri.EscapeDataString(assetId)}", new { durum = "zimmetli" }, cancellationToken);
            await Send(token, HttpMethod.Post, $"/api/v1/data/{MoveDataset}", new
            {
                demirbasId = assetId,
                olay = "zimmetlendi",
                tarih = when,
                personelId = personId,
                depoId = string.IsNullOrWhiteSpace(Id(asset, "depoId")) ? null : Id(asset, "depoId"),
                lokasyonId = string.IsNullOrWhiteSpace(Id(asset, "lokasyonId")) ? null : Id(asset, "lokasyonId"),
                isRef = slipNo
            }, cancellationToken);
        }
    }

    private async Task<(string Name, byte[] Png, string SignedAt)> SignatureOf(string token, string slipId, string relation, CancellationToken cancellationToken)
    {
        var resourceId = await LinkedResource(token, relation, slipId, cancellationToken);
        if (string.IsNullOrWhiteSpace(resourceId)) return ("", Array.Empty<byte>(), "");
        var resource = await ReadObject(token, $"/api/v1/resources/{Uri.EscapeDataString(resourceId)}", cancellationToken);
        var name = Text(resource, "description");
        if (string.IsNullOrWhiteSpace(name)) name = Text(resource, "name");
        var bytes = await GetBytes(token, $"/api/v1/resources/{Uri.EscapeDataString(resourceId)}/download", cancellationToken);
        return (name, bytes, SignedAtText(Text(resource, "createdAt")));
    }

    private static byte[] AppendRolePage(byte[] preview, (string Name, byte[] Png, string SignedAt) giver, (string Name, byte[] Png, string SignedAt) receiver, string clientIp, string hash)
    {
        using var input = new MemoryStream(preview);
        using var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify);
        var page = document.AddPage();
        page.Width = XUnit.FromPoint(595);
        page.Height = XUnit.FromPoint(842);
        using var gfx = XGraphics.FromPdfPage(page);
        var title = new XFont("DejaVu Sans", 16, XFontStyleEx.Bold);
        var body = new XFont("DejaVu Sans", 11, XFontStyleEx.Regular);
        var small = new XFont("DejaVu Sans", 9, XFontStyleEx.Regular);
        double y = 48;
        gfx.DrawString("İmza kaydı", title, XBrushes.Black, new XRect(48, y, 500, 24), XStringFormats.TopLeft);
        y += 36;
        gfx.DrawString("Önceki sayfalar bu fişin zimmet tutanağıdır.", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
        y += 40;
        DrawParty(gfx, body, small, 48, y, "Teslim eden", giver.Name, giver.Png, giver.SignedAt);
        DrawParty(gfx, body, small, 320, y, "Teslim alan", receiver.Name, receiver.Png, receiver.SignedAt);
        y += 170;
        gfx.DrawString($"Adres: {clientIp}", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
        y += 28;
        gfx.DrawString("İmzasız tutanağın doğrulama kodu", small, XBrushes.Black, new XRect(48, y, 500, 14), XStringFormats.TopLeft);
        y += 14;
        gfx.DrawString(hash, small, XBrushes.Black, new XRect(48, y, 500, 14), XStringFormats.TopLeft);
        document.Info.Keywords = hash;
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }

    private static void DrawParty(XGraphics gfx, XFont body, XFont small, double x, double y, string role, string name, byte[] png, string signedAt)
    {
        gfx.DrawString(role, body, XBrushes.Black, new XRect(x, y, 220, 16), XStringFormats.TopLeft);
        if (png is { Length: > 24 })
        {
            using var stream = new MemoryStream(png);
            using var image = XImage.FromStream(stream);
            gfx.DrawImage(image, x, y + 20, 200, 70);
            gfx.DrawString(name, small, XBrushes.Black, new XRect(x, y + 96, 220, 14), XStringFormats.TopLeft);
            if (!string.IsNullOrWhiteSpace(signedAt))
                gfx.DrawString(signedAt, small, XBrushes.Black, new XRect(x, y + 112, 220, 14), XStringFormats.TopLeft);
            return;
        }
        gfx.DrawString(string.IsNullOrWhiteSpace(name) ? "Bekleniyor" : name, body, XBrushes.Black, new XRect(x, y + 24, 220, 16), XStringFormats.TopLeft);
    }

    private static string SignedAtText(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || !DateTimeOffset.TryParse(raw, out var date)) return "";
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
            return TimeZoneInfo.ConvertTime(date, zone).ToString("dd.MM.yyyy HH:mm");
        }
        catch (TimeZoneNotFoundException)
        {
            return date.ToOffset(TimeSpan.FromHours(3)).ToString("dd.MM.yyyy HH:mm");
        }
    }

    private async Task<string> StorePng(string token, string folderId, string fileName, string signerName, byte[] png, CancellationToken cancellationToken)
    {
        var payload = new
        {
            parentId = folderId,
            name = fileName,
            description = signerName,
            originalFileName = fileName + ".png",
            content = Convert.ToBase64String(png),
            mimeType = "image/png",
            extension = "png",
            size = png.Length
        };
        JsonElement created;
        try
        {
            created = await Send(token, HttpMethod.Post, "/api/v1/resources/file", payload, cancellationToken);
        }
        catch (SignFailure)
        {
            created = default;
        }
        var id = FindId(created);
        if (!string.IsNullOrWhiteSpace(id)) return id;
        var children = await ReadObject(token, $"/api/v1/resources/children?parentId={Uri.EscapeDataString(folderId)}&limit=200", cancellationToken);
        var existing = FindNamedFile(children, fileName);
        if (string.IsNullOrWhiteSpace(existing)) throw new SignFailure("İmza kaydedilemedi.");
        await Send(token, HttpMethod.Put, $"/api/v1/resources/{Uri.EscapeDataString(existing)}/file-content", new
        {
            content = Convert.ToBase64String(png),
            originalFileName = fileName + ".png",
            mimeType = "image/png",
            extension = "png",
            changeNote = "İmza yenilendi"
        }, cancellationToken);
        return existing;
    }

    private async Task ReplacePdf(string token, string resourceId, byte[] pdf, CancellationToken cancellationToken)
    {
        await Send(token, HttpMethod.Put, $"/api/v1/resources/{Uri.EscapeDataString(resourceId)}/file-content", new
        {
            content = Convert.ToBase64String(pdf),
            originalFileName = PdfName + ".pdf",
            mimeType = "application/pdf",
            extension = "pdf",
            changeNote = "İmza tamamlandı"
        }, cancellationToken);
    }

    private static byte[] AppendSignaturePage(byte[] preview, SignSession session, byte[] personSignature, string clientIp, string hash)
    {
        using var input = new MemoryStream(preview);
        using var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify);
        var page = document.AddPage();
        page.Width = XUnit.FromPoint(595);
        page.Height = XUnit.FromPoint(842);
        using var gfx = XGraphics.FromPdfPage(page);
        var title = new XFont("DejaVu Sans", 16, XFontStyleEx.Bold);
        var body = new XFont("DejaVu Sans", 11, XFontStyleEx.Regular);
        var small = new XFont("DejaVu Sans", 9, XFontStyleEx.Regular);
        double y = 48;
        gfx.DrawString("İmza kaydı", title, XBrushes.Black, new XRect(48, y, 500, 24), XStringFormats.TopLeft);
        y += 36;
        gfx.DrawString("Önceki sayfalar bu fişin zimmet tutanağıdır.", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
        y += 28;
        foreach (var line in session.Lines)
        {
            gfx.DrawString($"{line.Label}: {line.Value}", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
            y += 20;
        }
        y += 12;
        DrawName(gfx, body, 48, y, "Teslim eden", session.OfficerName);
        DrawSign(gfx, body, small, 320, y, "Teslim alan", session.PersonName, personSignature);
        y += 150;
        var clock = IstanbulNow().ToString("dd.MM.yyyy HH:mm");
        gfx.DrawString($"Zaman: {clock}", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
        y += 18;
        gfx.DrawString($"Adres: {clientIp}", body, XBrushes.Black, new XRect(48, y, 500, 18), XStringFormats.TopLeft);
        y += 28;
        gfx.DrawString("İmzasız tutanağın doğrulama kodu", small, XBrushes.Black, new XRect(48, y, 500, 14), XStringFormats.TopLeft);
        y += 14;
        gfx.DrawString(hash, small, XBrushes.Black, new XRect(48, y, 500, 14), XStringFormats.TopLeft);
        document.Info.Keywords = hash;
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }

    public async Task<SignCheck> Check(string token, string slipId, CancellationToken cancellationToken)
    {
        var tutanakId = await LinkedResource(token, "tutanak", slipId, cancellationToken);
        if (string.IsNullOrWhiteSpace(tutanakId)) throw new SignFailure("Bu fişin tutanağı bulunamadı.");
        var pdfId = await LinkedResource(token, "imza", slipId, cancellationToken);
        if (string.IsNullOrWhiteSpace(pdfId)) throw new SignFailure("Bu fişin imzası bulunamadı.");

        var recorded = await RecordedCode(token, pdfId, cancellationToken);
        if (string.IsNullOrWhiteSpace(recorded))
            return new SignCheck("unrecorded", "Bu imzada yeniden kontrol edilebilen bir doğrulama kodu yok.", "");

        var preview = await GetBytes(token, $"/api/v1/resources/{Uri.EscapeDataString(tutanakId)}/export/pdf", cancellationToken);
        if (preview.Length < 100 || preview[0] != (byte)'%') throw new SignFailure("Tutanak PDF'e çevrilemedi.");
        var current = Fingerprint(preview);
        if (string.Equals(current, recorded, StringComparison.OrdinalIgnoreCase))
            return new SignCheck("valid", "Tutanak, imza sırasında kaydedilen doğrulama koduyla aynı.", recorded);
        return new SignCheck("changed", "Tutanak imzadan sonra değişmiş. Doğrulama kodu tutmuyor.", recorded);
    }

    private async Task RememberCode(string token, string pdfId, string hash, CancellationToken cancellationToken)
    {
        try
        {
            await Send(token, HttpMethod.Patch, $"/api/v1/resources/{Uri.EscapeDataString(pdfId)}/metadata", new { description = hash }, cancellationToken);
        }
        catch (SignFailure)
        {
        }
    }

    private async Task<string> RecordedCode(string token, string pdfId, CancellationToken cancellationToken)
    {
        var signed = await GetBytes(token, $"/api/v1/resources/{Uri.EscapeDataString(pdfId)}/download", cancellationToken, "İmzalı tutanak okunamadı.");
        var fromPdf = ExactCode(KeywordsOf(signed));
        if (fromPdf.Length > 0) return fromPdf;
        var resource = await ReadObject(token, $"/api/v1/resources/{Uri.EscapeDataString(pdfId)}", cancellationToken);
        return ExactCode(Text(resource, "description"));
    }

    private static string ExactCode(string raw)
    {
        var text = (raw ?? "").Trim().ToLowerInvariant();
        return text.Length == 64 && StoredCode.IsMatch(text) ? text : "";
    }

    private static string KeywordsOf(byte[] pdf)
    {
        try
        {
            using var input = new MemoryStream(pdf);
            using var document = PdfReader.Open(input, PdfDocumentOpenMode.Import);
            return document.Info.Keywords ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static string Fingerprint(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        foreach (var pattern in VolatilePdf)
            text = pattern.Replace(text, "");
        return Convert.ToHexString(SHA256.HashData(Encoding.Latin1.GetBytes(text))).ToLowerInvariant();
    }

    private static void DrawName(XGraphics gfx, XFont body, double x, double y, string role, string name)
    {
        gfx.DrawString(role, body, XBrushes.Black, new XRect(x, y, 220, 16), XStringFormats.TopLeft);
        gfx.DrawString(name, body, XBrushes.Black, new XRect(x, y + 24, 220, 16), XStringFormats.TopLeft);
    }

    private static void DrawSign(XGraphics gfx, XFont body, XFont small, double x, double y, string role, string name, byte[] png)
    {
        gfx.DrawString(role, body, XBrushes.Black, new XRect(x, y, 220, 16), XStringFormats.TopLeft);
        using var stream = new MemoryStream(png);
        using var image = XImage.FromStream(stream);
        gfx.DrawImage(image, x, y + 20, 200, 70);
        gfx.DrawString(name, small, XBrushes.Black, new XRect(x, y + 96, 220, 16), XStringFormats.TopLeft);
    }

    private async Task<string> StorePdf(string token, string folderId, byte[] pdf, CancellationToken cancellationToken)
    {
        var payload = new
        {
            parentId = folderId,
            name = PdfName,
            originalFileName = PdfName + ".pdf",
            content = Convert.ToBase64String(pdf),
            mimeType = "application/pdf",
            extension = "pdf",
            size = pdf.Length
        };
        JsonElement created;
        try
        {
            created = await Send(token, HttpMethod.Post, "/api/v1/resources/file", payload, cancellationToken);
        }
        catch (SignFailure)
        {
            created = default;
        }
        var id = FindId(created);
        if (!string.IsNullOrWhiteSpace(id)) return id;

        var children = await ReadObject(token, $"/api/v1/resources/children?parentId={Uri.EscapeDataString(folderId)}&limit=200", cancellationToken);
        var existing = FindNamedFile(children, PdfName);
        if (string.IsNullOrWhiteSpace(existing)) throw new SignFailure("İmzalı tutanak kaydedilemedi.");
        await Send(token, HttpMethod.Put, $"/api/v1/resources/{Uri.EscapeDataString(existing)}/file-content", new
        {
            content = Convert.ToBase64String(pdf),
            originalFileName = PdfName + ".pdf",
            mimeType = "application/pdf",
            extension = "pdf",
            changeNote = "İmza yenilendi"
        }, cancellationToken);
        return existing;
    }

    private Task LinkPdf(string token, string resourceId, string slipId, CancellationToken cancellationToken)
    {
        return LinkResource(token, resourceId, slipId, "imza", cancellationToken);
    }

    private async Task LinkResource(string token, string resourceId, string slipId, string relation, CancellationToken cancellationToken)
    {
        var data = _settings.Value.DataGateway;
        var path = $"/api/{data.ApiVersion}/data/dm_resource_links";
        await SendRaw(token, data.BaseUrl, HttpMethod.Post, path, new
        {
            resourceId,
            targetModule = "dataGateway",
            targetType = "datasetRow",
            targetId = slipId,
            datasetName = SlipDataset,
            relationType = relation
        }, cancellationToken, false);
    }

    private async Task<string> LinkedResource(string token, string relation, string slipId, CancellationToken cancellationToken)
    {
        var filter = $"relationType:eq:{relation},datasetName:eq:{SlipDataset},targetId:eq:{slipId}";
        var rows = await ReadRows(token, "dm_resource_links", filter, false, cancellationToken);
        foreach (var row in rows)
        {
            var id = Text(row, "resourceId");
            if (!string.IsNullOrWhiteSpace(id)) return id;
        }
        return "";
    }

    private async Task<List<JsonElement>> ReadRows(string token, string dataset, string filter, bool expand, CancellationToken cancellationToken)
    {
        var data = _settings.Value.DataGateway;
        var path = $"/api/{data.ApiVersion}/data/{dataset}?limit=200&expand={(expand ? "true" : "false")}&filter={Uri.EscapeDataString(filter)}";
        var root = await ReadRoot(token, data.BaseUrl, path, cancellationToken);
        return Elements(root);
    }

    private async Task<JsonElement> ReadObject(string token, string path, CancellationToken cancellationToken)
    {
        var root = path.StartsWith("/api/v1/resources", StringComparison.Ordinal)
            ? await ReadRoot(token, _settings.Value.Document.BaseUrl, path, cancellationToken)
            : await ReadRoot(token, _settings.Value.DataGateway.BaseUrl, DataPath(path), cancellationToken);
        if (IsRecord(root)) return root;
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object) return item.Clone();
            }
        }
        if (root.ValueKind == JsonValueKind.Object && (root.TryGetProperty("data", out var data) || root.TryGetProperty("Data", out data)))
        {
            if (data.ValueKind == JsonValueKind.Object) return data.Clone();
            if (data.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in data.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object) return item.Clone();
                }
            }
        }
        return root;
    }

    private static bool IsRecord(JsonElement element)
    {
        return element.ValueKind == JsonValueKind.Object
            && (element.TryGetProperty("__dataId", out _)
                || element.TryGetProperty("id", out _)
                || element.TryGetProperty("Id", out _)
                || element.TryGetProperty("durum", out _));
    }

    private string DataPath(string path)
    {
        var version = _settings.Value.DataGateway.ApiVersion;
        return path.Replace("/api/v1/", $"/api/{version}/", StringComparison.Ordinal);
    }

    private async Task<byte[]> GetBytes(string token, string path, CancellationToken cancellationToken, string failure = "Tutanak PDF'e çevrilemedi.")
    {
        var client = _http.CreateClient("SignLock");
        using var request = new HttpRequestMessage(HttpMethod.Get, _settings.Value.Document.BaseUrl.TrimEnd('/') + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new SignFailure(failure);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<JsonElement> Send(string token, HttpMethod method, string path, object body, CancellationToken cancellationToken, bool allowConflict = false)
    {
        var documentPath = path.StartsWith("/api/v1/resources", StringComparison.Ordinal);
        var root = documentPath ? _settings.Value.Document.BaseUrl : _settings.Value.DataGateway.BaseUrl;
        var full = documentPath ? path : DataPath(path);
        return await SendRaw(token, root, method, full, body, cancellationToken, allowConflict);
    }

    private async Task<JsonElement> SendRaw(string token, string root, HttpMethod method, string path, object body, CancellationToken cancellationToken, bool allowConflict)
    {
        var client = _http.CreateClient("SignLock");
        using var request = new HttpRequestMessage(method, root.TrimEnd('/') + path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (allowConflict && response.StatusCode == System.Net.HttpStatusCode.Conflict)
            return default;
        if (!response.IsSuccessStatusCode) throw new SignFailure(await FailureText(response, cancellationToken));
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text)) return default;
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private async Task<JsonElement> ReadRoot(string token, string root, string path, CancellationToken cancellationToken)
    {
        var client = _http.CreateClient("SignLock");
        using var request = new HttpRequestMessage(HttpMethod.Get, root.TrimEnd('/') + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new SignFailure(await FailureText(response, cancellationToken));
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.Clone();
    }

    private static async Task<string> FailureText(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (text.Contains("TEMPLATE", StringComparison.OrdinalIgnoreCase) || response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
            return "Tutanak PDF'e çevrilemedi.";
        return "İmza kaydedilemedi.";
    }

    private static List<JsonElement> Elements(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array) return root.EnumerateArray().Select(item => item.Clone()).ToList();
        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var name in new[] { "data", "Data", "items", "Items" })
            {
                if (root.TryGetProperty(name, out var nested) && nested.ValueKind == JsonValueKind.Array)
                    return nested.EnumerateArray().Select(item => item.Clone()).ToList();
            }
        }
        return new List<JsonElement>();
    }

    private static JsonElement AssetOf(JsonElement line)
    {
        if (line.TryGetProperty("demirbasId", out var value) && value.ValueKind == JsonValueKind.Object) return value;
        if (line.TryGetProperty("DemirbasId", out var pascal) && pascal.ValueKind == JsonValueKind.Object) return pascal;
        return default;
    }

    private static string FindNamedFile(JsonElement root, string name)
    {
        foreach (var item in Elements(root))
        {
            if (!string.Equals(Text(item, "name"), name, StringComparison.OrdinalIgnoreCase)) continue;
            var id = Text(item, "id");
            if (string.IsNullOrWhiteSpace(id)) id = Text(item, "__dataId");
            if (!string.IsNullOrWhiteSpace(id)) return id;
        }
        return "";
    }

    private static string FindId(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return "";
        foreach (var name in new[] { "id", "Id" })
        {
            if (element.TryGetProperty(name, out var id) && id.ValueKind == JsonValueKind.String)
                return id.GetString() ?? "";
        }
        if (element.TryGetProperty("data", out var data)) return FindId(data);
        if (element.TryGetProperty("Data", out var dataPascal)) return FindId(dataPascal);
        return "";
    }

    private static string Text(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return "";
        if (!element.TryGetProperty(name, out var value))
        {
            var pascal = char.ToUpperInvariant(name[0]) + name[1..];
            if (!element.TryGetProperty(pascal, out value)) return "";
        }
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()?.Trim() ?? "",
            JsonValueKind.Number => value.ToString(),
            _ => ""
        };
    }

    private static string Id(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            if (element.ValueKind != JsonValueKind.Object) return "";
            var pascal = char.ToUpperInvariant(name[0]) + name[1..];
            if (!element.TryGetProperty(pascal, out value)) return "";
        }
        if (value.ValueKind == JsonValueKind.String || value.ValueKind == JsonValueKind.Number) return value.ToString().Trim();
        if (value.ValueKind == JsonValueKind.Object)
        {
            var id = Text(value, "__dataId");
            if (string.IsNullOrWhiteSpace(id)) id = Text(value, "dataId");
            if (string.IsNullOrWhiteSpace(id)) id = Text(value, "id");
            return id;
        }
        return "";
    }

    private static string DateText(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        return DateTimeOffset.TryParse(raw, out var date) ? date.ToLocalTime().ToString("dd.MM.yyyy") : raw;
    }

    private static DateTimeOffset IstanbulNow()
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
            return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        }
        catch (TimeZoneNotFoundException)
        {
            return DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3));
        }
    }
}

public sealed record SignPrepared(string SlipNo, string PersonId, string FolderId, IReadOnlyList<SignLine> Lines);

public sealed record SignResult(string PdfResourceId, string DocumentHash);

public sealed record SignCheck(string Status, string Message, string Code);

public sealed class SignFailure : Exception
{
    public SignFailure(string message) : base(message) { }
}
