using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.page.project_page;

public partial class ProjectPage
{
    private Button? _refreshButton;
    private Button? _quitButton;

    private Label Status => GetNode<Label>("%Status");

    private void InitializeDependencies()
    {
        _refreshButton = GetNode<Button>("%RefreshButton");
        _quitButton = GetNode<Button>("%QuitButton");
    }
}
