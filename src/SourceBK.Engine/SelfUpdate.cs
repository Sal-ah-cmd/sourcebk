using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>What the newest SourceBK is. Signed, so that only the owner of the key can offer one.</summary>
public sealed record Release : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Version { get; set; } = "";
    public string Installer { get; set; } = "";
    public string Sha256 { get; set; } = "";
}

/// <summary>
/// Keeps SourceBK itself current. The installer is only started if the signature fits the key that's built into this copy.
/// A stolen GitHub account isn't enough to reach anyone's PC, because the key isn't kept there.
/// </summary>
public static class SelfUpdate
{
    /// <summary>The public half of the signing key, and where releases are. Whoever changes these decides what every copy trusts.</summary>
    public const string
        Key = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEfJTEJh5amxvtaf6qCzF3M9zujWkO67e2ny4sTuZNdNKDpjHkQcOq8hvQjWLFeIdVi2zo9cbUBrKdk764FyPTeQ==",
        From = "https://github.com/Sal-ah-cmd/sourcebk/releases/latest/download/";

    public static bool On => Key.Length > 0 && From.Length > 0;
    public static string Version => typeof(SelfUpdate).Assembly.GetName().Version!.ToString(3);

    /// <summary>The newer release, or null. Throws if the signature is wrong.</summary>
    public static Release? Newer(byte[] manifest, byte[] signature, string key, string have)
    {
        using ECDsa check = ECDsa.Create();
        check.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        if (!check.VerifyData(manifest, signature, HashAlgorithmName.SHA256)) throw new Problem(Lang.Self.NotSigned);
        Release release = Json.Read(Encoding.UTF8.GetString(manifest), Json.Default.Release);
        if (!System.Version.TryParse(release.Version, out Version? offered) || Path.GetFileName(release.Installer) != release.Installer) throw new Problem(Lang.Self.Unreadable);
        return offered > System.Version.Parse(have) ? release : null; // Never backwards: an old release may have a known hole.
    }

    public static Release? Look(CancellationToken cancel)
    {
        if (!On) return null;
        byte[] manifest = Downloads.Small(From + "sourcebk.json", cancel), signature = Downloads.Small(From + "sourcebk.json.sig", cancel);
        return Newer(manifest, signature, Key, Version);
    }

    /// <summary>Downloads and starts the installer. It closes this copy, replaces it and opens the new one.</summary>
    public static void Install(Release release, Home home, bool openAgain, Action<Progress> say, CancellationToken cancel)
    {
        string file = Path.Combine(home.Root, "update", release.Installer);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string got = Downloads.Get(From + release.Installer, file, (done, all) => say(new(Lang.Self.Getting, "", (int)(done * 100 / Math.Max(1, all)))), cancel);
        if (got != release.Sha256)
        {
            File.Delete(file);
            throw new Problem(Lang.Self.WrongDownload);
        }
        using System.Diagnostics.Process? _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, $"/SILENT /NORESTART /CLOSEAPPLICATIONS /OPENAGAIN={(openAgain ? 1 : 0)}") { UseShellExecute = false });
    }

    // ---- For whoever makes the releases ----

    /// <summary>A new key: the private half locked with a password, and the public half to build into the app.</summary>
    public static (string Private, string Public) NewKey(string password)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (key.ExportEncryptedPkcs8PrivateKeyPem(password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000)),
            Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    }

    /// <summary>
    /// Puts the three files of a release into a folder of their own, with the names they need. Throws if they're signed with
    /// another key than the one that's built in, because then no copy of SourceBK would take them.
    /// </summary>
    public static void Pack(string installer, string version, string key, string password, string folder, string trusted = Key)
    {
        if (!System.Version.TryParse(version, out _)) throw new Problem(Lang.Self.NoVersion(installer));
        string at = Path.Combine(folder, Setup);
        (byte[] manifest, byte[] signature) = Sign(installer, version, key, password, Setup);
        try { Newer(manifest, signature, trusted, "0.0"); }
        catch (Problem) { throw new Problem(Lang.Self.OtherKey); }
        Directory.CreateDirectory(folder);
        if (!Files.Names.Equals(Path.GetFullPath(installer), Path.GetFullPath(at))) File.Copy(installer, at, true);
        File.WriteAllBytes(Path.Combine(folder, "sourcebk.json"), manifest);
        File.WriteAllBytes(Path.Combine(folder, "sourcebk.json.sig"), signature);
    }

    public const string Setup = "SourceBK-Setup.exe";

    /// <summary>GitHub's page for a new release, with the version filled in.</summary>
    /// <summary>Where all of its versions are.</summary>
    public static string Releases => $"{From.Split("/releases/")[0]}/releases";

    public static string Page(string version) => $"{From.Split("/releases/")[0]}/releases/new?tag=v{version}&title=SourceBK%20{version}";

    /// <summary>The newest installer among the downloads. A browser calls a second one "SourceBK-Setup (1).exe".</summary>
    public static string? Newest(string folder) => !Directory.Exists(folder) ? null
        : new DirectoryInfo(folder).GetFiles("SourceBK-Setup*.exe").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;

    public static (byte[] Manifest, byte[] Signature) Sign(string installer, string version, string key, string password, string? name = null)
    {
        byte[] manifest = Encoding.UTF8.GetBytes(Json.Text(new Release { Version = version, Installer = name ?? Path.GetFileName(installer), Sha256 = Files.Hash(installer) }));
        using ECDsa sign = ECDsa.Create();
        try { sign.ImportFromEncryptedPem(key, password); }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException) { throw new Problem(Lang.Self.WrongKey); }
        return (manifest, sign.SignData(manifest, HashAlgorithmName.SHA256));
    }
}
