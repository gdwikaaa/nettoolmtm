using NetSwitch.Core.Models;

namespace NetSwitch.Adapters;

/// <summary>
/// "Plug and play" choice of adapter on any laptop, without setup:
/// 1. the adapter used last time on THIS machine (from settings.json), if it still exists;
/// 2. otherwise a physical wired (non Wi-Fi) adapter that is Up;
/// 3. otherwise any physical wired adapter;
/// 4. otherwise the first adapter in the list.
/// </summary>
public static class AdapterSelector
{
    public static AdapterInfo? PickDefault(IReadOnlyList<AdapterInfo> adapters, string? lastUsedAlias)
    {
        if (adapters.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(lastUsedAlias))
        {
            AdapterInfo? last = adapters.FirstOrDefault(a =>
                string.Equals(a.Alias, lastUsedAlias, StringComparison.OrdinalIgnoreCase));
            if (last is not null)
            {
                return last;
            }
        }

        var wired = adapters.Where(a => a.IsPhysical && !a.IsWireless).ToList();

        return wired.FirstOrDefault(a => a.Status == AdapterStatus.Up)
            ?? wired.FirstOrDefault()
            ?? adapters[0];
    }
}
