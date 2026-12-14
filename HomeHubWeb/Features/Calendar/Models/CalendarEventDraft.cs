using System.ComponentModel.DataAnnotations;

namespace HomeHubWeb.Features.Calendar.Models;

public sealed class CalendarEventDraft : IValidatableObject
{
    [Required(ErrorMessage = "제목을 입력하세요.")]
    [StringLength(200, ErrorMessage = "제목은 200자 이하여야 합니다.")]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Required(ErrorMessage = "시작일을 입력하세요.")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "종료일을 입력하세요.")]
    public DateOnly? EndDate { get; set; }

    public bool IsAllDay { get; set; } = true;
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Color { get; set; }
    public long? EventTypeId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate == DateOnly.MinValue)
            yield return new("유효한 시작일을 입력하세요.", [nameof(StartDate)]);

        if (EndDate == DateOnly.MinValue || EndDate < StartDate)
            yield return new("종료일은 시작일과 같거나 이후여야 합니다.", [nameof(EndDate)]);

        if (IsAllDay)
            yield break;

        if (StartTime is null)
            yield return new("시작 시간을 입력하세요.", [nameof(StartTime)]);

        if (EndTime is null)
            yield return new("종료 시간을 입력하세요.", [nameof(EndTime)]);
        else if (StartDate == EndDate && EndTime <= StartTime)
            yield return new("같은 날짜의 종료 시간은 시작 시간보다 늦어야 합니다.", [nameof(EndTime)]);
    }

    internal CalendarEventInput ToInput() => new(
        Title.Trim(), Description, StartDate!.Value, EndDate!.Value,
        IsAllDay ? null : StartTime, IsAllDay ? null : EndTime, IsAllDay,
        string.IsNullOrWhiteSpace(Color) ? null : Color.Trim()) { EventTypeId = EventTypeId };
}
