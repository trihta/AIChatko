using Microsoft.AspNetCore.DataProtection;

namespace AIChatko.Tests;

/// <summary>Real protection that calls a hook first. Creating a marker is the last step of a read.</summary>
public sealed class HookedProtection(IDataProtectionProvider inner, Action beforeProtect) : IDataProtector
{
    public IDataProtector CreateProtector(string purpose) => new HookedProtection(inner.CreateProtector(purpose), beforeProtect);
    public byte[] Unprotect(byte[] data) => ((IDataProtector)inner).Unprotect(data);
    public byte[] Protect(byte[] data)
    {
        beforeProtect();
        return ((IDataProtector)inner).Protect(data);
    }
}
