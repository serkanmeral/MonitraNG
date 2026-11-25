namespace MngOperations.Application.Approvals;

public sealed record OrgSeatRef(
    string Id,
    string? ParentId,
    string? OccupantId,
    IReadOnlyList<string>? StaffIds = null);

/// <summary>
/// Mevki karar anında çözülür. Boş koltuk üste çıkar. Döngü ve kopuk zincir oturan döndürmez.
/// </summary>
public static class OrgSeatApprover
{
    public const int MaxDepth = 64;

    public static string? ResolveOccupant(IEnumerable<OrgSeatRef>? seats, string? mevkiId)
    {
        if (string.IsNullOrWhiteSpace(mevkiId) || seats == null)
            return null;

        var byId = new Dictionary<string, OrgSeatRef>(StringComparer.Ordinal);
        foreach (var seat in seats)
        {
            if (seat == null || string.IsNullOrWhiteSpace(seat.Id))
                continue;
            byId[seat.Id.Trim()] = seat;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cursor = mevkiId.Trim();
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            if (!seen.Add(cursor))
                return null;
            if (!byId.TryGetValue(cursor, out var seat))
                return null;
            if (!string.IsNullOrWhiteSpace(seat.OccupantId))
                return seat.OccupantId.Trim();
            if (string.IsNullOrWhiteSpace(seat.ParentId))
                return null;
            cursor = seat.ParentId.Trim();
        }

        return null;
    }

    /// <summary>
    /// Çalışanın yönetici koltuğu kendi kutusudur. Oturanın yönetici koltuğu üst kutudur.
    /// Kök oturanının üstü yoktur. Kişi şemada yoksa koltuk yoktur.
    /// Boş koltuğun üste yürümesi karar anında <see cref="ResolveOccupant"/> ile yapılır.
    /// </summary>
    public static string? ResolveManagerSeat(IEnumerable<OrgSeatRef>? seats, string? personId)
    {
        if (string.IsNullOrWhiteSpace(personId) || seats == null)
            return null;

        var person = personId.Trim();
        OrgSeatRef? asStaff = null;
        foreach (var seat in seats)
        {
            if (seat == null || string.IsNullOrWhiteSpace(seat.Id))
                continue;

            if (string.Equals(seat.OccupantId?.Trim(), person, StringComparison.Ordinal))
                return string.IsNullOrWhiteSpace(seat.ParentId) ? null : seat.ParentId.Trim();

            if (asStaff == null && ContainsStaff(seat, person))
                asStaff = seat;
        }

        return asStaff == null ? null : asStaff.Id.Trim();
    }

    /// <summary>Karar anında oturanı bu kişiye düşen koltuklar. Boş koltuk üste yürür.</summary>
    public static IReadOnlyList<string> SeatsResolvingTo(IEnumerable<OrgSeatRef>? seats, string? personId)
    {
        if (string.IsNullOrWhiteSpace(personId) || seats == null)
            return Array.Empty<string>();

        var person = personId.Trim();
        var list = seats.Where(seat => seat != null && !string.IsNullOrWhiteSpace(seat.Id)).ToList();
        var ids = new List<string>();
        foreach (var seat in list)
        {
            var occupant = ResolveOccupant(list, seat.Id);
            if (string.Equals(occupant, person, StringComparison.Ordinal))
                ids.Add(seat.Id.Trim());
        }

        return ids;
    }

    /// <summary>Zinciri boş kalan koltuklar. Yedek grup bu koltuklara bakar.</summary>
    public static IReadOnlyList<string> SeatsWithoutOccupant(IEnumerable<OrgSeatRef>? seats)
    {
        if (seats == null)
            return Array.Empty<string>();

        var list = seats.Where(seat => seat != null && !string.IsNullOrWhiteSpace(seat.Id)).ToList();
        var ids = new List<string>();
        foreach (var seat in list)
        {
            if (string.IsNullOrWhiteSpace(ResolveOccupant(list, seat.Id)))
                ids.Add(seat.Id.Trim());
        }

        return ids;
    }

    /// <summary>
    /// Kişinin kendisi ve şemada altındaki herkes. Çalışan kendi kutusunun altındadır.
    /// Alt kutuların oturanı ve çalışanları da altındadır. Şemada olmayan kişinin altı yoktur.
    /// </summary>
    public static IReadOnlyList<string> SelfAndSubordinates(IEnumerable<OrgSeatRef>? seats, string? personId)
    {
        if (string.IsNullOrWhiteSpace(personId))
            return Array.Empty<string>();

        var person = personId.Trim();
        var people = new HashSet<string>(StringComparer.Ordinal) { person };
        if (seats == null)
            return people.ToList();

        var list = seats.Where(seat => seat != null && !string.IsNullOrWhiteSpace(seat.Id)).ToList();
        var children = new Dictionary<string, List<OrgSeatRef>>(StringComparer.Ordinal);
        foreach (var seat in list)
        {
            if (string.IsNullOrWhiteSpace(seat.ParentId))
                continue;
            if (!children.TryGetValue(seat.ParentId.Trim(), out var kids))
            {
                kids = new List<OrgSeatRef>();
                children[seat.ParentId.Trim()] = kids;
            }
            kids.Add(seat);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var seat in list)
        {
            if (string.Equals(seat.OccupantId?.Trim(), person, StringComparison.Ordinal))
                queue.Enqueue(seat.Id.Trim());
        }

        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id))
                continue;
            var seat = list.First(item => string.Equals(item.Id.Trim(), id, StringComparison.Ordinal));
            if (seat.StaffIds != null)
            {
                foreach (var staffId in seat.StaffIds)
                {
                    if (!string.IsNullOrWhiteSpace(staffId))
                        people.Add(staffId.Trim());
                }
            }

            if (!string.IsNullOrWhiteSpace(seat.OccupantId))
                people.Add(seat.OccupantId.Trim());

            if (!children.TryGetValue(id, out var kids))
                continue;
            foreach (var child in kids)
                queue.Enqueue(child.Id.Trim());
        }

        return people.ToList();
    }

    private static bool ContainsStaff(OrgSeatRef seat, string personId)
    {
        if (seat.StaffIds == null)
            return false;

        foreach (var id in seat.StaffIds)
        {
            if (string.Equals(id?.Trim(), personId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
