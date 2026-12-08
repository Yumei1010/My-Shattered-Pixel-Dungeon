using GFramework.Core.Model;

namespace MyShatteredPixelDungeon.scripts.model.application;

public sealed class ProjectModel : AbstractModel
{
    public string Milestone => "M0";
    public bool GameplayAvailable => false;
    public string NextMilestone => "M1";

    protected override void OnInit()
    {
    }
}
