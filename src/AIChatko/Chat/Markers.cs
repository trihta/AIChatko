using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace AIChatko.Chat;

/// <summary>Position markers: encrypted, and usable only by the AI they were made for.</summary>
public sealed class Markers(IDataProtectionProvider protection)
{
    public string Create(long participantId, long seq) =>
        Protector(participantId).Protect(seq.ToString(CultureInfo.InvariantCulture));

    public long Read(long participantId, string marker)
    {
        try
        {
            return long.Parse(Protector(participantId).Unprotect(marker), CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            throw new ChatException("marker_invalid");
        }
    }

    private IDataProtector Protector(long participantId) =>
        protection.CreateProtector("AIChatko.Marker", participantId.ToString(CultureInfo.InvariantCulture));
}
