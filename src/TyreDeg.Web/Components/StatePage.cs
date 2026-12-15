using Microsoft.AspNetCore.Components;
using TyreDeg.Web.Services;

namespace TyreDeg.Web.Components;

/// <summary>Base page that recalculates whenever the shared race setup changes.</summary>
public abstract class StatePage : ComponentBase, IDisposable
{
    [Inject] protected AppState State { get; set; } = default!;

    protected override void OnInitialized()
    {
        State.Changed += OnStateChanged;
        Recalculate();
    }

    private void OnStateChanged()
    {
        Recalculate();
        StateHasChanged();
    }

    protected abstract void Recalculate();

    public void Dispose() => State.Changed -= OnStateChanged;
}
