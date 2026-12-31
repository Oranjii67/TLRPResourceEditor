using TLRPResourceEditor.Data;

namespace TLRPResourceEditor
{
    /// <summary>
    /// 
    /// TODO: move flyouts into their own view and viewmodels (controls)
    /// TODO: move tab contents into their own view and viewmodels (controls)
    /// </summary>
    public partial class MainWindow
    {
        public MainWindow()
        {
            // Start from what the game actually uses: load the installed mod's changes before reading the data.
            ModFiles.AutoLoadFromGame();
            Files.Language = Data.Language.English;
            InitializeComponent();
        }


    }
}
