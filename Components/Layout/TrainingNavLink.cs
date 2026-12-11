using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace GarminDashboard.Components.Layout;

/// <summary>Menüpunkt „Training“, aktiv auf beiden Bereichen: Plan und Verlauf.</summary>
public class TrainingNavLink : NavLink
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override bool ShouldMatch(string uriAbsolute)
    {
        var path = Navigation.ToBaseRelativePath(uriAbsolute).Split('?', '#', '/')[0];
        return path is "training" or "trainingsplan";
    }
}
