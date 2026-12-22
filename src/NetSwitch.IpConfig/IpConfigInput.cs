using NetSwitch.Common.Net;
using NetSwitch.Core;
using NetSwitch.Core.Errors;

namespace NetSwitch.IpConfig;

/// <summary>
/// Last safety check before anything is changed. The static script removes the old IP first,
/// so a bad value must be rejected BEFORE the script runs, or the adapter would end up without an IP.
/// (Friendly per-field checks are done earlier by NetSwitch.Validation.)
/// </summary>
internal static class IpConfigInput
{
    /// <summary>Null = input is fine; otherwise the NET-003 error.</summary>
    public static AppError? CheckStatic(string ip, int prefixLength, string? gateway)
    {
        if (!IpHelper.IsValidIPv4(ip))
        {
            return Invalid($"IP address '{ip}' tidak valid.");
        }

        if (prefixLength is < 1 or > 32)
        {
            return Invalid($"Prefix harus 1–32. Sekarang: {prefixLength}.");
        }

        if (gateway is not null && !IpHelper.IsSameSubnet(ip, gateway, prefixLength))
        {
            return Invalid($"Gateway '{gateway}' tidak valid atau tidak satu subnet dengan {ip}/{prefixLength}.");
        }

        return null;
    }

    /// <summary>Success with 0, 1 or 2 servers (0 = automatic DNS), or a NET-003 failure.</summary>
    public static Result<IReadOnlyList<string>> CheckDns(string? dns1, string? dns2)
    {
        string? first = NullIfBlank(dns1);
        string? second = NullIfBlank(dns2);

        if (first is null && second is not null)
        {
            return Result<IReadOnlyList<string>>.Failure(Invalid("DNS 2 diisi tetapi DNS 1 kosong."));
        }

        // OfType<string>() drops the nulls.
        List<string> servers = new[] { first, second }.OfType<string>().ToList();
        string? bad = servers.FirstOrDefault(server => !IpHelper.IsValidIPv4(server));

        return bad is null
            ? Result<IReadOnlyList<string>>.Success(servers)
            : Result<IReadOnlyList<string>>.Failure(Invalid($"DNS '{bad}' tidak valid."));
    }

    public static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static AppError Invalid(string message) => new(ErrorCodes.Net.InvalidInput, message);
}
