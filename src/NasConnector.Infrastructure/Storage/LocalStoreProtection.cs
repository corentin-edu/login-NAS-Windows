using System.Security.Cryptography;
using System.Text;

namespace NasConnector.Infrastructure.Storage;

/// <summary>
/// Protège les fichiers locaux de l'application pour le compte Windows courant.
/// Un export choisi par l'utilisateur reste du JSON lisible.
/// </summary>
internal static class LocalStoreProtection
{
    private static readonly byte[] Magic = { 0x4E, 0x43, 0x47, 0x31 };
    private static readonly byte[] Entropy = { 0x4E, 0x41, 0x53, 0x47, 0x65, 0x73, 0x74, 0x69, 0x6F, 0x6E };

    public static Task<string> ReadJsonAsync(string path) => Task.FromResult(ReadJson(path));

    public static string ReadJson(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (IsProtected(data))
        {
            byte[] payload = new byte[data.Length - Magic.Length];
            Buffer.BlockCopy(data, Magic.Length, payload, 0, payload.Length);
            try
            {
                byte[] plain = ProtectedData.Unprotect(payload, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (CryptographicException ex)
            {
                // Ne jamais réécrire ni « réparer » un fichier protégé illisible.
                throw new InvalidDataException(
                    "Le fichier local protégé est illisible pour ce compte Windows.",
                    ex);
            }
        }

        string text = Encoding.UTF8.GetString(data);
        if (LooksLikeJson(text))
        {
            WriteJson(path, text);
        }

        return text;
    }

    public static Task WriteJsonAsync(string path, string json)
    {
        WriteJson(path, json);
        return Task.CompletedTask;
    }

    public static void WriteJson(string path, string json)
    {
        byte[] plain = Encoding.UTF8.GetBytes(json);
        byte[] payload = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        byte[] file = new byte[Magic.Length + payload.Length];
        Buffer.BlockCopy(Magic, 0, file, 0, Magic.Length);
        Buffer.BlockCopy(payload, 0, file, Magic.Length, payload.Length);

        string directory = Path.GetDirectoryName(path) ?? string.Empty;
        if (directory.Length > 0)
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = path + ".tmp";
        File.WriteAllBytes(tempPath, file);
        try
        {
            if (File.Exists(path))
            {
                File.Replace(tempPath, path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
            }

            throw;
        }
    }

    private static bool IsProtected(byte[] data)
    {
        if (data.Length <= Magic.Length)
        {
            return false;
        }

        for (int i = 0; i < Magic.Length; i++)
        {
            if (data[i] != Magic[i])
            {
                return false;
            }
        }

        return true;
    }

    private static bool LooksLikeJson(string text)
    {
        string trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return trimmed.StartsWith('{') || trimmed.StartsWith('[');
    }
}
