namespace Astrix.Shell.Desktop;

public static class FolderPicker
{
    public static string? PickFolder(string description = "Choisir un dossier")
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true
        };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK
            ? dialog.SelectedPath
            : null;
    }
}
