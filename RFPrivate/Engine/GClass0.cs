using System;
using System.Text;

// Local profile codec only. No account service, network endpoint, device fingerprint, or remote auth.
public static class GClass0
{
    public static string smethod_4(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
    public static string smethod_5(string value)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(value ?? string.Empty)); }
        catch { return string.Empty; }
    }
}
