using System.Text.Json;

namespace StatusBoard.Core;

public sealed class SettingsImportException(string message) : Exception(message);

/// <summary>What an import brought over.</summary>
/// <param name="Added">The new profiles, in the other copy's order.</param>
/// <param name="LogosCopied">Uploaded logos copied into this copy's logos\custom.</param>
/// <param name="TokensToReenter">Saved API tokens this Windows user can't decrypt (they were saved by another user or PC).</param>
/// <param name="Skipped">Names of profiles whose settings file couldn't be read.</param>
public sealed record SettingsImportResult(IReadOnlyList<ProfileEntry> Added, int LogosCopied, int TokensToReenter, IReadOnlyList<string> Skipped)
{
    /// <summary>One line for the user, e.g. "Imported 2 profiles: Default (2), Office TV."</summary>
    public string Summary
    {
        get
        {
            var parts = new List<string> { $"Imported {Added.Count} profile{(Added.Count == 1 ? "" : "s")}: {string.Join(", ", Added.Select(p => p.Name))}." };
            if (LogosCopied > 0) parts.Add($"Copied {LogosCopied} uploaded logo{(LogosCopied == 1 ? "" : "s")}.");
            if (TokensToReenter > 0) parts.Add($"{TokensToReenter} saved API token{(TokensToReenter == 1 ? "" : "s")} can't be read by this Windows user (they were saved on another PC or account): add those LibreNMS servers again in the Vendors pane with the token.");
            if (Skipped.Count > 0) parts.Add($"Couldn't read: {string.Join(", ", Skipped)}.");
            return string.Join(" ", parts);
        }
    }
}

/// <summary>
/// Copies the profiles (vendors, groups, theme and every other setting) and uploaded logos from another copy of Status Board into
/// this one. Each profile there becomes a new profile here; nothing here is replaced or deleted. The other copy's folder is only
/// read, never written to, so the app still writes nothing outside its own folder.
/// </summary>
public static class SettingsImport
{
    private const string CustomLogoPrefix = "logos/custom/";

    /// <summary>True when <paramref name="folder"/> holds Status Board settings (profiles.json or statusboard.json).</summary>
    public static bool HasSettings(string folder) =>
        File.Exists(Path.Combine(folder, ProfileStore.IndexFile)) || File.Exists(Path.Combine(folder, ConfigStore.FileName));

    public static SettingsImportResult Import(string sourceFolder, ProfileStore target)
    {
        if (string.IsNullOrWhiteSpace(sourceFolder) || !Directory.Exists(sourceFolder))
            throw new SettingsImportException("That folder doesn't exist.");
        if (SameFolder(sourceFolder, target.Folder))
            throw new SettingsImportException("That's this copy's own folder. Choose the folder of the other copy of Status Board.");
        if (!HasSettings(sourceFolder))
            throw new SettingsImportException("No Status Board settings in that folder. Choose the folder that holds the other copy's StatusBoard.exe.");

        var source = new ProfileStore(sourceFolder).Load(persist: false);
        if (source.Profiles.Count == 0)
            throw new SettingsImportException("No Status Board settings in that folder. Choose the folder that holds the other copy's StatusBoard.exe.");

        var hadProfiles = target.Profiles.Count > 0;
        var keepActive = target.Active;
        var added = new List<ProfileEntry>();
        var skipped = new List<string>();
        ProfileEntry? sourceActiveHere = null;
        int logos = 0, tokens = 0;

        foreach (var p in source.Profiles)
        {
            AppConfig config;
            try { config = ConfigStore.Deserialize(File.ReadAllText(Path.Combine(sourceFolder, p.File))); }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                skipped.Add(p.Name);
                continue;
            }

            logos += CopyCustomLogos(config, sourceFolder, target.Folder);
            tokens += CountUnreadableTokens(config);

            var entry = target.Create(p.Name, config); // throws IOException/UnauthorizedAccessException on a read-only folder
            added.Add(entry);
            if (p == source.Active) sourceActiveHere = entry;
        }

        if (added.Count == 0)
            throw new SettingsImportException($"Couldn't read the settings in that folder ({string.Join(", ", skipped)}).");

        // Importing into a board you're using keeps it on screen; a brand-new copy opens on the profile the other copy had open.
        if (hadProfiles && keepActive is not null) target.SetActive(keepActive);
        else if (sourceActiveHere is not null) target.SetActive(sourceActiveHere);

        return new SettingsImportResult(added, logos, tokens, skipped);
    }

    /// <summary>Copies the uploaded logos this profile uses. Their names include a hash of the image, so one that's already here is
    /// the same picture and is left alone.</summary>
    private static int CopyCustomLogos(AppConfig config, string sourceFolder, string targetFolder)
    {
        var copied = 0;
        foreach (var v in config.Vendors ?? [])
        {
            if (v?.Logo?.Replace('\\', '/').TrimStart('/') is not { } logo || !logo.StartsWith(CustomLogoPrefix, StringComparison.OrdinalIgnoreCase)) continue;
            var name = logo[CustomLogoPrefix.Length..];
            // A plain file name only: an edited settings file can't point the copy at anything outside logos\custom.
            if (name.Length == 0 || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.StartsWith('.')) continue;

            var from = Path.Combine(sourceFolder, "logos", "custom", name);
            var to = Path.Combine(targetFolder, "logos", "custom", name);
            if (!File.Exists(from) || File.Exists(to)) continue;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(from, to);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // the vendor falls back to its automatic logo
        }
        return copied;
    }

    private static int CountUnreadableTokens(AppConfig config) =>
        (config.Vendors ?? []).Where(v => v is not null).SelectMany(v => v.Sources ?? []).Where(s => s?.Options is not null)
            .SelectMany(s => s.Options.Values).Count(value =>
            {
                if (value is null || !value.StartsWith("dpapi:", StringComparison.Ordinal)) return false;
                try { Secrets.Unprotect(value); return false; }
                catch (InvalidOperationException) { return true; }
            });

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);
}
