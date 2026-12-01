using Microsoft.Win32;

namespace StatusBoard.Services;

/// <summary>The folder picker for "Import settings from another copy…", shared by Settings and first-time setup.</summary>
public static class SettingsImportDialog
{
    /// <summary>The chosen folder, or null if cancelled.</summary>
    public static string? PickFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose the folder of your other copy of Status Board (the one with StatusBoard.exe)",
            Multiselect = false,
        };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }
}
