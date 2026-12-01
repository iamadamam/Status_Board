using StatusBoard.Core;
using Xunit;

namespace StatusBoard.Tests;

/// <summary>"Import settings from another copy": two temp folders stand in for the old and the new copy of the app.</summary>
public sealed class SettingsImportTests : IDisposable
{
    private readonly DirectoryInfo _old = Directory.CreateTempSubdirectory("sb-import-old");
    private readonly DirectoryInfo _new = Directory.CreateTempSubdirectory("sb-import-new");
    public void Dispose() { _old.Delete(true); _new.Delete(true); }

    private static AppConfig Config(string theme, params string[] watched)
    {
        var c = AppConfig.CreateDefault();
        c.Theme = theme;
        foreach (var v in c.Vendors) v.Enabled = watched.Contains(v.Id);
        return c;
    }

    /// <summary>An old copy with two profiles: "Default" (statusboard.json) and "Office TV", which is the one it had open.</summary>
    private ProfileStore OldCopy()
    {
        var old = new ProfileStore(_old.FullName).Load();
        old.Create("Default", Config("Dark", "github"));
        old.Create("Office TV", Config("Hacker", "cloudflare"));
        return old;
    }

    private static Dictionary<string, DateTime> Snapshot(DirectoryInfo dir) =>
        dir.EnumerateFiles("*", SearchOption.AllDirectories).ToDictionary(f => f.FullName, f => f.LastWriteTimeUtc);

    [Fact]
    public void Brand_new_copy_gets_every_profile_and_opens_on_the_one_the_old_copy_had_open()
    {
        OldCopy();
        var target = new ProfileStore(_new.FullName).Load();

        var result = SettingsImport.Import(_old.FullName, target);

        Assert.Equal(["Default", "Office TV"], target.Profiles.Select(p => p.Name));
        Assert.Equal("Office TV", target.Active!.Name);
        Assert.Equal("Hacker", target.StoreFor(target.Active).Load().Theme);
        var def = target.StoreFor(target.Profiles[0]).Load();
        Assert.Equal("Dark", def.Theme);
        Assert.Equal(["github"], def.Vendors.Where(v => v.Enabled).Select(v => v.Id));
        Assert.Equal(2, result.Added.Count);
        Assert.Empty(result.Skipped);
        Assert.Equal("Imported 2 profiles: Default, Office TV.", result.Summary);

        var again = new ProfileStore(_new.FullName).Load(); // survives a restart
        Assert.Equal(["Default", "Office TV"], again.Profiles.Select(p => p.Name));
    }

    [Fact]
    public void Importing_into_a_board_in_use_adds_profiles_and_keeps_the_current_one()
    {
        OldCopy();
        var target = new ProfileStore(_new.FullName).Load();
        var mine = target.Create("Default", Config("Light", "zoom"));

        SettingsImport.Import(_old.FullName, target);

        Assert.Equal(["Default", "Default (2)", "Office TV"], target.Profiles.Select(p => p.Name));
        Assert.Equal(mine, target.Active);
        Assert.Equal("Light", target.StoreFor(mine).Load().Theme); // untouched
    }

    [Fact]
    public void The_other_copy_is_only_read()
    {
        var old = OldCopy();
        File.Delete(Path.Combine(_old.FullName, ProfileStore.IndexFile)); // a pre-profiles copy: Load would normally write a new index
        Directory.CreateDirectory(Path.Combine(_old.FullName, "logos", "custom"));
        var before = Snapshot(_old);

        SettingsImport.Import(_old.FullName, new ProfileStore(_new.FullName).Load());

        Assert.Equal(before, Snapshot(_old));
        Assert.False(File.Exists(Path.Combine(_old.FullName, ProfileStore.IndexFile)));
    }

    [Fact]
    public void Uploaded_logos_come_too_but_nothing_outside_logos_custom()
    {
        var c = Config("Dark", "github", "zoom");
        c.Vendors.First(v => v.Id == "github").Logo = "logos/custom/github-1a2b3c4d.png";
        c.Vendors.First(v => v.Id == "zoom").Logo = "logos/custom/../../secret.json"; // a hand-edited file must not reach outside
        new ProfileStore(_old.FullName).Load().Create("Default", c);
        Directory.CreateDirectory(Path.Combine(_old.FullName, "logos", "custom"));
        File.WriteAllBytes(Path.Combine(_old.FullName, "logos", "custom", "github-1a2b3c4d.png"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(_old.FullName, "secret.json"), "{}");

        var result = SettingsImport.Import(_old.FullName, new ProfileStore(_new.FullName).Load());

        Assert.Equal(1, result.LogosCopied);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(_new.FullName, "logos", "custom", "github-1a2b3c4d.png")));
        Assert.False(File.Exists(Path.Combine(_new.FullName, "secret.json")));
        Assert.Equal("Imported 1 profile: Default. Copied 1 uploaded logo.", result.Summary);
    }

    [Fact]
    public void Tokens_this_user_cant_decrypt_are_counted_and_kept()
    {
        var c = Config("Dark");
        c.Vendors.Add(new VendorConfig
        {
            Id = "nms", Name = "LibreNMS", Custom = true, Enabled = true,
            Sources = [new SourceConfig { Type = "librenms", Url = "https://192.0.2.1", Options = new() { ["token"] = "dpapi:bm90LWEtcmVhbC1ibG9i" } }],
        });
        new ProfileStore(_old.FullName).Load().Create("Default", c);
        var target = new ProfileStore(_new.FullName).Load();

        var result = SettingsImport.Import(_old.FullName, target);

        Assert.Equal(1, result.TokensToReenter);
        Assert.Contains("1 saved API token can't be read", result.Summary);
        var nms = target.StoreFor(target.Active!).Load().Vendors.Single(v => v.Id == "nms");
        Assert.Equal("dpapi:bm90LWEtcmVhbC1ibG9i", nms.Sources[0].GetOption("token"));
    }

    [Fact]
    public void A_token_saved_by_this_user_imports_cleanly()
    {
        var c = Config("Dark");
        c.Vendors.Add(new VendorConfig
        {
            Id = "nms", Name = "LibreNMS", Custom = true, Enabled = true,
            Sources = [new SourceConfig { Type = "librenms", Url = "https://192.0.2.1", Options = new() { ["token"] = Secrets.Protect("abc") } }],
        });
        new ProfileStore(_old.FullName).Load().Create("Default", c);

        Assert.Equal(0, SettingsImport.Import(_old.FullName, new ProfileStore(_new.FullName).Load()).TokensToReenter);
    }

    [Fact]
    public void An_unreadable_profile_is_skipped_and_the_rest_come_over()
    {
        var old = OldCopy();
        File.WriteAllText(Path.Combine(_old.FullName, old.Profiles[1].File), "{ not json");
        var target = new ProfileStore(_new.FullName).Load();

        var result = SettingsImport.Import(_old.FullName, target);

        Assert.Equal(["Default"], target.Profiles.Select(p => p.Name));
        Assert.Equal(["Office TV"], result.Skipped);
        Assert.Equal("Default", target.Active!.Name); // the old copy's open profile didn't come over
        Assert.EndsWith("Couldn't read: Office TV.", result.Summary);
    }

    [Fact]
    public void Wrong_folders_are_refused_with_a_plain_reason_and_change_nothing()
    {
        var target = new ProfileStore(_new.FullName).Load();
        target.Create("Default", Config("Dark"));
        var before = Snapshot(_new);

        var empty = Assert.Throws<SettingsImportException>(() => SettingsImport.Import(_old.FullName, target));
        Assert.Contains("No Status Board settings", empty.Message);
        var self = Assert.Throws<SettingsImportException>(() => SettingsImport.Import(_new.FullName + Path.DirectorySeparatorChar, target));
        Assert.Contains("this copy's own folder", self.Message);
        Assert.Throws<SettingsImportException>(() => SettingsImport.Import(Path.Combine(_old.FullName, "missing"), target));

        File.WriteAllText(Path.Combine(_old.FullName, ConfigStore.FileName), "{ not json");
        Assert.Throws<SettingsImportException>(() => SettingsImport.Import(_old.FullName, target));

        Assert.Equal(before, Snapshot(_new));
    }

    [Fact]
    public void Logo_settings_from_every_profile_are_listed_for_pruning()
    {
        var s = new ProfileStore(_new.FullName).Load();
        var a = Config("Dark", "github");
        a.Vendors.First(v => v.Id == "github").Logo = "logos/custom/a.png";
        var b = Config("Dark", "zoom");
        b.Vendors.First(v => v.Id == "zoom").Logo = "logos/custom/b.png";
        s.Create("A", a);
        var second = s.Create("B", b);

        Assert.Contains("logos/custom/a.png", s.LogoSettingsInAllProfiles()!);
        Assert.Contains("logos/custom/b.png", s.LogoSettingsInAllProfiles()!);

        File.WriteAllText(Path.Combine(_new.FullName, second.File), "{ not json");
        Assert.Null(s.LogoSettingsInAllProfiles()); // can't tell what B uses: prune nothing
    }
}
