namespace KillerSetup.Shell
{
    // KillerSetup's own rows in the family's F1 overlay (Shell/ShortcutsOverlay.cs).
    public partial class MainWindow
    {
        private static partial KsBinding[] KsAppRows() =>
        [
            new("Alt+Right", "Str_KS_Next", KsCat.Nav, "Right"),
            new("Alt+Left", "Str_KS_Back", KsCat.Nav, "Left"),
        ];

        private static partial FamilyKeys FamilyKeysInApp() => FamilyKeys.Quit;
    }
}
