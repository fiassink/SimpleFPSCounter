using System.Security.Cryptography;

namespace SimpleFPSCounter;

internal static class BundledPresentMon
{
    internal const string FileName = "PresentMon-2.4.1-x64.exe";
    private const string ExpectedHash = "D74183E7AE630F72CD3690BE0373ECBFDC6CBB86578148AAB8FA2A7166068F34";

    public static string GetPath() => Extract(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SimpleFPSCounter", "components"));

    internal static string Extract(string directory)
    {
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, FileName);
        if (File.Exists(destination))
        {
            Verify(destination);
            return destination;
        }

        string temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            using (var resource = typeof(BundledPresentMon).Assembly
                       .GetManifestResourceStream("SimpleFPSCounter.PresentMon.exe")
                   ?? throw new InvalidOperationException("PresentMon incluído não foi encontrado no aplicativo."))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                resource.CopyTo(output);
            Verify(temporary);
            try { File.Move(temporary, destination); }
            catch (IOException) when (File.Exists(destination)) { Verify(destination); }
            return destination;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void Verify(string path)
    {
        if (!HasExpectedHash(path))
            throw new InvalidDataException($"Falha na verificação de integridade do PresentMon: {path}");
    }

    internal static bool HasExpectedHash(string path)
    {
        using var file = File.OpenRead(path);
        return string.Equals(Convert.ToHexString(SHA256.HashData(file)), ExpectedHash, StringComparison.Ordinal);
    }
}
