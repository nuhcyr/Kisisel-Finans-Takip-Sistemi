namespace KisiselFinans.UI.Common;

public interface IModuleView
{
    string ModuleTitle { get; }
    string ModuleSubtitle { get; }
    Task RefreshDataAsync();
}
