using System.Text;

namespace NetSwitch.Shell;

/// <summary>
/// Makes user values safe to put inside a PowerShell script.
/// Never concatenate raw user text into a script — always use Quote().
/// </summary>
public static class PowerShellEscape
{
    /// <summary>
    /// Returns the value as a single-quoted PowerShell string literal.
    /// Inside '...' PowerShell expands nothing ($var, $(...), `), and a quote is written by doubling it.
    /// PowerShell also treats the "smart quotes" ‘ ’ ‚ ‛ as single quotes, so those are doubled too.
    /// Example: Ethernet 'Kantor'  →  'Ethernet ''Kantor'''
    /// </summary>
    public static string Quote(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('\'');

        foreach (char c in value)
        {
            builder.Append(c);
            if (IsSingleQuote(c))
            {
                builder.Append(c);
            }
        }

        builder.Append('\'');
        return builder.ToString();
    }

    private static bool IsSingleQuote(char c) =>
        c is '\'' or '‘' or '’' or '‚' or '‛';
}
