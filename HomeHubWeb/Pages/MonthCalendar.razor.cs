namespace HomeHubWeb.Pages;

public partial class MonthCalendar
{
    private static readonly string[] Weekdays = ["일", "월", "화", "수", "목", "금", "토"];

    protected override Task OnInitializedAsync() => ViewModel.InitializeAsync();

    protected override void DisposeCore()
    {
        ViewModel.CancelEventRequest();
        ViewModel.CancelEventTypeRequest();
        ViewModel.CancelScheduleImportRequest();
        ViewModel.CancelLoading();
    }

    private static string PaletteClass(string? color) => color switch
    {
        "sage" or "blue" or "rose" or "amber" or "lavender" => color,
        _ => "sage"
    };

    private static string? CustomColorStyle(string? color)
    {
        if (color is not { Length: 7 } || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
            return null;

        return $"; --event-dot:{color}; --event-bg:color-mix(in srgb, {color} 18%, white)";
    }
}
