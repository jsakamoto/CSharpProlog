using Microsoft.AspNetCore.Components;

namespace CSProlog.Site.Components;

/// <summary>
/// A component with controls. The controls are disabled until the component runs in the browser,
/// which is when <see cref="OnAfterRender(bool)"/> is called the first time. The prerendered HTML never reaches that point.
/// </summary>
public abstract class InteractiveComponentBase : ComponentBase
{
    protected bool IsInteractive { get; private set; }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            this.IsInteractive = true;
            this.StateHasChanged();
        }
    }
}
