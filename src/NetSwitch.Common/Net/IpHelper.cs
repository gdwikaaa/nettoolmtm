using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace NetSwitch.Common.Net;

/// <summary>
/// IPv4 helpers. An address is handled as a 32-bit number (uint), which makes
/// subnet math simple: network = ip AND mask, broadcast = ip OR (NOT mask).
/// </summary>
public static class IpHelper
{
    // RFC 1123 hostname: labels of letters/digits/hyphens, not starting/ending with '-'.
    private static readonly Regex HostnameRegex = new(
        @"^(?=.{1,253}$)[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Strict dotted IPv4 parser: exactly 4 parts, 0-255, no leading zeros, no spaces.
    /// (IPAddress.TryParse is too lenient: it accepts "10.1" or "1".)
    /// </summary>
    public static bool TryParseIPv4(string? text, out uint address)
    {
        address = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        string[] parts = text.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        uint result = 0;
        foreach (string part in parts)
        {
            if (part.Length is 0 or > 3 || (part.Length > 1 && part[0] == '0') || !part.All(char.IsAsciiDigit))
            {
                return false;
            }

            int value = int.Parse(part, CultureInfo.InvariantCulture);
            if (value > 255)
            {
                return false;
            }

            result = (result << 8) | (uint)value;
        }

        address = result;
        return true;
    }

    public static bool IsValidIPv4(string? text) => TryParseIPv4(text, out _);

    public static string ToIPv4String(uint address) =>
        $"{address >> 24}.{(address >> 16) & 0xFF}.{(address >> 8) & 0xFF}.{address & 0xFF}";

    /// <summary>24 → 0xFFFFFF00.</summary>
    public static uint PrefixToMaskValue(int prefixLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(prefixLength, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(prefixLength, 32);

        // Shifting a uint by 32 does nothing in C#, so /0 needs its own case.
        return prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);
    }

    /// <summary>24 → "255.255.255.0".</summary>
    public static string PrefixToMask(int prefixLength) => ToIPv4String(PrefixToMaskValue(prefixLength));

    /// <summary>"255.255.255.0" → 24. False for non-contiguous masks like "255.0.255.0".</summary>
    public static bool TryMaskToPrefix(string? mask, out int prefixLength)
    {
        prefixLength = 0;
        if (!TryParseIPv4(mask, out uint value))
        {
            return false;
        }

        // A valid mask is 1-bits followed by 0-bits, so its inverse is 0-bits followed by 1-bits (2^n - 1).
        uint inverted = ~value;
        if ((inverted & (inverted + 1)) != 0)
        {
            return false;
        }

        prefixLength = BitOperations.PopCount(value);
        return true;
    }

    public static uint NetworkAddress(uint address, int prefixLength) => address & PrefixToMaskValue(prefixLength);

    public static uint BroadcastAddress(uint address, int prefixLength) => address | ~PrefixToMaskValue(prefixLength);

    public static bool IsSameSubnet(uint a, uint b, int prefixLength) =>
        NetworkAddress(a, prefixLength) == NetworkAddress(b, prefixLength);

    public static bool IsSameSubnet(string a, string b, int prefixLength) =>
        TryParseIPv4(a, out uint x) && TryParseIPv4(b, out uint y) && IsSameSubnet(x, y, prefixLength);

    /// <summary>
    /// True if the address is the network or broadcast address of its subnet.
    /// /31 and /32 have no network/broadcast address, so always false there.
    /// </summary>
    public static bool IsNetworkOrBroadcast(uint address, int prefixLength) =>
        prefixLength <= 30
        && (address == NetworkAddress(address, prefixLength) || address == BroadcastAddress(address, prefixLength));

    /// <summary>False for 0.x.x.x, loopback 127.x.x.x, and multicast/reserved 224.0.0.0 and up.</summary>
    public static bool IsUsableHost(uint address)
    {
        uint firstOctet = address >> 24;
        return firstOctet != 0 && firstOctet != 127 && firstOctet < 224;
    }

    /// <summary>Valid IPv4 address or hostname (e.g. "10.44.77.200", "router.local").</summary>
    public static bool IsValidHost(string? host)
    {
        if (string.IsNullOrEmpty(host))
        {
            return false;
        }

        // Only digits and dots → must be a real IPv4 (so "10.44.77.300" is rejected, not taken as hostname).
        if (host.All(c => char.IsAsciiDigit(c) || c == '.'))
        {
            return IsValidIPv4(host);
        }

        return HostnameRegex.IsMatch(host);
    }
}
