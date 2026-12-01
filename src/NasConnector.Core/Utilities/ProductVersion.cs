namespace NasConnector.Core.Utilities;

/// <summary>
/// Version affichée de NAS Connector. Une finale 1.0.0 est plus récente que 1.0.0-beta.N.
/// </summary>
public readonly record struct ProductVersion(int Major, int Minor, int Patch, bool IsBeta, int Beta) : IComparable<ProductVersion>
{
    public static ProductVersion Parse(string text)
    {
        if (!TryParse(text, out ProductVersion version))
        {
            throw new FormatException($"Version invalide : {text}");
        }

        return version;
    }

    public static bool TryParse(string? text, out ProductVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string core = text.Trim();
        bool isBeta = false;
        int beta = 0;
        int marker = core.IndexOf("-beta", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0)
        {
            string tail = core[(marker + "-beta".Length)..];
            core = core[..marker];
            if (tail.Length == 0)
            {
                // Suffixe "-beta" seul (sans numero), tel que produit par le workflow
                // d'auto-bump (vX.Y.Z-beta) : traite comme beta.0.
                isBeta = true;
            }
            else if (tail.StartsWith('.') && int.TryParse(tail[1..], out beta) && beta >= 1)
            {
                isBeta = true;
            }
            else
            {
                return false;
            }
        }

        string[] parts = core.Split('.');
        if (parts.Length is < 1 or > 3)
        {
            return false;
        }

        if (!int.TryParse(parts[0], out int major))
        {
            return false;
        }

        int minor = 0;
        int patch = 0;
        if (parts.Length > 1 && !int.TryParse(parts[1], out minor))
        {
            return false;
        }

        if (parts.Length > 2 && !int.TryParse(parts[2], out patch))
        {
            return false;
        }

        version = new ProductVersion(major, minor, patch, isBeta, beta);
        return true;
    }

    public int CompareTo(ProductVersion other)
    {
        int compared = Major.CompareTo(other.Major);
        if (compared != 0)
        {
            return compared;
        }

        compared = Minor.CompareTo(other.Minor);
        if (compared != 0)
        {
            return compared;
        }

        compared = Patch.CompareTo(other.Patch);
        if (compared != 0)
        {
            return compared;
        }

        if (IsBeta != other.IsBeta)
        {
            return IsBeta ? -1 : 1;
        }

        return Beta.CompareTo(other.Beta);
    }

    public override string ToString()
    {
        string core = $"{Major}.{Minor}.{Patch}";
        return IsBeta ? $"{core}-beta.{Beta}" : core;
    }
}
