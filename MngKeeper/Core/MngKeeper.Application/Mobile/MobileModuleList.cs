using MngKeeper.Application.Interfaces;

namespace MngKeeper.Application.Mobile;

public static class MobileModuleList
{
    public static IReadOnlyList<MobileModule> For(TokenClaims claims)
    {
        var modules = new List<MobileModule>();
        if (string.Equals(claims.DomainName, "abt", StringComparison.OrdinalIgnoreCase)
            && claims.Groups.Any(group => group == "Abt Calisan"))
        {
            modules.Add(new MobileModule("pdks", "PDKS"));
        }
        return modules;
    }
}

public sealed record MobileModule(string Key, string Title);
