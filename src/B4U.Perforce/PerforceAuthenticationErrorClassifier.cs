namespace B4U.Perforce;

internal static class PerforceAuthenticationErrorClassifier
{
    public static bool IsAuthenticationError(string? response)
    {
        if (string.IsNullOrEmpty(response))
        {
            return false;
        }

        string[] lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in lines)
        {
            if (line.Contains("Perforce password", StringComparison.OrdinalIgnoreCase)
                && ContainsUnsetOrInvalidPassword(line))
            {
                return true;
            }

            if ((line.Contains("P4PASSWD", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("P4PWD", StringComparison.OrdinalIgnoreCase))
                && ContainsUnsetOrInvalidPassword(line))
            {
                return true;
            }

            if (line.Contains("Authentication required", StringComparison.OrdinalIgnoreCase)
                || line.Contains("Enter password", StringComparison.OrdinalIgnoreCase)
                || line.Equals("Password:", StringComparison.OrdinalIgnoreCase)
                || line.Equals("Password", StringComparison.OrdinalIgnoreCase)
                || line.Contains("your session has expired", StringComparison.OrdinalIgnoreCase)
                || line.Contains("password has expired", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsUnsetOrInvalidPassword(string line)
    {
        return line.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            || line.Contains("unset", StringComparison.OrdinalIgnoreCase)
            || line.Contains("missing", StringComparison.OrdinalIgnoreCase)
            || line.Contains("not set", StringComparison.OrdinalIgnoreCase);
    }
}
