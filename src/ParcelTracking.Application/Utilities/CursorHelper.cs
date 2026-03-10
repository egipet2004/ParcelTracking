using System.Globalization;
using System.Text;

namespace ParcelTracking.Application.Utilities;

public static class CursorHelper
{
    public static string Encode(string sortField, string sortValue, int id)
    {
        var raw = $"{sortField}|{sortValue}|{id}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    public static bool TryDecode(string cursor, out string sortField, out string sortValue, out int id)
    {
        sortField = "";
        sortValue = "";
        id = 0;

        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var parts = raw.Split('|', 3);
            if (parts.Length != 3)
                return false;

            sortField = parts[0];
            sortValue = parts[1];
            id = int.Parse(parts[2]);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string ToRoundtrip(DateTimeOffset dt) =>
        dt.ToString("O", CultureInfo.InvariantCulture);

    public static bool TryParseRoundtrip(string s, out DateTimeOffset dt) =>
        DateTimeOffset.TryParse(
            s,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out dt);
}