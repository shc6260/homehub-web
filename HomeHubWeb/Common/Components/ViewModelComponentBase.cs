using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.AspNetCore.Components;

namespace HomeHubWeb.Common.Components;

public abstract class ViewModelComponentBase<T> : ComponentBase, IDisposable where T : INotifyPropertyChanged
{
    [Inject]
    protected T ViewModel { get; set; } = default!;

    private bool executingViewCommand;
    private bool disposed;

    protected sealed override void OnInitialized()
    {
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        OnViewModelInitialized();
    }

    protected virtual void OnViewModelInitialized() { }

    // Use from Blazor event handlers, which already request a render after the callback.
    protected void ExecuteCommand(ICommand command, object? parameter = null)
    {
        if (!command.CanExecute(parameter))
            return;

        executingViewCommand = true;
        try
        {
            command.Execute(parameter);
        }
        finally
        {
            executingViewCommand = false;
        }
    }

    // Return the task to Blazor and let PropertyChanged render updates during the request.
    protected Task ExecuteCommandAsync(IAsyncRelayCommand command, object? parameter = null) =>
        command.CanExecute(parameter) ? command.ExecuteAsync(parameter) : Task.CompletedTask;

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        _ = InvokeAsync(() =>
        {
            if (!disposed && !executingViewCommand)
                StateHasChanged();
        });
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        DisposeCore();
    }

    protected virtual void DisposeCore() { }
}
